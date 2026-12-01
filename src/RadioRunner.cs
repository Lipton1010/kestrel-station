using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace Kestrel;

public sealed record RunResult(string Output, string Error, bool Success, bool Stopped);

public sealed class RadioRunner : IDisposable
{
    private const int StreamLimit = 65_536;
    private const string Truncated = "\n[Output truncated]\n";
    private static readonly Encoding Utf8 = new UTF8Encoding(false);

    private readonly object gate = new();
    private Process? activeProcess;
    private Task pendingInput = Task.CompletedTask;
    private bool stopped;
    private bool disposed;

    public async Task<RunResult> RunAsync(string source, Action<string> stdoutChunk, bool closeInput = false)
    {
        string python = Path.Combine(AppContext.BaseDirectory, "python", "python.exe");
        string script = Path.Combine(Path.GetTempPath(), $"kestrel-{Guid.NewGuid():N}.py");
        var startInfo = new ProcessStartInfo(python)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = Utf8,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8
        };
        startInfo.ArgumentList.Add("-u");
        startInfo.ArgumentList.Add("-X");
        startInfo.ArgumentList.Add("utf8");
        startInfo.ArgumentList.Add(script);

        using var process = new Process { StartInfo = startInfo };
        var output = new StringBuilder();
        var error = new StringBuilder();
        bool scriptCreated = false;
        try
        {
            lock (gate)
            {
                ObjectDisposedException.ThrowIf(disposed, this);
                if (activeProcess is not null)
                    return new RunResult("", "A Python program is already running.", false, false);
                if (!File.Exists(python))
                    return new RunResult("", $"Bundled Python is missing at {python}.", false, false);

                using (var scriptFile = new FileStream(script, FileMode.CreateNew, FileAccess.Write))
                {
                    scriptCreated = true;
                    using var writer = new StreamWriter(scriptFile, Utf8);
                    writer.Write(source);
                }

                process.Start();
                if (closeInput) process.StandardInput.Close();
                activeProcess = process;
                pendingInput = Task.CompletedTask;
                stopped = false;
            }

            await Task.WhenAll(
                ReadAsync(process.StandardOutput, output, stdoutChunk),
                ReadAsync(process.StandardError, error, null),
                process.WaitForExitAsync()).ConfigureAwait(false);

            lock (gate)
                return new RunResult(output.ToString(), FormatError(error, script), !stopped && process.ExitCode == 0, stopped);
        }
        catch (Exception ex) when (ex is IOException or Win32Exception or UnauthorizedAccessException)
        {
            lock (gate)
                return new RunResult(output.ToString(), FormatError(error.AppendLine(ex.Message), script), false, activeProcess == process && stopped);
        }
        finally
        {
            lock (gate)
            {
                if (activeProcess == process)
                {
                    StopLocked();
                    activeProcess = null;
                    pendingInput = Task.CompletedTask;
                }
            }

            if (scriptCreated)
                File.Delete(script);
        }
    }

    private static string FormatError(StringBuilder error, string script) =>
        error.ToString().Replace(script, "radio_script.py", StringComparison.OrdinalIgnoreCase);

    public void SendInput(string text)
    {
        lock (gate)
        {
            if (activeProcess is { HasExited: false } process && !stopped)
                pendingInput = WriteInputAsync(pendingInput, process.StandardInput, text);
        }
    }

    public void Stop()
    {
        lock (gate)
            StopLocked();
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            StopLocked();
        }
    }

    private void StopLocked()
    {
        if (activeProcess is not { HasExited: false } process)
            return;

        try
        {
            process.Kill(entireProcessTree: true);
            stopped = true;
        }
        catch (InvalidOperationException)
        {
            // The process exited while Stop was being requested.
        }
    }

    private static async Task WriteInputAsync(Task previous, StreamWriter writer, string text)
    {
        try
        {
            await previous.ConfigureAwait(false);
            await writer.WriteLineAsync(text).ConfigureAwait(false);
            await writer.FlushAsync().ConfigureAwait(false);
        }
        catch (IOException)
        {
            // The program can exit while an input line is being sent.
        }
        catch (ObjectDisposedException)
        {
            // The run has already cleaned up the input stream.
        }
    }

    private static async Task ReadAsync(StreamReader reader, StringBuilder target, Action<string>? onChunk)
    {
        var buffer = new char[1024];
        int count;
        while ((count = await reader.ReadAsync(buffer.AsMemory()).ConfigureAwait(false)) != 0)
        {
            if (target.Length > StreamLimit)
                continue;

            int accepted = Math.Min(count, StreamLimit - target.Length);
            if (accepted > 0)
            {
                target.Append(buffer, 0, accepted);
                onChunk?.Invoke(new string(buffer, 0, accepted));
            }

            if (accepted < count)
            {
                target.Append(Truncated);
                onChunk?.Invoke(Truncated);
            }
        }
    }
}
