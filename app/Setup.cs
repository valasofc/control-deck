// The setup program: one file that carries everything Control Deck needs. Built by app\package.ps1.
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly: AssemblyTitle("Control Deck Setup")]
[assembly: AssemblyProduct("Control Deck")]
[assembly: AssemblyCompany("Valas")]
[assembly: AssemblyCopyright("© 2026 Valas")]
[assembly: AssemblyDescription("Control this PC from a phone or tablet")]
[assembly: AssemblyVersion("1.2.3.0")]

public static class Setup {
  static string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Control Deck");
  static string Exe { get { return Path.Combine(dir, "ControlDeck.exe"); } }

  [STAThread] public static void Main(string[] args) {
    var d = args.FirstOrDefault(a => a.StartsWith("--dir=")); if (d != null) dir = Path.GetFullPath(d.Substring(6));
    if (args.Contains("--files-only")) { Unpack(delegate { }); return; } // for tests: no shortcuts, no registry
    Window w; using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Setup.xaml")) w = (Window)XamlReader.Load(s);
    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("icon.png")) { var b = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); w.Icon = b; ((Image)w.FindName("logo")).Source = b; }
    var go = (Button)w.FindName("go"); var text = (TextBlock)w.FindName("text"); var bar = (ProgressBar)w.FindName("bar"); var auto = (CheckBox)w.FindName("auto"); var desk = (CheckBox)w.FindName("desk"); var wifi = (CheckBox)w.FindName("wifi");
    if (File.Exists(Exe)) { go.Content = "Update"; text.Text = "Control Deck is already on this PC. Your apps, notes and PIN are kept."; }
    bool busy = false; w.Closing += delegate(object s, System.ComponentModel.CancelEventArgs e) { e.Cancel = busy; };
    go.Click += async delegate {
      bool a = auto.IsChecked == true, k = desk.IsChecked == true, f = wifi.IsChecked == true; string error = null;
      busy = true; go.IsEnabled = auto.IsEnabled = desk.IsEnabled = wifi.IsEnabled = false; bar.Visibility = Visibility.Visible; text.Text = "Installing…";
      await Task.Run(delegate {
        try {
          StopOld(); Unpack(p => w.Dispatcher.BeginInvoke(new Action(delegate { bar.Value = p; }))); Register(a, k);
          if (f) { w.Dispatcher.Invoke(new Action(delegate { text.Text = "Windows now asks for approval, so your devices can connect."; })); using (var p = Process.Start(Exe, "--allow")) p.WaitForExit(); }
        } catch (Exception e) { error = e.Message; }
      });
      busy = false;
      if (error != null) { text.Text = "Not installed: " + error; go.IsEnabled = true; go.Content = "Try again"; return; }
      Process.Start(new ProcessStartInfo(Exe) { WorkingDirectory = dir }); w.Close();
    };
    new Application().Run(w);
  }
  static void StopOld() {
    EventWaitHandle q; if (!EventWaitHandle.TryOpenExisting("ControlDeck.Quit", out q)) return;
    q.Set(); q.Dispose();
    for (int i = 0; i < 40 && Process.GetProcessesByName("ControlDeck").Length > 0; i++) Thread.Sleep(250);
  }
  static void Unpack(Action<double> progress) {
    string root = Path.GetFullPath(dir).TrimEnd('\\') + "\\"; Directory.CreateDirectory(root);
    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip")) using (var z = new ZipArchive(s)) {
      double all = z.Entries.Sum(e => (double)e.Length), done = 0;
      foreach (var e in z.Entries) {
        if (e.Name == "") continue;
        string to = Path.GetFullPath(Path.Combine(root, e.FullName)); if (!to.StartsWith(root)) throw new Exception("bad file name in package");
        Directory.CreateDirectory(Path.GetDirectoryName(to)); e.ExtractToFile(to, true); done += e.Length; progress(100 * done / all);
      }
    }
    File.Delete(Path.Combine(root, "helper.ps1")); // was a part up to version 1.2.2
    File.WriteAllText(Path.Combine(root, "installed.txt"), "Installed by the Control Deck setup program. The uninstaller looks for this file.\r\n");
  }
  static void Register(bool auto, bool desktop) {
    dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
    foreach (var f in desktop ? new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.DesktopDirectory } : new[] { Environment.SpecialFolder.Programs }) {
      dynamic l = sh.CreateShortcut(Path.Combine(Environment.GetFolderPath(f), "Control Deck.lnk")); l.TargetPath = Exe; l.WorkingDirectory = dir; l.Description = "Control this PC from a phone or tablet"; l.Save();
    }
    using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) if (auto) k.SetValue("Control Deck", "\"" + Exe + "\" --start"); else k.DeleteValue("Control Deck", false);
    using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\ControlDeck")) {
      k.SetValue("DisplayName", "Control Deck"); var v = Assembly.GetExecutingAssembly().GetName().Version; k.SetValue("DisplayVersion", v.ToString(3)); k.SetValue("VersionMajor", v.Major); k.SetValue("VersionMinor", v.Minor);
      k.SetValue("Publisher", "Valas"); k.SetValue("Comments", "Control this PC from a phone or tablet"); k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture)); k.SetValue("DisplayIcon", Exe); k.SetValue("InstallLocation", dir);
      k.SetValue("UninstallString", "\"" + Exe + "\" --uninstall"); k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1);
      k.SetValue("EstimatedSize", (int)(new DirectoryInfo(dir).GetFiles("*", SearchOption.AllDirectories).Sum(x => x.Length) / 1024));
    }
  }
}
