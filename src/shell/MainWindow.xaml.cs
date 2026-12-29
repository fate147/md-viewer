using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Path = System.IO.Path;
using Microsoft.Web.WebView2.Core;
using MdViewer.Shell.Bridge;
using MdViewer.Shell.Core;
using MdViewer.Shell.Services;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage;
using Windows.UI;

namespace MdViewer.Shell;

public sealed partial class MainWindow : Window
{
    private readonly AppConfig _cfg = AppConfig.Load();
    private readonly Session _session = new();
    private BridgeClient? _bridge;
    private DispatcherTimer? _autoTimer;
    private bool _ready;
    private long _readyMs;
    private long _lastOpenMs;
    private int _tempToken;
    private bool _tocVisible;
    private string _pageMode = "reader";
    private int? _headerTab;
    private readonly Windows.UI.ViewManagement.UISettings _uiSettings = new();

    public MainWindow()
    {
        InitializeComponent();
        _cfg.RecentFiles.RemoveAll(path => !FileKind.Supports(path));
        Title = "MD Viewer";
        try
        {
            AppWindow.Resize(new SizeInt32(Math.Clamp(_cfg.Width, 600, 5000), Math.Clamp(_cfg.Height, 400, 4000)));
        }
        catch { }
        try
        {
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(DragRegion);
            AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        }
        catch { }
        try
        {
            string icon = Path.Combine(AppPaths.AssetsDir, "mdviewer.ico");
            if (!File.Exists(icon)) icon = Path.Combine(AppPaths.BaseDir, "installer", "assets", "mdviewer.ico");
            if (File.Exists(icon))
            {
                AppWindow.SetIcon(icon);
                BrandIcon.Source = new BitmapImage(new Uri(icon));
            }
        }
        catch { }
        ApplyShellColors(_cfg.Theme);
        RootGrid.AllowDrop = true;
        RootGrid.DragOver += OnWindowDragOver;
        RootGrid.DragLeave += (_, _) => _ = _bridge?.EvalAsync("(function(){var s=document.getElementById('start');if(s)s.classList.remove('drag');})()");
        RootGrid.Drop += OnWindowDrop;
        RootGrid.Loaded += async (_, _) => { UpdateHeaderInsets(); await InitAsync(); };
        SizeChanged += (_, _) => UpdateHeaderInsets();
        Closed += OnClosed;
    }

    // ------------------------------------------------------------ 启动

    private async Task InitAsync()
    {
        try
        {
            _bridge = new BridgeClient(Web);
            await Web.EnsureCoreWebView2Async();
            var core = Web.CoreWebView2;
            core.Settings.AreDevToolsEnabled = true;
            core.Settings.IsStatusBarEnabled = false;
            core.WebMessageReceived += OnWebMessage;
            core.SetVirtualHostNameToFolderMapping("mdv.assets", AppPaths.AssetsDir, CoreWebView2HostResourceAccessKind.Allow);
            var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnLoaded(CoreWebView2 sender, CoreWebView2DOMContentLoadedEventArgs args) => loaded.TrySetResult();
            core.DOMContentLoaded += OnLoaded;
            try
            {
                core.Navigate("https://mdv.assets/app.html");
                await loaded.Task.WaitAsync(TimeSpan.FromSeconds(12));
                for (int i = 0; i < 100; i++)
                {
                    if (await core.ExecuteScriptAsync("window.__appReady === true") == "true")
                    {
                        _ready = true;
                        break;
                    }
                    await Task.Delay(120);
                }
                if (!_ready) throw new InvalidOperationException("页面未就绪（__appReady 未置位）");
            }
            finally { core.DOMContentLoaded -= OnLoaded; }
            _readyMs = (long)(DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;

            await PushUiMetaAsync();
            await _bridge!.SetThemeAsync(Theme.CssVars(_cfg.Theme));
            await _bridge.SetFontAsync(_cfg.FontSize, _cfg.FontFamily);
            await _bridge.SetReadingModeAsync(_cfg.ReadingMode);
            await _bridge.SetTocModeAsync(_cfg.TocMode);
            await _bridge.InitTocVisibleAsync(_cfg.TocVisible);
            await RestoreSessionAsync();

            UpdateStatusRight();
            StartAutoSave();
            _startup.TrySetResult();
            await MaybeSelfTestAsync();
        }
        catch (Exception ex)
        {
            AppPaths.LogError(ex);
            _ready = false;
            _startup.TrySetResult();
            await ShowDialogAsync("启动失败", ex.Message);
        }
    }

    private async Task PushUiMetaAsync()
    {
        var meta = new Dictionary<string, object?>
        {
            ["chrome"] = "native",
            ["themes"] = Theme.Themes.Select(t => new { id = t.Id, name = t.Name }).ToArray(),
            ["theme"] = _cfg.Theme,
            ["readingMode"] = _session.Active?.ReadingMode ?? _cfg.ReadingMode,
            ["readingSize"] = _cfg.ReadingSize,
            ["readingLeading"] = _cfg.ReadingLeading,
            ["readingGap"] = _cfg.ReadingGap,
            ["splitNotes"] = _cfg.SplitNotes,
            ["tocMode"] = _cfg.TocMode,
            ["readingFont"] = _cfg.ReadingFamily,
            ["readingFontCss"] = Theme.ReadingFont(_cfg.ReadingFamily).Css,
            ["readingFonts"] = Theme.ReadingFonts.Select(f => new { id = f.Id, name = f.Name }).ToArray(),
            ["recent"] = _cfg.RecentFiles.ToArray(),
            ["shellVars"] = Theme.ShellVars(_cfg.Theme),
            ["shellDark"] = Theme.Get(_cfg.Theme).Dark,
            ["docMaxWidth"] = 1200,
        };
        await _bridge!.SetUIMetaAsync(meta);
    }

    // ------------------------------------------------------------ 隔离自测

    private async Task MaybeSelfTestAsync()
    {
        string? outPath = Environment.GetEnvironmentVariable("MDV_SHELL_SELFTEST_RESULT");
        if (string.IsNullOrEmpty(outPath)) return;
        try
        {
            long initialMs = (long)(DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;
            await Task.Delay(800);

            string? saveTo = Environment.GetEnvironmentVariable("MDV_SHELL_SELFTEST_SAVE");
            if (!string.IsNullOrEmpty(saveTo) && _session.Active != null && _bridge != null)
            {
                var t = _session.Active;
                string text = await _bridge.GetTextAsync(t.Seq);
                EncodingIo.Write(saveTo, text, t.Encoding);
            }

            string? exportTo = Environment.GetEnvironmentVariable("MDV_SHELL_SELFTEST_EXPORT");
            if (!string.IsNullOrEmpty(exportTo) && _bridge != null)
            {
                string html = await BuildExportHtmlAsync();
                File.WriteAllText(exportTo, html, new UTF8Encoding(false));
            }

            var core = Web.CoreWebView2;
            string shot = Path.Combine(Path.GetDirectoryName(outPath)!, "shell-screenshot.png");
            try
            {
                var ras = new Windows.Storage.Streams.InMemoryRandomAccessStream();
                await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, ras);
                using (var src = ras.AsStreamForRead())
                using (var dst = File.Create(shot))
                    await src.CopyToAsync(dst);
            }
            catch { shot = "FAILED"; }

            var proc = Process.GetCurrentProcess();
            var result = new Dictionary<string, object?>
            {
                ["navReady"] = _ready,
                ["readyMs"] = _readyMs,
                ["initialMs"] = initialMs,
                ["loaded"] = _session.Tabs.Count(t => t.Loaded),
                ["reading"] = await _bridge!.EvalAsync("window.__app.debugDoc()"),
                ["typography"] = await _bridge.EvalAsync("""
                    (() => {
                      const r = document.getElementById("reader"), css = getComputedStyle(r);
                      const w = selector => Math.round(r.querySelector(selector)?.getBoundingClientRect().width || 0);
                      return [r.dataset.layout, css.fontFamily, css.fontSize, css.lineHeight,
                              w("p,pre.plain-text"), w(".code-wrap"), w(".table-wrap"), __app.isTocVisible()];
                    })()
                    """),
                ["editorCreated"] = await _bridge.EvalAsync("!!window.__app.view"),
                ["openMs"] = _lastOpenMs,
                ["tabs"] = _session.Tabs.Count,
                ["active"] = _session.Active?.Name,
                ["statusLeft"] = StatusLeft.Text,
                ["statusMid"] = StatusMid.Text,
                ["statusRight"] = StatusRight.Text,
                ["screenshot"] = shot,
                ["workingsetMB"] = Math.Round(proc.WorkingSet64 / 1048576.0, 1),
                ["webView2"] = core.Environment.BrowserVersionString,
            };
            switch (Environment.GetEnvironmentVariable("MDV_SHELL_SELFTEST_PERF"))
            {
                case "1": await CheckReadingAsync(result, outPath); break;
                case "layout": await CheckLayoutAsync(result); break;
                case "chapters": await CheckChaptersAsync(result); break;
            }
            File.WriteAllText(outPath, JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            try { File.WriteAllText(outPath, JsonSerializer.Serialize(new { error = ex.Message })); } catch { }
        }
        Close();
    }

    private void StartAutoSave()
    {
        _autoTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _autoTimer.Tick += async (_, _) => await AutoSaveAsync();
        UpdateAutoSaveTimer();
    }

    private async Task HandleEventAsync(JsonElement evt)
    {
        string type = evt.TryGetProperty("type", out var t) ? t.GetString() ?? "" : "";
        switch (type)
        {
            case "open": await OpenFileDialogAsync(); break;
            case "new": await NewDocAsync(); break;
            case "save": await SaveActiveAsync(false); break;
            case "saveAs": await SaveActiveAsync(true); break;
            case "closeActive": await CloseActiveAsync(); break;
            case "closeTab": if (evt.TryGetProperty("id", out var cid)) await CloseTabAsync(cid.GetInt32()); break;
            case "selectTab": if (evt.TryGetProperty("id", out var sid)) await ActivateTabAsync(sid.GetInt32()); break;
            case "openRecent": if (evt.TryGetProperty("path", out var rp) && rp.GetString() is string rpath) await OpenPathAsync(rpath); break;
            case "clearRecent": _cfg.RecentFiles.Clear(); _cfg.Save(); await PushUiMetaAsync(); break;
            case "tocToggle":
                _cfg.TocVisible = evt.TryGetProperty("visible", out var tv) && tv.GetBoolean();
                _cfg.Save(); break;
            case "theme":
                if (evt.TryGetProperty("id", out var th) && th.GetString() is string theme &&
                    Theme.Themes.Any(t => t.Id == theme)) await SwitchThemeAsync(theme);
                break;
            case "readingFont":
                if (evt.TryGetProperty("id", out var rf) && rf.GetString() is string font &&
                    Theme.ReadingFonts.Any(f => f.Id == font)) await SwitchReadingFontAsync(font);
                break;
            case "readingMode":
                if (evt.TryGetProperty("mode", out var rm) && rm.GetString() is string reading &&
                    AppConfig.IsReadingMode(reading) && evt.TryGetProperty("id", out var readingId) &&
                    readingId.ValueKind == JsonValueKind.Number && readingId.TryGetInt32(out int target) &&
                    target == _session.Active?.Seq) await SetReadingModeAsync(reading);
                break;
            case "tocMode":
                if (evt.TryGetProperty("mode", out var tm) && tm.GetString() is string rule &&
                    rule is "auto" or "always" or "never") await SetTocRuleAsync(rule);
                break;
            case "clipboardSet": if (evt.TryGetProperty("text", out var ct) && ct.GetString() is string ctext) SetClipboard(ctext); break;
            case "clipboardGet": await PasteClipboardAsync(); break;
            case "help": await ShowHelpAsync(); break;
            case "about": await ShowAboutAsync(); break;
            case "toast": _ = ShowToastAsync(evt.TryGetProperty("text", out var tt) ? tt.GetString() ?? "" : ""); break;
            case "quit": Close(); break;
        }
    }

    // ------------------------------------------------------------ 导出与复制

    private async Task ExportAsync()
    {
        var tab = _session.Active;
        if (tab == null || _bridge == null) return;
        try
        {
            string? path = await Pickers.SaveHtmlAsync(this, tab.Name);
            if (path == null) return;
            string html = await BuildExportHtmlAsync();
            await File.WriteAllTextAsync(path, html, new UTF8Encoding(false));
            _ = ShowToastAsync("已导出 HTML");
        }
        catch (Exception ex)
        {
            AppPaths.LogError(ex);
            await ShowDialogAsync("导出失败", ex.Message);
        }
    }

    /// <summary>导出内容以阅读区已渲染 DOM + 主题 CSS + hljs CSS 为准（40-功能域/02）。</summary>
    private async Task<string> BuildExportHtmlAsync()
    {
        string css = File.ReadAllText(Path.Combine(AppPaths.AssetsDir, "app.css"));
        string hljsName = Theme.HljsTheme(_cfg.Theme) == "dark" ? "hljs-dark.min.css" : "hljs-light.min.css";
        string hljs = File.ReadAllText(Path.Combine(AppPaths.AssetsDir, hljsName));
        string script = $"(function(){{return window.__app.buildExportHtml({JsonSerializer.Serialize(css + "\n" + hljs)});}})()";
        string raw = await _bridge!.EvalAsync(script);
        return JsonSerializer.Deserialize<string>(raw) ?? "";
    }

    private async Task CopyPlainAsync()
    {
        var tab = _session.Active;
        if (tab == null || _bridge == null) return;
        try
        {
            string text = await _bridge.GetTextAsync(tab.Seq);
            string script = $"(function(){{return window.__app.toPlainText({JsonSerializer.Serialize(text)});}})()";
            string raw = await _bridge.EvalAsync(script);
            string plain = JsonSerializer.Deserialize<string>(raw) ?? "";
            SetClipboard(plain);
            _ = ShowToastAsync("已复制纯文本");
        }
        catch (Exception ex)
        {
            AppPaths.LogError(ex);
            await ShowDialogAsync("复制纯文本失败", ex.Message);
        }
    }

    // ------------------------------------------------------------ 菜单动作

    private void OnOpenClick(object sender, RoutedEventArgs e) => _ = DispatchAsync(OpenFileDialogAsync);
    private void OnNewClick(object sender, RoutedEventArgs e) => _ = DispatchAsync(NewDocAsync);
    private void OnSaveClick(object sender, RoutedEventArgs e) => _ = DispatchAsync(() => SaveActiveAsync(false));
    private void OnSaveAsClick(object sender, RoutedEventArgs e) => _ = DispatchAsync(() => SaveActiveAsync(true));
    private void OnExportClick(object sender, RoutedEventArgs e) => _ = DispatchAsync(ExportAsync);
    private void OnCloseActiveClick(object sender, RoutedEventArgs e) => _ = DispatchAsync(CloseActiveAsync);
    private void OnQuitClick(object sender, RoutedEventArgs e) => Close();

    private void OnDocButtonClick(object sender, RoutedEventArgs e)
    {
        ShowMenu(BuildDocMenu(), DocButton);
    }

    // 只约束触控面积，不替换 WinUI 的模板、视觉状态或弹出动画。
    private static void ShowMenu(MenuFlyout menu, Button anchor)
    {
        static void SizeItems(IEnumerable<MenuFlyoutItemBase> items)
        {
            foreach (var item in items)
            {
                if (item is MenuFlyoutSeparator) continue;
                item.MinHeight = 38;
                if (item is MenuFlyoutSubItem sub) SizeItems(sub.Items);
            }
        }
        SizeItems(menu.Items);
        menu.ShowAt(anchor);
    }

    private Style MenuPresenterStyle()
    {
        var t = Theme.Get(_cfg.Theme);
        var s = new Style(typeof(MenuFlyoutPresenter));
        s.Setters.Add(new Setter(Control.BackgroundProperty, Solid(t.Bg)));
        s.Setters.Add(new Setter(Control.BorderBrushProperty, Solid(t.Divider)));
        s.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        s.Setters.Add(new Setter(Control.CornerRadiusProperty, new CornerRadius(12)));
        return s;
    }

    private void ApplyDialogTheme(ContentDialog dlg)
    {
        var t = Theme.Get(_cfg.Theme);
        dlg.RequestedTheme = t.Dark ? ElementTheme.Dark : ElementTheme.Light;
        dlg.Background = Solid(t.Bg);
        dlg.Foreground = Solid(t.Fg);
        dlg.BorderBrush = Solid(t.Divider);
    }

    private MenuFlyout BuildDocMenu()
    {
        var t = Theme.Get(_cfg.Theme);
        var mf = new MenuFlyout { MenuFlyoutPresenterStyle = MenuPresenterStyle() };

        mf.Items.Add(new MenuFlyoutItem { Text = "打开的文档", IsEnabled = false, Foreground = Solid(t.Muted) });
        foreach (var tab in _session.Tabs)
        {
            int seq = tab.Seq;
            bool active = tab == _session.Active;
            var it = new MenuFlyoutItem
            {
                Text = (tab.Dirty ? "● " : "") + tab.Name,
                Icon = active ? new FontIcon { Glyph = "\uE73E" } : null,
            };
            if (active) { try { it.FontWeight = FontWeights.SemiBold; } catch { } }
            it.Click += async (_, _) => { await DispatchAsync(() => ActivateTabAsync(seq)); };
            mf.Items.Add(it);
        }

        mf.Items.Add(new MenuFlyoutSeparator());
        var recent = new MenuFlyoutSubItem { Text = "最近文件" };
        foreach (string path in _cfg.RecentFiles.Take(10))
        {
            string p2 = path;
            recent.Items.Add(Mi(System.IO.Path.GetFileName(path), () => _ = DispatchAsync(() => OpenPathAsync(p2))));
        }
        if (_cfg.RecentFiles.Count == 0) recent.Items.Add(new MenuFlyoutItem { Text = "（无）", IsEnabled = false });
        mf.Items.Add(recent);

        mf.Items.Add(new MenuFlyoutSeparator());
        mf.Items.Add(Mi("新建文档", () => _ = DispatchAsync(NewDocAsync), "Ctrl+N"));
        mf.Items.Add(Mi("打开文件…", () => _ = DispatchAsync(OpenFileDialogAsync), "Ctrl+O"));
        if (_session.Active != null) mf.Items.Add(Mi("关闭当前文档", () => _ = DispatchAsync(CloseActiveAsync), "Ctrl+W"));
        return mf;
    }

    private MenuFlyout BuildAppearanceMenu()
    {
        var mf = new MenuFlyout { MenuFlyoutPresenterStyle = MenuPresenterStyle() };
        AddThemeChoices(mf.Items);
        mf.Items.Add(new MenuFlyoutSeparator());
        mf.Items.Add(ReadingMenu());
        AddReadingSettings(mf.Items);
        return mf;
    }

    private void OnMoreClick(object sender, RoutedEventArgs e)
    {
        ShowMenu(BuildMoreMenu(), MoreBtn);
    }

    private MenuFlyoutItem Mi(string text, Action act, string? key = null)
    {
        var it = new MenuFlyoutItem { Text = text, Foreground = Solid(Theme.Get(_cfg.Theme).Fg) };
        if (!string.IsNullOrEmpty(key)) it.KeyboardAcceleratorTextOverride = key;
        it.Click += (_, _) => act();
        return it;
    }

    private static RadioMenuFlyoutItem Choice(string group, string text, bool selected, Func<Task> apply)
    {
        var it = new RadioMenuFlyoutItem { Text = text, GroupName = group, IsChecked = selected };
        it.Click += async (_, _) => await apply();
        return it;
    }

    private void AddThemeChoices(IList<MenuFlyoutItemBase> items)
    {
        foreach (var theme in Theme.Themes)
            items.Add(Choice("mdv-theme", theme.Name, theme.Id == _cfg.Theme, () => SwitchThemeAsync(theme.Id)));
    }

    private void AddFontChoices(IList<MenuFlyoutItemBase> items)
    {
        foreach (var font in Theme.ReadingFonts)
            items.Add(Choice("mdv-font", font.Name, font.Id == _cfg.ReadingFamily, () => SwitchReadingFontAsync(font.Id)));
    }

    private MenuFlyoutSubItem Sub(string text)
        => new MenuFlyoutSubItem { Text = text, Foreground = Solid(Theme.Get(_cfg.Theme).Fg) };

    private MenuFlyout BuildMoreMenu()
    {
        var mf = new MenuFlyout { MenuFlyoutPresenterStyle = MenuPresenterStyle() };

        var file = Sub("文件");
        file.Items.Add(Mi("打开文件", () => _ = DispatchAsync(OpenFileDialogAsync), "Ctrl+O"));
        file.Items.Add(Mi("新建文档", () => _ = DispatchAsync(NewDocAsync), "Ctrl+N"));
        var recent = new MenuFlyoutSubItem { Text = "最近文件" };
        foreach (string path in _cfg.RecentFiles.Take(10))
        {
            string p = path;
            recent.Items.Add(Mi(System.IO.Path.GetFileName(path), () => _ = DispatchAsync(() => OpenPathAsync(p))));
        }
        if (_cfg.RecentFiles.Count == 0) recent.Items.Add(new MenuFlyoutItem { Text = "（无）", IsEnabled = false });
        else recent.Items.Add(Mi("清除最近文件列表", () => { _cfg.RecentFiles.Clear(); _cfg.Save(); _ = PushUiMetaAsync(); }));
        file.Items.Add(recent);
        file.Items.Add(new MenuFlyoutSeparator());
        file.Items.Add(Mi("保存", () => _ = DispatchAsync(() => SaveActiveAsync(false)), "Ctrl+S"));
        file.Items.Add(Mi("另存为…", () => _ = DispatchAsync(() => SaveActiveAsync(true)), "Ctrl+Shift+S"));
        file.Items.Add(Mi("导出 HTML…", () => _ = DispatchAsync(ExportAsync), "Ctrl+Shift+P"));
        file.Items.Add(new MenuFlyoutSeparator());
        file.Items.Add(Mi("关闭文件", () => _ = DispatchAsync(CloseActiveAsync), "Ctrl+W"));
        file.Items.Add(Mi("退出", Close, "Ctrl+Q"));
        mf.Items.Add(file);

        var edit = Sub("编辑");
        edit.Items.Add(Mi("撤销", () => _ = _bridge?.RunCmdAsync("undo") ?? Task.CompletedTask, "Ctrl+Z"));
        edit.Items.Add(Mi("重做", () => _ = _bridge?.RunCmdAsync("redo") ?? Task.CompletedTask, "Ctrl+Y"));
        edit.Items.Add(new MenuFlyoutSeparator());
        edit.Items.Add(Mi("剪切", () => _ = _bridge?.RunCmdAsync("cut") ?? Task.CompletedTask, "Ctrl+X"));
        edit.Items.Add(Mi("复制", () => _ = _bridge?.RunCmdAsync("copy") ?? Task.CompletedTask, "Ctrl+C"));
        edit.Items.Add(Mi("粘贴", () => _ = _bridge?.RunCmdAsync("paste") ?? Task.CompletedTask, "Ctrl+V"));
        edit.Items.Add(Mi("全选", () => _ = _bridge?.RunCmdAsync("selectAll") ?? Task.CompletedTask, "Ctrl+A"));
        edit.Items.Add(Mi("复制纯文本", () => _ = DispatchAsync(CopyPlainAsync)));
        edit.Items.Add(new MenuFlyoutSeparator());
        edit.Items.Add(Mi("查找 / 替换", () => _ = _bridge?.RunCmdAsync("find") ?? Task.CompletedTask, "Ctrl+F"));
        mf.Items.Add(edit);

        var view = Sub("视图 · 当前文档");
        view.Items.Add(Mi("编辑 ⇄ 阅读", () => _ = _bridge?.ToggleModeAsync() ?? Task.CompletedTask, "F2"));
        view.Items.Add(new MenuFlyoutSeparator());
        view.Items.Add(ReadingMenu());
        view.Items.Add(new MenuFlyoutSeparator());
        view.Items.Add(Mi("切换目录", ToggleToc, "Ctrl+Shift+O"));
        var tocMode = Sub("目录规则");
        tocMode.Items.Add(Choice("mdv-toc", "自动", _cfg.TocMode == "auto", () => SetTocRuleAsync("auto")));
        tocMode.Items.Add(Choice("mdv-toc", "始终显示", _cfg.TocMode == "always", () => SetTocRuleAsync("always")));
        tocMode.Items.Add(Choice("mdv-toc", "始终隐藏", _cfg.TocMode == "never", () => SetTocRuleAsync("never")));
        tocMode.Items.Add(new MenuFlyoutSeparator());
        tocMode.Items.Add(new MenuFlyoutItem { Text = _tocVisible ? "当前：显示" : "当前：隐藏", IsEnabled = false });
        view.Items.Add(tocMode);
        mf.Items.Add(view);

        var app = Sub("外观");
        var themeMenu = Sub("主题");
        AddThemeChoices(themeMenu.Items);
        app.Items.Add(themeMenu);
        AddReadingSettings(app.Items);
        mf.Items.Add(app);

        var help = Sub("帮助");
        help.Items.Add(Mi("快捷键", () => _ = ShowHelpAsync()));
        help.Items.Add(Mi("关于", () => _ = ShowAboutAsync()));
        mf.Items.Add(help);
        return mf;
    }

    private void OnSearchClick(object sender, RoutedEventArgs e)
    {
        if (!_ready || _bridge == null) return;
        Web.Focus(FocusState.Programmatic);
        _ = _bridge.EvalAsync("window.__app.openPalette()");
    }

    private void OnTocClick(object sender, RoutedEventArgs e) => ToggleToc();

    private void ToggleToc()
    {
        if (_ready && _session.Active != null) _ = _bridge?.ToggleTocAsync();
    }

    private void OnThemeClick(object sender, RoutedEventArgs e) => ShowMenu(BuildAppearanceMenu(), ThemeBtn);

    private void OnReadModeClick(object sender, RoutedEventArgs e) => _ = SetPageModeAsync("reader");
    private void OnEditModeClick(object sender, RoutedEventArgs e) => _ = SetPageModeAsync("editor");

    private void OnF2Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (_session.Active != null) _ = _bridge?.ToggleModeAsync() ?? Task.CompletedTask;
    }

    private Task SetPageModeAsync(string mode)
        => _ready && _session.Active != null && _bridge != null
            ? _bridge.ToggleModeAsync(mode) : Task.CompletedTask;

    private async Task SetTocRuleAsync(string mode)
    {
        _cfg.TocMode = mode;
        _cfg.TocVisible = mode != "never";
        _cfg.Save();
        if (_bridge != null) await _bridge.SetTocModeAsync(mode, clearManual: true);
    }

    private static readonly (string Id, string Name)[] Layouts =
    {
        ("auto", "自动"), ("note", "记录"), ("book", "书卷"), ("article", "文章"), ("doc", "项目文档")
    };

    private MenuFlyoutSubItem ReadingMenu()
    {
        var tab = _session.Active;
        var mode = tab?.ReadingMode ?? "auto";
        string label = Layouts.FirstOrDefault(item => item.Id == (mode == "auto" ? tab?.EffectiveLayout : mode)).Name ?? "";
        var menu = Sub("排版 · " + (mode == "auto" ? "自动" + (label.Length > 0 ? "（" + label + "）" : "") : label));
        menu.IsEnabled = tab?.Loaded == true;
        foreach (var item in Layouts)
            menu.Items.Add(Choice("mdv-reading", item.Name, item.Id == mode, () =>
                tab == _session.Active ? SetReadingModeAsync(item.Id) : Task.CompletedTask));
        return menu;
    }

    private void AddReadingSettings(IList<MenuFlyoutItemBase> items)
    {
        var font = Sub("阅读字体 · " + Theme.ReadingFont(_cfg.ReadingFamily).Name);
        AddFontChoices(font.Items);
        items.Add(font);
        void AddSteps(string name, int current, string low, string high, Action<int> set)
        {
            string[] levels = { low, "默认", high };
            var menu = Sub(name + " · " + levels[current + 1]);
            foreach (int step in new[] { -1, 0, 1 })
                menu.Items.Add(Choice("mdv-" + name, levels[step + 1], current == step, async () =>
                {
                    set(step);
                    _cfg.Save();
                    await PushUiMetaAsync();
                }));
            items.Add(menu);
        }
        AddSteps("阅读字号", _cfg.ReadingSize, "小", "大", v => _cfg.ReadingSize = v);
        AddSteps("行距", _cfg.ReadingLeading, "紧凑", "宽松", v => _cfg.ReadingLeading = v);
        AddSteps("段距", _cfg.ReadingGap, "紧凑", "宽松", v => _cfg.ReadingGap = v);
        var split = new ToggleMenuFlyoutItem { Text = "记录长段分段显示", IsChecked = _cfg.SplitNotes };
        split.Click += async (_, _) =>
        {
            _cfg.SplitNotes = split.IsChecked;
            _cfg.Save();
            await PushUiMetaAsync();
        };
        items.Add(split);
    }

    private async Task SetReadingModeAsync(string mode)
    {
        if (_session.Active is not { Loaded: true } tab || !AppConfig.IsReadingMode(mode)) return;
        tab.ReadingMode = mode;
        _cfg.RememberMode(tab.Path, mode);
        if (tab.Path != null) _cfg.Save();
        if (_bridge != null) await _bridge.SetReadingModeAsync(mode, tab.Seq);
    }

    private void UpdateHeader()
    {
        var tab = _session.Active;
        BrandText.Visibility = tab == null ? Visibility.Visible : Visibility.Collapsed;
        DocHost.Visibility = tab == null ? Visibility.Collapsed : Visibility.Visible;
        ModeSwitchBorder.Visibility = tab == null ? Visibility.Collapsed : Visibility.Visible;
        TocBtn.Visibility = tab == null ? Visibility.Collapsed : Visibility.Visible;
        if (tab != null)
        {
            DocName.Text = tab.Name;
            DocCount.Text = $"{_session.Tabs.Count} 个标签";
            DirtyDot.Visibility = tab.Dirty ? Visibility.Visible : Visibility.Collapsed;
        }
        UpdateHeaderButtons();
    }

    private void ApplyHeaderState(JsonElement state)
    {
        if (!state.TryGetProperty("activeId", out var id) || id.ValueKind != JsonValueKind.Number ||
            !id.TryGetInt32(out int seq) || seq != _session.Active?.Seq ||
            !state.TryGetProperty("mode", out var mode) || mode.GetString() is not string actual ||
            actual is not ("reader" or "editor") ||
            !state.TryGetProperty("tocVisible", out var toc) ||
            toc.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return;

        if (actual == "reader" && state.TryGetProperty("layout", out var layout) &&
            layout.ValueKind == JsonValueKind.String && AppConfig.IsReadingMode(layout.GetString()))
            _session.Active!.EffectiveLayout = layout.GetString();
        bool sameTab = _headerTab == seq;
        bool move = sameTab && actual != _pageMode;
        if (sameTab && !move && _tocVisible == toc.GetBoolean()) return;
        _headerTab = seq;
        _pageMode = actual;
        _tocVisible = toc.GetBoolean();
        UpdateHeaderButtons(move);
    }

    private void UpdateHeaderButtons(bool animateMode = false)
    {
        var t = Theme.Get(_cfg.Theme);
        bool reading = _pageMode != "editor";
        // 底块始终在第一列。只平移合成层，不让两个按钮重新分配布局。
        float target = reading ? 0 : (float)ModeSwitchGrid.ColumnDefinitions[0].Width.Value;
        if (ModeActiveBg.Translation.X != target)
        {
            if (animateMode && ModeActiveBg.IsLoaded && _uiSettings.AnimationsEnabled)
                ModeActiveBg.TranslationTransition ??= new Vector3Transition { Duration = TimeSpan.FromMilliseconds(167) };
            else
                ModeActiveBg.TranslationTransition = null;
            ModeActiveBg.Translation = new System.Numerics.Vector3(target, 0, 0);
        }
        ModeActiveBg.Background = Solid(t.ToolbarBtnBg);
        ReadBtn.Foreground = Solid(reading ? t.Fg : t.Muted);
        EditBtn.Foreground = Solid(!reading ? t.Fg : t.Muted);
        ReadBtn.FontWeight = reading ? FontWeights.SemiBold : FontWeights.Normal;
        EditBtn.FontWeight = !reading ? FontWeights.SemiBold : FontWeights.Normal;
        AutomationProperties.SetItemStatus(ReadBtn, reading ? "当前模式" : "");
        AutomationProperties.SetItemStatus(EditBtn, reading ? "" : "当前模式");
        AutomationProperties.SetItemStatus(TocBtn, _tocVisible ? "已展开" : "已收起");
        TocBtn.Background = _tocVisible ? Solid(t.ToolbarBtnBg) : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        TocBtn.Foreground = _tocVisible ? Solid(t.Accent) : Solid(t.Fg);
        ThemeDot.Fill = Solid(t.Accent);
    }

    private void UpdateHeaderInsets()
    {
        try { Header.Padding = new Thickness(12, 0, AppWindow.TitleBar.RightInset + 12, 0); } catch { }
    }

    private async Task SwitchThemeAsync(string themeId)
    {
        _cfg.Theme = themeId;
        _cfg.Save();
        ApplyShellColors(themeId);
        if (_bridge != null)
        {
            await _bridge.SetThemeAsync(Theme.CssVars(themeId));
            await PushUiMetaAsync();
        }
        UpdateStatusRight();
    }

    private async Task SwitchReadingFontAsync(string fontId)
    {
        _cfg.ReadingFamily = fontId;
        _cfg.Save();
        if (_bridge != null)
        {
            await _bridge.SetUIMetaAsync(new Dictionary<string, object?>
            {
                ["readingFont"] = fontId,
                ["readingFontCss"] = Theme.ReadingFont(fontId).Css,
                ["readingFonts"] = Theme.ReadingFonts.Select(f => new { id = f.Id, name = f.Name }).ToArray(),
            });
        }
    }

    private void ApplyShellColors(string themeId)
    {
        var t = Theme.Get(themeId);
        RootGrid.RequestedTheme = t.Dark ? ElementTheme.Dark : ElementTheme.Light;
        RootGrid.Background = Solid(t.Bg);
        Header.Background = Solid(t.Bg);
        StatusBarBg.Background = Solid(t.Panel);
        StatusBarBg.BorderBrush = Solid(t.Divider);
        DocPillBg.Background = Solid(t.Panel);
        ModeSwitchBorder.Background = Solid(t.Panel);
        var fg = Solid(t.Fg);
        var low = Solid(t.Muted);
        BrandText.Foreground = fg;
        DocName.Foreground = fg;
        DocCount.Foreground = low;
        foreach (var b in new[] { SearchBtn, TocBtn, ThemeBtn, MoreBtn }) b.Foreground = fg;
        StatusLeft.Foreground = low; StatusMid.Foreground = low; StatusRight.Foreground = low;
        ThemeDot.Fill = Solid(t.Accent);
        try
        {
            var tb = AppWindow.TitleBar;
            tb.BackgroundColor = Solid(t.Bg).Color;
            tb.ForegroundColor = Solid(t.Fg).Color;
            tb.ButtonBackgroundColor = Microsoft.UI.Colors.Transparent;
            tb.ButtonForegroundColor = Solid(t.Fg).Color;
            tb.ButtonHoverBackgroundColor = Solid(t.QuoteBg).Color;
            tb.ButtonHoverForegroundColor = Solid(t.Fg).Color;
        }
        catch { }
        UpdateHeaderButtons();
    }

    private void OnWindowDragOver(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        e.AcceptedOperation = DataPackageOperation.Copy;
        try
        {
            e.DragUIOverride.Caption = "用 MD Viewer 打开";
            e.DragUIOverride.IsCaptionVisible = true;
        }
        catch { }
        _ = _bridge?.EvalAsync("(function(){var s=document.getElementById('start');if(s)s.classList.add('drag');})()");
    }

    private async void OnWindowDrop(object sender, DragEventArgs e)
    {
        _ = _bridge?.EvalAsync("(function(){var s=document.getElementById('start');if(s)s.classList.remove('drag');})()");
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        try
        {
            var items = await e.DataView.GetStorageItemsAsync();
            var files = items.OfType<StorageFile>().ToList();
            var file = files.FirstOrDefault(f => FileKind.Supports(f.Path)) ?? files.FirstOrDefault();
            if (file != null) await DispatchAsync(() => OpenPathAsync(file.Path));
        }
        catch (Exception ex) { AppPaths.LogError(ex); }
    }

    private static SolidColorBrush Solid(string hex)
    {
        string h = hex.TrimStart('#');
        if (h.Length == 6)
        {
            byte r = Convert.ToByte(h.Substring(0, 2), 16);
            byte g = Convert.ToByte(h.Substring(2, 2), 16);
            byte b = Convert.ToByte(h.Substring(4, 2), 16);
            return new SolidColorBrush(Color.FromArgb(255, r, g, b));
        }
        return new SolidColorBrush(Colors.Black);
    }

    // ------------------------------------------------------------ 状态栏 / 对话框

    private async Task ShowToastAsync(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        int token = ++_tempToken;
        StatusRight.Text = text;
        await Task.Delay(2000);
        if (token == _tempToken && !_closed) UpdateStatusRight();
    }

    private async Task ShowDialogAsync(string title, string message)
    {
        var dlg = new ContentDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            CloseButtonText = "确定",
        };
        ApplyDialogTheme(dlg);
        try { await dlg.ShowAsync(); } catch { }
    }

    private Task ShowHelpAsync() => ShowDialogAsync("快捷键",
        "Ctrl+O 打开　Ctrl+N 新建　Ctrl+S 保存　Ctrl+Shift+S 另存为\n" +
        "Ctrl+W 关闭文件　Ctrl+Q 退出　Ctrl+K 命令面板\n" +
        "Ctrl+F / Ctrl+H 查找替换　F2 编辑 ⇄ 阅读\n" +
        "Ctrl+Shift+O 目录　Ctrl+← / → 上一章 / 下一章　Ctrl+Shift+P 导出 HTML");

    private Task ShowAboutAsync() => ShowDialogAsync("关于 MD Viewer",
        "MD Viewer\n本地 Markdown / 纯文本阅读与写作\nWinUI 3 原生外壳 + WebView2 页面");

    // ------------------------------------------------------------ 剪贴板

    private void SetClipboard(string text)
    {
        try
        {
            var dp = new DataPackage();
            dp.SetText(text);
            Clipboard.SetContent(dp);
            Clipboard.Flush();
        }
        catch { }
    }

    private async Task PasteClipboardAsync()
    {
        try
        {
            var content = Clipboard.GetContent();
            if (content.Contains(StandardDataFormats.Text))
            {
                string text = await content.GetTextAsync();
                if (_bridge != null) await _bridge.InsertTextAsync(text);
            }
        }
        catch { }
    }

    private void UpdateTitle()
    {
        var tab = _session.Active;
        Title = tab == null ? "MD Viewer" : $"{tab.Name}{(tab.Dirty ? " *" : "")} - MD Viewer";
        UpdateHeader();
    }

    private void UpdateStatusRight()
    {
        var tab = _session.Active;
        string left = tab == null ? "" : (tab.Encoding == "utf-8-sig" ? "UTF-8 BOM" : tab.Encoding.ToUpperInvariant());
        StatusRight.Text = string.IsNullOrEmpty(left)
            ? $"{Theme.Get(_cfg.Theme).Name} | MD Viewer"
            : $"{left} | {Theme.Get(_cfg.Theme).Name}";
    }

    private void OnWebMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        // 轻量状态立即推送。文件操作等业务事件继续由完整的 __drain 顺序处理。
        try
        {
            string? text = e.TryGetWebMessageAsString();
            if (string.IsNullOrEmpty(text)) return;
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return;
            if (!root.TryGetProperty("events", out var events)) return;
            ApplyHeaderState(root);
            if (root.TryGetProperty("activeId", out var id) && id.ValueKind == JsonValueKind.Number &&
                id.GetInt32() == _session.Active?.Seq)
            {
                if (root.TryGetProperty("stats", out var stats) && stats.ValueKind == JsonValueKind.Object)
                {
                    StatusLeft.Text = $"{stats.GetProperty("chars")} 字 · {stats.GetProperty("words")} 词";
                    StatusMid.Text = $"{stats.GetProperty("line")}:{stats.GetProperty("col")}";
                }
                if (root.TryGetProperty("section", out var sec) && sec.ValueKind == JsonValueKind.Object)
                {
                    string section = $"{sec.GetProperty("volume")} {sec.GetProperty("chapter")}".Trim();
                    StatusMid.Text = (section.Length > 0 ? section + "　·　" : "") + $"{sec.GetProperty("percent")}%";
                }
            }
            foreach (var entry in events.EnumerateArray())
            {
                if (entry.GetProperty("type").GetString() == "docChanged") MarkChanged(entry);
                else
                {
                    var evt = entry.Clone();
                    _ = DispatchAsync(() => HandleEventAsync(evt));
                }
            }
        }
        catch (Exception ex) { AppPaths.LogError(ex); }
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        _closed = true;
        _autoTimer?.Stop();
        try
        {
            var size = AppWindow.Size;
            _cfg.Width = size.Width;
            _cfg.Height = size.Height;
            var (tabs, active) = _session.ToConfig();
            _cfg.SessionOpenTabs = tabs;
            _cfg.SessionActiveTab = active;
            _cfg.Save();
        }
        catch { }
    }
}
