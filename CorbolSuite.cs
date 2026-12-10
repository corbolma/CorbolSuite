// CorbolSuite: una finestra con tutte le app Corbol. Fase 1: trova quelle installate e le apre.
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
        static void Main()
        {
            // Una sola finestra: il secondo avvio porta davanti la prima ed esce
            bool first;
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\CorbolSuite.Show", out first))
            {
                if (!first)
                {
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
                var f = new MainForm(AppFinder.Scan, Theme.WindowsIsDark());
                var h = f.Handle;
                ThreadPool.RegisterWaitForSingleObject(show, delegate
                {
                    try { f.BeginInvoke((MethodInvoker)f.ComeToFront); } catch (InvalidOperationException) { } // si sta chiudendo
                }, null, -1, false);
                Application.Run(f);
            }
        }
    }

    sealed class MainForm : Form
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string ids);

        readonly Func<List<AppInfo>> scan;
        readonly float scale;
        readonly Panel grid = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        readonly Panel head = new Panel { Dock = DockStyle.Top };
        readonly Label title = new Label { AutoSize = true, UseMnemonic = false };
        readonly Label sub = new Label { AutoSize = true, UseMnemonic = false };
        readonly Label other = new Label { AutoSize = true, UseMnemonic = false };
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 2000 };
        readonly ToolTip tips = new ToolTip();
        readonly HashSet<string> opening = new HashSet<string>();
        List<Tile> tiles = new List<Tile>();
        string signature;
        Theme theme;
        bool checking, errorShown, showOther;

        public MainForm(Func<List<AppInfo>> scan, bool dark)
        {
            this.scan = scan;
            theme = Theme.Get(dark);
            Text = "CorbolSuite";
            Font = new Font("Segoe UI", 9f);
            using (var g = CreateGraphics()) scale = g.DpiX / 96f;
            ClientSize = new Size(S(900), S(560));
            MinimumSize = new Size(S(340), S(320));
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            title.Text = "CorbolSuite";
            title.Font = new Font("Segoe UI", 18f, FontStyle.Bold);
            title.Location = new Point(S(20), S(14));
            sub.Location = new Point(S(23), S(52));
            head.Height = S(84);
            head.Controls.Add(title);
            head.Controls.Add(sub);
            other.Text = L.T("Altre app Corbol", "Other Corbol apps");
            other.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            Controls.Add(grid);
            Controls.Add(head);
            grid.Resize += delegate { Arrange(); };

            Reload();
            ApplyTheme();
            timer.Tick += delegate { CheckRunning(); };
            timer.Start();
            SystemEvents.UserPreferenceChanged += OnPreference;
        }

        int S(int v) { return (int)Math.Round(v * scale); }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            Reload();       // nel frattempo si può aver installato, aggiornato o tolto qualcosa
            CheckRunning();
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

        public void ComeToFront()
        {
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Show();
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
                t.Open += delegate { OpenApp(t); };
                if (t.App.Installed) t.ContextMenuStrip = MenuFor(t);
                tips.SetToolTip(t, t.App.Installed ? t.App.Exe : L.T("Non installata su questo PC", "Not installed on this PC"));
                grid.Controls.Add(t);
            }
            other.Visible = showOther = apps.Any(a => !a.Installed) && apps.Any(a => a.Installed);
            grid.Controls.Add(other);
            grid.ResumeLayout();
            ShowCount();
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
        }

        ContextMenuStrip MenuFor(Tile t)
        {
            var m = new ContextMenuStrip();
            var open = m.Items.Add(L.T("Apri", "Open"));
            open.Font = new Font(open.Font, FontStyle.Bold);
            open.Click += delegate { OpenApp(t); };
            m.Items.Add(L.T("Mostra nella cartella", "Show in folder")).Click += delegate
            {
                try { Process.Start("explorer.exe", "/select,\"" + t.App.Exe + "\"").Dispose(); } catch (Exception ex) { ShowError(ex.Message); }
            };
            t.Disposed += delegate { m.Dispose(); };
            return m;
        }

        // In un thread a parte: un'app bloccata non deve bloccare questa finestra
        void OpenApp(Tile t)
        {
            var app = t.App;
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
        }

        // Quali app sono aperte: l'elenco dei processi si legge fuori dal thread della finestra
        void CheckRunning()
        {
            if (checking || WindowState == FormWindowState.Minimized) return;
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

        // Riquadri in colonne larghe uguali, quante ne entrano; le app non installate sotto il loro titolo
        void Arrange()
        {
            if (tiles.Count == 0) return;
            int m = S(20), gap = S(12), th = S(92);
            // la barra verticale si conta da subito, se servirà: altrimenti i riquadri sporgono e ne compare una orizzontale
            int w = 0;
            foreach (int bar in new[] { 0, SystemInformation.VerticalScrollBarWidth })
            {
                w = Math.Max(S(200), grid.Width - bar - 2 * m);
                columns = Math.Max(1, (w + gap) / (S(250) + gap));
                int inst = tiles.Count(t => t.App.Installed), no = tiles.Count - inst;
                int rows = (inst + columns - 1) / columns + (no + columns - 1) / columns;
                if (rows * (th + gap) + (showOther ? S(40) : 0) + S(8) <= grid.Height) break;
            }
            int tw = (w - gap * (columns - 1)) / columns;
            int dy = grid.AutoScrollPosition.Y, y = 0;
            grid.SuspendLayout();
            foreach (bool on in new[] { true, false })
            {
                var part = tiles.Where(t => t.App.Installed == on).ToList();
                if (part.Count == 0) continue;
                if (!on && showOther)
                {
                    y += S(10);
                    other.Location = new Point(m, y + dy);
                    y += S(30);
                }
                for (int i = 0; i < part.Count; i++)
                    part[i].SetBounds(m + (i % columns) * (tw + gap), y + (i / columns) * (th + gap) + dy, tw, th);
                y += (part.Count + columns - 1) / columns * (th + gap);
            }
            grid.AutoScrollMinSize = new Size(0, y + S(8));
            grid.ResumeLayout();
        }

        // Frecce: si spostano tra i riquadri delle app installate
        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            int d = k == Keys.Left ? -1 : k == Keys.Right ? 1 : k == Keys.Up ? -columns : k == Keys.Down ? columns : 0;
            if (d != 0)
            {
                var inst = tiles.Where(t => t.App.Installed).ToList();
                int i = inst.FindIndex(t => t.Focused);
                int j = i < 0 ? 0 : i + d;
                if (j >= 0 && j < inst.Count) { inst[j].Focus(); grid.ScrollControlIntoView(inst[j]); }
                return true;
            }
            if (k == Keys.F5) { Reload(); CheckRunning(); return true; }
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
            BackColor = head.BackColor = grid.BackColor = theme.Back;
            title.ForeColor = theme.Text;
            other.ForeColor = theme.Dim;
            sub.ForeColor = errorShown ? theme.Error : theme.Dim;
            foreach (var t in tiles) t.SetTheme(theme);
            TitleBar();
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); if (theme != null) TitleBar(); }

        void TitleBar()
        {
            if (!IsHandleCreated) return;
            try { SetWindowTheme(grid.Handle, theme.Dark ? "DarkMode_Explorer" : "Explorer", null); } catch { } // barra di scorrimento
            int dark = theme.Dark ? 1 : 0;
            try { if (DwmSetWindowAttribute(Handle, 20, ref dark, 4) != 0) DwmSetWindowAttribute(Handle, 19, ref dark, 4); } catch { }
        }
    }
}
