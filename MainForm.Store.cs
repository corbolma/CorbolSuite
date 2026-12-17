// La finestra: installare, aggiornare e rimuovere le app (vedi Store.cs). Le installazioni si fanno una alla volta.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace CorbolSuite
{
    sealed partial class MainForm
    {
        public bool Online;                              // falso nei test: niente rete all'apertura
        public string[] InstallAtStart = new string[0];  // app scelte nell'installer

        readonly Dictionary<string, Release> latest = new Dictionary<string, Release>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, string> busy = new Dictionary<string, string>(); // app -> cosa sta succedendo
        readonly Queue<string> queue = new Queue<string>();
        readonly Button main = new Button { FlatStyle = FlatStyle.Flat, AutoSize = true, UseMnemonic = false, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        // Sempre presente: si può cercare di nuovo anche con aggiornamenti in attesa o in corso
        readonly Button check = new Button { FlatStyle = FlatStyle.Flat, AutoSize = true, UseMnemonic = false, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        DateTime lastTry;   // ultima richiesta a GitHub, riuscita o no
        bool opened;        // la prima ricerca la fa OnShown
        bool working, checkingStore, mainShown; // main.Visible è falso finché la finestra non è mostrata

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!Online) return;
            ThreadPool.QueueUserWorkItem(delegate { Store.CleanTemp(); });
            var cached = Store.LoadCache();
            if (cached != null) SetLatest(cached);
            else CheckStore(false);
            opened = true;
            foreach (var n in AppFinder.Managed.Where(m => InstallAtStart.Contains(m, StringComparer.OrdinalIgnoreCase))) Enqueue(n);
        }

        public void SetLatest(IEnumerable<Release> list)
        {
            foreach (var r in list) latest[r.Name] = r;
            RefreshStore();
        }

        // CorbolSuite resta per giorni vicino all'orologio: quando si torna alla finestra cerca di nuovo, se l'ultimo
        // controllo riuscito ha più di un'ora (LoadCache). Dopo un tentativo fallito aspetta 10 minuti.
        void CheckIfOld()
        {
            if (!Online || !opened || !Visible || checkingStore) return;
            var since = DateTime.UtcNow - lastTry;
            if (since >= TimeSpan.Zero && since < TimeSpan.FromMinutes(10)) return;
            if (Store.LoadCache() == null) CheckStore(true);
        }

        // Chiede a GitHub le ultime versioni. quiet: non l'ha chiesto l'utente, quindi un errore non si mostra
        void CheckStore(bool quiet)
        {
            if (checkingStore) return;
            checkingStore = true;
            lastTry = DateTime.UtcNow;
            RefreshStore();
            new Thread(delegate ()
            {
                var found = new List<Release>();
                string err = null;
                foreach (var name in AppFinder.Managed.Concat(new[] { Store.Suite }))
                {
                    try { found.Add(Store.Latest(name)); }
                    catch (Exception ex)
                    {
                        err = name + ": " + ex.Message;
                        if (found.Count == 0) break;       // senza rete è inutile insistere con le altre
                    }
                }
                Post(delegate
                {
                    checkingStore = false;
                    SetLatest(found);
                    if (err == null) Store.SaveCache(found);
                    else if (!quiet) ShowError(L.T("Controllo degli aggiornamenti non riuscito. ", "Could not check for updates. ") + err);
                });
            }) { IsBackground = true }.Start();
        }

        bool CanUpdate(AppInfo a)
        {
            Release r;
            return a.Installed && latest.TryGetValue(a.Name, out r) && Store.Newer(r.Version, a.Version);
        }

        // App da aggiornare; CorbolSuite per ultima, perché il suo installer chiude questa finestra
        List<string> Updates()
        {
            var list = tiles.Where(t => CanUpdate(t.App)).Select(t => t.App.Name).ToList();
            Release r;
            if (latest.TryGetValue(Store.Suite, out r) && Store.Newer(r.Version, AppVersion.Text)) list.Add(Store.Suite);
            return list;
        }

        // Riporta su riquadri, pulsante e titolo lo stato di aggiornamenti e installazioni
        void RefreshStore()
        {
            foreach (var t in tiles)
            {
                string doing, action = null, version = null;
                busy.TryGetValue(t.App.Name, out doing);
                if (doing == null && t.App.Managed)
                {
                    if (!t.App.Installed) action = L.T("Installa", "Install");
                    else if (CanUpdate(t.App)) { action = L.T("Aggiorna", "Update"); version = latest[t.App.Name].Version; }
                }
                t.SetStore(action, version, doing);
            }
            int n = Updates().Count;
            check.Text = checkingStore ? L.T("Controllo…", "Checking…") : L.T("Cerca aggiornamenti", "Check for updates");
            check.Enabled = !checkingStore;
            main.Visible = mainShown = n > 0;
            if (n > 0) main.Text = L.F("Aggiorna tutto ({0})", "Update all ({0})", n);
            main.Enabled = !Updates().All(busy.ContainsKey);
            LayoutHead();
            if (!errorShown) ShowCount();
        }

        // Pulsante «Cerca aggiornamenti» e F5
        void CheckAgain()
        {
            errorShown = false;
            Reload();
            CheckRunning();
            CheckStore(false);
        }

        void MainClicked()
        {
            errorShown = false;
            var list = Updates();
            var open = list.Where(Store.Blocked).ToList();
            foreach (var n in list.Except(open)) Enqueue(n);
            if (open.Count > 0) ShowError(Store.CloseFirst(string.Join(", ", open.ToArray())));
        }

        void Enqueue(string name)
        {
            if (busy.ContainsKey(name)) return;
            errorShown = false;
            if (Store.Blocked(name)) { ShowError(Store.CloseFirst(name)); return; }
            busy[name] = L.T("In attesa…", "Waiting…");
            queue.Enqueue(name);
            RefreshStore();
            if (!working) Next();
        }

        void Next()
        {
            working = queue.Count > 0;
            if (!working) return;
            string name = queue.Dequeue();
            Release r;
            latest.TryGetValue(name, out r);
            Work(name, delegate
            {
                Store.Install(name, r, delegate (string s) { Post(delegate { if (busy.ContainsKey(name)) { busy[name] = s; RefreshStore(); } }); });
            }, Next);
        }

        void Remove(AppInfo a)
        {
            if (busy.ContainsKey(a.Name)) return;
            errorShown = false;
            busy[a.Name] = L.T("Rimozione…", "Removing…");
            RefreshStore();
            Work(a.Name, delegate { Store.Uninstall(a); }, null);
        }

        // Esegue il lavoro fuori dal thread della finestra; alla fine rilegge le app
        void Work(string name, Action job, Action then)
        {
            new Thread(delegate ()
            {
                string err = null;
                try { job(); }
                catch (Exception ex) { err = ex.Message; }
                Post(delegate
                {
                    busy.Remove(name);
                    if (err != null) ShowError(name + ": " + err);
                    Reload();
                    RefreshStore();
                    CheckRunning();
                    if (then != null) then();
                });
            }) { IsBackground = true }.Start();
        }

        // Voci del tasto destro per le app che CorbolSuite sa installare
        void AddStoreItems(ContextMenuStrip m, Tile t)
        {
            if (!t.App.Managed) return;
            m.Items.Add(new ToolStripSeparator());
            var update = m.Items.Add("");
            update.Click += delegate { Enqueue(t.App.Name); };
            var remove = m.Items.Add(L.T("Rimuovi…", "Remove…"));
            remove.Click += delegate { Remove(t.App); };
            m.Opening += delegate
            {
                update.Text = CanUpdate(t.App) ? L.T("Aggiorna", "Update") : L.T("Reinstalla", "Reinstall");
                update.Enabled = remove.Enabled = !busy.ContainsKey(t.App.Name);
            };
        }
    }
}
