// The small sticky-note window.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

public class Note { public long id { get; set; } public string text { get; set; } public long? due { get; set; } public bool done { get; set; } }
public class NoteList { public long ver { get; set; } public List<Note> list { get; set; } }
public class Place { public double left { get; set; } public double top { get; set; } public bool pinned { get; set; } }

public class NotesWindow {
  static readonly string PlaceFile = Path.Combine(Files.Data, "notes-window.json");
  readonly List<Button> chips = new List<Button>();
  public readonly Window Win;
  readonly TextBox text, time;
  readonly TextBlock hint, timeHint, count, info;
  readonly StackPanel list;
  readonly Button pin, clear;
  long ver = -1; bool busy; DateTime fileAt;
  static readonly Place place = Read();
  static Place Read() { try { return Files.Js.Deserialize<Place>(File.ReadAllText(PlaceFile)); } catch { return null; } }
  static bool pinned = place != null && place.pinned;
  static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

  const string Xaml = @"
<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
  Title='Deck Notes' Width='324' SizeToContent='Height' WindowStyle='None' AllowsTransparency='True' Background='Transparent'
  ResizeMode='NoResize' ShowInTaskbar='False' FontFamily='Segoe UI' FontSize='13' Foreground='#F4F1EA' UseLayoutRounding='True' TextOptions.TextFormattingMode='Display'>
 <Window.Resources>
  <Style TargetType='Button'>
   <Setter Property='Foreground' Value='#B9C3CC'/><Setter Property='Background' Value='Transparent'/>
   <Setter Property='Padding' Value='9,3'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
   <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
    <Border x:Name='b' Background='{TemplateBinding Background}' CornerRadius='11' Padding='{TemplateBinding Padding}' BorderThickness='1' BorderBrush='Transparent'>
     <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
    <ControlTemplate.Triggers>
     <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='#55FFFFFF'/></Trigger>
     <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger>
    </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='TextBox'>
   <Setter Property='Background' Value='Transparent'/><Setter Property='BorderThickness' Value='0'/>
   <Setter Property='Foreground' Value='#F4F1EA'/><Setter Property='CaretBrush' Value='{DynamicResource Accent}'/>
  </Style>
  <Style TargetType='ScrollBar'><Setter Property='Width' Value='5'/><Setter Property='MinWidth' Value='5'/>
   <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
    <Track x:Name='PART_Track' IsDirectionReversed='True'><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>
     <Border Background='#44FFFFFF' CornerRadius='2.5'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track>
   </ControlTemplate></Setter.Value></Setter></Style>
 </Window.Resources>
 <Border x:Name='card' Margin='12' CornerRadius='16' BorderThickness='1' BorderBrush='#2EFFFFFF'>
  <Border.Effect><DropShadowEffect BlurRadius='14' ShadowDepth='2' Opacity='0.45'/></Border.Effect>
  <Grid><StackPanel Margin='14,8,14,12'>
   <Grid x:Name='head' Background='Transparent' Height='30'>
    <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
     <TextBlock Text='Notes' FontSize='14' FontWeight='SemiBold'/><TextBlock x:Name='count' Margin='7,1,0,0' Foreground='#8F9AA4'/></StackPanel>
    <StackPanel Orientation='Horizontal' HorizontalAlignment='Right' Margin='0,0,-6,0'>
     <Button x:Name='pin' FontFamily='Segoe MDL2 Assets' Width='30' Height='26' Padding='0'/>
     <Button x:Name='close' FontFamily='Segoe MDL2 Assets' FontSize='10' Content='&#xE8BB;' Width='30' Height='26' Padding='0' ToolTip='Hide (stays next to the clock)' AutomationProperties.Name='Hide'/>
    </StackPanel>
   </Grid>
   <Border Background='#66060A0F' CornerRadius='10' Margin='0,5,0,0' Padding='8,7'>
    <Grid><TextBlock x:Name='hint' Text='Write a note, then Enter' Margin='3,0' Foreground='#7F8A94' IsHitTestVisible='False' FontSize='14'/>
     <TextBox x:Name='text' MaxLength='300' TextWrapping='Wrap' MaxHeight='80' FontSize='14' AutomationProperties.Name='Note'/></Grid>
   </Border>
   <Grid Margin='0,7,0,0'>
    <StackPanel x:Name='chips' Orientation='Horizontal'/>
    <Border Background='#66060A0F' CornerRadius='11' HorizontalAlignment='Right' Width='56' Height='25'>
     <Grid VerticalAlignment='Center'><TextBlock x:Name='timeHint' Text='18:30' Foreground='#66717B' HorizontalAlignment='Center' IsHitTestVisible='False' FontSize='12'/>
      <TextBox x:Name='time' MaxLength='5' TextAlignment='Center' FontSize='12' ToolTip='Remind me at this time' AutomationProperties.Name='Reminder time'/></Grid>
    </Border>
   </Grid>
   <TextBlock x:Name='info' Margin='2,7,0,0' FontSize='12' Foreground='{DynamicResource Accent}' TextWrapping='Wrap' Visibility='Collapsed'/>
   <ScrollViewer MaxHeight='270' VerticalScrollBarVisibility='Auto' Margin='0,7,-6,0' Focusable='False'><StackPanel x:Name='list' Margin='0,0,6,0'/></ScrollViewer>
   <Button x:Name='clear' Content='Clear finished' FontSize='12' HorizontalAlignment='Right' Margin='0,5,-6,-4' Visibility='Collapsed'/>
  </StackPanel>
   <Border x:Name='drop' CornerRadius='15' BorderThickness='2' BorderBrush='{DynamicResource Accent}' IsHitTestVisible='False' Visibility='Collapsed'>
    <StackPanel VerticalAlignment='Center'><TextBlock Text='&#xE898;' FontFamily='Segoe MDL2 Assets' FontSize='24' Foreground='{DynamicResource Accent}' HorizontalAlignment='Center'/>
     <TextBlock Text='Drop to send to your device' FontSize='14' Margin='0,8,0,0' HorizontalAlignment='Center'/></StackPanel></Border></Grid>
 </Border>
</Window>";

  static Brush Color(string c) { return SettingsWindow.Color(c); }
  T Get<T>(string name) where T : class { return (T)Win.FindName(name); }
  public static bool Rtl(string s) { foreach (char c in s) { if (c >= 0x590 && c <= 0x8FF) return true; if (char.IsLetter(c)) return false; } return false; }

  public NotesWindow() {
    Win = (Window)XamlReader.Parse(Xaml);
    text = Get<TextBox>("text"); time = Get<TextBox>("time"); hint = Get<TextBlock>("hint"); timeHint = Get<TextBlock>("timeHint");
    count = Get<TextBlock>("count"); info = Get<TextBlock>("info"); list = Get<StackPanel>("list"); pin = Get<Button>("pin"); clear = Get<Button>("clear");
    Paint();
    foreach (string c in new[] { "30m", "1h", "3h", "Tomorrow" }) {
      var b = new Button { Content = c, FontSize = 12, Height = 25, Margin = new Thickness(0, 0, 5, 0), Background = Color("#1AFFFFFF"), ToolTip = c == "Tomorrow" ? "Remind me tomorrow at 9:00" : "Remind me in " + c };
      b.Click += delegate { Pick(b.Tag == null ? b : null); time.Clear(); text.Focus(); };
      chips.Add(b); Get<StackPanel>("chips").Children.Add(b);
    }
    text.TextChanged += delegate {
      hint.Visibility = text.Text == "" ? Visibility.Visible : Visibility.Collapsed;
      text.FlowDirection = Rtl(text.Text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    };
    time.TextChanged += delegate { timeHint.Visibility = time.Text == "" ? Visibility.Visible : Visibility.Collapsed; if (time.Text != "") Pick(null); };
    KeyEventHandler enter = delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; Save(); } };
    text.PreviewKeyDown += enter; time.PreviewKeyDown += enter;
    Win.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape && !pinned) Hide(); };
    Get<Grid>("head").MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (e.ButtonState == MouseButtonState.Pressed) { Win.DragMove(); Remember(); } };
    Get<Button>("close").Click += delegate { Hide(); };
    clear.Click += delegate { Change(new { @do = "clear" }); };
    pin.Click += delegate { TogglePin(); };
    Win.Closing += delegate(object s, System.ComponentModel.CancelEventArgs e) { Remember(); if (!Quitting) { e.Cancel = true; Win.Hide(); } };
    Win.Deactivated += delegate { left = DateTime.UtcNow; };

    var area = SystemParameters.WorkArea; var p = place ?? new Place { left = area.Right - Win.Width - 8, top = area.Top + 60 };
    double l = SystemParameters.VirtualScreenLeft, t = SystemParameters.VirtualScreenTop;
    Win.Left = Math.Max(l, Math.Min(p.left, l + SystemParameters.VirtualScreenWidth - Win.Width));
    Win.Top = Math.Max(t, Math.Min(p.top, t + SystemParameters.VirtualScreenHeight - 200));
    ShowPin();
    Win.IsVisibleChanged += delegate { if (Win.IsVisible) { Paint(); Load(); } };
    var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
    timer.Tick += delegate { if (!Win.IsVisible) return; Paint(); if (ver < 0 || File.GetLastWriteTimeUtc(Files.Notes) != fileAt) Load(); }; timer.Start(); // the server is only asked when the notes have changed
    Drops();
  }
  // The colours of the panel's theme. The theme can also be changed on the device, so the file is looked at now and then.
  string look; DateTime lookAt;
  public void Paint() {
    var at = File.GetLastWriteTimeUtc(Files.Config); if (look != null && at == lookAt) return; lookAt = at;
    var t = SettingsWindow.Theme(); if (t[0] == look) return; look = t[0];
    Win.Resources["Accent"] = Color(t[4]); Win.Resources["Deep"] = Color(t[2]);
    Get<Border>("card").Background = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(t[1]), (Color)ColorConverter.ConvertFromString(t[2]), new Point(0, 0), new Point(0.6, 1));
    Get<Border>("drop").SetResourceReference(Border.BackgroundProperty, "Deep");
    if (chips.Count > 0) { ShowPin(); Pick(chips.FirstOrDefault(b => b.Tag != null)); ver = -1; if (Win.IsVisible) Load(); }
  }
  // Files dropped anywhere on the note go to the device.
  void Drops() {
    var drop = Get<Border>("drop"); DateTime last = DateTime.MinValue;
    var off = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
    off.Tick += delegate { if ((DateTime.UtcNow - last).TotalMilliseconds > 300) { off.Stop(); drop.Visibility = Visibility.Collapsed; } };
    DragEventHandler over = delegate(object s, DragEventArgs e) {
      if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
      e.Effects = DragDropEffects.Copy; e.Handled = true; last = DateTime.UtcNow; drop.Visibility = Visibility.Visible; off.Start();
    };
    Win.AllowDrop = true; Win.PreviewDragEnter += over; Win.PreviewDragOver += over;
    Win.PreviewDrop += async delegate(object s, DragEventArgs e) {
      var l = e.Data.GetData(DataFormats.FileDrop) as string[]; if (l == null) return;
      e.Handled = true; drop.Visibility = Visibility.Collapsed; Say("Copying…");
      string r = await Share.Send(l); Say(r); await Task.Delay(6000); if (info.Text == r) Say("");
    };
  }
  public bool Quitting; DateTime left;
  public static bool Pinned { get { return pinned; } }
  void Hide() { Remember(); Win.Hide(); }
  public void Toggle() { if (Win.IsVisible) Hide(); else { Bring(); Load(); } }
  // Clicking the tray takes focus away first, so "was in front a moment ago" counts as in front.
  public void TrayClick() { if (Win.IsVisible && !pinned && !Win.IsActive && (DateTime.UtcNow - left).TotalMilliseconds > 500) Bring(); else Toggle(); }
  public void TogglePin() { pinned = !pinned; ShowPin(); Remember(); }
  public void Bring() { Win.Show(); Win.Topmost = true; Win.Activate(); Win.Topmost = pinned; text.Focus(); }
  void ShowPin() {
    Win.Topmost = pinned;
    pin.Content = pinned ? "\uE840" : "\uE718"; pin.Foreground = Color(pinned ? SettingsWindow.Accent : "#B9C3CC");
    pin.ToolTip = pinned ? "Unpin" : "Keep on top of other windows"; AutomationProperties.SetName(pin, pinned ? "Unpin" : "Pin");
  }
  public void Remember() { try { File.WriteAllText(PlaceFile, Files.Js.Serialize(new Place { left = Win.Left, top = Win.Top, pinned = pinned })); } catch { } }
  void Pick(Button on) {
    foreach (var b in chips) { b.Tag = b == on ? "on" : null; b.Background = Color(b == on ? SettingsWindow.Accent : "#1AFFFFFF"); b.Foreground = Color(b == on ? "#14181D" : "#B9C3CC"); }
  }
  void Say(string s) { info.Text = s; info.Visibility = s == "" ? Visibility.Collapsed : Visibility.Visible; }

  // Reminder time from the chips or the typed clock time; false if the typed time makes no sense.
  bool Due(out DateTime? due) {
    due = null; var on = chips.FirstOrDefault(b => b.Tag != null); var now = DateTime.Now;
    if (on != null) {
      string c = (string)on.Content;
      due = c == "30m" ? now.AddMinutes(30) : c == "1h" ? now.AddHours(1) : c == "3h" ? now.AddHours(3) : now.Date.AddDays(1).AddHours(9);
    } else if (time.Text.Trim() != "") {
      DateTime t;
      if (!DateTime.TryParseExact(time.Text.Trim(), new[] { "H:mm", "%H" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) return false;
      due = now.Date + t.TimeOfDay; if (due <= now) due = due.Value.AddDays(1);
    }
    return true;
  }
  async void Save() {
    string s = text.Text.Trim(); DateTime? due;
    if (s == "" || busy) return;
    if (!Due(out due)) { Say("Write the time like 18:30"); time.Focus(); return; }
    long? ms = due == null ? (long?)null : (long)(due.Value.ToUniversalTime() - Epoch).TotalMilliseconds;
    if (await Change(new { @do = "add", text = s, due = ms })) { text.Clear(); time.Clear(); Pick(null); }
    text.Focus();
  }
  async void Load() {
    if (busy) return; fileAt = File.GetLastWriteTimeUtc(Files.Notes);
    try { Draw(Files.Js.Deserialize<NoteList>(await Api.Call(HttpMethod.Get, "/api/notes", null))); }
    catch (Exception) { Say("The panel is off. Turn it on from the icon next to the clock."); ver = -1; }
  }
  async Task<bool> Change(object b) {
    busy = true;
    try { Draw(Files.Js.Deserialize<NoteList>(await Api.Call(HttpMethod.Post, "/api/notes", b))); return true; }
    catch (Exception) { Say("Not saved. Is the panel running?"); return false; }
    finally { busy = false; }
  }
  void Draw(NoteList r) {
    if (r.ver == ver) return;
    ver = r.ver; Say(""); list.Children.Clear();
    int open = r.list.Count(n => !n.done);
    count.Text = open == 0 ? "" : open + " left"; clear.Visibility = open < r.list.Count ? Visibility.Visible : Visibility.Collapsed;
    foreach (var n in r.list) list.Children.Add(Row(n));
  }
  UIElement Row(Note n) {
    var g = new Grid { Background = Brushes.Transparent, MinHeight = 32, FlowDirection = Rtl(n.text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
    foreach (var w in new[] { new GridLength(28), new GridLength(1, GridUnitType.Star), GridLength.Auto, new GridLength(22) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
    var tick = new Button { Width = 20, Height = 20, Padding = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Left, FontFamily = SettingsWindow.Signs, FontSize = 10,
      Content = n.done ? "\uE73E" : "", Background = Color(n.done ? SettingsWindow.Accent : "#26FFFFFF"), Foreground = Color("#14181D"), ToolTip = n.done ? "Not finished" : "Finished" };
    AutomationProperties.SetName(tick, (n.done ? "Reopen " : "Finish ") + n.text);
    tick.Click += delegate { Change(new { @do = "done", id = n.id, on = !n.done }); };
    var t = new TextBlock { Text = n.text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 4, 6) };
    if (n.done) { t.Foreground = Color("#7F8A94"); t.TextDecorations = TextDecorations.Strikethrough; }
    var x = new Button { Content = "\uE8BB", FontFamily = SettingsWindow.Signs, FontSize = 8, Width = 20, Height = 20, Padding = new Thickness(0), Opacity = 0, ToolTip = "Delete" };
    AutomationProperties.SetName(x, "Delete " + n.text);
    x.Click += delegate { Change(new { @do = "delete", id = n.id }); };
    g.MouseEnter += delegate { x.Opacity = 1; }; g.MouseLeave += delegate { x.Opacity = 0; };
    x.GotKeyboardFocus += delegate { x.Opacity = 1; }; x.LostKeyboardFocus += delegate { x.Opacity = 0; };
    Grid.SetColumn(t, 1); Grid.SetColumn(x, 3); g.Children.Add(tick); g.Children.Add(t); g.Children.Add(x);
    if (n.due != null && !n.done) {
      var d = Epoch.AddMilliseconds(n.due.Value).ToLocalTime();
      var w = new TextBlock { Text = d.ToString(d.Date == DateTime.Today ? "HH:mm" : "d MMM HH:mm", CultureInfo.InvariantCulture), FontSize = 12, Foreground = Color(SettingsWindow.Accent), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 2, 0), FlowDirection = FlowDirection.LeftToRight };
      Grid.SetColumn(w, 2); g.Children.Add(w);
    }
    return new Border { BorderBrush = Color("#14FFFFFF"), BorderThickness = new Thickness(0, 1, 0, 0), Child = g };
  }
}
