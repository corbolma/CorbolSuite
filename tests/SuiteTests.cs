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
                Check("ci sono tutte le app della tabella", AppFinder.Scan().Count == Corbol.Link.Apps.Length);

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

            if (args.Length > 0)
            {
                Application.EnableVisualStyles();
                Shot(args[0], "chiaro.png", false, 900, 560);
                Shot(args[0], "scuro.png", true, 900, 560);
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

        static string Put(string dir, string file)
        {
            Directory.CreateDirectory(dir);
            string p = Path.Combine(dir, file);
            File.WriteAllText(p, "finto");
            return p;
        }

        static void Shot(string dir, string file, bool dark, int w, int h)
        {
            using (var f = new MainForm(AppFinder.Scan, dark))
            {
                f.StartPosition = FormStartPosition.Manual;
                f.Location = new Point(-5000, -5000);
                f.ShowInTaskbar = false;
                f.ClientSize = new Size(w, h);
                f.Show();
                f.SetRunning(AppFinder.RunningNames());
                Application.DoEvents();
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
