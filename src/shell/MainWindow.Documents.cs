using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MdViewer.Shell.Core;
using MdViewer.Shell.Services;
using Microsoft.UI.Xaml.Controls;

namespace MdViewer.Shell;

public sealed partial class MainWindow
{
    // 单一页面只有一套分片缓冲，命令行转交、菜单和页面操作必须排队。
    private readonly TaskCompletionSource _startup = new();
    private readonly SemaphoreSlim _commands = new(1, 1);
    private bool _closed;

    private async Task DispatchAsync(Func<Task> command)
    {
        await _startup.Task;
        await _commands.WaitAsync();
        try
        {
            if (!_closed && _ready) await command();
        }
        catch (Exception ex)
        {
            AppPaths.LogError(ex);
            if (!_closed) _ = ShowToastAsync(ex.Message);
        }
        finally { _commands.Release(); }
    }

    public void OpenExternal(string path) =>
        DispatcherQueue.TryEnqueue(() => _ = DispatchAsync(() => OpenPathAsync(path)));

    private async Task OpenFileDialogAsync()
    {
        string? path = await Pickers.OpenTextFileAsync(this);
        if (path != null) await OpenPathAsync(path);
    }

    private async Task RestoreSessionAsync()
    {
        var cli = Environment.GetCommandLineArgs().Skip(1).FirstOrDefault(p => !p.StartsWith('-'));
        if (cli != null) await OpenPathAsync(cli);
        var requested = _session.Active;
        var paths = await Task.Run(() => _cfg.SessionOpenTabs
            .Where(p => FileKind.Supports(p) && File.Exists(p))
            .Select(p => Path.GetFullPath(p)).Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(8).ToArray());
        if (_closed) return;
        foreach (var path in paths)
            if (_session.IndexOfPath(path) < 0)
                _session.OpenTab(path, "", FileKind.Detect(path));
        if (requested != null)
        {
            _session.ActiveIndex = _session.IndexBySeq(requested.Seq);
            if (_session.Tabs.Count > 1) await SyncTabsAsync();
            return;
        }
        int index = _cfg.SessionActiveTab;
        _session.ActiveIndex = index >= 0 && index < _session.Tabs.Count ? index : 0;
        await ShowAvailableTabAsync();
    }

    private async Task OpenPathAsync(string path)
    {
        try
        {
            string kind = FileKind.Detect(path);
            path = Path.GetFullPath(path);
            int index = _session.IndexOfPath(path);
            if (index >= 0)
                await ShowTabAsync(_session.Tabs[index]);
            else
                await LoadTabAsync(null, path, kind);
            _cfg.AddRecent(path);
            _cfg.Save();
            await PushUiMetaAsync();
        }
        catch (Exception ex)
        {
            AppPaths.LogError(ex);
            if (!_closed) _ = ShowToastAsync($"打开失败：{Path.GetFileName(path)} · {ex.Message}");
        }
    }

    private Task NewDocAsync() => LoadTabAsync(null, null, "markdown");

    private async Task LoadTabAsync(TabState? existing, string? path, string kind)
    {
        var timer = Stopwatch.StartNew();
        (string text, string encoding, long bytes) = path == null
            ? ("", "utf-8", 0L)
            : await Task.Run(() => EncodingIo.Read(path));
        if (_closed) return;
        int previous = _session.ActiveIndex;
        var tab = existing ?? (path == null ? _session.AddUntitled() : _session.OpenTab(path, encoding, kind));
        tab.Encoding = encoding;
        tab.ByteLength = bytes;
        tab.ReadingMode = _cfg.ModeFor(tab.Path);
        _session.ActiveIndex = _session.IndexBySeq(tab.Seq);
        try
        {
            if (_headerTab == null) await SyncTabsAsync();
            await _bridge!.OpenDocAsync(tab, text);
            tab.Loaded = true;
        }
        catch
        {
            if (existing == null) _session.CloseAt(_session.ActiveIndex);
            _session.ActiveIndex = previous;
            await SyncTabsAsync();
            throw;
        }
        await SyncTabsAsync();
        UpdateTitle();
        UpdateStatusRight();
        _lastOpenMs = timer.ElapsedMilliseconds;
    }

    private async Task ShowTabAsync(TabState tab)
    {
        if (!tab.Loaded)
        {
            await LoadTabAsync(tab, tab.Path, tab.Kind);
            return;
        }
        _session.ActiveIndex = _session.IndexBySeq(tab.Seq);
        await _bridge!.ActivateTabAsync(tab.Seq);
        UpdateTitle();
        UpdateStatusRight();
    }

    // 启动和关闭时，连续跳过已失效的占位标签。
    private async Task ShowAvailableTabAsync()
    {
        while (_session.Active is { } tab)
        {
            try
            {
                await ShowTabAsync(tab);
                return;
            }
            catch (Exception ex) when (!tab.Loaded)
            {
                AppPaths.LogError(ex);
                _session.CloseAt(_session.IndexBySeq(tab.Seq));
            }
        }
        await SyncTabsAsync();
        UpdateTitle();
        UpdateStatusRight();
    }

    private async Task ActivateTabAsync(int seq)
    {
        if (_session.FindBySeq(seq) is not { } tab) return;
        try { await ShowTabAsync(tab); }
        catch (Exception ex) when (!tab.Loaded)
        {
            AppPaths.LogError(ex);
            _session.CloseAt(_session.IndexBySeq(seq));
            await SyncTabsAsync();
            _ = ShowToastAsync($"打开失败：{tab.Name} · {ex.Message}");
        }
    }

    private async Task SyncTabsAsync()
    {
        if (_bridge == null) return;
        await _bridge.SetTabsAsync(_session.Tabs, _session.Active?.Seq ?? -1);
        if (_session.Active == null)
        {
            _headerTab = null;
            StatusLeft.Text = StatusMid.Text = "";
        }
        UpdateHeader();
    }

    private async Task CloseActiveAsync()
    {
        if (_session.Active is { } tab) await CloseTabAsync(tab.Seq);
    }

    private async Task CloseTabAsync(int seq)
    {
        var tab = _session.FindBySeq(seq);
        if (tab == null) return;
        if (tab.Dirty)
        {
            var dlg = new ContentDialog
            {
                XamlRoot = RootGrid.XamlRoot,
                Title = "未保存的更改",
                Content = $"「{tab.Name}」尚未保存，确定关闭吗？",
                PrimaryButtonText = "关闭",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Close,
            };
            ApplyDialogTheme(dlg);
            if (await dlg.ShowAsync() != ContentDialogResult.Primary) return;
        }
        bool active = tab == _session.Active;
        var remaining = _session.Tabs.Where(t => t != tab).ToList();
        int idx = _session.IndexBySeq(seq);
        var next = !active ? _session.Active : remaining.Count == 0 ? null : remaining[Math.Min(idx, remaining.Count - 1)];
        await _bridge!.SetTabsAsync(remaining, next?.Seq ?? -1);
        _session.CloseAt(idx);
        UpdateAutoSaveTimer();
        if (active) await ShowAvailableTabAsync();
        else UpdateTitle();
    }

    private void MarkChanged(JsonElement evt)
    {
        var tab = _session.FindBySeq(evt.GetProperty("id").GetInt32());
        if (tab == null) return;
        tab.Revision = Math.Max(tab.Revision, evt.GetProperty("rev").GetInt32());
        if (tab.Revision <= tab.SavedRevision || tab.Dirty) return;
        tab.Dirty = true;
        UpdateAutoSaveTimer();
        if (tab == _session.Active) UpdateTitle();
    }

    private async Task SaveDocumentAsync(TabState tab, string path)
    {
        if (!tab.Loaded || _session.FindBySeq(tab.Seq) != tab) return;
        var (text, revision) = await _bridge!.ReadSnapshotAsync(tab.Seq);
        await Task.Run(() => EncodingIo.Write(path, text, tab.Encoding));
        tab.SavedRevision = revision;
        bool current = await _bridge.ConfirmSavedAsync(tab.Seq, revision);
        tab.Dirty = !current || tab.Revision > revision;
        UpdateAutoSaveTimer();
        if (tab == _session.Active) UpdateTitle();
    }

    private async Task SaveActiveAsync(bool saveAs)
    {
        if (_session.Active is not { Loaded: true } tab) return;
        try
        {
            string? path = tab.Path;
            if (saveAs || string.IsNullOrEmpty(path))
            {
                path = await Pickers.SaveTextAsync(this, tab.Name, tab.Kind);
                if (path == null) return;
            }
            string kind = FileKind.Detect(path);
            await SaveDocumentAsync(tab, path);
            _cfg.RememberMode(path, tab.ReadingMode);
            tab.Path = path;
            tab.Kind = kind;
            UpdateAutoSaveTimer();
            _cfg.AddRecent(path);
            _cfg.Save();
            await SyncTabsAsync();
            await PushUiMetaAsync();
            UpdateTitle();
            _ = ShowToastAsync(tab.Dirty ? "已保存，仍有新修改" : "已保存");
        }
        catch (Exception ex)
        {
            AppPaths.LogError(ex);
            await ShowDialogAsync("保存失败", ex.Message);
        }
    }

    private void UpdateAutoSaveTimer()
    {
        if (_autoTimer == null) return;
        bool needed = !_closed && _cfg.AutoSave &&
            _session.Tabs.Any(tab => tab is { Dirty: true, Loaded: true, Path: not null });
        if (needed && !_autoTimer.IsEnabled) _autoTimer.Start();
        if (!needed && _autoTimer.IsEnabled) _autoTimer.Stop();
    }

    private async Task AutoSaveAsync()
    {
        if (!_cfg.AutoSave || !_ready || _closed || !_commands.Wait(0)) return;
        try
        {
            foreach (var tab in _session.Tabs)
                if (tab is { Dirty: true, Loaded: true, Path: not null })
                    try { await SaveDocumentAsync(tab, tab.Path); }
                    catch (Exception ex) { AppPaths.LogError(ex); }
        }
        finally { _commands.Release(); }
    }
}
