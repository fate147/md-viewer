using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MdViewer.Shell.Core;

/// <summary>单个标签的元数据。文本缓冲在页面 state.docs，本对象不持有文本。</summary>
public sealed class TabState
{
    public int Seq;
    public string? Path;
    public string Encoding = "utf-8";
    public string Kind = "markdown";
    public bool Dirty;
    public bool Loaded;
    public string ReadingMode = "auto";
    public string? EffectiveLayout;
    public long ByteLength;
    public int Revision;
    public int SavedRevision;

    public string Name => Path == null ? "未命名" : System.IO.Path.GetFileName(Path);
}

/// <summary>会话：标签列表 + 活动索引 + tab_seq 分配（20-装载与标签/00）。</summary>
public sealed class Session
{
    public List<TabState> Tabs { get; } = new();
    public int ActiveIndex { get; set; }
    private int _nextSeq;

    public TabState? Active => Tabs.Count == 0 ? null : Tabs[Math.Min(ActiveIndex, Tabs.Count - 1)];

    /// <summary>跨语言主键唯一出口（20-装载与标签/00「唯一键出口」）。</summary>
    public static int TabKey(TabState tab) => tab.Seq;

    public int IndexOfPath(string path)
    {
        string p = Path.GetFullPath(path);
        for (int i = 0; i < Tabs.Count; i++)
        {
            if (Tabs[i].Path != null && string.Equals(Path.GetFullPath(Tabs[i].Path!), p,
                StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    public TabState OpenTab(string path, string encoding, string kind)
    {
        int idx = IndexOfPath(path);
        if (idx >= 0)
        {
            ActiveIndex = idx;
            return Tabs[idx];
        }
        var tab = new TabState { Path = path, Encoding = encoding, Kind = kind, Seq = ++_nextSeq };
        Tabs.Add(tab);
        ActiveIndex = Tabs.Count - 1;
        return tab;
    }

    public TabState AddUntitled()
    {
        var tab = new TabState { Seq = ++_nextSeq };
        Tabs.Add(tab);
        ActiveIndex = Tabs.Count - 1;
        return tab;
    }

    public TabState? CloseAt(int index)
    {
        if (index < 0 || index >= Tabs.Count) return null;
        var tab = Tabs[index];
        Tabs.RemoveAt(index);
        if (ActiveIndex >= Tabs.Count) ActiveIndex = Math.Max(0, Tabs.Count - 1);
        else if (index < ActiveIndex) ActiveIndex -= 1;
        return tab;
    }

    public TabState? FindBySeq(int seq) => Tabs.FirstOrDefault(t => t.Seq == seq);

    public int IndexBySeq(int seq) => Tabs.FindIndex(t => t.Seq == seq);

    public (List<string> OpenTabs, int ActiveTab) ToConfig()
    {
        var files = Tabs.Where(t => t.Path != null).ToList();
        int index = Active is { Path: not null } tab ? files.IndexOf(tab) : 0;
        return (files.Select(t => t.Path!).ToList(), Math.Max(0, index));
    }
}
