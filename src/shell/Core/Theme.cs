using System;
using System.Collections.Generic;
using System.Linq;

namespace MdViewer.Shell.Core;

/// <summary>主题色板与 CSS 变量（60-视觉与排版/01「颜色唯一数据源」）。</summary>
public sealed class ThemeDef
{
    public required string Id;
    public required string Name;
    public required string Bg;
    public required string Fg;
    public required string Accent;
    public required string Heading;
    public required string Muted;
    public required string CodeBg;
    public required string CodeFg;
    public required string PreBg;
    public required string Border;
    public required string QuoteBg;
    public required string ThBg;
    public required string ToolbarBg;
    public required string ToolbarBtnBg;
    public required string StatusFg;
    public required string LineNumbers;
    public required string Divider;
    public required string SelectBg;
    public required string Caret;
    public required string Link;
    public required string Panel;
    public required string OnAccent;

    public bool Dark => Id == "midnight";
}

public static class Theme
{
    public static readonly ThemeDef[] Themes =
    {
        new()
        {
            Id = "paper", Name = "温润纸白", Bg = "#fdfbf7", Fg = "#2c2c2c", Accent = "#d4a373",
            Heading = "#1a1a1a", Muted = "#888888", CodeBg = "#f0ece4", CodeFg = "#8b7355",
            PreBg = "#f5f1eb", Border = "#e0dcd4", QuoteBg = "#f8f4ee", ThBg = "#f0ece4",
            ToolbarBg = "#fdfbf7", ToolbarBtnBg = "#f0ece4", StatusFg = "#6a6a6a",
            LineNumbers = "#d0ccc4", Divider = "#e8e4dc", SelectBg = "#e8dcc8", Caret = "#2c2c2c",
            Link = "#8a5a2b", Panel = "#f7f2ea", OnAccent = "#2c2c2c",
        },
        new()
        {
            Id = "midnight", Name = "深夜墨黑", Bg = "#1e1e1e", Fg = "#d4d4d4", Accent = "#4ec9b0",
            Heading = "#e0e0e0", Muted = "#888888", CodeBg = "#2d2d3a", CodeFg = "#6a9955",
            PreBg = "#252530", Border = "#333340", QuoteBg = "#252530", ThBg = "#2d2d3a",
            ToolbarBg = "#252525", ToolbarBtnBg = "#333333", StatusFg = "#888888",
            LineNumbers = "#555555", Divider = "#333333", SelectBg = "#264f78", Caret = "#d4d4d4",
            Link = "#5fd4bb", Panel = "#242424", OnAccent = "#10201c",
        },
        new()
        {
            Id = "forest", Name = "森之息", Bg = "#f4f7f6", Fg = "#1a2a2a", Accent = "#6b8f71",
            Heading = "#0e1e1e", Muted = "#7a9a80", CodeBg = "#e8f0eb", CodeFg = "#4a6a50",
            PreBg = "#ecf2ee", Border = "#d4e0d8", QuoteBg = "#ecf2ee", ThBg = "#e8f0eb",
            ToolbarBg = "#f4f7f6", ToolbarBtnBg = "#e8f0eb", StatusFg = "#6a6a6a",
            LineNumbers = "#b0c0b0", Divider = "#d4e0d8", SelectBg = "#c8e0d0", Caret = "#1a2a2a",
            Link = "#4f6b54", Panel = "#eef4f0", OnAccent = "#0e1e1e",
        },
        new()
        {
            Id = "pure", Name = "极简纯白", Bg = "#ffffff", Fg = "#333333", Accent = "#0366d6",
            Heading = "#1a1a1a", Muted = "#999999", CodeBg = "#f5f5f5", CodeFg = "#d63384",
            PreBg = "#f8f8f8", Border = "#e8e8e8", QuoteBg = "#f8f8f8", ThBg = "#f5f5f5",
            ToolbarBg = "#ffffff", ToolbarBtnBg = "#f5f5f5", StatusFg = "#666666",
            LineNumbers = "#cccccc", Divider = "#e8e8e8", SelectBg = "#c8e1ff", Caret = "#333333",
            Link = "#0b4fa0", Panel = "#fafafa", OnAccent = "#ffffff",
        },
    };

    public static readonly (string Id, string Name, string Css)[] ReadingFonts =
    {
        ("auto", "跟随模式", ""),
        ("lxgw", "霞鹜文楷", "\"LXGW WenKai App\", \"LXGW WenKai\", 霞鹜文楷, KaiTi, 楷体, serif"),
        ("song", "宋体", "SimSun, 宋体, \"Songti SC\", serif"),
        ("fangsong", "仿宋", "FangSong, 仿宋, \"FangSong_GB2312\", serif"),
        ("source-han-serif", "思源宋体", "\"Source Han Serif SC\", \"Noto Serif SC\", \"Source Han Serif CN\", SimSun, serif"),
        ("georgia", "Georgia", "Georgia, \"Times New Roman\", SimSun, serif"),
        ("system", "系统默认", "system-ui, \"Segoe UI\", \"Microsoft YaHei UI\", sans-serif"),
    };

    public static ThemeDef Get(string id) => Themes.FirstOrDefault(t => t.Id == id) ?? Themes[0];

    public static (string Id, string Name, string Css) ReadingFont(string id)
        => ReadingFonts.FirstOrDefault(f => f.Id == id, ReadingFonts[0]);

    public static string HljsTheme(string id) => id == "midnight" ? "dark" : "light";

    public static Dictionary<string, string> CssVars(string id)
    {
        var t = Get(id);
        return new Dictionary<string, string>
        {
            ["--bg"] = t.Bg, ["--fg"] = t.Fg, ["--accent"] = t.Accent,
            ["--heading"] = t.Heading, ["--muted"] = t.Muted,
            ["--code-bg"] = t.CodeBg, ["--code-fg"] = t.CodeFg,
            ["--pre-bg"] = t.PreBg, ["--border"] = t.Border,
            ["--quote-bg"] = t.QuoteBg, ["--th-bg"] = t.ThBg,
            ["--select"] = t.SelectBg, ["--caret"] = t.Caret,
            ["--linenum"] = t.LineNumbers, ["--divider"] = t.Divider,
            ["--status-fg"] = t.StatusFg, ["--tabbar-bg"] = t.ToolbarBg,
            ["--btn-bg"] = t.ToolbarBtnBg, ["--btn-fg"] = t.ToolbarBtnBg,
            ["--link-fg"] = t.Link, ["--on-accent"] = t.OnAccent,
            ["__hljs"] = HljsTheme(id),
        };
    }

    public static Dictionary<string, string> ShellVars(string id)
    {
        var t = Get(id);
        bool dark = t.Dark;
        return new Dictionary<string, string>
        {
            ["--shell-bg"] = t.Bg,
            ["--shell-panel"] = t.Panel,
            ["--shell-surface"] = t.Panel,
            ["--shell-overlay"] = t.Panel,
            ["--shell-fg"] = t.Fg,
            ["--shell-muted"] = t.Muted,
            ["--shell-border"] = t.Divider,
            ["--shell-hover"] = t.QuoteBg,
            ["--shell-selected"] = t.ToolbarBtnBg,
            ["--shell-status-fg"] = t.StatusFg,
            ["--shell-shadow"] = dark ? "0 8px 28px rgba(0,0,0,0.5)" : "0 6px 22px rgba(0,0,0,0.12)",
            ["--shell-scroll-thumb"] = t.LineNumbers,
            ["--shell-scroll-thumb-hover"] = t.ToolbarBtnBg,
            ["--shell-danger"] = dark ? "#e5605a" : "#d0453b",
            ["--shell-on-danger"] = "#ffffff",
            ["--shell-scrim"] = "rgba(0,0,0,0.28)",
        };
    }
}
