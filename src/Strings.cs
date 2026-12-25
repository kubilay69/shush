using System.Collections.Generic;
using System.Globalization;

namespace Shush
{
    /// Source strings are English. To add a language: add a dictionary here and a messages/xx.txt file.
    static class L
    {
        public static string Current = "en";
        public static void Set(string choice)
        {
            Current = choice == "tr" || choice == "en" ? choice : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr" ? "tr" : "en";
        }
        public static string T(string text, params object[] args)
        {
            string s = text;
            if (Current == "tr") Turkish.TryGetValue(text, out s);
            s = s ?? text;
            return args.Length > 0 ? string.Format(s, args) : s;
        }

        public static readonly Dictionary<string, string> Turkish = new Dictionary<string, string>
        {
            { "Shush", "Desibel Bekçisi" },
            { "night", "gece" },
            { "Measured: {0:0} dB   •   Limit at this hour: {1} dB", "Ölçülen: {0:0} dB   •   Bu saatteki sınır: {1} dB" },
            // main window
            { "Apply", "Uygula" }, { "⚙ Settings", "⚙ Ayarlar" }, { "Try a warning", "Uyarıyı dene" },
            { "Limit ({0}):", "Sınır ({0}):" },
            { "Next warning in: {0:0} s", "Sonraki uyarıya: {0:0} sn" }, { "Listening…", "Dinliyor…" }, { "No microphone", "Mikrofon yok" },
            { "Limit now: {0} dB{1}\nTime {2:HH:mm}\n{3}", "Şu anki sınır: {0} dB{1}\nSaat {2:HH:mm}\n{3}" },
            { "Only the loudness is measured. Nothing is recorded.", "Yalnızca ses düzeyi ölçülür. Hiçbir şey kaydedilmez." },
            { "Could not save", "Kaydedilemedi" },
            // settings
            { "Settings", "Ayarlar" }, { "Language:", "Dil:" }, { "Automatic", "Otomatik" },
            { "Hours and limits in dB, one per line. Add \"night\" for night messages.", "Saatler ve sınırlar (dB), her satıra bir tane. Gece mesajları için sonuna \"gece\" yaz." },
            { "Calibration (+dB):", "Kalibrasyon (+dB):" }, { "now {0:0} dB", "şu an {0:0} dB" },
            { "Warn after this many seconds of noise:", "Kaç saniye üst üste gürültüde uyarsın:" },
            { "Seconds to wait after a warning:", "Uyarı bittikten sonra kaç sn beklesin:" },
            { "Read the warning aloud", "Uyarıyı sesli oku" },
            { "Windows has no English voice installed, so only the chime will play.", "Windows'ta Türkçe ses kurulu değil, bu yüzden yalnızca zil çalar." },
            { "New PIN (empty = unchanged):", "Yeni PIN (boş = değişmesin):" }, { "Remove PIN", "PIN'i kaldır" },
            { "Tip: a quiet room should show about 35-40 dB and normal talking 55-60 dB. If not, change the calibration. A headset microphone is close to the mouth, so raise the limits a little.",
              "İpucu: Sessiz oda yaklaşık 35-40 dB, normal konuşma 55-60 dB görünmeli. Değilse kalibrasyonu değiştir. Kulaklık mikrofonu ağza yakındır, o yüzden sınırları biraz yükselt." },
            { "Save", "Kaydet" }, { "Warning history", "Uyarı geçmişi" }, { "Edit messages", "Mesajları düzenle" }, { "Exit Shush", "Uygulamayı kapat" }, { "Uninstall", "Kaldır" },
            { "Some lines could not be read. Example:\n08:00-20:00=75\n\nLimits can be 30 to 120 dB.", "Bazı satırlar okunamadı. Örnek:\n08:00-20:00=75\n\nSınır 30 ile 120 dB arasında olabilir." },
            { "No warnings yet. 👍", "Henüz uyarı yok. 👍" },
            { "Save the file in Notepad, then press Save here to use your messages.", "Dosyayı Not Defteri'nde kaydet, sonra mesajların geçerli olması için burada Kaydet'e bas." },
            { "Stop Shush and never start it with Windows again?\n\nThe folder with its files will open so you can delete it.", "Uygulama kapansın ve bir daha Windows ile başlamasın mı?\n\nDosyalarının olduğu klasör açılır, onu silebilirsin." },
            // PIN
            { "PIN", "PIN" }, { "PIN for the settings:", "Ayarlar için PIN:" }, { "OK", "Tamam" }, { "Wrong PIN 🙂", "PIN yanlış 🙂" },
            // tray
            { "Open the meter", "Göstergeyi aç" }, { "{0}: {1:0} dB (limit {2})", "{0}: {1:0} dB (sınır {2})" },
            { "The microphone could not be opened. Is one plugged in? I'll keep trying.", "Mikrofon açılamadı. Takılı bir mikrofon var mı? Denemeye devam edeceğim." },
            { "It is running. Look for the icon next to the clock.", "Çalışıyor. Simgesi saatin yanında." },
            { "The microphone seems silent 🎤", "Mikrofon sessiz görünüyor 🎤" },
            { "Click here and turn on \"Let desktop apps access your microphone\".", "Buraya tıkla ve \"Masaüstü uygulamalarının mikrofonunuza erişmesine izin verin\" seçeneğini aç." },
            { "Windows doesn't let desktop apps use the microphone, so I can't hear anything.\n\nOn the next page, turn on \"Let desktop apps access your microphone\".\n\nOpen the page now?",
              "Windows, masaüstü uygulamalarının mikrofonu kullanmasına izin vermiyor, bu yüzden hiçbir şey duyamıyorum.\n\nAçılacak sayfada \"Masaüstü uygulamalarının mikrofonunuza erişmesine izin verin\" seçeneğini aç.\n\nSayfa şimdi açılsın mı?" },
            { "Already running. Look for the icon next to the clock. 🙂", "Zaten çalışıyor. Simgesi saatin yanında. 🙂" },
            // first run
            { "Shush shows a funny warning when the room gets too loud.", "Oda çok gürültülü olunca ekranda komik bir uyarı gösterir." },
            { "• It uses the microphone, but only measures how loud it is.\n• It never records or sends anything.\n• It starts with Windows and shows its icon next to the clock.\n• You can remove it any time in Settings.",
              "• Mikrofonu kullanır, ama yalnızca sesin ne kadar yüksek olduğunu ölçer.\n• Hiçbir şeyi kaydetmez ve göndermez.\n• Windows ile birlikte başlar, simgesi saatin yanında görünür.\n• İstediğin zaman Ayarlar'dan kaldırabilirsin." },
            { "PIN for the settings (optional):", "Ayarlar için PIN (isteğe bağlı):" }, { "Install and start", "Kur ve başlat" }, { "Cancel", "Vazgeç" },
            { "Could not install, so it will run from here this time.\n\n{0}", "Kurulamadı, bu seferlik buradan çalışacak.\n\n{0}" },
        };
    }
}
