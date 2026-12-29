using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MdViewer.Shell.Services;

/// <summary>单实例：命名互斥体判定 + 命名管道把文件参数转交给首个实例（50-用户流程/00「单实例」）。</summary>
public static class SingleInstance
{
    private const string MutexName = "Local\\MDViewer.SingleInstance";
    private const string PipeName = "MDViewer.SingleInstance.Pipe";

    private static Mutex? _mutex;
    private static CancellationTokenSource? _cts;

    /// <summary>返回 true 表示本进程是主实例；false 表示已有实例（参数已转交，本进程应退出）。</summary>
    public static bool IsPrimary()
    {
        _mutex = new Mutex(true, MutexName, out bool createdNew);
        if (createdNew) return true;

        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(800);
            string arg = Environment.GetCommandLineArgs().Skip(1).FirstOrDefault(File.Exists) ?? "";
            using var writer = new StreamWriter(client);
            writer.WriteLine(arg);
            writer.Flush();
        }
        catch { }
        try { _mutex.Dispose(); } catch { }
        _mutex = null;
        return false;
    }

    public static void Listen(Action<string> onPath)
    {
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _ = Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    using var server = new NamedPipeServerStream(
                        PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                    await server.WaitForConnectionAsync(token);
                    using var reader = new StreamReader(server);
                    string? line = await reader.ReadLineAsync();
                    if (!string.IsNullOrWhiteSpace(line)) onPath(line!);
                }
                catch (OperationCanceledException) { break; }
                catch { await Task.Delay(200, token); }
            }
        }, token);
    }

    public static void Stop()
    {
        try { _cts?.Cancel(); } catch { }
        try { _mutex?.ReleaseMutex(); } catch { }
        try { _mutex?.Dispose(); } catch { }
    }
}
