// Pagina "Assistente IA": le impostazioni comuni dell'assistente per tutte le app Corbol (CorbolAi.cs, AiStore,
// %APPDATA%\Corbol\ai.txt) e, per ogni app installata, se segue quelle comuni o le sue ("ai.shared" nel suo
// settings.txt). Il modello dell'assistente locale, l'accensione e i permessi propri restano in ogni app.
// C# 5 (csc di .NET Framework 4): niente interpolazione di stringhe né operatori ?. .
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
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

    sealed class AiPage : Form
    {
        const int L0 = 20, Field = 170, FieldW = 330, Width0 = 540;
        static readonly string[] AnonLevels = { Anonymizer.Standard, Anonymizer.Max, Anonymizer.Off };
        static readonly string[] Efforts = { "", "low", "medium", "high" };

        readonly Panel body = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        readonly RadioButton rCode = new RadioButton(), rClaude = new RadioButton(), rOpen = new RadioButton(), rLocal = new RadioButton();
        readonly ComboBox cCodeModel = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly ComboBox cAccount = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly CheckBox chWeb = new CheckBox();
        readonly TextBox tClaudeKey = new TextBox { UseSystemPasswordChar = true };
        readonly ComboBox cClaudeModel = new ComboBox();
        readonly ComboBox cEffort = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly ComboBox cPreset = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly TextBox tUrl = new TextBox(), tKey = new TextBox { UseSystemPasswordChar = true }, tModel = new TextBox();
        readonly ComboBox cAnon = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly TextBox tWords = new TextBox();
        readonly CheckBox chPrivLocal = new CheckBox();
        readonly Label lTest = new Label { AutoSize = true, ForeColor = Color.DimGray };
        readonly Button btTest = new Button();
        readonly List<string> accountDirs = new List<string>();
        readonly Dictionary<string, CheckBox> appBoxes = new Dictionary<string, CheckBox>();
        readonly Dictionary<string, bool> appWas = new Dictionary<string, bool>();
        readonly ToolTip tips = new ToolTip { AutoPopDelay = 15000 };
        CancellationTokenSource testCts;
        int y;

        public static void ShowFor(IWin32Window owner, IEnumerable<AppInfo> apps)
        {
            using (var f = new AiPage(apps)) f.ShowDialog(owner);
        }

        AiPage(IEnumerable<AppInfo> apps)
        {
            Text = L.T("Assistente IA - CorbolSuite", "AI assistant - CorbolSuite");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleDimensions = new SizeF(96f, 96f); AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 9f);
            BackColor = Color.White;

            y = 14;
            Note(L.T("Le impostazioni dell'assistente che valgono in tutte le app Corbol che le seguono: servizio, chiavi, modelli e dati personali. " +
                     "L'accensione, il modello dell'assistente locale e i permessi propri di ogni app si scelgono nell'app.",
                     "The assistant settings shared by all the Corbol apps that follow them: service, keys, models and personal data. " +
                     "Turning it on, the local assistant model and each app's own permissions are chosen in the app."), L0, 0);
            y += 6;

            // ---- Claude Code ----
            Option(rCode, L.T("Claude Code (abbonamento Claude, nessuna chiave)", "Claude Code (Claude subscription, no key)"));
            cCodeModel.Items.Add(L.T("(predefinito)", "(default)"));
            cCodeModel.Items.AddRange(ClaudeCodeEngine.Models);
            Row(L.T("Modello:", "Model:"), cCodeModel, 200);
            Row(L.T("Account:", "Account:"), cAccount, FieldW);
            cAccount.DropDown += delegate { FillAccounts(SelectedAccount()); };   // dopo il login compare l'email
            if (ClaudeCodeEngine.FindExe() == null)
                Note(L.T("Claude Code non è installato su questo PC.", "Claude Code is not installed on this PC."), Field, 0);
            chWeb.Text = L.T("Permetti di cercare e leggere siti internet", "Allow searching and reading websites");
            Check(chWeb, L0 + 20);
            y += 8;

            // ---- Claude ----
            Option(rClaude, L.T("Claude (API Anthropic, con chiave)", "Claude (Anthropic API, with key)"));
            Row(L.T("Chiave API:", "API key:"), tClaudeKey, FieldW);
            cClaudeModel.Items.AddRange(ClaudeEngine.Models);
            Row(L.T("Modello:", "Model:"), cClaudeModel, 200);
            cEffort.Items.AddRange(new object[] { L.T("Predefinito del modello", "Model default"), L.T("Basso (più veloce)", "Low (faster)"),
                                                  L.T("Medio", "Medium"), L.T("Alto (più accurato)", "High (more thorough)") });
            Row(L.T("Impegno:", "Effort:"), cEffort, 200);
            y += 8;

            // ---- compatibile OpenAI ----
            Option(rOpen, L.T("Compatibile OpenAI (Mistral, OpenAI, Groq, OpenRouter, Ollama, LM Studio...)", "OpenAI-compatible (Mistral, OpenAI, Groq, OpenRouter, Ollama, LM Studio...)"));
            foreach (var pr in AiPresets.All) cPreset.Items.Add(pr.Name + (pr.Local ? " " + L.T("(sul PC)", "(on this PC)") : ""));
            cPreset.Items.Add(L.T("Altro (indirizzo a mano)", "Other (type the address)"));
            cPreset.SelectionChangeCommitted += delegate { PresetChosen(); };
            Row(L.T("Servizio:", "Service:"), cPreset, 200);
            Row(L.T("Indirizzo:", "Address:"), tUrl, FieldW);
            tUrl.TextChanged += delegate { var pr = AiPresets.ByUrl(tUrl.Text.Trim()); int i = pr != null ? Array.IndexOf(AiPresets.All, pr) : AiPresets.All.Length; if (cPreset.SelectedIndex != i) cPreset.SelectedIndex = i; };
            Row(L.T("Chiave API:", "API key:"), tKey, FieldW);
            Row(L.T("Modello:", "Model:"), tModel, 200);
            y += 8;

            // ---- assistente locale ----
            Option(rLocal, L.T("Assistente locale sul PC: gratis, i dati non escono", "Local assistant on this PC: free, data stays here"));
            Note(L.T("Il modello si sceglie e si scarica nelle impostazioni di ogni app (i file scaricati da un'app servono anche alle altre). CorbolMusic non ha l'assistente locale.",
                     "The model is chosen and downloaded in each app's settings (files downloaded by one app also serve the others). CorbolMusic has no local assistant."), L0 + 20, 0);
            y += 10;

            // ---- dati personali ----
            Title(L.T("Dati personali verso i servizi in rete", "Personal data sent to online services"));
            cAnon.Items.AddRange(new object[] {
                L.T("Nascondili ai servizi in rete (consigliato)", "Hide them from online services (recommended)"),
                L.T("Nascondi tutto, anche IP di casa e nomi dei file", "Hide everything, also home IPs and file names"),
                L.T("Non nasconderli", "Do not hide them") });
            Row(L.T("Dati personali:", "Personal data:"), cAnon, FieldW);
            Row(L.T("Parole riservate:", "Private words:"), tWords, FieldW);
            Note(L.T("Nome del PC e dell'utente, email, telefoni, IBAN, codici fiscali, chiavi API... partono come segnaposti ([EMAIL_1]) e nella risposta tornano veri, solo sul PC. Le parole riservate (separate da ;), per esempio nomi di clienti, partono anche loro come segnaposti.",
                     "PC and user name, emails, phone numbers, IBANs, tax codes, API keys... leave as placeholders ([EMAIL_1]) and come back real in the answer, only on this PC. Private words (separated by ;), for example customer names, also leave as placeholders."), L0 + 20, 0);
            chPrivLocal.Text = L.T("File, programmi e dispositivi solo all'assistente locale", "Files, programs and devices only to the local assistant");
            Check(chPrivLocal, L0 + 20);
            tips.SetToolTip(chPrivLocal, L.T("Gli agenti delle app (per esempio quello di CorbolPrompt) non mandano ai servizi in rete il contenuto di file, l'elenco dei programmi o i dispositivi della rete.",
                                             "The apps' agents (for example CorbolPrompt's) do not send file contents, the list of programs or network devices to online services."));
            y += 10;

            // ---- app ----
            Title(L.T("App che seguono queste impostazioni", "Apps that follow these settings"));
            var installed = apps.Where(a => a.Installed && AppAiSettings.WithAi.Contains(a.Name)).ToList();
            if (installed.Count == 0) Note(L.T("Nessuna app con l'assistente installata.", "No app with the assistant installed."), L0 + 20, 0);
            HashSet<string> running = new HashSet<string>();
            try { running = AppFinder.RunningNames(); } catch (Exception) { }
            foreach (var a in installed)
            {
                var ch = new CheckBox { Text = a.Name, AutoSize = true };
                bool managed = AppAiSettings.ManagedBySupport(a);
                bool on = !managed && AppAiSettings.Shared(a.Name);
                ch.Checked = on;
                appWas[a.Name] = on;
                Check(ch, L0 + 20);
                y -= 4;
                string why = managed ? L.T("configurata dall'assistenza (CorbolSup.ini): usa sempre le sue", "set up by support (CorbolSup.ini): always uses its own")
                           : running.Contains(a.Name.ToLowerInvariant()) ? L.T("aperta: chiudila per cambiare questa scelta, o cambiala dalle sue impostazioni", "open: close it to change this choice, or change it from its settings")
                           : on ? L.T("segue le impostazioni comuni", "follows the shared settings") : L.T("usa le sue impostazioni", "uses its own settings");
                var lw = new Label { Text = why, AutoSize = true, ForeColor = Color.DimGray, Location = new Point(L0 + 170, ch.Top + 3) };
                body.Controls.Add(lw);
                if (managed || running.Contains(a.Name.ToLowerInvariant())) ch.Enabled = false;
                else appBoxes[a.Name] = ch;
                y += 4;
            }
            y += 10;

            // ---- prova ----
            btTest.Text = L.T("Prova connessione", "Test connection");
            btTest.Location = new Point(L0, y); btTest.Size = new Size(150, 28);
            btTest.Click += delegate { Test(); };
            lTest.Location = new Point(L0 + 160, y + 6); lTest.MaximumSize = new Size(Width0 - L0 - 180, 0);
            body.Controls.Add(btTest); body.Controls.Add(lTest);
            y += 44;

            // ---- pulsanti in fondo, sempre visibili ----
            var foot = new Panel { Dock = DockStyle.Bottom, Height = 52 };
            var ok = new Button { Text = "OK", Size = new Size(90, 30), Location = new Point(Width0 - 200, 10) };
            var cancel = new Button { Text = L.T("Annulla", "Cancel"), Size = new Size(90, 30), Location = new Point(Width0 - 104, 10), DialogResult = DialogResult.Cancel };
            ok.Click += delegate { if (Save()) { DialogResult = DialogResult.OK; Close(); } };
            foot.Controls.Add(ok); foot.Controls.Add(cancel);
            AcceptButton = ok; CancelButton = cancel;
            Controls.Add(body);
            Controls.Add(foot);   // aggiunto dopo: si aggancia in basso per primo, il corpo riempie il resto
            ClientSize = new Size(Width0, y + foot.Height);
            FormClosing += delegate { if (testCts != null) testCts.Cancel(); };

            LoadValues();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);   // qui la scala per i DPI è già applicata
            // non più alta dello schermo: il corpo scorre, OK e Annulla restano in fondo
            var wa = Screen.FromControl(Owner ?? this).WorkingArea;
            if (Height > wa.Height)
            {
                Size = new Size(Width + SystemInformation.VerticalScrollBarWidth, wa.Height);
                Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top);
            }
        }

        // ---------- costruzione ----------

        void Option(RadioButton r, string text)
        {
            r.Text = text; r.AutoSize = true; r.Location = new Point(L0, y);
            r.Font = new Font(Font, FontStyle.Bold);
            body.Controls.Add(r);
            y += 28;
        }

        void Title(string text)
        {
            var l = new Label { Text = text, AutoSize = true, Location = new Point(L0, y), Font = new Font(Font, FontStyle.Bold) };
            body.Controls.Add(l);
            y += 26;
        }

        void Row(string label, Control c, int width)
        {
            var l = new Label { Text = label, AutoSize = true, Location = new Point(L0 + 20, y + 4) };
            c.Location = new Point(Field, y); c.Width = width;
            body.Controls.Add(l); body.Controls.Add(c);
            y += 30;
        }

        void Check(CheckBox c, int x)
        {
            c.AutoSize = true; c.Location = new Point(x, y);
            body.Controls.Add(c);
            y += 26;
        }

        void Note(string text, int x, int extra)
        {
            var l = new Label { Text = text, AutoSize = true, MaximumSize = new Size(Width0 - x - 20, 0), ForeColor = Color.DimGray, Location = new Point(x, y) };
            body.Controls.Add(l);
            y += l.GetPreferredSize(new Size(Width0 - x - 20, 0)).Height + 6 + extra;
        }

        // ---------- valori ----------

        void LoadValues()
        {
            string p = AiStore.Get("provider", "claudecode");
            (p == "claude" ? rClaude : p == "openai" ? rOpen : p == "local" ? rLocal : rCode).Checked = true;
            string cm = AiStore.Get("claudecode.model", "");
            int ci = Array.IndexOf(ClaudeCodeEngine.Models, cm);
            if (ci < 0 && cm.Length > 0) { cCodeModel.Items.Add(cm); ci = cCodeModel.Items.Count - 2; }   // nome completo scritto a mano
            cCodeModel.SelectedIndex = ci + 1;
            FillAccounts(AiStore.Get("claudecode.config", ""));
            chWeb.Checked = AiStore.Get("claudecode.web", "0") == "1";
            tClaudeKey.Text = AiStore.GetSecret("claude.key");
            cClaudeModel.Text = AiStore.Get("claude.model", ClaudeEngine.DefaultModel);
            cEffort.SelectedIndex = Math.Max(0, Array.IndexOf(Efforts, AiStore.Get("claude.effort", "")));
            tUrl.Text = AiStore.Get("openai.url", "https://api.openai.com/v1");
            tKey.Text = AiStore.GetSecret("openai.key");
            tModel.Text = AiStore.Get("openai.model", "");
            cAnon.SelectedIndex = Math.Max(0, Array.IndexOf(AnonLevels, AiStore.Get("anon.level", Anonymizer.Standard)));
            tWords.Text = AiStore.Get("anon.words", "").Replace("\n", "; ");
            chPrivLocal.Checked = AiStore.Get("private.local", "0") == "1";
        }

        string Provider { get { return rClaude.Checked ? "claude" : rOpen.Checked ? "openai" : rLocal.Checked ? "local" : "claudecode"; } }
        string CodeModel { get { return cCodeModel.SelectedIndex <= 0 ? "" : cCodeModel.Text; } }
        string ClaudeModel { get { return cClaudeModel.Text.Trim().Length > 0 ? cClaudeModel.Text.Trim() : ClaudeEngine.DefaultModel; } }

        // Si scrive solo ciò che è cambiato: il file comune lo leggono anche le app aperte
        static void Put(string key, string v) { if (AiStore.Get(key, null) != v) AiStore.Set(key, v); }
        static void PutSecret(string key, string v) { if (AiStore.GetSecret(key) != v) AiStore.SetSecret(key, v); }

        bool Save()
        {
            if (rClaude.Checked && tClaudeKey.Text.Trim().Length == 0) return Warn(L.T("Manca la chiave API di Claude.", "The Claude API key is missing."));
            if (rOpen.Checked && (tUrl.Text.Trim().Length == 0 || tModel.Text.Trim().Length == 0))
                return Warn(L.T("Manca l'indirizzo o il modello del servizio compatibile OpenAI.", "The OpenAI-compatible service address or model is missing."));
            Put("provider", Provider);
            Put("claudecode.model", CodeModel);
            Put("claudecode.config", SelectedAccount());
            Put("claudecode.web", chWeb.Checked ? "1" : "0");
            PutSecret("claude.key", tClaudeKey.Text.Trim());
            Put("claude.model", ClaudeModel);
            Put("claude.effort", Efforts[Math.Max(0, cEffort.SelectedIndex)]);
            var pr = AiPresets.ByUrl(tUrl.Text.Trim());
            Put("openai.preset", pr != null ? pr.Id : "");
            Put("openai.url", tUrl.Text.Trim());
            PutSecret("openai.key", tKey.Text.Trim());
            Put("openai.model", tModel.Text.Trim());
            Put("anon.level", AnonLevels[Math.Max(0, cAnon.SelectedIndex)]);
            Put("anon.words", string.Join(";", tWords.Text.Split(';').Select(w => w.Trim()).Where(w => w.Length > 0)));
            Put("private.local", chPrivLocal.Checked ? "1" : "0");

            var failed = new List<string>();
            foreach (var kv in appBoxes)
            {
                if (kv.Value.Checked == appWas[kv.Key]) continue;
                try { AppAiSettings.SetShared(kv.Key, kv.Value.Checked); }
                catch (Exception ex) { failed.Add(kv.Key + ": " + ex.Message); }
            }
            if (failed.Count > 0)
                MessageBox.Show(this, L.T("Non si è potuto cambiare:", "Could not change:") + "\n" + string.Join("\n", failed), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return true;
        }

        bool Warn(string text)
        {
            MessageBox.Show(this, text, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }

        void PresetChosen()
        {
            int i = cPreset.SelectedIndex;
            if (i < 0 || i >= AiPresets.All.Length) return;
            var pr = AiPresets.All[i];
            tUrl.Text = pr.Url;
            if (tModel.Text.Trim().Length == 0 || AiPresets.All.Any(x => x.ModelHint == tModel.Text.Trim())) tModel.Text = pr.ModelHint;
            rOpen.Checked = true;
        }

        void FillAccounts(string select)
        {
            cAccount.Items.Clear();
            accountDirs.Clear();
            foreach (var a in ClaudeCodeEngine.Accounts()) { cAccount.Items.Add(a.Label); accountDirs.Add(a.Dir); }
            int i = accountDirs.FindIndex(d => string.Equals(d, select ?? "", StringComparison.OrdinalIgnoreCase));
            if (i < 0 && !string.IsNullOrEmpty(select)) { cAccount.Items.Add(select); accountDirs.Add(select); i = accountDirs.Count - 1; }
            cAccount.SelectedIndex = Math.Max(0, i);
        }

        string SelectedAccount()
        {
            int i = cAccount.SelectedIndex;
            return i >= 0 && i < accountDirs.Count ? accountDirs[i] : "";
        }

        // ---------- prova ----------

        // Una domanda minima al servizio scelto con i valori della finestra (non ancora salvati)
        void Test()
        {
            if (testCts != null) { testCts.Cancel(); return; }
            IAiEngine e;
            if (rLocal.Checked) { ShowTest(L.T("L'assistente locale si prova dalle impostazioni di un'app.", "The local assistant is tested from an app's settings."), Color.DimGray); return; }
            if (rClaude.Checked)
            {
                if (tClaudeKey.Text.Trim().Length == 0) { ShowTest(L.T("Manca la chiave API di Claude.", "The Claude API key is missing."), Color.Firebrick); return; }
                e = new ClaudeEngine { ApiKey = tClaudeKey.Text.Trim(), Model = ClaudeModel };
            }
            else if (rOpen.Checked)
            {
                if (tUrl.Text.Trim().Length == 0 || tModel.Text.Trim().Length == 0) { ShowTest(L.T("Manca l'indirizzo o il modello.", "The address or model is missing."), Color.Firebrick); return; }
                e = new OpenAiEngine { BaseUrl = tUrl.Text.Trim(), ApiKey = tKey.Text.Trim(), Model = tModel.Text.Trim(), Local = AiCore.IsLocalUrl(tUrl.Text.Trim()) };
            }
            else
            {
                if (ClaudeCodeEngine.FindExe() == null) { ShowTest(L.T("Claude Code non è installato su questo PC.", "Claude Code is not installed on this PC."), Color.Firebrick); return; }
                e = new ClaudeCodeEngine { Model = CodeModel, ConfigDir = SelectedAccount() };
            }
            var req = AiRequest.Simple("Reply with exactly the word OK and nothing else.", "Test");
            req.MaxTokens = 64;
            var cts = testCts = new CancellationTokenSource();
            btTest.Text = L.T("Ferma la prova", "Stop the test");
            ShowTest(L.F("Prova di {0} in corso...", "Testing {0}...", e.Name), Color.DimGray);
            var sw = Stopwatch.StartNew();
            ThreadPool.QueueUserWorkItem(delegate
            {
                AiResult r;
                try { r = e.Run(req, null, cts.Token); }
                catch (Exception ex) { r = new AiResult { Error = ex.Message }; }
                double secs = sw.Elapsed.TotalSeconds;
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        testCts = null;
                        btTest.Text = L.T("Prova connessione", "Test connection");
                        if (r.Cancelled) ShowTest(L.T("Prova fermata.", "Test stopped."), Color.DimGray);
                        else if (r.Ok) ShowTest(L.F("Funziona: {0} ha risposto in {1} s.", "It works: {0} answered in {1} s.", e.Name, secs.ToString("0.0")), Color.FromArgb(21, 128, 61));
                        else ShowTest(r.Error, Color.Firebrick);
                    });
                }
                catch (InvalidOperationException) { }   // finestra già chiusa
            });
        }

        void ShowTest(string text, Color c) { lTest.Text = text; lTest.ForeColor = c; }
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
            EventHandler place = delegate { aiButton.Left = main.Left - S(8) - aiButton.Width; };
            main.LocationChanged += place;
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
