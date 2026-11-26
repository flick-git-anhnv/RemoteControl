using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading.Channels;
using IPGS.RemoteControl.Protocol;
using IPGS.RemoteControl.ZcuAgent.Net;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IPGS.RemoteControl.ZcuAgent.Capture;

/// <summary>
/// Gói tin khung hình nén sẵn phân phối tới các client.
/// </summary>
internal sealed class BroadcastFrame
{
    public uint FrameId { get; }
    public uint TimestampMs { get; }
    public int Width { get; }
    public int Height { get; }
    public ReadOnlyMemory<byte> JpegData { get; }

    public BroadcastFrame(uint frameId, uint timestampMs, int width, int height, ReadOnlyMemory<byte> jpegData)
    {
        FrameId = frameId;
        TimestampMs = timestampMs;
        Width = width;
        Height = height;
        JpegData = jpegData;
    }
}

/// <summary>
/// Bộ phát video màn hình tập trung (In-Memory Video Broadcaster):
/// Chụp 1 lần, nén JPEG 1 lần duy nhất và phát tới N client CCU kết nối đồng thời.
/// Triệt tiêu 100% bùng nổ CPU máy đích khi có nhiều người cùng remote.
/// Tự động ngủ (0% CPU) khi không có client nào kết nối và thức dậy ngay khi có client đầu tiên.
/// </summary>
internal sealed class ScreenCaptureBroadcaster : BackgroundService, IScreenCaptureBroadcaster
{
    private readonly IScreenCapturer _capturer;
    private readonly IFrameEncoder _encoder;
    private readonly IDesktopPlatformService _platform;
    private readonly AgentOptions _options;
    private readonly ILogger<ScreenCaptureBroadcaster> _logger;

    private readonly ConcurrentDictionary<string, Channel<BroadcastFrame>> _subscribers = new();
    private readonly SemaphoreSlim _wakeSignal = new(0, int.MaxValue);

    private const int StaticRefreshMs = 2_000;
    private const int IdlePollMs = 100;
    private const int IdleStreakThreshold = 5;

    public int ActiveSubscribersCount => _subscribers.Count;
    public ScreenSize ScreenSize => _capturer.ScreenSize;

    public ScreenCaptureBroadcaster(
        IScreenCapturer capturer,
        IFrameEncoder encoder,
        IDesktopPlatformService platform,
        IOptions<AgentOptions> options,
        ILogger<ScreenCaptureBroadcaster> logger)
    {
        _capturer = capturer;
        _encoder = encoder;
        _platform = platform;
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>
    /// Đăng ký nhận luồng khung hình. Mỗi client sở hữu 1 channel bounded capacity 1
    /// với chính sách DropOldest (luôn nhận frame mới nhất, triệt tiêu lag tích lũy).
    /// </summary>
    public ChannelReader<BroadcastFrame> Subscribe(string subscriberId)
    {
        var channel = Channel.CreateBounded<BroadcastFrame>(new BoundedChannelOptions(1)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleWriter = true,
            SingleReader = true
        });

        _subscribers[subscriberId] = channel;
        _logger.LogInformation("Broadcaster: subscriber {Id} joined (total {Count})", subscriberId, _subscribers.Count);

        // Đánh thức vòng lặp chụp nếu đang ở trạng thái ngủ
        _wakeSignal.Release();
        return channel.Reader;
    }

    /// <summary>
    /// Huỷ đăng ký khi client ngắt kết nối.
    /// </summary>
    public void Unsubscribe(string subscriberId)
    {
        if (_subscribers.TryRemove(subscriberId, out var channel))
        {
            channel.Writer.TryComplete();
            _logger.LogInformation("Broadcaster: subscriber {Id} left (remaining {Count})", subscriberId, _subscribers.Count);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("ScreenCaptureBroadcaster: service initialized");

        var detector = _options.SkipUnchangedFrames ? new FrameChangeDetector() : null;
        var sw = Stopwatch.StartNew();
        uint frameId = 1;
        long lastSentMs = 0L;
        var unchangedStreak = 0;

        using var sampler = _platform.CreateLoadSampler();
        if (_options.CpuAdaptive)
        {
            sampler.Start(stoppingToken);
        }
        var lastSampledTimestamp = 0L;
        var fpsController = new AdaptiveFpsController(
            maxFps: _options.TargetFps,
            minFps: _options.MinFps,
            enabled: _options.CpuAdaptive);

        while (!stoppingToken.IsCancellationRequested)
        {
            // Nếu không có client nào kết nối, tạm dừng vòng lặp (0% CPU)
            while (_subscribers.IsEmpty && !stoppingToken.IsCancellationRequested)
            {
                unchangedStreak = 0;
                detector?.Reset();
                try
                {
                    await _wakeSignal.WaitAsync(stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }

            if (stoppingToken.IsCancellationRequested) break;

            sw.Restart();

            // 1) Điều tiết FPS & Chất lượng động theo số lượng subscribers
            var subCount = _subscribers.Count;
            var targetFps = _options.TargetFps;
            var targetQuality = _options.JpegQuality;

            if (subCount >= 6)
            {
                targetFps = Math.Min(targetFps, 8);
                targetQuality = Math.Min(targetQuality, 45);
            }
            else if (subCount >= 4)
            {
                targetFps = Math.Min(targetFps, 10);
                targetQuality = Math.Min(targetQuality, 55);
            }
            else if (subCount >= 2)
            {
                targetFps = Math.Min(targetFps, 15);
                targetQuality = Math.Min(targetQuality, 65);
            }

            if (_options.CpuAdaptive)
            {
                var load = sampler.Current;
                if (load.TimestampMs > lastSampledTimestamp)
                {
                    lastSampledTimestamp = load.TimestampMs;
                    fpsController.OnSample(load.XLatencyMs, load.CpuPressureAvg10, 0);
                }
            }

            var effectiveFps = Math.Min(targetFps, fpsController.CurrentFps);

            // 2) Chụp màn hình (1 lần duy nhất)
            var frame = _capturer.Capture();
            if (frame is not null)
            {
                // 3) So sánh khung hình (bỏ qua nếu nguồn đánh dấu SkipChangeDetection như camera NV12)
                if (frame.SkipChangeDetection)
                    detector?.Reset();
                var changed = detector is null || frame.SkipChangeDetection || HasFrameChanged(detector, frame);
                var nowMs = Environment.TickCount64;

                if (!changed && nowMs - lastSentMs < StaticRefreshMs)
                {
                    unchangedStreak++;
                }
                else
                {
                    unchangedStreak = 0;

                    // 4) Nén JPEG (1 lần duy nhất)
                    var jpeg = _encoder.EncodeJpeg(frame, targetQuality);
                    if (jpeg.Length > 0 && jpeg.Length <= _options.MaxFrameBytes)
                    {
                        var tsMs = (uint)(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() & 0xFFFF_FFFF);
                        var bFrame = new BroadcastFrame(frameId++, tsMs, frame.Width, frame.Height, jpeg);

                        // 5) Phân phối đồng thời tới tất cả subscribers
                        foreach (var kvp in _subscribers)
                        {
                            kvp.Value.Writer.TryWrite(bFrame);
                        }

                        lastSentMs = Environment.TickCount64;
                    }
                    else if (jpeg.Length > _options.MaxFrameBytes)
                    {
                        _logger.LogWarning("Broadcaster: frame {Id} JPEG {Len} B exceeds MaxFrameBytes — dropped",
                            frameId, jpeg.Length);
                    }
                    else
                    {
                        detector?.Reset();
                    }
                }
            }

            // 6) Throttle tốc độ khung hình
            var interval = (int)Math.Max(1, Math.Round(1000.0 / Math.Max(1.0, effectiveFps)));
            if (unchangedStreak >= IdleStreakThreshold)
            {
                interval = Math.Max(interval, IdlePollMs);
            }

            var sleep = interval - (int)sw.ElapsedMilliseconds;
            if (sleep > 0)
            {
                await Task.Delay(sleep, stoppingToken);
            }
            else
            {
                await Task.Yield();
            }
        }

        _logger.LogInformation("ScreenCaptureBroadcaster: service stopped");
    }

    private static unsafe bool HasFrameChanged(FrameChangeDetector detector, CapturedFrame frame)
    {
        var length = (long)frame.BytesPerRow * frame.Height;
        if (length <= 0 || length > int.MaxValue) return true;

        var pixels = frame.PixelPtr != IntPtr.Zero
            ? new ReadOnlySpan<byte>((void*)frame.PixelPtr, (int)length)
            : frame.PixelData.AsSpan(0, (int)Math.Min(length, frame.PixelData.Length));

        return detector.HasChanged(pixels, frame.Width, frame.Height, frame.BytesPerRow);
    }
}
