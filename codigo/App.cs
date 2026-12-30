using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Miku Lyrics")]
[assembly: AssemblyProduct("Miku Lyrics")]
[assembly: AssemblyCompany("Vicente Pilonetto")]
[assembly: AssemblyCopyright("© 2026 Vicente Pilonetto")]
[assembly: AssemblyDescription("Letras ao vivo com dançarinas no ritmo da música")]
[assembly: AssemblyVersion("1.2.0.0")]

static class Program
{
    public static readonly int WM_SHOW = Win.RegisterWindowMessage("MikuLyricsApp.Mostrar"), WM_QUIT = Win.RegisterWindowMessage("MikuLyricsApp.Fechar");
    static Mutex one;

    [STAThread]
    static void Main(string[] args)
    {
        int i = Array.IndexOf(args, "--espera"), pid;
        if (i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out pid)) try { Process.GetProcessById(pid).WaitForExit(8000); } catch { }
        if (args.Contains("--fechar")) { Win.PostMessage((IntPtr)0xFFFF, WM_QUIT, IntPtr.Zero, IntPtr.Zero); return; }
        bool mine; one = new Mutex(true, "MikuLyricsApp", out mine);
        if (!mine) { Win.PostMessage((IntPtr)0xFFFF, WM_SHOW, IntPtr.Zero, IntPtr.Zero); return; }
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        try { CoreWebView2Environment.GetAvailableBrowserVersionString(); }
        catch (WebView2RuntimeNotFoundException)
        {
            if (MessageBox.Show("Falta um componente gratuito da Microsoft (WebView2) neste PC.\n\nAbrir a página oficial para baixar? Depois de instalar, abra o Miku Lyrics de novo.", "Miku Lyrics", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                Process.Start("https://go.microsoft.com/fwlink/p/?LinkId=2124703");
            return;
        }
        Application.Run(new Tray(args.Contains("--inicio")));
    }
    public static void Release() { try { one.ReleaseMutex(); } catch { } one.Dispose(); }
}

// Settings: one small JSON file in the user's own folder.
class Ajustes
{
    public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Miku Lyrics");
    static readonly string FileName = Path.Combine(Dir, "ajustes.json");
    readonly Dictionary<string, object> v;
    public Ajustes()
    {
        // up to version 1.0 the app was called Live Lyrics: bring those settings along
        try { string old = Path.Combine(Path.GetDirectoryName(Dir), "Live Lyrics", "ajustes.json"); if (!File.Exists(FileName) && File.Exists(old)) { Directory.CreateDirectory(Dir); File.Copy(old, FileName); } } catch { }
        try { v = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(FileName)); } catch { }
        if (v == null) v = new Dictionary<string, object>();
    }
    public T Get<T>(string k, T d) { object o; if (!v.TryGetValue(k, out o) || o == null) return d; try { return (T)Convert.ChangeType(o, typeof(T)); } catch { return d; } }
    public void Set(string k, object x) { v[k] = x; try { Directory.CreateDirectory(Dir); File.WriteAllText(FileName, new JavaScriptSerializer().Serialize(v)); } catch { } }
    static readonly string[] Page = { "garotas", "mostrar", "letraFixa", "castMiku", "castEllen", "castKiana", "castRina", "beatBars", "mikuSize", "lyricsOffset", "lyricsMotion", "castTurn" };
    public Dictionary<string, object> ForPage() { return Page.Where(v.ContainsKey).ToDictionary(k => k, k => v[k]); }
}

// The invisible owner of everything: icon by the clock, menu, and messages from other copies.
class Tray : Form
{
    readonly Ajustes cfg = new Ajustes();
    readonly NotifyIcon icon = new NotifyIcon();
    readonly ContextMenuStrip menu = new ContextMenuStrip { ShowImageMargin = true };
    readonly Tela tela; Tela letra, mina, alvo; // mina: the window with just the dancer; letra: the second window, when cover and lyrics are apart; alvo: the window the menu is about
    readonly Icon ico; readonly Som som; readonly Musica musica;
    readonly System.Windows.Forms.Timer watch = new System.Windows.Forms.Timer { Interval = 1000 };
    static readonly int TaskbarCreated = Win.RegisterWindowMessage("TaskbarCreated");
    bool leaving;

    public Tray(bool atStartup)
    {
        // never shown; must stay a plain top-level window or broadcast messages do not reach it
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Location = new Point(-32000, -32000); Size = new Size(1, 1);
        CreateHandle();
        ico = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        alvo = tela = new Tela(cfg, ico, null);
        tela.Message += (t, m) => OnPage(tela, t, m); tela.FormClosed += delegate { if (!leaving) Quit(); };
        som = new Som(b => Post("{\"t\":\"audio\",\"b\":" + Quote(b) + "}"));
        var js = new JavaScriptSerializer { MaxJsonLength = 40000000 };
        musica = new Musica(m => Post(js.Serialize(m)));
        icon.Icon = ico; icon.Text = "Miku Lyrics"; icon.Visible = true; icon.ContextMenuStrip = menu;
        icon.MouseDown += delegate { alvo = tela; };
        icon.DoubleClick += delegate { ShowWindow(); };
        menu.Opening += delegate { Build(); }; Build();
        watch.Tick += delegate { bool all = true; foreach (var w in All()) all &= w.CheckHidden(); som.Paused = all; }; watch.Start();
        tela.Open(); Windows();
        if (tela.Papel && Process.GetProcessesByName("wallpaper64").Length + Process.GetProcessesByName("wallpaper32").Length > 0)
            icon.ShowBalloonTip(6000, "Miku Lyrics", "O Wallpaper Engine também está aberto. Feche ele para não gastar o PC em dobro.", ToolTipIcon.Info);
    }
    protected override void SetVisibleCore(bool value) { base.SetVisibleCore(false); }
    static string Quote(string s) { return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""; }

    Tela[] All() { return new[] { tela, letra, mina }.Where(w => w != null).ToArray(); }
    void Post(string json) { foreach (var w in All()) w.Post(json); }
    void PostSettings() { foreach (var w in All()) w.PostSettings(); }

    // Opens or closes the extra windows to match the chosen mode.
    void Windows()
    {
        bool want = tela.Apart;
        if (want && letra == null)
        {
            var l = letra = new Tela(cfg, ico, "letra."); l.Message += (t, m) => OnPage(l, t, m);
            l.FormClosed += delegate { if (letra != l) return; letra = null; alvo = tela; if (!leaving) { cfg.Set("mostrar", "tudo"); PostSettings(); tela.Fit(); } }; // closed by its X: together again
            l.Open();
        }
        else if (!want && letra != null) { var l = letra; letra = null; alvo = tela; l.Finish(); }
        bool solo = cfg.Get("janelaMina", false) && Girls;
        if (solo && mina == null)
        {
            var g = mina = new Tela(cfg, ico, "mina."); g.Message += (t, m) => OnPage(g, t, m);
            g.FormClosed += delegate { if (mina != g) return; mina = null; alvo = tela; if (!leaving) { cfg.Set("janelaMina", false); PostSettings(); } };
            g.Open();
        }
        else if (!solo && mina != null) { var g = mina; mina = null; alvo = tela; g.Finish(); }
        PostSettings(); tela.Fit(); if (mina != null) mina.SizeGirl();
    }

    void OnPage(Tela from, string t, Dictionary<string, object> m)
    {
        if (t == "pronto") { from.PostSettings(); musica.Resend(); }
        else if (t == "musica") musica.Command(Convert.ToString(m["c"]));
        else if (t == "menu") { alvo = from; Build(); Win.SetForegroundWindow(Handle); menu.Show(Cursor.Position); }
    }

    void ShowWindow()
    {
        if (tela.Papel) return;
        if (tela.WindowState == FormWindowState.Minimized) tela.WindowState = FormWindowState.Normal;
        if (letra != null) { if (letra.WindowState == FormWindowState.Minimized) letra.WindowState = FormWindowState.Normal; letra.Show(); letra.Activate(); }
        tela.Show(); tela.Activate();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Program.WM_SHOW) { ShowWindow(); return; }
        if (m.Msg == Program.WM_QUIT) { Quit(); return; }
        if (m.Msg == TaskbarCreated && tela != null && tela.Papel) { Restart(); return; } // Explorer restarted and took the desktop with it
        base.WndProc(ref m);
    }

    void Quit() { Encerrar(); Application.Exit(); }
    void Encerrar()
    {
        if (leaving) return; leaving = true;
        watch.Stop(); som.Stop(); musica.Stop(); icon.Visible = false; icon.Dispose(); if (mina != null) mina.Finish(); if (letra != null) letra.Finish(); tela.Finish(); Program.Release();
    }
    void Restart()
    {
        if (leaving) return; int pid = Process.GetCurrentProcess().Id;
        Encerrar(); Process.Start(Application.ExecutablePath, "--espera " + pid); Application.Exit();
    }

    // ---- menu
    ToolStripMenuItem Item(string text, bool on, Action act)
    {
        var i = new ToolStripMenuItem(text) { Checked = on }; i.Click += delegate { act(); }; return i;
    }
    ToolStripMenuItem Group(string text, params ToolStripItem[] items) { var g = new ToolStripMenuItem(text); g.DropDownItems.AddRange(items); return g; }
    ToolStripMenuItem Page(string text, string key, object val, object def)
    {
        return Item(text, Convert.ToString(cfg.Get<object>(key, def)) == Convert.ToString(val), () => { cfg.Set(key, val); PostSettings(); if (mina != null) mina.SizeGirl(); });
    }
    // With all of them off, choosing one brings back that one alone.
    ToolStripMenuItem Girl(string name, string key)
    {
        bool all = cfg.Get("garotas", true), on = all && cfg.Get(key, true);
        return Item(name, on, () => { if (!all) { foreach (var k in Cast) cfg.Set(k, false); cfg.Set("garotas", true); } cfg.Set(key, !on); Windows(); });
    }
    ToolStripMenuItem AllGirls()
    {
        bool on = Girls; return Item("Mostrar as garotas", on, () =>
        {
            if (!on && !Cast.Any(k => cfg.Get(k, true))) foreach (var k in Cast) cfg.Set(k, true);
            cfg.Set("garotas", !on); Windows();
        });
    }
    static readonly string[] Cast = { "castMiku", "castEllen", "castKiana", "castRina" };
    static readonly string Www = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "www");
    public static readonly bool Dances = File.Exists(Path.Combine(Www, "dancer-alta.webm")), Cutout = File.Exists(Path.Combine(Www, "dancer-solo.webm")); // the videos are not part of the public version
    bool Girls { get { return Dances && cfg.Get("garotas", true) && Cast.Any(k => cfg.Get(k, true)); } }
    ToolStripMenuItem Show_(string text, string what) { bool on = cfg.Get("mostrar", "tudo") == what; return Item(text, on, () => { cfg.Set("mostrar", on ? "tudo" : what); Windows(); }); }
    void About()
    {
        MessageBox.Show("Miku Lyrics " + Assembly.GetExecutingAssembly().GetName().Version.ToString(2) + "\n\nDesenvolvido por Vicente Pilonetto\n\nFeito a partir do Live Lyrics for Wallpaper Engine, de am1dreaming (licença MIT).\nDanças: awy0y e outros autores da Steam Workshop.\nLetras: lrclib.net", "Sobre o Miku Lyrics", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
    ToolStripMenuItem Quality(string text, string q) { return Item(text, cfg.Get("qualidade", "alta") == q, () => { cfg.Set("qualidade", q); foreach (var w in All()) w.Load(); }); }
    ToolStripMenuItem Opaque(int p) { return Item(p + "%", alvo.Mine("opacidade", 100) == p, () => { alvo.SetMine("opacidade", p); alvo.ApplyWindow(); }); }

    void Build()
    {
        foreach (ToolStripItem x in menu.Items.Cast<ToolStripItem>().ToArray()) x.Dispose();
        menu.Items.Clear(); bool papel = tela.Papel;
        menu.Items.Add(Item("Janela", !papel, () => Mode(false)));
        menu.Items.Add(Item("Papel de parede", papel, () => Mode(true)));
        menu.Items.Add(new ToolStripSeparator());
        if (!papel)
        {
            bool top = alvo.Pinned, bare = alvo.Mine("semBorda", false);
            menu.Items.Add(Item("Fixar por cima dos apps", top, () => { alvo.SetMine("fixar", !top); alvo.ApplyWindow(); }));
            if (alvo != mina) menu.Items.Add(Item("Sem borda", bare, () => { alvo.SetMine("semBorda", !bare); alvo.ApplyWindow(); }));
            if (alvo != mina) menu.Items.Add(Item("Tela cheia (F11)", alvo.Full, () => alvo.ToggleFull()));
            menu.Items.Add(Group("Transparência", Opaque(100), Opaque(85), Opaque(70), Opaque(50)));
            menu.Items.Add(new ToolStripSeparator());
        }
        menu.Items.Add(Group("O que mostrar", Show_("Tudo", "tudo"), Show_("Só a letra", "letra"), Show_("Só a capa", "capa")));
        if (!papel) menu.Items.Add(Show_("Capa e letra em janelas separadas", "janelas"));
        bool solo = cfg.Get("janelaMina", false), hop = cfg.Get("minaPula", true), frame = cfg.Get("minaMoldura", false), with = cfg.Get("letraGarotas", false);
        if (Dances && (tela.View == "tudo" || tela.Apart || solo)) menu.Items.Add(AllGirls());
        if (Dances && tela.Apart) menu.Items.Add(Item("Garotas na janela da letra", with, () => { cfg.Set("letraGarotas", !with); PostSettings(); }));
        if (Dances) menu.Items.Add(Group("Garota em janela solta",
            Item("Ligada", solo && Girls, () => { bool now = solo && Girls; if (!now && !Girls) { foreach (var k in Cast) cfg.Set(k, true); cfg.Set("garotas", true); } cfg.Set("janelaMina", !now); Windows(); }),
            Item("Aparecer em lugares aleatórios", hop, () => { cfg.Set("minaPula", !hop); PostSettings(); if (mina != null) mina.ApplyWindow(); }),
            Item("Com a moldura", frame, () => { cfg.Set("minaMoldura", !frame); if (mina != null) mina.Load(); })));
        bool still = cfg.Get("letraFixa", false);
        if (tela.View != "capa" || tela.Apart) menu.Items.Add(Item("Letra fixa (parada no lugar)", still, () => { cfg.Set("letraFixa", !still); PostSettings(); }));
        if (Dances) menu.Items.Add(Group("Quem dança", Girl("Miku", "castMiku"), Girl("Ellen", "castEllen"), Girl("Kiana", "castKiana"), Girl("Rina", "castRina")));
        if (Dances) menu.Items.Add(Group("Tamanho delas", Page("Pequeno", "mikuSize", 50, 72), Page("Normal", "mikuSize", 72, 72), Page("Grande", "mikuSize", 88, 72)));
        menu.Items.Add(Group("Barras da batida", Page("Desligadas", "beatBars", 0, 70), Page("Baixas", "beatBars", 40, 70), Page("Normais", "beatBars", 70, 70), Page("Altas", "beatBars", 100, 70)));
        menu.Items.Add(Group("Tempo da letra", Page("Bem mais cedo (+0,6 s)", "lyricsOffset", 750, 150), Page("Mais cedo (+0,3 s)", "lyricsOffset", 450, 150), Page("Normal", "lyricsOffset", 150, 150), Page("Mais tarde (-0,3 s)", "lyricsOffset", -150, 150), Page("Bem mais tarde (-0,6 s)", "lyricsOffset", -450, 150)));
        menu.Items.Add(Group("Qualidade", Quality("Máxima (fundo vivo)", "maxima"), Quality("Alta", "alta"), Quality("Média", "media"), Quality("Leve (PC mais fraco)", "leve")));
        menu.Items.Add(new ToolStripSeparator());
        if (papel && Screen.AllScreens.Length > 1)
            menu.Items.Insert(2, Group("Monitor", Screen.AllScreens.Select((x, n) => (ToolStripItem)Item((n + 1) + ": " + x.Bounds.Width + " x " + x.Bounds.Height, tela.Bounds_().Location == x.Bounds.Location, () => { cfg.Set("monitor", x.DeviceName); Restart(); })).ToArray()));
        bool auto = Autostart; menu.Items.Add(Item("Iniciar com o Windows", auto, () => Autostart = !auto));
        menu.Items.Add(Item("Sobre o Miku Lyrics", false, About));
        menu.Items.Add(Item("Fechar", false, Quit));
    }

    void Mode(bool papel) { if (papel == tela.Papel) { ShowWindow(); return; } cfg.Set("papel", papel); Restart(); }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static bool Autostart
    {
        get { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Miku Lyrics") != null; }
        set { using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) if (value) k.SetValue("Miku Lyrics", "\"" + Application.ExecutablePath + "\" --inicio"); else k.DeleteValue("Miku Lyrics", false); }
    }
}

// The picture itself: a normal window, or a child of the desktop behind the icons.
class Tela : Form
{
    const string Host = "mikulyrics.example";
    readonly Ajustes cfg; readonly WebView2 web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(5, 6, 10) };
    public readonly bool Papel; public bool Full;
    public event Action<string, Dictionary<string, object>> Message;
    bool ready, hidden, finishing; Rectangle before; FormWindowState beforeState;

    // each window keeps its own place, border, pin and opacity; the second one under its own prefix
    readonly string part;
    public T Mine<T>(string k, T d) { return cfg.Get(part + k, d); }
    public void SetMine(string k, object v) { cfg.Set(part + k, v); }
    public bool Apart { get { return !Papel && cfg.Get("mostrar", "tudo") == "janelas"; } }
    public string View { get { string v = cfg.Get("mostrar", "tudo"); return part == "mina." ? "mina" : part != null ? "letra" : v != "janelas" ? v : Papel ? "tudo" : "capa"; } }

    // the dancer's own window: no frame, see-through, never takes the keyboard from the app in use
    bool Solo { get { return part == "mina."; } }
    public bool Pinned { get { return Mine("fixar", Solo); } }
    protected override bool ShowWithoutActivation { get { return Solo; } }
    protected override CreateParams CreateParams { get { var c = base.CreateParams; if (Solo) c.ExStyle |= 0x08000080; return c; } }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); if (Solo) Win.Glass(Handle); }
    public void SizeGirl()
    {
        var a = Screen.FromControl(this).WorkingArea; int h = a.Height * cfg.Get("mikuSize", 72) * 6 / 1000, w = h * 736 / 672;
        if (w != Width || h != Height) Bounds = new Rectangle(Math.Max(a.X, Math.Min(Left, a.Right - w)), Math.Max(a.Y, Math.Min(Top, a.Bottom - h)), w, h);
    }
    static readonly Random dice = new Random();
    void Hop() // somewhere else, on any monitor; the page calls this while she is out of sight
    {
        if (!cfg.Get("minaPula", true)) return;
        var a = Screen.AllScreens[dice.Next(Screen.AllScreens.Length)].WorkingArea; Point p, old = Location; int tries = 0;
        do p = new Point(a.X + dice.Next(Math.Max(1, a.Width - Width)), a.Y + dice.Next(Math.Max(1, a.Height - Height)));
        while (++tries < 8 && Math.Abs(p.X - old.X) < Width / 2 && Math.Abs(p.Y - old.Y) < Height / 2);
        Location = p;
    }

    public Tela(Ajustes cfg, Icon ico, string part)
    {
        this.cfg = cfg; this.part = part; Papel = part == null && cfg.Get("papel", false); Icon = ico; Text = part == null ? "Miku Lyrics" : Solo ? "Miku Lyrics - Garota" : "Miku Lyrics - Letra"; BackColor = Color.FromArgb(5, 6, 10);
        AutoScaleMode = AutoScaleMode.None; MinimumSize = new Size(320, 180); Controls.Add(web); StartPosition = FormStartPosition.Manual;
        if (Papel) { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; Bounds = Monitor_().Bounds; return; }
        if (Solo)
        {
            BackColor = Color.Black; web.DefaultBackgroundColor = Color.Transparent; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false;
            var s = Screen.PrimaryScreen.WorkingArea; Location = new Point(Mine("x", s.Right - 700), Mine("y", s.Bottom - 600));
            if (!Screen.AllScreens.Any(o => o.WorkingArea.Contains(Location))) Location = s.Location;
            SizeGirl(); ApplyWindow(); return;
        }
        // the lyrics start on the other monitor, when there is one
        var a = ((part != null ? Screen.AllScreens.FirstOrDefault(x => !x.Primary) : null) ?? Screen.PrimaryScreen).WorkingArea; int w = Math.Min(1280, a.Width * 3 / 4), h = w * 9 / 16, shift = part != null && Screen.AllScreens.Length < 2 ? 60 : 0;
        var r = new Rectangle(Mine("x", a.X + (a.Width - w) / 2 + shift), Mine("y", a.Y + (a.Height - h) / 2 + shift), Mine("w", w), Mine("h", h));
        if (!Screen.AllScreens.Any(s => { var c = Rectangle.Intersect(s.WorkingArea, r); return c.Width > 100 && c.Height > 60; })) r = new Rectangle(a.X + (a.Width - w) / 2, a.Y + (a.Height - h) / 2, w, h);
        Bounds = r; ApplyWindow();
    }

    public async void Open()
    {
        if (Papel) { Win.ToDesktop(this, Monitor_().Bounds); SystemEvents.DisplaySettingsChanged += Moved; ListenClicks(); }
        else Show();
        try
        {
            // keep drawing while other windows are in front: it is meant to stay in the background
            var opt = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required --disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows --disable-features=CalculateNativeWinOcclusion");
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Ajustes.Dir, "navegador"), opt);
            await web.EnsureCoreWebView2Async(env);
        }
        catch (Exception e) { if (!finishing) { MessageBox.Show("Não consegui abrir a tela do Miku Lyrics.\n\n" + e.Message, "Miku Lyrics"); Close(); } return; }
        var c = web.CoreWebView2; var s = c.Settings;
        s.AreDefaultContextMenusEnabled = s.AreDevToolsEnabled = s.IsStatusBarEnabled = s.IsZoomControlEnabled = s.AreBrowserAcceleratorKeysEnabled = s.IsSwipeNavigationEnabled = false;
        s.IsPasswordAutosaveEnabled = s.IsGeneralAutofillEnabled = false;
        c.SetVirtualHostNameToFolderMapping(Host, Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "www"), CoreWebView2HostResourceAccessKind.DenyCors);
        c.NavigationStarting += (o, e) => { if (!Ours(e.Uri)) e.Cancel = true; else ready = false; };
        c.NewWindowRequested += (o, e) => e.Handled = true;
        c.PermissionRequested += (o, e) => e.State = CoreWebView2PermissionState.Deny;
        c.ProcessFailed += (o, e) => { if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited || e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessUnresponsive) Load(); };
        c.WebMessageReceived += OnMessage;
        Fit(); Load();
    }
    static bool Ours(string u) { return u.StartsWith("https://" + Host + "/", StringComparison.OrdinalIgnoreCase); }
    public new void Load() { if (web.CoreWebView2 != null) web.CoreWebView2.Navigate("https://" + Host + "/index.html?q=" + cfg.Get("qualidade", "alta") + "&modo=" + (Papel ? "papel" : "janela") + (Solo ? "&parte=mina" + (cfg.Get("minaMoldura", false) || !Tray.Cutout ? "" : "&corte=1") : "")); }

    void OnMessage(object o, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!Ours(e.Source)) return;
        Dictionary<string, object> m; try { m = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(e.WebMessageAsJson); } catch { return; }
        object t; if (m == null || !m.TryGetValue("t", out t)) return; string k = Convert.ToString(t);
        if (k == "pronto") { ready = true; Fit(); }
        else if (k == "pular") { Hop(); return; }
        else if (k == "arrastar") { if (!Full && FormBorderStyle == FormBorderStyle.None && !Papel) { Win.ReleaseCapture(); Win.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); } return; }
        else if (k == "tecla") { if (Convert.ToString(m["k"]) == "F11" || Full) ToggleFull(); return; }
        // not inside the browser's own event: a menu opened there would block it
        if (Message != null) BeginInvoke((Action)(() => Message(k, m)));
    }

    public void Post(string json)
    {
        if (!ready || finishing || !IsHandleCreated) return;
        try { BeginInvoke((Action)(() => { try { if (ready && web.CoreWebView2 != null) web.CoreWebView2.PostWebMessageAsJson(json); } catch { } })); } catch { }
    }
    public void PostSettings() { var v = cfg.ForPage(); v["mostrar"] = View; v["comGarotas"] = part == null ? !cfg.Get("janelaMina", false) : Solo || cfg.Get("letraGarotas", false); if (Solo && !cfg.Get("minaPula", true)) v["mikuWalk"] = 0; Post(new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "t", "ajustes" }, { "v", v } })); }

    // ---- window
    public void ApplyWindow()
    {
        if (Papel) return; bool bare = Solo || Mine("semBorda", false);
        if (!Full)
        {
            var r = Bounds; var want = bare ? FormBorderStyle.None : FormBorderStyle.Sizable;
            if (FormBorderStyle != want) { FormBorderStyle = want; Bounds = r; }
            Padding = bare && !Solo ? new Padding(4) : Padding.Empty; // a thin edge to grab for resizing
        }
        TopMost = Pinned; Opacity = Math.Max(30, Math.Min(100, Mine("opacidade", 100))) / 100.0;
        if (Solo) Win.PassClicks(Handle, cfg.Get("minaPula", true)); // hopping around, she must not get in the way of the mouse
    }
    public void ToggleFull()
    {
        if (Papel || Solo) return;
        if (!Full) { beforeState = WindowState; if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal; before = Bounds; Full = true; Padding = Padding.Empty; FormBorderStyle = FormBorderStyle.None; Bounds = Screen.FromRectangle(before).Bounds; }
        else { Full = false; FormBorderStyle = Mine("semBorda", false) ? FormBorderStyle.None : FormBorderStyle.Sizable; Bounds = before; WindowState = beforeState; ApplyWindow(); }
    }
    // A small window shows the same scene smaller, instead of cutting the cover and the lyrics.
    public void Fit()
    {
        if (web.CoreWebView2 == null || Papel || Solo || web.Width < 50) return;
        bool some = View != "tudo"; // lyrics or cover alone need less room
        double k = Win.GetDpiForWindow(Handle) / 96.0, z = Math.Max(0.25, Math.Min(1, Math.Min(web.Width / k / (some ? 520 : 1100), web.Height / k / (some ? 420 : 560))));
        if (Math.Abs(web.ZoomFactor - z) > 0.004) web.ZoomFactor = z;
    }
    protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); if (web != null) Fit(); }
    protected override void OnResizeEnd(EventArgs e) { base.OnResizeEnd(e); Remember(); }
    void Remember() { if (Papel || Full || WindowState != FormWindowState.Normal) return; SetMine("x", Left); SetMine("y", Top); SetMine("w", Width); SetMine("h", Height); }

    // Nothing to see (minimised, or a full screen game on top of the wallpaper): stop drawing.
    public bool CheckHidden()
    {
        if (Solo && Pinned && Visible) Win.Raise(Handle); // stay above our other pinned windows too
        bool h = !Papel && WindowState == FormWindowState.Minimized || Papel && Win.FullScreenOver(Bounds);
        if (h != hidden) { hidden = h; web.Visible = !h; }
        return h;
    }

    // ---- wallpaper
    Screen Monitor_() { string n = cfg.Get("monitor", ""); return Screen.AllScreens.FirstOrDefault(x => x.DeviceName == n) ?? Screen.PrimaryScreen; }
    void Moved(object o, EventArgs e) { BeginInvoke((Action)(() => Win.ToDesktop(this, Monitor_().Bounds))); }
    // The icons layer gets the mouse, so left clicks on the empty desktop are passed on to the buttons.
    void ListenClicks()
    {
        var d = new Win.RAWINPUTDEVICE { usagePage = 1, usage = 2, flags = 0x100 /* also in the background */, target = Handle };
        Win.RegisterRawInputDevices(new[] { d }, 1, Marshal.SizeOf(typeof(Win.RAWINPUTDEVICE)));
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0xFF && Papel)
        {
            if (Win.LeftUp(m.LParam))
            {
                var p = Cursor.Position; var c = new StringBuilder(64); Win.GetClassName(Win.WindowFromPoint(p), c, 64);
                if (Bounds_().Contains(p) && Array.IndexOf(new[] { "SysListView32", "SHELLDLL_DefView", "Progman", "WorkerW" }, c.ToString()) >= 0)
                {
                    var b = Bounds_(); double k = Win.GetDpiForWindow(Handle) / 96.0;
                    Post("{\"t\":\"clique\",\"x\":" + (int)((p.X - b.X) / k) + ",\"y\":" + (int)((p.Y - b.Y) / k) + "}");
                }
            }
        }
        if (m.Msg == 0x84 && !Papel && !Solo && !Full && FormBorderStyle == FormBorderStyle.None)
        {
            var p = PointToClient(new Point((short)((long)m.LParam & 0xFFFF), (short)(((long)m.LParam >> 16) & 0xFFFF))); int g = 6;
            bool l = p.X < g, r = p.X >= Width - g, t = p.Y < g, b = p.Y >= Height - g;
            int h = t ? (l ? 13 : r ? 14 : 12) : b ? (l ? 16 : r ? 17 : 15) : l ? 10 : r ? 11 : 0;
            if (h != 0) { m.Result = (IntPtr)h; return; }
        }
        base.WndProc(ref m);
    }
    public Rectangle Bounds_() { Win.RECT r; Win.GetWindowRect(Handle, out r); return Rectangle.FromLTRB(r.L, r.T, r.R, r.B); }

    public void Finish()
    {
        if (finishing) return; Remember(); finishing = true; ready = false;
        if (Papel) SystemEvents.DisplaySettingsChanged -= Moved;
        try { web.Dispose(); } catch { }
        if (!IsDisposed) Close();
        if (Papel) Win.SystemParametersInfo(20, 0, null, 0); // repaint the user's own wallpaper
    }
}

static class Win
{
    struct MARGINS { public int L, R, T, B; }
    [DllImport("dwmapi")] static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref MARGINS m);
    [DllImport("user32")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
    public static void PassClicks(IntPtr h, bool on)
    {
        long x = (long)GetLong(h, -20); bool lay = (x & 0x80000) != 0; SetLong(h, -20, (IntPtr)(on ? x | 0x80020 : x & ~0x20L));
        if (on && !lay) SetLayeredWindowAttributes(h, 0, 255, 2);
    }
    public static void Raise(IntPtr h) { SetWindowPos(h, (IntPtr)(-1), 0, 0, 0, 0, 0x13); } // no move, no size, no focus
    public static void Glass(IntPtr h) { var m = new MARGINS { L = -1, R = -1, T = -1, B = -1 }; DwmExtendFrameIntoClientArea(h, ref m); } // black becomes see-through
    public struct RECT { public int L, T, R, B; }
    public struct RAWINPUTDEVICE { public ushort usagePage, usage; public int flags; public IntPtr target; }
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string s);
    [DllImport("user32")] public static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32")] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32")] public static extern bool ReleaseCapture();
    [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] public static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] d, int n, int size);
    [DllImport("user32")] static extern int GetRawInputData(IntPtr h, int cmd, byte[] data, ref int size, int header);
    [DllImport("user32")] public static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32")] public static extern int GetDpiForWindow(IntPtr h);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(int a, int b, string c, int d);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
    [DllImport("user32")] static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, IntPtr l, int f, int ms, out IntPtr r);
    [DllImport("user32")] static extern IntPtr SetParent(IntPtr c, IntPtr p);
    [DllImport("user32")] static extern IntPtr GetParent(IntPtr c);
    [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, int f);
    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetLong(IntPtr h, int i);
    [DllImport("user32", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetLong(IntPtr h, int i, IntPtr v);
    [DllImport("user32")] static extern bool SetLayeredWindowAttributes(IntPtr h, int key, byte alpha, int f);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32")] static extern bool EnumWindows(EnumProc p, IntPtr l);

    public static bool LeftUp(IntPtr l)
    {
        int head = 8 + IntPtr.Size * 2, size = 0; GetRawInputData(l, 0x10000003, null, ref size, head);
        if (size <= 0 || size > 1024) return false; var b = new byte[size];
        return GetRawInputData(l, 0x10000003, b, ref size, head) > 0 && BitConverter.ToInt32(b, 0) == 0 && (BitConverter.ToUInt16(b, head + 4) & 2) != 0;
    }

    // Windows has no official way to draw behind the icons; this asks the desktop to split its layers and moves in between.
    public static void ToDesktop(Form f, Rectangle r)
    {
        IntPtr prog = FindWindow("Progman", null), x, parent, view = FindWindowEx(prog, IntPtr.Zero, "SHELLDLL_DefView", null);
        SendMessageTimeout(prog, 0x052C, (IntPtr)0xD, (IntPtr)1, 0, 1000, out x);
        bool raised = ((long)GetLong(prog, -20) & 0x200000) != 0; // newer Windows 11: everything lives inside Progman
        if (raised) { parent = prog; view = FindWindowEx(prog, IntPtr.Zero, "SHELLDLL_DefView", null); }
        else
        {
            parent = IntPtr.Zero; view = IntPtr.Zero;
            EnumWindows((h, l) => { if (FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) parent = FindWindowEx(IntPtr.Zero, h, "WorkerW", null); return true; }, IntPtr.Zero);
            if (parent == IntPtr.Zero) parent = prog;
        }
        IntPtr me = f.Handle; long st = (long)GetLong(me, -16); SetLong(me, -16, (IntPtr)(st & ~0x80000000L | 0x40000000L));
        long ex = (long)GetLong(me, -20); SetLong(me, -20, (IntPtr)(ex | 0x80000 | 0x08000000)); SetLayeredWindowAttributes(me, 0, 255, 2);
        if (GetParent(me) != parent) SetParent(me, parent);
        RECT o; GetWindowRect(parent, out o);
        if (raised && view != IntPtr.Zero)
        {
            SetWindowPos(me, view, r.X - o.L, r.Y - o.T, r.Width, r.Height, 0x50);
            IntPtr ww = FindWindowEx(prog, IntPtr.Zero, "WorkerW", null); if (ww != IntPtr.Zero) SetWindowPos(ww, (IntPtr)1, 0, 0, 0, 0, 0x13);
        }
        else SetWindowPos(me, IntPtr.Zero, r.X - o.L, r.Y - o.T, r.Width, r.Height, 0x50);
        f.Visible = true;
    }

    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, int flags);
    // Either the window in use or, when the focus is elsewhere, whatever solid window sits in the middle of the screen.
    public static bool FullScreenOver(Rectangle s)
    {
        if (Covers(GetForegroundWindow(), s)) return true;
        IntPtr mid = GetAncestor(WindowFromPoint(new Point(s.Left + s.Width / 2, s.Top + s.Height / 2)), 2);
        return mid != IntPtr.Zero && ((long)GetLong(mid, -20) & 0x80000) == 0 && Covers(mid, s); // layered = see-through overlay
    }
    static bool Covers(IntPtr h, Rectangle s)
    {
        if (h == IntPtr.Zero) return false;
        var c = new StringBuilder(64); GetClassName(h, c, 64); string n = c.ToString();
        if (n == "Progman" || n == "WorkerW" || n == "Shell_TrayWnd" || n == "XamlExplorerHostIslandWindow" || n == "ForegroundStaging") return false;
        RECT r; if (!GetWindowRect(h, out r)) return false;
        return r.L <= s.Left && r.T <= s.Top && r.R >= s.Right && r.B >= s.Bottom && ((long)GetLong(h, -16) & 0xC00000) != 0xC00000; // a maximised window still has its title bar
    }
}
