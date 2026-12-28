// Export and import: apps, icons, notes and look in one file. The PIN and the sign-in secret never go in.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

public static class Backup {
  public const string Filter = "Control Deck settings|*.deck";
  static readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = 1 << 26 };
  public static readonly string Keeps = Path.Combine(Files.Data, "before-import.deck");
  static readonly string[] flags = { "night", "jalali", "power", "timer", "alerts", "text", "touch", "files", "games", "hour12", "clicks", "notesAtStart" };
  static readonly string[] words = { "face", "place", "language", "datestyle" }, lists = { "tabs", "side", "dates" };

  public class Pack { public List<Dictionary<string, object>> Apps; public Dictionary<string, object> Look; public List<Note> Notes; public Dictionary<string, byte[]> Icons; }

  static IEnumerable<Dictionary<string, object>> Every(List<Dictionary<string, object>> apps) { return apps.Concat(apps.SelectMany(a => new Item { D = a }.Steps.Select(s => s.D))); }
  static string Text(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v is string ? (string)v : ""; }
  static List<Dictionary<string, object>> Rows(object v) { var l = v as IEnumerable; if (l == null || v is string) throw new Exception("a list is missing"); return l.OfType<Dictionary<string, object>>().ToList(); }

  public static void Export(string to) {
    var apps = AppList.Load().Select(i => i.D).ToList(); var icons = new Dictionary<string, object>();
    foreach (var a in Every(apps)) {
      string n = Text(a, "icon"), f = Path.Combine(Files.Data, n.Replace('/', '\\'));
      if (Regex.IsMatch(n, "^icons/[0-9a-f]{40}\\.png$") && File.Exists(f)) icons[n] = Convert.ToBase64String(File.ReadAllBytes(f));
    }
    object look = File.Exists(Files.Config) ? js.DeserializeObject(File.ReadAllText(Files.Config)) : new Dictionary<string, object>();
    object notes = File.Exists(Files.Notes) ? js.DeserializeObject(File.ReadAllText(Files.Notes)) : new object[0];
    Files.Write(to, js.Serialize(new Dictionary<string, object> { { "app", "Control Deck" }, { "format", 1 }, { "apps", apps }, { "icons", icons }, { "settings", look }, { "notes", notes } }));
  }

  // Reads and checks a whole file. Nothing on this PC changes here.
  public static Pack Open(string from) {
    if (new FileInfo(from).Length > 1 << 25) throw new Exception("This file is too big.");
    try {
      var d = js.DeserializeObject(File.ReadAllText(from)) as Dictionary<string, object>;
      if (d == null || Text(d, "app") != "Control Deck") throw new Exception("it was not made by Control Deck");
      if (Convert.ToInt32(d["format"]) > 1) throw new Exception("it was made by a newer version");
      var p = new Pack { Apps = new List<Dictionary<string, object>>(), Look = new Dictionary<string, object>(), Notes = new List<Note>(), Icons = new Dictionary<string, byte[]>() };
      var made = new List<Item>();
      foreach (var a in Rows(d["apps"]).Take(100)) { var c = Clean(a, true); if (c == null) continue; var i = new Item { D = c }; i.Name = AppList.Unique(made, i.Name, null); made.Add(i); p.Apps.Add(c); }
      var icons = d["icons"] as Dictionary<string, object>;
      foreach (var a in Every(p.Apps)) {
        string n = Text(a, "icon"); if (!n.StartsWith("icons/")) continue;
        if (icons == null || Text(icons, n) == "") { a.Remove("icon"); continue; }
        p.Icons[n] = Convert.FromBase64String(Text(icons, n));
      }
      var s = d["settings"] as Dictionary<string, object> ?? new Dictionary<string, object>(); object v;
      foreach (var k in flags) if (s.TryGetValue(k, out v) && v is bool) p.Look[k] = v;
      foreach (var k in words) if (Regex.IsMatch(Text(s, k), "^[a-z]{1,20}$")) p.Look[k] = Text(s, k);
      foreach (var k in lists) if (s.TryGetValue(k, out v) && v is object[]) p.Look[k] = ((object[])v).OfType<string>().Where(x => Regex.IsMatch(x, "^[a-z]{1,20}$")).Distinct().Take(20).ToArray();
      Number(s, p.Look, "clock", 0, 1440); Number(s, p.Look, "from", 0, 23); Number(s, p.Look, "to", 0, 23); Number(s, p.Look, "theme", 0, 11); Number(s, p.Look, "count", 12, 20);
      long id = 0;
      foreach (var n in Rows(d["notes"]).Take(200)) {
        string t = Regex.Replace(Text(n, "text"), "\\s+", " ").Trim(); if (t == "") continue; object due, done; long at = n.TryGetValue("id", out v) && (v is long || v is int) ? Convert.ToInt64(v) : 0;
        id = Math.Max(id + 1, at);
        p.Notes.Add(new Note { id = id, text = t.Length > 300 ? t.Substring(0, 300) : t, due = n.TryGetValue("due", out due) && (due is long || due is int) ? (long?)Convert.ToInt64(due) : null, done = n.TryGetValue("done", out done) && true.Equals(done) });
      }
      return p;
    } catch (Exception e) { throw new Exception("This file can’t be used: " + (e is KeyNotFoundException || e is ArgumentException || e is FormatException || e is InvalidOperationException ? "it is damaged" : e.Message) + "."); }
  }
  static void Number(Dictionary<string, object> from, Dictionary<string, object> to, string k, int min, int max) { object v; if (from.TryGetValue(k, out v) && v is int && (int)v >= min && (int)v <= max) to[k] = v; }
  // Only fields and kinds this program knows.
  static Dictionary<string, object> Clean(Dictionary<string, object> a, bool group) {
    string type = Text(a, "type"), open = Text(a, "open"), icon = Text(a, "icon"), name = Text(a, "name").Trim(); if (name == "") return null;
    var c = new Dictionary<string, object> { { "name", name }, { "type", type } };
    if (type == "group") {
      if (!group) return null; object v; if (!a.TryGetValue("steps", out v)) return null;
      var steps = Rows(v).Select(s => Clean(s, false)).Where(s => s != null).Take(8).ToList(); if (steps.Count == 0) return null; c["steps"] = steps;
    } else {
      if (open == "" || !new[] { "app", "url", "folder", "file" }.Contains(type) || (type == "url" && !Regex.IsMatch(open, "^https?://", RegexOptions.IgnoreCase))) return null;
      c["open"] = open;
    }
    if (Regex.IsMatch(icon, "^(icons/[0-9a-f]{40}\\.png|[a-z0-9-]+\\.(png|svg))$")) c["icon"] = icon;
    if (Regex.IsMatch(Text(a, "color"), "^\\d+,\\d+,\\d+$")) c["color"] = Text(a, "color");
    if (type == "url" && Regex.IsMatch(Text(a, "browser"), "\\.exe$", RegexOptions.IgnoreCase)) c["browser"] = Text(a, "browser");
    object adm; if ((type == "app" || type == "file") && a.TryGetValue("admin", out adm) && true.Equals(adm)) c["admin"] = true;
    return c;
  }

  // Replaces what is here. The present state is kept in a file first.
  public static void Import(Pack p) {
    Directory.CreateDirectory(Path.Combine(Files.Data, "icons"));
    var names = new Dictionary<string, string>();
    foreach (var i in p.Icons) try { names[i.Key] = Icons.Keep(i.Value); } catch (Exception e) { Files.Log("import icon: " + e.Message); }
    foreach (var a in Every(p.Apps)) { string n = Text(a, "icon"); if (n.StartsWith("icons/")) { if (names.ContainsKey(n)) a["icon"] = names[n]; else a.Remove("icon"); } }
    Export(Keeps);
    bool on = Panel.On(); Panel.Stop(); // the server holds the notes in memory
    try {
      Files.Write(Files.Notes, js.Serialize(p.Notes)); Files.Write(Files.Config, js.Serialize(p.Look));
      AppList.Save(p.Apps.Select(a => new Item { D = a }).ToList());
    } finally { if (on) Panel.Start(); }
  }
}
