// Controlli di CorbolSuite: test-suite.bat (aggiungere una cartella come argomento per salvarci le foto della finestra)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace CorbolSuite
{
    static class SuiteTests
    {
        static int ok, bad;

        static void Check(string what, bool good)
        {
            if (good) { ok++; return; }
            bad++;
            Console.WriteLine("FALLITO: " + what);
        }

        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles(); // prima di qualunque finestra
            L.Set("it");
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException); // un errore nella finestra fa fallire i controlli
            string tmp = Path.Combine(Path.GetTempPath(), "corbolsuite-test-" + Guid.NewGuid().ToString("N"));
            string real = AppFinder.ProgramsDir;
            var realReg = AppFinder.RegisteredDir;
            try
            {
                AppFinder.ProgramsDir = Path.Combine(tmp, "Programs");
                AppFinder.RegisteredDir = n => null;
                Check("nessuna app: tutte non installate", AppFinder.Scan().All(a => !a.Installed));
                Check("si propongono solo le app pubblicate", AppFinder.Scan().Select(a => a.Name).SequenceEqual(AppFinder.Managed));
                Check("le app pubblicate sono nella tabella", AppFinder.Managed.All(n => Corbol.Link.Find(n) != null));
                Check("tutte le app della tabella si installano da qui", Corbol.Link.Apps.All(a => AppFinder.Managed.Contains(a.Name)));

                string pad = Put(Path.Combine(tmp, "Programs", "CorbolPad"), "CorbolPad.exe");
                Check("trovata nella cartella standard", AppFinder.FindExe("CorbolPad") == pad);
                Check("le installate vanno per prime", AppFinder.Scan()[0].Name == "CorbolPad");
                Check("exe senza versione", AppFinder.Scan()[0].Version == "");

                string moved = Put(Path.Combine(tmp, "Altrove"), "CorbolPad.exe");
                AppFinder.RegisteredDir = n => n == "CorbolPad" ? Path.Combine(tmp, "Altrove") : null;
                Check("il registro ha la precedenza", AppFinder.FindExe("CorbolPad") == moved);
                AppFinder.RegisteredDir = n => Path.Combine(tmp, "non-esiste");
                Check("registro rimasto indietro: cartella standard", AppFinder.FindExe("CorbolPad") == pad);
                AppFinder.RegisteredDir = n => "C:\\a|b<>";
                Check("registro scritto male: cartella standard", AppFinder.FindExe("CorbolPad") == pad);
                Directory.CreateDirectory(Path.Combine(tmp, "Programs", "CorbolZ"));
                Check("cartella vuota: non installata", AppFinder.FindExe("CorbolZ") == null);
            }
            finally
            {
                AppFinder.ProgramsDir = real;
                AppFinder.RegisteredDir = realReg;
                if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            }

            Check("versione a 4 numeri", AppFinder.ShortVersion("1.8.0.0") == "1.8.0");
            Check("versione a 2 numeri", AppFinder.ShortVersion("1.8") == "1.8");
            Check("versione assente", AppFinder.ShortVersion(null) == "");
            Check("versione illeggibile", AppFinder.ShortVersion("boh") == "");
            Check("questo processo risulta aperto", AppFinder.RunningNames().Contains(System.Diagnostics.Process.GetCurrentProcess().ProcessName.ToLowerInvariant()));

            Activation();
            Buttons();
            Reopen();
            TrayTests();
            AiPageTests();
            StoreTests(args.Contains("/rete"));

            if (args.Length > 0 && args[0] != "/rete")
            {
                Shot(args[0], "chiaro.png", false, 900, 560);
                Shot(args[0], "scuro.png", true, 900, 560);
                fake = true;
                Shot(args[0], "aggiornamenti.png", true, 900, 560);
                Shot(args[0], "aggiornamenti-chiaro.png", false, 620, 560);
                fake = false;
                SetupShot(args[0]);
                Shot(args[0], "stretta.png", true, 360, 480);
                for (int w = 330; w < 1000; w += 67) Shot(args[0], "prova.png", true, w, 420);
            }
            Console.WriteLine(ok + " controlli riusciti, " + bad + " falliti");
            return bad == 0 ? 0 : 1;
        }

        // Windows può attivare la finestra in qualunque momento, anche mentre si sta costruendo
        static void Activation()
        {
            var activated = typeof(MainForm).GetMethod("OnActivated", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            int version = 0;
            Func<List<AppInfo>> scan = () => Corbol.Link.Apps.Select(a => new AppInfo { Link = a, Exe = "C:\\finta\\" + a.Name + ".exe", Version = "1." + version }).ToList();
            using (var f = new MainForm(scan, true))
            {
                Check("il costruttore non crea ancora la finestra", !f.IsHandleCreated);
                f.StartPosition = FormStartPosition.Manual;
                f.Location = new Point(-5000, -5000);
                f.ShowInTaskbar = false;
                foreach (string mode in new[] { "prima di mostrarla", "visibile", "ridotta", "nascosta" })
                {
                    if (mode == "visibile") f.Show();
                    if (mode == "ridotta") f.WindowState = FormWindowState.Minimized;
                    if (mode == "nascosta") f.Hide();
                    version++;
                    string err = null;
                    try { activated.Invoke(f, new object[] { EventArgs.Empty }); Application.DoEvents(); }
                    catch (Exception ex) { err = (ex.InnerException ?? ex).Message; }
                    Check("attivata con elenco cambiato, " + mode + ": " + err, err == null);
                    Check("elenco riletto, " + mode, All(f).OfType<Tile>().All(t => t.App.Version == "1." + version));
                }
            }
        }

        static IEnumerable<Control> All(Control c)
        {
            return c.Controls.Cast<Control>().SelectMany(x => new[] { x }.Concat(All(x)));
        }

        static string Throws(Action a)
        {
            try { a(); return null; }
            catch (Exception ex) { return ex.Message; }
        }

        static string Sha(byte[] b)
        {
            using (var h = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").ToLowerInvariant();
        }

        const string PadUrl = "https://github.com/corbolma/CorbolPad/releases/download/v1.9.0/CorbolPad-Setup-1.9.0.exe";

        static string Json(string url, string notes, string digest)
        {
            return "{\"tag_name\":\"v1.9.0\",\"body\":\"" + notes + "\",\"assets\":[{\"browser_download_url\":\"" + url + "\",\"digest\":" + (digest == null ? "null" : "\"sha256:" + digest + "\"") + "}]}";
        }

        static void StoreTests(bool net)
        {
            string h1 = new string('a', 64), h2 = new string('b', 64);
            var r = Store.Parse("CorbolPad", Json(PadUrl, "Novità. SHA-256. Altro\\nSHA-256: `" + h1.ToUpper() + "`", h1));
            Check("release letta", r.Version == "1.9.0" && r.Url == PadUrl && r.Sha256 == h1);
            Check("basta lo SHA di GitHub", Store.Parse("CorbolPad", Json(PadUrl, "", h2)).Sha256 == h2);
            Check("basta lo SHA delle note", Store.Parse("CorbolPad", Json(PadUrl, "SHA-256: " + h2, null)).Sha256 == h2);
            Check("SHA diversi: rifiutata", Throws(() => Store.Parse("CorbolPad", Json(PadUrl, "SHA-256: " + h1, h2))) != null);
            Check("senza SHA: rifiutata", Throws(() => Store.Parse("CorbolPad", Json(PadUrl, "", null))) != null);
            Check("risposta non JSON", Throws(() => Store.Parse("CorbolPad", "<html>")) != null);
            Check("risposta vuota", Throws(() => Store.Parse("CorbolPad", "{}")) != null);
            foreach (string u in new[] { PadUrl.Replace("corbolma", "altri"), PadUrl.Replace("https", "http"), PadUrl.Replace("github.com", "github.com.evil.it"), PadUrl + "?x", PadUrl + "\n",
                PadUrl.Replace("CorbolPad-Setup", "CorbolImg-Setup"), PadUrl.Replace("v1.9.0/", "v1.9.0/../../") })
                Check("indirizzo rifiutato: " + u, !Store.ValidUrl("CorbolPad", u));
            Check("1.10 è più nuova di 1.9", Store.Newer("1.10.0", "1.9.0") && !Store.Newer("1.9.0", "1.10.0") && !Store.Newer("1.9.0", "1.9.0") && !Store.Newer("1.9.0", ""));

            var oldFile = Store.GetFile; var oldRun = Store.Run; var oldRunning = Store.Running; var oldCache = Store.CacheFile;
            try
            {
                var body = new byte[] { 1, 2, 3 };
                string ran = null;
                int code = 0;
                var open = new HashSet<string>();
                Store.Running = () => open;
                Store.GetFile = (u, f, p) => { File.WriteAllBytes(f, body); p(100); };
                Store.Run = (exe, a) =>
                {
                    ran = Path.GetFileName(exe) + " " + a;
                    Check("il file non si può cambiare dopo il controllo", Throws(() => File.WriteAllText(exe, "x")) != null);
                    return code;
                };
                r.Sha256 = Sha(body);
                string err = Throws(() => Store.Install("CorbolPad", r, s => { }));
                Check("installa: " + err, err == null && ran == "CorbolPad-Setup-1.9.0.exe /silent");
                code = 3; Check("già più nuova: va bene", Throws(() => Store.Install("CorbolPad", r, s => { })) == null);
                code = 2; Check("installer fallito", Throws(() => Store.Install("CorbolPad", r, s => { })) != null);
                code = 0; ran = null;
                r.Sha256 = h1;
                Check("SHA sbagliato: non parte", Throws(() => Store.Install("CorbolPad", r, s => { })) != null && ran == null);
                r.Sha256 = Sha(body);
                Store.GetFile = (u, f, p) => { File.WriteAllBytes(f, body); open.Add("corbolpad"); };
                Check("aperta mentre si scarica: non parte", Throws(() => Store.Install("CorbolPad", r, s => { })) != null && ran == null);
                open.Add("corbolip");
                Check("i widget aperti si aggiornano lo stesso", Store.Blocked("CorbolPad") && !Store.Blocked("CorbolIp") && !Store.Blocked("CorbolImg"));
                open.Add("corbolsup"); open.Add("corbol3d");
                Check("CorbolSup aperta vicino all'orologio si aggiorna, Corbol3D aperta no", !Store.Blocked("CorbolSup") && Store.Blocked("Corbol3D"));
                open.Remove("corbolsup"); open.Remove("corbol3d");
                var other = new Release { Name = "CorbolPad", Version = "1.9.0", Url = "https://altrove.it/x.exe", Sha256 = h1 };
                Check("altro indirizzo: non si scarica", Throws(() => Store.Install("CorbolImg", other, s => { })) != null);
                Check("cartelle temporanee tolte", Directory.GetDirectories(Path.GetTempPath(), "CorbolSuite-dl-*").Length == 0);

                Store.CacheFile = Path.Combine(Path.GetTempPath(), "corbolsuite-test-" + Guid.NewGuid().ToString("N") + ".txt");
                Check("senza file: niente cache", Store.LoadCache() == null);
                Store.SaveCache(new[] { r });
                var back = Store.LoadCache();
                Check("cache riletta", back != null && back.Count == 1 && back[0].Url == r.Url && back[0].Sha256 == r.Sha256);
                File.WriteAllText(Store.CacheFile, File.ReadAllText(Store.CacheFile).Replace("corbolma", "altri"));
                Check("cache manomessa: ignorata", Store.LoadCache() == null);
                File.WriteAllLines(Store.CacheFile, new[] { DateTime.UtcNow.AddHours(-2).ToString("o") });
                Check("cache vecchia: ignorata", Store.LoadCache() == null);
                File.Delete(Store.CacheFile);
            }
            finally { Store.GetFile = oldFile; Store.Run = oldRun; Store.Running = oldRunning; Store.CacheFile = oldCache; }

            if (!net) return;
            // con /rete: scarica davvero i 6 installer e ne controlla lo SHA-256, senza eseguirli
            Store.Run = (exe, a) => 0;
            Store.Running = () => new HashSet<string>();
            foreach (var n in AppFinder.Managed)
            {
                string err = Throws(() => { var x = Store.Latest(n); Store.Install(n, x, s => { }); Console.WriteLine("  " + n + " " + x.Version + " scaricata e verificata"); });
                Check("da GitHub, " + n + ": " + err, err == null);
            }
            Store.Run = oldRun; Store.Running = oldRunning;
        }

        // Preme i pulsanti della finestra, con download e installer finti
        static void Buttons()
        {
            var oldFile = Store.GetFile; var oldRun = Store.Run; var oldRunning = Store.Running; var oldText = Store.GetText; var oldCache = Store.CacheFile;
            var open = new HashSet<string> { "corbolpad" };
            var ran = new List<string>();
            var body = new byte[] { 7 };
            try
            {
                Store.Running = () => open;
                Store.CacheFile = Path.Combine(Path.GetTempPath(), "corbolsuite-test-" + Guid.NewGuid().ToString("N") + ".txt");
                Store.GetFile = (u, f, p) => File.WriteAllBytes(f, body);
                Store.Run = (exe, a) => { string n = Path.GetFileName(exe).Split('-')[0]; lock (ran) ran.Add(n); return n == "CorbolImg" ? 2 : 0; };
                var names = new[] { "CorbolImg", "CorbolMusic", "CorbolPad", "CorbolSys" };
                Func<List<AppInfo>> scan = () => names.Select(n => new AppInfo { Link = Corbol.Link.Find(n), Exe = n == "CorbolSys" ? null : "C:\\finta\\" + n + ".exe", Version = n == "CorbolSys" ? "" : "1.0.0" }).ToList();
                using (var f = new MainForm(scan, true))
                {
                    f.StartPosition = FormStartPosition.Manual;
                    f.Location = new Point(-5000, -5000);
                    f.ShowInTaskbar = false;
                    f.Show();
                    f.SetLatest(names.Select(n => new Release { Name = n, Version = "2.0.0", Sha256 = Sha(body),
                        Url = "https://github.com/corbolma/" + n + "/releases/download/v2.0.0/" + n + "-Setup-2.0.0.exe" }));
                    Func<string, Button> button = s => All(f).OfType<Button>().FirstOrDefault(b => b.Visible && b.Text == s);
                    Check("aggiorna tutto: 3", button("Aggiorna tutto (3)") != null);
                    Check("con aggiornamenti in attesa si può cercare ancora", button("Cerca aggiornamenti") != null && button("Cerca aggiornamenti").Enabled);
                    Store.GetText = u => { string n = u.Split('/')[5]; return "{\"tag_name\":\"v" + (n == "CorbolSys" || n == "CorbolSuite" ? "0.0.1" : "3.0.0") + "\",\"body\":\"SHA-256: " + Sha(body) +
                        "\",\"assets\":[{\"browser_download_url\":\"https://github.com/corbolma/" + n + "/releases/download/v3.0.0/" + n + "-Setup-3.0.0.exe\"}]}"; };
                    button("Cerca aggiornamenti").PerformClick();
                    Check("mentre cerca, Aggiorna tutto resta", button("Controllo…") != null && !button("Controllo…").Enabled && button("Aggiorna tutto (3)") != null);
                    Wait(() => button("Cerca aggiornamenti") != null);
                    Check("trova la versione uscita nel frattempo", All(f).OfType<Tile>().Any(t => t.AccessibleName.Contains("1.0.0 → 3.0.0")));
                    button("Aggiorna tutto (3)").PerformClick();
                    Check("si può cercare anche mentre installa", button("Cerca aggiornamenti").Enabled);
                    Func<string> sub = () => string.Join(" / ", All(f).OfType<Label>().Select(l => l.Text).ToArray());
                    Check("dice di chiudere quella aperta: " + sub(), sub().Contains("Chiudi prima CorbolPad"));
                    Wait(() => ran.Count >= 2);
                    Wait(() => sub().Contains("CorbolImg: l'installer si è fermato"));
                    Check("una dopo l'altra, anche se la prima fallisce, senza quella aperta: " + string.Join(",", ran.ToArray()), ran.SequenceEqual(new[] { "CorbolImg", "CorbolMusic" }));
                    Check("l'errore resta scritto: " + sub(), sub().Contains("CorbolImg: l'installer si è fermato"));
                    ran.Clear();
                    Check("c'è il pulsante Installa", button("Installa") != null);
                    button("Installa").PerformClick();
                    Wait(() => ran.Count > 0 && button("Installa") != null);
                    Check("installa quella che manca", ran.SequenceEqual(new[] { "CorbolSys" }));
                }
            }
            finally { Store.GetFile = oldFile; Store.Run = oldRun; Store.Running = oldRunning; Store.GetText = oldText; try { File.Delete(Store.CacheFile); } catch (Exception) { } Store.CacheFile = oldCache; }
        }

        // Tornando alla finestra cerca di nuovo solo se l'ultimo controllo è vecchio
        static void Reopen()
        {
            var oldText = Store.GetText; var oldCache = Store.CacheFile;
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var activated = typeof(MainForm).GetMethod("OnActivated", flags);
            var lastTry = typeof(MainForm).GetField("lastTry", flags);
            int asked = 0; bool offline = false; string version = "1.0.0";
            try
            {
                Store.CacheFile = Path.Combine(Path.GetTempPath(), "corbolsuite-test-" + Guid.NewGuid().ToString("N") + ".txt");
                Store.GetText = u =>
                {
                    System.Threading.Interlocked.Increment(ref asked);
                    if (offline) throw new StoreException("senza rete");
                    string n = u.Split('/')[5], v = n == "CorbolPad" ? version : "0.0.1";
                    return "{\"tag_name\":\"v" + v + "\",\"body\":\"SHA-256: " + new string('a', 64) + "\",\"assets\":[{\"browser_download_url\":\"https://github.com/corbolma/" + n + "/releases/download/v" + v + "/" + n + "-Setup-" + v + ".exe\"}]}";
                };
                Func<List<AppInfo>> scan = () => new[] { new AppInfo { Link = Corbol.Link.Find("CorbolPad"), Exe = "C:\\finta\\CorbolPad.exe", Version = "1.0.0" } }.ToList();
                using (var f = new MainForm(scan, true) { Online = true, HideOnClose = true, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ShowInTaskbar = false })
                {
                    Func<string, bool> has = s => All(f).OfType<Button>().Any(b => b.Visible && b.Text == s);
                    Func<string> sub = () => string.Join(" / ", All(f).OfType<Label>().Select(l => l.Text).ToArray());
                    Action back = () => { activated.Invoke(f, new object[] { EventArgs.Empty }); Application.DoEvents(); };
                    Action old = () =>
                    {
                        var lines = File.ReadAllLines(Store.CacheFile); lines[0] = DateTime.UtcNow.AddHours(-2).ToString("o"); File.WriteAllLines(Store.CacheFile, lines);
                        lastTry.SetValue(f, DateTime.UtcNow.AddHours(-2));
                    };
                    int all = AppFinder.Managed.Length + 1;
                    f.Show();
                    Wait(() => asked == all && has("Cerca aggiornamenti"));
                    Check("all'apertura cerca una volta: " + asked, asked == all);
                    back();
                    Check("tornando subito non cerca", asked == all && has("Cerca aggiornamenti"));
                    version = "2.0.0"; old();
                    f.Close(); Application.DoEvents();
                    Check("nascosta non cerca", asked == all);
                    f.ComeToFront(); back();
                    Wait(() => has("Aggiorna tutto (1)"));
                    Check("riaperta dopo due ore trova la versione nuova: " + asked, asked == 2 * all && has("Aggiorna tutto (1)"));
                    offline = true; old(); back();
                    Wait(() => has("Cerca aggiornamenti"));
                    Check("senza rete non mostra errori e tiene quello che sapeva: " + sub(), asked == 2 * all + 1 && !sub().Contains("non riuscito") && has("Aggiorna tutto (1)"));
                    back();
                    Check("dopo un tentativo fallito non insiste", asked == 2 * all + 1);
                    All(f).OfType<Button>().First(b => b.Text == "Cerca aggiornamenti").PerformClick();
                    Wait(() => has("Cerca aggiornamenti"));
                    Check("col pulsante l'errore si vede", asked == 2 * all + 2 && sub().Contains("non riuscito"));
                }
            }
            finally { Store.GetText = oldText; try { File.Delete(Store.CacheFile); } catch (Exception) { } Store.CacheFile = oldCache; }
        }

        // La X nasconde, Esci chiude davvero; il menu dell'icona elenca solo le app installate
        static void TrayTests()
        {
            Func<List<AppInfo>> scan = () => new[] { "CorbolPad", "CorbolImg" }.Select(n => new AppInfo { Link = Corbol.Link.Find(n), Exe = n == "CorbolPad" ? "C:\\finta\\CorbolPad.exe" : null, Version = "" }).ToList();
            foreach (bool shown in new[] { true, false })
            {
                var f = new MainForm(scan, true) { HideOnClose = true, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ShowInTaskbar = false };
                int hidden = 0, closed = 0;
                f.HiddenToTray += delegate { hidden++; };
                f.FormClosed += delegate { closed++; };
                var h = f.Handle;
                if (shown)
                {
                    f.Show();
                    f.Close();
                    Check("la X nasconde la finestra", hidden == 1 && closed == 0 && !f.Visible && !f.IsDisposed);
                    f.ComeToFront();
                    Check("la finestra si riapre", f.Visible);
                }
                using (var tray = new Tray(f))
                using (var m = new ContextMenuStrip())
                {
                    tray.Fill(m);
                    tray.Fill(m);
                    Check("menu dell'icona", m.Items.Cast<ToolStripItem>().Where(i => !(i is ToolStripSeparator)).Select(i => i.Text)
                        .SequenceEqual(new[] { "Apri CorbolSuite", "CorbolPad", "Assistente IA…", "Avvia con Windows", "Esci" }));
                    m.Items[m.Items.Count - 1].PerformClick();
                }
                Check("Esci chiude, finestra " + (shown ? "aperta" : "mai mostrata"), closed == 1 && f.IsDisposed);
            }
        }

        // "Stesse impostazioni in tutte le app Corbol" di ogni app, nel suo settings.txt (in una cartella finta)
        static void AiPageTests()
        {
            string dir = Path.Combine(Path.GetTempPath(), "corbolsuite-aitest-" + Guid.NewGuid().ToString("N"));
            AppAiSettings.Root = dir;
            try
            {
                Check("app mai configurata: impostazioni comuni", AppAiSettings.Shared("CorbolPad"));
                Directory.CreateDirectory(Path.Combine(dir, "CorbolPad"));
                File.WriteAllLines(AppAiSettings.PathOf("CorbolPad"), new[] { "ai.enabled=1", "ai.provider=claude", "lang=it" });
                Check("servizio già scelto: le sue impostazioni", !AppAiSettings.Shared("CorbolPad"));
                AppAiSettings.SetShared("CorbolPad", true);
                var lines = File.ReadAllLines(AppAiSettings.PathOf("CorbolPad"));
                Check("ai.shared=1 aggiunta, le altre righe restano", AppAiSettings.Shared("CorbolPad")
                      && lines.SequenceEqual(new[] { "ai.enabled=1", "ai.provider=claude", "lang=it", "ai.shared=1" }));
                AppAiSettings.SetShared("CorbolPad", false);
                lines = File.ReadAllLines(AppAiSettings.PathOf("CorbolPad"));
                Check("ai.shared=0 al suo posto", !AppAiSettings.Shared("CorbolPad") && lines.Length == 4 && lines[3] == "ai.shared=0");
                AppAiSettings.SetShared("CorbolZ", true);
                Check("settings.txt creato se manca", File.Exists(AppAiSettings.PathOf("CorbolZ")) && AppAiSettings.Shared("CorbolZ"));

                string sup = Path.Combine(dir, "sup");
                Directory.CreateDirectory(sup);
                var app = new AppInfo { Link = Corbol.Link.Find("CorbolSup"), Exe = Path.Combine(sup, "CorbolSup.exe"), Version = "" };
                Check("CorbolSup senza CorbolSup.ini", !AppAiSettings.ManagedBySupport(app));
                File.WriteAllLines(Path.Combine(sup, "CorbolSup.ini"), new[] { "[assistenza]", "ai.provider=openai" });
                Check("CorbolSup configurata dall'assistenza", AppAiSettings.ManagedBySupport(app));
            }
            finally
            {
                AppAiSettings.Root = null;
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        static void Wait(Func<bool> done)
        {
            var until = DateTime.Now.AddSeconds(10);
            while (!done() && DateTime.Now < until) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
        }

        static string Put(string dir, string file)
        {
            Directory.CreateDirectory(dir);
            string p = Path.Combine(dir, file);
            File.WriteAllText(p, "finto");
            return p;
        }

        static bool fake; // finge aggiornamenti e app mancanti

        static List<AppInfo> FakeScan()
        {
            var l = AppFinder.Scan();
            foreach (var a in l.Where(x => x.Name == "CorbolMusic" || x.Name == "CorbolImg")) { a.Exe = null; a.Version = ""; }
            return l.OrderBy(a => a.Installed ? 0 : 1).ToList();
        }

        static void SetupShot(string dir)
        {
            using (var f = new Setup.SetupForm())
            {
                f.StartPosition = FormStartPosition.Manual;
                f.Location = new Point(-5000, -5000);
                f.ShowInTaskbar = false;
                f.Show();
                Application.DoEvents();
                using (var b = new Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size));
                    b.Save(Path.Combine(dir, "installer.png"), ImageFormat.Png);
                }
            }
        }

        static void Shot(string dir, string file, bool dark, int w, int h)
        {
            using (var f = new MainForm(fake ? (Func<List<AppInfo>>)FakeScan : AppFinder.Scan, dark))
            {
                f.StartPosition = FormStartPosition.Manual;
                f.Location = new Point(-5000, -5000);
                f.ShowInTaskbar = false;
                f.ClientSize = new Size(w, h);
                f.Show();
                if (fake) f.SetLatest(AppFinder.Managed.Select(n => new Release { Name = n, Version = n == "CorbolSys" ? "1.8.1" : "9.10.11" }));
                f.SetRunning(AppFinder.RunningNames());
                Application.DoEvents();
                var heads = All(f).OfType<Button>().Where(b => b.Visible && !(b.Parent is Tile)).ToList();
                Check(file + " " + w + ": i pulsanti in alto stanno nella finestra e non si coprono", heads.All(b => b.Left >= 0 && b.Right <= b.Parent.ClientSize.Width && b.Bottom <= b.Parent.ClientSize.Height)
                    && heads.All(a => heads.All(b => a == b || !a.Bounds.IntersectsWith(b.Bounds))));
                var tiles = All(f).OfType<Tile>().ToList();
                var bar = All(f).OfType<VScrollBar>().Single();
                int room = bar.Parent.ClientSize.Width - (bar.Visible ? bar.Width : 0);
                Check(file + " " + w + ": i riquadri stanno nella finestra", tiles.All(t => t.Left >= 0 && t.Right <= room));
                Check(file + " " + w + ": la larghezza è riempita", tiles.Max(t => t.Right) > room - 40);
                Check(file + " " + w + ": niente scorrimento automatico", All(f).OfType<Panel>().All(p => !p.AutoScroll));
                if (bar.Visible)
                {
                    bar.Value = bar.Maximum + 1 - bar.LargeChange;
                    Check(file + " " + w + ": in fondo si vede l'ultimo riquadro", tiles.Max(t => t.Bottom) <= bar.Parent.ClientSize.Height);
                    bar.Value = 0;
                }
                else Check(file + " " + w + ": senza barra si vede tutto", tiles.Max(t => t.Bottom) <= bar.Parent.ClientSize.Height);
                using (var b = new Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size));
                    b.Save(Path.Combine(dir, file), ImageFormat.Png);
                }
            }
        }
    }
}
