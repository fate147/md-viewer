using System;
using System.IO;
using System.Text;

namespace MdViewer.Shell.Core;

/// <summary>文件读写与编码探测（20-装载与标签/02「探测顺序」「回写必须沿用原编码」）。</summary>
public static class EncodingIo
{
    public static readonly string[] Encodings = { "utf-8-sig", "utf-8", "gbk" };

    public static (string Text, string Encoding, long ByteLength) Read(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return (new UTF8Encoding(false, true).GetString(bytes, 3, bytes.Length - 3), "utf-8-sig", bytes.LongLength);

        try
        {
            return (new UTF8Encoding(false, true).GetString(bytes), "utf-8", bytes.LongLength);
        }
        catch (DecoderFallbackException) { }

        try
        {
            return (Gbk().GetString(bytes), "gbk", bytes.LongLength);
        }
        catch (DecoderFallbackException) { }

        throw new InvalidDataException("无法识别为文本文件");
    }

    private static Encoding Gbk() => Encoding.GetEncoding(936,
        EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

    /// <summary>原子写入：同目录临时文件 + 替换；utf-8-sig 保留 BOM。</summary>
    public static void Write(string path, string text, string encoding)
    {
        Encoding enc = encoding switch
        {
            "utf-8-sig" => new UTF8Encoding(true),
            "gbk" => Gbk(),
            _ => new UTF8Encoding(false),
        };
        string dir = Path.GetDirectoryName(path) ?? ".";
        Directory.CreateDirectory(dir);
        string tmp = Path.Combine(dir, ".mdv-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.WriteAllText(tmp, text, enc);
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            try { File.Delete(tmp); } catch { }
            throw;
        }
    }
}
