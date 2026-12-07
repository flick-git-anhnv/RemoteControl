using Microsoft.Extensions.Logging;

namespace IPGS.RemoteControl.ArmDrmAgent.Platform;

/// <summary>
/// Chế độ riêng tư phần cứng qua sysfs backlight (<c>/sys/class/backlight/*/brightness</c>):
/// ghi <c>0</c> để tắt đèn nền màn hình thật mà không ảnh hưởng framebuffer DRM capture; lưu giá trị gốc
/// vào file marker để tự động khôi phục khi tắt hoặc khi agent khởi động lại sau crash.
/// </summary>
internal sealed class ArmDrmPrivacyScreen
{
    internal const string DefaultBacklightRoot = "/sys/class/backlight";
    internal const string DefaultMarkerPath    = "/tmp/ipgs-drm-privacy-brightness";

    private readonly ILogger _logger;
    private readonly string _backlightRoot;
    private readonly string _markerPath;
    private readonly object _gate = new();
    private string? _savedBrightness;

    public ArmDrmPrivacyScreen(
        ILogger logger,
        string backlightRoot = DefaultBacklightRoot,
        string markerPath    = DefaultMarkerPath)
    {
        _logger        = logger;
        _backlightRoot = backlightRoot;
        _markerPath    = markerPath;

        RestoreStaleMarkerIfAny();
    }

    /// <summary>Bật/tắt che màn hình. Trả về trạng thái thật sau khi đổi (<c>true</c> = đang che).</summary>
    public Task<bool> SetAsync(bool enabled, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(SetCore(enabled));
    }

    private bool SetCore(bool enabled)
    {
        lock (_gate)
        {
            var brightnessFile = FindBrightnessFile();
            if (brightnessFile is null)
            {
                if (enabled)
                    _logger.LogWarning("ArmDrmPrivacyScreen: không tìm thấy thiết bị backlight trong {Root}", _backlightRoot);
                return false;
            }

            if (enabled)
            {
                if (_savedBrightness is not null) return true;

                try
                {
                    var current = File.ReadAllText(brightnessFile).Trim();
                    if (string.IsNullOrEmpty(current)) return false;

                    string toSave = current;
                    if (current == "0" && File.Exists(_markerPath))
                    {
                        var markerVal = File.ReadAllText(_markerPath).Trim();
                        if (!string.IsNullOrEmpty(markerVal)) toSave = markerVal;
                    }
                    else
                    {
                        WriteMarker(toSave);
                    }

                    File.WriteAllText(brightnessFile, "0");
                    _savedBrightness = toSave;
                    return true;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "ArmDrmPrivacyScreen: không tắt được đèn nền {File}", brightnessFile);
                    TryDeleteMarker();
                    return false;
                }
            }

            // enabled == false: khôi phục độ sáng gốc
            var restore = _savedBrightness;
            if (restore is null && File.Exists(_markerPath))
            {
                try { restore = File.ReadAllText(_markerPath).Trim(); }
                catch (Exception ex) { _logger.LogDebug(ex, "ArmDrmPrivacyScreen: không đọc được marker {Path}", _markerPath); }
            }

            if (string.IsNullOrEmpty(restore))
            {
                TryDeleteMarker();
                return false;
            }

            try
            {
                File.WriteAllText(brightnessFile, restore);
                _savedBrightness = null;
                TryDeleteMarker();
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ArmDrmPrivacyScreen: không khôi phục được độ sáng {File} về {Val}", brightnessFile, restore);
                return true;
            }
        }
    }

    private void RestoreStaleMarkerIfAny()
    {
        lock (_gate)
        {
            if (!File.Exists(_markerPath)) return;

            var brightnessFile = FindBrightnessFile();
            if (brightnessFile is null) return;

            try
            {
                var saved = File.ReadAllText(_markerPath).Trim();
                if (!string.IsNullOrEmpty(saved))
                {
                    File.WriteAllText(brightnessFile, saved);
                    _logger.LogInformation("ArmDrmPrivacyScreen: đã khôi phục độ sáng ({Val}) từ marker sau lần chạy trước", saved);
                }
                TryDeleteMarker();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "ArmDrmPrivacyScreen: không khôi phục được độ sáng từ marker {Path}", _markerPath);
            }
        }
    }

    private string? FindBrightnessFile()
    {
        try
        {
            if (!Directory.Exists(_backlightRoot)) return null;
            foreach (var dir in Directory.EnumerateDirectories(_backlightRoot).OrderBy(d => d, StringComparer.Ordinal))
            {
                var file = Path.Combine(dir, "brightness");
                if (File.Exists(file)) return file;
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "ArmDrmPrivacyScreen: lỗi khi quét {Root}", _backlightRoot);
        }
        return null;
    }

    private void WriteMarker(string value)
    {
        var dir = Path.GetDirectoryName(_markerPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(_markerPath, value);
    }

    private void TryDeleteMarker()
    {
        try { if (File.Exists(_markerPath)) File.Delete(_markerPath); }
        catch (Exception ex) { _logger.LogDebug(ex, "ArmDrmPrivacyScreen: không xoá được marker {Path}", _markerPath); }
    }
}
