// Pagina "Assistente IA": le impostazioni comuni dell'assistente per tutte le app Corbol (CorbolAi.cs, AiStore,
// %APPDATA%\Corbol\ai.txt) e, per ogni app installata, se segue quelle comuni o le sue ("ai.shared" nel suo
// settings.txt). Il modello dell'assistente locale, l'accensione e i permessi propri restano in ogni app.
// C# 5 (csc di .NET Framework 4): niente interpolazione di stringhe né operatori ?. .
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Corbol;

namespace CorbolSuite
{
    // "Stesse impostazioni in tutte le app Corbol" di ogni app, letto e scritto nel suo settings.txt
    static class AppAiSettings
    {
        // Le app che hanno l'assistente con il motore comune
        public static readonly string[] WithAi =
        {
            "CorbolPrompt", "CorbolIp", "CorbolSys", "CorbolSup", "CorbolPad", "CorbolCalc",
            "CorbolImg", "CorbolMusic", "CorbolFile", "Corbol3D", "CorbolZ"
        };

        static string root;   // i test ne usano una loro
        public static string Root
        {
            get { return root ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); }
            set { root = value; }
        }

        public static string PathOf(string app) { return Path.Combine(Root, app, "settings.txt"); }

        static Dictionary<string, string> Read(string path)
        {
            var d = new Dictionary<string, string>();
            if (!File.Exists(path)) return d;
            foreach (var ln in File.ReadAllLines(path, Encoding.UTF8))
            {
                int i = ln.IndexOf('=');
                if (i > 0) d[ln.Substring(0, i).Trim()] = ln.Substring(i + 1).Trim();
            }
            return d;
        }

        // Come AiSettings.Shared nelle app: "ai.shared" se c'è; se no comuni solo per chi non ha mai scelto un servizio
        public static bool Shared(string app)
        {
            try
            {
                var d = Read(PathOf(app));
                string v;
                if (d.TryGetValue("ai.shared", out v) && (v == "1" || v == "0")) return v == "1";
                return !d.ContainsKey("ai.provider");
            }
            catch (Exception) { return false; }
        }

        // Cambia solo la riga "ai.shared": le altre restano come sono, nello stesso ordine
        public static void SetShared(string app, bool on)
        {
            string path = PathOf(app);
            var lines = File.Exists(path) ? File.ReadAllLines(path, Encoding.UTF8).ToList() : new List<string>();
            string line = "ai.shared=" + (on ? "1" : "0");
            int at = lines.FindIndex(l => { int i = l.IndexOf('='); return i > 0 && l.Substring(0, i).Trim() == "ai.shared"; });
            if (at >= 0) lines[at] = line; else lines.Add(line);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllLines(path, lines.ToArray(), new UTF8Encoding(false));
        }

        // CorbolSup preparata dall'assistenza: l'assistente configurato in CorbolSup.ini accanto all'exe vale sempre
        public static bool ManagedBySupport(AppInfo app)
        {
            if (app.Name != "CorbolSup" || app.Exe == null) return false;
            try
            {
                string ini = Path.Combine(Path.GetDirectoryName(app.Exe), "CorbolSup.ini");
                return File.Exists(ini) && File.ReadAllLines(ini).Any(l => l.Trim().StartsWith("ai.", StringComparison.Ordinal));
            }
            catch (Exception) { return false; }
        }
    }

    // Quel che CorbolSuite mette nella finestra comune delle impostazioni (CorbolAiForm.cs, uguale in tutte le app
    // Corbol): qui valgono solo quelle comuni, e al posto delle opzioni dell'app c'è l'elenco di chi le segue
    static class AiPage
    {
        public static void ShowFor(IWin32Window owner, IEnumerable<AppInfo> apps) { AiSettingsWindow.ShowFor(owner, Host(apps)); }

        static AiFormHost Host(IEnumerable<AppInfo> apps)
        {
            var failed = new List<string>();
            var h = new AiFormHost
            {
                App = "CorbolSuite",
                Intro = L.T("Le impostazioni dell'assistente che valgono in tutte le app Corbol che le seguono: servizio, chiavi, modelli e dati personali. " +
                            "L'accensione, il modello dell'assistente locale e i permessi propri di ogni app si scelgono nell'app.",
                            "The assistant settings shared by all the Corbol apps that follow them: service, keys, models and personal data. " +
                            "Turning it on, the local assistant model and each app's own permissions are chosen in the app."),
                SharedOnly = true,
                Get = k => null, Set = delegate { }, Remove = delegate { }, Save = delegate { },   // CorbolSuite non ha impostazioni sue
                Protect = v => v, Unprotect = v => v,
                Anon = () => AiStore.NewAnonymizer(AiStore.Get("anon.level", Anonymizer.Standard)),
                AnonNote = L.T("Il servizio in rete riceve il segnaposto, mai il valore vero. Qui ci sono i dati del PC, nascosti in ogni app; quelli trovati nelle richieste si vedono nella stessa tabella dell'app che le ha fatte.",
                               "The online service gets the placeholder, never the real value. Here are the PC's data, hidden in every app; those found in requests are shown in the same table of the app that made them."),
                LocalSelectable = true,
                LocalNote = L.T("Il modello si sceglie e si scarica nelle impostazioni di ogni app (i file scaricati da un'app servono anche alle altre). CorbolMusic non ha l'assistente locale.",
                                "The model is chosen and downloaded in each app's settings (files downloaded by one app also serve the others). CorbolMusic has no local assistant."),
                OptionsTitle = L.T("App che seguono queste impostazioni", "Apps that follow these settings"),
                Changed = delegate
                {
                    if (failed.Count > 0)
                        MessageBox.Show(L.T("Non si è potuto cambiare:", "Could not change:") + "\n" + string.Join("\n", failed), "CorbolSuite", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            var running = new HashSet<string>();
            try { running = AppFinder.RunningNames(); } catch (Exception) { }
            foreach (var app in apps.Where(a => a.Installed && AppAiSettings.WithAi.Contains(a.Name)))
            {
                string name = app.Name;
                bool managed = AppAiSettings.ManagedBySupport(app), open = running.Contains(name.ToLowerInvariant());
                bool on = !managed && AppAiSettings.Shared(name);
                h.Options.Add(new AiOption
                {
                    Text = name, Inline = true, Enabled = !managed && !open,
                    Note = managed ? L.T("configurata dall'assistenza: usa le sue", "set up by support: uses its own")
                         : open ? L.T("aperta: chiudila per cambiare questa scelta", "open: close it to change this choice")
                         : on ? L.T("segue le impostazioni comuni", "follows the shared settings") : L.T("usa le sue impostazioni", "uses its own settings"),
                    Get = () => on,
                    Set = v => { try { AppAiSettings.SetShared(name, v); } catch (Exception ex) { failed.Add(name + ": " + ex.Message); } }
                });
            }
            h.Options.Add(new AiOption
            {
                Title = L.T("Agenti", "Agents"),
                Text = L.T("File, programmi e dispositivi solo all'assistente locale", "Files, programs and devices only to the local assistant"),
                Note = L.T("Vale in tutte le app: gli agenti (per esempio quello di CorbolPrompt) non mandano ai servizi in rete il contenuto di file, l'elenco dei programmi o i dispositivi della rete.",
                           "Applies to all apps: the agents (for example CorbolPrompt's) do not send file contents, the list of programs or network devices to online services."),
                Get = () => AiStore.Get("private.local", "0") == "1", Set = v => AiStore.Set("private.local", v ? "1" : "0")
            });
            return h;
        }
    }
}

namespace CorbolSuite
{
    // Il pulsante "Assistente IA" in alto, accanto a quello degli aggiornamenti
    sealed partial class MainForm
    {
        readonly Button aiButton = new Button { FlatStyle = FlatStyle.Flat, AutoSize = true, UseMnemonic = false, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        bool aiOpen;

        void AddAiButton()
        {
            aiButton.Text = L.T("Assistente IA", "AI assistant");
            aiButton.Padding = main.Padding;
            aiButton.Top = main.Top;
            aiButton.Click += delegate { ShowAiSettings(); };
            tips.SetToolTip(aiButton, L.T("Servizio, chiavi e dati personali dell'assistente per tutte le app Corbol",
                                          "Assistant service, keys and personal data for all the Corbol apps"));
            EventHandler place = delegate { LayoutHead(); };
            main.SizeChanged += place;
            aiButton.SizeChanged += place;
            head.Controls.Add(aiButton);
        }

        void ThemeAiButton()
        {
            aiButton.ForeColor = main.ForeColor;
            aiButton.BackColor = main.BackColor;
            aiButton.FlatAppearance.BorderColor = main.FlatAppearance.BorderColor;
            aiButton.FlatAppearance.MouseOverBackColor = main.FlatAppearance.MouseOverBackColor;
            aiButton.FlatAppearance.MouseDownBackColor = main.FlatAppearance.MouseDownBackColor;
        }

        // Anche dal menu dell'icona vicino all'orologio
        public void ShowAiSettings()
        {
            if (aiOpen) return;
            ComeToFront();
            aiOpen = true;
            try { AiPage.ShowFor(this, scan()); }
            finally { aiOpen = false; }
        }
    }
}
