// Reads the default microphone with winmm and keeps only one loudness value per 100 ms.
// The audio itself never leaves this class: it is overwritten in memory and never saved or sent.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Shush
{
    class Microphone : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct WAVEFORMATEX { public ushort wFormatTag, nChannels; public uint nSamplesPerSec, nAvgBytesPerSec; public ushort nBlockAlign, wBitsPerSample, cbSize; }
        [StructLayout(LayoutKind.Sequential)]
        struct WAVEHDR { public IntPtr lpData; public uint dwBufferLength, dwBytesRecorded; public IntPtr dwUser; public uint dwFlags, dwLoops; public IntPtr lpNext, reserved; }

        [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h, int dev, ref WAVEFORMATEX f, IntPtr cb, IntPtr inst, int flags);
        [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);

        const int WAVE_MAPPER = -1, WHDR_DONE = 1, SampleRate = 16000, Block = SampleRate / NoiseMonitor.BlocksPerSecond;
        IntPtr handle = IntPtr.Zero;
        readonly List<IntPtr> headers = new List<IntPtr>();
        readonly int headerSize = Marshal.SizeOf(typeof(WAVEHDR));
        public bool IsOpen { get { return handle != IntPtr.Zero; } }

        public bool Open()
        {
            Close();
            var f = new WAVEFORMATEX { wFormatTag = 1, nChannels = 1, nSamplesPerSec = SampleRate, wBitsPerSample = 16, nBlockAlign = 2, nAvgBytesPerSec = SampleRate * 2 };
            if (waveInOpen(out handle, WAVE_MAPPER, ref f, IntPtr.Zero, IntPtr.Zero, 0) != 0) { handle = IntPtr.Zero; return false; }
            for (int i = 0; i < 6; i++)
            {
                var hd = new WAVEHDR { lpData = Marshal.AllocHGlobal(Block * 2), dwBufferLength = Block * 2 };
                IntPtr p = Marshal.AllocHGlobal(headerSize);
                Marshal.StructureToPtr(hd, p, false);
                waveInPrepareHeader(handle, p, headerSize);
                waveInAddBuffer(handle, p, headerSize);
                headers.Add(p);
            }
            waveInStart(handle);
            return true;
        }

        /// Loudness in dBFS of every block that has filled up since the last call.
        public List<double> Read()
        {
            var levels = new List<double>();
            if (!IsOpen) return levels;
            foreach (IntPtr p in headers)
            {
                var hd = (WAVEHDR)Marshal.PtrToStructure(p, typeof(WAVEHDR));
                if ((hd.dwFlags & WHDR_DONE) == 0) continue;
                int n = (int)hd.dwBytesRecorded / 2;
                if (n > 0)
                {
                    var samples = new short[n];
                    Marshal.Copy(hd.lpData, samples, 0, n);
                    levels.Add(NoiseMonitor.Loudness(samples));
                }
                hd.dwFlags &= ~(uint)WHDR_DONE; hd.dwBytesRecorded = 0;
                Marshal.StructureToPtr(hd, p, false);
                waveInAddBuffer(handle, p, headerSize);
            }
            return levels;
        }

        public void Close()
        {
            if (handle != IntPtr.Zero)
            {
                waveInReset(handle);
                foreach (IntPtr p in headers)
                {
                    waveInUnprepareHeader(handle, p, headerSize);
                    var hd = (WAVEHDR)Marshal.PtrToStructure(p, typeof(WAVEHDR));
                    Marshal.FreeHGlobal(hd.lpData); Marshal.FreeHGlobal(p);
                }
                waveInClose(handle);
            }
            headers.Clear(); handle = IntPtr.Zero;
        }
        public void Dispose() { Close(); }
    }
}
