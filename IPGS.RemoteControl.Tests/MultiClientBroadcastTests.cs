using System.Threading.Channels;
using IPGS.RemoteControl.Protocol;
using IPGS.RemoteControl.ZcuAgent;
using IPGS.RemoteControl.ZcuAgent.Auth;
using IPGS.RemoteControl.ZcuAgent.Capture;
using IPGS.RemoteControl.ZcuAgent.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace IPGS.RemoteControl.Tests;

[Trait("Cluster", "C03-AgentStreaming")]
public class MultiClientBroadcastTests
{
    private sealed class MockCapturer : IScreenCapturer
    {
        public ScreenSize ScreenSize { get; set; } = new(1920, 1080);
        public CapturedFrame? FrameToReturn { get; set; }
        public int CaptureCallCount { get; private set; }

        public CapturedFrame? Capture()
        {
            CaptureCallCount++;
            return FrameToReturn;
        }

        public void Initialize() { }
        public void Dispose() { }
    }

    private sealed class MockEncoder : IFrameEncoder
    {
        public byte[] EncodedBytes { get; set; } = [0xFF, 0xD8, 0xFF, 0xE0, 0x12, 0x34];
        public int EncodeCallCount { get; private set; }
        public int LastQuality { get; private set; }

        public ReadOnlyMemory<byte> EncodeJpeg(CapturedFrame frame, int quality)
        {
            EncodeCallCount++;
            LastQuality = quality;
            return EncodedBytes;
        }

        public void Dispose() { }
    }

    private sealed class MockPlatformService : IDesktopPlatformService
    {
        public string AgentName => "TestAgent";
        public IMachineLoadSampler CreateLoadSampler() => new DummySampler();
        public Task ShowChatNotificationAsync(string message, CancellationToken ct) => Task.CompletedTask;
        public string GatherSystemInfoJson() => "{}";
        public Task<bool> SetPrivacyModeAsync(bool enabled, CancellationToken ct) => Task.FromResult(enabled);

        private sealed class DummySampler : IMachineLoadSampler
        {
            public MachineLoad Current => new();
            public void Start(CancellationToken ct) { }
            public void Dispose() { }
        }
    }

    [Fact]
    public void AgentOptions_MaxConcurrentClients_DefaultsToThree()
    {
        var options = new AgentOptions();
        Assert.Equal(3, options.MaxConcurrentClients);
        Assert.Equal(3, options.EffectiveMaxConcurrentClients);

        options.MaxConcurrentClients = 5;
        Assert.Equal(5, options.MaxConcurrentClients);
        Assert.Equal(5, options.EffectiveMaxConcurrentClients);
    }

    [Theory]
    [InlineData(0, 0)]    // 0 = Unlimited
    [InlineData(-1, 0)]   // Âm -> Chuẩn hóa về 0 (Unlimited)
    [InlineData(-99, 0)]  // Âm lớn -> Chuẩn hóa về 0 (Unlimited)
    [InlineData(1, 1)]    // 1 client
    [InlineData(2, 2)]    // 2 clients
    [InlineData(3, 3)]    // 3 clients
    [InlineData(4, 4)]    // 4 clients
    [InlineData(5, 5)]    // 5 clients (trần tối đa cho phép)
    [InlineData(6, 5)]    // > 5 -> Ép về trần an toàn 5
    [InlineData(10, 5)]   // > 5 -> Ép về trần an toàn 5
    [InlineData(100, 5)]  // > 5 -> Ép về trần an toàn 5
    public void AgentOptions_EffectiveMaxConcurrentClients_NormalizedCorrectly(int input, int expected)
    {
        var options = new AgentOptions { MaxConcurrentClients = input };
        Assert.Equal(expected, options.EffectiveMaxConcurrentClients);
    }

    [Fact]
    public void Broadcaster_Subscribe_IncreasesActiveCount_AndUnsubscribeDecreases()
    {
        var capturer = new MockCapturer();
        var encoder = new MockEncoder();
        var platform = new MockPlatformService();
        var options = Options.Create(new AgentOptions());
        var logger = NullLogger<ScreenCaptureBroadcaster>.Instance;

        var broadcaster = new ScreenCaptureBroadcaster(capturer, encoder, platform, options, logger);
        Assert.Equal(0, broadcaster.ActiveSubscribersCount);

        var readerA = broadcaster.Subscribe("client-A");
        Assert.Equal(1, broadcaster.ActiveSubscribersCount);
        Assert.NotNull(readerA);

        var readerB = broadcaster.Subscribe("client-B");
        Assert.Equal(2, broadcaster.ActiveSubscribersCount);
        Assert.NotNull(readerB);

        broadcaster.Unsubscribe("client-A");
        Assert.Equal(1, broadcaster.ActiveSubscribersCount);

        broadcaster.Unsubscribe("client-B");
        Assert.Equal(0, broadcaster.ActiveSubscribersCount);
    }

    [Fact]
    public async Task Broadcaster_Unsubscribe_CompletesChannelWriter()
    {
        var capturer = new MockCapturer();
        var encoder = new MockEncoder();
        var platform = new MockPlatformService();
        var options = Options.Create(new AgentOptions());
        var logger = NullLogger<ScreenCaptureBroadcaster>.Instance;

        var broadcaster = new ScreenCaptureBroadcaster(capturer, encoder, platform, options, logger);
        var reader = broadcaster.Subscribe("client-temp");

        broadcaster.Unsubscribe("client-temp");

        // Khi writer hoàn thành, WaitToReadAsync sẽ trả về false
        var hasMore = await reader.WaitToReadAsync();
        Assert.False(hasMore);
    }

    [Fact]
    public async Task Broadcaster_DropsOldest_WhenSubscriberIsSlow()
    {
        // Kiểm thử cơ chế Channel bounded capacity 1 + DropOldest
        var channel = Channel.CreateBounded<BroadcastFrame>(new BoundedChannelOptions(1)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleWriter = true,
            SingleReader = true
        });

        var frame1 = new BroadcastFrame(1, 100, 1920, 1080, new byte[] { 1, 1, 1 });
        var frame2 = new BroadcastFrame(2, 200, 1920, 1080, new byte[] { 2, 2, 2 });

        // Ghi 2 frame liên tiếp khi consumer chưa kịp đọc
        var written1 = channel.Writer.TryWrite(frame1);
        var written2 = channel.Writer.TryWrite(frame2);

        Assert.True(written1);
        Assert.True(written2);

        // Consumer đọc frame: PHẢI là frame2 (frame mới nhất), frame1 đã bị drop
        var readFrame = await channel.Reader.ReadAsync();
        Assert.Equal(2u, readFrame.FrameId);
        Assert.Equal(200u, readFrame.TimestampMs);

        // Không còn frame nào trong hàng đợi
        Assert.False(channel.Reader.TryRead(out _));
    }

    [Fact]
    public async Task Broadcaster_FanOut_MultipleSubscribersReceiveFrames()
    {
        var capturer = new MockCapturer();
        var encoder = new MockEncoder();
        var platform = new MockPlatformService();
        var options = Options.Create(new AgentOptions
        {
            TargetFps = 30,
            SkipUnchangedFrames = false,
            CpuAdaptive = false
        });
        var logger = NullLogger<ScreenCaptureBroadcaster>.Instance;

        var fakePixels = new byte[800 * 600 * 4];
        capturer.FrameToReturn = new CapturedFrame
        {
            PixelData = fakePixels,
            Width = 800,
            Height = 600,
            BytesPerRow = 800 * 4
        };

        using var cts = new CancellationTokenSource();
        var broadcaster = new ScreenCaptureBroadcaster(capturer, encoder, platform, options, logger);

        var readerA = broadcaster.Subscribe("sub-A");
        var readerB = broadcaster.Subscribe("sub-B");

        // Chạy broadcaster nền
        var broadcastTask = broadcaster.StartAsync(cts.Token);

        // Chờ nhận frame trên cả 2 subscriber
        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        var frameA = await readerA.ReadAsync(timeoutCts.Token);
        var frameB = await readerB.ReadAsync(timeoutCts.Token);

        Assert.NotNull(frameA);
        Assert.NotNull(frameB);
        Assert.Equal(800, frameA.Width);
        Assert.Equal(800, frameB.Width);
        Assert.Equal(frameA.FrameId, frameB.FrameId);
        Assert.Equal(encoder.EncodedBytes.Length, frameA.JpegData.Length);
        Assert.Equal(encoder.EncodedBytes.Length, frameB.JpegData.Length);

        // Dừng broadcaster
        await cts.CancelAsync();
        await broadcaster.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Broadcaster_SkipChangeDetection_BypassesCompareOnlyWhenTrue()
    {
        var capturer = new MockCapturer();
        var encoder = new MockEncoder();
        var platform = new MockPlatformService();
        var options = Options.Create(new AgentOptions
        {
            TargetFps = 30,
            SkipUnchangedFrames = true,
            CpuAdaptive = false
        });
        var pixels = new byte[64 * 64 * 4];
        Array.Fill(pixels, (byte)0x33);

        var skipFrame = new CapturedFrame
        {
            PixelData = pixels,
            Width = 64,
            Height = 64,
            BytesPerRow = 64 * 4,
            SkipChangeDetection = true
        };
        var normalFrame = new CapturedFrame
        {
            PixelData = pixels,
            Width = 64,
            Height = 64,
            BytesPerRow = 64 * 4,
            SkipChangeDetection = false
        };
        capturer.FrameToReturn = skipFrame;

        using var broadcaster = new ScreenCaptureBroadcaster(
            capturer, encoder, platform, options, NullLogger<ScreenCaptureBroadcaster>.Instance);
        var reader = broadcaster.Subscribe("sub-skip");
        await broadcaster.StartAsync(CancellationToken.None);
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            _ = await reader.ReadAsync(timeout.Token);
            await Task.Delay(250, timeout.Token);
            Assert.True(encoder.EncodeCallCount >= 4);

            capturer.FrameToReturn = normalFrame;
            await Task.Delay(80, timeout.Token);
            var baseCount = encoder.EncodeCallCount;
            await Task.Delay(300, timeout.Token);
            Assert.True(encoder.EncodeCallCount - baseCount <= 1);
        }
        finally
        {
            await broadcaster.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public void TcpServer_DiResolution_WorksForBothConcreteAndInterfaceBroadcaster()
    {
        // 1) Kiểu ZcuAgent / WinAgent: chỉ đăng ký ScreenCaptureBroadcaster cụ thể
        var sc1 = new ServiceCollection();
        sc1.AddLogging();
        sc1.Configure<AgentOptions>(_ => { });
        sc1.AddSingleton<AuthManager>();
        sc1.AddSingleton<IScreenCapturer, MockCapturer>();
        sc1.AddSingleton<IFrameEncoder, MockEncoder>();
        sc1.AddSingleton<IMouseInjector, DummyMouse>();
        sc1.AddSingleton<IKeyboardInjector, DummyKeyboard>();
        sc1.AddSingleton<IClipboardService, FakeClipboard>();
        sc1.AddSingleton<IMonitorProvider, TwoMonitors>();
        sc1.AddSingleton<IDesktopPlatformService, MockPlatformService>();
        sc1.AddSingleton<ScreenCaptureBroadcaster>();
        sc1.AddSingleton<TcpServer>();

        using var sp1 = sc1.BuildServiceProvider();
        Assert.NotNull(sp1.GetRequiredService<TcpServer>());

        // 2) Kiểu ArmDrmAgent: chỉ đăng ký IScreenCaptureBroadcaster
        var sc2 = new ServiceCollection();
        sc2.AddLogging();
        sc2.Configure<AgentOptions>(_ => { });
        sc2.AddSingleton<AuthManager>();
        sc2.AddSingleton<IScreenCapturer, MockCapturer>();
        sc2.AddSingleton<IFrameEncoder, MockEncoder>();
        sc2.AddSingleton<IMouseInjector, DummyMouse>();
        sc2.AddSingleton<IKeyboardInjector, DummyKeyboard>();
        sc2.AddSingleton<IClipboardService, FakeClipboard>();
        sc2.AddSingleton<IMonitorProvider, TwoMonitors>();
        sc2.AddSingleton<IDesktopPlatformService, MockPlatformService>();
        sc2.AddSingleton<IScreenCaptureBroadcaster>(sp => sp.GetRequiredService<ScreenCaptureBroadcaster>());
        sc2.AddSingleton<ScreenCaptureBroadcaster>();
        sc2.AddSingleton<TcpServer>();

        using var sp2 = sc2.BuildServiceProvider();
        Assert.NotNull(sp2.GetRequiredService<TcpServer>());
    }

    private sealed class DummyMouse : IMouseInjector
    {
        public void Initialize() { }
        public void Move(int x, int y) { }
        public void Button(MouseButton button, bool isDown) { }
        public void Dispose() { }
    }

    private sealed class DummyKeyboard : IKeyboardInjector
    {
        public void Initialize() { }
        public void SendKey(uint keysym, bool isDown) { }
        public void SendRawKey(byte keycode, bool isDown) { }
        public void ReleaseAllKeys() { }
        public void Dispose() { }
    }

    // R4 (2026-11-18): đã bỏ 2 test chỉ CHÉP LẠI thuật toán (CollaborativeInput_MouseMoveCoalescing_LatestCoordinateWins,
    // DynamicAdaptiveTuning_CalculatesExpectedFpsAndQuality) — luôn đạt dù code thật sai. Thay bằng test gọi code thật:
    // InputCoalescingTests.MouseMovesQueuedWhileInjectorBusy_AreCoalescedToLatest và
    // BroadcasterTuningTests.JpegQuality_IsCappedByNumberOfViewers / CaptureRate_IsCappedByNumberOfViewers (LogicDefectTests.cs).
}
