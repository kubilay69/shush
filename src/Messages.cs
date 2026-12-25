using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace Shush
{
    /// What Shush says. Built in per language; messages.txt in the settings folder replaces them.
    static class Messages
    {
        static Dictionary<string, List<string>> byLevel = new Dictionary<string, List<string>>();
        static readonly Dictionary<string, string> last = new Dictionary<string, string>();
        static readonly Random random = new Random();
        public static string CustomFile { get { return Path.Combine(Settings.Folder, "messages.txt"); } }

        public static string BuiltIn(string language)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("messages." + language + ".txt"))
            using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
        }

        public static void Load()
        {
            byLevel = Parse(BuiltIn(L.Current));
            try
            {
                if (!File.Exists(CustomFile)) return;
                foreach (var own in Parse(File.ReadAllText(CustomFile, Encoding.UTF8))) byLevel[own.Key] = own.Value;
            }
            catch (IOException) { }
        }

        public static Dictionary<string, List<string>> Parse(string text)
        {
            var d = new Dictionary<string, List<string>>();
            foreach (string line in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int bar = line.IndexOf('|');
                if (line.StartsWith("#") || bar < 0) continue;
                string level = line.Substring(0, bar).Trim().ToUpperInvariant(), message = line.Substring(bar + 1).Trim();
                if (message.Length == 0 || Array.IndexOf(new[] { "1", "2", "3", "N" }, level) < 0) continue;
                if (!d.ContainsKey(level)) d[level] = new List<string>();
                d[level].Add(message);
            }
            return d;
        }

        /// A random message, but never the same one twice in a row.
        public static string Pick(int level, bool night)
        {
            string key = night && level < 3 ? "N" : level.ToString(), previous;
            last.TryGetValue(key, out previous);
            var options = byLevel[key].FindAll(m => m != previous);
            if (options.Count == 0) options = byLevel[key];
            return last[key] = options[random.Next(options.Count)];
        }
    }
}
