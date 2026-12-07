using System.Runtime.InteropServices;
using System.Text.Json;
using IPGS.RemoteControl.ZcuAgent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IPGS.RemoteControl.ArmDrmAgent.Platform;

/// <summary>
/// Tác vụ nền tảng cho ARM64 DRM: <c>AgentName = "ArmDrmAgent"</c>, đọc thông tin board từ
/// <c>/proc/device-tree/model</c> + <c>/proc/meminfo</c>, log tin nhắn chat, điều khiển backlight privacy.
/// </summary>
internal sealed class ArmDrmDesktopPlatformService : IDesktopPlatformService
{
    private readonly ILogger<ArmDrmDesktopPlatformService> _logger;
    private readonly ArmDrmPrivacyScreen _privacy;
    private readonly string _deviceTreeModelPath;
    private readonly string _cpuInfoPath;
    private readonly string _memInfoPath;

    [ActivatorUtilitiesConstructor]
    public ArmDrmDesktopPlatformService(ILogger<ArmDrmDesktopPlatformService> logger)
        : this(
            logger,
            "/proc/device-tree/model",
            "/proc/cpuinfo",
            "/proc/meminfo",
            ArmDrmPrivacyScreen.DefaultBacklightRoot,
            ArmDrmPrivacyScreen.DefaultMarkerPath)
    { }

    internal ArmDrmDesktopPlatformService(
        ILogger<ArmDrmDesktopPlatformService> logger,
        string deviceTreeModelPath,
        string cpuInfoPath,
        string memInfoPath,
        string backlightRoot = ArmDrmPrivacyScreen.DefaultBacklightRoot,
        string privacyMarkerPath = ArmDrmPrivacyScreen.DefaultMarkerPath)
    {
        _logger              = logger;
        _deviceTreeModelPath = deviceTreeModelPath;
        _cpuInfoPath         = cpuInfoPath;
        _memInfoPath         = memInfoPath;
        _privacy             = new ArmDrmPrivacyScreen(logger, backlightRoot, privacyMarkerPath);
    }

    public string AgentName => "ArmDrmAgent";

    public IMachineLoadSampler CreateLoadSampler() => new UnavailableLoadSampler();

    public Task ShowChatNotificationAsync(string message, CancellationToken ct)
    {
        _logger.LogInformation("Chat từ CCU: {Message}", message);
        return Task.CompletedTask;
    }

    public Task<bool> SetPrivacyModeAsync(bool enabled, CancellationToken ct) => _privacy.SetAsync(enabled, ct);

    public string GatherSystemInfoJson()
    {
        try
        {
            var cpu = ReadBoardOrCpuName();
            var mem = ReadMemoryTotal();

            return JsonSerializer.Serialize(new
            {
                cpu,
                memory = mem,
                os     = RuntimeInformation.OSDescription,
                arch   = RuntimeInformation.OSArchitecture.ToString(),
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to gather sysinfo");
            return "{ \"error\": \"Failed to gather sysinfo\" }";
        }
    }

    private string ReadBoardOrCpuName()
    {
        try
        {
            if (File.Exists(_deviceTreeModelPath))
            {
                var model = File.ReadAllText(_deviceTreeModelPath).TrimEnd('\0', '\r', '\n', ' ');
                if (!string.IsNullOrWhiteSpace(model)) return model;
            }
        }
        catch { /* fallback /proc/cpuinfo */ }

        try
        {
            if (File.Exists(_cpuInfoPath))
            {
                var lines = File.ReadAllLines(_cpuInfoPath);
                var modelName = lines.FirstOrDefault(l => l.StartsWith("model name", StringComparison.OrdinalIgnoreCase))
                    ?.Split(':', 2).LastOrDefault()?.Trim();
                if (!string.IsNullOrWhiteSpace(modelName)) return modelName;

                var hardware = lines.FirstOrDefault(l => l.StartsWith("Hardware", StringComparison.OrdinalIgnoreCase))
                    ?.Split(':', 2).LastOrDefault()?.Trim();
                if (!string.IsNullOrWhiteSpace(hardware)) return hardware;

                var cpuPart = lines.FirstOrDefault(l => l.StartsWith("CPU part", StringComparison.OrdinalIgnoreCase))
                    ?.Split(':', 2).LastOrDefault()?.Trim();
                if (!string.IsNullOrWhiteSpace(cpuPart))
                    return $"ARM64 ({Environment.ProcessorCount} cores, part {cpuPart})";
            }
        }
        catch { /* fallback */ }

        return $"ARM64 ({Environment.ProcessorCount} cores)";
    }

    private string ReadMemoryTotal()
    {
        try
        {
            if (File.Exists(_memInfoPath))
            {
                var memLine = File.ReadAllLines(_memInfoPath)
                    .FirstOrDefault(l => l.StartsWith("MemTotal", StringComparison.Ordinal));
                if (memLine is not null)
                {
                    var parts = memLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 2 && long.TryParse(parts[1], out var kb))
                        return $"{kb / 1024} MB";
                }
            }
        }
        catch { /* fallback */ }

        var gcInfo = GC.GetGCMemoryInfo();
        return $"{gcInfo.TotalAvailableMemoryBytes / 1024 / 1024} MB";
    }

    private sealed class UnavailableLoadSampler : IMachineLoadSampler
    {
        public MachineLoad Current => new(-1, -1, 0);
        public void Start(CancellationToken ct) { }
        public void Dispose() { }
    }
}
