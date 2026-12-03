using System.Diagnostics;

namespace FishWord.Updater;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length < 2)
            return 1;

        string setupPath = args[0];
        string mainExe = args[1];

        try
        {
            // 等待主程序退出（最多 30 秒）
            string procName = Path.GetFileNameWithoutExtension(mainExe);
            var deadline = DateTime.UtcNow.AddSeconds(30);
            while (DateTime.UtcNow < deadline && Process.GetProcessesByName(procName).Length > 0)
                Thread.Sleep(500);

            // 静默安装（无界面、不重启系统）
            using var setup = Process.Start(new ProcessStartInfo(setupPath, "/VERYSILENT /NORESTART /SP-")
            {
                UseShellExecute = true,
            });
            setup?.WaitForExit();

            // 重启主程序
            if (File.Exists(mainExe))
                Process.Start(new ProcessStartInfo(mainExe) { UseShellExecute = true });

            // 清理安装包与自身（运行中 exe 删不掉则忽略）
            TryDelete(setupPath);
            TryDelete(Environment.ProcessPath!);
            return 0;
        }
        catch
        {
            return 1;
        }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch { /* 忽略 */ }
    }
}
