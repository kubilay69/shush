using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Shush
{
    /// Copies the exe to the user's own folder and starts it with Windows. Needs no administrator rights.
    static class Installer
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "Shush";
        static string Target { get { return Path.Combine(Settings.Folder, "Shush.exe"); } }

        /// Returns true when this process should end: the installed copy was started, or the user said no.
        public static bool Run()
        {
            string me = Path.GetFullPath(Assembly.GetExecutingAssembly().Location);
            if (string.Equals(me, Path.GetFullPath(Target), StringComparison.OrdinalIgnoreCase)) return false;
            bool update = File.Exists(Target) && StartsWithWindows();
            if (!update)
                using (var w = new WelcomeWindow())
                {
                    if (w.ShowDialog() != DialogResult.OK) return true;
                    if (w.Pin.Length > 0) { var s = Settings.Load(); s.SetPin(w.Pin); s.Save(); }
                }
            try
            {
                Directory.CreateDirectory(Settings.Folder);
                foreach (var p in Process.GetProcessesByName("Shush"))
                    if (IsInstalledCopy(p)) { p.Kill(); p.WaitForExit(3000); }
                for (int attempt = 0; ; attempt++) // a closed copy may hold on to its file for a moment
                {
                    try { File.Copy(me, Target, true); break; }
                    catch (IOException) { if (attempt >= 20) throw; }
                    catch (UnauthorizedAccessException) { if (attempt >= 20) throw; }
                    Thread.Sleep(300);
                }
                if (!update) using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) k.SetValue(Name, "\"" + Target + "\" --hidden");
                Process.Start(new ProcessStartInfo(Target, "--installed") { UseShellExecute = true });
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(L.T("Could not install, so it will run from here this time.\n\n{0}", ex.Message), L.T("Shush"));
                return false;
            }
        }

        static bool StartsWithWindows() { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(Name) != null; }

        static bool IsInstalledCopy(Process p)
        {
            try { return string.Equals(p.MainModule.FileName, Target, StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }

        public static void Uninstall()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true)) if (k != null) k.DeleteValue(Name, false);
            if (Directory.Exists(Settings.Folder)) Process.Start("explorer.exe", "\"" + Settings.Folder + "\"");
        }
    }

    class WelcomeWindow : Form
    {
        readonly TextBox pin = new TextBox { Location = new Point(250, 176), Width = 110, UseSystemPasswordChar = true };
        public string Pin { get { return pin.Text.Trim(); } }
        public WelcomeWindow()
        {
            Text = L.T("Shush"); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(470, 262); Font = new Font("Segoe UI", 9.5f); BackColor = Color.White;
            Controls.Add(new Label { Text = L.T("Shush"), Font = new Font("Segoe UI", 18f, FontStyle.Bold), Location = new Point(14, 10), AutoSize = true });
            Controls.Add(new Label { Text = L.T("Shush shows a funny warning when the room gets too loud."), Location = new Point(18, 52), Size = new Size(440, 22) });
            Controls.Add(new Label { Text = L.T("• It uses the microphone, but only measures how loud it is.\n• It never records or sends anything.\n• It starts with Windows and shows its icon next to the clock.\n• You can remove it any time in Settings."), Location = new Point(18, 82), Size = new Size(440, 84) });
            Controls.Add(new Label { Text = L.T("PIN for the settings (optional):"), Location = new Point(18, 179), AutoSize = true });
            Controls.Add(pin);
            var ok = new Button { Text = L.T("Install and start"), DialogResult = DialogResult.OK, Location = new Point(200, 218), Size = new Size(150, 32) };
            var no = new Button { Text = L.T("Cancel"), DialogResult = DialogResult.Cancel, Location = new Point(358, 218), Size = new Size(98, 32) };
            Controls.Add(ok); Controls.Add(no); AcceptButton = ok; CancelButton = no;
        }
    }
}
