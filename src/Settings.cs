using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Shush
{
    /// A part of the day with its own limit. Times are minutes since midnight.
    class Period
    {
        public int From, To, Limit; public bool Night;
        public string Name { get { return string.Format("{0:D2}:{1:D2}-{2:D2}:{3:D2}", From / 60, From % 60, To / 60, To % 60); } }
        public bool Contains(int minute) { return From < To ? minute >= From && minute < To : minute >= From || minute < To; }
    }

    class Settings
    {
        public static string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Shush");
        static string FilePath { get { return Path.Combine(Folder, "settings.ini"); } }
        public const string DefaultPeriods = "08:00-20:00=75\n20:00-22:00=68\n22:00-08:00=60 night";

        public List<Period> Periods = ParsePeriods(DefaultPeriods);
        public double Calibration = 100;  // dBFS + calibration = roughly dB
        public double SecondsAbove = 1.5; // how long it must be too loud
        public int PauseSeconds = 8;      // between the end of a warning and the next one
        public bool Speak = true;
        public int Volume = 100;          // of the warning, in percent
        public string Language = "auto";
        public string PinHash = "";       // empty: no PIN

        public static Settings Load()
        {
            var s = new Settings();
            if (!File.Exists(FilePath)) return s;
            var periods = new StringBuilder();
            foreach (string raw in File.ReadAllLines(FilePath, Encoding.UTF8))
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (line.StartsWith("#") || eq < 0) continue;
                string k = line.Substring(0, eq).Trim().ToLowerInvariant(), v = line.Substring(eq + 1).Trim();
                double d; int i;
                bool number = double.TryParse(v.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out d) && !double.IsNaN(d);
                bool whole = int.TryParse(v, out i);
                if (k == "calibration" && number) s.Calibration = Clamp(d, 40, 160);
                else if (k == "seconds_above" && number) s.SecondsAbove = Clamp(d, 0.3, 10);
                else if (k == "pause_seconds" && whole) s.PauseSeconds = (int)Clamp(i, 3, 600);
                else if (k == "speak") s.Speak = v != "0";
                else if (k == "volume" && whole) s.Volume = (int)Clamp(i, 10, 100);
                else if (k == "language") s.Language = v;
                else if (k == "pin") s.PinHash = v;
                else if (k == "period") periods.AppendLine(v);
            }
            var parsed = ParsePeriods(periods.ToString());
            if (parsed.Count > 0) s.Periods = parsed;
            return s;
        }

        public void Save()
        {
            Directory.CreateDirectory(Folder);
            var c = CultureInfo.InvariantCulture;
            var sb = new StringBuilder("# Shush settings\r\n");
            sb.AppendLine("calibration=" + Calibration.ToString(c));
            sb.AppendLine("seconds_above=" + SecondsAbove.ToString(c));
            sb.AppendLine("pause_seconds=" + PauseSeconds);
            sb.AppendLine("speak=" + (Speak ? "1" : "0"));
            sb.AppendLine("volume=" + Volume);
            sb.AppendLine("language=" + Language);
            sb.AppendLine("pin=" + PinHash);
            foreach (var p in Periods) sb.AppendLine("period=" + p.Name + "=" + p.Limit + (p.Night ? " night" : ""));
            File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8);
        }

        static double Clamp(double v, double min, double max) { return Math.Max(min, Math.Min(max, v)); }

        public string PeriodText()
        {
            return string.Join("\r\n", Periods.ConvertAll(p => p.Name + "=" + p.Limit + (p.Night ? " " + L.T("night") : "")).ToArray());
        }

        /// One period per line: "08:00-20:00=75", or "22:00-08:00=60 night". Lines that make no sense are skipped.
        public static List<Period> ParsePeriods(string text)
        {
            var list = new List<Period>();
            foreach (string raw in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string s = raw.Trim().ToLowerInvariant();
                int eq = s.IndexOf('='), dash = s.IndexOf('-'), from, to, limit;
                if (eq < 0 || dash < 0 || dash > eq) continue;
                string right = s.Substring(eq + 1);
                bool night = right.Contains("night") || right.Contains("gece");
                right = right.Replace("night", "").Replace("gece", "").Trim();
                if (Minute(s.Substring(0, dash), out from) && Minute(s.Substring(dash + 1, eq - dash - 1), out to)
                    && int.TryParse(right, out limit) && limit >= 30 && limit <= 120)
                    list.Add(new Period { From = from, To = to, Limit = limit, Night = night });
            }
            return list;
        }

        static bool Minute(string t, out int minute)
        {
            string[] p = t.Trim().Split(':', '.');
            int h = 0, m = 0; minute = 0;
            if (p.Length > 2 || !int.TryParse(p[0], out h) || (p.Length == 2 && !int.TryParse(p[1], out m))) return false;
            if (h < 0 || h > 24 || m < 0 || m > 59 || (h == 24 && m > 0)) return false;
            minute = (h * 60 + m) % (24 * 60);
            return true;
        }

        public Period At(DateTime t)
        {
            int minute = t.Hour * 60 + t.Minute;
            return Periods.Find(p => p.Contains(minute)) ?? Periods[Periods.Count - 1];
        }

        // The PIN only keeps kids out of the settings window. Anyone who can delete settings.ini can reset it.
        public void SetPin(string pin)
        {
            if (pin.Length == 0) { PinHash = ""; return; }
            var salt = new byte[16];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(salt);
            PinHash = Convert.ToBase64String(salt) + ":" + Hash(pin, salt);
        }
        public bool CheckPin(string pin)
        {
            if (PinHash.Length == 0) return true;
            try { string[] p = PinHash.Split(':'); return p.Length == 2 && Hash(pin, Convert.FromBase64String(p[0])) == p[1]; }
            catch (FormatException) { return false; }
        }
        static string Hash(string pin, byte[] salt)
        {
            using (var h = new Rfc2898DeriveBytes(pin, salt, 50000)) return Convert.ToBase64String(h.GetBytes(20));
        }
    }
}
