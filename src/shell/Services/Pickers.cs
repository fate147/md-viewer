using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace MdViewer.Shell.Services;

/// <summary>系统文件选择器（WinUI 3 需关联窗口句柄）。</summary>
public static class Pickers
{
    private static void Init(object picker, Window window)
    {
        nint hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
    }

    public static async Task<string?> OpenTextFileAsync(Window window)
    {
        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            ViewMode = PickerViewMode.List,
        };
        foreach (string ext in Core.FileKind.Extensions) picker.FileTypeFilter.Add(ext);
        Init(picker, window);
        StorageFile? file = await picker.PickSingleFileAsync();
        return file?.Path;
    }

    public static async Task<string?> SaveTextAsync(Window window, string suggestedName, string kind)
    {
        var picker = new FileSavePicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            SuggestedFileName = System.IO.Path.GetFileNameWithoutExtension(suggestedName),
        };
        string ext = kind == "markdown" ? ".md" : ".txt";
        picker.FileTypeChoices.Add(kind == "markdown" ? "Markdown" : "纯文本", new List<string> { ext });
        Init(picker, window);
        StorageFile? file = await picker.PickSaveFileAsync();
        return file?.Path;
    }

    public static async Task<string?> SaveHtmlAsync(Window window, string suggestedName)
    {
        var picker = new FileSavePicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            SuggestedFileName = System.IO.Path.GetFileNameWithoutExtension(suggestedName),
        };
        picker.FileTypeChoices.Add("HTML", new List<string> { ".html" });
        Init(picker, window);
        StorageFile? file = await picker.PickSaveFileAsync();
        return file?.Path;
    }
}
