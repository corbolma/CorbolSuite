// CorbolSuite: una finestra con tutte le app Corbol. Trova quelle installate e le apre; installa, aggiorna e rimuove (MainForm.Store.cs).
//   CorbolSuite.exe /install CorbolPad,CorbolImg   -> si apre e installa quelle app (lo usa l'installer)
//   CorbolSuite.exe /tray                        -> solo l'icona vicino all'orologio (avvio con Windows)
// C# 5 (csc di .NET Framework 4): niente interpolazione di stringhe né operatori ?. .
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Corbol;
using Microsoft.Win32;

[assembly: AssemblyTitle("CorbolSuite")]

namespace CorbolSuite
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SetCurrentProcessExplicitAppUserModelID(string id);

        [STAThread]
        static void Main(string[] args)
        {
            // Una sola finestra: il secondo avvio porta davanti la prima ed esce
            bool first, tray = args.Contains("/tray", StringComparer.OrdinalIgnoreCase);
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\CorbolSuite.Show", out first))
            {
                if (!first)
                {
                    if (tray) return;
                    AllowSetForegroundWindow(-1);
                    show.Set();
                    return;
                }
                try { SetProcessDPIAware(); } catch { }
                try { SetCurrentProcessExplicitAppUserModelID("Corbol.CorbolSuite"); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                L.LoadFromSettings();
                Link.Tr = L.T;
                var f = new MainForm(AppFinder.Scan, Theme.WindowsIsDark()) { Online = true, HideOnClose = true };
                int at = Array.FindIndex(args, a => a.Equals("/install", StringComparison.OrdinalIgnoreCase));
                if (at >= 0 && at + 1 < args.Length) f.InstallAtStart = args[at + 1].Split(',');
                var h = f.Handle;
                ThreadPool.RegisterWaitForSingleObject(show, delegate
                {
                    try { f.BeginInvoke((MethodInvoker)f.ComeToFront); } catch (InvalidOperationException) { } // si sta chiudendo
                }, null, -1, false);
                // L'installer chiude CorbolSuite con questo evento: la X la nasconde soltanto (stesso nome in Setup.cs)
                using (var exit = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\CorbolSuite.Exit"))
                using (new Tray(f))
                {
                    ThreadPool.RegisterWaitForSingleObject(exit, delegate
                    {
                        try { f.BeginInvoke((MethodInvoker)f.Quit); } catch (InvalidOperationException) { }
                    }, null, -1, true);
                    f.FormClosed += delegate { Application.ExitThread(); };
                    if (!tray) f.Show();
                    Application.Run();
                }
            }
        }
    }

    sealed partial class MainForm : Form
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string ids);

        readonly Func<List<AppInfo>> scan;
        readonly float scale;
        readonly Panel grid = new Panel { Dock = DockStyle.Fill };
        readonly VScrollBar bar = new VScrollBar { Visible = false, TabStop = false };   // quella automatica del Panel fa comparire anche l'orizzontale
        readonly Panel head = new Panel { Dock = DockStyle.Top };
        readonly Label title = new Label { AutoSize = true, UseMnemonic = false };
        readonly Label sub = new Label { AutoEllipsis = true, UseMnemonic = false };
        readonly Label other = new Label { AutoSize = true, UseMnemonic = false };
        readonly Panel foot = new Panel { Dock = DockStyle.Bottom };   // versione, autore, licenza, GitHub (come «Informazioni su» delle altre app)
        readonly LinkLabel about = new LinkLabel { AutoSize = true, UseMnemonic = false, LinkBehavior = LinkBehavior.HoverUnderline };
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 2000 };
        readonly ToolTip tips = new ToolTip();
        readonly HashSet<string> opening = new HashSet<string>();
        List<Tile> tiles = new List<Tile>();
        string signature;
        Theme theme;
        bool checking, errorShown, showOther, built;

        public MainForm(Func<List<AppInfo>> scan, bool dark)
        {
            this.scan = scan;
            theme = Theme.Get(dark);
            Text = "CorbolSuite";
            Font = new Font("Segoe UI", 9f);
            // Non CreateGraphics(): creerebbe già qui la finestra, e Windows potrebbe attivarla (OnActivated) mentre è a metà
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            ClientSize = new Size(S(900), S(560));
            MinimumSize = new Size(S(340), S(320));
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            title.Text = "CorbolSuite";
            title.Font = new Font("Segoe UI", 18f, FontStyle.Bold);
            title.Location = new Point(S(20), S(14));
            sub.Location = new Point(S(23), S(52));
            head.Height = S(84);
            sub.Height = S(20);
            main.Padding = new Padding(S(6), S(2), S(6), S(2));
            main.Top = S(16);
            main.Click += delegate { MainClicked(); };
            check.Padding = main.Padding;
            check.Click += delegate { CheckAgain(); };
            check.SizeChanged += delegate { LayoutHead(); };
            tips.SetToolTip(check, L.T("Chiede a GitHub le ultime versioni di tutte le app (F5)", "Asks GitHub for the latest version of every app (F5)"));
            AddAiButton();   // AiPage.cs
            head.Resize += delegate { sub.Width = head.ClientSize.Width - sub.Left - S(20); LayoutHead(); };
            head.Controls.Add(check);
            head.Controls.Add(main);
            head.Controls.Add(title);
            head.Controls.Add(sub);
            other.Text = L.T("Da installare", "Available to install");
            other.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            BuildFoot();
            Controls.Add(grid);
            Controls.Add(head);
            Controls.Add(foot);
            grid.Resize += delegate { Arrange(); };
            bar.ValueChanged += delegate { Place(); };

            Reload();
            ApplyTheme();
            timer.Tick += delegate { CheckRunning(); };
            timer.Start();
            SystemEvents.UserPreferenceChanged += OnPreference;
            built = true;
        }

        int S(int v) { return (int)Math.Round(v * scale); }

        // Pulsanti in alto a destra, accanto al titolo; se la finestra è stretta e coprirebbero il titolo
        // vanno sotto il conteggio delle app, su una o più righe, e l'intestazione si allunga
        void LayoutHead()
        {
            int right = head.ClientSize.Width - S(20);
            var all = mainShown ? new[] { aiButton, check, main } : new[] { aiButton, check };
            int width = all.Sum(b => b.Width) + S(8) * (all.Length - 1);
            bool below = right - width < title.Right + S(16);
            int top = below ? sub.Bottom + S(8) : S(16), start = below ? Math.Max(S(20), right - width) : right - width, x = start;
            foreach (var b in all)
            {
                if (x > start && x + b.Width > right) { x = start; top += b.Height + S(8); }
                b.Location = new Point(x, top);
                x += b.Width + S(8);
            }
            int h = below ? top + check.Height + S(12) : S(84);
            if (head.Height != h) head.Height = h;
        }

        // Riga in fondo: «CorbolSuite X.Y.Z · © 2026 Mauro Corboli · Licenza MIT · GitHub»
        void BuildFoot()
        {
            string pre = "CorbolSuite " + AppVersion.Text + "  ·  © 2026 " + AppVersion.Author + "  ·  ";
            string lic = L.T("Licenza MIT", "MIT License");
            about.Text = pre + lic + "  ·  GitHub";
            about.Links.Clear();
            about.Links.Add(pre.Length, lic.Length, AppVersion.RepoUrl + "/blob/main/LICENSE");
            about.Links.Add(pre.Length + lic.Length + 5, 6, AppVersion.RepoUrl);
            about.LinkClicked += (s, e) =>
            {
                try { Process.Start(new ProcessStartInfo((string)e.Link.LinkData) { UseShellExecute = true }).Dispose(); } catch { }
            };
            about.TabStop = false;   // le frecce e Tab restano per le app
            foot.Height = S(30);
            about.Location = new Point(S(20), S(7));
            foot.Controls.Add(about);
            // Finestra stretta: la riga va a capo invece di essere tagliata
            foot.Resize += delegate
            {
                about.MaximumSize = new Size(Math.Max(S(100), foot.ClientSize.Width - S(40)), 0);
                int h = about.Bottom + S(7);
                if (foot.Height != h) foot.Height = h;
            };
            foot.Paint += (s, e) => { using (var p = new Pen(theme.Border)) e.Graphics.DrawLine(p, 0, 0, foot.Width, 0); };
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            if (!built || Disposing || IsDisposed) return; // a metà costruzione o già chiusa
            Reload();       // nel frattempo si può aver installato, aggiornato o tolto qualcosa
            CheckRunning();
            CheckIfOld();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SystemEvents.UserPreferenceChanged -= OnPreference;
                timer.Dispose();
                tips.Dispose();
            }
            base.Dispose(disposing);
        }

        public bool HideOnClose;                    // c'è l'icona vicino all'orologio: la X nasconde la finestra
        public event Action HiddenToTray;
        public event Action<string> HiddenError;    // un errore mentre la finestra non si vede
        bool quitting;

        public List<AppInfo> ScanApps() { return scan(); }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (HideOnClose && !quitting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                if (HiddenToTray != null) HiddenToTray();
            }
            base.OnFormClosing(e);
        }

        public void Quit()
        {
            quitting = true;
            Close();
        }

        public void ComeToFront()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        // ---------- app ----------

        // Rilegge le app installate; se non è cambiato niente lascia i riquadri come sono
        void Reload()
        {
            var apps = scan();
            string sig = string.Join("|", apps.Select(a => a.Name + ">" + a.Exe + ">" + a.Version).ToArray());
            if (sig == signature) return;
            signature = sig;
            string focused = tiles.Where(t => t.Focused).Select(t => t.App.Name).FirstOrDefault();

            grid.SuspendLayout();
            grid.Controls.Clear();
            foreach (var t in tiles) t.Dispose();
            tiles = apps.Select(a => new Tile(a, theme, scale)).ToList();
            for (int i = 0; i < tiles.Count; i++)
            {
                var t = tiles[i];
                t.TabIndex = i;
                t.SetTheme(theme);
                t.Open += delegate { OpenApp(t.App); };
                t.Act += delegate { Enqueue(t.App.Name); };
                t.GotFocus += delegate { Reveal(t); };
                if (t.App.Installed) t.ContextMenuStrip = MenuFor(t);
                tips.SetToolTip(t, t.App.Installed ? t.App.Exe : L.T("Non installata su questo PC", "Not installed on this PC"));
                grid.Controls.Add(t);
            }
            other.Visible = showOther = apps.Any(a => !a.Installed) && apps.Any(a => a.Installed);
            grid.Controls.Add(other);
            grid.Controls.Add(bar);
            grid.ResumeLayout();
            RefreshStore();
            Arrange();
            var again = tiles.FirstOrDefault(t => t.App.Installed && (focused == null || t.App.Name == focused));
            if (again != null) ActiveControl = again;
        }

        void ShowCount()
        {
            int n = tiles.Count(t => t.App.Installed);
            errorShown = false;
            sub.ForeColor = theme.Dim;
            sub.Text = n == 0 ? L.T("Nessuna app Corbol installata su questo PC", "No Corbol app installed on this PC")
                : n == 1 ? L.T("1 app installata", "1 app installed")
                : L.F("{0} app installate", "{0} apps installed", n);
            int up = Updates().Count;
            if (up > 0) sub.Text += "  ·  " + (up == 1 ? L.T("1 aggiornamento", "1 update") : L.F("{0} aggiornamenti", "{0} updates", up));
            else if (AppFinder.Managed.All(latest.ContainsKey)) sub.Text += "  ·  " + L.T("tutto aggiornato", "everything up to date");
            tips.SetToolTip(sub, null);
        }

        ContextMenuStrip MenuFor(Tile t)
        {
            var m = new ContextMenuStrip();
            var open = m.Items.Add(L.T("Apri", "Open"));
            open.Font = new Font(open.Font, FontStyle.Bold);
            open.Click += delegate { OpenApp(t.App); };
            m.Items.Add(L.T("Mostra nella cartella", "Show in folder")).Click += delegate
            {
                try { Process.Start("explorer.exe", "/select,\"" + t.App.Exe + "\"").Dispose(); } catch (Exception ex) { ShowError(ex.Message); }
            };
            AddStoreItems(m, t);
            t.Disposed += delegate { m.Dispose(); };
            return m;
        }

        // In un thread a parte: un'app bloccata non deve bloccare questa finestra
        public void OpenApp(AppInfo app)
        {
            if (!opening.Add(app.Name)) return;
            if (errorShown) ShowCount();
            new Thread(delegate ()
            {
                string err = null;
                try { AppFinder.Open(app); }
                catch (Exception ex) { err = ex.Message; }
                Post(delegate
                {
                    opening.Remove(app.Name);
                    if (err != null) ShowError(app.Name + ": " + err);
                    CheckRunning();
                });
            }) { IsBackground = true }.Start();
        }

        void ShowError(string msg)
        {
            errorShown = true;
            sub.ForeColor = theme.Error;
            sub.Text = msg;
            tips.SetToolTip(sub, msg);
            if (!Visible && HiddenError != null) HiddenError(msg);
        }

        // Quali app sono aperte: l'elenco dei processi si legge fuori dal thread della finestra
        void CheckRunning()
        {
            if (checking || !Visible || WindowState == FormWindowState.Minimized) return;
            checking = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                HashSet<string> names = null;
                try { names = AppFinder.RunningNames(); } catch { }
                Post(delegate
                {
                    checking = false;
                    if (names != null) SetRunning(names);
                });
            });
        }

        public void SetRunning(HashSet<string> names)
        {
            foreach (var t in tiles) t.Running = t.App.Installed && names.Contains(t.App.Name.ToLowerInvariant());
        }

        void Post(MethodInvoker m)
        {
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(m); }
            catch (InvalidOperationException) { } // finestra chiusa nel frattempo
        }

        // ---------- aspetto ----------

        int columns = 1;

        // Quante colonne entrano e se serve la barra verticale
        void Arrange()
        {
            int high = 0;
            foreach (bool scroll in new[] { false, true })
            {
                high = Place(scroll ? bar.Width : 0, 0);
                if (high <= grid.ClientSize.Height) { bar.Visible = false; return; }
            }
            int page = Math.Max(1, grid.ClientSize.Height);
            bar.SetBounds(grid.ClientSize.Width - bar.Width, 0, bar.Width, page);
            bar.SmallChange = S(40);
            bar.LargeChange = page;
            bar.Maximum = high - 1;   // con LargeChange = pagina il valore massimo raggiungibile è high - page
            bar.Value = Math.Min(bar.Value, Math.Max(0, high - page));
            bar.Visible = true;
            Place();
        }

        void Place() { Place(bar.Width, bar.Value); }

        // Mette i riquadri in colonne larghe uguali, le app non installate sotto il loro titolo; restituisce l'altezza totale
        int Place(int barWidth, int scrolled)
        {
            int m = S(20), gap = S(12), th = S(92), y = -scrolled;
            int w = Math.Max(S(200), grid.ClientSize.Width - barWidth - 2 * m);
            columns = Math.Max(1, (w + gap) / (S(270) + gap));
            int tw = (w - gap * (columns - 1)) / columns;
            grid.SuspendLayout();
            foreach (bool on in new[] { true, false })
            {
                var part = tiles.Where(t => t.App.Installed == on).ToList();
                if (part.Count == 0) continue;
                if (!on && showOther)
                {
                    other.Location = new Point(m, y + S(10));
                    y += S(40);
                }
                for (int i = 0; i < part.Count; i++)
                    part[i].SetBounds(m + (i % columns) * (tw + gap), y + (i / columns) * (th + gap), tw, th);
                y += (part.Count + columns - 1) / columns * (th + gap);
            }
            grid.ResumeLayout();
            return y + scrolled + S(8);
        }

        void ScrollTo(int v)
        {
            if (bar.Visible) bar.Value = Math.Max(0, Math.Min(v, bar.Maximum + 1 - bar.LargeChange));
        }

        void Reveal(Tile t)
        {
            if (t.Top < 0) ScrollTo(bar.Value + t.Top - S(8));
            else if (t.Bottom > grid.ClientSize.Height) ScrollTo(bar.Value + t.Bottom - grid.ClientSize.Height + S(8));
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            ScrollTo(bar.Value - e.Delta * S(80) / 120);
        }

        protected override void OnLoad(EventArgs e) { base.OnLoad(e); Arrange(); RefreshStore(); }

        // Frecce: si spostano tra i riquadri delle app installate
        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            int d = k == Keys.Left ? -1 : k == Keys.Right ? 1 : k == Keys.Up ? -columns : k == Keys.Down ? columns : 0;
            if (d != 0)
            {
                var inst = tiles.Where(t => t.App.Installed).ToList();
                int i = inst.FindIndex(t => t.Focused);
                int j = i < 0 ? 0 : i + d;
                if (j >= 0 && j < inst.Count) { inst[j].Focus(); }
                return true;
            }
            if (k == Keys.F5) { CheckAgain(); return true; }
            return base.ProcessCmdKey(ref msg, k);
        }

        void OnPreference(object s, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General) return;
            Post(delegate
            {
                bool dark = Theme.WindowsIsDark();
                if (dark == theme.Dark) return;
                theme = Theme.Get(dark);
                ApplyTheme();
            });
        }

        void ApplyTheme()
        {
            BackColor = head.BackColor = grid.BackColor = foot.BackColor = theme.Back;
            about.ForeColor = theme.Dim;
            about.LinkColor = about.ActiveLinkColor = about.VisitedLinkColor = theme.Accent;
            foot.Invalidate();
            title.ForeColor = main.ForeColor = theme.Text;
            main.BackColor = theme.Card;
            main.FlatAppearance.BorderColor = theme.Border;
            main.FlatAppearance.MouseOverBackColor = theme.CardHover;
            main.FlatAppearance.MouseDownBackColor = theme.CardPressed;
            ThemeLike(aiButton);
            ThemeLike(check);
            other.ForeColor = theme.Dim;
            sub.ForeColor = errorShown ? theme.Error : theme.Dim;
            foreach (var t in tiles) t.SetTheme(theme);
            TitleBar();
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); if (theme != null) TitleBar(); }

        void TitleBar()
        {
            if (!IsHandleCreated) return;
            try { SetWindowTheme(bar.Handle, theme.Dark ? "DarkMode_Explorer" : "Explorer", null); } catch { } // barra di scorrimento
            int dark = theme.Dark ? 1 : 0;
            try { if (DwmSetWindowAttribute(Handle, 20, ref dark, 4) != 0) DwmSetWindowAttribute(Handle, 19, ref dark, 4); } catch { }
        }
    }
}
