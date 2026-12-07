using System.Diagnostics;
using System.Globalization;
using IPGS.RemoteControl.ZcuAgent.Capture;
using Microsoft.Extensions.Logging;

namespace IPGS.RemoteControl.ZcuAgent.Platform;

/// <summary>
/// Chế độ riêng tư trên Linux/X11: đưa độ sáng (gamma) của mọi cổng xuất hình đang bật về 0 bằng
/// <c>xrandr --brightness 0</c>. Gamma chỉ áp ở bước xuất tín hiệu ra màn hình, framebuffer của X không đổi
/// → người đứng trước máy đích thấy màn hình đen, còn ảnh chụp gửi về CCU vẫn bình thường.
/// <para>
/// Đang bật thì cứ <see cref="ReapplyInterval"/> áp lại một lần (Night Light của GNOME hoặc cắm thêm màn hình
/// có thể ghi đè gamma). Agent chết giữa chừng → file đánh dấu trong thư mục tạm giúp lần khởi động sau
/// tự trả độ sáng về 1 (nút "Reset màu" trong cửa sổ Thiết lập Kiosk cũng khôi phục được).
/// </para>
/// </summary>
internal sealed class LinuxPrivacyScreen
{
    private static readonly TimeSpan ReapplyInterval = TimeSpan.FromSeconds(3);

    private readonly ILogger _logger;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly string _markerPath = Path.Combine(Path.GetTempPath(), $"ipgs-privacy-{Environment.UserName}");
    private CancellationTokenSource? _reapplyCts;

    public LinuxPrivacyScreen(ILogger logger)
    {
        _logger = logger;

        // Lần chạy trước bật riêng tư rồi chết (crash / kill) → màn hình còn đen: trả lại độ sáng.
        if (File.Exists(_markerPath))
        {
            _ = Task.Run(async () =>
            {
                try { await SetAsync(false, CancellationToken.None); }
                catch (Exception ex) { _logger.LogWarning(ex, "Không khôi phục được độ sáng sau lần chạy trước"); }
            });
        }
    }

    /// <summary>Bật/tắt che màn hình. Trả về trạng thái thật sau khi đổi (true = đang che).</summary>
    public async Task<bool> SetAsync(bool enabled, CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try
        {
            _reapplyCts?.Cancel();
            _reapplyCts = null;

            bool ok = await ApplyBrightnessAsync(enabled ? 0 : 1, ct);

            if (enabled && ok)
            {
                TryWriteMarker();
                _reapplyCts = new CancellationTokenSource();
                _ = ReapplyLoopAsync(_reapplyCts.Token);
                return true;
            }

            if (enabled)
            {
                // Có thể đã tắt được một phần màn hình → trả hết về sáng bình thường cho nhất quán.
                await ApplyBrightnessAsync(1, ct);
                return false;
            }

            if (ok) TryDeleteMarker();
            else _logger.LogError("Không trả được độ sáng màn hình về 1 — màn hình máy đích có thể vẫn đen");
            return !ok;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task ReapplyLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(ReapplyInterval, ct);
                await _lock.WaitAsync(ct);
                try
                {
                    if (!ct.IsCancellationRequested) await ApplyBrightnessAsync(0, ct);
                }
                finally
                {
                    _lock.Release();
                }
            }
        }
        catch (OperationCanceledException) { /* đã tắt riêng tư */ }
        catch (Exception ex) { _logger.LogWarning(ex, "Áp lại chế độ riêng tư lỗi"); }
    }

    /// <summary>Đặt độ sáng cho mọi cổng xuất hình đang bật. Không có cổng nào bật (máy không cắm màn hình) → coi như thành công.</summary>
    private async Task<bool> ApplyBrightnessAsync(double brightness, CancellationToken ct)
    {
        var (code, stdout, stderr) = await RunXrandrAsync(["--current"], ct);
        if (code != 0)
        {
            _logger.LogWarning("xrandr --current lỗi ({Code}): {Err}", code, stderr.Trim());
            return false;
        }

        var outputs = HeadlessResolutionAdapter.ParseXrandrOutput(stdout).Outputs
            .Where(o => o.IsConnected && !string.IsNullOrEmpty(o.ActiveMode))
            .Select(o => o.Name)
            .ToList();
        if (outputs.Count == 0) return true;

        var args = new List<string>();
        foreach (var name in outputs)
        {
            args.Add("--output");
            args.Add(name);
            args.Add("--brightness");
            args.Add(brightness.ToString(CultureInfo.InvariantCulture));
        }

        (code, _, stderr) = await RunXrandrAsync(args, ct);
        if (code != 0)
            _logger.LogWarning("xrandr --brightness {B} lỗi ({Code}): {Err}", brightness, code, stderr.Trim());
        return code == 0;
    }

    private static async Task<(int ExitCode, string Stdout, string Stderr)> RunXrandrAsync(
        IReadOnlyList<string> args, CancellationToken ct)
    {
        try
        {
            var psi = new ProcessStartInfo("xrandr")
            {
                RedirectStandardOutput = true,
                RedirectStandardError  = true,
                UseShellExecute        = false,
            };
            foreach (var a in args) psi.ArgumentList.Add(a);

            using var proc = Process.Start(psi);
            if (proc is null) return (-1, string.Empty, "Không chạy được xrandr");

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(4));
            try
            {
                var stdoutTask = proc.StandardOutput.ReadToEndAsync(cts.Token);
                var stderrTask = proc.StandardError.ReadToEndAsync(cts.Token);
                await proc.WaitForExitAsync(cts.Token);
                return (proc.ExitCode, await stdoutTask, await stderrTask);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                try { proc.Kill(entireProcessTree: true); } catch { /* đã thoát */ }
                return (-1, string.Empty, "xrandr quá thời gian");
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return (-1, string.Empty, ex.Message); // máy không có xrandr
        }
    }

    private void TryWriteMarker()
    {
        try { File.WriteAllText(_markerPath, DateTime.Now.ToString("O")); }
        catch (Exception ex) { _logger.LogDebug(ex, "Không ghi được file đánh dấu riêng tư"); }
    }

    private void TryDeleteMarker()
    {
        try { File.Delete(_markerPath); }
        catch (Exception ex) { _logger.LogDebug(ex, "Không xoá được file đánh dấu riêng tư"); }
    }
}
