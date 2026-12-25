// Decides when it is too loud. No microphone, windows or sound in here, so it can be tested.
using System;
using System.Collections.Generic;

namespace Shush
{
    class NoiseMonitor
    {
        public const int BlocksPerSecond = 10;
        public const double Silence = -120;

        public double LastDbfs = Silence;
        readonly Queue<double> window = new Queue<double>(); // energy of the latest blocks
        readonly List<DateTime> warnings = new List<DateTime>();
        DateTime quietUntil = DateTime.MinValue;

        /// RMS loudness of a block relative to full scale; 0 is the loudest possible.
        public static double Loudness(short[] samples)
        {
            double mean = 0, sum = 0;
            foreach (short s in samples) mean += s;
            mean /= samples.Length; // remove the DC offset
            foreach (short s in samples) sum += (s - mean) * (s - mean);
            double rms = Math.Sqrt(sum / samples.Length);
            return rms < 1e-9 ? Silence : 20 * Math.Log10(rms / 32768.0);
        }

        public double SecondsUntilReady(DateTime now) { return Math.Max(0, (quietUntil - now).TotalSeconds); }

        /// Returns 0, or the warning level: 1 friendly, 2 serious, 3 last warning (1st, 2nd, 3rd+ within 10 minutes).
        /// While a warning is being spoken nothing counts, and the pause starts when it ends.
        public int Feed(IEnumerable<double> dbfs, DateTime now, Settings s, bool speaking, out double average)
        {
            int size = Math.Max(1, (int)Math.Round(s.SecondsAbove * BlocksPerSecond));
            foreach (double v in dbfs)
            {
                LastDbfs = v;
                window.Enqueue(Math.Pow(10, v / 10));
                while (window.Count > size) window.Dequeue();
            }
            average = 0;
            if (speaking) { quietUntil = now.AddSeconds(s.PauseSeconds); window.Clear(); return 0; }
            if (window.Count == 0) return 0;
            double sum = 0; foreach (double v in window) sum += v;
            average = 10 * Math.Log10(Math.Max(sum / window.Count, 1e-12)) + s.Calibration;
            if (window.Count < size || average < s.At(now).Limit || SecondsUntilReady(now) > 0) return 0;

            warnings.Add(now);
            warnings.RemoveAll(w => (now - w).TotalMinutes > 10);
            quietUntil = now.AddSeconds(s.PauseSeconds);
            window.Clear(); // the next warning needs fresh measurements
            return Math.Min(3, warnings.Count);
        }
    }
}
