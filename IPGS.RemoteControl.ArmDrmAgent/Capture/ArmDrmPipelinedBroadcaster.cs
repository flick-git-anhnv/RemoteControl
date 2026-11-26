using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using IPGS.RemoteControl.ZcuAgent;
using IPGS.RemoteControl.ZcuAgent.Capture;
using IPGS.RemoteControl.ZcuAgent.Net;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IPGS.RemoteControl.ArmDrmAgent.Capture;

/// <summary>
/// Bộ phát khung hình 2 tầng bất đồng bộ (<c>Capture ∥ Encode</c>) cho <c>ArmDrmAgent</c>:
/// dùng đúng 2 ping-pong buffers (<c>_pixelBuffers[0..1]</c>) với cơ chế chuyển giao quyền sở hữu chặt chẽ
/// qua <c>_freeSlots</c> ↔ <c>_encodeQueue</c>, bảo đảm Stage 1 (Capture) KHÔNG BAO GIỜ ghi đè buffer
/// khi Stage 2 (Encode) đang nén. Tự động ngủ 0% CPU khi không có subscriber và bỏ qua
/// <see cref="FrameChangeDetector"/> khi <see cref="CapturedFrame.SkipChangeDetection"/> = <c>true</c>.
/// </summary>
internal sealed class ArmDrmPipelinedBroadcaster : BackgroundService, IScreenCaptureBroadcaster
{
    private readonly record struct PendingEncodeItem(
        int BufferIndex,
        int Width,
        int Height,
        int BytesPerRow,
        int Quality);

    private readonly IScreenCapturer _capturer;
    private readonly IFrameEncoder _encoder;
    private readonly IDesktopPlatformService _platform;
    private readonly AgentOptions _options;
    private readonly ILogger<ArmDrmPipelinedBroadcaster> _logger;

    private readonly ConcurrentDictionary<string, Channel<BroadcastFrame>> _subscribers = new();
    private readonly SemaphoreSlim _wakeSignal = new(0, int.MaxValue);

    private readonly byte[][] _pixelBuffers = [[], []];
    private readonly Channel<int> _freeSlots;
    private readonly Channel<PendingEncodeItem> _encodeQueue;
    private int _forceDetectorReset;

    private const int StaticRefreshMs = 2_000;
    private const int IdlePollMs = 100;
    private const int IdleStreakThreshold = 5;

    public int ActiveSubscribersCount => _subscribers.Count;
    public ScreenSize ScreenSize => _capturer.ScreenSize;

    public ArmDrmPipelinedBroadcaster(
        IScreenCapturer capturer,
        IFrameEncoder encoder,
        IDesktopPlatformService platform,
        IOptions<AgentOptions> options,
        ILogger<ArmDrmPipelinedBroadcaster> logger)
    {
        _capturer = capturer;
        _encoder = encoder;
        _platform = platform;
        _options = options.Value;
        _logger = logger;

        _freeSlots = Channel.CreateBounded<int>(new BoundedChannelOptions(2)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false,
        });
        _freeSlots.Writer.TryWrite(0);
        _freeSlots.Writer.TryWrite(1);

        _encodeQueue = Channel.CreateBounded<PendingEncodeItem>(new BoundedChannelOptions(1)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = true,
        });
    }

    public ChannelReader<BroadcastFrame> Subscribe(string subscriberId)
    {
        var channel = Channel.CreateBounded<BroadcastFrame>(new BoundedChannelOptions(1)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleWriter = true,
            SingleReader = true,
        });

        _subscribers[subscriberId] = channel;
        _logger.LogInformation("ArmDrmPipelinedBroadcaster: subscriber {Id} joined (total {Count})",
            subscriberId, _subscribers.Count);

        _wakeSignal.Release();
        return channel.Reader;
    }

    public void Unsubscribe(string subscriberId)
    {
        if (_subscribers.TryRemove(subscriberId, out var channel))
        {
            channel.Writer.TryComplete();
            _logger.LogInformation("ArmDrmPipelinedBroadcaster: subscriber {Id} left (remaining {Count})",
                subscriberId, _subscribers.Count);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("ArmDrmPipelinedBroadcaster: 2-stage async pipeline initialized");

        var stage2Task = Task.Run(() => RunEncodeLoopAsync(stoppingToken), CancellationToken.None);

        var detector = _options.SkipUnchangedFrames ? new FrameChangeDetector() : null;
        var sw = Stopwatch.StartNew();
        long lastQueuedOrSentMs = 0L;
        var unchangedStreak = 0;

        using var sampler = _platform.CreateLoadSampler();
        if (_options.CpuAdaptive)
            sampler.Start(stoppingToken);

        var lastSampledTimestamp = 0L;
        var fpsController = new AdaptiveFpsController(
            maxFps: _options.TargetFps,
            minFps: _options.MinFps,
            enabled: _options.CpuAdaptive);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                while (_subscribers.IsEmpty && !stoppingToken.IsCancellationRequested)
                {
                    unchangedStreak = 0;
                    detector?.Reset();
                    await _wakeSignal.WaitAsync(stoppingToken);
                }

                if (stoppingToken.IsCancellationRequested) break;

                sw.Restart();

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

                var slot = await _freeSlots.Reader.ReadAsync(stoppingToken);
                var queuedToStage2 = false;
                try
                {
                    if (Interlocked.Exchange(ref _forceDetectorReset, 0) != 0)
                        detector?.Reset();

                    var frame = CaptureIntoPingPongSlot(slot);
                    if (frame is not null)
                    {
                        bool changed;
                        if (frame.SkipChangeDetection)
                        {
                            detector?.Reset();
                            changed = true;
                        }
                        else
                        {
                            changed = detector is null || HasFrameChanged(detector, frame);
                        }

                        var nowMs = Environment.TickCount64;
                        if (!changed && nowMs - lastQueuedOrSentMs < StaticRefreshMs)
                        {
                            unchangedStreak++;
                        }
                        else
                        {
                            unchangedStreak = 0;
                            lastQueuedOrSentMs = nowMs;

                            var item = new PendingEncodeItem(
                                slot, frame.Width, frame.Height, frame.BytesPerRow, targetQuality);
                            await _encodeQueue.Writer.WriteAsync(item, stoppingToken);
                            queuedToStage2 = true;
                        }
                    }
                }
                finally
                {
                    if (!queuedToStage2)
                        _freeSlots.Writer.TryWrite(slot);
                }

                var interval = (int)Math.Max(1, Math.Round(1000.0 / Math.Max(1.0, effectiveFps)));
                if (unchangedStreak >= IdleStreakThreshold)
                    interval = Math.Max(interval, IdlePollMs);

                var sleep = interval - (int)sw.ElapsedMilliseconds;
                if (sleep > 0)
                    await Task.Delay(sleep, stoppingToken);
                else
                    await Task.Yield();
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown
        }
        finally
        {
            _encodeQueue.Writer.TryComplete();
            await stage2Task;

            _pixelBuffers[0] = [];
            _pixelBuffers[1] = [];
            foreach (var kvp in _subscribers)
                kvp.Value.Writer.TryComplete();

            _logger.LogInformation("ArmDrmPipelinedBroadcaster: service stopped");
        }
    }

    private async Task RunEncodeLoopAsync(CancellationToken stoppingToken)
    {
        uint frameId = 1;
        while (await _encodeQueue.Reader.WaitToReadAsync(CancellationToken.None))
        {
            while (_encodeQueue.Reader.TryRead(out var item))
            {
                try
                {
                    if (!stoppingToken.IsCancellationRequested && !_subscribers.IsEmpty)
                        EncodeAndPublish(in item, ref frameId);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "ArmDrmPipelinedBroadcaster: Stage 2 encode/broadcast error");
                    Interlocked.Exchange(ref _forceDetectorReset, 1);
                }
                finally
                {
                    _freeSlots.Writer.TryWrite(item.BufferIndex);
                }
            }
        }
    }

    private void EncodeAndPublish(in PendingEncodeItem item, ref uint frameId)
    {
        var encodeFrame = new CapturedFrame
        {
            PixelData   = _pixelBuffers[item.BufferIndex],
            Width       = item.Width,
            Height      = item.Height,
            BytesPerRow = item.BytesPerRow,
        };

        var jpeg = _encoder.EncodeJpeg(encodeFrame, item.Quality);
        if (jpeg.Length > 0 && jpeg.Length <= _options.MaxFrameBytes)
        {
            var tsMs = (uint)(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() & 0xFFFF_FFFF);
            var bFrame = new BroadcastFrame(frameId++, tsMs, item.Width, item.Height, jpeg);
            foreach (var kvp in _subscribers)
                kvp.Value.Writer.TryWrite(bFrame);
        }
        else if (jpeg.Length > _options.MaxFrameBytes)
        {
            _logger.LogWarning("ArmDrmPipelinedBroadcaster: frame {Id} JPEG {Len} B exceeds MaxFrameBytes — dropped",
                frameId, jpeg.Length);
        }
        else
        {
            Interlocked.Exchange(ref _forceDetectorReset, 1);
        }
    }

    private CapturedFrame? CaptureIntoPingPongSlot(int slot)
    {
        if (_capturer is IBufferTargetScreenCapturer targetCapturer)
        {
            var size = targetCapturer.ScreenSize;
            if (size.Width > 0 && size.Height > 0 && EnsurePingPongBuffer(slot, size.Width, size.Height))
            {
                var captured = targetCapturer.CaptureIntoBuffer(_pixelBuffers[slot]);
                if (captured is not null) return captured;

                // Nếu kích thước màn hình vừa đổi tăng lên khiến buffer cũ thiếu, resize và thử lại 1 lần.
                var updated = targetCapturer.ScreenSize;
                if (updated.Width > 0 && updated.Height > 0 &&
                    (updated.Width != size.Width || updated.Height != size.Height) &&
                    EnsurePingPongBuffer(slot, updated.Width, updated.Height))
                {
                    return targetCapturer.CaptureIntoBuffer(_pixelBuffers[slot]);
                }

                return null;
            }
        }

        // Fallback cho IScreenCapturer chuẩn (hoặc test mock chỉ cài Capture()): copy vào ping-pong slot để giữ bất biến ownership.
        var frame = _capturer.Capture();
        if (frame is null || frame.Width <= 0 || frame.Height <= 0) return null;
        if (!EnsurePingPongBuffer(slot, frame.Width, frame.Height)) return null;

        var dst = _pixelBuffers[slot];
        var dstRowBytes = frame.Width * 4;
        if (frame.PixelPtr != IntPtr.Zero)
        {
            if (frame.BytesPerRow < dstRowBytes) return null;
            for (var y = 0; y < frame.Height; y++)
            {
                Marshal.Copy(
                    IntPtr.Add(frame.PixelPtr, y * frame.BytesPerRow),
                    dst,
                    y * dstRowBytes,
                    dstRowBytes);
            }
        }
        else
        {
            var minSrc = (long)(frame.Height - 1) * frame.BytesPerRow + dstRowBytes;
            if (frame.BytesPerRow < dstRowBytes || frame.PixelData is null || frame.PixelData.Length < minSrc)
                return null;

            if (frame.BytesPerRow == dstRowBytes)
            {
                Buffer.BlockCopy(frame.PixelData, 0, dst, 0, dstRowBytes * frame.Height);
            }
            else
            {
                for (var y = 0; y < frame.Height; y++)
                    Buffer.BlockCopy(frame.PixelData, y * frame.BytesPerRow, dst, y * dstRowBytes, dstRowBytes);
            }
        }

        return new CapturedFrame
        {
            PixelData           = dst,
            Width               = frame.Width,
            Height              = frame.Height,
            BytesPerRow         = dstRowBytes,
            SkipChangeDetection = frame.SkipChangeDetection,
        };
    }

    private bool EnsurePingPongBuffer(int slot, int width, int height)
    {
        var neededLong = (long)width * height * 4;
        if (neededLong <= 0 || neededLong > int.MaxValue) return false;
        var needed = (int)neededLong;
        if (_pixelBuffers[slot].Length < needed)
            _pixelBuffers[slot] = GC.AllocateUninitializedArray<byte>(needed);
        return true;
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

    public override void Dispose()
    {
        base.Dispose();
        _wakeSignal.Dispose();
    }
}
