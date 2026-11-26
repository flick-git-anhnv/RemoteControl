using IPGS.RemoteControl.ArmDrmAgent.Capture;
using IPGS.RemoteControl.ZcuAgent;
using IPGS.RemoteControl.ZcuAgent.Capture;

namespace IPGS.RemoteControl.ArmDrmAgent.Platform;

/// <summary>
/// Cung cấp thông tin màn hình DRM duy nhất đang hoạt động (vd: <c>DSI-1</c>, <c>0, 0, 800, 1280</c>)
/// từ <see cref="IScreenCapturer.ScreenSize"/>.
/// </summary>
internal sealed class ArmDrmMonitorProvider : IMonitorProvider
{
    private readonly IScreenCapturer _capturer;

    public ArmDrmMonitorProvider(IScreenCapturer capturer) => _capturer = capturer;

    public Task<List<MonitorInfo>> ListAsync(CancellationToken ct)
    {
        var size = _capturer.ScreenSize;
        var name = _capturer is DrmScreenCapturer drm ? drm.ConnectorName : "DRM-0";
        return Task.FromResult(new List<MonitorInfo>
        {
            new(0, name, 0, 0, size.Width, size.Height),
        });
    }
}
