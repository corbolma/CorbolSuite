// Scarica e installa le app Corbol dalle release di GitHub.
// Si esegue solo un installer che: sta nelle release del repository dell'app, si chiama <App>-Setup-X.Y.Z.exe
// e ha lo SHA-256 pubblicato (nelle note della release e, se c'è, quello calcolato da GitHub). Senza SHA-256 non si installa.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace CorbolSuite
{
    sealed class Release
    {
        public string Name, Version, Url, Sha256;
    }

    sealed class StoreException : Exception
    {
        public StoreException(string msg) : base(msg) { }
    }

    static class Store
    {
        public const string Suite = "CorbolSuite";
        const string Owner = "corbolma";
        const long MaxSize = 100L * 1024 * 1024;
        const string TempPrefix = "CorbolSuite-dl-";

        // Sostituibili nei test
        public static Func<string, string> GetText = HttpText;
        public static Action<string, string, Action<int>> GetFile = HttpFile;   // indirizzo, file, percentuale
        public static Func<string, string, int> Run = RunExe;                   // exe, argomenti -> codice d'uscita
        public static Func<HashSet<string>> Running = AppFinder.RunningNames;
        public static string CacheFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Suite, "releases.txt");

        // ---------- release ----------

        public static Release Latest(string name)
        {
            return Parse(name, GetText("https://api.github.com/repos/" + Owner + "/" + name + "/releases/latest"));
        }

        public static Release Parse(string name, string json)
        {
            Dictionary<string, object> d = null;
            try { d = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 }.DeserializeObject(json) as Dictionary<string, object>; }
            catch (Exception) { } // risposta che non è JSON (per esempio la pagina di un proxy)
            if (d == null) throw new StoreException(L.T("risposta di GitHub non valida", "invalid answer from GitHub"));

            var r = new Release { Name = name, Version = AppFinder.ShortVersion(Str(d, "tag_name").TrimStart('v', 'V')) };
            string digest = null;
            object list;
            if (d.TryGetValue("assets", out list) && list is IEnumerable)
                foreach (var o in (IEnumerable)list)
                {
                    var a = o as Dictionary<string, object>;
                    if (a == null || !ValidUrl(name, Str(a, "browser_download_url"))) continue;
                    r.Url = Str(a, "browser_download_url");
                    var dm = Regex.Match(Str(a, "digest"), "^sha256:([0-9a-fA-F]{64})$");
                    digest = dm.Success ? dm.Groups[1].Value.ToLowerInvariant() : null;
                    break;
                }
            if (r.Version.Length == 0 || r.Url == null)
                throw new StoreException(L.T("nella release non c'è l'installer", "the release has no installer"));

            var m = Regex.Match(Str(d, "body"), "SHA-256:\\s*`?([0-9a-fA-F]{64})(?![0-9a-fA-F])");
            string notes = m.Success ? m.Groups[1].Value.ToLowerInvariant() : null;
            if (notes != null && digest != null && notes != digest)
                throw new StoreException(L.T("lo SHA-256 nelle note non corrisponde al file pubblicato", "the SHA-256 in the notes does not match the published file"));
            r.Sha256 = notes ?? digest;
            if (r.Sha256 == null) throw new StoreException(L.T("la release non dichiara lo SHA-256", "the release does not state its SHA-256"));
            return r;
        }

        static string Str(Dictionary<string, object> d, string key)
        {
            object v;
            return d.TryGetValue(key, out v) && v is string ? (string)v : "";
        }

        public static bool ValidUrl(string name, string url)
        {
            return Regex.IsMatch(url ?? "", "^https://github\\.com/" + Owner + "/" + Regex.Escape(name) + "/releases/download/v?[0-9.]+/" + Regex.Escape(name) + "-Setup-[0-9.]+\\.exe\\z");
        }

        public static bool Newer(string latest, string installed)
        {
            Version a, b;
            return Version.TryParse(latest ?? "", out a) && Version.TryParse(installed ?? "", out b) && a > b;
        }

        // ---------- risultati del controllo, validi un'ora (GitHub accetta 60 richieste all'ora) ----------

        public static void SaveCache(IEnumerable<Release> all)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(CacheFile));
                var lines = new List<string> { DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) };
                lines.AddRange(all.Select(r => r.Name + "\t" + r.Version + "\t" + r.Url + "\t" + r.Sha256));
                File.WriteAllLines(CacheFile, lines.ToArray());
            }
            catch (Exception) { } // la volta dopo si richiede a GitHub
        }

        // null se manca, è vecchio o non si legge
        public static List<Release> LoadCache()
        {
            try
            {
                var lines = File.ReadAllLines(CacheFile);
                var age = DateTime.UtcNow - DateTime.Parse(lines[0], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
                if (age < TimeSpan.Zero || age > TimeSpan.FromHours(1)) return null;
                var all = new List<Release>();
                foreach (var f in lines.Skip(1).Select(l => l.Split('\t')))
                {
                    if (f.Length != 4 || !ValidUrl(f[0], f[2]) || !Regex.IsMatch(f[3], "^[0-9a-f]{64}$")) return null;
                    all.Add(new Release { Name = f[0], Version = f[1], Url = f[2], Sha256 = f[3] });
                }
                return all;
            }
            catch (Exception) { return null; }
        }

        // ---------- installazione ----------

        // Gli installer chiudono l'app aperta, dopo qualche secondo anche a forza: si perderebbe il lavoro non salvato.
        // Non vale per i widget (CorbolIp, CorbolSys), che non hanno documenti e si riaprono da soli.
        public static bool Blocked(string name)
        {
            return name != Suite && !AppFinder.Widgets.Contains(name) && Running().Contains(name.ToLowerInvariant());
        }

        public static string CloseFirst(string names)
        {
            return L.F("Chiudi prima {0}, poi riprova", "Close {0} first, then try again", names);
        }

        // Blocca il thread. r = null: chiede prima a GitHub qual è l'ultima versione.
        public static void Install(string name, Release r, Action<string> status)
        {
            if (r == null) r = Latest(name);
            if (!ValidUrl(name, r.Url)) throw new StoreException(L.T("indirizzo di download non valido", "invalid download address"));
            string dir = Path.Combine(Path.GetTempPath(), TempPrefix + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string file = Path.Combine(dir, name + "-Setup-" + r.Version + ".exe");
                status(L.T("Scarico…", "Downloading…"));
                GetFile(r.Url, file, p => status(L.T("Scarico… ", "Downloading… ") + p + "%"));
                // il file resta aperto in sola lettura finché l'installer gira: nessuno può cambiarlo dopo il controllo
                using (var st = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    string got;
                    using (var h = SHA256.Create()) got = BitConverter.ToString(h.ComputeHash(st)).Replace("-", "").ToLowerInvariant();
                    if (got != r.Sha256)
                        throw new StoreException(L.T("il file scaricato non corrisponde a quello pubblicato (SHA-256 diverso): non l'ho installato",
                            "the downloaded file does not match the published one (SHA-256 mismatch): it was not installed"));
                    if (Blocked(name)) throw new StoreException(CloseFirst(name)); // aperta mentre si scaricava
                    status(L.T("Installo…", "Installing…"));
                    int code = Run(file, name == Suite ? "/silent /launch" : "/silent");
                    if (code != 0 && code != 3) // 3 = c'è già una versione più nuova
                        throw new StoreException(L.F("l'installer si è fermato (codice {0})", "the installer stopped (code {0})", code));
                }
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch (Exception) { } // ci ripassa CleanTemp
            }
        }

        // Il disinstallatore dell'app chiede lui la conferma e dice cosa si cancella. Restituisce false se l'utente ci ripensa.
        public static bool Uninstall(AppInfo a)
        {
            if (Blocked(a.Name)) throw new StoreException(CloseFirst(a.Name));
            string exe = Path.Combine(Path.GetDirectoryName(a.Exe), "Uninstall.exe");
            if (!File.Exists(exe)) throw new StoreException(L.T("manca il disinstallatore", "the uninstaller is missing"));
            int code = Run(exe, "/uninstall");
            if (code != 0 && code != 1) throw new StoreException(L.F("il disinstallatore si è fermato (codice {0})", "the uninstaller stopped (code {0})", code));
            return code == 0;
        }

        // Cartelle temporanee rimaste (l'aggiornamento di CorbolSuite chiude CorbolSuite)
        public static void CleanTemp()
        {
            try
            {
                foreach (var d in Directory.GetDirectories(Path.GetTempPath(), TempPrefix + "*"))
                    try { Directory.Delete(d, true); } catch (Exception) { }
            }
            catch (Exception) { }
        }

        static int RunExe(string exe, string args)
        {
            // non dalla cartella dell'app: il disinstallatore deve poterla cancellare
            using (var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() }))
            {
                p.WaitForExit();
                return p.ExitCode;
            }
        }

        // ---------- rete ----------

        static HttpWebRequest Request(string url)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var q = (HttpWebRequest)WebRequest.Create(url);
            q.UserAgent = "CorbolSuite/" + AppVersion.Text;
            q.Timeout = 15000;
            q.ReadWriteTimeout = 30000;
            return q;
        }

        static HttpWebResponse Send(HttpWebRequest q)
        {
            try { return (HttpWebResponse)q.GetResponse(); }
            catch (WebException ex)
            {
                var resp = ex.Response as HttpWebResponse;
                if (resp == null) throw new StoreException(L.T("GitHub non si raggiunge: controlla la connessione", "cannot reach GitHub: check your connection"));
                int code;
                using (resp) code = (int)resp.StatusCode;
                if (code == 403 || code == 429)
                    throw new StoreException(L.T("troppe richieste a GitHub: riprova tra un'ora", "too many requests to GitHub: try again in an hour"));
                if (code == 404) throw new StoreException(L.T("nessuna versione pubblicata", "no published version"));
                throw new StoreException("GitHub: HTTP " + code);
            }
        }

        static string HttpText(string url)
        {
            var q = Request(url);
            q.Accept = "application/vnd.github+json";
            using (var resp = Send(q))
            using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) return sr.ReadToEnd();
        }

        static void HttpFile(string url, string file, Action<int> progress)
        {
            using (var resp = Send(Request(url)))
            using (var src = resp.GetResponseStream())
            using (var dst = new FileStream(file, FileMode.CreateNew))
            {
                var buf = new byte[64 * 1024];
                long done = 0, total = resp.ContentLength;
                int n, last = -1;
                while ((n = src.Read(buf, 0, buf.Length)) > 0)
                {
                    done += n;
                    if (done > MaxSize) throw new StoreException(L.T("il file è troppo grande", "the file is too large"));
                    dst.Write(buf, 0, n);
                    int pc = total > 0 ? (int)(done * 100 / total) : -1;
                    if (pc >= 0 && pc != last) { last = pc; progress(pc); }
                }
            }
        }
    }
}
