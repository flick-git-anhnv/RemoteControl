using IPGS.RemoteControl.ZcuAgent;

namespace IPGS.RemoteControl.ArmDrmAgent.Platform;

/// <summary>
/// Clipboard trong bộ nhớ (thread-safe UTF-8) cho board ARM64 không có X11/xclip/file manager.
/// Các thao tác clipboard file trả <c>null</c> / <c>false</c> an toàn.
/// </summary>
internal sealed class ArmDrmClipboardService : IClipboardService
{
    private readonly object _lock = new();
    private string? _text;

    public Task<string?> GetTextAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_lock) return Task.FromResult(_text);
    }

    public Task SetTextAsync(string text, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_lock) _text = text;
        return Task.CompletedTask;
    }

    public Task<List<string>?> GetFilePathsAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<List<string>?>(null);
    }

    public bool SetFiles(IReadOnlyList<string> absolutePaths) => false;

    public void ReleaseFiles() { }
}
