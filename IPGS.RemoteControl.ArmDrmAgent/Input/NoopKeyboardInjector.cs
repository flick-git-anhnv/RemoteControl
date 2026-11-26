using IPGS.RemoteControl.ZcuAgent;
using Microsoft.Extensions.Logging;

namespace IPGS.RemoteControl.ArmDrmAgent.Input;

/// <summary>
/// Bộ tiêm phím no-op an toàn khi kernel ARM64 không bật <c>CONFIG_INPUT_UINPUT</c>:
/// ghi cảnh báo 1 lần duy nhất và không ném ngoại lệ để giữ ổn định phiên remote.
/// </summary>
internal sealed class NoopKeyboardInjector : IKeyboardInjector
{
    private readonly ILogger<NoopKeyboardInjector> _logger;
    private int _warned;

    public NoopKeyboardInjector(ILogger<NoopKeyboardInjector> logger) => _logger = logger;

    public void Initialize() { }

    public void SendKey(uint keysym, bool isDown) => WarnOnce();

    public void SendRawKey(byte keycode, bool isDown) => WarnOnce();

    public void ReleaseAllKeys() { }

    public void Dispose() { }

    private void WarnOnce()
    {
        if (Interlocked.Exchange(ref _warned, 1) == 0)
        {
            _logger.LogWarning(
                "NoopKeyboardInjector: thiết bị không có /dev/uinput (CONFIG_INPUT_UINPUT is not set) — bỏ qua sự kiện bàn phím");
        }
    }
}
