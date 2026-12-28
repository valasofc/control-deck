// Removes an installed copy: from Windows Settings, or from the General page. Uses the window of the setup program.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

public static class Uninstall {
  public const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ControlDeck", Name = "Control Deck";
  static readonly string[] parts = { "server.js", "claude-usage.js", "buttons.json" };

  public static void Run() {
    Environment.CurrentDirectory = Path.GetTempPath(); // or this process itself would hold the folder
    if (!File.Exists(Files.Marker)) { MessageBox.Show("This copy was not installed by the setup program, so there is nothing to uninstall.", Name); return; }
    Window w; using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Setup.xaml")) w = (Window)XamlReader.Load(s);
    var logo = Icons.Picture(Path.Combine(Files.Home, "public", "icon.png")); w.Icon = logo as BitmapSource; ((Image)w.FindName("logo")).Source = logo;
    var keep = (CheckBox)w.FindName("auto"); var text = (TextBlock)w.FindName("text"); var bar = (ProgressBar)w.FindName("bar"); var go = (Button)w.FindName("go");
    foreach (var n in new[] { "desk", "wifi" }) ((UIElement)w.FindName(n)).Visibility = Visibility.Collapsed;
    var no = new Button { Content = "Cancel", IsCancel = true, Padding = new Thickness(15, 9, 15, 9), Margin = new Thickness(0, 10, 0, 0) }; ((StackPanel)go.Parent).Children.Add(no);
    w.Title = "Uninstall " + Name; keep.Content = "Save my setup first (apps, icons, notes, look)"; go.Content = "Uninstall"; go.IsDefault = false;
    go.Background = new SolidColorBrush(Color.FromRgb(0xD9, 0x69, 0x4F)); bool rule = Rule();
    text.Text = "The program, its settings and notes are removed from this PC. Files you sent to a device stay in Downloads." + (rule ? " Windows asks for approval once, to remove the firewall rule." : "");
    bool busy = false, done = false; string saved = null;
    w.Closing += delegate(object s, System.ComponentModel.CancelEventArgs e) { e.Cancel = busy; };
    no.Click += delegate { w.Close(); };
    go.Click += async delegate {
      if (done) { w.Close(); return; }
      bool k = keep.IsChecked == true; string error = null; bool left = false;
      busy = true; go.IsEnabled = no.IsEnabled = keep.IsEnabled = false; bar.Visibility = Visibility.Visible;
      Action<double, string> step = (p, t) => w.Dispatcher.Invoke(new Action(delegate { bar.Value = p; text.Text = t; }));
      await Task.Run(delegate {
        try {
          if (k && saved == null) { step(10, "Saving your setup…"); saved = Save(); }
          step(25, "Closing Control Deck…"); Quit();
          step(45, rule ? "Windows now asks for approval, to remove the firewall rule." : "Removing shortcuts…");
          if (rule && Rule()) left = !Panel.Elevated("netsh advfirewall firewall delete rule name=\"" + Name + "\"");
          step(65, "Removing files…"); Wipe();
          AutoStart.On = false;
          foreach (var f in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.Programs }) File.Delete(Path.Combine(Environment.GetFolderPath(f), Name + ".lnk"));
          Registry.CurrentUser.DeleteSubKeyTree(Key, false); // last, so that a failed try can be repeated from Windows Settings
          step(100, "");
        } catch (Exception e) { error = e.Message; }
      });
      busy = false; go.IsEnabled = true;
      if (error != null) { text.Text = "Not finished: " + error + (saved != null ? "\nYour setup is saved in " + saved : ""); go.Content = "Try again"; no.IsEnabled = true; return; }
      done = true; keep.Visibility = no.Visibility = bar.Visibility = Visibility.Collapsed;
      text.Foreground = new SolidColorBrush(Color.FromRgb(0xF4, 0xF1, 0xEA)); go.Background = new SolidColorBrush(Color.FromRgb(0xF2, 0xB0, 0x4E)); go.Content = "Close"; go.IsDefault = true;
      text.Text = "Control Deck was removed." + (saved != null ? "\n\nYour setup is saved in\n" + saved + "\nTo get it back: install again, then General, Import." : "") + (left ? "\n\nThe firewall rule stayed, because it was not approved. It does nothing without the program." : "");
    };
    var app = new Application(); app.Run(w);
    if (done) Last();
  }

  static bool Rule() {
    try { dynamic fw = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2")); foreach (dynamic r in fw.Rules) if ((string)r.Name == Name) return true; return false; } catch { return true; }
  }
  static string Save() {
    string b = Path.Combine(Files.Downloads, Name + " " + DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)), f = b + ".deck";
    for (int i = 2; File.Exists(f); i++) f = b + " (" + i + ").deck";
    try { Backup.Export(f); return f; } catch (Exception e) { throw new Exception("your setup could not be saved, so nothing was removed. " + e.Message); }
  }
  // The running program and its server, only those from this folder.
  static bool Busy() {
    string home = Files.Home + "\\"; int me = Process.GetCurrentProcess().Id;
    return Process.GetProcesses().Any(p => { try { return p.Id != me && (p.ProcessName == "ControlDeck" || p.ProcessName == "node") && p.MainModule.FileName.StartsWith(home, StringComparison.OrdinalIgnoreCase); } catch { return false; } finally { p.Dispose(); } });
  }
  static void Quit() {
    EventWaitHandle q; if (Busy() && EventWaitHandle.TryOpenExisting("ControlDeck.Quit", out q)) { q.Set(); q.Dispose(); }
    for (int i = 0; i < 60 && Busy(); i++) Thread.Sleep(250);
    if (Busy()) throw new Exception("Control Deck is still running. Quit it from its icon next to the clock.");
  }
  // Only the parts the setup program put here.
  static void Wipe() {
    foreach (var d in new[] { "runtime", "public", "data" }) { string p = Path.Combine(Files.Home, d); Try(delegate { if (Directory.Exists(p)) Directory.Delete(p, true); }); }
    foreach (var f in parts) { string p = Path.Combine(Files.Home, f); Try(delegate { File.Delete(p); }); }
  }
  static void Try(Action f) { for (int i = 0; ; i++) try { f(); return; } catch (Exception) { if (i == 20) throw; Thread.Sleep(250); } }
  // This program can't delete itself, so a small command does it after the end. The folder goes only if nothing else is in it.
  static void Last() {
    string exe = Assembly.GetExecutingAssembly().Location;
    string cmd = "del /f /q \"" + Files.Marker + "\" & for /l %i in (1,1,20) do @if exist \"" + exe + "\" (ping -n 2 127.0.0.1 >nul & del /f /q \"" + exe + "\") & rmdir \"" + Files.Home + "\"";
    Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + cmd + "\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
  }
}
