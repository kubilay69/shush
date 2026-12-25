// Shush: a room noise meter that asks loud gamers, nicely, to be quieter.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

[assembly: AssemblyTitle("Shush")]
[assembly: AssemblyProduct("Shush")]
[assembly: AssemblyCompany("kubilay69")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace Shush
{
    class App : ApplicationContext
    {
        public readonly Settings Settings = Settings.Load();
        public static string HistoryFile { get { return Path.Combine(Settings.Folder, "history.txt"); } }
        public double LastDbfs { get { return monitor.LastDbfs; } }
        public double SecondsUntilReady { get { return monitor.SecondsUntilReady(DateTime.Now); } }
        public bool HasMicrophone { get { return demo || microphone.IsOpen; } }
        readonly bool demo;

        readonly NoiseMonitor monitor = new NoiseMonitor();
        readonly Microphone microphone = new Microphone();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Timer timer = new Timer { Interval = 50 };
        MeterWindow meter;
        DateTime lastData = DateTime.Now, lastSound = DateTime.Now, lastIcon = DateTime.MinValue;
        bool reportedSilence, settingsOpen; volatile bool reopen;
        int iconDb = -1;

        /// demoOnly: build the windows only, without microphone, tray icon or timers (for tests and screenshots).
        public App(bool hidden, bool installed, bool demoOnly)
        {
            L.Set(Settings.Language); Messages.Load();
            demo = demoOnly;
            meter = new MeterWindow(this);
            if (demo) return;

            BuildMenu();
            tray.Icon = DrawIcon(0, 75); tray.Text = L.T("Shush"); tray.Visible = true;
            tray.DoubleClick += delegate { OpenMeter(); };
            tray.BalloonTipClicked += delegate { if (reportedSilence) OpenMicrophoneSettings(); };
            timer.Tick += Tick;
            SystemEvents.PowerModeChanged += OnPower;

            if (!microphone.Open()) tray.ShowBalloonTip(8000, L.T("Shush"), L.T("The microphone could not be opened. Is one plugged in? I'll keep trying."), ToolTipIcon.Warning);
            else if (installed) tray.ShowBalloonTip(8000, L.T("Shush"), L.T("It is running. Look for the icon next to the clock."), ToolTipIcon.Info);
            timer.Start();
            if (!hidden) OpenMeter();
            if (!hidden && MicrophoneBlocked()) meter.BeginInvoke((Action)delegate
            {
                if (MessageBox.Show(meter, L.T("Windows doesn't let desktop apps use the microphone, so I can't hear anything.\n\nOn the next page, turn on \"Let desktop apps access your microphone\".\n\nOpen the page now?"),
                    L.T("Shush"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes) OpenMicrophoneSettings();
            });
        }

        void OnPower(object sender, PowerModeChangedEventArgs e) { if (e.Mode == PowerModes.Resume) reopen = true; }

        void BuildMenu()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add(L.T("Open the meter"), null, delegate { OpenMeter(); });
            menu.Items.Add(L.T("⚙ Settings"), null, delegate { OpenSettings(); });
            tray.ContextMenuStrip = menu;
        }

        static void OpenMicrophoneSettings() { try { Process.Start("ms-settings:privacy-microphone"); } catch (Exception) { } }
        static bool MicrophoneBlocked()
        {
            const string path = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";
            foreach (var place in new[] { Tuple.Create(Registry.LocalMachine, path), Tuple.Create(Registry.CurrentUser, path), Tuple.Create(Registry.CurrentUser, path + @"\NonPackaged") })
                using (var k = place.Item1.OpenSubKey(place.Item2))
                    if (k != null && string.Equals(k.GetValue("Value") as string, "Deny", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        void OpenMeter() { meter.Show(); meter.WindowState = FormWindowState.Normal; meter.Activate(); }

        public void OpenSettings()
        {
            if (settingsOpen) return;
            settingsOpen = true;
            try { if (AskPin()) using (var w = new SettingsWindow(this)) w.ShowDialog(); }
            finally { settingsOpen = false; }
        }

        public void SettingsChanged()
        {
            string before = L.Current;
            L.Set(Settings.Language); Messages.Load();
            if (L.Current == before) return;
            bool visible = meter.Visible;
            meter.Dispose(); meter = new MeterWindow(this); BuildMenu();
            if (visible) OpenMeter();
        }

        public bool AskPin()
        {
            if (Settings.PinHash.Length == 0) return true;
            using (var w = new Form { Text = L.T("PIN"), FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterScreen, ClientSize = new Size(260, 104), MaximizeBox = false, MinimizeBox = false, TopMost = true })
            {
                var box = new TextBox { Location = new Point(12, 36), Width = 236, UseSystemPasswordChar = true };
                var ok = new Button { Text = L.T("OK"), DialogResult = DialogResult.OK, Location = new Point(173, 68) };
                w.Controls.Add(new Label { Text = L.T("PIN for the settings:"), Location = new Point(12, 12), AutoSize = true });
                w.Controls.Add(box); w.Controls.Add(ok); w.AcceptButton = ok;
                if (w.ShowDialog() != DialogResult.OK) return false;
                if (Settings.CheckPin(box.Text.Trim())) return true;
                MessageBox.Show(L.T("Wrong PIN 🙂"), L.T("Shush"));
                return false;
            }
        }

        void Tick(object sender, EventArgs e)
        {
            DateTime now = DateTime.Now;
            if (reopen) { reopen = false; lastData = now; microphone.Open(); }
            var blocks = microphone.Read();
            if (blocks.Count == 0)
            {
                // unplugged, switched or not there at all: try again
                if ((now - lastData).TotalSeconds > 5) { lastData = now; microphone.Open(); meter.Invalidate(); }
                return;
            }
            lastData = now;
            Period period = Settings.At(now);
            double average;
            int level = monitor.Feed(blocks, now, Settings, Speaker.Busy, out average);
            double db = Math.Max(0, monitor.LastDbfs + Settings.Calibration);
            meter.Update(db);
            if (level > 0) Warn(level, average, period, false);

            // when the microphone is blocked Windows sends pure zeros
            if (monitor.LastDbfs > NoiseMonitor.Silence) lastSound = now;
            if (!reportedSilence && (now - lastSound).TotalSeconds > 15)
            {
                reportedSilence = true;
                tray.ShowBalloonTip(10000, L.T("The microphone seems silent 🎤"), L.T("Click here and turn on \"Let desktop apps access your microphone\"."), ToolTipIcon.Warning);
            }

            if ((now - lastIcon).TotalMilliseconds > 500 && (int)db != iconDb)
            {
                lastIcon = now; iconDb = (int)db;
                Icon old = tray.Icon;
                tray.Icon = DrawIcon(db, period.Limit);
                tray.Text = L.T("{0}: {1:0} dB (limit {2})", L.T("Shush"), db, period.Limit);
                DestroyIcon(old.Handle); old.Dispose();
            }
        }

        public void Warn(int level, double db, Period period, bool test)
        {
            string message = Messages.Pick(level, period.Night);
            new WarningWindow(message, level, db, period.Limit).Show();
            Speaker.Say(message, level, Settings.Volume, Settings.Speak);
            if (test) return;
            try
            {
                Directory.CreateDirectory(Settings.Folder);
                File.AppendAllText(HistoryFile, string.Format("{0:yyyy-MM-dd HH:mm:ss}  {1:0} dB  (> {2})  [{3}]  {4}\r\n", DateTime.Now, db, period.Limit, level, message), Encoding.UTF8);
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

        public static Icon DrawIcon(double db, int limit)
        {
            using (var bmp = new Bitmap(32, 32))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    Color c = db >= limit ? Color.FromArgb(225, 50, 50) : db >= limit - 6 ? Color.FromArgb(235, 150, 20) : Color.FromArgb(40, 160, 90);
                    using (var b = new SolidBrush(c)) g.FillEllipse(b, 0, 0, 31, 31);
                    using (var f = new Font("Segoe UI", 17f, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString(db <= 0 ? "dB" : ((int)Math.Min(99, db)).ToString(), f, Brushes.White, new RectangleF(-4, 1, 40, 32), center);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        public void Exit()
        {
            timer.Stop(); SystemEvents.PowerModeChanged -= OnPower;
            microphone.Dispose(); tray.Visible = false; tray.Dispose();
            ExitThread();
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            L.Set(Settings.Load().Language);
            bool hidden = Array.IndexOf(args, "--hidden") >= 0;
            if (Array.IndexOf(args, "--portable") < 0 && Installer.Run()) return;

            bool first;
            using (new Mutex(true, @"Local\Shush_SingleInstance", out first))
            {
                if (!first) { if (!hidden) MessageBox.Show(L.T("Already running. Look for the icon next to the clock. 🙂"), L.T("Shush")); return; }
                Application.Run(new App(hidden, Array.IndexOf(args, "--installed") >= 0, false));
            }
        }
    }
}
