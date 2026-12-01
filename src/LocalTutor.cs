using System;
using System.Diagnostics;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Kestrel;

public static class LocalTutor
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly object Sync = new();
    private static Session? current;
    private static int generation;
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(8);
    private static string TutorDirectory => Path.Combine(AppContext.BaseDirectory, "tutor");
    public static bool HasModelFiles => File.Exists(Path.Combine(TutorDirectory, "llama-server.exe"))
        && File.Exists(Path.Combine(TutorDirectory, "model.gguf"))
        && File.Exists(Path.Combine(TutorDirectory, "adapter.gguf"));
    public static bool IsWarm
    {
        get { lock (Sync) return current is { Ready: true } session && !session.Process.HasExited; }
    }
    internal static int? WorkerId { get { lock (Sync) return current?.Process.Id; } }
    private static readonly System.Threading.Timer Idle = new(_ =>
    {
        if (!Gate.Wait(0)) return;
        try { lock (Sync) CloseCurrent(); } finally { Gate.Release(); }
    }, null, Timeout.Infinite, Timeout.Infinite);

    private sealed class Session : IDisposable
    {
        public bool Ready { get; set; }
        public required Process Process { get; init; }
        public required HttpClient Client { get; init; }
        public required SafeFileHandle Job { get; init; }
        public void Dispose()
        {
            Client.Dispose();
            try { if (!Process.HasExited) Process.Kill(entireProcessTree: true); } catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { }
            Job.Dispose(); Process.Dispose();
        }
    }

    public static async Task<string> AskAsync(string system, string question, CancellationToken cancel)
    {
        string answer = (await RawReplyAsync(system, question, cancel).ConfigureAwait(false)).Trim();
        return answer.Length == 1 && answer[0] is >= '0' and <= '8' ? answer : "0";
    }

    public static Task WarmUpAsync(CancellationToken token)
    {
        int requestGeneration;
        lock (Sync) requestGeneration = generation;
        return Task.Run(async () =>
        {
            try
            {
                if (HasModelFiles)
                    await WithSessionAsync(static (_, _) => Task.FromResult(true), token, requestGeneration).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or HttpRequestException or OperationCanceledException
                or TimeoutException or InvalidOperationException or Win32Exception)
            {
                // A missing or failed worker leaves the authored desk available.
            }
        });
    }

    internal static Task<string> RawReplyAsync(string system, string question, CancellationToken cancel)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(system);
        ArgumentException.ThrowIfNullOrWhiteSpace(question);
        if (system.Length + question.Length > 12000) throw new ArgumentException("The field desk request is too long.");
        int requestGeneration;
        lock (Sync) requestGeneration = generation;
        return WithSessionAsync(async (session, token) =>
        {
            var body = new { model = "local", messages = new[] { new { role = "system", content = system }, new { role = "user", content = question } }, temperature = 0, max_tokens = 16, chat_template_kwargs = new { enable_thinking = false } };
            using var payload = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
            using var response = await session.Client.PostAsync("/v1/chat/completions", payload, token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
            return json.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "";
        }, cancel, requestGeneration);
    }

    private static async Task<T> WithSessionAsync<T>(Func<Session, CancellationToken, Task<T>> work,
        CancellationToken cancel, int requestGeneration)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(TimeSpan.FromSeconds(120));
        Session? session = null;
        bool entered = false;
        try
        {
            await Gate.WaitAsync(timeout.Token).ConfigureAwait(false);
            entered = true;
            Idle.Change(Timeout.Infinite, Timeout.Infinite);
            lock (Sync)
            {
                if (requestGeneration != generation) throw new OperationCanceledException("The local field desk shut down.");
                if (current == null || current.Process.HasExited)
                {
                    current?.Dispose();
                    current = null;
                    current = StartSession();
                }
                session = current;
            }
            while (!session.Ready)
            {
                timeout.Token.ThrowIfCancellationRequested();
                if (session.Process.HasExited) throw new InvalidOperationException("The local field desk could not load its model.");
                try
                {
                    using var health = await session.Client.GetAsync("/health", timeout.Token).ConfigureAwait(false);
                    if (health.IsSuccessStatusCode)
                    {
                        lock (Sync) session.Ready = true;
                        break;
                    }
                }
                catch (HttpRequestException) { }
                await Task.Delay(200, timeout.Token).ConfigureAwait(false);
            }
            return await work(session, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested && !cancel.IsCancellationRequested)
        {
            Close(session); throw new TimeoutException("The local field desk took too long. Try a shorter question.");
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested && session is { Ready: true })
        {
            throw;
        }
        catch
        {
            Close(session); throw;
        }
        finally
        {
            if (entered)
            {
                lock (Sync) if (current != null) Idle.Change(IdleTimeout, Timeout.InfiniteTimeSpan);
                Gate.Release();
            }
        }
    }

    private static Session StartSession()
    {
        string directory = TutorDirectory;
        string executable = Path.Combine(directory, "llama-server.exe"), model = Path.Combine(directory, "model.gguf"), adapter = Path.Combine(directory, "adapter.gguf");
        if (!File.Exists(executable) || !File.Exists(model) || !File.Exists(adapter))
            throw new FileNotFoundException("The local field desk is unavailable. Use the notebook lessons and saved evidence instead.");
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start(); int port = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop();
        var start = new ProcessStartInfo(executable) { WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string arg in new[] { "-m", model, "--lora", adapter, "--host", "127.0.0.1", "--port", port.ToString(System.Globalization.CultureInfo.InvariantCulture), "-ngl", "0", "-c", "4096", "-t", Math.Clamp(Environment.ProcessorCount / 2, 1, 6).ToString(), "--parallel", "1", "--no-webui" }) start.ArgumentList.Add(arg);
        start.Environment["HF_HUB_OFFLINE"] = "1"; start.Environment["TRANSFORMERS_OFFLINE"] = "1";
        var process = new Process { StartInfo = start };
        SafeFileHandle? job = null;
        try
        {
            if (!process.Start()) throw new InvalidOperationException("The local field desk could not start.");
            job = CreateOwnedJob(process);
            // Drain both pipes for the lifetime of the child so it can never block on a full log buffer.
            process.OutputDataReceived += (_, _) => { }; process.ErrorDataReceived += (_, _) => { };
            process.BeginOutputReadLine(); process.BeginErrorReadLine();
            var client = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = new Uri($"http://127.0.0.1:{port}"), Timeout = Timeout.InfiniteTimeSpan };
            return new Session { Process = process, Client = client, Job = job };
        }
        catch { try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { } job?.Dispose(); process.Dispose(); throw; }
    }

    // Windows closes this job handle even on an abnormal app exit, terminating the owned server.
    private static SafeFileHandle CreateOwnedJob(Process process)
    {
        SafeFileHandle job = CreateJobObject(IntPtr.Zero, null);
        if (job.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        var limits = new JobExtendedLimitInformation { BasicLimitInformation = new JobBasicLimitInformation { LimitFlags = 0x2000 } };
        int size = Marshal.SizeOf<JobExtendedLimitInformation>();
        IntPtr data = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(limits, data, false);
            if (!SetInformationJobObject(job, 9, data, (uint)size) || !AssignProcessToJobObject(job, process.Handle))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not contain the local field desk process.");
            return job;
        }
        catch { job.Dispose(); throw; }
        finally { Marshal.FreeHGlobal(data); }
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct JobBasicLimitInformation
    {
        public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass, SchedulingClass;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters { public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount, ReadTransferCount, WriteTransferCount, OtherTransferCount; }
    [StructLayout(LayoutKind.Sequential)]
    private struct JobExtendedLimitInformation
    {
        public JobBasicLimitInformation BasicLimitInformation;
        public IoCounters IoInfo;
        public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateJobObject(IntPtr attributes, string? name);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetInformationJobObject(SafeFileHandle job, int infoClass, IntPtr info, uint length);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AssignProcessToJobObject(SafeFileHandle job, IntPtr process);

    private static void Close(Session? session)
    {
        lock (Sync)
        {
            if (session != null && ReferenceEquals(current, session)) { current = null; session.Dispose(); }
        }
    }
    public static void Shutdown()
    {
        Idle.Change(Timeout.Infinite, Timeout.Infinite);
        lock (Sync) { generation++; CloseCurrent(); }
    }

    private static void CloseCurrent()
    {
        var session = current;
        current = null;
        session?.Dispose();
    }
}

