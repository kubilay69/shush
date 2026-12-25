// A short chime, then the message read by a voice that is already installed in Windows.
using System;
using System.IO;
using System.Media;
using System.Text;
using System.Threading;

namespace Shush
{
    static class Speaker
    {
        static volatile bool busy;
        public static bool Busy { get { return busy; } }

        public static void Say(string text, int level, int volume, bool speak)
        {
            if (busy) return;
            busy = true;
            string language = L.Current;
            var t = new Thread(() =>
            {
                try
                {
                    using (var p = new SoundPlayer(new MemoryStream(Chime(level >= 3, volume)))) p.PlaySync();
                    if (speak) Read(text, language, volume);
                }
                catch (Exception) { } // no sound device: the message is still on the screen
                finally { busy = false; }
            });
            t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start();
        }

        static void Read(string text, string language, int volume)
        {
            dynamic token = FindVoice(language);
            if (token == null) return; // an English voice reading Turkish helps nobody
            dynamic voice = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice"));
            voice.Voice = token;
            voice.Volume = volume;
            voice.Speak(text, 16); // 16: plain text, never XML
        }

        public static bool HasVoice(string language) { try { return FindVoice(language) != null; } catch (Exception) { return false; } }

        // Windows keeps its newer voices in a separate list that SAPI only shows when asked for it.
        static object FindVoice(string language)
        {
            int wanted = language == "tr" ? 0x1F : 0x09;
            foreach (string list in new[] { @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech_OneCore\Voices", @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech\Voices" })
            {
                try
                {
                    dynamic category = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpObjectTokenCategory"));
                    category.SetId(list, false);
                    dynamic tokens = category.EnumerateTokens("", "");
                    for (int i = 0; i < tokens.Count; i++)
                    {
                        dynamic token = tokens.Item(i);
                        string lcid = ((string)token.GetAttribute("Language")).Split(';')[0];
                        if ((Convert.ToInt32(lcid, 16) & 0x3FF) == wanted) return token;
                    }
                }
                catch (System.Runtime.InteropServices.COMException) { }
            }
            return null;
        }

        /// "Ding-dong", or three quick beeps for the last warning. Generated, so there are no sound files to ship.
        public static byte[] Chime(bool urgent, int volume)
        {
            const int rate = 22050;
            double[][] notes = urgent
                ? new[] { new[] { 988.0, .13 }, new[] { 0, .05 }, new[] { 988.0, .13 }, new[] { 0, .05 }, new[] { 988.0, .2 } }
                : new[] { new[] { 784.0, .28 }, new[] { 587.0, .45 } };
            var pcm = new MemoryStream();
            foreach (var note in notes)
            {
                int n = (int)(rate * note[1]);
                for (int i = 0; i < n; i++)
                {
                    double t = (double)i / rate, fade = Math.Min(1, i / 200.0) * Math.Min(1, (n - i) / 400.0) * Math.Exp(-3 * t);
                    double v = note[0] == 0 ? 0 : Math.Sin(2 * Math.PI * note[0] * t) + .3 * Math.Sin(4 * Math.PI * note[0] * t);
                    short s = (short)(v * fade * 14000 * volume / 100);
                    pcm.WriteByte((byte)s); pcm.WriteByte((byte)(s >> 8));
                }
            }
            var data = pcm.ToArray(); var wav = new MemoryStream();
            using (var w = new BinaryWriter(wav))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + data.Length); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write(data.Length); w.Write(data);
            }
            return wav.ToArray();
        }
    }
}
