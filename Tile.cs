// Colori (chiaro o scuro, come Windows) e riquadro di un'app nella griglia.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CorbolSuite
{
    sealed class Theme
    {
        public bool Dark;
        public Color Back, Card, CardHover, CardPressed, Border, Text, Dim, Accent, Running, Error;

        public static Theme Get(bool dark)
        {
            return dark ? new Theme
            {
                Dark = true,
                Back = Color.FromArgb(24, 29, 38), Card = Color.FromArgb(36, 43, 55), CardHover = Color.FromArgb(46, 55, 70), CardPressed = Color.FromArgb(54, 64, 81),
                Border = Color.FromArgb(54, 64, 81), Text = Color.FromArgb(236, 240, 245), Dim = Color.FromArgb(160, 170, 184),
                Accent = Color.FromArgb(96, 165, 250), Running = Color.FromArgb(74, 222, 128), Error = Color.FromArgb(248, 113, 113)
            } : new Theme
            {
                Back = Color.FromArgb(243, 245, 248), Card = Color.White, CardHover = Color.FromArgb(234, 240, 249), CardPressed = Color.FromArgb(220, 230, 245),
                Border = Color.FromArgb(214, 220, 228), Text = Color.FromArgb(30, 41, 59), Dim = Color.FromArgb(92, 104, 122),
                Accent = Color.FromArgb(37, 99, 235), Running = Color.FromArgb(21, 128, 61), Error = Color.FromArgb(185, 28, 28)
            };
        }

        public static bool WindowsIsDark()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    return k != null && k.GetValue("AppsUseLightTheme") is int && (int)k.GetValue("AppsUseLightTheme") == 0;
            }
            catch { return false; }
        }
    }

    sealed class Tile : Control
    {
        public readonly AppInfo App;
        Theme theme;
        readonly float scale;
        readonly Bitmap icon;
        readonly Button act = new Button { FlatStyle = FlatStyle.Flat, Visible = false, UseMnemonic = false, Cursor = Cursors.Hand };
        string newVersion, busy;
        bool hover, pressed, running;

        public event EventHandler Open, Act; // Act: il pulsante Installa o Aggiorna

        public Tile(AppInfo app, Theme theme, float scale)
        {
            App = app; this.theme = theme; this.scale = scale;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardDoubleClick, false); // due clic veloci non aprono due volte
            TabStop = app.Installed;
            Cursor = app.Installed ? Cursors.Hand : Cursors.Default;
            if (app.Installed) icon = AppFinder.IconOf(app.Exe, S(48));
            act.FlatAppearance.BorderSize = 0;
            act.Click += delegate { if (Act != null) Act(this, EventArgs.Empty); };
            Controls.Add(act);
            AccessibleRole = AccessibleRole.PushButton;
            Describe();
        }

        int S(int v) { return (int)Math.Round(v * scale); }

        public bool Running
        {
            get { return running; }
            set { if (running == value) return; running = value; Describe(); Invalidate(); }
        }

        public void SetTheme(Theme t)
        {
            theme = t;
            BackColor = t.Back;
            act.BackColor = t.Accent;
            act.ForeColor = t.Dark ? t.Back : Color.White;
            Invalidate();
        }

        // action: scritta del pulsante (null = niente pulsante); version: la versione nuova; doing: lavoro in corso
        public void SetStore(string action, string version, string doing)
        {
            if (act.Visible && action == null && act.Focused && App.Installed) Focus();
            act.Text = action ?? "";
            act.AccessibleName = action == null ? "" : action + " " + App.Name;
            actShown = action != null;
            act.Visible = actShown;
            newVersion = version;
            busy = doing;
            Place();
            Describe();
            Invalidate();
        }

        bool actShown; // act.Visible è falso finché la finestra non è mostrata

        void Place()
        {
            int w = TextRenderer.MeasureText(act.Text, Font).Width + S(14), h = S(25);
            act.SetBounds(Width - S(12) - w, Height - S(11) - h, w, h);
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); if (act != null) Place(); }

        string Status()
        {
            if (busy != null) return busy;
            if (!App.Installed) return L.T("Non installata", "Not installed");
            string v = App.Version.Length > 0 ? App.Version : "";
            if (newVersion != null) return v + " → " + newVersion;
            if (!running) return v;
            return (v.Length > 0 ? v + "  ·  " : "") + L.T("aperta", "running");
        }

        void Describe() { AccessibleName = App.Name + ", " + App.About + ", " + Status(); }

        void Fire()
        {
            if (App.Installed && Open != null) Open(this, EventArgs.Empty);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !App.Installed) return;
            Focus(); pressed = true; Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || !pressed) return;
            pressed = false; Invalidate();
            if (ClientRectangle.Contains(e.Location)) Fire();
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { e.Handled = e.SuppressKeyPress = true; Fire(); }
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        static GraphicsPath Round(RectangleF r, float d)
        {
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(theme.Back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool on = App.Installed;
            Color back = !on ? theme.Back : pressed ? theme.CardPressed : hover ? theme.CardHover : theme.Card;
            using (var path = Round(new RectangleF(1, 1, Width - 3, Height - 3), S(16)))
            using (var br = new SolidBrush(back))
            using (var pen = new Pen(Focused ? theme.Accent : theme.Border, Focused ? 2 : 1))
            {
                if (!on) pen.DashStyle = DashStyle.Dash;
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }

            int pad = S(14), sz = S(48);
            var ir = new Rectangle(pad, (Height - sz) / 2, sz, sz);
            if (icon != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(icon, ir);
            }
            else
            {
                // senza icona: l'iniziale dopo "Corbol"
                string letter = App.Name.StartsWith("Corbol") && App.Name.Length > 6 ? App.Name.Substring(6, 1) : App.Name.Substring(0, 1);
                using (var path = Round(ir, S(20)))
                using (var br = new SolidBrush(theme.Border)) g.FillPath(br, path);
                using (var f = new Font(Font.FontFamily, 16f, FontStyle.Bold))
                    TextRenderer.DrawText(g, letter, f, ir, theme.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            int x = ir.Right + S(12), w = Width - x - pad;
            const TextFormatFlags tf = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            using (var title = new Font(Font.FontFamily, 11f, FontStyle.Bold))
            {
                int h1 = S(24), h2 = S(20), top = (Height - h1 - 2 * h2) / 2;
                TextRenderer.DrawText(g, App.Name, title, new Rectangle(x, top, w, h1), on ? theme.Text : theme.Dim, tf);
                TextRenderer.DrawText(g, App.About, Font, new Rectangle(x, top + h1, w, h2), theme.Dim, tf);
                int sx = x;
                if (on && running && busy == null)
                {
                    int d = S(8);
                    using (var br = new SolidBrush(theme.Running)) g.FillEllipse(br, x, top + h1 + h2 + (h2 - d) / 2, d, d);
                    sx += d + S(6);
                }
                TextRenderer.DrawText(g, Status(), Font, new Rectangle(sx, top + h1 + h2, (actShown ? act.Left - S(6) : x + w) - sx, h2),
                    busy != null || newVersion != null ? theme.Accent : running ? theme.Running : theme.Dim, tf);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && icon != null) icon.Dispose();
            base.Dispose(disposing);
        }
    }
}
