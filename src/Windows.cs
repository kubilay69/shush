using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Shush
{
    /// The warning at the top of the screen. Never takes the focus away from a game.
    class WarningWindow : Form
    {
        readonly Timer close = new Timer { Interval = 7000 };
        public WarningWindow(string message, int level, double db, int limit)
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
            StartPosition = FormStartPosition.Manual; Size = new Size(560, 170);
            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(screen.Left + (screen.Width - Width) / 2, screen.Top + 40);
            BackColor = level >= 3 ? Color.FromArgb(200, 40, 40) : level == 2 ? Color.FromArgb(214, 104, 10) : Color.FromArgb(40, 120, 200);
            Opacity = 0.95;
            string icon = level >= 3 ? "🚨" : level == 2 ? "📢" : "🤫";
            var text = new Label { Text = icon + "  " + message, ForeColor = Color.White, Font = new Font("Segoe UI Emoji", 16f, FontStyle.Bold), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Padding = new Padding(14) };
            var numbers = new Label { Text = L.T("Measured: {0:0} dB   •   Limit at this hour: {1} dB", db, limit), ForeColor = Color.White, Font = new Font("Segoe UI", 10f), Dock = DockStyle.Bottom, Height = 34, TextAlign = ContentAlignment.TopCenter };
            Controls.Add(text); Controls.Add(numbers);
            text.Click += delegate { Close(); }; numbers.Click += delegate { Close(); };
            close.Tick += delegate { Close(); }; close.Start();
            using (var path = new GraphicsPath())
            {
                const int r = 24;
                path.AddArc(0, 0, r, r, 180, 90); path.AddArc(Width - r, 0, r, r, 270, 90); path.AddArc(Width - r, Height - r, r, r, 0, 90); path.AddArc(0, Height - r, r, r, 90, 90); path.CloseFigure();
                Region = new Region(path);
            }
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= 0x08000000 /*NOACTIVATE*/ | 0x80 /*TOOLWINDOW*/ | 0x8 /*TOPMOST*/; return cp; }
        }
        protected override void Dispose(bool disposing) { if (disposing) close.Dispose(); base.Dispose(disposing); }
    }

    class MeterWindow : Form
    {
        readonly App app;
        readonly NumericUpDown limitBox = new NumericUpDown { Minimum = 30, Maximum = 120, Location = new Point(222, 221), Width = 64, TextAlign = HorizontalAlignment.Center };
        readonly Label limitLabel = new Label { ForeColor = Color.White, Location = new Point(12, 224), AutoSize = true };
        readonly List<double> history = new List<double>();
        double db, peak; Period shown;

        public MeterWindow(App a)
        {
            app = a;
            Text = L.T("Shush"); Icon = App.DrawIcon(60, 75); Font = new Font("Segoe UI", 10f);
            ClientSize = new Size(420, 326); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
            BackColor = Color.FromArgb(24, 26, 34); DoubleBuffered = true; StartPosition = FormStartPosition.CenterScreen;
            Button apply = DarkButton("Apply", 322, 219, 86), settings = DarkButton("⚙ Settings", 12, 262, 150), test = DarkButton("Try a warning", 170, 262, 170);
            Controls.Add(limitLabel); Controls.Add(limitBox);
            Controls.Add(new Label { Text = "dB", ForeColor = Color.White, Location = new Point(290, 224), AutoSize = true });
            Controls.Add(new Label { Text = L.T("Only the loudness is measured. Nothing is recorded."), ForeColor = Color.Gray, Font = new Font("Segoe UI", 8.5f), Location = new Point(12, 300), AutoSize = true });
            apply.Click += delegate
            {
                int old = shown == null ? 0 : shown.Limit;
                if (shown == null || !app.AskPin()) return;
                shown.Limit = (int)limitBox.Value;
                try { app.Settings.Save(); } catch (Exception ex) { shown.Limit = old; MessageBox.Show(this, ex.Message, L.T("Could not save")); }
                Invalidate();
            };
            settings.Click += delegate { app.OpenSettings(); };
            test.Click += delegate { app.Warn(1, db, app.Settings.At(DateTime.Now), true); };
        }

        Button DarkButton(string text, int x, int y, int width)
        {
            var b = new Button { Text = L.T(text), FlatStyle = FlatStyle.Flat, ForeColor = Color.White, Location = new Point(x, y), Size = new Size(width, 30) };
            Controls.Add(b); return b;
        }

        public void Update(double value)
        {
            db = value;
            Period p = app.Settings.At(DateTime.Now);
            if (!ReferenceEquals(p, shown))
            {
                shown = p;
                limitBox.Value = p.Limit; limitLabel.Text = L.T("Limit ({0}):", p.Name);
            }
            peak = Math.Max(value, peak - 0.4);
            history.Add(value); if (history.Count > 200) history.RemoveAt(0);
            if (Visible) Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            Period now = app.Settings.At(DateTime.Now);
            Color color = db >= now.Limit ? Color.FromArgb(240, 70, 70) : db >= now.Limit - 6 ? Color.FromArgb(245, 170, 40) : Color.FromArgb(70, 200, 120);
            using (var f = new Font("Segoe UI", 44f, FontStyle.Bold)) using (var b = new SolidBrush(color))
                g.DrawString(string.Format("{0:0} dB", db), f, b, 4, 4);
            double wait = app.SecondsUntilReady;
            string status = !app.HasMicrophone ? L.T("No microphone") : wait > 0 ? L.T("Next warning in: {0:0} s", Math.Ceiling(wait)) : L.T("Listening…");
            g.DrawString(L.T("Limit now: {0} dB{1}\nTime {2:HH:mm}\n{3}", now.Limit, now.Night ? " (" + L.T("night") + ")" : "", DateTime.Now, status), Font, Brushes.Silver, 236, 14);

            const double min = 30, max = 100;
            Func<double, double> part = v => Math.Max(0, Math.Min(1, (v - min) / (max - min)));
            var bar = new Rectangle(14, 90, 392, 22);
            Func<double, int> x = v => bar.Left + (int)(bar.Width * part(v));
            using (var b = new SolidBrush(Color.FromArgb(45, 48, 60))) g.FillRectangle(b, bar);
            using (var b = new SolidBrush(color)) g.FillRectangle(b, bar.Left, bar.Top, x(db) - bar.Left, bar.Height);
            using (var p = new Pen(Color.White, 2)) g.DrawLine(p, x(now.Limit), bar.Top - 4, x(now.Limit), bar.Bottom + 4);
            using (var p = new Pen(Color.FromArgb(200, 255, 255, 255))) g.DrawLine(p, x(peak), bar.Top, x(peak), bar.Bottom);

            var graph = new Rectangle(14, 122, 392, 90); // the last 20 seconds
            Func<double, int> y = v => graph.Bottom - (int)(graph.Height * part(v));
            using (var b = new SolidBrush(Color.FromArgb(32, 35, 45))) g.FillRectangle(b, graph);
            using (var p = new Pen(Color.FromArgb(120, 255, 255, 255)) { DashStyle = DashStyle.Dash }) g.DrawLine(p, graph.Left, y(now.Limit), graph.Right, y(now.Limit));
            if (history.Count < 2) return;
            var points = new PointF[history.Count];
            for (int i = 0; i < points.Length; i++) points[i] = new PointF(graph.Right - (history.Count - 1 - i) * graph.Width / 199f, y(history[i]));
            using (var p = new Pen(Color.FromArgb(90, 170, 255), 1.6f)) g.DrawLines(p, points);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); } // stays in the tray
            base.OnFormClosing(e);
        }
    }

    class SettingsWindow : Form
    {
        int y = 14;
        void Row(string label, Control c, int x, int width) { Controls.Add(new Label { Text = L.T(label), Location = new Point(12, y), AutoSize = true }); c.Location = new Point(x, y - 3); c.Width = width; Controls.Add(c); y += 32; }
        Button AddButton(string text, int x, int width) { var b = new Button { Text = L.T(text), Location = new Point(x, y), Size = new Size(width, 32) }; Controls.Add(b); return b; }
        static decimal Fit(double v, NumericUpDown n) { return Math.Max(n.Minimum, Math.Min(n.Maximum, (decimal)v)); }

        public SettingsWindow(App app)
        {
            Settings s = app.Settings;
            Text = L.T("Shush") + " — " + L.T("Settings"); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen; Font = new Font("Segoe UI", 9.5f);

            var codes = new[] { "auto", "en", "tr" };
            var language = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            language.Items.AddRange(new object[] { L.T("Automatic"), "English", "Türkçe" });
            language.SelectedIndex = Math.Max(0, Array.IndexOf(codes, s.Language));
            Row("Language:", language, 330, 150);

            Controls.Add(new Label { Text = L.T("Hours and limits in dB, one per line. Add \"night\" for night messages."), Location = new Point(12, y), Size = new Size(470, 36) }); y += 38;
            var periods = new TextBox { Multiline = true, Text = s.PeriodText(), Location = new Point(12, y), Size = new Size(468, 80), Font = new Font("Consolas", 10.5f), ScrollBars = ScrollBars.Vertical };
            Controls.Add(periods); y += 92;

            var calibration = new NumericUpDown { Minimum = 40, Maximum = 160 }; calibration.Value = Fit(s.Calibration, calibration);
            var live = new Label { Location = new Point(214, y), AutoSize = true, ForeColor = Color.DimGray }; Controls.Add(live);
            Row("Calibration (+dB):", calibration, 400, 80);
            var seconds = new NumericUpDown { Minimum = 0.3m, Maximum = 10, DecimalPlaces = 1, Increment = 0.5m }; seconds.Value = Fit(s.SecondsAbove, seconds);
            Row("Warn after this many seconds of noise:", seconds, 400, 80);
            var pause = new NumericUpDown { Minimum = 3, Maximum = 600 }; pause.Value = Fit(s.PauseSeconds, pause);
            Row("Seconds to wait after a warning:", pause, 400, 80);

            var speak = new CheckBox { Text = L.T("Read the warning aloud"), Checked = s.Speak, Location = new Point(12, y), AutoSize = true }; Controls.Add(speak);
            var volume = new TrackBar { Minimum = 10, Maximum = 100, TickFrequency = 10, Value = s.Volume, Location = new Point(270, y - 4), Width = 212 }; Controls.Add(volume); y += 40;
            if (!Speaker.HasVoice(L.Current)) { Controls.Add(new Label { Text = L.T("Windows has no English voice installed, so only the chime will play."), Location = new Point(12, y), Size = new Size(468, 20), ForeColor = Color.Firebrick }); y += 26; }

            var pin = new TextBox { UseSystemPasswordChar = true };
            var noPin = new CheckBox { Text = L.T("Remove PIN"), Location = new Point(360, y - 1), AutoSize = true, Visible = s.PinHash.Length > 0 }; Controls.Add(noPin);
            Row("New PIN (empty = unchanged):", pin, 240, 100);
            Controls.Add(new Label { Text = L.T("Tip: a quiet room should show about 35-40 dB and normal talking 55-60 dB. If not, change the calibration. A headset microphone is close to the mouth, so raise the limits a little."), Location = new Point(12, y), Size = new Size(468, 56), ForeColor = Color.DimGray }); y += 60;

            Button history = AddButton("Warning history", 12, 150), messages = AddButton("Edit messages", 170, 150); y += 40;
            Button save = AddButton("Save", 12, 150), exit = AddButton("Exit Shush", 170, 150), remove = AddButton("Uninstall", 328, 152); y += 44;
            ClientSize = new Size(494, y); AcceptButton = null;

            var timer = new Timer { Interval = 300 };
            timer.Tick += delegate { live.Text = L.T("now {0:0} dB", Math.Max(0, app.LastDbfs + (double)calibration.Value)); };
            timer.Start(); FormClosed += delegate { timer.Dispose(); };

            save.Click += delegate
            {
                var parsed = Settings.ParsePeriods(periods.Text);
                int lines = 0; foreach (string line in periods.Lines) if (line.Trim().Length > 0) lines++;
                if (parsed.Count == 0 || parsed.Count != lines) { MessageBox.Show(this, L.T("Some lines could not be read. Example:\n08:00-20:00=75\n\nLimits can be 30 to 120 dB."), L.T("Could not save")); return; }
                s.Periods = parsed; s.Calibration = (double)calibration.Value; s.SecondsAbove = (double)seconds.Value; s.PauseSeconds = (int)pause.Value;
                s.Speak = speak.Checked; s.Volume = volume.Value; s.Language = codes[language.SelectedIndex];
                if (noPin.Checked) s.SetPin(""); else if (pin.Text.Trim().Length > 0) s.SetPin(pin.Text.Trim());
                try { s.Save(); Close(); app.SettingsChanged(); } catch (Exception ex) { MessageBox.Show(this, ex.Message, L.T("Could not save")); }
            };
            history.Click += delegate { if (File.Exists(App.HistoryFile)) OpenInNotepad(App.HistoryFile); else MessageBox.Show(this, L.T("No warnings yet. 👍"), L.T("Shush")); };
            messages.Click += delegate
            {
                try
                {
                    Directory.CreateDirectory(Settings.Folder);
                    if (!File.Exists(Messages.CustomFile)) File.WriteAllText(Messages.CustomFile, Messages.BuiltIn(L.Current).Replace("\r\n", "\n").Replace("\n", "\r\n"), Encoding.UTF8);
                    OpenInNotepad(Messages.CustomFile);
                    MessageBox.Show(this, L.T("Save the file in Notepad, then press Save here to use your messages."), L.T("Shush"));
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, L.T("Could not save")); }
            };
            exit.Click += delegate { Close(); app.Exit(); };
            remove.Click += delegate
            {
                if (MessageBox.Show(this, L.T("Stop Shush and never start it with Windows again?\n\nThe folder with its files will open so you can delete it."), L.T("Uninstall"), MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                Installer.Uninstall(); Close(); app.Exit();
            };
        }

        static void OpenInNotepad(string file) { Process.Start("notepad.exe", "\"" + file + "\""); }
    }
}
