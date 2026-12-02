using System;
using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Kestrel;

public sealed class RadioAudio : IDisposable
{
    private readonly object gate = new();
    private readonly string directory = Path.Combine(AppContext.BaseDirectory, "audio");
    private Task pending = Task.CompletedTask;
    private bool disposed;
    private bool muted = true;
    private bool musicMuted = true;
    private Wave? room;
    private Wave? music;
    private string musicFile = "music.wav";
    private Wave? transmit;
    private Wave? reply;
    private Wave? discovery;

    public RadioAudio(bool muted, bool musicMuted)
    {
        SetMuted(muted);
        SetMusicMuted(musicMuted);
    }

    public void SetMuted(bool value) => Queue(() =>
    {
        if (muted == value)
            return;

        muted = value;
        if (muted)
        {
            room?.Stop();
            transmit?.Stop();
            reply?.Stop();
            discovery?.Stop();
        }
        else
        {
            room ??= Wave.Open(Path.Combine(directory, "room.wav"), loop: true);
            room?.Play();
        }
    });

    public void SetMusicMuted(bool value) => Queue(() =>
    {
        if (musicMuted == value)
            return;

        musicMuted = value;
        if (musicMuted)
            music?.Stop();
        else
        {
            music ??= Wave.Open(Path.Combine(directory, musicFile), loop: true);
            music?.Play();
        }
    });

    internal static string SelectMusic(string? caseId, Func<string, bool> exists)
    {
        string file = caseId switch
        {
            CaseIds.Case02 or CaseIds.Extra02 => "music-records.wav",
            CaseIds.Case03 or CaseIds.Extra03 => "music-shutdown.wav",
            CaseIds.Case04 or CaseIds.Extra04 => "music-finale.wav",
            _ => "music.wav"
        };
        return exists(file) ? file : "music.wav";
    }

    internal void SetCase(string? caseId) => Queue(() =>
    {
        string file = SelectMusic(caseId, name => File.Exists(Path.Combine(directory, name)));
        if (file == musicFile) return;
        var next = musicMuted ? null : Wave.Open(Path.Combine(directory, file), loop: true);
        if (!musicMuted && next == null) return;
        var previous = music;
        previous?.Stop();
        next?.Play();
        music = next;
        musicFile = file;
        previous?.Dispose();
    });

    public void Transmit() => Queue(() => Play(ref transmit, "transmit.wav"));
    public void Reply() => Queue(() => Play(ref reply, "reply.wav"));
    public void Discovery() => Queue(() => Play(ref discovery, "discovery.wav"));

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
                return;

            disposed = true;
            Schedule(() =>
            {
                room?.Dispose();
                music?.Dispose();
                transmit?.Dispose();
                reply?.Dispose();
                discovery?.Dispose();
            });
        }
    }

    private void Play(ref Wave? sound, string filename)
    {
        if (muted)
            return;

        sound ??= Wave.Open(Path.Combine(directory, filename), loop: false);
        sound?.Play();
    }

    private void Queue(Action action)
    {
        lock (gate)
        {
            if (!disposed)
                Schedule(action);
        }
    }

    private void Schedule(Action action) =>
        pending = pending.ContinueWith(_ => action(), TaskScheduler.Default);

    private sealed class Wave : IDisposable
    {
        private const uint LoopFlags = 0x0000000C;
        private static readonly uint HeaderSize = (uint)Marshal.SizeOf<WaveHeader>();
        private readonly IntPtr device;
        private readonly IntPtr header;
        private readonly IntPtr data;

        private Wave(IntPtr device, IntPtr header, IntPtr data)
        {
            this.device = device;
            this.header = header;
            this.data = data;
        }

        public static Wave? Open(string path, bool loop)
        {
            byte[] file;
            try { file = File.ReadAllBytes(path); }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }

            if (file.Length < 12 || !file.AsSpan(0, 4).SequenceEqual("RIFF"u8)
                || !file.AsSpan(8, 4).SequenceEqual("WAVE"u8))
                return null;

            byte[]? format = null;
            int sampleOffset = 0;
            int sampleLength = 0;
            for (int offset = 12; offset <= file.Length - 8;)
            {
                var tag = file.AsSpan(offset, 4);
                uint length = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(offset + 4, 4));
                offset += 8;
                if (length > file.Length - offset)
                    return null;

                if (tag.SequenceEqual("fmt "u8) && length is >= 16 and <= 256)
                {
                    format = new byte[Math.Max(18, (int)length)];
                    file.AsSpan(offset, (int)length).CopyTo(format);
                }
                else if (tag.SequenceEqual("data"u8))
                {
                    sampleOffset = offset;
                    sampleLength = (int)length;
                }

                offset += (int)length;
                if ((length & 1) != 0 && offset < file.Length)
                    offset++;
            }

            if (format is null || sampleLength == 0
                || BinaryPrimitives.ReadUInt16LittleEndian(format.AsSpan(16)) > format.Length - 18
                || waveOutOpen(out IntPtr device, uint.MaxValue,
                format, IntPtr.Zero, IntPtr.Zero, 0) != 0)
                return null;

            IntPtr data = IntPtr.Zero;
            IntPtr header = IntPtr.Zero;
            bool prepared = false;
            try
            {
                data = Marshal.AllocHGlobal(sampleLength);
                header = Marshal.AllocHGlobal((int)HeaderSize);
                Marshal.Copy(file, sampleOffset, data, sampleLength);
                Marshal.StructureToPtr(new WaveHeader
                {
                    Data = data,
                    BufferLength = (uint)sampleLength,
                    Flags = loop ? LoopFlags : 0,
                    Loops = loop ? uint.MaxValue : 0
                }, header, false);

                var wave = new Wave(device, header, data);
                prepared = waveOutPrepareHeader(device, header, HeaderSize) == 0;
                return prepared ? wave : null;
            }
            finally
            {
                if (!prepared)
                {
                    waveOutClose(device);
                    Marshal.FreeHGlobal(header);
                    Marshal.FreeHGlobal(data);
                }
            }
        }

        public void Play()
        {
            Stop();
            waveOutWrite(device, header, HeaderSize);
        }

        public void Stop() => waveOutReset(device);

        public void Dispose()
        {
            Stop();
            if (waveOutUnprepareHeader(device, header, HeaderSize) != 0)
                // The driver may still hold these addresses.
                return;

            waveOutClose(device);
            Marshal.FreeHGlobal(header);
            Marshal.FreeHGlobal(data);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WaveHeader
        {
            public IntPtr Data;
            public uint BufferLength;
            public uint BytesRecorded;
            public UIntPtr User;
            public uint Flags;
            public uint Loops;
            public IntPtr Next;
            public UIntPtr Reserved;
        }

        [DllImport("winmm.dll")]
        private static extern uint waveOutOpen(out IntPtr device, uint id, byte[] format,
            IntPtr callback, IntPtr instance, uint flags);

        [DllImport("winmm.dll")]
        private static extern uint waveOutPrepareHeader(IntPtr device, IntPtr header, uint size);

        [DllImport("winmm.dll")]
        private static extern uint waveOutWrite(IntPtr device, IntPtr header, uint size);

        [DllImport("winmm.dll")]
        private static extern uint waveOutReset(IntPtr device);

        [DllImport("winmm.dll")]
        private static extern uint waveOutUnprepareHeader(IntPtr device, IntPtr header, uint size);

        [DllImport("winmm.dll")]
        private static extern uint waveOutClose(IntPtr device);
    }
}
