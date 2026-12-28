// Control Deck: starts the panel server, shows the tray icon, the notes and the settings window.
// Build with app\build.cmd (uses the C# 5 compiler that is part of Windows).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using WF = System.Windows.Forms;
using SD = System.Drawing;

[assembly: AssemblyTitle("Control Deck")]
[assembly: AssemblyProduct("Control Deck")]
[assembly: AssemblyCompany("Valas")]
[assembly: AssemblyCopyright("© 2026 Valas")]
[assembly: AssemblyDescription("Control this PC from a phone or tablet")]
[assembly: AssemblyVersion("1.2.3.0")]

public static class Program {
  [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
  [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
  static NotesWindow notes;
  // Made when it is first shown.
  public static NotesWindow Notes { get { return notes ?? (notes = new NotesWindow()); } }
  public static bool NotesShown { get { return notes != null && notes.Win.IsVisible; } }
  static SettingsWindow settings;
  static Tray tray;

  [STAThread] public static void Main(string[] args) {
    if (args.Contains("--helper")) Helper.Run(); else Window(args); // apart, so that the helper never loads the parts for windows
  }
  [MethodImpl(MethodImplOptions.NoInlining)] static void Window(string[] args) {
    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
    if (args.Contains("--uninstall")) { Uninstall.Run(); return; }
    if (args.Contains("--allow")) { Environment.ExitCode = Panel.Allow() ? 0 : 1; return; }
    bool atStart = args.Contains("--start"), first, x;
    using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, "ControlDeck.Show", out first))
    using (var quit = new EventWaitHandle(false, EventResetMode.AutoReset, "ControlDeck.Quit", out x)) {
      if (!first) { if (!atStart) { AllowSetForegroundWindow(-1); show.Set(); } return; } // already running
      Directory.CreateDirectory(Path.Combine(Files.Data, "icons"));
      ProfileOptimization.SetProfileRoot(Files.Data); ProfileOptimization.StartProfile("start.profile"); // .NET prepares on a second core what the last start needed
      RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly; // these simple windows need no graphics card; its driver would take 30 MB
      var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
      app.DispatcherUnhandledException += delegate(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e) {
        Files.Log(e.Exception.ToString()); e.Handled = true; if (tray != null) tray.Say("Something went wrong: " + e.Exception.Message, true);
      };
      bool newHere = !File.Exists(Files.Buttons);
      if (newHere) AppList.FirstChoice();
      // A new install starts with everything on but Claude. Not the fallback values: an update must not switch things on for someone.
      if (newHere && !File.Exists(Files.Config)) Files.Write(Files.Config, Files.Js.Serialize(new Dictionary<string, object> {
        { "tabs", new[] { "apps", "notes", "system", "manage" } }, { "side", new[] { "clock", "battery", "meters", "net", "bright", "volume", "keys", "notes", "timer" } },
        { "night", true }, { "power", true }, { "timer", true }, { "alerts", true }, { "clicks", true }, { "text", true }, { "files", true }, { "games", true }, { "touch", true }, { "notesAtStart", true } }));
      if (newHere && !File.Exists(Files.Notes)) Files.Write(Files.Notes, Files.Js.Serialize(new[] {
        new { id = 1, text = "این یک نمونه است: روی کامپیوتر Ctrl + Alt + N را بزنید و یادداشت بنویسید. وقتی انجام شد، اینجا رویش بزنید.", due = (object)null, done = false },
        new { id = 2, text = "This is a sample: press Ctrl + Alt + N on your PC to write a note. Tap it here when it is done.", due = (object)null, done = false } }));
      Panel.Start();
      tray = new Tray();
      ThreadPool.RegisterWaitForSingleObject(show, delegate { app.Dispatcher.BeginInvoke(new Action(OpenSettings)); }, null, -1, false);
      ThreadPool.RegisterWaitForSingleObject(quit, delegate { app.Dispatcher.BeginInvoke(new Action(Quit)); }, null, -1, true);
      app.SessionEnding += delegate { if (notes != null) notes.Quitting = true; };
      RegisterHotKey(IntPtr.Zero, 1, 0x4003, 0x4E); // Ctrl + Alt + N
      ComponentDispatcher.ThreadPreprocessMessage += delegate(ref MSG m, ref bool done) { if (m.message == 0x312) { Notes.Toggle(); done = true; } };
      if (Files.Flag("notesAtStart", false)) Notes.Bring();
      if (!atStart || newHere) OpenSettings();
      app.Run();
      tray.Dispose(); Panel.Stop();
    }
  }
  // A fresh window reads every setting again.
  public static void Reopen(string say) { double x = settings.Win.Left, y = settings.Win.Top; settings.Win.Close(); OpenSettings(); settings.Win.Left = x; settings.Win.Top = y; settings.Tell(say); }
  public static void OpenSettings() {
    if (settings == null) { settings = new SettingsWindow(); settings.Win.Closed += delegate { settings = null; GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); }; }
    settings.Bring();
  }
  public static void Say(string s, bool bad) { tray.Say(s, bad); }
  public static void Quit() { if (notes != null) { notes.Quitting = true; notes.Remember(); } Application.Current.Shutdown(); }
}

// ---------- files shared with server.js ----------
public static class Files {
  public static readonly string Home = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
  public static readonly string Data = Path.Combine(Home, "data"), Buttons = Path.Combine(Home, "buttons.json"),
    Config = Path.Combine(Data, "config.json"), Auth = Path.Combine(Data, "auth.json"), Notes = Path.Combine(Data, "notes.json"), Marker = Path.Combine(Home, "installed.txt"),
    // Not Documents: Windows can block programs it doesn't know from writing there.
    Downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
  public static readonly JavaScriptSerializer Js = new JavaScriptSerializer { MaxJsonLength = 1 << 24 };
  public static void Write(string file, string text) {
    string tmp = file + ".app.tmp"; File.WriteAllText(tmp, text, new UTF8Encoding(false));
    if (File.Exists(file)) File.Replace(tmp, file, null); else File.Move(tmp, file);
  }
  static Dictionary<string, object> Dict(string file) {
    return File.Exists(file) ? Js.Deserialize<Dictionary<string, object>>(File.ReadAllText(file)) : new Dictionary<string, object>();
  }
  // The settings are asked for many times in a row; the file is read again only when it has changed.
  static Dictionary<string, object> look; static DateTime lookAt; static readonly object gate = new object();
  static Dictionary<string, object> Look() {
    lock (gate) { var at = File.GetLastWriteTimeUtc(Config); if (look == null || at != lookAt) { look = Dict(Config); lookAt = at; } return look; }
  }
  public static T Get<T>(string key, T fallback) {
    try { object v; return Look().TryGetValue(key, out v) && v != null ? Js.ConvertToType<T>(v) : fallback; } catch (Exception e) { Log(e.Message); return fallback; }
  }
  public static bool Flag(string key, bool fallback) { return Get<bool>(key, fallback); }
  public static void Set(string key, object value) { lock (gate) { var d = Dict(Config); d[key] = value; Write(Config, Js.Serialize(d)); look = null; } }
  public static string Pin() { object v; return Dict(Auth).TryGetValue("pin", out v) ? v.ToString() : ""; }
  public static void SetPin(string pin) { var d = Dict(Auth); d["pin"] = pin; Write(Auth, Js.Serialize(d)); }
  public static void Log(string s) { try { File.AppendAllText(Path.Combine(Data, "app.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s + "\r\n"); } catch { } }
}

// ---------- files for the device ----------
public static class Share {
  public static readonly string Folder = Path.Combine(Files.Downloads, "Control Deck"); // server.js uses the same folder
  // Copies the files and says how it went.
  public static async Task<string> Send(string[] files) {
    string bad = null; int n = 0;
    if (!Files.Flag("files", true)) Files.Set("files", true);
    await Task.Run(delegate {
      foreach (var f in files) {
        string part = null;
        try {
          if (Directory.Exists(f)) { bad = "Folders can’t be sent. Choose the files in it."; continue; }
          Directory.CreateDirectory(Folder); string b = Path.GetFileNameWithoutExtension(f), x = Path.GetExtension(f), to = Path.Combine(Folder, b + x);
          if (Path.GetDirectoryName(f).Equals(Folder, StringComparison.OrdinalIgnoreCase)) { n++; continue; }
          for (int i = 2; File.Exists(to); i++) to = Path.Combine(Folder, b + " (" + i + ")" + x);
          part = Path.Combine(Folder, Guid.NewGuid().ToString("N") + ".part"); // the device sees a file only when it is complete
          File.Copy(f, part); File.SetAttributes(part, FileAttributes.Normal); File.SetLastWriteTime(part, DateTime.Now); File.Move(part, to); n++;
        } catch (Exception e) { bad = e.Message; try { if (part != null) File.Delete(part); } catch { } }
      }
    });
    return bad ?? (n == 1 ? "Ready on the device, under Files" : n + " files are ready on the device, under Files");
  }
}

// ---------- talking to the server ----------
public static class Api {
  public const string Url = "http://127.0.0.1:8090";
  static readonly HttpClient http = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(6) };
  static string token;
  public static async Task<string> Call(HttpMethod m, string path, object body) {
    for (int turn = 0; ; turn++) {
      if (token == null) {
        var r = await http.PostAsync(Url + "/api/login", new StringContent(Files.Js.Serialize(new { pin = Files.Pin() }), Encoding.UTF8));
        r.EnsureSuccessStatusCode();
        token = (string)Files.Js.Deserialize<Dictionary<string, object>>(await r.Content.ReadAsStringAsync())["token"];
      }
      var q = new HttpRequestMessage(m, Url + path); q.Headers.Add("X-Token", token);
      if (body != null) q.Content = new StringContent(Files.Js.Serialize(body), Encoding.UTF8);
      var a = await http.SendAsync(q);
      if ((int)a.StatusCode == 401 && turn == 0) { token = null; continue; } // the PIN was changed
      a.EnsureSuccessStatusCode();
      return await a.Content.ReadAsStringAsync();
    }
  }
}

// ---------- the panel server (node server.js) ----------
public static class Panel {
  public const int Port = 8090; public const string Local = "http://localhost:8090";
  static readonly object gate = new object();
  static Process proc; static bool want; static int quick; static IntPtr job;

  public static string Node() {
    string own = Path.Combine(Files.Home, "runtime", "node.exe");
    if (File.Exists(own)) return own;
    string pf = Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432") ?? "", "nodejs", "node.exe");
    return File.Exists(pf) ? pf : null;
  }
  public static bool On() { return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(e => e.Port == Port); }
  public static void Start() {
    lock (gate) {
      want = true;
      if (proc != null && !proc.HasExited) return;
      string node = Node();
      if (node == null) { Files.Log("node.exe not found"); return; }
      if (On()) { Files.Log("Port 8090 is already in use"); return; }
      var p = new Process { EnableRaisingEvents = true, StartInfo = new ProcessStartInfo(node, "server.js") {
        WorkingDirectory = Files.Home, UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, StandardErrorEncoding = Encoding.UTF8 } };
      p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (!string.IsNullOrEmpty(e.Data)) Files.Log("server: " + e.Data); };
      var at = DateTime.UtcNow;
      // Not on the event's own thread: it holds the Process lock, and Stop() asks for that one while holding the gate.
      p.Exited += delegate { ThreadPool.QueueUserWorkItem(delegate {
        lock (gate) { if (!want || proc != p) return; quick = (DateTime.UtcNow - at).TotalSeconds < 15 ? quick + 1 : 0; if (quick > 4) { want = false; return; } }
        Thread.Sleep(3000); lock (gate) { if (want) Start(); }
      }); };
      p.Start(); p.BeginErrorReadLine(); proc = p; Join(p);
    }
  }
  public static void Stop() {
    lock (gate) { want = false; quick = 0; if (proc != null && !proc.HasExited) { proc.Kill(); proc.WaitForExit(5000); } proc = null; }
  }
  // Runs in the background and tells the result.
  public static void Switch(bool on, bool restart) {
    ThreadPool.QueueUserWorkItem(delegate {
      if (!on || restart) Stop();
      if (on) Start();
      for (int i = 0; i < 20 && On() != on; i++) Thread.Sleep(250);
      bool ok = On() == on;
      Program.Say(ok ? (on ? "The panel is on." : "The panel is off.") : (on ? "The panel did not start. See data\\app.log." : "Another program is still using port 8090."), !ok);
    });
  }

  // The server must never outlive this program.
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr a, string name);
  [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int cls, IntPtr info, uint len);
  [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
  static void Join(Process p) {
    if (job == IntPtr.Zero) {
      job = CreateJobObject(IntPtr.Zero, null);
      IntPtr info = Marshal.AllocHGlobal(144); // JOBOBJECT_EXTENDED_LIMIT_INFORMATION, 64-bit
      for (int i = 0; i < 144; i++) Marshal.WriteByte(info, i, 0);
      Marshal.WriteInt32(info, 16, 0x2000); // kill on close
      SetInformationJobObject(job, 9, info, 144); Marshal.FreeHGlobal(info);
    }
    AssignProcessToJobObject(job, p.Handle);
  }

  // ----- network -----
  // Real network cards that are connected: no VPN, no virtual ones.
  public static IEnumerable<NetworkInterface> Cards() {
    return NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up
      && (n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || n.NetworkInterfaceType.ToString().Contains("Ethernet"))
      && !Regex.IsMatch(n.Name + " " + n.Description, "vpn|wireguard|wintun|tap-windows|virtual|vethernet|hyper-v|bluetooth", RegexOptions.IgnoreCase));
  }
  public static List<string> Addresses() {
    var best = new List<string>();
    foreach (var n in Cards()) {
      var ip = n.GetIPProperties();
      foreach (var a in ip.UnicastAddresses)
        if (a.Address.AddressFamily == AddressFamily.InterNetwork && !a.Address.ToString().StartsWith("169.254.")) {
          if (ip.GatewayAddresses.Count > 0) best.Insert(0, a.Address.ToString()); else best.Add(a.Address.ToString());
        }
    }
    return best;
  }
  // Does Windows Firewall let other devices reach the server on the current network?
  public static bool Allowed() {
    dynamic fw = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"));
    int now = fw.CurrentProfileTypes; string node = Node(); bool allow = false;
    foreach (dynamic r in fw.Rules) {
      if ((int)r.Direction != 1 || !(bool)r.Enabled) continue;
      string app = r.ApplicationName as string;
      if (app == null || !string.Equals(Environment.ExpandEnvironmentVariables(app), node, StringComparison.OrdinalIgnoreCase)) continue;
      if (((int)r.Profiles & now) == 0) continue;
      if ((int)r.Action == 0) return false;
      allow = true;
    }
    return allow;
  }
  // Asks for administrator approval. Only the local network, only this program and port.
  public static bool Allow() {
    string node = Node(), own = Path.Combine(Files.Home, "runtime", "node.exe");
    string cmd = "netsh advfirewall firewall delete rule name=\"Control Deck\"";
    if (node == own) cmd += " & netsh advfirewall firewall delete rule name=all dir=in program=\"" + node + "\""; // leftovers of a refused Windows prompt
    cmd += " & netsh advfirewall firewall add rule name=\"Control Deck\" dir=in action=allow protocol=TCP localport=" + Port + " remoteip=localsubnet profile=any program=\"" + node + "\"";
    return Elevated(cmd);
  }
  public static bool Elevated(string cmd) {
    try {
      using (var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + cmd + "\"") { Verb = "runas", UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden })) { p.WaitForExit(); return p.ExitCode == 0; }
    } catch (System.ComponentModel.Win32Exception) { return false; } // refused
  }
}

// ---------- start with Windows ----------
public static class AutoStart {
  const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "Control Deck";
  static string Line { get { return "\"" + Path.Combine(Files.Home, "ControlDeck.exe") + "\" --start"; } }
  public static bool On {
    get { using (var k = Registry.CurrentUser.OpenSubKey(Key)) return k != null && string.Equals(k.GetValue(Name) as string, Line, StringComparison.OrdinalIgnoreCase); }
    set { using (var k = Registry.CurrentUser.CreateSubKey(Key)) if (value) k.SetValue(Name, Line); else k.DeleteValue(Name, false); }
  }
}

// ---------- icon next to the clock ----------
// A click shows or hides the notes, a right click opens the menu.
public class Tray : IDisposable {
  class Dark : WF.ProfessionalColorTable {
    static SD.Color Back, Hover, Mark;
    public static void Paint() { var t = SettingsWindow.Theme(); Back = SD.ColorTranslator.FromHtml(t[2]); Hover = WF.ControlPaint.Light(SD.ColorTranslator.FromHtml(t[1]), 0.25f); Mark = SD.ColorTranslator.FromHtml(t[4]); }
    public override SD.Color ToolStripDropDownBackground { get { return Back; } }
    public override SD.Color ImageMarginGradientBegin { get { return Back; } }
    public override SD.Color ImageMarginGradientMiddle { get { return Back; } }
    public override SD.Color ImageMarginGradientEnd { get { return Back; } }
    public override SD.Color MenuItemSelected { get { return Hover; } }
    public override SD.Color MenuItemBorder { get { return Hover; } }
    public override SD.Color MenuBorder { get { return Hover; } }
    public override SD.Color SeparatorDark { get { return Hover; } }
    public override SD.Color SeparatorLight { get { return Back; } }
    public override SD.Color CheckBackground { get { return Mark; } }
    public override SD.Color CheckSelectedBackground { get { return Mark; } }
    public override SD.Color ButtonSelectedBorder { get { return Hover; } }
  }
  readonly WF.NotifyIcon icon = new WF.NotifyIcon();
  readonly WF.ContextMenuStrip menu = new WF.ContextMenuStrip();
  public Tray() {
    Add("Open Control Deck", Program.OpenSettings).Font = new SD.Font(menu.Font, SD.FontStyle.Bold);
    menu.Items.Add(new WF.ToolStripSeparator());
    WF.ToolStripItem show = Add("Hide notes", delegate { Program.Notes.Toggle(); }), pin = Add("Keep notes on top", delegate { Program.Notes.TogglePin(); });
    menu.Items.Add(new WF.ToolStripSeparator());
    Add("Open panel on this PC", delegate { Process.Start(Panel.Local); });
    WF.ToolStripItem restart = Add("Restart panel", delegate { Panel.Switch(true, true); }), power = Add("Turn panel off", delegate { Panel.Switch(!Panel.On(), false); });
    menu.Items.Add(new WF.ToolStripSeparator());
    Add("Quit (turns the panel off)", Program.Quit);
    menu.Renderer = new WF.ToolStripProfessionalRenderer(new Dark()); menu.ForeColor = SD.Color.FromArgb(244, 241, 234);
    menu.Opening += delegate {
      Dark.Paint();
      bool on = Panel.On();
      show.Text = Program.NotesShown ? "Hide notes" : "Show notes"; ((WF.ToolStripMenuItem)pin).Checked = NotesWindow.Pinned;
      restart.Enabled = on; power.Text = on ? "Turn panel off" : "Turn panel on";
    };
    var size = WF.SystemInformation.SmallIconSize;
    using (var big = new SD.Bitmap(Path.Combine(Files.Home, "public", "icon.png"))) using (var small = new SD.Bitmap(size.Width, size.Height)) {
      using (var g = SD.Graphics.FromImage(small)) { g.InterpolationMode = SD.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(big, 0, 0, size.Width, size.Height); }
      icon.Icon = SD.Icon.FromHandle(small.GetHicon());
    }
    icon.Text = "Control Deck"; icon.ContextMenuStrip = menu;
    icon.MouseClick += delegate(object s, WF.MouseEventArgs e) { if (e.Button == WF.MouseButtons.Left) Program.Notes.TrayClick(); };
    icon.Visible = true;
  }
  WF.ToolStripItem Add(string text, Action act) {
    var i = new WF.ToolStripMenuItem(text) { Padding = new WF.Padding(0, 4, 0, 4) };
    i.Click += delegate { try { act(); } catch (Exception e) { icon.ShowBalloonTip(4000, "Control Deck", e.Message, WF.ToolTipIcon.Warning); } };
    menu.Items.Add(i); return i;
  }
  public void Say(string s, bool bad) { icon.ShowBalloonTip(3000, "Control Deck", s, bad ? WF.ToolTipIcon.Warning : WF.ToolTipIcon.Info); }
  public void Dispose() { icon.Visible = false; icon.Dispose(); menu.Dispose(); }
}
