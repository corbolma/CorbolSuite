// Le app Corbol installate: dove sono, che versione hanno, se sono aperte, come si aprono.
// L'elenco delle app è quello di CorbolLink.cs (Link.Apps); qui si guarda solo dove le mettono gli installer,
// non le cartelle dei sorgenti (Link.FindExe guarda prima quelle accanto).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Corbol;
using Microsoft.Win32;

namespace CorbolSuite
{
    sealed class AppInfo
    {
        public LinkApp Link;
        public string Exe;       // null = non installata
        public string Version;   // "1.8.0", "" se non si sa
        public bool Managed { get { return AppFinder.Managed.Contains(Name); } }
        public string Name { get { return Link.Name; } }
        public bool Installed { get { return Exe != null; } }
        public string About { get { return L.T(Link.It, Link.En); } }
    }

    static class AppFinder
    {
        // Le app pubblicate su GitHub: quelle che CorbolSuite installa, aggiorna e rimuove
        public static readonly string[] Managed = { "Corbol3D", "CorbolCalc", "CorbolFile", "CorbolImg", "CorbolIp", "CorbolMusic",
                                                    "CorbolPad", "CorbolPrompt", "CorbolSup", "CorbolSys", "CorbolZ" };
        // App senza documenti che stanno vicino all'orologio: si possono aggiornare anche mentre sono aperte
        // (il loro installer le chiude e le riapre)
        public static readonly string[] Widgets = { "CorbolIp", "CorbolSup", "CorbolSys" };

        // Sostituibili nei test
        public static string ProgramsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
        public static Func<string, string> RegisteredDir = ReadRegisteredDir;

        // Prima le app installate, poi quelle che si possono installare, in ordine alfabetico
        public static List<AppInfo> Scan()
        {
            return Corbol.Link.Apps.Select(a =>
            {
                string exe = FindExe(a.Name);
                return new AppInfo { Link = a, Exe = exe, Version = exe == null ? "" : ReadVersion(exe) };
            }).Where(a => a.Installed || a.Managed).OrderBy(a => a.Installed ? 0 : 1).ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static string FindExe(string name)
        {
            foreach (string dir in new[] { RegisteredDir(name), Path.Combine(ProgramsDir, name) })
            {
                if (string.IsNullOrEmpty(dir)) continue;
                try
                {
                    string exe = Path.Combine(dir, name + ".exe");
                    if (File.Exists(exe)) return exe;
                }
                catch (ArgumentException) { } // percorso scritto male nel registro
            }
            return null;
        }

        static string ReadRegisteredDir(string name)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + name))
                    return k == null ? null : k.GetValue("InstallLocation") as string;
            }
            catch { return null; }
        }

        static string ReadVersion(string exe)
        {
            try { return ShortVersion(FileVersionInfo.GetVersionInfo(exe).FileVersion); }
            catch { return ""; }
        }

        // "1.8.0.0" -> "1.8.0"
        public static string ShortVersion(string v)
        {
            Version x;
            if (!System.Version.TryParse((v ?? "").Trim(), out x)) return "";
            return x.Build < 0 ? x.ToString() : x.ToString(3);
        }

        // Nomi (minuscoli) dei processi aperti nella sessione di questo utente
        public static HashSet<string> RunningNames()
        {
            var set = new HashSet<string>();
            int session;
            using (var me = Process.GetCurrentProcess()) session = me.SessionId;
            foreach (var p in Process.GetProcesses())
            {
                try { if (p.SessionId == session) set.Add(p.ProcessName.ToLowerInvariant()); }
                catch { }
                finally { p.Dispose(); }
            }
            return set;
        }

        // Porta davanti l'app se è aperta, altrimenti la avvia. Può aspettare la risposta: non va chiamata dal thread della finestra.
        public static void Open(AppInfo a)
        {
            if (RunningNames().Contains(a.Name.ToLowerInvariant()))
            {
                try { Corbol.Link.Call(a.Name, "show", null, 5000, false); return; }
                catch (Exception) { } // versione vecchia senza collegamento, o non risponde: la si avvia di nuovo
            }
            Process.Start(new ProcessStartInfo(a.Exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(a.Exe) }).Close2();
        }

        static void Close2(this Process p) { if (p != null) p.Dispose(); }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern uint PrivateExtractIcons(string file, int index, int cx, int cy, IntPtr[] icons, uint[] ids, uint count, uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

        // Icona dell'exe alla grandezza giusta (ExtractAssociatedIcon dà solo 32x32). null se non c'è.
        public static Bitmap IconOf(string exe, int size)
        {
            try
            {
                var h = new IntPtr[1];
                uint n = PrivateExtractIcons(exe, 0, size, size, h, new uint[1], 1, 0);
                if (n == 0 || n == uint.MaxValue || h[0] == IntPtr.Zero) return null;
                try { using (var ic = Icon.FromHandle(h[0])) return ic.ToBitmap(); }
                finally { DestroyIcon(h[0]); }
            }
            catch { return null; }
        }
    }
}
