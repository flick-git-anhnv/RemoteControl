using IPGS.RemoteControl.ZcuAgent;

namespace IPGS.RemoteControl.ArmDrmAgent.Capture;

/// <summary>
/// Bọc <see cref="IFrameEncoder"/> để mỗi khung JPEG trả về là một mảng độc lập cho <c>ScreenCaptureBroadcaster</c>,
/// tránh ghi đè vùng đệm tái sử dụng của <c>JpegEncoder</c> khi nhiều client cùng đọc ở tốc độ khác nhau.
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
