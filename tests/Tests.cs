// Run with test.bat. Uses a temporary folder and simulated sound; never touches the microphone or your settings.
// "Tests.exe --screenshots folder" draws the windows with made-up data for the README.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Shush
{
    static class Tests
    {
        static int failed, passed;
        static void Check(string what, bool ok) { if (ok) passed++; else { failed++; Console.WriteLine("FAILED: " + what); } }
        static IEnumerable<double> Blocks(double dbfs, int n) { return Enumerable.Repeat(dbfs, n); }

        [STAThread]
        static int Main(string[] args)
        {
            Settings.Folder = Path.Combine(Path.GetTempPath(), "shush-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                if (args.Length == 2 && args[0] == "--screenshots") { Screenshots(args[1]); return 0; }
                Loudness(); Warnings(); Periods(); SavedSettings(); Pins(); AllMessages(); Translations(args[0]); Sounds(); WindowsOpen();
            }
            finally { if (Directory.Exists(Settings.Folder)) Directory.Delete(Settings.Folder, true); }
            Console.WriteLine("{0} passed, {1} failed", passed, failed);
            return failed == 0 ? 0 : 1;
        }

        static void Loudness()
        {
            var sine = new short[1600]; for (int i = 0; i < sine.Length; i++) sine[i] = (short)(32767 * Math.Sin(2 * Math.PI * 100 * i / 16000));
            Check("full scale sine is -3 dBFS", Math.Abs(NoiseMonitor.Loudness(sine) + 3.01) < .05);
            Check("ten times quieter is 20 dB less", Math.Abs(NoiseMonitor.Loudness(sine.Select(s => (short)(s / 10)).ToArray()) + 23.01) < .05);
            Check("a constant offset is silence", NoiseMonitor.Loudness(Enumerable.Repeat((short)5000, 1600).ToArray()) == NoiseMonitor.Silence);
        }

        static void Warnings()
        {
            var s = new Settings(); var m = new NoiseMonitor(); double avg; var t = new DateTime(2026, 1, 1, 12, 0, 0); // limit 75 = -25 dBFS
            Check("quiet", m.Feed(Blocks(-40, 50), t, s, false, out avg) == 0 && Math.Abs(avg - 60) < .01);
            m = new NoiseMonitor();
            Check("1 second is too short", m.Feed(Blocks(-20, 10), t, s, false, out avg) == 0);
            Check("1.5 seconds warns", m.Feed(Blocks(-20, 5), t, s, false, out avg) == 1 && Math.Abs(avg - 80) < .01);
            Check("nothing while speaking", m.Feed(Blocks(-10, 50), t.AddSeconds(5), s, true, out avg) == 0);
            Check("pause starts after speaking", m.Feed(Blocks(-10, 50), t.AddSeconds(12), s, false, out avg) == 0 && Math.Abs(m.SecondsUntilReady(t.AddSeconds(12)) - 1) < .01);
            Check("second", m.Feed(Blocks(-20, 15), t.AddSeconds(14), s, false, out avg) == 2);
            Check("third", m.Feed(Blocks(-20, 15), t.AddSeconds(30), s, false, out avg) == 3);
            Check("stays at three", m.Feed(Blocks(-20, 15), t.AddSeconds(60), s, false, out avg) == 3);
            Check("friendly again after 10 minutes", m.Feed(Blocks(-20, 15), t.AddMinutes(20), s, false, out avg) == 1);
            Check("one shout is averaged out", new NoiseMonitor().Feed(Blocks(-60, 14).Concat(Blocks(-18, 1)), t, s, false, out avg) == 0);
            Check("night limit is lower", new NoiseMonitor().Feed(Blocks(-35, 15), t.AddHours(12), s, false, out avg) == 1);
        }

        static void Periods()
        {
            var s = new Settings();
            Func<int, int, int> limit = (h, m) => s.At(new DateTime(2026, 1, 1, h, m, 0)).Limit;
            Check("periods", limit(8, 0) == 75 && limit(19, 59) == 75 && limit(20, 0) == 68 && limit(22, 0) == 60 && limit(7, 59) == 60);
            Check("night in both languages", Settings.ParsePeriods("22:00-08:00=60 gece\n22:00-08:00=60 night").All(p => p.Night));
            Check("nonsense is skipped", Settings.ParsePeriods("x\n25:00-08:00=60\n08:00-09:70=60\n08:00-09:00=999\n08:00=5-7\n8-9=70").Count == 1);
            Check("whole day", Settings.ParsePeriods("00:00-24:00=70")[0].Contains(0) && Settings.ParsePeriods("00:00-24:00=70")[0].Contains(1439));
        }

        static void SavedSettings()
        {
            var s = new Settings { Calibration = 92.5, SecondsAbove = 2.5, PauseSeconds = 30, Speak = false, Volume = 40, Language = "tr" };
            s.Periods = Settings.ParsePeriods("10:00-11:00=81\n11:00-10:00=50 night"); s.SetPin("4711"); s.Save();
            var r = Settings.Load();
            Check("settings survive", r.Calibration == 92.5 && r.SecondsAbove == 2.5 && r.PauseSeconds == 30 && !r.Speak && r.Volume == 40 && r.Language == "tr" && r.PeriodText() == s.PeriodText() && r.CheckPin("4711"));
            File.WriteAllText(Path.Combine(Settings.Folder, "settings.ini"), "calibration=NaN\npause_seconds=-5\nvolume=900\nperiod=junk\n???");
            r = Settings.Load();
            Check("bad values are harmless", r.Calibration == 100 && r.PauseSeconds == 3 && r.Volume == 100 && r.Periods.Count == 3);
            File.Delete(Path.Combine(Settings.Folder, "settings.ini"));
        }

        static void Pins()
        {
            var s = new Settings();
            Check("no PIN by default", s.CheckPin("anything"));
            s.SetPin("0042");
            Check("PIN", s.CheckPin("0042") && !s.CheckPin("42") && !s.CheckPin("") && !s.PinHash.Contains("0042"));
            s.PinHash = "broken"; Check("a broken PIN stays locked", !s.CheckPin("broken"));
        }

        static void AllMessages()
        {
            foreach (string lang in new[] { "en", "tr" })
            {
                L.Current = lang; Messages.Load();
                var all = Messages.Parse(Messages.BuiltIn(lang));
                Check(lang + " has every level", new[] { "1", "2", "3", "N" }.All(k => all.ContainsKey(k) && all[k].Count > 1));
                string before = "";
                for (int i = 0; i < 50; i++) { string m = Messages.Pick(1, false); Check("no repeats", m != before); before = m; }
                Check("night", all["N"].Contains(Messages.Pick(2, true)) && all["3"].Contains(Messages.Pick(3, true)));
            }
            File.WriteAllText(Messages.CustomFile, "# mine\n3|Dad is coming!\nbroken\n1|\n");
            Messages.Load();
            Check("own messages replace a level", Messages.Pick(3, false) == "Dad is coming!" && Messages.Pick(1, false).Length > 5);
            File.Delete(Messages.CustomFile); L.Current = "en"; Messages.Load();
        }

        static void Translations(string root)
        {
            var used = new HashSet<string>();
            foreach (string f in Directory.GetFiles(Path.Combine(root, "src"), "*.cs"))
                foreach (Match m in Regex.Matches(File.ReadAllText(f), "(?:L\\.T|Row|AddButton|DarkButton)\\(\"((?:[^\"\\\\]|\\\\.)*)\"")) used.Add(m.Groups[1].Value.Replace("\\n", "\n").Replace("\\\"", "\""));
            foreach (string u in used.Except(L.Turkish.Keys)) Check("no Turkish for: " + u, false);
            foreach (string u in L.Turkish.Keys.Except(used)) Check("not used any more: " + u, false);
            foreach (var p in L.Turkish) Check("placeholders: " + p.Key, Holes(p.Key).SetEquals(Holes(p.Value)));
            Check("found the texts", used.Count > 40);
        }
        static HashSet<string> Holes(string s) { return new HashSet<string>(Regex.Matches(s, "\\{[^}]*\\}").Cast<Match>().Select(m => m.Value)); }

        static void Sounds()
        {
            byte[] loud = Speaker.Chime(false, 100), soft = Speaker.Chime(false, 20);
            Func<byte[], int> peak = w => { int p = 0; for (int i = 44; i + 1 < w.Length; i += 2) p = Math.Max(p, Math.Abs((int)BitConverter.ToInt16(w, i))); return p; };
            Check("valid wav", BitConverter.ToInt32(loud, 4) == loud.Length - 8 && BitConverter.ToInt32(loud, 40) == loud.Length - 44);
            Check("volume", peak(loud) > 5000 && Math.Abs(peak(soft) * 5 - peak(loud)) < 50);
        }

        static void WindowsOpen()
        {
            foreach (string lang in new[] { "en", "tr" })
                foreach (Form f in Build(lang)) using (f)
                {
                    f.CreateControl(); var handle = f.Handle;
                    foreach (Control c in f.Controls)
                        if (c.AutoSize && c.Visible) Check(lang + " fits: " + c.Text, c.Left + c.PreferredSize.Width <= f.ClientSize.Width);
                    foreach (Control c in f.Controls)
                        if (c is Label && !c.AutoSize && c.Dock == DockStyle.None) Check(lang + " fits: " + c.Text, TextRenderer.MeasureText(c.Text, c.Font, new Size(c.Width - 6, 0), TextFormatFlags.WordBreak).Height <= c.Height + 2);
                    foreach (Control c in f.Controls)
                        if (c is Button) Check(lang + " button fits: " + c.Text, TextRenderer.MeasureText(c.Text, c.Font).Width <= c.Width);
                }
        }

        static List<Form> Build(string lang)
        {
            var s = new Settings { Language = lang }; s.SetPin("1"); s.Save();
            var app = new App(true, false, true); var meter = new MeterWindow(app);
            for (int i = 0; i < 200; i++) meter.Update(48 + 9 * Math.Sin(i / 9.0) + 5 * Math.Sin(i / 2.3) + (i > 150 ? 24 * Math.Min(1, (i - 150) / 20.0) : 0));
            return new List<Form> { meter, new SettingsWindow(app), new WelcomeWindow(),
                new WarningWindow(Messages.Parse(Messages.BuiltIn(lang))["1"][0], 1, 81, 75), new WarningWindow(Messages.Parse(Messages.BuiltIn(lang))["2"][3], 2, 84, 75), new WarningWindow(Messages.Parse(Messages.BuiltIn(lang))["3"][0], 3, 88, 75) };
        }

        static void Screenshots(string folder)
        {
            Application.EnableVisualStyles();
            var names = new[] { "meter", "settings", "welcome", "warning1", "warning2", "warning3" };
            foreach (string lang in new[] { "en", "tr" })
            {
                int i = 0;
                foreach (Form f in Build(lang)) using (f)
                {
                    f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-3000, -3000); f.Show(); Application.DoEvents();
                    using (var b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(Point.Empty, f.Size)); b.Save(Path.Combine(folder, names[i++] + "-" + lang + ".png")); }
                }
            }
        }
    }
}
