using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;

namespace FishWord.App;

/// <summary>GitHub Release 信息。</summary>
public sealed record ReleaseInfo(string Tag, string Version, string AssetUrl, string AssetName, string? DigestSha256);

/// <summary>自动更新：检测 GitHub Releases 最新版本、下载安装包、拉起 updater。</summary>
public static class UpdateService
{
    private const string LatestReleasesUrl = "https://github.com/xuefanliu/FishWord/releases/latest";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    /// <summary>当前程序版本（csproj Version → 三段如 1.2.0）。</summary>
    public static string CurrentVersion { get; } =
        Assembly.GetExecutingAssembly().GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "0.0.0";

    /// <summary>检测最新版本。用 releases/latest 网页 302 重定向解析最新 tag（绕过 GitHub API 匿名限流），
    /// 失败或无 release 返回 null。</summary>
    public static async Task<ReleaseInfo?> CheckLatestAsync()
    {
        try
        {
            using var handler = new HttpClientHandler { AllowAutoRedirect = false };
            using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
            using var req = new HttpRequestMessage(HttpMethod.Get, LatestReleasesUrl);
            req.Headers.UserAgent.ParseAdd("FishWord-Updater");
            using var resp = await client.SendAsync(req);

            // GitHub 对已存在的 release：/releases/latest → 302 → /releases/tag/vX.Y.Z
            if (resp.StatusCode != System.Net.HttpStatusCode.Redirect)
                return null;
            string? loc = resp.Headers.Location?.ToString();
            if (string.IsNullOrEmpty(loc))
                return null;

            string tag = loc[(loc.LastIndexOf('/') + 1)..];
            string version = tag.TrimStart('v', 'V');
            if (string.IsNullOrEmpty(version))
                return null;

            string assetUrl = $"https://github.com/xuefanliu/FishWord/releases/download/{tag}/FishWord-setup.exe";
            return new ReleaseInfo(tag, version, assetUrl, "FishWord-setup.exe", null);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>语义化版本比较：latest 是否严格大于 current（只比前 3 段）。</summary>
    public static bool IsNewer(string current, string latest)
    {
        int[] c = Parse(current), l = Parse(latest);
        for (int i = 0; i < 3; i++)
        {
            if (l[i] != c[i])
                return l[i] > c[i];
        }
        return false;
    }

    private static int[] Parse(string v)
    {
        var parts = (v ?? "").Split('.');
        var n = new int[3];
        for (int i = 0; i < 3; i++)
            n[i] = i < parts.Length && int.TryParse(parts[i], out var x) ? x : 0;
        return n;
    }

    /// <summary>下载安装包到目标路径，返回是否成功；可带进度回调。</summary>
    public static async Task<bool> DownloadAsync(string url, string destPath, IProgress<double>? progress = null)
    {
        try
        {
            using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            if (!resp.IsSuccessStatusCode)
                return false;
            long? total = resp.Content.Headers.ContentLength;
            using var src = await resp.Content.ReadAsStreamAsync();
            using var dst = File.Create(destPath);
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

    /// <summary>校验 SHA256（digest 形如 "sha256:xxx" 或裸 hex）；无 digest 时跳过校验返回 true。</summary>
    public static bool VerifySha256(string filePath, string? digest)
    {
        if (string.IsNullOrEmpty(digest))
            return true;
        string hex = digest.StartsWith("sha256:") ? digest["sha256:".Length..] : digest;
        if (hex.Length != 64)
            return true;
        try
        {
            using var sha = SHA256.Create();
            using var fs = File.OpenRead(filePath);
            return Convert.ToHexString(sha.ComputeHash(fs)).Equals(hex, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>拉起 updater（等待退出→静默装→重启）。返回是否成功拉起；由调用方负责退出主程序。
    /// updater 复制到临时目录再运行：安装器会覆盖安装目录里的 FishWord.Updater.exe，
    /// 若直接运行安装目录里的 updater，其 exe 会被自身进程占用导致 DeleteFile 拒绝访问。</summary>
    public static bool LaunchUpdater(string assetUrl, string tag)
    {
        string? updater = Path.Combine(AppContext.BaseDirectory, "FishWord.Updater.exe");
        string mainExe = Environment.ProcessPath ?? "";
        if (!File.Exists(updater))
            return false;
        try
        {
            // 直接从安装目录运行 updater（不复制到 %TEMP%：单文件 WPF 从临时目录运行会卡在 Application 初始化）
            Process.Start(new ProcessStartInfo(updater, $"\"{assetUrl}\" \"{tag}\" \"{mainExe}\"")
            {
                UseShellExecute = true,
            });
            return true;
        }
        catch
        {
            return false;
        }
    }
}
