// The part that touches Windows for server.js: the same program, started with --helper, without a window.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using WF = System.Windows.Forms;

// The picture Windows shows for a program, folder or file. The caller deletes it.
public static class ShellIcon {
  [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
  [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
  static extern void SHCreateItemFromParsingName(string path, IntPtr bc, [In] ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IFactory item);
  [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
  [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IFactory { void GetImage(SIZE size, int flags, out IntPtr hbm); }
  public static IntPtr Get(string target, int px) {
    Guid iid = typeof(IFactory).GUID; IFactory f; IntPtr h; SHCreateItemFromParsingName(target, IntPtr.Zero, ref iid, out f);
    try { f.GetImage(new SIZE { cx = px, cy = px }, 4, out h); return h; } finally { Marshal.ReleaseComObject(f); } // 4 = icon only
  }
}

public static class Helper {
  // Lines come in as "id command base64args..." and go out as "id ok answer" or "id err message".
  // The loop has its own thread: a thread with windows (clipboard) must not sleep while it waits for the next line.
  public static void Run() { var t = new Thread(Loop); t.SetApartmentState(ApartmentState.MTA); t.Start(); t.Join(); }
  static void Loop() {
    var utf = new UTF8Encoding(false); string line;
    using (var i = new StreamReader(Console.OpenStandardInput(), utf)) using (var o = new StreamWriter(Console.OpenStandardOutput(), utf) { AutoFlush = true })
      while ((line = i.ReadLine()) != null) {
        var p = line.Trim().Split(' '); if (p.Length < 2) continue;
        string s; try { s = " ok " + Do(p[1], p.Skip(2).Select(x => utf.GetString(Convert.FromBase64String(x))).ToArray()); } catch (Exception e) { s = " err " + Regex.Replace(e.Message, "\\s+", " "); }
        o.Write(p[0] + s + "\n");
      }
  }
  static string Do(string cmd, string[] a) {
    switch (cmd) {
      case "net": return Traffic() + " " + Battery() + " " + Volume(-1) + " " + Gpu();
      case "mouse": Mouse(int.Parse(a[0]), int.Parse(a[1]), int.Parse(a[2]), a[3]); return "";
      case "left": Keys(0x25); return "";
      case "right": Keys(0x27); return "";
      case "space": Keys(0x20); return "";
      case "enter": Keys(0x0D); return "";
      case "esc": Keys(0x1B); return "";
      case "screenshot": Keys(0x5B, 0x2C); return ""; // Win + PrintScreen
      case "volume": return Volume(int.Parse(a[0]));
      case "bright": return Bright(int.Parse(a[0]));
      case "open":
        Keys(0xE8); // unassigned key: lets the opened window come to the front
        using (a.Length > 1 ? Process.Start(a[1], "\"" + a[0] + "\"") : Process.Start(a[0])) return "";
      case "admin": Keys(0xE8); Admin(a[0]); return "";
      case "icon": Icon(a[0], a[1]); return "";
      case "apps": return Base64(Top(8));
      case "close": Close(a[0]); return "";
      case "settext": Window(delegate { WF.Clipboard.SetDataObject(a[0], true, 10, 50); }); return "";
      case "gettext": { string t = ""; Window(delegate { t = WF.Clipboard.GetText(); }); return Base64(t.Length > 10000 ? t.Substring(0, 10000) : t); }
      case "lock": if (!LockWorkStation()) throw new Exception("lock failed"); return "";
      case "sleep": if (!SetSuspendState(false, false, false)) throw new Exception("sleep failed"); return "";
      case "restart":
        using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/r /t 0") { UseShellExecute = false, CreateNoWindow = true })) { p.WaitForExit(); if (p.ExitCode != 0) throw new Exception("restart failed"); } return "";
      default: throw new Exception("unknown command");
    }
  }
  static string Base64(string s) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(s)); }
  // The clipboard needs a thread of the kind that windows use.
  static void Window(Action f) {
    Exception bad = null; var t = new Thread(delegate() { try { f(); } catch (Exception e) { bad = e; } });
    t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); if (bad != null) throw bad;
  }

  // ----- numbers for the panel -----
  // Bytes through the real network card, so nothing is counted twice in a VPN tunnel.
  static string Traffic() {
    long rx = 0, tx = 0; foreach (var n in Panel.Cards()) { var s = n.GetIPStatistics(); rx += s.BytesReceived; tx += s.BytesSent; }
    return rx + " " + tx;
  }
  // The first NVIDIA card, asked through the library of its driver. "-1 -1" without one.
  [DllImport("nvml.dll")] static extern int nvmlInit_v2();
  [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr card);
  [DllImport("nvml.dll")] static extern int nvmlDeviceGetUtilizationRates(IntPtr card, out ulong use); // two numbers: chip, memory
  [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr card, int sensor, out uint t);
  static IntPtr card; static bool noCard;
  static string Gpu() {
    if (noCard) return "-1 -1";
    try {
      if (card == IntPtr.Zero && (nvmlInit_v2() != 0 || nvmlDeviceGetHandleByIndex_v2(0, out card) != 0)) { noCard = true; return "-1 -1"; }
      // 999: the card of a laptop is asleep, so it does nothing. Connecting anew each time, as nvidia-smi does, would wake it every time.
      ulong use; uint t; int e = nvmlDeviceGetUtilizationRates(card, out use); if (e == 999) use = 0; else if (e != 0) { card = IntPtr.Zero; return "-1 -1"; }
      return (uint)use + " " + (nvmlDeviceGetTemperature(card, 0, out t) == 0 ? (int)t : -1);
    } catch (Exception) { noCard = true; return "-1 -1"; } // no such library
  }
  // -1 only reads. Never fully dark.
  static string Bright(int set) {
    int now = Wmi("WmiMonitorBrightness", m => Convert.ToInt32(m["CurrentBrightness"]));
    if (set >= 0 && (set = Math.Max(10, Math.Min(100, set))) != now) { Wmi("WmiMonitorBrightnessMethods", m => { m.InvokeMethod("WmiSetBrightness", new object[] { 0, set }); return 0; }); now = set; }
    return now.ToString();
  }
  static int Wmi(string name, Func<ManagementObject, int> f) {
    using (var s = new ManagementObjectSearcher("root\\wmi", "SELECT * FROM " + name)) foreach (ManagementObject m in s.Get()) using (m) return f(m);
    throw new Exception("this screen can't be dimmed");
  }
  [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
  [DllImport("user32.dll", SetLastError=true)] static extern bool LockWorkStation();

  // Windows asks for a Yes on the PC first. That can take minutes, so it waits on its own thread and the panel goes on.
  static void Admin(string target) {
    var t = new Thread(delegate() {
      try { Process.Start(new ProcessStartInfo(target) { Verb = "runas", UseShellExecute = true }); }
      catch (System.ComponentModel.Win32Exception e) { if (e.NativeErrorCode != 1223) Console.Error.WriteLine("Could not run as administrator: " + e.Message); } // 1223: answered No
    });
    t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start();
  }

  // ----- running apps -----
  delegate bool EnumProc(IntPtr h, IntPtr p);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr p);
  [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, EnumProc cb, IntPtr p);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
  [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
  [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll", SetLastError=true)] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
  [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int c, IntPtr buf, int len, out int need);
  [DllImport("powrprof.dll", SetLastError=true)] static extern bool SetSuspendState(bool hibernate, bool force, bool noWake);
  [StructLayout(LayoutKind.Sequential)] struct POWER { public byte AC, Flag, Pct, Saver; public int Life, Full; }
  [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out POWER p);

  class App { public string Exe; public long Ram; public List<int> Pids = new List<int>(); public List<IntPtr> Wins = new List<IntPtr>(); }
  static readonly HashSet<string> Hidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
    "explorer.exe","dwm.exe","csrss.exe","winlogon.exe","fontdrvhost.exe","sihost.exe","taskhostw.exe","ctfmon.exe","svchost.exe",
    "RuntimeBroker.exe","StartMenuExperienceHost.exe","SearchHost.exe","ShellExperienceHost.exe","TextInputHost.exe","ShellHost.exe",
    "ApplicationFrameHost.exe","conhost.exe","dllhost.exe","LockApp.exe","backgroundTaskHost.exe","SecurityHealthSystray.exe","nvidia-smi.exe" };

  static Dictionary<uint, List<IntPtr>> Windows() {
    var map = new Dictionary<uint, List<IntPtr>>();
    EnumWindows(delegate(IntPtr h, IntPtr z) {
      int cloaked;
      if (!IsWindowVisible(h) || GetWindow(h, 4) != IntPtr.Zero || GetWindowTextLength(h) == 0) return true;
      if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
      if ((GetWindowLong(h, -20) & 0x08000080) != 0) return true; // overlays and tool windows
      uint pid; GetWindowThreadProcessId(h, out pid);
      StringBuilder c = new StringBuilder(64); GetClassName(h, c, 64);
      if (c.ToString() == "ApplicationFrameWindow") { // Store apps: the real owner is the inner window
        uint frame = pid;
        EnumChildWindows(h, delegate(IntPtr k, IntPtr y) { uint q; GetWindowThreadProcessId(k, out q); if (q != frame) { pid = q; return false; } return true; }, IntPtr.Zero);
      }
      if (!map.ContainsKey(pid)) map[pid] = new List<IntPtr>();
      map[pid].Add(h); return true;
    }, IntPtr.Zero);
    return map;
  }
  static Dictionary<string, App> Apps() {
    var apps = new Dictionary<string, App>(StringComparer.OrdinalIgnoreCase);
    var wins = Windows(); int mine = Process.GetCurrentProcess().SessionId;
    int len = 1 << 20, need; IntPtr buf = Marshal.AllocHGlobal(len);
    try {
      while (NtQuerySystemInformation(5, buf, len, out need) != 0) {
        if (len > (1 << 26)) throw new Exception("process list failed");
        Marshal.FreeHGlobal(buf); buf = IntPtr.Zero; len = Math.Max(len * 2, need + 65536); buf = Marshal.AllocHGlobal(len);
      }
      for (long at = buf.ToInt64(); ; ) { // SYSTEM_PROCESS_INFORMATION, 64-bit layout
        IntPtr p = new IntPtr(at);
        int next = Marshal.ReadInt32(p, 0), n = Marshal.ReadInt16(p, 56) / 2, pid = (int)Marshal.ReadInt64(p, 80);
        if (n > 0 && Marshal.ReadInt32(p, 100) == mine) {
          string exe = Marshal.PtrToStringUni(Marshal.ReadIntPtr(p, 64), n);
          if (!Hidden.Contains(exe)) {
            App a; if (!apps.TryGetValue(exe, out a)) apps[exe] = a = new App { Exe = exe };
            a.Ram += Marshal.ReadInt64(p, 8); a.Pids.Add(pid);
            if (wins.ContainsKey((uint)pid)) a.Wins.AddRange(wins[(uint)pid]);
          }
        }
        if (next == 0) break; at += next;
      }
    } finally { if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf); }
    return apps;
  }
  static readonly Dictionary<string, string[]> Known = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
  // Name and full path of an app; read from its file once.
  static string[] About(App a) {
    string[] k; if (Known.TryGetValue(a.Exe, out k)) return k;
    string name = "", file = "";
    foreach (int pid in a.Pids) {
      try { using (Process p = Process.GetProcessById(pid)) { file = p.MainModule.FileName; name = (p.MainModule.FileVersionInfo.FileDescription ?? "").Trim(); } } catch { }
      if (file != "") break;
    }
    if (name == "" || name.Length > 40) name = a.Exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? a.Exe.Substring(0, a.Exe.Length - 4) : a.Exe;
    return Known[a.Exe] = new[] { name.Replace('\t', ' '), file };
  }
  // One line per app: exe, name, bytes of RAM, number of open windows, full path (tab separated)
  static string Top(int count) {
    var list = new List<App>(Apps().Values);
    list.Sort(delegate(App x, App y) { return y.Ram.CompareTo(x.Ram); });
    StringBuilder b = new StringBuilder();
    foreach (var a in list.Take(count)) { var k = About(a); b.Append(a.Exe).Append('\t').Append(k[0]).Append('\t').Append(a.Ram).Append('\t').Append(a.Wins.Count).Append('\t').Append(k[1]).Append('\n'); }
    return b.ToString();
  }
  // Same as pressing X on each window, so the app can still ask to save.
  static void Close(string exe) {
    App a;
    if (!Apps().TryGetValue(exe, out a) || a.Wins.Count == 0) throw new Exception("no open window");
    foreach (IntPtr h in a.Wins) if (!PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero)) throw new Exception("window refused");
  }
  // ----- volume of the default speaker -----
  [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMEnum { }
  [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IEnum { int Skip(); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice d); }
  [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.Interface)] out IVolume v); }
  [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IVolume { int S1(); int S2(); int S3(); int S4(); int SetMasterVolumeLevelScalar(float v, ref Guid c); int S5(); int GetMasterVolumeLevelScalar(out float v); int S6(); int S7(); int S8(); int S9();
    [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool on, ref Guid c); int GetMute([MarshalAs(UnmanagedType.Bool)] out bool on); }
  // set: -1 only reads, -2 switches mute, 0 to 100 sets. Returns "percent muted", or "-1 0" without a speaker.
  static string Volume(int set) {
    IEnum e = (IEnum)new MMEnum(); IDevice d = null; IVolume v = null;
    try {
      if (e.GetDefaultAudioEndpoint(0, 1, out d) != 0) return "-1 0";
      Guid iid = typeof(IVolume).GUID, none = Guid.Empty; float f; bool m;
      if (d.Activate(ref iid, 23, IntPtr.Zero, out v) != 0) return "-1 0";
      v.GetMute(out m);
      if (set == -2) v.SetMute(!m, ref none);
      if (set >= 0) { v.SetMasterVolumeLevelScalar(Math.Min(set, 100) / 100f, ref none); if (m && set > 0) v.SetMute(false, ref none); }
      v.GetMasterVolumeLevelScalar(out f); v.GetMute(out m);
      return (int)Math.Round(f * 100) + " " + (m ? 1 : 0);
    } finally { if (v != null) Marshal.ReleaseComObject(v); if (d != null) Marshal.ReleaseComObject(d); Marshal.ReleaseComObject(e); }
  }
  static string Battery() {
    POWER p; if (!GetSystemPowerStatus(out p) || p.Pct > 100) return "0 -1";
    return p.AC + " " + p.Pct;
  }

  static void Keys(params byte[] vks) {
    foreach (byte k in vks) keybd_event(k, 0, 1, UIntPtr.Zero);
    for (int i = vks.Length - 1; i >= 0; i--) keybd_event(vks[i], 0, 3, UIntPtr.Zero);
  }
  [DllImport("user32.dll")] static extern void mouse_event(uint flags, int x, int y, int data, UIntPtr extra);
  static void Mouse(int dx, int dy, int wheel, string click) {
    if (dx != 0 || dy != 0) mouse_event(1, dx, dy, 0, UIntPtr.Zero);
    if (wheel != 0) mouse_event(0x800, 0, 0, wheel, UIntPtr.Zero);
    if (click == "left") mouse_event(2 | 4, 0, 0, 0, UIntPtr.Zero);
    if (click == "right") mouse_event(8 | 16, 0, 0, 0, UIntPtr.Zero);
  }
  static void Icon(string target, string file) {
    IntPtr h = ShellIcon.Get(target, 160);
    try {
      using (Bitmap src = Image.FromHbitmap(h)) {
        Rectangle r = new Rectangle(0, 0, src.Width, src.Height);
        BitmapData d = src.LockBits(r, ImageLockMode.ReadOnly, src.PixelFormat);
        try {
          // Same pixels, read with their (premultiplied) alpha channel.
          using (Bitmap a = new Bitmap(d.Width, d.Height, d.Stride, PixelFormat.Format32bppPArgb, d.Scan0))
          using (Bitmap o = new Bitmap(d.Width, d.Height, PixelFormat.Format32bppArgb))
          using (Graphics g = Graphics.FromImage(o)) { g.DrawImage(a, r); o.Save(file, ImageFormat.Png); }
        } finally { src.UnlockBits(d); }
      }
    } finally { ShellIcon.DeleteObject(h); }
  }
}
