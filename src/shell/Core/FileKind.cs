using System.IO;

namespace MdViewer.Shell.Core;

/// <summary>文件类型判定（00-总纲/01「文档类型」：kind ∈ markdown | text）。</summary>
public static class FileKind
{
    public static readonly string[] Extensions = { ".md", ".txt" };

    public static bool Supports(string path) =>
        System.Array.Exists(Extensions, ext =>
            string.Equals(Path.GetExtension(path), ext, System.StringComparison.OrdinalIgnoreCase));

    public static string Detect(string path)
    {
        if (!Supports(path)) throw new InvalidDataException("仅支持 .md 和 .txt 文件");
        return Path.GetExtension(path).Equals(".md", System.StringComparison.OrdinalIgnoreCase)
            ? "markdown" : "text";
    }
}
