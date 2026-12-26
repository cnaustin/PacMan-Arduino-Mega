using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace PacManConsole {
    /// <summary>Synthesizes and streams 16-bit PCM arcade audio via winmm waveOut.</summary>
    public sealed class PacManSoundEngine : IDisposable {
        private const int Rate = 22050;

        [StructLayout(LayoutKind.Sequential)]
        private struct WaveFormatEx {
            public ushort wFormatTag, nChannels;
            public uint nSamplesPerSec, nAvgBytesPerSec;
            public ushort nBlockAlign, wBitsPerSample, cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WaveHdr {
            public IntPtr lpData;
            public uint dwBufferLength, dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags, dwLoops;
            public IntPtr lpNext, reserved;
        }

        [DllImport("winmm.dll")] private static extern int waveOutOpen(out IntPtr h, int id, ref WaveFormatEx fmt, IntPtr cb, IntPtr inst, uint flags);
        [DllImport("winmm.dll")] private static extern int waveOutPrepareHeader(IntPtr h, ref WaveHdr hdr, int sz);
        [DllImport("winmm.dll")] private static extern int waveOutWrite(IntPtr h, ref WaveHdr hdr, int sz);
        [DllImport("winmm.dll")] private static extern int waveOutUnprepareHeader(IntPtr h, ref WaveHdr hdr, int sz);
        [DllImport("winmm.dll")] private static extern int waveOutReset(IntPtr h);
        [DllImport("winmm.dll")] private static extern int waveOutClose(IntPtr h);

        private static readonly byte[] Intro = BuildPcm(new (double, int)[] {
            (493.88,125),(987.77,125),(739.99,125),(622.25,125),(987.77,65),(739.99,185),(622.25,250),(0,125),
            (523.25,125),(1046.50,125),(783.99,125),(659.25,125),(1046.50,65),(783.99,185),(659.25,250),(0,125),
            (493.88,125),(987.77,125),(739.99,125),(622.25,125),(987.77,65),(739.99,185),(622.25,250),(0,125),
            (622.25,62),(659.25,62),(698.46,125),(698.46,62),(739.99,62),(783.99,125),(783.99,62),(830.61,62),(880,125),(987.77,260)
        }, 0.28);

        private static readonly byte[] Siren = BuildPcm(new (double, int)[] {
            (130.81,85),(146.83,85),(164.81,85),(185,85),(207.65,85),(185,85),(164.81,85),(146.83,85)
        }, 0.14);

        private static readonly byte[] Waka1 = BuildPcm(new (double, int)[] { (380,45),(520,55) }, 0.28);
        private static readonly byte[] Waka2 = BuildPcm(new (double, int)[] { (520,45),(340,55) }, 0.28);
        private static readonly byte[] Power = BuildPcm(new (double, int)[] { (523.25,50),(659.25,50),(783.99,50),(1046.5,100) }, 0.30);
        private static readonly byte[] Death = BuildPcm(new (double, int)[] {
            (987.77,80),(932.33,80),(880,80),(830.61,80),(783.99,80),(698.46,80),(622.25,80),(523.25,110),(392,130),(261.63,220)
        }, 0.32);

        private readonly object sync = new();
        private readonly AutoResetEvent wake = new(false);
        private byte[]? nextClip;
        private bool abort, closing, active, muted, init, flip, gameOver;
        private ushort lastScore;
        private byte lastLives = 3;

        /// <summary>Initializes the sound engine and starts the background audio thread.</summary>
        public PacManSoundEngine() {
            new Thread(Loop) { IsBackground = true }.Start();
        }

        /// <summary>Gets or sets whether audio output is muted.</summary>
        public bool IsMuted { get => muted; set { muted = value; if (muted) StopAll(); } }

        /// <summary>Plays the 1980 arcade opening jingle.</summary>
        public void PlayIntroJingle() {
            lock (sync) { active = true; gameOver = false; nextClip = Intro; abort = true; }
            wake.Set();
        }

        /// <summary>Triggers arcade sound effects from incoming telemetry updates.</summary>
        public void ProcessTelemetry(byte vmState, ushort score, byte lives, byte flags) {
            if (muted || !active) return;

            if (!init) {
                lastScore = score;
                lastLives = lives;
                gameOver = (lives == 0 || vmState == 0x03);
                init = true;
                return;
            }

            // New game started after Game Over or reset (Enter / Space)
            if (lives > 0 && (gameOver || (score == 0 && lastScore > 0))) {
                lastScore = score;
                lastLives = lives;
                PlayIntroJingle();
                return;
            }

            // Any life loss (3->2, 2->1, or final 1->0)
            if (lives < lastLives) {
                lastLives = lives;
                lastScore = score;
                lock (sync) {
                    gameOver = (lives == 0 || vmState == 0x03);
                    nextClip = Death;
                    abort = true;
                }
                wake.Set();
                return;
            }

            if (lives == 0 || vmState == 0x03) {
                lock (sync) gameOver = true;
                return;
            }

            if (score > lastScore) {
                int d = score - lastScore;
                lastScore = score;
                if (d >= 50) Queue(Power, true);
                else { flip = !flip; Queue(flip ? Waka1 : Waka2, false); }
                return;
            }

            lastScore = score;
            lastLives = lives;
        }

        /// <summary>
        /// Executes <see cref="Queue"/>.
        /// </summary>
        /// <param name="pcm">The pcm parameter.</param>
        /// <param name="force">The force parameter.</param>
        private void Queue(byte[] pcm, bool force) {
            lock (sync) {
                if (!force && ReferenceEquals(nextClip, Intro)) return;
                nextClip = pcm;
                if (force) abort = true;
            }
            wake.Set();
        }

        /// <summary>Stops active audio playback and resets tracking state.</summary>
        public void StopAll() {
            lock (sync) { active = false; init = false; gameOver = false; nextClip = null; abort = true; }
            wake.Set();
        }

        /// <summary>
        /// Executes <see cref="Loop"/>.
        /// </summary>
        private void Loop() {
            var fmt = new WaveFormatEx { wFormatTag = 1, nChannels = 1, nSamplesPerSec = Rate, wBitsPerSample = 16, nBlockAlign = 2, nAvgBytesPerSec = Rate * 2 };
            if (waveOutOpen(out IntPtr h, -1, ref fmt, IntPtr.Zero, IntPtr.Zero, 0) != 0) return;
            try {
                while (!closing) {
                    byte[]? clip = null;
                    lock (sync) {
                        abort = false;
                        if (active && !muted) {
                            if (nextClip != null) { clip = nextClip; nextClip = null; }
                            else if (!gameOver) clip = Siren;
                        }
                    }
                    if (clip == null) { wake.WaitOne(100); continue; }
                    Play(h, clip);
                }
            } finally { waveOutReset(h); waveOutClose(h); }
        }

        /// <summary>
        /// Executes <see cref="Play"/>.
        /// </summary>
        /// <param name="h">The h parameter.</param>
        /// <param name="pcm">The pcm parameter.</param>
        private void Play(IntPtr h, byte[] pcm) {
            var pin = GCHandle.Alloc(pcm, GCHandleType.Pinned);
            try {
                var hdr = new WaveHdr { lpData = pin.AddrOfPinnedObject(), dwBufferLength = (uint)pcm.Length };
                int sz = Marshal.SizeOf<WaveHdr>();
                if (waveOutPrepareHeader(h, ref hdr, sz) != 0) return;
                waveOutWrite(h, ref hdr, sz);
                while ((hdr.dwFlags & 1) == 0 && !closing) {
                    bool stop;
                    lock (sync) stop = abort || !active || muted || (ReferenceEquals(pcm, Siren) && (nextClip != null || gameOver));
                    if (stop) { waveOutReset(h); break; }
                    Thread.Sleep(10);
                }
                waveOutUnprepareHeader(h, ref hdr, sz);
            } finally { pin.Free(); }
        }

        /// <summary>
        /// Executes <see cref="BuildPcm"/>.
        /// </summary>
        /// <param name="f">The f parameter.</param>
        /// <param name="ms">The ms parameter.</param>
        /// <returns>The resulting value.</returns>
        private static byte[] BuildPcm((double f, int ms)[] notes, double vol) {
            int total = 0;
            foreach (var n in notes) total += (Rate * n.ms) / 1000;
            byte[] buf = new byte[total * 2];
            int idx = 0;
            foreach (var (f, ms) in notes) {
                int cnt = (Rate * ms) / 1000, fade = Math.Min(80, cnt / 6);
                for (int i = 0; i < cnt; i++) {
                    short s = 0;
                    if (f > 0) {
                        double p = 2 * Math.PI * f * i / Rate;
                        double w = 0.65 * (Math.Sin(p) >= 0 ? 1 : -1) + 0.35 * Math.Sin(p);
                        double e = i < fade ? (double)i / fade : (i > cnt - fade ? (double)(cnt - i) / fade : 1);
                        s = (short)(w * e * vol * short.MaxValue);
                    }
                    buf[idx++] = (byte)(s & 0xFF);
                    buf[idx++] = (byte)(s >> 8);
                }
            }
            return buf;
        }

        /// <summary>Releases background audio resources.</summary>
        public void Dispose() { closing = true; StopAll(); }
    }
}
