using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MdViewer.Shell.Core;

namespace MdViewer.Shell;

public sealed partial class MainWindow
{
    private async Task CheckLayoutAsync(Dictionary<string, object?> result)
    {
        if (_cfg.AutoSave || _session.Active is not { Loaded: true, Path: not null } tab ||
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MDV_CONFIG_PATH")))
            throw new InvalidOperationException("需要关闭自动保存并指定隔离配置");
        var bridge = _bridge!;
        string original = await bridge.GetTextAsync(tab.Seq);
        async Task Check(string expr)
        {
            if (await bridge.EvalAsync("Boolean(" + expr + ")") != "true") throw new InvalidDataException(expr);
        }
        var expected = Path.GetFileNameWithoutExtension(tab.Name) switch
        {
            "spoken" => "note", "novel" => "book", "project" => "doc", _ => "article"
        };
        const string layout = "document.getElementById('reader').dataset.layout";
        await Check($"{layout} === '{expected}'");
        await Check("__app.detectLayout('# 日常随笔\\n\\n今天给朋友写了一封信。\\n```js\\nlet a = 1;\\n```', 'markdown', '随笔.md') === 'article'");
        await Check("__app.detectLayout('最近我觉得，写几句很有用。\\n然后我就接着记了几行。', 'markdown', '随手记.md') === 'note'");
        if (expected == "note")
        {
            await Check("document.querySelector('.record-meta') && document.querySelector('.record-part')");
            await Check("Array.from(document.fonts).some(f=>f.family.includes('LXGW WenKai App') && f.status==='loaded')");
            result["fontLoaded"] = true;
        }
        if (expected == "book") await Check("document.querySelector('[data-kind=chapter]') && document.querySelector('.indented')");
        if (expected == "article") await Check("document.querySelector('.byline') && document.querySelector('.abstract')");
        if (expected == "doc") await Check("document.querySelector('.table-wrap') && document.querySelector('.code-wrap')");
        if (tab.Kind == "text") await Check("Array.from(document.querySelectorAll('pre.plain-text'),p=>p.textContent).join('') === __app.readerDocument().raw");
        await bridge.EvalAsync("document.getElementById('reader').scrollTop = 550");
        await Task.Delay(80);
        await bridge.EvalAsync("""
            (() => {
              const r = document.getElementById('reader'), rect = r.getBoundingClientRect();
              window.testAnchor = document.caretRangeFromPoint(rect.left + rect.width * .43, rect.top + 65);
              window.testY = testAnchor.getBoundingClientRect().top;
            })()
            """);
        foreach (string mode in new[] { "doc", "article", "note", "book", "auto" })
        {
            await SetReadingModeAsync(mode);
            await Task.Delay(70);
            await Check($"{layout} === '{(mode == "auto" ? expected : mode)}'");
            var cfg = AppConfig.Load();
            if (cfg.ModeFor(tab.Path.ToUpperInvariant()) != mode || cfg.ModeFor(tab.Path + ".other") != "auto")
                throw new InvalidDataException("单文件排版持久化失败");
        }
        result["anchorDrift"] = await bridge.EvalAsync("testAnchor.getBoundingClientRect().top - testY");
        await Check("Math.abs(testAnchor.getBoundingClientRect().top - testY) <= 2");
        _cfg.ReadingSize = _cfg.ReadingGap = _cfg.ReadingLeading = 1;
        _cfg.SplitNotes = true;
        _cfg.Save();
        await PushUiMetaAsync();
        await Check("document.getElementById('reader').classList.contains('split-notes')");
        await Check($"getComputedStyle(document.getElementById('reader')).fontSize === '{(expected == "doc" ? 19 : expected == "book" ? 22 : 21)}px'");
        if (expected == "note") await Check("getComputedStyle(document.querySelector('.record-part'),'::after').display === 'block'");
        if (original != await bridge.GetTextAsync(tab.Seq) || tab.Dirty)
            throw new InvalidDataException("改变排版后原文变化");
        string manual = expected == "note" ? "article" : "note";
        await SetReadingModeAsync(manual);
        await CloseTabAsync(tab.Seq);
        await OpenPathAsync(tab.Path);
        await Check($"{layout} === '{manual}'");
        await SetReadingModeAsync("auto");
        await Check($"{layout} === '{expected}'");
        result["reopen"] = "PASS";
        result["interactionChecks"] = "PASS";
    }

    private async Task CheckChaptersAsync(Dictionary<string, object?> result)
    {
        var bridge = _bridge!;
        string count = await bridge.EvalAsync("__app.ensureOutline().length");
        if (!int.TryParse(count, out int chapters) || chapters == 0)
            throw new InvalidDataException("没有识别到测试章节");
        result["chapters"] = chapters;
        foreach (int index in new[] { chapters - 1, chapters / 2, 0 })
        {
            string entry = $"__app.ensureOutline()[{index}]";
            if (await bridge.EvalAsync($"__app.scrollToHeading({entry}.id)") != "true")
                throw new InvalidDataException($"无法跳到章节 {index}");
            await Task.Delay(200);
            if (await bridge.EvalAsync($"__app.currentSection().chapterId === {entry}.id") != "true")
                throw new InvalidDataException($"跳转偏移 {index}：" + await bridge.EvalAsync("__app.currentSection()"));
        }
        result["interactionChecks"] = "PASS";
    }

    // 只用于隔离样本。关闭自动保存，只允许在结果目录新建副本。
    private async Task CheckReadingAsync(Dictionary<string, object?> result, string outPath)
    {
        if (_cfg.AutoSave || _session.Active is not { Loaded: true, Path: not null } first ||
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MDV_CONFIG_PATH")))
            throw new InvalidOperationException("需要独立配置、测试文档并关闭自动保存");
        var bridge = _bridge!;
        string target = Path.Combine(Path.GetDirectoryName(outPath)!, "edited.md");
        if (File.Exists(target)) throw new IOException("测试副本已存在");

        static void Require(bool ok, string name)
        {
            if (!ok) throw new InvalidOperationException(name);
        }

        async Task CheckPage(string expr)
        {
            Require(await bridge.EvalAsync("Boolean(" + expr + ")") == "true", expr);
        }

        Require(BuildDocMenu().Items.Count > 0 && BuildAppearanceMenu().Items.Count > 0 &&
                BuildMoreMenu().Items.Count > 0, "菜单");
        await CheckPage("!__app.view && document.querySelector('#reader strong')");
        string original = await bridge.GetTextAsync(first.Seq);
        await bridge.ToggleModeAsync("editor");
        await CheckPage("__app.view && __app.debugDoc().mode === 'editor'");
        await bridge.EvalAsync("__app.view.dispatch({selection:{anchor:0}});__app.insertText('试写 abc-123 ');");
        await Task.Delay(150);
        Require(first.Dirty, "修改状态");
        result["editStats"] = StatusLeft.Text;
        await CheckPage($"__getTextChunk({first.Seq},0,1,0) === null");
        Require(StatusLeft.Text == "44 字 · 19 词", "增量字数统计");
        string edited = "试写 abc-123 " + original;
        await OpenPathAsync(first.Path);
        Require(await bridge.GetTextAsync(first.Seq) == edited, "重复打开保护");
        await bridge.ToggleModeAsync("reader");
        await SetReadingModeAsync("book");
        var next = _session.Tabs.First(t => !t.Loaded);
        await bridge.EvalAsync($"document.querySelector('.tab[data-id=\"{next.Seq}\"]').click()");
        for (int n = 0; n < 100 && !next.Loaded; n++) await Task.Delay(50);
        Require(_session.Active == next && next.Loaded, "按需装载");
        await CheckPage("__app.debugDoc().kind === 'text' && document.querySelector('pre.plain-text')");
        await CheckPage("__app.readerDocument().readingMode === 'auto'");
        await SetReadingModeAsync("doc");
        await bridge.EvalAsync("window.__firstIndex=__app.ensureOutline(); document.getElementById('reader').scrollTop=4000");
        await Task.Delay(250);
        await CheckPage("__firstIndex.length === 0 && __firstIndex === __app.ensureOutline() && document.getElementById('reader').scrollTop > 0");
        await bridge.ToggleModeAsync("editor");
        await CheckPage("__app.debugDoc().mode === 'reader'");
        var timer = Stopwatch.StartNew();
        await ActivateTabAsync(first.Seq);
        result["returnMs"] = timer.ElapsedMilliseconds;
        await CheckPage("document.getElementById('reader').dataset.layout === 'book'");
        await CheckPage("__app.debugDoc().kind === 'markdown' && document.getElementById('reader').textContent.includes('试写')");
        await SaveDocumentAsync(first, target);
        Require(!first.Dirty && await File.ReadAllTextAsync(target) == edited, "保存一致性");
        // 自动保存只允许写上面生成的副本，不动装载样本及其它标签。
        Require(_session.Tabs.All(t => t == first || !t.Dirty) && _autoTimer?.IsEnabled == false, "空闲计时器");
        string source = first.Path;
        first.Path = target;
        _cfg.AutoSave = true;
        try
        {
            await bridge.ToggleModeAsync("editor");
            await bridge.EvalAsync("__app.view.dispatch({selection:{anchor:0}});__app.insertText('自动保存 ');");
            await Task.Delay(150);
            Require(first.Dirty && _autoTimer?.IsEnabled == true, "启动自动保存");
            for (int n = 0; n < 100 && first.Dirty; n++) await Task.Delay(50);
            Require(!first.Dirty && _autoTimer?.IsEnabled == false &&
                    await File.ReadAllTextAsync(target) == "自动保存 " + edited, "自动保存一致性");
            result["autoSave"] = "PASS";
        }
        finally
        {
            _cfg.AutoSave = false;
            first.Path = source;
            UpdateAutoSaveTimer();
        }
        await CloseTabAsync(first.Seq);
        Require(_session.Active == next, "关闭后激活");
        result["interactionChecks"] = "PASS";
    }
}
