using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MdViewer.Shell.Core;

/// <summary>配置读写（30-数据与契约/01）。保留式合并：不删用户已有键，原子写。</summary>
public sealed class AppConfig
{
    public string Theme = "paper";
    public int Width = 1200;
    public int Height = 800;
    public int? X;
    public int? Y;
    public string ReadingMode = "auto";
    public int ReadingSize, ReadingLeading, ReadingGap;
    public bool SplitNotes;
    private readonly Dictionary<string, string> _documentModes = new(StringComparer.OrdinalIgnoreCase);

    public static bool IsReadingMode(string? value) => value is "auto" or "note" or "book" or "article" or "doc";
    private static int Step(JsonObject lay, string key) => Int(lay, key) switch { -1 => -1, 1 => 1, _ => 0 };
    public string ModeFor(string? path) => path != null && _documentModes.TryGetValue(path, out var mode)
        ? mode : ReadingMode;
    public void RememberMode(string? path, string mode)
    {
        if (path == null || !IsReadingMode(mode)) return;
        if (mode == ReadingMode) _documentModes.Remove(path);
        else _documentModes[path] = mode;
    }
    public bool TocVisible = true;
    public string TocMode = "auto";
    public string UiTheme = "system";
    public int FontSize = 17;
    public string FontFamily = "Georgia";
    public string ReadingFamily = "auto";
    public bool AutoSave = true;
    public List<string> RecentFiles = new();
    public List<string> SessionOpenTabs = new();
    public int SessionActiveTab = 0;

    public static AppConfig Load()
    {
        var cfg = new AppConfig();
        try
        {
            if (!File.Exists(AppPaths.ConfigPath)) return cfg;
            var root = JsonNode.Parse(File.ReadAllText(AppPaths.ConfigPath)) as JsonObject;
            if (root == null) return cfg;

            cfg.Theme = Str(root, "theme") ?? cfg.Theme;
            if (root["window"] is JsonObject win)
            {
                cfg.Width = Int(win, "width") ?? cfg.Width;
                cfg.Height = Int(win, "height") ?? cfg.Height;
                cfg.X = Int(win, "x");
                cfg.Y = Int(win, "y");
            }
            if (root["layout"] is JsonObject lay)
            {
                if (Str(lay, "reading_mode") is string mode && IsReadingMode(mode)) cfg.ReadingMode = mode;
                if (lay["document_modes"] is JsonObject choices)
                    foreach (var pair in choices)
                        if (Str(choices, pair.Key) is string choice && IsReadingMode(choice))
                            cfg._documentModes[pair.Key] = choice;
                cfg.ReadingSize = Step(lay, "reading_size");
                cfg.ReadingLeading = Step(lay, "reading_leading");
                cfg.ReadingGap = Step(lay, "reading_gap");
                cfg.SplitNotes = Bool(lay, "split_notes") ?? false;
                cfg.TocVisible = Bool(lay, "toc_visible") ?? cfg.TocVisible;
                cfg.TocMode = Str(lay, "toc_mode") ?? cfg.TocMode;
                cfg.UiTheme = Str(lay, "ui_theme") ?? cfg.UiTheme;
            }
            if (root["font"] is JsonObject font)
            {
                cfg.FontSize = Int(font, "size") ?? cfg.FontSize;
                cfg.FontFamily = Str(font, "family") ?? cfg.FontFamily;
                cfg.ReadingFamily = Str(font, "reading_family") ?? cfg.ReadingFamily;
            }
            cfg.AutoSave = Bool(root, "auto_save") ?? cfg.AutoSave;
            if (root["recent_files"] is JsonArray recent)
                foreach (var item in recent)
                    if (item != null) cfg.RecentFiles.Add(item.GetValue<string>());
            if (root["session"] is JsonObject sess)
            {
                if (sess["open_tabs"] is JsonArray tabs)
                    foreach (var item in tabs)
                        if (item != null) cfg.SessionOpenTabs.Add(item.GetValue<string>());
                cfg.SessionActiveTab = Int(sess, "active_tab") ?? cfg.SessionActiveTab;
            }
        }
        catch { /* 配置损坏 → 默认值 */ }
        return cfg;
    }

    public void Save()
    {
        try
        {
            JsonObject root;
            try
            {
                root = File.Exists(AppPaths.ConfigPath)
                    ? (JsonNode.Parse(File.ReadAllText(AppPaths.ConfigPath)) as JsonObject ?? new JsonObject())
                    : new JsonObject();
            }
            catch { root = new JsonObject(); }

            root["theme"] = Theme;

            var win = root["window"] as JsonObject ?? new JsonObject();
            win["width"] = Width; win["height"] = Height;
            win["x"] = X; win["y"] = Y;
            root["window"] = win;

            var lay = root["layout"] as JsonObject ?? new JsonObject();
            lay["reading_mode"] = ReadingMode;
            var choices = new JsonObject();
            foreach (var pair in _documentModes) choices[pair.Key] = pair.Value;
            lay["document_modes"] = choices;
            lay["reading_size"] = ReadingSize;
            lay["reading_leading"] = ReadingLeading;
            lay["reading_gap"] = ReadingGap;
            lay["split_notes"] = SplitNotes;
            lay["toc_visible"] = TocVisible;
            lay["toc_mode"] = TocMode;
            lay["ui_theme"] = UiTheme;
            root["layout"] = lay;

            var font = root["font"] as JsonObject ?? new JsonObject();
            font["size"] = FontSize; font["family"] = FontFamily; font["reading_family"] = ReadingFamily;
            root["font"] = font;

            root["auto_save"] = AutoSave;
            var recent = new JsonArray();
            foreach (var p in RecentFiles) recent.Add(p);
            root["recent_files"] = recent;

            var sess = root["session"] as JsonObject ?? new JsonObject();
            var openTabs = new JsonArray();
            foreach (var p in SessionOpenTabs) openTabs.Add(p);
            sess["open_tabs"] = openTabs;
            sess["active_tab"] = SessionActiveTab;
            root["session"] = sess;

            string dir = Path.GetDirectoryName(AppPaths.ConfigPath)!;
            Directory.CreateDirectory(dir);
            string tmp = Path.Combine(dir, ".mdv-cfg-" + Guid.NewGuid().ToString("N") + ".tmp");
            File.WriteAllText(tmp, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), System.Text.Encoding.UTF8);
            File.Move(tmp, AppPaths.ConfigPath, overwrite: true);
        }
        catch { /* 写配置失败不致命 */ }
    }

    public void AddRecent(string path)
    {
        RecentFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        RecentFiles.Insert(0, path);
        if (RecentFiles.Count > 10) RecentFiles.RemoveRange(10, RecentFiles.Count - 10);
    }

    private static string? Str(JsonObject o, string key) => o[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
    private static bool? Bool(JsonObject o, string key) => o[key] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : null;
    private static int? Int(JsonObject o, string key) => o[key] is JsonValue v && v.TryGetValue<int>(out var i) ? i : null;
}
