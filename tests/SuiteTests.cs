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
                Check(file + ": niente barra orizzontale", !f.Controls.OfType<Panel>().Any(p => p.HorizontalScroll.Visible));
                using (var b = new Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size));
                    b.Save(Path.Combine(dir, file), ImageFormat.Png);
                }
            }
        }
    }
}
