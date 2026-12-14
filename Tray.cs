// L'icona vicino all'orologio: clic = finestra, tasto destro = le app installate, avvio con Windows, uscita.
using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CorbolSuite
{
    sealed class Tray : IDisposable
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run"; // la voce la toglie anche il disinstallatore (Setup.cs)
        const string AppName = "CorbolSuite";

        readonly MainForm form;
        readonly NotifyIcon icon = new NotifyIcon();
        readonly ContextMenuStrip menu = new ContextMenuStrip { Font = new Font("Segoe UI", 11.5f) };

        public Tray(MainForm form)
        {
            this.form = form;
            icon.Icon = AppIcon();
            icon.Text = AppName;
            int side = SystemInformation.SmallIconSize.Width * 7 / 4; // 28 punti, in proporzione alle scritte grandi
            menu.ImageScalingSize = new Size(side, side);
            icon.ContextMenuStrip = menu;
            icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) form.ComeToFront(); };
            icon.BalloonTipClicked += delegate { form.ComeToFront(); };
            menu.Opening += delegate (object s, CancelEventArgs e) { Fill(menu); e.Cancel = false; }; // col menu vuoto Windows Forms lo annullerebbe
            form.HiddenToTray += delegate { Hint(); };
            form.HiddenError += delegate (string msg) { icon.ShowBalloonTip(5000, AppName, msg, ToolTipIcon.Warning); };
            icon.Visible = true;
        }

        public void Dispose()
        {
            icon.Visible = false; // altrimenti l'icona resta lì finché non ci si passa sopra
            icon.Dispose();
            menu.Dispose();
        }

        // Si rifà a ogni apertura: le app possono essere cambiate
        public void Fill(ContextMenuStrip m)
        {
            var old = m.Items.Cast<ToolStripItem>().ToList();
            m.Items.Clear();
            foreach (var o in old)
            {
                if (o.Image != null) o.Image.Dispose();
                o.Dispose();
            }

            var open = m.Items.Add(L.T("Apri CorbolSuite", "Open CorbolSuite"), null, delegate { form.ComeToFront(); });
            open.Font = new Font(m.Font, FontStyle.Bold);
            m.Items.Add(new ToolStripSeparator());
            var apps = form.ScanApps().Where(a => a.Installed).ToList();
            foreach (var a in apps)
            {
                var app = a;
                m.Items.Add(app.Name, AppFinder.IconOf(app.Exe, m.ImageScalingSize.Width), delegate { form.OpenApp(app); });
            }
            if (apps.Count > 0) m.Items.Add(new ToolStripSeparator());
            m.Items.Add(L.T("Assistente IA…", "AI assistant…"), null, delegate { form.ShowAiSettings(); });
            m.Items.Add(new ToolStripMenuItem(L.T("Avvia con Windows", "Start with Windows"), null, delegate { ToggleStartup(); }) { Checked = Startup() });
            m.Items.Add(L.T("Esci", "Exit"), null, delegate { form.Quit(); });
        }

        static bool Startup()
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(AppName) != null; }
            catch (Exception) { return false; }
        }

        void ToggleStartup()
        {
            try
            {
                bool on = Startup();
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (on) k.DeleteValue(AppName, false);
                    else k.SetValue(AppName, "\"" + Application.ExecutablePath + "\" /tray");
                }
            }
            catch (Exception ex) { icon.ShowBalloonTip(5000, AppName, ex.Message, ToolTipIcon.Warning); }
        }

        // Solo la prima volta che si chiude la finestra: spiega dov'è finita
        void Hint()
        {
            try
            {
                string done = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppName, "tray-hint.txt");
                if (File.Exists(done)) return;
                Directory.CreateDirectory(Path.GetDirectoryName(done));
                File.WriteAllText(done, "");
            }
            catch (Exception) { return; } // non si può ricordare: meglio niente che ripeterlo ogni volta
            icon.ShowBalloonTip(6000, AppName, L.T("CorbolSuite resta qui vicino all'orologio. Per chiuderla: tasto destro, Esci.",
                "CorbolSuite stays here next to the clock. To close it: right-click, Exit."), ToolTipIcon.Info);
        }

        static Icon AppIcon()
        {
            using (var b = AppFinder.IconOf(Application.ExecutablePath, SystemInformation.SmallIconSize.Width))
                return b == null ? SystemIcons.Application : Icon.FromHandle(b.GetHicon()); // vive quanto il programma
        }
    }
}
