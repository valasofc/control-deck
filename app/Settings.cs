// The Control Deck window: connect, choose apps, look, general.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.IO.Path;
using WF = System.Windows.Forms;

// One button on the iPad, as stored in buttons.json. Unknown fields are kept.
public class Item {
  public Dictionary<string, object> D;
  public string Get(string k) { object v; return D.TryGetValue(k, out v) && v != null ? v.ToString() : ""; }
  public string Name { get { return Get("name"); } set { D["name"] = value; } }
  public string Target { get { return (Get("type") == "app" ? "shell:AppsFolder\\" : "") + Get("open"); } }
  // What a group opens.
  public List<Item> Steps { get { object v; var l = D.TryGetValue("steps", out v) ? v as System.Collections.IEnumerable : null; return l == null ? new List<Item>() : l.OfType<Dictionary<string, object>>().Select(d => new Item { D = d }).ToList(); } }
  public bool Same(Item o) { return Get("type") == o.Get("type") && Get("open") == o.Get("open"); }
  public static Item New(string name, string type, string open) { return new Item { D = new Dictionary<string, object> { { "name", name }, { "type", type }, { "open", open } } }; }
}

public class Installed : INotifyPropertyChanged {
  public string Name { get; set; } public string Id; public Item Own; // Own: a site, folder or file of the panel, offered for a group
  public Item AsItem() { return Own ?? Item.New(Name, "app", Id); }
  ImageSource icon; bool on; string head = "";
  // Title above the first app of each group.
  public string Head { get { return head; } set { if (head == value) return; head = value; Tell("Head"); Tell("HeadShown"); Tell("HeadColor"); } }
  public Visibility HeadShown { get { return head == "" ? Visibility.Collapsed : Visibility.Visible; } }
  public string HeadColor { get { return on ? SettingsWindow.Accent : "#9AA6B1"; } }
  public ImageSource Icon { get { return icon; } set { icon = value; Tell("Icon"); } }
  public bool On { get { return on; } set { if (on == value) return; on = value; Tell("Mark"); Tell("MarkColor"); } }
  public string Mark { get { return on ? "\uE73E" : "\uE710"; } }
  public string MarkColor { get { return on ? SettingsWindow.Accent : "#6F7C88"; } }
  public event PropertyChangedEventHandler PropertyChanged;
  void Tell(string p) { if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs(p)); }
}

// Web browsers registered in Windows: short name and program file.
public static class Browsers {
  static List<KeyValuePair<string, string>> found;
  public static List<KeyValuePair<string, string>> All() {
    if (found != null) return found;
    var l = new List<KeyValuePair<string, string>>();
    foreach (var root in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine }) try {
      using (var k = root.OpenSubKey(@"Software\Clients\StartMenuInternet")) {
        if (k == null) continue;
        foreach (var n in k.GetSubKeyNames()) using (var b = k.OpenSubKey(n)) using (var c = k.OpenSubKey(n + @"\shell\open\command")) {
          var m = Regex.Match(c == null ? "" : c.GetValue("") as string ?? "", "^\\s*(?:\"([^\"]+\\.exe)\"|(.+?\\.exe))", RegexOptions.IgnoreCase);
          string exe = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value, name = b.GetValue("") as string ?? n;
          if (exe == "" || !File.Exists(exe) || Path.GetFileName(exe).ToLower() == "iexplore.exe" || l.Any(x => x.Value.Equals(exe, StringComparison.OrdinalIgnoreCase))) continue;
          l.Add(new KeyValuePair<string, string>(Regex.Replace(name, "^(Google|Mozilla|Microsoft) ", ""), exe));
        }
      }
    } catch { }
    return found = l.OrderBy(x => x.Key).ToList();
  }
}

// Which apps Windows can run as administrator: those with the "runas" command in their own menu.
public static class Admin {
  [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IItem { [return: MarshalAs(UnmanagedType.Interface)] object BindToHandler(IntPtr bc, [In] ref Guid bhid, [In] ref Guid iid); }
  [ComImport, Guid("000214e4-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IMenu {
    [PreserveSig] int QueryContextMenu(IntPtr menu, uint index, uint first, uint last, uint flags);
    [PreserveSig] int InvokeCommand(IntPtr info);
    [PreserveSig] int GetCommandString(IntPtr id, uint type, IntPtr zero, [MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, uint max);
  }
  [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
  static extern void SHCreateItemFromParsingName(string path, IntPtr bc, [In] ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IItem item);
  [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
  [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr h);
  [DllImport("user32.dll")] static extern int GetMenuItemCount(IntPtr h);
  [DllImport("user32.dll")] static extern int GetMenuItemID(IntPtr h, int at);
  static readonly Dictionary<string, bool> known = new Dictionary<string, bool>();
  public static bool Known(string target, out bool can) { lock (known) return known.TryGetValue(target, out can); }
  public static bool Can(string target) {
    bool can; if (Known(target, out can)) return can;
    var t = new Thread(delegate() { can = Ask(target); }); t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start(); t.Join(5000);
    lock (known) known[target] = can; return can;
  }
  static bool Ask(string target) {
    IntPtr h = CreatePopupMenu();
    try {
      Guid item = typeof(IItem).GUID, menu = typeof(IMenu).GUID, ui = new Guid("3981e225-f559-11d3-8e3a-00c04f6837d5"); IItem i;
      SHCreateItemFromParsingName(target, IntPtr.Zero, ref item, out i); var m = (IMenu)i.BindToHandler(IntPtr.Zero, ref ui, ref menu);
      if (m.QueryContextMenu(h, 0, 1, 0x7FFF, 0) < 0) return false;
      for (int n = 0; n < GetMenuItemCount(h); n++) {
        int id = GetMenuItemID(h, n); if (id < 1) continue;
        var s = new StringBuilder(260); if (m.GetCommandString((IntPtr)(id - 1), 4, IntPtr.Zero, s, 260) == 0 && s.ToString().Equals("runas", StringComparison.OrdinalIgnoreCase)) return true;
      }
    } catch { } finally { DestroyMenu(h); }
    return false;
  }
}

public static class AppList {
  // How many the panel shows. More may be saved; those wait for a larger size.
  public static int Max { get { int n = Files.Get<int>("count", 12); return n == 16 || n == 20 ? n : 12; } }
  public static List<Item> Load() {
    if (!File.Exists(Files.Buttons)) return new List<Item>();
    return Files.Js.Deserialize<List<Dictionary<string, object>>>(File.ReadAllText(Files.Buttons)).Select(d => new Item { D = d }).ToList();
  }
  public static void Save(List<Item> l) {
    Files.Write(Files.Buttons, "[\n" + string.Join(",\n", l.Select(i => "  " + Files.Js.Serialize(i.D))) + "\n]\n");
  }
  public static string Unique(List<Item> l, string name, Item self) { // the iPad opens apps by name
    name = name.Trim(); if (name == "") name = "App"; if (name.Length > 24) name = name.Substring(0, 24).Trim();
    string n = name; for (int i = 2; l.Any(x => x != self && x.Name == n); i++) n = name + " " + i;
    return n;
  }
  // Everything in the Start menu's app list.
  public static List<Installed> All() {
    var l = new List<Installed>(); dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
    foreach (dynamic i in shell.NameSpace("shell:AppsFolder").Items()) {
      string name = i.Name, id = i.Path;
      if (string.IsNullOrEmpty(name) || Regex.IsMatch(name, "uninstall|readme|release notes", RegexOptions.IgnoreCase) || Regex.IsMatch(id, @"^https?://|\.(txt|url|chm|html?|pdf|rtf)$", RegexOptions.IgnoreCase)) continue;
      l.Add(new Installed { Name = name, Id = id });
    }
    return l.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
  }
  // A new PC starts with well-known apps it already has.
  public static void FirstChoice() {
    var l = new List<Item>();
    try {
      var all = All();
      foreach (var want in new[] { "Google Chrome", "Microsoft Edge", "Firefox", "Telegram", "Telegram Desktop", "WhatsApp", "Spotify", "Discord", "Steam", "Visual Studio Code", "Word", "Excel", "Adobe Photoshop", "Microsoft Store", "Photos", "Calculator", "Settings" }) {
        var a = all.FirstOrDefault(x => x.Name == want || (want.StartsWith("Adobe") && x.Name.StartsWith(want)));
        if (a != null && l.Count < 11) l.Add(Item.New(Unique(l, a.Name.Replace("Google ", ""), null), "app", a.Id));
      }
    } catch (Exception e) { Files.Log("first choice: " + e.Message); }
    l.Add(Item.New("Downloads", "folder", "shell:Downloads"));
    Save(l);
  }
}

public static class Icons {
  [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int n, out BITMAP b);
  [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int Type, W, H, Stride; public short Planes, Bits; public IntPtr Data; }
  public static ImageSource Shell(string target, int px) {
    try {
      IntPtr h = ShellIcon.Get(target, px);
      try {
        BITMAP b; GetObject(h, Marshal.SizeOf(typeof(BITMAP)), out b);
        if (b.Bits != 32 || b.Data == IntPtr.Zero) { var p = Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, null); p.Freeze(); return p; }
        var s = BitmapSource.Create(b.W, b.H, 96, 96, PixelFormats.Pbgra32, null, b.Data, b.Stride * b.H, b.Stride); // rows are stored bottom-up
        var t = new TransformedBitmap(s, new ScaleTransform(1, -1)); var c = new CachedBitmap(t, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); c.Freeze(); return c;
      } finally { ShellIcon.DeleteObject(h); }
    } catch { return null; }
  }
  public static ImageSource Picture(string file) {
    try {
      if (file.EndsWith(".svg")) return Svg(File.ReadAllText(file));
      var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(file); b.EndInit(); b.Freeze(); return b;
    } catch { return null; }
  }
  // Only what our own small svg icons use: rect and path with a fill, in a 64 x 64 box.
  static ImageSource Svg(string s) {
    var g = new DrawingGroup(); g.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 64, 64))));
    foreach (Match m in Regex.Matches(s, "<(rect|path)([^>]*)>")) {
      var a = Regex.Matches(m.Groups[2].Value, "([a-z]+)=\"([^\"]*)\"").Cast<Match>().ToDictionary(x => x.Groups[1].Value, x => x.Groups[2].Value);
      Func<string, double> n = k => double.Parse(a[k], System.Globalization.CultureInfo.InvariantCulture);
      Geometry geo = m.Groups[1].Value == "rect" ? new RectangleGeometry(new Rect(n("x"), n("y"), n("width"), n("height")), n("rx"), n("rx")) : Geometry.Parse(a["d"]);
      g.Children.Add(new GeometryDrawing((Brush)new BrushConverter().ConvertFromString(a["fill"]), null, geo));
    }
    var i = new DrawingImage(g); i.Freeze(); return i;
  }
  // Crops the empty edge, rounds square corners, scales once with a good filter, and finds the main colour ("r,g,b" or "").
  public static ImageSource Finish(ImageSource src, int px, out string tint) {
    tint = ""; if (src == null) return null;
    try {
      const int N = 192; var full = Paint(src, new Rect(0, 0, N, N), N, 0); // a wide or tall picture keeps its shape
      var d = new byte[N * N * 4]; full.CopyPixels(d, N * 4, 0);
      int x0 = N, y0 = N, x1 = -1, y1 = -1; double r = 0, g = 0, b = 0, w = 0;
      for (int i = 0; i < d.Length; i += 4) {
        int a = d[i + 3]; if (a <= 40) continue;
        int x = i / 4 % N, y = i / 4 / N; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
        double mx = Math.Max(d[i], Math.Max(d[i + 1], d[i + 2])); if (a < 128 || mx < 50) continue;
        double s = (mx - Math.Min(d[i], Math.Min(d[i + 1], d[i + 2]))) / mx; s *= s; r += d[i + 2] * s; g += d[i + 1] * s; b += d[i] * s; w += s;
      }
      if (x1 < 0) return src;
      if (w > N * N / 48.0) tint = (int)(r / w) + "," + (int)(g / w) + "," + (int)(b / w);
      int cw = x1 - x0 + 1, ch = y1 - y0 + 1, big = Math.Max(cw, ch), m = (int)(big * 0.065);
      Func<int, int, bool> solid = (x, y) => d[(y * N + x) * 4 + 3] > 200;
      bool square = cw > big * 0.9 && ch > big * 0.9 && solid(x0 + m, y0 + m) && solid(x1 - m, y0 + m) && solid(x0 + m, y1 - m) && solid(x1 - m, y1 - m);
      double k = (double)px / big; // the whole picture is drawn larger and shifted, so only the crop is seen
      return Paint(src, new Rect((px - cw * k) / 2 - x0 * k, (px - ch * k) / 2 - y0 * k, N * k, N * k), px, square ? px * 0.22 : 0);
    } catch { return src; }
  }
  static RenderTargetBitmap Paint(ImageSource src, Rect box, int px, double round) {
    double f = Math.Min(box.Width / src.Width, box.Height / src.Height), w = src.Width * f, h = src.Height * f;
    var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
    using (var c = v.RenderOpen()) {
      if (round > 0) c.PushClip(new RectangleGeometry(new Rect(0, 0, px, px), round, round));
      c.DrawImage(src, new Rect(box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h));
    }
    return Drawn(v, px);
  }
  static RenderTargetBitmap Drawn(Visual v, int px) { var o = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32); o.Render(v); o.Freeze(); return o; }
  public static ImageSource For(Item i) {
    string own = i.Get("icon");
    if (own != "") return Picture(Path.Combine(own.StartsWith("icons/") ? Files.Data : Path.Combine(Files.Home, "public"), own.Replace('/', '\\')));
    if (i.Get("type") == "group") return Mix(i.Steps);
    return i.Get("type") == "url" ? null : Shell(i.Target, 256);
  }
  static ImageSource Mix(List<Item> steps) {
    string tint; var pics = steps.Take(4).Select(s => Finish(For(s), 88, out tint)).Where(p => p != null).ToList(); if (pics.Count == 0) return null;
    var v = new DrawingVisual(); using (var c = v.RenderOpen()) for (int n = 0; n < pics.Count; n++) c.DrawImage(pics[n], new Rect(n % 2 * 104, pics.Count == 2 ? 52 : n / 2 * 104, 88, 88));
    return Drawn(v, 192);
  }
  // Stores a picture where the server can hand it to the iPad; returns the value for "icon".
  public static string Keep(byte[] data) {
    var dec = BitmapDecoder.Create(new MemoryStream(data), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
    BitmapSource f = dec.Frames.OrderByDescending(x => x.PixelWidth).First(); int big = Math.Max(f.PixelWidth, f.PixelHeight);
    if (big < 32) throw new Exception("The picture is too small.");
    f = Tidy(big > 640 ? new TransformedBitmap(f, new ScaleTransform(640.0 / big, 640.0 / big)) : f); big = f.PixelWidth;
    if (big > 160) f = new TransformedBitmap(f, new ScaleTransform(160.0 / big, 160.0 / big));
    var o = new MemoryStream(); var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(f)); enc.Save(o);
    byte[] png = o.ToArray(); string name;
    using (var h = SHA1.Create()) name = BitConverter.ToString(h.ComputeHash(png)).Replace("-", "").ToLowerInvariant() + ".png";
    File.WriteAllBytes(Path.Combine(Files.Data, "icons", name), png);
    return "icons/" + name;
  }
  // Makes a picture fit for a button: the empty edge goes, it becomes square without being stretched, and a see-through one becomes solid.
  static BitmapSource Tidy(BitmapSource src) {
    var c = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0); int w = c.PixelWidth, h = c.PixelHeight, x0 = w, y0 = h, x1 = -1, y1 = -1, top = 0;
    var d = new byte[w * h * 4]; c.CopyPixels(d, w * 4, 0);
    for (int i = 3; i < d.Length; i += 4) {
      if (d[i] < 16) continue;
      int x = i / 4 % w, y = i / 4 / w; top = Math.Max(top, d[i]); x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
    }
    if (x1 < 0) throw new Exception("The picture is empty.");
    if (top < 250) for (int i = 3; i < d.Length; i += 4) d[i] = (byte)Math.Min(255, d[i] * 255 / top);
    int cw = x1 - x0 + 1, ch = y1 - y0 + 1, n = Math.Max(cw, ch); var o = new byte[n * n * 4];
    for (int y = 0; y < ch; y++) Buffer.BlockCopy(d, ((y0 + y) * w + x0) * 4, o, ((y + (n - ch) / 2) * n + (n - cw) / 2) * 4, cw * 4);
    return BitmapSource.Create(n, n, 96, 96, PixelFormats.Bgra32, null, o, n * 4);
  }
  // The website's own icon, asked from the website itself.
  public static async Task<string> Website(string url) {
    using (var c = new HttpClient { Timeout = TimeSpan.FromSeconds(8), MaxResponseContentBufferSize = 3000000 }) {
      c.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0");
      var u = new Uri(url); var tries = new List<Uri>();
      try {
        string html = await c.GetStringAsync(u);
        foreach (var rel in new[] { "apple-touch-icon", "icon" })
          foreach (Match m in Regex.Matches(html, "<link\\b[^>]*>", RegexOptions.IgnoreCase)) {
            if (!Regex.IsMatch(m.Value, "rel=[\"'][^\"']*" + rel, RegexOptions.IgnoreCase)) continue;
            var h = Regex.Match(m.Value, "href=[\"']([^\"']+)", RegexOptions.IgnoreCase); Uri full;
            if (h.Success && Uri.TryCreate(u, System.Net.WebUtility.HtmlDecode(h.Groups[1].Value), out full) && full.Scheme.StartsWith("http")) tries.Add(full);
          }
      } catch { }
      tries.Add(new Uri(u, "/apple-touch-icon.png")); tries.Add(new Uri(u, "/favicon.ico"));
      foreach (var t in tries.Distinct().Take(6)) try { return Keep(await c.GetByteArrayAsync(t)); } catch { }
      return null;
    }
  }
}

public class SettingsWindow {
  public readonly Window Win;
  readonly UniformGrid grid; readonly DispatcherTimer timer, toastTimer; readonly UIElement[] pages; readonly RadioButton[] navs;
  static List<Installed> all; List<Item> items = new List<Item>(); string picked; DateTime seen; bool loading, asking, on;
  // Name, three background colours, accent. index.html has the same list, in the same order.
  static readonly string[][] Themes = {
    new[] { "Ocean", "#24384a", "#17202b", "#1b1a26", "#f2b04e" },
    new[] { "Midnight", "#0f1218", "#07090c", "#0d0f14", "#5fc9e8" },
    new[] { "Forest", "#1f3d36", "#13211f", "#1a1f18", "#a5d46a" },
    new[] { "Plum", "#43294a", "#201828", "#2b1722", "#f58ea8" },
    new[] { "Sunset", "#5a3029", "#2a1820", "#1f1628", "#ff9d5c" },
    new[] { "Ruby", "#4d1c28", "#211117", "#171017", "#ff7b86" },
    new[] { "Indigo", "#2b3066", "#171b38", "#1c1633", "#a3b4ff" },
    new[] { "Lagoon", "#0f4a52", "#0d252b", "#10202c", "#4fe0cf" },
    new[] { "Coffee", "#4a3526", "#231b15", "#1a1512", "#e6b98a" },
    new[] { "Graphite", "#3b3e43", "#1f2124", "#17181a", "#e4e7ea" },
    new[] { "Royal", "#17296a", "#0d1536", "#151128", "#ffd45e" },
    new[] { "Aurora", "#12443e", "#1a2140", "#36204a", "#86f0ad" } };
  T Get<T>(string n) where T : class { return (T)Win.FindName(n); }
  Button B(string n) { return Get<Button>(n); } TextBlock T_(string n) { return Get<TextBlock>(n); } TextBox X(string n) { return Get<TextBox>(n); } CheckBox C(string n) { return Get<CheckBox>(n); }
  public static string Accent = "#F2B04E"; // the accent of the chosen theme
  static int ThemeNow() { int k = Files.Get<int>("theme", 0); return k < 0 || k >= Themes.Length ? 0 : k; }
  public static string[] Theme() { var t = Themes[ThemeNow()]; Accent = t[4]; return t; }
  public static readonly FontFamily Signs = new FontFamily("Segoe MDL2 Assets"); // the symbols that come with Windows
  public static Brush Color(string c) { return (Brush)new BrushConverter().ConvertFromString(c); }
  static void Show(UIElement e, bool yes) { e.Visibility = yes ? Visibility.Visible : Visibility.Collapsed; }

  public SettingsWindow() {
    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Settings.xaml")) Win = (Window)XamlReader.Load(s);
    grid = Get<UniformGrid>("grid");
    var logo = Icons.Picture(Path.Combine(Files.Home, "public", "icon.png")); Get<Image>("logo").Source = logo; Win.Icon = logo as BitmapSource;
    pages = new[] { "p0", "p1", "p2", "p3", "p4" }.Select(n => Get<UIElement>(n)).ToArray(); navs = new[] { "n0", "n1", "n2", "n3", "n4" }.Select(n => Get<RadioButton>(n)).ToArray();
    for (int i = 0; i < 5; i++) { int k = i; navs[i].Checked += delegate { for (int j = 0; j < 5; j++) Show(pages[j], j == k); if (k == 1) LoadList(); }; }
    B("min").Click += delegate { Win.WindowState = WindowState.Minimized; }; B("close").Click += delegate { Win.Close(); };
    B("power").Click += delegate { B("power").IsEnabled = false; Panel.Switch(!on, false); };
    toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; toastTimer.Tick += delegate { toastTimer.Stop(); Show(Get<UIElement>("toast"), false); };
    Connect(); Apps(); Look(); General();
    navs[0].IsChecked = true;
    timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; timer.Tick += delegate { Refresh(); }; timer.Start();
    Win.Closed += delegate { timer.Stop(); toastTimer.Stop(); };
    Refresh(); Firewall();
  }
  public void Bring() { Win.Show(); if (Win.WindowState == WindowState.Minimized) Win.WindowState = WindowState.Normal; Win.Topmost = true; Win.Activate(); Win.Topmost = false; }
  void Toast(string s) { T_("toastT").Text = s; Show(Get<UIElement>("toast"), true); toastTimer.Stop(); toastTimer.Start(); }

  // ----- status, every 2 seconds -----
  async void Refresh() {
    if (Win.WindowState == WindowState.Minimized) return;
    on = Panel.On(); Follow();
    Get<Ellipse>("dot").Fill = Color(on ? "#6FD39A" : "#D9694F"); T_("state").Text = on ? "Panel is on" : "Panel is off";
    var p = B("power"); p.Content = on ? "Turn off" : "Turn on"; p.IsEnabled = true;
    var a = Panel.Addresses(); T_("address").Text = a.Count > 0 ? a[0] + ":" + Panel.Port : "Not on a network"; B("copy").IsEnabled = a.Count > 0; Code(a.Count > 0 ? "http://" + a[0] + ":" + Panel.Port : "");
    T_("other").Text = "or  " + string.Join("   ", a.Skip(1).Select(x => x + ":" + Panel.Port)); Show(T_("other"), a.Count > 1);
    string pin = Files.Pin(); T_("pin").Text = pin == "" ? "…" : pin;
    T_("pinNote").Text = pin != "" && (pin.Length < 6 || pin.Distinct().Count() == 1) ? "Easy to guess for others on your Wi-Fi. 6 or more digits is safer." : "Changing it signs out every device.";
    if (File.Exists(Files.Buttons) && File.GetLastWriteTimeUtc(Files.Buttons) != seen && !Win.IsMouseCaptureWithin) Draw(); // moved on the iPad
    if (!on || asking) { if (!on) T_("devices").Text = "No device"; return; }
    asking = true;
    try {
      var l = Files.Js.Deserialize<List<Dictionary<string, object>>>(await Api.Call(HttpMethod.Get, "/api/devices", null)).Where(d => Convert.ToInt32(d["secs"]) < 30).ToList();
      T_("devices").Text = l.Count == 0 ? "No device yet" : string.Join("\n", l.Select(d => d["kind"] + "   " + d["ip"]));
    } catch { T_("devices").Text = "No device yet"; }
    asking = false;
  }

  // ----- connect -----
  string coded = "";
  void Code(string url) {
    if (url == coded) return; coded = url; var m = url == "" ? null : Qr.Make(url); Show(Get<UIElement>("qrBox"), m != null); if (m == null) return;
    var t = Theme(); int n = m.Length, mid = n / 2; Brush ink = Color(t[2]), eye = Color(t[1]);
    Func<int, int, bool> dot = delegate(int r, int c) {
      if (r < 0 || c < 0 || r >= n || c >= n || !m[r][c]) return false;
      bool corner = (r < 7 && (c < 7 || c >= n - 7)) || (r >= n - 7 && c < 7), mark = Math.Abs(r - mid) < 3 && Math.Abs(c - mid) < 3; return !corner && !mark;
    };
    // Neighbours run together; only the free corners are round.
    var dots = new StreamGeometry { FillRule = FillRule.Nonzero };
    using (var p = dots.Open()) for (int r = 0; r < n; r++) for (int c = 0; c < n; c++) if (dot(r, c)) {
      bool u = dot(r - 1, c), d = dot(r + 1, c), l = dot(r, c - 1), k = dot(r, c + 1); double z = 0.46, tl = u || l ? 0 : z, tr = u || k ? 0 : z, br = d || k ? 0 : z, bl = d || l ? 0 : z, e = 0.02;
      Action<double, double, double> turn = delegate(double x, double y, double q) { if (q > 0) p.ArcTo(new Point(x, y), new Size(q, q), 0, false, SweepDirection.Clockwise, true, false); else p.LineTo(new Point(x, y), true, false); };
      double x0 = c - (l ? e : 0), x1 = c + 1 + (k ? e : 0), y0 = r - (u ? e : 0), y1 = r + 1 + (d ? e : 0);
      p.BeginFigure(new Point(x0 + tl, y0), true, true); p.LineTo(new Point(x1 - tr, y0), true, false); turn(x1, y0 + tr, tr); p.LineTo(new Point(x1, y1 - br), true, false); turn(x1 - br, y1, br);
      p.LineTo(new Point(x0 + bl, y1), true, false); turn(x0, y1 - bl, bl); p.LineTo(new Point(x0, y0 + tl), true, false); turn(x0 + tl, y0, tl);
    }
    var g = new DrawingGroup();
    using (var c = g.Open()) {
      c.DrawRectangle(Brushes.White, null, new Rect(-3, -3, n + 6, n + 6)); c.DrawGeometry(ink, null, dots);
      foreach (var o in new[] { new Point(0, 0), new Point(n - 7, 0), new Point(0, n - 7) }) {
        c.DrawRoundedRectangle(null, new Pen(eye, 1), new Rect(o.X + 0.5, o.Y + 0.5, 6, 6), 1.7, 1.7); c.DrawRoundedRectangle(eye, null, new Rect(o.X + 2, o.Y + 2, 3, 3), 0.9, 0.9);
      }
      for (int i = 0; i < 9; i++) c.DrawRoundedRectangle(i == 4 ? Color(t[4]) : eye, null, new Rect(mid - 1.5 + i % 3 * 1.4, mid - 1.5 + i / 3 * 1.4, 1.2, 1.2), 0.3, 0.3);
    }
    Get<Image>("qr").Source = new DrawingImage(g);
  }
  void Connect() {
    B("copy").Click += delegate { try { Clipboard.SetText("http://" + T_("address").Text); Toast("Address copied"); } catch (COMException) { Toast("The clipboard is busy. Try again."); } };
    var box = X("newPin"); var b = B("changePin");
    Action save = delegate {
      if (box.Visibility != Visibility.Visible) { Show(box, true); box.Text = ""; b.Content = "Save"; box.Focus(); return; }
      if (box.Text != "") {
        if (!Regex.IsMatch(box.Text, "^[0-9]{4,8}$")) { Toast("Use 4 to 8 digits"); box.Focus(); return; }
        Files.SetPin(box.Text); Toast("PIN changed. Enter it once on each device."); Refresh();
      }
      Show(box, false); b.Content = "Change PIN";
    };
    b.Click += delegate { save(); };
    box.PreviewTextInput += delegate(object s, TextCompositionEventArgs e) { e.Handled = !Regex.IsMatch(e.Text, "^[0-9]+$"); };
    box.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) save(); if (e.Key == Key.Escape) { box.Text = ""; save(); } };
    B("fwAllow").Click += async delegate {
      B("fwAllow").IsEnabled = false; bool ok = await Task.Run(() => Panel.Allow()); B("fwAllow").IsEnabled = true;
      Toast(ok ? "Allowed. Your devices can connect now." : "Not changed"); Firewall();
    };
  }
  async void Firewall() {
    bool ok = true; try { ok = await Task.Run(() => Panel.Allowed()); } catch (Exception e) { Files.Log("firewall: " + e.Message); }
    Show(Get<UIElement>("fwBox"), !ok);
  }

  // ----- apps -----
  bool Full() {
    if (items.Count < AppList.Max) return false;
    Toast("The panel has room for " + AppList.Max + ". Remove one" + (AppList.Max < 20 ? " or choose a larger size." : " first.")); return true;
  }
  Item Picked { get { return items.FirstOrDefault(i => i.Name == picked); } }
  void Change(Action<List<Item>> f) { items = AppList.Load(); f(items); AppList.Save(items); Draw(); }
  void Add(Item i) {
    if (Full()) return;
    Change(delegate(List<Item> l) { i.Name = AppList.Unique(l, i.Name, null); l.Add(i); }); picked = i.Name; Draw();
  }
  void Move(string name, int to) { Change(delegate(List<Item> l) { var i = l.FirstOrDefault(x => x.Name == name); if (i == null) return; l.Remove(i); l.Insert(Math.Max(0, Math.Min(l.Count, to)), i); }); }
  void Draw() {
    try { items = AppList.Load(); seen = File.GetLastWriteTimeUtc(Files.Buttons); } catch (Exception e) { Toast("buttons.json has a mistake: " + e.Message); return; }
    var g = grid; g.Children.Clear();
    int max = AppList.Max, extra = Math.Max(0, items.Count - max); g.Columns = max == 20 ? 5 : 4; g.Rows = max == 12 ? 3 : 4;
    if (items.FindIndex(i => i.Name == picked) >= max) picked = null;
    for (int n = 0; n < max; n++) g.Children.Add(n < items.Count ? Tile(items[n], n) : Empty());
    T_("appsSub").Text = Math.Min(items.Count, max) + " of " + max + " on the panel. " + (extra > 0 ? extra + " more kept for a larger size." : "Changes appear there within a few seconds.");
    var p = Picked; bool site = p != null && p.Get("type") == "url"; Show(Get<UIElement>("with"), site);
    if (site) ChooseBrowser("browsers", p.Get("browser"), delegate(string exe) { Change(delegate(List<Item> l) { var i = l.FirstOrDefault(x => x.Name == picked); if (i == null) return; if (exe == "") i.D.Remove("browser"); else i.D["browser"] = exe; }); });
    ShowAdmin(p);
    var steps = p == null ? new List<Item>() : p.Steps; Show(Get<UIElement>("opens"), p != null && p.Get("type") == "group"); T_("opensText").Text = "Opens " + string.Join(", ", steps.Select(x => x.Name));
    Show(Get<UIElement>("edit"), p != null); Show(T_("pick"), p == null);
    if (p != null && !X("rename").IsKeyboardFocused) X("rename").Text = p.Name;
    Marks();
  }
  bool showing;
  async void ShowAdmin(Item p) {
    bool may = p != null && (p.Get("type") == "app" || p.Get("type") == "file"), now; var box = C("admin");
    if (may && !Admin.Known(p.Target, out now)) { Show(box, false); await Task.Run(delegate { Admin.Can(p.Target); }); if (picked != p.Name) return; }
    may = may && Admin.Can(p.Target); Show(box, may); if (!may) return;
    showing = true; box.IsChecked = p.Get("admin") == "True"; showing = false;
  }
  // While a group is being made, the list chooses its contents instead of the panel's.
  List<Item> draft; string draftOf; List<Installed> extras = new List<Installed>();
  IEnumerable<Installed> Choices() { return draft == null ? all : extras.Concat(all); }
  List<Item> Chosen() { return draft ?? items.Take(AppList.Max).ToList(); }
  void Marks() {
    if (all == null) return;
    var c = Choices().ToList(); var now = Chosen(); int was = c.Count(a => a.On); bool same = true;
    foreach (var a in c) { bool on = now.Any(i => i.Same(a.AsItem())); if (on != a.On) { a.On = on; same = false; } }
    if (same) return;
    // The app changes sections; keep the rest of the list where it was.
    var sv = Scroller(Get<ListBox>("list")); double at = sv == null ? 0 : sv.VerticalOffset; Filter();
    if (sv != null && at > 0) { Get<ListBox>("list").UpdateLayout(); sv.ScrollToVerticalOffset(Math.Max(0, at + c.Count(a => a.On) - was)); }
  }
  void GroupForm(Item old) {
    if (all == null) return;
    SiteForm(false); draft = old == null ? new List<Item>() : old.Steps; draftOf = old == null ? null : old.Name;
    extras = draft.Concat(items).Where(i => i.Get("type") != "app" && i.Get("type") != "group").GroupBy(i => i.Get("type") + i.Get("open")).Select(g => { string tint; return new Installed { Name = g.First().Name, Id = g.First().Get("open"), Own = g.First(), Icon = Icons.Finish(Icons.For(g.First()), 52, out tint) }; }).ToList();
    X("groupName").Text = old == null ? AppList.Unique(items, "My group", null) : old.Name; B("groupSave").Content = old == null ? "Add" : "Save"; X("search").Text = "";
    GroupKeys(true); Marks(); Filter(); X("groupName").Focus(); X("groupName").SelectAll();
  }
  void GroupKeys(bool open) { Show(Get<UIElement>("groupRow"), open); Show(B("groupSave"), open); Show(Get<UIElement>("addKeys"), !open); }
  void GroupClose() { if (draft == null) return; draft = null; GroupKeys(false); X("search").Text = ""; Marks(); Filter(); }
  void GroupSave() {
    if (draft.Count < 2) { Toast("Choose at least two apps or sites from the list"); return; }
    var steps = draft.Select(s => s.D).ToList(); string name = X("groupName").Text, of = draftOf;
    if (of == null) {
      if (Full()) return;
      var i = Item.New(name, "group", ""); i.D["steps"] = steps; GroupClose(); Add(i); return;
    }
    GroupClose(); Change(delegate(List<Item> l) { var i = l.FirstOrDefault(x => x.Name == of); if (i == null) return; i.D["steps"] = steps; if (name.Trim() != of && name.Trim() != "") picked = i.Name = AppList.Unique(l, name, i); }); 
  }
  static ScrollViewer Scroller(DependencyObject o) {
    for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var c = VisualTreeHelper.GetChild(o, i); var s = c as ScrollViewer ?? Scroller(c); if (s != null) return s; }
    return null;
  }
  string siteBrowser = "";
  void ChooseBrowser(string box, string now, Action<string> set) {
    var w = Get<WrapPanel>(box); w.Children.Clear();
    if (now != "" && !Browsers.All().Any(b => b.Value.Equals(now, StringComparison.OrdinalIgnoreCase))) now = ""; // it was uninstalled
    foreach (var b in new[] { new KeyValuePair<string, string>("Default", "") }.Concat(Browsers.All())) {
      string exe = b.Value; var r = new RadioButton { GroupName = box, Style = (Style)Win.FindResource("Pick"), Content = BrowserIcon(exe), ToolTip = b.Key == "Default" ? "The PC’s default browser" : b.Key, IsChecked = exe.Equals(now, StringComparison.OrdinalIgnoreCase) };
      AutomationProperties.SetName(r, (box == "browsers" ? "Opens in " : "New site in ") + b.Key); r.Checked += delegate { set(exe); }; w.Children.Add(r);
    }
  }
  readonly Dictionary<string, ImageSource> logos = new Dictionary<string, ImageSource>();
  object BrowserIcon(string exe) {
    if (exe == "") return new TextBlock { Text = "\uE774", FontFamily = Signs, FontSize = 16 };
    ImageSource s; string tint; if (!logos.TryGetValue(exe, out s)) logos[exe] = s = Icons.Finish(Icons.Shell(exe, 64), 40, out tint);
    if (s == null) return Path.GetFileNameWithoutExtension(exe).Substring(0, 1).ToUpper();
    var im = new Image { Source = s, Width = 20, Height = 20 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); return im;
  }
  static double Face { get { return AppList.Max == 12 ? 62 : AppList.Max == 16 ? 58 : 50; } }
  UIElement Empty() { return new Border { Width = Face, Height = Face, CornerRadius = new CornerRadius(Face * 0.26), BorderThickness = new Thickness(1.5), BorderBrush = Color("#1CFFFFFF"), VerticalAlignment = VerticalAlignment.Center }; }
  readonly Dictionary<string, Tuple<ImageSource, string>> cache = new Dictionary<string, Tuple<ImageSource, string>>();
  // The same soft glow as on the panel.
  static Brush Glow(string rgb) {
    if (string.IsNullOrEmpty(rgb)) return Color("#13FFFFFF");
    var c = rgb.Split(',').Select(x => byte.Parse(x.Trim())).ToArray();
    return new RadialGradientBrush(System.Windows.Media.Color.FromArgb(77, c[0], c[1], c[2]), System.Windows.Media.Color.FromArgb(20, c[0], c[1], c[2])) { Center = new Point(0.5, 0.45), GradientOrigin = new Point(0.5, 0.45), RadiusX = 0.55, RadiusY = 0.55 };
  }
  UIElement Tile(Item it, int index) {
    string key = it.Target + "|" + it.Get("icon") + string.Concat(it.Steps.Select(x => "|" + x.Target + x.Get("icon"))); Tuple<ImageSource, string> look;
    if (!cache.TryGetValue(key, out look)) { string tint; var pic = Icons.Finish(Icons.For(it), 96, out tint); cache[key] = look = Tuple.Create(pic, it.Get("color") != "" ? it.Get("color") : tint); }
    var src = look.Item1; Brush glow; try { glow = Glow(look.Item2); } catch { glow = Glow(""); }
    var face = new Border { Width = Face, Height = Face, CornerRadius = new CornerRadius(Face * 0.26), Background = glow, BorderThickness = new Thickness(1), BorderBrush = Color("#14FFFFFF") };
    var ring = new Border { Child = face, Width = Face + 8, Height = Face + 8, CornerRadius = new CornerRadius(Face * 0.26 + 4), Padding = new Thickness(2), BorderThickness = new Thickness(2), BorderBrush = it.Name == picked ? Color(SettingsWindow.Accent) : Brushes.Transparent };
    if (src != null) { var im = new Image { Source = src, Margin = new Thickness(Face * 0.18) }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); face.Child = im; }
    else face.Child = new TextBlock { Text = it.Name.Substring(0, 1).ToUpper(), FontSize = 26, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    if (it.Get("admin") == "True") {
      var pic = face.Child; face.Child = null; var both = new Grid(); both.Children.Add(pic); face.Child = both;
      both.Children.Add(new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = Color(Theme()[2]), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -5, -5, 0),
        Child = new TextBlock { Text = "\uEA18", FontFamily = Signs, FontSize = 10, Foreground = Color(Accent), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
    }
    var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
    sp.Children.Add(ring); sp.Children.Add(new TextBlock { Text = it.Name, FontSize = AppList.Max == 20 ? 11 : 12, Margin = new Thickness(0, 3, 0, 0), TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, FlowDirection = NotesWindow.Rtl(it.Name) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight });
    var b = new Button { Content = sp, Background = Brushes.Transparent, Padding = new Thickness(2), HorizontalContentAlignment = HorizontalAlignment.Stretch, AllowDrop = true };
    AutomationProperties.SetName(b, it.Name);
    b.Click += delegate { picked = it.Name; Draw(); };
    Point from = new Point();
    b.PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { from = e.GetPosition(Win); };
    b.PreviewMouseMove += delegate(object s, MouseEventArgs e) {
      if (e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(Win) - from).Length < 8) return;
      b.ReleaseMouseCapture(); b.Opacity = 0.4; picked = it.Name;
      DragDrop.DoDragDrop(b, new DataObject("ControlDeck.App", it.Name), DragDropEffects.Move); Draw();
    };
    b.DragOver += delegate(object s, DragEventArgs e) { bool ok = e.Data.GetDataPresent("ControlDeck.App"); e.Effects = ok ? DragDropEffects.Move : DragDropEffects.None; e.Handled = true; if (ok) ring.BorderBrush = Color(SettingsWindow.Accent); };
    b.DragLeave += delegate { ring.BorderBrush = Brushes.Transparent; };
    b.Drop += delegate(object s, DragEventArgs e) { var name = e.Data.GetData("ControlDeck.App") as string; if (name != null) Move(name, index); };
    return b;
  }
  void Apps() {
    foreach (int size in new[] { 12, 16, 20 }) {
      int n = size; var r = new RadioButton { GroupName = "count", Style = (Style)Win.FindResource("Chip"), Content = n.ToString(), IsChecked = n == AppList.Max };
      AutomationProperties.SetName(r, n + " apps"); r.Checked += delegate { Files.Set("count", n); Draw(); }; Get<StackPanel>("sizes").Children.Add(r);
    }
    B("left").Click += delegate { var p = Picked; if (p != null) Move(p.Name, items.IndexOf(p) - 1); };
    B("right").Click += delegate { var p = Picked; if (p != null && items.IndexOf(p) + 1 < AppList.Max) Move(p.Name, items.IndexOf(p) + 1); };
    OnFlip(C("admin"), delegate { if (showing) return; bool yes = C("admin").IsChecked == true; Change(delegate(List<Item> l) { var i = l.FirstOrDefault(x => x.Name == picked); if (i == null) return; if (yes) i.D["admin"] = true; else i.D.Remove("admin"); }); });
    B("remove").Click += delegate { string n = picked; picked = null; Change(delegate(List<Item> l) { l.RemoveAll(x => x.Name == n); }); Toast(n + " removed from the panel"); };
    Action rename = delegate {
      string t = X("rename").Text.Trim(), old = picked; if (Picked == null || t == "" || t == old) { if (Picked != null) X("rename").Text = old; return; }
      Change(delegate(List<Item> l) { var i = l.FirstOrDefault(x => x.Name == old); if (i != null) picked = i.Name = AppList.Unique(l, t, i); }); X("rename").Text = picked;
    };
    X("rename").LostKeyboardFocus += delegate { rename(); };
    X("rename").KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) rename(); };
    B("iconBtn").Click += delegate {
      var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose a picture", Filter = "Pictures|*.png;*.jpg;*.jpeg;*.ico;*.bmp" };
      string n = picked; if (d.ShowDialog(Win) != true) return;
      try { string icon = Icons.Keep(File.ReadAllBytes(d.FileName)); Change(delegate(List<Item> l) { var i = l.FirstOrDefault(x => x.Name == n); if (i != null) { i.D["icon"] = icon; i.D.Remove("color"); } }); }
      catch (Exception e) { Toast("That picture can’t be used: " + e.Message); }
    };
    X("search").TextChanged += delegate { Show(T_("searchHint"), X("search").Text == ""); Filter(); };
    Get<ListBox>("list").AddHandler(Button.ClickEvent, new RoutedEventHandler(delegate(object s, RoutedEventArgs e) {
      var a = ((FrameworkElement)e.OriginalSource).DataContext as Installed; if (a == null) return;
      if (draft != null) {
        var step = a.AsItem(); if (a.On) draft.RemoveAll(i => i.Same(step)); else if (draft.Count >= 8) { Toast("A group can open 8 things"); return; } else draft.Add(step);
        Marks(); return;
      }
      if (a.On) { Change(delegate(List<Item> l) { l.RemoveAll(i => i.Get("type") == "app" && i.Get("open") == a.Id); }); Toast(a.Name + " removed from the panel"); }
      else Add(Item.New(a.Name, "app", a.Id));
    }));
    B("addGroup").Click += delegate { GroupForm(null); };
    B("groupEdit").Click += delegate { var p = Picked; if (p != null) GroupForm(p); };
    B("groupClose").Click += delegate { GroupClose(); };
    B("groupSave").Click += delegate { GroupSave(); };
    X("groupName").KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) GroupSave(); else if (e.Key == Key.Escape) { GroupClose(); e.Handled = true; } };
    B("addWeb").Click += delegate { SiteForm(true); };
    B("webClose").Click += delegate { SiteForm(false); };
    B("webAdd").Click += delegate { Site(); };
    X("web").KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) Site(); else if (e.Key == Key.Escape) { SiteForm(false); e.Handled = true; } };
    B("addFolder").Click += delegate {
      using (var d = new WF.FolderBrowserDialog { Description = "Folder to open from the panel" }) if (d.ShowDialog() == WF.DialogResult.OK) { string n = Path.GetFileName(d.SelectedPath.TrimEnd('\\')); Add(Item.New(n == "" ? d.SelectedPath : n, "folder", d.SelectedPath)); }
    };
    B("addFile").Click += delegate {
      var d = new Microsoft.Win32.OpenFileDialog { Title = "Program or file to open from the panel", DereferenceLinks = false };
      if (d.ShowDialog(Win) == true) Add(Item.New(Path.GetFileNameWithoutExtension(d.FileName), "file", d.FileName));
    };
    Draw();
  }
  int siteTry; // closed while an icon is being fetched: the site is not added
  void SiteForm(bool open) {
    siteTry++; X("web").Text = "https://"; siteBrowser = ""; B("webAdd").IsEnabled = true;
    foreach (var n in new[] { "webRow", "webWith", "webAdd" }) Show(Get<UIElement>(n), open);
    Show(Get<UIElement>("addKeys"), !open);
    if (!open) return;
    ChooseBrowser("webBrowsers", "", delegate(string exe) { siteBrowser = exe; }); X("web").Focus(); X("web").CaretIndex = 8;
  }
  async void Site() {
    string t = X("web").Text.Trim(); if (!Regex.IsMatch(t, "^https?://", RegexOptions.IgnoreCase)) t = "https://" + t; Uri u;
    if (!Uri.TryCreate(t, UriKind.Absolute, out u) || !u.Host.Contains(".")) { Toast("Write an address like https://example.com"); return; }
    if (Full()) return;
    int mine = siteTry; if (!B("webAdd").IsEnabled) return; B("webAdd").IsEnabled = false; string icon = null; try { icon = await Icons.Website(u.AbsoluteUri); } catch { }
    if (mine != siteTry) return; B("webAdd").IsEnabled = true;
    var parts = u.Host.Split('.').Where(p => p != "www").ToArray(); string name = parts[Math.Max(0, parts.Length - 2)]; name = char.ToUpper(name[0]) + name.Substring(1);
    var i = Item.New(name, "url", u.AbsoluteUri); if (icon != null) i.D["icon"] = icon; if (siteBrowser != "") i.D["browser"] = siteBrowser;
    Add(i); SiteForm(false);
  }
  void Filter() {
    if (all == null) return;
    string q = X("search").Text.Trim(); var now = Chosen(); var l = Choices().Where(a => q == "" || a.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
    var on = l.Where(a => a.On).OrderBy(a => now.FindIndex(i => i.Same(a.AsItem()))).ToList(); var off = l.Where(a => !a.On).ToList(); l = on.Concat(off).ToList();
    foreach (var a in l) a.Head = "";
    if (on.Count > 0) on[0].Head = (draft == null ? "On the panel  ·  " : "Open together  ·  ") + on.Count;
    if (off.Count > 0) off[0].Head = (draft == null ? "Not on the panel  ·  " : "Click to choose  ·  ") + off.Count;
    Get<ListBox>("list").ItemsSource = l; T_("listNote").Text = "No app with that name"; Show(T_("listNote"), l.Count == 0);
  }
  void LoadList() {
    if (loading) return; loading = true;
    if (all != null) Filter();
    var t = new Thread(delegate() {
      try {
        var old = all; var l = AppList.All();
        if (old != null) foreach (var a in l) { var o = old.FirstOrDefault(x => x.Id == a.Id); if (o != null) a.Icon = o.Icon; }
        Win.Dispatcher.Invoke(new Action(delegate { all = l; Draw(); Marks(); Filter(); }));
        foreach (var a in l.OrderByDescending(a => a.On).ToList()) if (a.Icon == null) { string tint; a.Icon = Icons.Finish(Icons.Shell("shell:AppsFolder\\" + a.Id, 96), 52, out tint); }
      } catch (Exception e) { Files.Log("apps: " + e); }
    }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
  }

  // ----- look -----
  static readonly string[] FaceNames = { "Digital", "Minimal", "Analog", "Flip", "Calendar", "Ring", "Roman", "Persian", "Persian dial", "Persian words" };
  static readonly FontFamily Persian = new FontFamily(new Uri(Path.Combine(Files.Home, "public") + "\\"), "./#Vazirmatn, Segoe UI");
  static string FaceKey(string name) { return name.Replace(" ", "").ToLowerInvariant(); }
  void DrawFaces() {
    var box = Get<UniformGrid>("faces"); box.Children.Clear(); string now = Files.Get<string>("face", "digital"); if (!FaceNames.Any(f => FaceKey(f) == now)) now = "digital";
    foreach (var f in FaceNames) {
      string k = FaceKey(f); var r = new RadioButton { GroupName = "face", Style = (Style)Win.FindResource("Swatch"), Content = f, IsChecked = k == now, Background = FaceArt(k), Tag = Brushes.Transparent };
      AutomationProperties.SetName(r, f + " clock"); r.Checked += delegate { Files.Set("face", k); }; box.Children.Add(r);
    }
  }
  // A small drawing of each clock, 120 by 54.
  #pragma warning disable 618 // the newer kind of FormattedText is missing in the first versions of Windows 10
  static Brush FaceArt(string k) {
    var g = new DrawingGroup(); var light = Color("#D9D5CC"); var accent = Color(Accent);
    using (var c = g.Open()) {
      c.DrawRectangle(Brushes.Black, null, new Rect(0, 0, 120, 54));
      Action<string, double, double, double, Brush> text = delegate(string s, double x, double y, double size, Brush b) {
        var t = new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(k.StartsWith("persian") ? Persian : new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Light, FontStretches.Normal), size, b);
        c.DrawText(t, new Point(x - t.Width / 2, y - t.Height / 2 + (k.StartsWith("persian") ? size * 0.1 : 0)));
      };
      if (k == "digital") text("10:09", 60, 26, 30, light);
      else if (k == "minimal") { text("10", 60, 17, 24, light); text("09", 60, 37, 24, accent); }
      else if (k == "analog") {
        for (int i = 0; i < 12; i++) { double a = i * Math.PI / 6; c.DrawLine(new Pen(light, 1), new Point(60 + 20 * Math.Sin(a), 27 - 20 * Math.Cos(a)), new Point(60 + 22 * Math.Sin(a), 27 - 22 * Math.Cos(a))); }
        c.DrawLine(new Pen(light, 2.4), new Point(60, 27), new Point(50, 20)); c.DrawLine(new Pen(accent, 1.6), new Point(60, 27), new Point(74, 17)); c.DrawEllipse(accent, null, new Point(60, 27), 2, 2);
      } else if (k == "flip") {
        for (int i = 0; i < 4; i++) { double x = 16 + i * 21 + (i > 1 ? 5 : 0); c.DrawRoundedRectangle(Color("#25282C"), null, new Rect(x, 13, 19, 28), 3, 3); text("1009".Substring(i, 1), x + 9.5, 26.5, 21, light); c.DrawRectangle(Brushes.Black, null, new Rect(x, 26.5, 19, 1)); }
      } else if (k == "ring") {
        var o = new Point(60, 27); c.DrawEllipse(null, new Pen(Color("#22FFFFFF"), 2.2), o, 22, 22); text("10:09", 60, 26.5, 13, light);
        var arc = new StreamGeometry(); using (var a = arc.Open()) { a.BeginFigure(new Point(60, 5), false, false); a.ArcTo(new Point(60 + 22 * Math.Sin(0.942), 27 - 22 * Math.Cos(0.942)), new Size(22, 22), 0, false, SweepDirection.Clockwise, true, false); }
        c.DrawGeometry(null, new Pen(accent, 2.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, arc);
      } else if (k == "roman" || k == "persiandial") {
        bool fa = k != "roman"; if (fa) for (int i = 0; i < 2; i++) { c.PushTransform(new RotateTransform(i * 45, 60, 27)); c.PushOpacity(0.5); c.DrawRectangle(null, new Pen(accent, 0.7), new Rect(53, 20, 14, 14)); c.Pop(); c.Pop(); }
        else c.DrawEllipse(null, new Pen(Color("#5D666E"), 0.8), new Point(60, 27), 24.5, 24.5);
        foreach (int i in new[] { 0, 3, 6, 9 }) text((fa ? new[] { "۱۲", "۳", "۶", "۹" } : new[] { "XII", "III", "VI", "IX" })[i / 3], 60 + 19 * Math.Sin(i * Math.PI / 6), 27 - 19 * Math.Cos(i * Math.PI / 6), fa ? 11 : 8, light);
        c.DrawLine(new Pen(light, 2), new Point(60, 27), new Point(53, 22.5)); c.DrawLine(new Pen(accent, 1.4), new Point(60, 27), new Point(70, 20)); c.DrawEllipse(accent, null, new Point(60, 27), 1.6, 1.6);
      } else if (k == "persian") text("۱۰:۰۹", 60, 26, 30, light);
      else if (k == "persianwords") { text("ده", 60, 17, 22, light); text("و نه دقیقه", 60, 39, 11, accent); }
      else {
        text("10:09", 33, 26, 19, light);
        for (int i = 0; i < 28; i++) { var p = new Point(67 + i % 7 * 6.5, 16 + i / 7 * 7.5); if (i == 16) c.DrawEllipse(accent, null, p, 2.8, 2.8); else c.DrawEllipse(Color("#77808A"), null, p, 1.1, 1.1); }
      }
    }
    return new DrawingBrush(g) { Stretch = Stretch.UniformToFill };
  }
  // The theme can also be changed on a device, while this window is open.
  int themed; DateTime themeAt; Action<int> paint;
  void Follow() {
    var at = File.GetLastWriteTimeUtc(Files.Config); if (at == themeAt) return; themeAt = at;
    int k = ThemeNow(); if (k == themed) return;
    paint(k); ((RadioButton)Get<UniformGrid>("themes").Children[k]).IsChecked = true;
  }
  void Look() {
    var box = Get<UniformGrid>("themes"); int theme = ThemeNow();
    paint = delegate(int k) { themed = k; themeAt = File.GetLastWriteTimeUtc(Files.Config); Get<Border>("screen").Background = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(Themes[k][1]), (Color)ColorConverter.ConvertFromString(Themes[k][2]), 60);
      Accent = Themes[k][4]; Win.Resources["Accent"] = Color(Accent); Win.Background = Color(Themes[k][2]);
      Get<Border>("root").Background = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(Themes[k][1]), (Color)ColorConverter.ConvertFromString(Themes[k][2]), new Point(0, 0), new Point(0.7, 1));
      Draw(); Filter(); DrawFaces(); if (Program.NotesShown) Program.Notes.Paint(); string was = coded; coded = ""; Code(was); };
    paint(theme);
    for (int i = 0; i < Themes.Length; i++) {
      int k = i; var r = new RadioButton { GroupName = "theme", Style = (Style)Win.FindResource("Swatch"), IsChecked = i == theme, Content = Themes[i][0], Tag = Color(Themes[i][4]) };
      var bg = new LinearGradientBrush { StartPoint = new Point(0.2, 0), EndPoint = new Point(0.8, 1) }; for (int j = 1; j < 4; j++) bg.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(Themes[i][j]), j == 1 ? 0 : j == 2 ? 0.55 : 1));
      r.Background = bg; AutomationProperties.SetName(r, Themes[i][0]); r.Checked += delegate { if (themed == k) return; Files.Set("theme", k); paint(k); }; box.Children.Add(r);
    }
    var tabs = Files.Get<List<string>>("tabs", new List<string> { "apps", "notes", "system", "manage" });
    foreach (var n in new[] { "notes", "system", "claude", "manage" }) {
      var c = C("t_" + n); c.IsChecked = tabs.Contains(n);
      OnFlip(c, delegate { Files.Set("tabs", new[] { "apps" }.Concat(new[] { "notes", "system", "claude", "manage" }.Where(x => C("t_" + x).IsChecked == true)).ToArray()); });
    }
    foreach (var n in new[] { "Left", "Right" }) {
      string v = n.ToLower(); var r = new RadioButton { GroupName = "place", Style = (Style)Win.FindResource("Chip"), Content = n, IsChecked = Files.Get<string>("place", "right") == v };
      r.Checked += delegate { Files.Set("place", v); }; Get<StackPanel>("place").Children.Add(r);
    }
    DrawSide();
    int idle = Files.Get<int>("clock", 5);
    foreach (int m in new[] { 0, 2, 5, 15 }) { int k = m; var r = new RadioButton { GroupName = "clock", Style = (Style)Win.FindResource("Chip"), Content = m == 0 ? "Never" : m + " min", IsChecked = m == idle }; r.Checked += delegate { Files.Set("clock", k); }; Get<StackPanel>("clock").Children.Add(r); }
    Bind("night", true); OnFlip(C("night"), delegate { Get<UIElement>("hours").IsEnabled = C("night").IsChecked == true; }); Get<UIElement>("hours").IsEnabled = C("night").IsChecked == true;
    Hour("from", 23); Hour("to", 7); Dates();
    Choice("datestyle", "standard", new[] { "standard", "Standard", "Monday, 28 December", "year", "With year", "Monday, 28 December 2026", "plain", "No weekday", "28 December 2026", "numbers", "Numbers", "Monday, 28/12/2026" }, null);
    Choice("language", "auto", new[] { "auto", "Automatic", "Each calendar in its own language", "english", "English", "7 Dey 1405, 11:52", "persian", "Persian", "۷ دی ۱۴۰۵، ۱۱:۵۲" }, null);
    Choice("hour12", Files.Flag("hour12", false) ? "12" : "24", new[] { "24", "24 hours", "18:30", "12", "12 hours", "6:30 PM" }, delegate(string v) { return v == "12"; });
    Bind("timer", true); Bind("alerts", true); Bind("clicks", true); Bind("text", false); Bind("touch", false); Bind("files", true); Bind("games", true);
    Action keys = delegate { Show(Get<UIElement>("fileKeys"), C("files").IsChecked == true); C("files").Margin = new Thickness(0, 0, 0, C("files").IsChecked == true ? 0 : 16); }; OnFlip(C("files"), keys); keys();
    B("fileOpen").Click += delegate { Directory.CreateDirectory(Share.Folder); Process.Start("explorer.exe", "\"" + Share.Folder + "\""); };
    B("filePut").Click += delegate { var d = new Microsoft.Win32.OpenFileDialog { Title = "Files to open on the device", Multiselect = true }; if (d.ShowDialog(Win) == true) SendFiles(d.FileNames); };
    // Files can be dropped anywhere on the window.
    Win.AllowDrop = true;
    DragEventHandler over = delegate(object s, DragEventArgs e) { if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return; e.Effects = DragDropEffects.Copy; e.Handled = true; };
    Win.PreviewDragEnter += over; Win.PreviewDragOver += over;
    Win.PreviewDrop += delegate(object s, DragEventArgs e) { var l = e.Data.GetData(DataFormats.FileDrop) as string[]; if (l == null) return; e.Handled = true; SendFiles(l); };
  }
  async void SendFiles(string[] files) {
    if (C("files").IsChecked != true) C("files").IsChecked = true;
    if (files.Length > 0) { Toast("Copying…"); Toast(await Share.Send(files)); }
  }
  // Key, name, what it shows, height in the panel of an iPad held sideways.
  static readonly object[][] Blocks = {
    new object[] { "clock", "Clock", "Time and date", 154 }, new object[] { "battery", "Battery", "Of this PC", 26 }, new object[] { "meters", "Load", "Processor, graphics and memory", 104 },
    new object[] { "net", "Network", "Download and upload", 44 }, new object[] { "notes", "Notes", "Your next three tasks", 104 }, new object[] { "timer", "Focus timer", "Time left, with Start and Stop", 64 },
    new object[] { "bright", "Brightness", "Slide to dim this PC’s screen", 44 }, new object[] { "volume", "Volume", "Slide to change; tap the speaker to mute", 44 }, new object[] { "keys", "Buttons", "Screenshot, refresh and lock", 60 } };
  void DrawSide() {
    var on = Files.Get<List<string>>("side", new List<string> { "clock", "battery", "meters", "net", "bright", "volume", "keys" }).Where(k => Blocks.Any(b => (string)b[0] == k)).Distinct().ToList();
    var box = Get<StackPanel>("side"); box.Children.Clear();
    Action<List<string>, string> save = delegate(List<string> l, string focus) {
      Files.Set("side", l); DrawSide();
      foreach (DockPanel d in box.Children) if ((string)d.Tag == focus) d.Children.OfType<CheckBox>().First().Focus();
    };
    foreach (var k in on.Concat(Blocks.Select(b => (string)b[0]).Where(b => !on.Contains(b)))) {
      string key = k; var def = Blocks.First(b => (string)b[0] == key); string name = (string)def[1]; int at = on.IndexOf(key);
      var row = new DockPanel { Margin = new Thickness(0, 6, 0, 0), Tag = key };
      var arrows = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 0) }; DockPanel.SetDock(arrows, Dock.Left);
      foreach (int step in new[] { -1, 1 }) {
        int s = step; var b = new Button { Content = s < 0 ? "\uE70E" : "\uE70D", FontFamily = Signs, FontSize = 10, Padding = new Thickness(9, 8, 9, 8), Margin = new Thickness(0, 0, 4, 0), IsEnabled = at >= 0 && at + s >= 0 && at + s < on.Count };
        AutomationProperties.SetName(b, name + (s < 0 ? " up" : " down"));
        b.Click += delegate { var l = on.ToList(); l.RemoveAt(at); l.Insert(at + s, key); save(l, key); }; arrows.Children.Add(b);
      }
      var c = new CheckBox { IsChecked = at >= 0 }; AutomationProperties.SetName(c, name + " block");
      var t = new TextBlock(); t.Inlines.Add(new System.Windows.Documents.Run(name)); t.Inlines.Add(new System.Windows.Documents.Run("   " + def[2]) { Foreground = Color("#9AA6B1"), FontSize = 13 }); c.Content = t;
      OnFlip(c, delegate { var l = on.ToList(); if (at >= 0) l.Remove(key); else l.Add(key); save(l, key); });
      row.Children.Add(arrows); row.Children.Add(c); box.Children.Add(row);
    }
    int room = 688; var hidden = on.ToList(); while (hidden.Count > 0 && (int)Blocks.First(b => (string)b[0] == hidden[0])[3] <= room) { room -= (int)Blocks.First(b => (string)b[0] == hidden[0])[3]; hidden.RemoveAt(0); }
    T_("sideNote").Text = on.Count == 0 ? "With no blocks, the pages use the whole screen." : hidden.Count == 0 ? "Everything fits on an iPad. A phone may show fewer." : "Too tall for an iPad held sideways. Hidden there: " + string.Join(", ", hidden.Select(k => (string)Blocks.First(b => (string)b[0] == k)[1])) + ".";
    T_("sideNote").SetResourceReference(TextBlock.ForegroundProperty, hidden.Count == 0 ? "Muted" : "Accent");
  }
  // A row of chips for one setting: value, label and an example, three by three.
  void Choice(string key, string fallback, string[] l, Func<string, object> save) {
    string now = key == "hour12" ? fallback : Files.Get<string>(key, fallback); if (Array.IndexOf(l, now) % 3 != 0) now = fallback;
    for (int i = 0; i < l.Length; i += 3) {
      string v = l[i]; var r = new RadioButton { GroupName = key, Style = (Style)Win.FindResource("Chip"), Content = l[i + 1], ToolTip = l[i + 2], IsChecked = v == now };
      r.Checked += delegate { Files.Set(key, save == null ? v : save(v)); }; Get<StackPanel>(key).Children.Add(r);
    }
  }
  void Dates() {
    var now = Files.Get<List<string>>("dates", null) ?? (Files.Flag("jalali", false) ? new List<string> { "gregorian", "persian" } : new List<string> { "gregorian" });
    string one = now.Count > 0 ? now[0] : "gregorian", two = now.Count > 1 ? now[1] : "none"; var seconds = new Dictionary<string, RadioButton>(); bool ready = false;
    Action sync = delegate { // the second line cannot repeat the first
      if (two == one) { seconds["none"].IsChecked = true; return; }
      foreach (var p in seconds) { p.Value.IsEnabled = p.Key != one; p.Value.Opacity = p.Key == one ? 0.35 : 1; }
      if (ready) Files.Set("dates", two == "none" ? new[] { one } : new[] { one, two });
    };
    foreach (var c in new[] { "None", "Gregorian", "Persian", "Islamic", "Hebrew", "Buddhist" }) {
      string v = c.ToLowerInvariant();
      foreach (int line in new[] { 1, 2 }) {
        int n = line; if (n == 1 && v == "none") continue;
        var r = new RadioButton { GroupName = "date" + n, Style = (Style)Win.FindResource("Chip"), Content = c, IsChecked = v == (n == 1 ? one : two) };
        AutomationProperties.SetName(r, (n == 1 ? "First date " : "Second date ") + c);
        r.Checked += delegate { if (n == 1) one = v; else two = v; sync(); };
        Get<StackPanel>("date" + n).Children.Add(r); if (n == 2) seconds[v] = r;
      }
    }
    sync(); ready = true;
  }
  void Hour(string k, int d) {
    int h = Files.Get<int>(k, d); Action show = delegate { T_(k + "T").Text = h.ToString("00") + ":00"; }; show();
    B(k + "L").Click += delegate { h = (h + 23) % 24; Files.Set(k, h); show(); }; B(k + "R").Click += delegate { h = (h + 1) % 24; Files.Set(k, h); show(); };
  }
  void Bind(string name, bool d) { var c = C(name); c.IsChecked = Files.Flag(name, d); OnFlip(c, delegate { Files.Set(name, c.IsChecked == true); }); }
  static void OnFlip(CheckBox c, Action f) { c.Checked += delegate { f(); }; c.Unchecked += delegate { f(); }; }

  static string Count(int n, string s) { return n + " " + s + (n == 1 ? "" : "s"); }
  public void Tell(string s) { navs[1].IsChecked = true; Toast(s); }
  // ----- general -----
  void General() {
    C("auto").IsChecked = AutoStart.On; OnFlip(C("auto"), delegate { AutoStart.On = C("auto").IsChecked == true; });
    Bind("notesAtStart", false);
    C("powerOk").IsChecked = Files.Flag("power", true); OnFlip(C("powerOk"), delegate { Files.Set("power", C("powerOk").IsChecked == true); });
    B("showNotes").Click += delegate { Program.Notes.Bring(); };
    B("openPanel").Click += delegate { Process.Start(Panel.Local); };
    B("restart").Click += delegate { Panel.Switch(true, true); };
    B("export").Click += delegate {
      var d = new Microsoft.Win32.SaveFileDialog { Title = "Save your setup", Filter = Backup.Filter, InitialDirectory = Files.Downloads, FileName = "Control Deck " + DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + ".deck" };
      if (d.ShowDialog(Win) != true) return;
      try { Backup.Export(d.FileName); Toast("Saved. Notes in it can be read by anyone who has the file."); } catch (Exception e) { Toast("Not saved: " + e.Message); }
    };
    B("import").Click += async delegate {
      var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose a saved setup", Filter = Backup.Filter, InitialDirectory = Files.Downloads };
      if (d.ShowDialog(Win) != true) return;
      Backup.Pack p; try { p = Backup.Open(d.FileName); } catch (Exception e) { Toast(e.Message); return; }
      string what = Count(p.Apps.Count, "app") + " and " + Count(p.Notes.Count, "note");
      if (MessageBox.Show(Win, "Replace the apps, notes and look on this PC?\n\nThe file has " + what + ". Only use a file you trust: its buttons open programs on this PC.\n\nYour PIN stays. What you have now is saved first in\n" + Backup.Keeps, "Import", MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) != MessageBoxResult.OK) return;
      B("import").IsEnabled = false; string bad = null;
      await Task.Run(delegate { try { Backup.Import(p); } catch (Exception e) { bad = e.Message; Files.Log("import: " + e); } });
      if (bad != null) { B("import").IsEnabled = true; Toast("Not imported: " + bad); return; }
      Program.Reopen("Imported " + what + ".");
    };
    T_("version").Text = "Control Deck " + Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
    Show(B("uninstall"), File.Exists(Files.Marker)); B("uninstall").Click += delegate { Process.Start(Path.Combine(Files.Home, "ControlDeck.exe"), "--uninstall"); };
  }
}
