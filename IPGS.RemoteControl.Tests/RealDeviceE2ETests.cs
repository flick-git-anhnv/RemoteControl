using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using IPGS.RemoteControl.CcuClient;
using Xunit;
using Xunit.Abstractions;

namespace IPGS.RemoteControl.Tests;

/// <summary>
/// Cấu hình máy đích thật cho bộ E2E: file <c>e2e-targets.json</c> ở thư mục gốc repo (đã .gitignore vì chứa token),
/// hoặc đường dẫn trong biến môi trường <c>RC_E2E_TARGETS</c>. Mẫu: <c>e2e-targets.example.json</c>.
/// Máy nào không khai báo thì các test của HĐH đó được BỎ QUA (Skipped), không tính là trượt.
/// </summary>
public sealed record E2ETarget(string Host, int Port = 17600, string Token = "", double MinFps = 0, double MaxRttMs = 200, bool TestPrivacy = true);

internal static class E2EConfig
{
    private static readonly Lazy<Dictionary<string, E2ETarget>> Targets = new(Load);

    private static Dictionary<string, E2ETarget> Load()
    {
        var path = Environment.GetEnvironmentVariable("RC_E2E_TARGETS");
        if (string.IsNullOrWhiteSpace(path))
        {
            try { path = Path.Combine(Wait.RepoRoot(), "e2e-targets.json"); } catch { return new(); }
        }
        if (!File.Exists(path)) return new();
        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        var raw = JsonSerializer.Deserialize<Dictionary<string, E2ETarget?>>(File.ReadAllText(path), opts) ?? new();
        return raw.Where(kv => kv.Value is { Host.Length: > 0, Token.Length: > 0 })
                  .ToDictionary(kv => kv.Key.ToLowerInvariant(), kv => kv.Value!);
    }

    public static E2ETarget? Get(string os) => Targets.Value.GetValueOrDefault(os);
}

/// <summary>[Fact] tự bỏ qua khi chưa khai báo máy đích cho HĐH tương ứng.</summary>
internal sealed class E2EFactAttribute : FactAttribute
{
    public E2EFactAttribute(string os)
    {
        if (E2EConfig.Get(os) is null)
            Skip = $"Chưa khai báo máy đích '{os}' trong e2e-targets.json — bỏ qua E2E {os}.";
    }
}

/// <summary>
/// Cụm C13 — Đầu-cuối trên MÁY ĐÍCH THẬT: CCU (RemoteControlClient) kết nối agent thật qua mạng LAN.
/// Mỗi HĐH chạy cùng một bộ kịch bản (lớp con bên dưới). Các mục chỉ kiểm được bằng mắt (chuột/phím đúng vị trí, gõ tiếng
/// Việt qua bộ gõ, khởi động lại…) nằm ở docs/testing/E2E-MANUAL-CHECKLIST.md.
/// </summary>
public abstract class RealDeviceE2EBase
{
    private readonly ITestOutputHelper _out;
    protected abstract string Os { get; }
    protected abstract string ExpectedAgentPrefix { get; }
    protected E2ETarget Target => E2EConfig.Get(Os)!;

    protected RealDeviceE2EBase(ITestOutputHelper output) => _out = output;

    private async Task<RemoteControlClient> ConnectAsync(string? token = null)
    {
        var c = new RemoteControlClient();
        await c.ConnectAsync(Target.Host, Target.Port, token ?? Target.Token);
        await Wait.UntilAsync(() => c.State is ConnectionState.Streaming or ConnectionState.Faulted, 20000);
        return c;
    }

    protected async Task Connect_Tls_CorrectAgent()
    {
        using var c = await ConnectAsync();
        Assert.Equal(ConnectionState.Streaming, c.State);
        _out.WriteLine($"{Os}: {c.ServerName}, {c.ScreenWidth}x{c.ScreenHeight}, TLS={c.IsEncrypted}");
        Assert.StartsWith(ExpectedAgentPrefix, c.ServerName);
        Assert.True(c.IsEncrypted, "Kết nối không mã hoá TLS");
        await c.DisconnectAsync();
    }

    protected async Task Frames_MatchScreenSize_AndAreJpeg()
    {
        using var c = await ConnectAsync();
        FrameReceivedEventArgs? f = null; byte[]? head = null;
        c.FrameReceived += (_, e) => { if (f is null) { head = e.JpegData[..Math.Min(2, e.JpegData.Length)].ToArray(); f = e; } };
        Assert.True(await Wait.UntilAsync(() => f is not null, 8000), "Không nhận được khung hình nào trong 8 s");
        Assert.Equal((c.ScreenWidth, c.ScreenHeight), (f!.Width, f.Height));
        Assert.Equal(new byte[] { 0xFF, 0xD8 }, head);
        await c.DisconnectAsync();
    }

    protected async Task Fps_AndRtt_WithinLimits()
    {
        using var c = await ConnectAsync();
        var frames = 0;
        c.FrameReceived += (_, _) => Interlocked.Increment(ref frames);
        // Di chuột qua lại để màn hình (con trỏ) thay đổi liên tục.
        var sw = Stopwatch.StartNew();
        var w = Math.Max(c.ScreenWidth, 2); var h = Math.Max(c.ScreenHeight, 2);
        var i = 0;
        while (sw.ElapsedMilliseconds < 5000)
        {
            await c.SendMouseMoveAsync(w / 4 + i % (w / 2), h / 2);
            i += 7; await Task.Delay(15);
        }
        var fps = frames / sw.Elapsed.TotalSeconds;

        // CCU ping mỗi 5 s — chờ có số đo RTT thật (> 0) rồi mới so, tránh "đạt suông" khi RTT vẫn là 0.
        Assert.True(await Wait.UntilAsync(() => c.CurrentRttMs > 0, 15000), "Chưa đo được RTT sau 15 s (agent không trả Pong?)");
        _out.WriteLine($"{Os}: FPS ≈ {fps:F1}, RTT ≈ {c.CurrentRttMs:F0} ms");
        // minFps = 0 (mặc định) → chỉ GHI LẠI FPS vào output, không kiểm; đặt > 0 trong e2e-targets.json để kiểm ngưỡng.
        if (Target.MinFps > 0) Assert.True(fps >= Target.MinFps, $"FPS {fps:F1} < {Target.MinFps}");
        Assert.True(c.CurrentRttMs <= Target.MaxRttMs, $"RTT {c.CurrentRttMs:F0} ms > {Target.MaxRttMs} ms");
        await c.DisconnectAsync();
    }

    protected async Task Clipboard_RoundTrip_Vietnamese()
    {
        using var c = await ConnectAsync();
        var text = $"ipgs-e2e {Guid.NewGuid():N} Tiếng Việt có dấu: ấ ầ ẩ ẫ ậ đ ư ơ";
        string? got = null;
        c.ClipboardDataReceived += (_, t) => got = t;
        await c.SendClipboardTextAsync(text);
        await Task.Delay(1000);
        await c.RequestClipboardAsync();
        Assert.True(await Wait.UntilAsync(() => got == text, 8000), $"Clipboard máy đích trả về '{got}'");
        await c.DisconnectAsync();
    }

    protected async Task File_UploadDownload_RoundTrip()
    {
        using var c = await ConnectAsync();
        var dir = Directory.CreateTempSubdirectory("ipgs-e2e-").FullName;
        try
        {
            var src = Path.Combine(dir, $"ipgs-e2e {Guid.NewGuid():N} tài liệu.bin");
            var data = RandomNumberGenerator.GetBytes(2 * 1024 * 1024);
            await File.WriteAllBytesAsync(src, data);
            var sw = Stopwatch.StartNew();
            var remote = await c.UploadFileAsync(src).WaitAsync(TimeSpan.FromSeconds(60));
            var back = Path.Combine(dir, "back.bin");
            await c.DownloadFileAsync(remote, back).WaitAsync(TimeSpan.FromSeconds(60));
            _out.WriteLine($"{Os}: 2 MB lên + về trong {sw.ElapsedMilliseconds} ms (tên trên máy đích: {remote})");
            Assert.Equal(SHA256.HashData(data), SHA256.HashData(await File.ReadAllBytesAsync(back)));
        }
        finally { Directory.Delete(dir, true); await c.DisconnectAsync(); }
    }

    protected async Task SysInfo_And_Monitors_Respond()
    {
        using var c = await ConnectAsync();
        string? sys = null, mons = null;
        c.SysInfoReceived += (_, j) => sys = j;
        c.MonitorListReceived += (_, j) => mons = j;
        await c.RequestSysInfoAsync();
        await c.RequestMonitorsAsync();
        Assert.True(await Wait.UntilAsync(() => sys is not null && mons is not null, 8000), "Máy đích không trả SysInfo/danh sách màn hình");
        using (JsonDocument.Parse(sys!)) { }
        using var m = JsonDocument.Parse(mons!);
        Assert.True(m.RootElement.GetArrayLength() >= 1, "Danh sách màn hình rỗng");
        _out.WriteLine($"{Os}: monitors = {mons}");
        await c.DisconnectAsync();
    }

    protected async Task PrivacyMode_TurnsOnThenOff()
    {
        if (!Target.TestPrivacy) return;
        using var c = await ConnectAsync();
        var states = new List<bool>();
        c.PrivacyModeChanged += (_, on) => { lock (states) states.Add(on); };
        await c.SetPrivacyModeAsync(true);
        Assert.True(await Wait.UntilAsync(() => { lock (states) return states.Count >= 1; }, 8000), "Agent không phản hồi lệnh che màn hình");
        await c.SetPrivacyModeAsync(false);
        Assert.True(await Wait.UntilAsync(() => { lock (states) return states.Count >= 2; }, 8000));
        lock (states) Assert.Equal(new[] { true, false }, states.Take(2).ToArray());
        await c.DisconnectAsync();
    }

    protected async Task WrongToken_Rejected_ThenCorrectTokenWorks()
    {
        using (var bad = await ConnectAsync("sai-token-e2e"))
            Assert.Equal(ConnectionState.Faulted, bad.State);
        using var good = await ConnectAsync(); // đăng nhập đúng → agent xoá đếm lần sai, không bị khoá IP
        Assert.Equal(ConnectionState.Streaming, good.State);
        await good.DisconnectAsync();
    }

    protected async Task Reconnect_AfterDisconnect()
    {
        using var c = await ConnectAsync();
        Assert.Equal(ConnectionState.Streaming, c.State);
        await c.DisconnectAsync();
        await c.ConnectAsync(Target.Host, Target.Port, Target.Token);
        Assert.True(await Wait.UntilAsync(() => c.State == ConnectionState.Streaming, 20000), "Không kết nối lại được");
        await c.DisconnectAsync();
    }
}

[Trait("Cluster", "C13-E2E")]
[Trait("OS", "Windows")]
public class WindowsE2ETests(ITestOutputHelper o) : RealDeviceE2EBase(o)
{
    protected override string Os => "windows";
    protected override string ExpectedAgentPrefix => "WinAgent/";
    [E2EFact("windows")] public Task E2E01_Connect_Tls_CorrectAgent() => Connect_Tls_CorrectAgent();
    [E2EFact("windows")] public Task E2E02_Frames_MatchScreenSize_AndAreJpeg() => Frames_MatchScreenSize_AndAreJpeg();
    [E2EFact("windows")] public Task E2E03_Fps_AndRtt_WithinLimits() => Fps_AndRtt_WithinLimits();
    [E2EFact("windows")] public Task E2E04_Clipboard_RoundTrip_Vietnamese() => Clipboard_RoundTrip_Vietnamese();
    [E2EFact("windows")] public Task E2E05_File_UploadDownload_RoundTrip() => File_UploadDownload_RoundTrip();
    [E2EFact("windows")] public Task E2E06_SysInfo_And_Monitors_Respond() => SysInfo_And_Monitors_Respond();
    [E2EFact("windows")] public Task E2E07_PrivacyMode_TurnsOnThenOff() => PrivacyMode_TurnsOnThenOff();
    [E2EFact("windows")] public Task E2E08_WrongToken_Rejected_ThenCorrectTokenWorks() => WrongToken_Rejected_ThenCorrectTokenWorks();
    [E2EFact("windows")] public Task E2E09_Reconnect_AfterDisconnect() => Reconnect_AfterDisconnect();
}

[Trait("Cluster", "C13-E2E")]
[Trait("OS", "Ubuntu")]
public class UbuntuE2ETests(ITestOutputHelper o) : RealDeviceE2EBase(o)
{
    protected override string Os => "ubuntu";
    protected override string ExpectedAgentPrefix => "ZcuAgent/";
    [E2EFact("ubuntu")] public Task E2E01_Connect_Tls_CorrectAgent() => Connect_Tls_CorrectAgent();
    [E2EFact("ubuntu")] public Task E2E02_Frames_MatchScreenSize_AndAreJpeg() => Frames_MatchScreenSize_AndAreJpeg();
    [E2EFact("ubuntu")] public Task E2E03_Fps_AndRtt_WithinLimits() => Fps_AndRtt_WithinLimits();
    [E2EFact("ubuntu")] public Task E2E04_Clipboard_RoundTrip_Vietnamese() => Clipboard_RoundTrip_Vietnamese();
    [E2EFact("ubuntu")] public Task E2E05_File_UploadDownload_RoundTrip() => File_UploadDownload_RoundTrip();
    [E2EFact("ubuntu")] public Task E2E06_SysInfo_And_Monitors_Respond() => SysInfo_And_Monitors_Respond();
    [E2EFact("ubuntu")] public Task E2E07_PrivacyMode_TurnsOnThenOff() => PrivacyMode_TurnsOnThenOff();
    [E2EFact("ubuntu")] public Task E2E08_WrongToken_Rejected_ThenCorrectTokenWorks() => WrongToken_Rejected_ThenCorrectTokenWorks();
    [E2EFact("ubuntu")] public Task E2E09_Reconnect_AfterDisconnect() => Reconnect_AfterDisconnect();
}

[Trait("Cluster", "C13-E2E")]
[Trait("OS", "Lubuntu")]
public class LubuntuE2ETests(ITestOutputHelper o) : RealDeviceE2EBase(o)
{
    protected override string Os => "lubuntu";
    protected override string ExpectedAgentPrefix => "ZcuAgent/";
    [E2EFact("lubuntu")] public Task E2E01_Connect_Tls_CorrectAgent() => Connect_Tls_CorrectAgent();
    [E2EFact("lubuntu")] public Task E2E02_Frames_MatchScreenSize_AndAreJpeg() => Frames_MatchScreenSize_AndAreJpeg();
    [E2EFact("lubuntu")] public Task E2E03_Fps_AndRtt_WithinLimits() => Fps_AndRtt_WithinLimits();
    [E2EFact("lubuntu")] public Task E2E04_Clipboard_RoundTrip_Vietnamese() => Clipboard_RoundTrip_Vietnamese();
    [E2EFact("lubuntu")] public Task E2E05_File_UploadDownload_RoundTrip() => File_UploadDownload_RoundTrip();
    [E2EFact("lubuntu")] public Task E2E06_SysInfo_And_Monitors_Respond() => SysInfo_And_Monitors_Respond();
    [E2EFact("lubuntu")] public Task E2E07_PrivacyMode_TurnsOnThenOff() => PrivacyMode_TurnsOnThenOff();
    [E2EFact("lubuntu")] public Task E2E08_WrongToken_Rejected_ThenCorrectTokenWorks() => WrongToken_Rejected_ThenCorrectTokenWorks();
    [E2EFact("lubuntu")] public Task E2E09_Reconnect_AfterDisconnect() => Reconnect_AfterDisconnect();
}

[Trait("Cluster", "C13-E2E")]
[Trait("OS", "ArmDrm")]
public class ArmDrmE2ETests(ITestOutputHelper o) : RealDeviceE2EBase(o)
{
    private readonly ITestOutputHelper _armOut = o;
    protected override string Os => "arm64-drm";
    protected override string ExpectedAgentPrefix => "ArmDrmAgent/";

    [E2EFact("arm64-drm")] public Task E2E01_Connect_Tls_CorrectAgent() => Connect_Tls_CorrectAgent();

    [E2EFact("arm64-drm")]
    public async Task E2E02_Frames_MatchScreenSize_AndAreJpeg()
    {
        var c = new RemoteControlClient();
        await c.ConnectAsync(Target.Host, Target.Port, Target.Token);
        try
        {
            Assert.True(await Wait.UntilAsync(() => c.State is ConnectionState.Streaming or ConnectionState.Faulted, 20000));
            Assert.Equal(ConnectionState.Streaming, c.State);

            FrameReceivedEventArgs? f = null;
            byte[]? jpegCopy = null;
            c.FrameReceived += (_, e) =>
            {
                if (f is null)
                {
                    jpegCopy = e.JpegData.ToArray();
                    f = e;
                }
            };
            Assert.True(await Wait.UntilAsync(() => f is not null, 8000), "Không nhận được khung hình nào trong 8 s");
            Assert.Equal((c.ScreenWidth, c.ScreenHeight), (f!.Width, f.Height));
            Assert.True(jpegCopy!.Length >= 2 && jpegCopy[0] == 0xFF && jpegCopy[1] == 0xD8, "Payload không phải JPEG");

            using var bmp = SkiaSharp.SKBitmap.Decode(jpegCopy);
            Assert.NotNull(bmp);
            Assert.Equal(f.Width, bmp.Width);
            Assert.Equal(f.Height, bmp.Height);

            var colors = new HashSet<uint>();
            var hasNonBlack = false;
            var stepX = Math.Max(1, bmp.Width / 40);
            var stepY = Math.Max(1, bmp.Height / 40);
            for (var y = 0; y < bmp.Height; y += stepY)
            {
                for (var x = 0; x < bmp.Width; x += stepX)
                {
                    var px = (uint)bmp.GetPixel(x, y);
                    colors.Add(px);
                    if ((px & 0x00FFFFFF) != 0) hasNonBlack = true;
                }
            }

            _armOut.WriteLine($"{Os}: decoded {bmp.Width}x{bmp.Height}, sampledColors={colors.Count}, nonBlack={hasNonBlack}");
            Assert.True(hasNonBlack, "Khung hình DRM giải mã ra toàn màu đen");
            Assert.True(colors.Count > 1, "Khung hình DRM chỉ có 1 màu đồng nhất");
        }
        finally
        {
            await c.DisconnectAsync();
            c.Dispose();
        }
    }

    [E2EFact("arm64-drm")] public Task E2E03_Fps_AndRtt_WithinLimits() => Fps_AndRtt_WithinLimits();
    [E2EFact("arm64-drm")] public Task E2E04_Clipboard_RoundTrip_Vietnamese() => Clipboard_RoundTrip_Vietnamese();
    [E2EFact("arm64-drm")] public Task E2E05_File_UploadDownload_RoundTrip() => File_UploadDownload_RoundTrip();
    [E2EFact("arm64-drm")] public Task E2E06_SysInfo_And_Monitors_Respond() => SysInfo_And_Monitors_Respond();
    [E2EFact("arm64-drm")] public Task E2E07_PrivacyMode_TurnsOnThenOff() => PrivacyMode_TurnsOnThenOff();
    [E2EFact("arm64-drm")] public Task E2E08_WrongToken_Rejected_ThenCorrectTokenWorks() => WrongToken_Rejected_ThenCorrectTokenWorks();
    [E2EFact("arm64-drm")] public Task E2E09_Reconnect_AfterDisconnect() => Reconnect_AfterDisconnect();
}
