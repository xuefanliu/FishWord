using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;

namespace FishWord.Updater;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Log($"Main 开始, args={args.Length}: {string.Join(" | ", args)}");
        if (args.Length < 3)
        {
            Log("args<3 直接返回");
            return;
        }
        string assetUrl = args[0];
        string tag = args[1];
        string mainExe = args[2];

        var app = new Application();
        Log("Application 已创建");
        var win = new UpdaterWindow();
        Log("UpdaterWindow 已创建");
        win.SetStatus($"正在下载 FishWord {tag} ...");
        win.Loaded += async (_, _) =>
        {
            Log("Loaded 触发，开始 RunUpdateAsync");
            await RunUpdateAsync(win, assetUrl, tag, mainExe);
            Log("RunUpdateAsync 结束");
        };
        Log("调用 app.Run(win)");
        app.Run(win);
        Log("app.Run 返回");
    }

    private static async Task RunUpdateAsync(UpdaterWindow win, string assetUrl, string tag, string mainExe)
    {
        string setupPath = Path.Combine(Path.GetTempPath(), "FishWord", "FishWord-setup.exe");
        bool restarted = false;
        Log("RunUpdateAsync 开始");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(setupPath)!);

            // 1. 下载（真实进度）
            win.SetStatus($"正在下载 FishWord {tag} ...");
            var progress = new Progress<double>(p => win.SetProgress(p * 100));
            Log("开始下载");
            bool ok = await DownloadAsync(assetUrl, setupPath, progress);
            Log($"下载结果: {ok}");
            if (!ok)
                throw new Exception("download failed");

            // 2. 等主程序退出 + 兜底 kill
            win.SetProgress(100);
            win.SetStatus("正在安装更新，请稍候…");
            win.SetIndeterminate(true);
            string procName = Path.GetFileNameWithoutExtension(mainExe);
            var deadline = DateTime.UtcNow.AddSeconds(30);
            while (DateTime.UtcNow < deadline && Process.GetProcessesByName(procName).Length > 0)
                await Task.Delay(500);
            foreach (var p in Process.GetProcessesByName(procName))
            {
                try { p.Kill(); p.WaitForExit(5000); } catch { }
            }
            await Task.Delay(300);

            // 3. 运行安装器（/SILENT 显示安装进度；不等待，立即退出释放自身 exe）
            //    安装完成后由 setup [Run] 段自动启动主程序
            Process.Start(new ProcessStartInfo(setupPath, "/SILENT /NORESTART /SP-")
            {
                UseShellExecute = true,
            });
            restarted = true; // 标记：主程序将由 setup [Run] 段启动，这里不重启
        }
        catch (Exception ex)
        {
            Log($"异常: {ex.Message}");
        }
        finally
        {
            Log($"finally: restarted={restarted}, mainExe 存在={File.Exists(mainExe)}");
            if (!restarted && File.Exists(mainExe))
                Process.Start(new ProcessStartInfo(mainExe) { UseShellExecute = true });
            win.Close();
        }
    }

    private static async Task<bool> DownloadAsync(string url, string dest, IProgress<double>? progress = null)
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
            Log($"GetAsync: {url}");
            using var resp = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            Log($"GetAsync 响应: {(int)resp.StatusCode}");
            if (!resp.IsSuccessStatusCode)
                return false;
            long? total = resp.Content.Headers.ContentLength;
            using var src = await resp.Content.ReadAsStreamAsync();
            using var dst = File.Create(dest);
            var buf = new byte[81920];
            long got = 0;
            int n;
            while ((n = await src.ReadAsync(buf)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n));
                got += n;
                if (total is > 0)
                    progress?.Report((double)got / total.Value);
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void Log(string msg)
    {
        try
        {
            string dir = Path.Combine(Path.GetTempPath(), "FishWord");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "updater.log"), $"[{DateTime.Now:HH:mm:ss}] {msg}\n");
        }
        catch { }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch { }
    }
}
