using IPGS.RemoteControl.ZcuAgent;

namespace IPGS.RemoteControl.WinAgent.Capture;

/// <summary>
/// Bọc <see cref="IFrameEncoder"/> để mỗi khung JPEG trả về là một mảng riêng.
/// <para>
/// Encoder gốc (Skia) trả về vùng đệm DÙNG LẠI, chỉ hợp lệ tới lần <c>EncodeJpeg</c> kế tiếp. Với
/// <c>ScreenCaptureBroadcaster</c>, cùng một khung được đưa cho nhiều client; client ghi socket chậm có thể
/// vẫn đang gửi khung N khi bộ phát đã nén khung N+1 đè lên cùng vùng đệm → ảnh JPEG hỏng.
/// Chỉ áp dụng cho WinAgent; ZcuAgent (Linux) giữ nguyên hành vi hiện tại.
/// </para>
/// </summary>
internal sealed class CopyingFrameEncoder : IFrameEncoder, IDisposable
{
    private readonly IFrameEncoder _inner;

    public CopyingFrameEncoder(IFrameEncoder inner) => _inner = inner;

    public ReadOnlyMemory<byte> EncodeJpeg(CapturedFrame frame, int quality)
    {
        var jpeg = _inner.EncodeJpeg(frame, quality);
        return jpeg.IsEmpty ? jpeg : jpeg.ToArray();
    }

    public void Dispose() => (_inner as IDisposable)?.Dispose();
}
