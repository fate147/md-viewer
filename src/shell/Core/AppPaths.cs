using System;
using System.IO;

namespace MdViewer.Shell.Core;

/// <summary>应用路径（相对定位，仓库内不写绝对路径，见 10-架构/01「仓库纪律」）。</summary>
public static class AppPaths
{
    /// <summary>项目根：从 exe 目录向上找含 src/assets/app.html 的目录；打包后回退 exe 目录。</summary>
    public static string BaseDir { get; } = FindBaseDir();

    public static string AssetsDir
    {
        get
        {
            string dev = Path.Combine(BaseDir, "src", "assets");
            if (File.Exists(Path.Combine(dev, "app.html"))) return dev;
            return Path.Combine(AppContext.BaseDirectory, "assets");
        }
    }
    public static string ConfigPath
    {
        get
        {
            string? over = Environment.GetEnvironmentVariable("MDV_CONFIG_PATH");
            return string.IsNullOrEmpty(over) ? Path.Combine(BaseDir, ".md-viewer-config.json") : over;
        }
    }
    public static string ErrorLogPath => Path.Combine(BaseDir, "md-viewer-error.log");

    private static string FindBaseDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 10 && dir != null; i++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src", "assets", "app.html")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return AppContext.BaseDirectory;
    }

    public static void LogError(Exception ex)
    {
        try
        {
            File.AppendAllText(ErrorLogPath,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex.GetType().FullName}: {ex.Message}\n{ex}\n\n",
                System.Text.Encoding.UTF8);
        }
        catch { /* 落盘失败不掩盖原始错误 */ }
    }
}
