using System;
using System.Buffers;
using System.Text.Json;
using System.Text;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Controls;
using MdViewer.Shell.Core;

namespace MdViewer.Shell.Bridge;

/// <summary>桥客户端（30-数据与契约/00）：下行经脚本调用 window.__app.*，_CHUNK=100000。</summary>
public sealed class BridgeClient
{
    private const int Chunk = 100_000;
    private readonly WebView2 _web;

    public BridgeClient(WebView2 web) => _web = web;

    public async Task<string> EvalAsync(string script) => await _web.ExecuteScriptAsync(script);

    // 普通汉字直接传入脚本，仍然转义引号、控制符和脚本敏感字符。
    private static readonly JsonSerializerOptions ScriptJson = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All)
    };
    private static string Js(object value) => JsonSerializer.Serialize(value, ScriptJson);

    public Task SetUIMetaAsync(object meta)
        => EvalAsync($"window.__app.setUIMeta({Js(meta)})");

    public Task SetThemeAsync(System.Collections.Generic.Dictionary<string, string> vars)
        => EvalAsync($"window.__app.setTheme({Js(vars)})");

    public Task SetFontAsync(int size, string family)
        => EvalAsync($"window.__app.setFont({size},{Js(family)})");

    public Task SetReadingModeAsync(string mode, int? seq = null)
        => EvalAsync($"window.__app.setReadingMode({Js(mode)},{seq?.ToString() ?? "null"})");

    public Task InitTocVisibleAsync(bool visible)
        => EvalAsync($"window.__app.initTocVisible({Js(visible)})");

    public Task ToggleTocAsync() => EvalAsync("window.__app.toggleToc()");

    public Task SetTocModeAsync(string mode, bool clearManual = false)
        => EvalAsync($"window.__app.setTocMode({Js(mode)},{Js(clearManual)})");

    public Task ToggleModeAsync(string? target = null)
        => EvalAsync(target == null ? "window.__app.toggleMode()" : $"window.__app.toggleMode({Js(target)})");

    public Task RunCmdAsync(string name) => EvalAsync($"window.__app.runCmd({Js(name)})");

    public async Task<bool> ConfirmSavedAsync(int seq, int revision) =>
        await EvalAsync($"window.__app.setDirty({seq},false,{revision})") == "true";

    public Task ActivateTabAsync(int seq) => EvalAsync($"window.__app.activateTab({seq})");

    public Task SetTabsAsync(System.Collections.Generic.IEnumerable<TabState> tabs, int activeSeq)
    {
        var list = new System.Collections.Generic.List<object>();
        foreach (var t in tabs)
            list.Add(new { id = t.Seq, name = t.Name, active = t.Seq == activeSeq });
        return EvalAsync($"window.__app.setTabs({Js(list)})");
    }

    public async Task OpenDocAsync(TabState tab, string text)
    {
        var meta = new
        {
            kind = tab.Kind,
            readingMode = tab.ReadingMode,
            name = tab.Name,
            baseDir = tab.Path == null ? "" : System.IO.Path.GetDirectoryName(tab.Path) ?? "",
            path = tab.Path ?? "",
            size = tab.Path == null ? 0L : tab.ByteLength,
            length = text.Length,
        };
        await EvalAsync($"window.__app.openDoc({tab.Seq},{Js(meta)})");
        if (text.Length != 0)
        {
            // 直接把原文切片转义到可重用缓冲区，避免每片创建子串和中间 JSON 字符串。
            const string prefix = "window.__app.pushChunk(\"";
            var encoder = ScriptJson.Encoder!;
            int capacity = prefix.Length + Math.Min(Chunk, text.Length) * encoder.MaxOutputCharactersPerInputCharacter + 2;
            char[] buffer = ArrayPool<char>.Shared.Rent(capacity);
            try
            {
                prefix.CopyTo(0, buffer, 0, prefix.Length);
                for (int i = 0; i < text.Length;)
                {
                    int count = Math.Min(Chunk, text.Length - i);
                    if (i + count < text.Length && char.IsHighSurrogate(text[i + count - 1])) count--;
                    var status = encoder.Encode(text.AsSpan(i, count), buffer.AsSpan(prefix.Length),
                        out int consumed, out int written);
                    if (status != OperationStatus.Done || consumed != count)
                        throw new System.IO.InvalidDataException("文档分片编码失败");
                    int end = prefix.Length + written;
                    buffer[end] = '"';
                    buffer[end + 1] = ')';
                    await EvalAsync(new string(buffer, 0, end + 2));
                    i += count;
                }
            }
            finally { ArrayPool<char>.Shared.Return(buffer, clearArray: true); }
        }
        if (await EvalAsync($"window.__app.commitDoc({tab.Seq})") != "true")
            throw new System.IO.InvalidDataException("文档传输未完成");
    }

    private readonly System.Threading.SemaphoreSlim _reads = new(1, 1);

    private async Task<string> ReadJsonAsync(string script)
    {
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                string raw = await EvalAsync(script).WaitAsync(System.TimeSpan.FromSeconds(5));
                return JsonSerializer.Deserialize<string>(raw)
                    ?? throw new System.IO.InvalidDataException("文档已变化，请重新保存");
            }
            catch (System.TimeoutException) when (attempt < 2) { }
        }
    }

    // 同一时刻只拉取一份正文，编辑版本变化时放弃不完整的快照。
    public async Task<(string Text, int Revision)> ReadSnapshotAsync(int seq)
    {
        await _reads.WaitAsync();
        try
        {
            using var doc = JsonDocument.Parse(await ReadJsonAsync($"window.__getTextMeta({seq})"));
            int len = doc.RootElement.GetProperty("len").GetInt32();
            int rev = doc.RootElement.GetProperty("rev").GetInt32();
            var sb = new StringBuilder(len);
            while (sb.Length < len)
            {
                int start = sb.Length;
                int end = start + System.Math.Min(Chunk, len - start);
                string part = await ReadJsonAsync($"window.__getTextChunk({seq},{start},{end},{rev})");
                int missing = end - start - part.Length;
                if (part.Length == 0 || (missing != 0 && !(missing == 1 && end < len)))
                    throw new System.IO.InvalidDataException("文档分片读取失败");
                sb.Append(part);
            }
            return (sb.ToString(), rev);
        }
        finally { _reads.Release(); }
    }

    public async Task<string> GetTextAsync(int seq) => (await ReadSnapshotAsync(seq)).Text;

    public Task InsertTextAsync(string text) => EvalAsync($"window.__app.insertText({Js(text)})");
}
