using System.Runtime.InteropServices;
using System.Text.Json;
using IPGS.RemoteControl.ArmDrmAgent.Capture;
using IPGS.RemoteControl.ArmDrmAgent.Input;
using IPGS.RemoteControl.ArmDrmAgent.Interop;
using IPGS.RemoteControl.ArmDrmAgent.Platform;
using IPGS.RemoteControl.CcuClient;
using IPGS.RemoteControl.Protocol;
using IPGS.RemoteControl.ZcuAgent;
using IPGS.RemoteControl.ZcuAgent.Capture;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace IPGS.RemoteControl.Tests;

/// <summary>
/// Cụm C14 — Unit Tests cho <c>IPGS.RemoteControl.ArmDrmAgent</c> (chạy độc lập trên Windows/Linux, không cần DRM/evdev thật).
/// </summary>
[Trait("Cluster", "C14-ArmDrm")]
public class ArmDrmAgentTests
{
    [Fact]
    public void TC_DRM_01_PixelConverter_Ar24AndXr24_WithAndWithoutPadding_ConvertsExactBgra()
    {
        const int w = 3, h = 2;

        // 1) Không padding (pitch == width * 4)
        byte[] srcTight =
        [
            10, 20, 30, 255,   40, 50, 60, 255,   70, 80, 90, 255,
            11, 21, 31, 255,   41, 51, 61, 255,   71, 81, 91, 255,
        ];
        var dstTight = new byte[w * h * 4];
        Assert.True(DrmPixelConverter.ConvertToBgra8888(srcTight, w, h, w * 4, 0, LibDrmInterop.DRM_FORMAT_ARGB8888, dstTight));
        Assert.Equal(srcTight, dstTight);

        // 2) Có stride padding (pitch > width * 4) và srcOffset > 0 (XR24)
        const int offset = 4;
        const int pitch = 16; // 12 byte pixel + 4 byte padding
        var srcPadded = new byte[offset + pitch * h];
        Array.Fill(srcPadded, (byte)0xAA);
        Buffer.BlockCopy(srcTight, 0, srcPadded, offset, 12);
        Buffer.BlockCopy(srcTight, 12, srcPadded, offset + pitch, 12);

        var dstPadded = new byte[w * h * 4];
        Assert.True(DrmPixelConverter.ConvertToBgra8888(srcPadded, w, h, pitch, offset, LibDrmInterop.DRM_FORMAT_XRGB8888, dstPadded));
        Assert.Equal(srcTight, dstPadded);
    }

    [Fact]
    public void TC_DRM_02_PixelConverter_Ab24Xb24AndRg16_ConvertsToBgra8888()
    {
        // AB24 / XB24: LE [R, G, B, A] -> BGRA [B, G, R, A]
        byte[] srcAbgr = [200, 100, 50, 255,  10, 20, 30, 128];
        var dst = new byte[8];
        Assert.True(DrmPixelConverter.ConvertToBgra8888(srcAbgr, 2, 1, 8, 0, LibDrmInterop.DRM_FORMAT_ABGR8888, dst));
        Assert.Equal(new byte[] { 50, 100, 200, 255,  30, 20, 10, 128 }, dst);

        Assert.True(DrmPixelConverter.ConvertToBgra8888(srcAbgr, 2, 1, 8, 0, LibDrmInterop.DRM_FORMAT_XBGR8888, dst));
        Assert.Equal(new byte[] { 50, 100, 200, 255,  30, 20, 10, 128 }, dst);

        // RG16 (RGB565 LE): Đỏ thuần (0xF800), Lục thuần (0x07E0), Lam thuần (0x001F)
        byte[] srcRgb565 =
        [
            0x00, 0xF8, // Red   (R=31, G=0, B=0)
            0xE0, 0x07, // Green (R=0, G=63, B=0)
            0x1F, 0x00, // Blue  (R=0, G=0, B=31)
        ];
        var dstRgb565 = new byte[3 * 4];
        Assert.True(DrmPixelConverter.ConvertToBgra8888(srcRgb565, 3, 1, 6, 0, LibDrmInterop.DRM_FORMAT_RGB565, dstRgb565));
        Assert.Equal(
            new byte[]
            {
                0, 0, 255, 255,
                0, 255, 0, 255,
                255, 0, 0, 255,
            },
            dstRgb565);
    }

    [Fact]
    public void TC_DRM_03_EvdevTouchMouseInjector_MapToAbs_MapsAndClampsWithoutSwappingAxes()
    {
        // Màn hình 800x1280, goodix-ts ABS_MT_POSITION_X=0..1280, ABS_MT_POSITION_Y=0..800
        Assert.Equal(0, EvdevTouchMouseInjector.MapToAbs(0, 800, 0, 1280));
        Assert.Equal(0, EvdevTouchMouseInjector.MapToAbs(0, 1280, 0, 800));

        var midX = EvdevTouchMouseInjector.MapToAbs(400, 800, 0, 1280);
        var midY = EvdevTouchMouseInjector.MapToAbs(640, 1280, 0, 800);
        Assert.InRange(midX, 639, 642);
        Assert.InRange(midY, 399, 401);

        Assert.Equal(1280, EvdevTouchMouseInjector.MapToAbs(799, 800, 0, 1280));
        Assert.Equal(800, EvdevTouchMouseInjector.MapToAbs(1279, 1280, 0, 800));

        // Clamp ngoài biên
        Assert.Equal(0, EvdevTouchMouseInjector.MapToAbs(-10, 800, 0, 1280));
        Assert.Equal(1280, EvdevTouchMouseInjector.MapToAbs(9999, 800, 0, 1280));
        Assert.Equal(0, EvdevTouchMouseInjector.MapToAbs(-10, 1280, 0, 800));
        Assert.Equal(800, EvdevTouchMouseInjector.MapToAbs(9999, 1280, 0, 800));
    }

    [Fact]
    public void TC_DRM_04_EvdevTouchMouseInjector_InputEventLayoutAndOrder_HoverDoesNotEmit()
    {
        Assert.Equal(24, Marshal.SizeOf<LinuxInputInterop.InputEvent>());
        Assert.Equal(24, Marshal.SizeOf<LinuxInputInterop.InputAbsInfo>());

        var press = EvdevTouchMouseInjector.BuildPressEvents(641, 400);
        Assert.Equal(5, press.Length);
        Assert.Equal((LinuxInputInterop.EV_ABS, LinuxInputInterop.ABS_MT_TRACKING_ID, 0), (press[0].Type, press[0].Code, press[0].Value));
        Assert.Equal((LinuxInputInterop.EV_ABS, LinuxInputInterop.ABS_MT_POSITION_X, 641), (press[1].Type, press[1].Code, press[1].Value));
        Assert.Equal((LinuxInputInterop.EV_ABS, LinuxInputInterop.ABS_MT_POSITION_Y, 400), (press[2].Type, press[2].Code, press[2].Value));
        Assert.Equal((LinuxInputInterop.EV_KEY, LinuxInputInterop.BTN_TOUCH, 1), (press[3].Type, press[3].Code, press[3].Value));
        Assert.Equal((LinuxInputInterop.EV_SYN, LinuxInputInterop.SYN_REPORT, 0), (press[4].Type, press[4].Code, press[4].Value));

        var captured = new List<LinuxInputInterop.InputEvent>();
        var capturer = new FakeCapturer { ScreenSize = new ScreenSize(800, 1280) };
        using var injector = new EvdevTouchMouseInjector(
            capturer,
            NullLogger<EvdevTouchMouseInjector>.Instance,
            events => captured.AddRange(events.ToArray()));

        // Hover khi chưa press → KHÔNG phát event nào
        injector.Move(100, 200);
        injector.Move(400, 640);
        Assert.Empty(captured);

        // Press trái -> kéo -> release
        injector.Button(MouseButton.Left, true);
        Assert.Equal(5, captured.Count);
        Assert.Equal(LinuxInputInterop.ABS_MT_POSITION_X, captured[1].Code);
        Assert.Equal(LinuxInputInterop.BTN_TOUCH, captured[3].Code);

        captured.Clear();
        injector.Move(799, 1279);
        Assert.Equal(3, captured.Count);
        Assert.Equal((LinuxInputInterop.ABS_MT_POSITION_X, 1280), (captured[0].Code, captured[0].Value));
        Assert.Equal((LinuxInputInterop.ABS_MT_POSITION_Y, 800), (captured[1].Code, captured[1].Value));

        captured.Clear();
        injector.Button(MouseButton.Right, true); // Chuột phải bỏ qua an toàn
        Assert.Empty(captured);

        injector.Button(MouseButton.Left, false);
        Assert.Equal(3, captured.Count);
        Assert.Equal((LinuxInputInterop.ABS_MT_TRACKING_ID, -1), (captured[0].Code, captured[0].Value));
        Assert.Equal((LinuxInputInterop.BTN_TOUCH, 0), (captured[1].Code, captured[1].Value));
    }

    [Fact]
    public void TC_DRM_05_NoopKeyboardInjector_DoesNotThrow()
    {
        using var kb = new NoopKeyboardInjector(NullLogger<NoopKeyboardInjector>.Instance);
        kb.Initialize();
        kb.SendKey(0x0041, true);
        kb.SendKey(0x0041, false);
        kb.SendRawKey(38, true);
        kb.SendRawKey(38, false);
        kb.ReleaseAllKeys();
    }

    [Fact]
    public async Task TC_DRM_06_ArmDrmClipboardService_RoundTripVietnameseAndFilesNoop()
    {
        var clip = new ArmDrmClipboardService();
        const string vnText = "Tiếng Việt UTF-8: ấ ầ ẩ ẫ ậ đ ư ơ";

        Assert.Null(await clip.GetTextAsync(CancellationToken.None));
        await clip.SetTextAsync(vnText, CancellationToken.None);
        Assert.Equal(vnText, await clip.GetTextAsync(CancellationToken.None));

        Assert.Null(await clip.GetFilePathsAsync(CancellationToken.None));
        Assert.False(clip.SetFiles(["/tmp/test.txt"]));
        clip.ReleaseFiles();
    }

    [Fact]
    public async Task TC_DRM_07_ArmDrmMonitorProvider_ReturnsSingleMonitorFromCapturerSize()
    {
        var capturer = new FakeCapturer { ScreenSize = new ScreenSize(800, 1280) };
        var provider = new ArmDrmMonitorProvider(capturer);

        var list = await provider.ListAsync(CancellationToken.None);
        var mon = Assert.Single(list);
        Assert.Equal((0, 0, 0, 800, 1280), (mon.Index, mon.X, mon.Y, mon.W, mon.H));
    }

    [Fact]
    public void TC_DRM_08_ArmDrmDesktopPlatformService_AgentNameAndSysInfoJson()
    {
        var dir = Directory.CreateTempSubdirectory("ipgs-armdrm-sysinfo-");
        try
        {
            var dtPath = Path.Combine(dir.FullName, "model");
            var cpuPath = Path.Combine(dir.FullName, "cpuinfo");
            var memPath = Path.Combine(dir.FullName, "meminfo");
            File.WriteAllText(dtPath, "Rockchip RV1126B-P EVB V14 Board\0");
            File.WriteAllText(cpuPath, "processor\t: 0\nCPU part\t: 0xd03\n");
            File.WriteAllText(memPath, "MemTotal:        1009664 kB\nMemFree:          123456 kB\n");

            var platform = new ArmDrmDesktopPlatformService(
                NullLogger<ArmDrmDesktopPlatformService>.Instance,
                dtPath, cpuPath, memPath);

            Assert.Equal("ArmDrmAgent", platform.AgentName);
            using var sampler = platform.CreateLoadSampler();
            Assert.Equal(0, sampler.Current.TimestampMs);

            var json = platform.GatherSystemInfoJson();
            using var doc = JsonDocument.Parse(json);
            Assert.Equal("Rockchip RV1126B-P EVB V14 Board", doc.RootElement.GetProperty("cpu").GetString());
            Assert.Equal("986 MB", doc.RootElement.GetProperty("memory").GetString());
            Assert.False(string.IsNullOrWhiteSpace(doc.RootElement.GetProperty("os").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(doc.RootElement.GetProperty("arch").GetString()));
        }
        finally
        {
            Directory.Delete(dir.FullName, recursive: true);
        }
    }

    [Fact]
    public async Task TC_DRM_09_ArmDrmPrivacyScreen_TogglesAndRestoresFromCrashMarker()
    {
        var dir = Directory.CreateTempSubdirectory("ipgs-armdrm-privacy-");
        try
        {
            var blDir = Path.Combine(dir.FullName, "backlight", "backlight");
            Directory.CreateDirectory(blDir);
            var brightnessFile = Path.Combine(blDir, "brightness");
            var markerFile = Path.Combine(dir.FullName, "privacy-marker");
            File.WriteAllText(brightnessFile, "200");

            var privacy = new ArmDrmPrivacyScreen(
                NullLogger.Instance,
                Path.Combine(dir.FullName, "backlight"),
                markerFile);

            // Bật -> brightness=0, marker=200, state=true
            Assert.True(await privacy.SetAsync(true, CancellationToken.None));
            Assert.Equal("0", File.ReadAllText(brightnessFile).Trim());
            Assert.True(File.Exists(markerFile));
            Assert.Equal("200", File.ReadAllText(markerFile).Trim());

            // Gọi bật lần 2 không ghi đè marker thành 0
            Assert.True(await privacy.SetAsync(true, CancellationToken.None));
            Assert.Equal("200", File.ReadAllText(markerFile).Trim());

            // Tắt -> brightness=200, xóa marker, state=false
            Assert.False(await privacy.SetAsync(false, CancellationToken.None));
            Assert.Equal("200", File.ReadAllText(brightnessFile).Trim());
            Assert.False(File.Exists(markerFile));

            // Giả lập crash: bật lại rồi khởi tạo instance mới
            Assert.True(await privacy.SetAsync(true, CancellationToken.None));
            Assert.Equal("0", File.ReadAllText(brightnessFile).Trim());

            _ = new ArmDrmPrivacyScreen(
                NullLogger.Instance,
                Path.Combine(dir.FullName, "backlight"),
                markerFile);
            Assert.Equal("200", File.ReadAllText(brightnessFile).Trim());
            Assert.False(File.Exists(markerFile));
        }
        finally
        {
            Directory.Delete(dir.FullName, recursive: true);
        }
    }

    [Fact]
    public async Task TC_DRM_10_LoopbackAgentHost_ArmDrmMocks_HelloAckAndMultiClientCopyingEncoder()
    {
        var dir = Directory.CreateTempSubdirectory("ipgs-armdrm-loopback-");
        try
        {
            var dtPath = Path.Combine(dir.FullName, "model");
            var memPath = Path.Combine(dir.FullName, "meminfo");
            File.WriteAllText(dtPath, "Rockchip RV1126B-P EVB V14 Board\0");
            File.WriteAllText(memPath, "MemTotal:        1009664 kB\n");

            var capturer = new FakeCapturer { ScreenSize = new ScreenSize(800, 1280) };
            var encoder = new CopyingFrameEncoder(new JpegEncoder(NullLogger<JpegEncoder>.Instance));
            var keyboard = new NoopKeyboardInjector(NullLogger<NoopKeyboardInjector>.Instance);
            var clipboard = new ArmDrmClipboardService();
            var monitors = new ArmDrmMonitorProvider(capturer);
            var platform = new ArmDrmDesktopPlatformService(
                NullLogger<ArmDrmDesktopPlatformService>.Instance,
                dtPath, Path.Combine(dir.FullName, "cpuinfo"), memPath);

            await using var host = await LoopbackAgentHost.StartAsync(
                configure: o => { o.MaxConcurrentClients = 3; o.TargetFps = 15; },
                encoder: encoder,
                capturer: capturer,
                keyboard: keyboard,
                clipboard: clipboard,
                monitors: monitors,
                platformOverride: platform);

            using var c1 = new RemoteControlClient();
            using var c2 = new RemoteControlClient();
            await c1.ConnectAsync("127.0.0.1", host.Port, LoopbackAgentHost.Token);
            await c2.ConnectAsync("127.0.0.1", host.Port, LoopbackAgentHost.Token);

            Assert.True(await Wait.UntilAsync(() =>
                c1.State == ConnectionState.Streaming && c2.State == ConnectionState.Streaming, 8000));

            Assert.Equal("ArmDrmAgent/1.3", c1.ServerName);
            Assert.Equal("ArmDrmAgent/1.3", c2.ServerName);
            Assert.Equal((800, 1280), (c1.ScreenWidth, c1.ScreenHeight));

            byte[]? jpeg1 = null, jpeg2 = null;
            c1.FrameReceived += (_, e) => jpeg1 ??= e.JpegData.ToArray();
            c2.FrameReceived += (_, e) => jpeg2 ??= e.JpegData.ToArray();
            Assert.True(await Wait.UntilAsync(() => jpeg1 is not null && jpeg2 is not null, 8000));

            Assert.True(jpeg1!.Length > 100 && jpeg1[0] == 0xFF && jpeg1[1] == 0xD8);
            Assert.True(jpeg2!.Length > 100 && jpeg2[0] == 0xFF && jpeg2[1] == 0xD8);

            // Kiểm tra CopyingFrameEncoder bọc ReusingBufferEncoder không bị đè buffer
            var reusing = new ReusingBufferEncoder();
            var copying = new CopyingFrameEncoder(reusing);
            var f = capturer.Capture()!;
            var a1 = copying.EncodeJpeg(f, 70);
            var snap1 = a1.ToArray();
            var a2 = copying.EncodeJpeg(f, 70);
            Assert.Equal(snap1, a1.ToArray());
            Assert.NotEqual(a1.ToArray(), a2.ToArray());

            await c1.DisconnectAsync();
            await c2.DisconnectAsync();
        }
        finally
        {
            Directory.Delete(dir.FullName, recursive: true);
        }
    }

    [Fact]
    public void TC_DRM_11_DrmModeFB2_LayoutMatchesLibdrm2AbiOnAarch64()
    {
        Assert.Equal(16, (int)Marshal.OffsetOf<LibDrmInterop.DrmModeFB2>(nameof(LibDrmInterop.DrmModeFB2.Modifier)));
        Assert.Equal(24, (int)Marshal.OffsetOf<LibDrmInterop.DrmModeFB2>(nameof(LibDrmInterop.DrmModeFB2.Flags)));
        Assert.Equal(28, (int)Marshal.OffsetOf<LibDrmInterop.DrmModeFB2>(nameof(LibDrmInterop.DrmModeFB2.Handles)));
        Assert.Equal(44, (int)Marshal.OffsetOf<LibDrmInterop.DrmModeFB2>(nameof(LibDrmInterop.DrmModeFB2.Pitches)));
        Assert.Equal(60, (int)Marshal.OffsetOf<LibDrmInterop.DrmModeFB2>(nameof(LibDrmInterop.DrmModeFB2.Offsets)));
    }

    [Fact]
    public void TC_DRM_12_DrmObjectPropsStructs_LayoutMatchesAarch64Lp64()
    {
        Assert.Equal(24, Marshal.SizeOf<LibDrmInterop.DrmModeObjProps>());
        Assert.Equal(0, (int)Marshal.OffsetOf<LibDrmInterop.DrmModeObjProps>(nameof(LibDrmInterop.DrmModeObjProps.CountProps)));
        Assert.Equal(8, (int)Marshal.OffsetOf<LibDrmInterop.DrmModeObjProps>(nameof(LibDrmInterop.DrmModeObjProps.Props)));
        Assert.Equal(16, (int)Marshal.OffsetOf<LibDrmInterop.DrmModeObjProps>(nameof(LibDrmInterop.DrmModeObjProps.PropValues)));

        Assert.Equal(88, Marshal.SizeOf<LibDrmInterop.DrmModePropRes>());
        Assert.Equal(0, (int)Marshal.OffsetOf<LibDrmInterop.DrmModePropRes>(nameof(LibDrmInterop.DrmModePropRes.PropId)));
        Assert.Equal(4, (int)Marshal.OffsetOf<LibDrmInterop.DrmModePropRes>(nameof(LibDrmInterop.DrmModePropRes.Flags)));
        Assert.Equal(8, (int)Marshal.OffsetOf<LibDrmInterop.DrmModePropRes>(nameof(LibDrmInterop.DrmModePropRes.Name)));
        Assert.Equal(40, (int)Marshal.OffsetOf<LibDrmInterop.DrmModePropRes>(nameof(LibDrmInterop.DrmModePropRes.CountValues)));
        Assert.Equal(48, (int)Marshal.OffsetOf<LibDrmInterop.DrmModePropRes>(nameof(LibDrmInterop.DrmModePropRes.Values)));
        Assert.Equal(56, (int)Marshal.OffsetOf<LibDrmInterop.DrmModePropRes>(nameof(LibDrmInterop.DrmModePropRes.CountEnums)));
        Assert.Equal(64, (int)Marshal.OffsetOf<LibDrmInterop.DrmModePropRes>(nameof(LibDrmInterop.DrmModePropRes.Enums)));
        Assert.Equal(72, (int)Marshal.OffsetOf<LibDrmInterop.DrmModePropRes>(nameof(LibDrmInterop.DrmModePropRes.CountBlobs)));
        Assert.Equal(80, (int)Marshal.OffsetOf<LibDrmInterop.DrmModePropRes>(nameof(LibDrmInterop.DrmModePropRes.BlobIds)));

        Assert.Equal(40, Marshal.SizeOf<LibDrmInterop.DrmModePropEnum>());
        Assert.Equal(0, (int)Marshal.OffsetOf<LibDrmInterop.DrmModePropEnum>(nameof(LibDrmInterop.DrmModePropEnum.Value)));
        Assert.Equal(8, (int)Marshal.OffsetOf<LibDrmInterop.DrmModePropEnum>(nameof(LibDrmInterop.DrmModePropEnum.Name)));

        Assert.Equal(3UL, LibDrmInterop.DRM_CLIENT_CAP_ATOMIC);
        Assert.Equal(0xEEEEEEEEu, LibDrmInterop.DRM_MODE_OBJECT_PLANE);
        Assert.Equal(0x3231564Eu, LibDrmInterop.DRM_FORMAT_NV12);
        Assert.Equal(0x3132564Eu, LibDrmInterop.DRM_FORMAT_NV21);
    }

    [Fact]
    public void TC_DRM_13_PixelConverter_Nv12AndNv21_ContiguousAndTwoPlaneWithPadding_Bt601AndBt709()
    {
        (byte R, byte G, byte B)[] colors =
        [
            (0, 0, 0),
            (255, 255, 255),
            (255, 0, 0),
            (0, 255, 0),
            (0, 0, 255),
        ];

        const int w = 4, h = 4;

        // 1) NV12 1-buffer contiguous không padding (BT.601 Limited & Full)
        foreach (var range in new[] { DrmYuvColorRange.Limited, DrmYuvColorRange.Full })
        {
            foreach (var (r, g, b) in colors)
            {
                var buf = BuildSolidYuvBuffer(w, h, w, 0, w, w * h, isNv21: false, r, g, b, DrmYuvColorEncoding.Bt601, range);
                var dst = new byte[w * h * 4];
                Assert.True(DrmPixelConverter.ConvertNv12ToBgra8888(
                    buf, w, h, w, 0, w, w * h, LibDrmInterop.DRM_FORMAT_NV12, dst, DrmYuvColorEncoding.Bt601, range));
                AssertSolidColorBgra(dst, w, h, r, g, b, tolerance: 2);
            }
        }

        // 2) NV12 1-buffer contiguous có offset và stride padding (pitch > width)
        {
            const int yOffset = 16;
            const int yPitch = 8;
            const int uvPitch = 12;
            const int uvOffset = yOffset + yPitch * h + 8;
            var buf = BuildSolidYuvBuffer(w, h, yPitch, yOffset, uvPitch, uvOffset, isNv21: false, 255, 0, 0, DrmYuvColorEncoding.Bt601, DrmYuvColorRange.Limited);
            var dst = new byte[w * h * 4];
            Assert.True(DrmPixelConverter.ConvertNv12ToBgra8888(
                buf, w, h, yPitch, yOffset, uvPitch, uvOffset, LibDrmInterop.DRM_FORMAT_NV12, dst));
            AssertSolidColorBgra(dst, w, h, 255, 0, 0, tolerance: 2);
        }

        // 3) NV12 2-plane tách rời hoàn toàn (yPlane != uvPlane) có offset & padding
        {
            const int yOffset = 12, yPitch = 10;
            const int uvOffset = 6, uvPitch = 10;
            var (yPlane, uvPlane) = BuildSeparateSolidYuvPlanes(
                w, h, yPitch, yOffset, uvPitch, uvOffset, isNv21: false, 0, 255, 0, DrmYuvColorEncoding.Bt601, DrmYuvColorRange.Limited);
            var dst = new byte[w * h * 4];
            Assert.True(DrmPixelConverter.ConvertNv12ToBgra8888(
                yPlane, yPitch, yOffset, uvPlane, uvPitch, uvOffset, w, h, LibDrmInterop.DRM_FORMAT_NV12, dst));
            AssertSolidColorBgra(dst, w, h, 0, 255, 0, tolerance: 2);
        }

        // 4) NV21 (V trước U): đỏ giữ nguyên đỏ, lam giữ nguyên lam (không đảo kênh)
        foreach (var (r, g, b) in new (byte, byte, byte)[] { (255, 0, 0), (0, 0, 255) })
        {
            var buf = BuildSolidYuvBuffer(w, h, w, 0, w, w * h, isNv21: true, r, g, b, DrmYuvColorEncoding.Bt601, DrmYuvColorRange.Limited);
            var dst = new byte[w * h * 4];
            Assert.True(DrmPixelConverter.ConvertNv12ToBgra8888(
                buf, w, h, w, 0, w, w * h, LibDrmInterop.DRM_FORMAT_NV21, dst));
            AssertSolidColorBgra(dst, w, h, r, g, b, tolerance: 2);
        }

        // 5) BT.709 Limited (Đỏ, Lục, Trắng, Đen)
        foreach (var (r, g, b) in new (byte, byte, byte)[] { (255, 0, 0), (0, 255, 0), (255, 255, 255), (0, 0, 0) })
        {
            var buf = BuildSolidYuvBuffer(w, h, w, 0, w, w * h, isNv21: false, r, g, b, DrmYuvColorEncoding.Bt709, DrmYuvColorRange.Limited);
            var dst = new byte[w * h * 4];
            Assert.True(DrmPixelConverter.ConvertNv12ToBgra8888(
                buf, w, h, w, 0, w, w * h, LibDrmInterop.DRM_FORMAT_NV12, dst, DrmYuvColorEncoding.Bt709, DrmYuvColorRange.Limited));
            AssertSolidColorBgra(dst, w, h, r, g, b, tolerance: 2);
        }
    }

    [Fact]
    public void TC_DRM_14_PixelConverter_CropAndScaleNv12_AndSafeScreenClipping()
    {
        const int screenW = 800, screenH = 1280;
        var dst = new byte[screenW * screenH * 4];

        // 1) Crop góc phải-dưới (640,360,640,360) của NV12 1280x720 lên CRTC (40,200,720,405)
        const int srcW = 1280, srcH = 720;
        var nv12Hd = BuildQuadrantNv12Buffer(srcW, srcH,
            tl: (255, 0, 0),
            tr: (0, 0, 255),
            bl: (255, 255, 255),
            br: (0, 255, 0));

        Assert.True(DrmPixelConverter.ClearToOpaqueBlack(dst, screenW, screenH));
        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
            nv12Hd, srcW, 0,
            nv12Hd, srcW, srcW * srcH,
            srcW, srcH, LibDrmInterop.DRM_FORMAT_NV12,
            640UL << 16, 360UL << 16, 640UL << 16, 360UL << 16,
            40, 200, 720, 405,
            dst, screenW, screenH));

        // Bên trong (40..759, 200..604) phải là màu xanh lá (BR quadrant)
        AssertPixelApprox(dst, screenW, 40, 200, 0, 255, 0, 255, tolerance: 2);
        AssertPixelApprox(dst, screenW, 400, 400, 0, 255, 0, 255, tolerance: 2);
        AssertPixelApprox(dst, screenW, 759, 604, 0, 255, 0, 255, tolerance: 2);

        // Vùng ngoài giữ nguyên đen đục (0, 0, 0, 255)
        AssertPixelExact(dst, screenW, 0, 0, 0, 0, 0, 255);
        AssertPixelExact(dst, screenW, 39, 200, 0, 0, 0, 255);
        AssertPixelExact(dst, screenW, 760, 200, 0, 0, 0, 255);
        AssertPixelExact(dst, screenW, 40, 199, 0, 0, 0, 255);
        AssertPixelExact(dst, screenW, 40, 605, 0, 0, 0, 255);
        AssertPixelExact(dst, screenW, 799, 1279, 0, 0, 0, 255);

        // 2) Upscale NV12 640x480 -> 800x1280 full-screen
        var nv12Vga = BuildSolidYuvBuffer(640, 480, 640, 0, 640, 640 * 480, isNv21: false, 255, 0, 0, DrmYuvColorEncoding.Bt601, DrmYuvColorRange.Limited);
        Assert.True(DrmPixelConverter.ClearToOpaqueBlack(dst, screenW, screenH));
        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
            nv12Vga, 640, 0,
            nv12Vga, 640, 640 * 480,
            640, 480, LibDrmInterop.DRM_FORMAT_NV12,
            0UL, 0UL, 640UL << 16, 480UL << 16,
            0, 0, screenW, screenH,
            dst, screenW, screenH));
        AssertPixelApprox(dst, screenW, 0, 0, 0, 0, 255, 255, tolerance: 2);
        AssertPixelApprox(dst, screenW, 799, 1279, 0, 0, 255, 255, tolerance: 2);

        // 3) Clipping âm và vượt biên phải/dưới trên 800x1280 — không crash, sample đúng phần lộ
        var nv12Small = BuildSolidYuvBuffer(16, 16, 16, 0, 16, 16 * 16, isNv21: false, 0, 0, 255, DrmYuvColorEncoding.Bt601, DrmYuvColorRange.Limited);
        Assert.True(DrmPixelConverter.ClearToOpaqueBlack(dst, screenW, screenH));
        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
            nv12Small, 16, 0,
            nv12Small, 16, 16 * 16,
            16, 16, LibDrmInterop.DRM_FORMAT_NV12,
            0UL, 0UL, 16UL << 16, 16UL << 16,
            -50, -30, 200, 100,
            dst, screenW, screenH));
        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
            nv12Small, 16, 0,
            nv12Small, 16, 16 * 16,
            16, 16, LibDrmInterop.DRM_FORMAT_NV12,
            0UL, 0UL, 16UL << 16, 16UL << 16,
            750, 1230, 200, 100,
            dst, screenW, screenH));

        AssertPixelApprox(dst, screenW, 0, 0, 255, 0, 0, 255, tolerance: 2);
        AssertPixelApprox(dst, screenW, 149, 69, 255, 0, 0, 255, tolerance: 2);
        AssertPixelExact(dst, screenW, 150, 69, 0, 0, 0, 255);
        AssertPixelExact(dst, screenW, 149, 70, 0, 0, 0, 255);

        AssertPixelApprox(dst, screenW, 750, 1230, 255, 0, 0, 255, tolerance: 2);
        AssertPixelApprox(dst, screenW, 799, 1279, 255, 0, 0, 255, tolerance: 2);
        AssertPixelExact(dst, screenW, 749, 1230, 0, 0, 0, 255);
    }

    [Fact]
    public void TC_DRM_15_MultiPlaneCompositing_Nv12UnderlayAndAr24AlphaModes()
    {
        const int w = 8, h = 4;
        var nv12Green = BuildSolidYuvBuffer(w, h, w, 0, w, w * h, isNv21: false, 0, 255, 0, DrmYuvColorEncoding.Bt601, DrmYuvColorRange.Limited);
        var dst = new byte[w * h * 4];

        // Tạo overlay AR24 với 3 cột đại diện: alpha=0 (lộ nền), alpha=255 (che kín), alpha=128 (bán trong suốt)
        var ar24Premul = new byte[w * h * 4];
        var ar24Coverage = new byte[w * h * 4];
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var idx = (y * w + x) * 4;
                if (x < 2)
                {
                    // Alpha=0 transparent hole (camera preview region)
                    ar24Premul[idx] = ar24Premul[idx + 1] = ar24Premul[idx + 2] = ar24Premul[idx + 3] = 0;
                    ar24Coverage[idx] = ar24Coverage[idx + 1] = ar24Coverage[idx + 2] = ar24Coverage[idx + 3] = 0;
                }
                else if (x < 4)
                {
                    // Alpha=255 opaque UI: BGR=[200, 100, 50], A=255
                    ar24Premul[idx] = ar24Coverage[idx] = 200;
                    ar24Premul[idx + 1] = ar24Coverage[idx + 1] = 100;
                    ar24Premul[idx + 2] = ar24Coverage[idx + 2] = 50;
                    ar24Premul[idx + 3] = ar24Coverage[idx + 3] = 255;
                }
                else
                {
                    // Alpha=128 đỏ bán trong suốt: Pre-multiplied R=128, Coverage R=255
                    ar24Premul[idx] = 0; ar24Premul[idx + 1] = 0; ar24Premul[idx + 2] = 128; ar24Premul[idx + 3] = 128;
                    ar24Coverage[idx] = 0; ar24Coverage[idx + 1] = 0; ar24Coverage[idx + 2] = 255; ar24Coverage[idx + 3] = 128;
                }
            }
        }

        // A) PreMultiplied (blendMode=0, planeAlpha=65535)
        Assert.True(DrmPixelConverter.ClearToOpaqueBlack(dst, w, h));
        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
            nv12Green, w, 0, nv12Green, w, w * h, w, h, LibDrmInterop.DRM_FORMAT_NV12,
            0UL, 0UL, (ulong)w << 16, (ulong)h << 16, 0, 0, w, h, dst, w, h, DrmBlendMode.PreMultiplied, 65535u));
        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
            ar24Premul, w * 4, 0, ReadOnlySpan<byte>.Empty, 0, 0, w, h, LibDrmInterop.DRM_FORMAT_ARGB8888,
            0UL, 0UL, (ulong)w << 16, (ulong)h << 16, 0, 0, w, h, dst, w, h, DrmBlendMode.PreMultiplied, 65535u));

        AssertPixelApprox(dst, w, 0, 0, 0, 255, 0, 255, tolerance: 2);     // alpha=0 -> lộ NV12 xanh lá
        AssertPixelExact(dst, w, 2, 0, 200, 100, 50, 255);                 // alpha=255 -> UI đục
        AssertPixelApprox(dst, w, 5, 0, 0, 127, 128, 255, tolerance: 2);   // alpha=128 -> 50% đỏ + 50% xanh lá

        // B) Coverage (blendMode=1, planeAlpha=65535)
        Assert.True(DrmPixelConverter.ClearToOpaqueBlack(dst, w, h));
        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
            nv12Green, w, 0, nv12Green, w, w * h, w, h, LibDrmInterop.DRM_FORMAT_NV12,
            0UL, 0UL, (ulong)w << 16, (ulong)h << 16, 0, 0, w, h, dst, w, h, DrmBlendMode.Coverage, 65535u));
        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
            ar24Coverage, w * 4, 0, ReadOnlySpan<byte>.Empty, 0, 0, w, h, LibDrmInterop.DRM_FORMAT_ARGB8888,
            0UL, 0UL, (ulong)w << 16, (ulong)h << 16, 0, 0, w, h, dst, w, h, DrmBlendMode.Coverage, 65535u));

        AssertPixelApprox(dst, w, 0, 0, 0, 255, 0, 255, tolerance: 2);
        AssertPixelExact(dst, w, 2, 0, 200, 100, 50, 255);
        AssertPixelApprox(dst, w, 5, 0, 0, 127, 128, 255, tolerance: 2);

        // C) None (blendMode=2) với planeAlpha=65535 (bỏ qua alpha pixel -> ghi thẳng) và planeAlpha=32768 (blend 50%)
        Assert.True(DrmPixelConverter.ClearToOpaqueBlack(dst, w, h));
        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
            nv12Green, w, 0, nv12Green, w, w * h, w, h, LibDrmInterop.DRM_FORMAT_NV12,
            0UL, 0UL, (ulong)w << 16, (ulong)h << 16, 0, 0, w, h, dst, w, h, DrmBlendMode.None, 65535u));
        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
            ar24Coverage, w * 4, 0, ReadOnlySpan<byte>.Empty, 0, 0, w, h, LibDrmInterop.DRM_FORMAT_ARGB8888,
            0UL, 0UL, (ulong)w << 16, (ulong)h << 16, 0, 0, w, h, dst, w, h, DrmBlendMode.None, 65535u));
        AssertPixelExact(dst, w, 0, 0, 0, 0, 0, 255);     // alpha pixel=0 bị bỏ qua -> đen đục
        AssertPixelExact(dst, w, 5, 0, 0, 0, 255, 255);   // alpha pixel=128 bị bỏ qua -> đỏ đục

        // D) planeAlpha = 32768 (~50%) trên Coverage & PreMultiplied & NV12 underlay
        Assert.True(DrmPixelConverter.ClearToOpaqueBlack(dst, w, h));
        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
            nv12Green, w, 0, nv12Green, w, w * h, w, h, LibDrmInterop.DRM_FORMAT_NV12,
            0UL, 0UL, (ulong)w << 16, (ulong)h << 16, 0, 0, w, h, dst, w, h, DrmBlendMode.Coverage, 32768u));
        AssertPixelApprox(dst, w, 0, 0, 0, 128, 0, 255, tolerance: 2); // 50% xanh lá trên nền đen
        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
            ar24Coverage, w * 4, 0, ReadOnlySpan<byte>.Empty, 0, 0, w, h, LibDrmInterop.DRM_FORMAT_ARGB8888,
            0UL, 0UL, (ulong)w << 16, (ulong)h << 16, 0, 0, w, h, dst, w, h, DrmBlendMode.Coverage, 32768u));
        AssertPixelApprox(dst, w, 2, 0, 100, 114, 25, 255, tolerance: 2); // 50% của [200,100,50] trên [0,128,0]

        Assert.True(DrmPixelConverter.ClearToOpaqueBlack(dst, w, h));
        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
            nv12Green, w, 0, nv12Green, w, w * h, w, h, LibDrmInterop.DRM_FORMAT_NV12,
            0UL, 0UL, (ulong)w << 16, (ulong)h << 16, 0, 0, w, h, dst, w, h, DrmBlendMode.None, 65535u));
        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
            ar24Premul, w * 4, 0, ReadOnlySpan<byte>.Empty, 0, 0, w, h, LibDrmInterop.DRM_FORMAT_ARGB8888,
            0UL, 0UL, (ulong)w << 16, (ulong)h << 16, 0, 0, w, h, dst, w, h, DrmBlendMode.PreMultiplied, 32768u));
        AssertPixelApprox(dst, w, 2, 0, 100, 177, 25, 255, tolerance: 2); // 50% của [200,100,50] trên [0,255,0]
    }

    [Fact]
    public void TC_DRM_16_PlaneSortingAndFastPathEligibility()
    {
        var planes = new List<DrmActivePlaneInfo>
        {
            new() { PlaneId = 80, Zpos = 1, FbId = 10 },
            new() { PlaneId = 74, Zpos = 0, FbId = 11 },
            new() { PlaneId = 59, Zpos = 1, FbId = 12 },
            new() { PlaneId = 40, Zpos = 0, FbId = 13 },
        };

        DrmScreenCapturer.SortActivePlanes(planes);
        Assert.Equal([40u, 74u, 59u, 80u], planes.Select(p => p.PlaneId).ToArray());

        var validFastPlane = new DrmActivePlaneInfo
        {
            PlaneId = 59,
            FbId = 100,
            CrtcId = 73,
            CrtcX = 0,
            CrtcY = 0,
            CrtcW = 800,
            CrtcH = 1280,
            HasCrtcRect = true,
            SrcX16 = 0,
            SrcY16 = 0,
            SrcW16 = 800UL << 16,
            SrcH16 = 1280UL << 16,
            HasSrcRect = true,
            Zpos = 1,
            Alpha = 65535u,
            BlendMode = DrmBlendMode.PreMultiplied,
        };

        foreach (var fmt in new[]
        {
            LibDrmInterop.DRM_FORMAT_ARGB8888,
            LibDrmInterop.DRM_FORMAT_XRGB8888,
            LibDrmInterop.DRM_FORMAT_ABGR8888,
            LibDrmInterop.DRM_FORMAT_XBGR8888,
            LibDrmInterop.DRM_FORMAT_RGB565,
        })
        {
            Assert.True(DrmScreenCapturer.ShouldUseSinglePlaneFastPath(1, in validFastPlane, fmt, 800, 1280, 800, 1280));
        }

        // Multi-plane -> false
        Assert.False(DrmScreenCapturer.ShouldUseSinglePlaneFastPath(2, in validFastPlane, LibDrmInterop.DRM_FORMAT_ARGB8888, 800, 1280, 800, 1280));
        Assert.False(DrmScreenCapturer.ShouldUseSinglePlaneFastPath(0, in validFastPlane, LibDrmInterop.DRM_FORMAT_ARGB8888, 800, 1280, 800, 1280));

        // NV12 / NV21 -> false
        Assert.False(DrmScreenCapturer.ShouldUseSinglePlaneFastPath(1, in validFastPlane, LibDrmInterop.DRM_FORMAT_NV12, 800, 1280, 800, 1280));
        Assert.False(DrmScreenCapturer.ShouldUseSinglePlaneFastPath(1, in validFastPlane, LibDrmInterop.DRM_FORMAT_NV21, 800, 1280, 800, 1280));

        // FB size != screen size -> false
        Assert.False(DrmScreenCapturer.ShouldUseSinglePlaneFastPath(1, in validFastPlane, LibDrmInterop.DRM_FORMAT_ARGB8888, 640, 480, 800, 1280));

        // CRTC crop/offset -> false
        var crtcMoved = validFastPlane;
        crtcMoved.CrtcX = 10;
        Assert.False(DrmScreenCapturer.ShouldUseSinglePlaneFastPath(1, in crtcMoved, LibDrmInterop.DRM_FORMAT_ARGB8888, 800, 1280, 800, 1280));

        // SRC crop -> false
        var srcCropped = validFastPlane;
        srcCropped.SrcW16 = 400UL << 16;
        Assert.False(DrmScreenCapturer.ShouldUseSinglePlaneFastPath(1, in srcCropped, LibDrmInterop.DRM_FORMAT_ARGB8888, 800, 1280, 800, 1280));

        // planeAlpha < 65535 -> false
        var dimmed = validFastPlane;
        dimmed.Alpha = 32768u;
        Assert.False(DrmScreenCapturer.ShouldUseSinglePlaneFastPath(1, in dimmed, LibDrmInterop.DRM_FORMAT_ARGB8888, 800, 1280, 800, 1280));
    }

    [Fact]
    public void TC_DRM_17_PixelConverter_BoundsChecks_OddDimensions_AndOutOfRangeSrcClamping()
    {
        var dst = new byte[16 * 16 * 4];
        var smallRgb = new byte[4 * 4 * 4];
        var smallY = new byte[4 * 4];
        var smallUv = new byte[4 * 2];

        // 1) Từ chối buffer thiếu byte, pitch nhỏ hơn minimum row, offset âm hoặc đẩy vượt len
        Assert.False(DrmPixelConverter.CompositePlaneToBgra8888(
            smallRgb.AsSpan(0, 60), 16, 0, ReadOnlySpan<byte>.Empty, 0, 0,
            4, 4, LibDrmInterop.DRM_FORMAT_ARGB8888,
            0UL, 0UL, 4UL << 16, 4UL << 16, 0, 0, 4, 4, dst, 4, 4));

        Assert.False(DrmPixelConverter.CompositePlaneToBgra8888(
            smallRgb, 12, 0, ReadOnlySpan<byte>.Empty, 0, 0, // pitch < 4*4
            4, 4, LibDrmInterop.DRM_FORMAT_ARGB8888,
            0UL, 0UL, 4UL << 16, 4UL << 16, 0, 0, 4, 4, dst, 4, 4));

        Assert.False(DrmPixelConverter.CompositePlaneToBgra8888(
            smallRgb, 16, 8, ReadOnlySpan<byte>.Empty, 0, 0, // offset đẩy req0 vượt len
            4, 4, LibDrmInterop.DRM_FORMAT_ARGB8888,
            0UL, 0UL, 4UL << 16, 4UL << 16, 0, 0, 4, 4, dst, 4, 4));

        // 2) Từ chối NV12/NV21 thiếu plane1, pitch1 < minChromaRow hoặc uvOffset đẩy vượt plane1Len
        Assert.False(DrmPixelConverter.CompositePlaneToBgra8888(
            smallY, 4, 0, ReadOnlySpan<byte>.Empty, 4, 0,
            4, 4, LibDrmInterop.DRM_FORMAT_NV12,
            0UL, 0UL, 4UL << 16, 4UL << 16, 0, 0, 4, 4, dst, 4, 4));

        Assert.False(DrmPixelConverter.CompositePlaneToBgra8888(
            smallY, 4, 0, smallUv, 2, 0, // pitch1 < 4
            4, 4, LibDrmInterop.DRM_FORMAT_NV12,
            0UL, 0UL, 4UL << 16, 4UL << 16, 0, 0, 4, 4, dst, 4, 4));

        Assert.False(DrmPixelConverter.CompositePlaneToBgra8888(
            smallY, 4, 0, smallUv, 4, 4, // offset1=4 -> req1=12 > 8
            4, 4, LibDrmInterop.DRM_FORMAT_NV21,
            0UL, 0UL, 4UL << 16, 4UL << 16, 0, 0, 4, 4, dst, 4, 4));

        // 3) Chống tràn số int khi width rất lớn (0x4000_0001 RGB / int.MaxValue NV12)
        Assert.False(DrmPixelConverter.ConvertToBgra8888(
            smallRgb, 0x4000_0001, 1, 16, 0, LibDrmInterop.DRM_FORMAT_ARGB8888, dst));
        Assert.False(DrmPixelConverter.CompositePlaneToBgra8888(
            smallRgb, 16, 0, ReadOnlySpan<byte>.Empty, 0, 0,
            0x4000_0001, 1, LibDrmInterop.DRM_FORMAT_ARGB8888,
            0UL, 0UL, 4UL << 16, 1UL << 16, 0, 0, 4, 1, dst, 4, 4));
        Assert.False(DrmPixelConverter.CompositePlaneToBgra8888(
            smallY, 16, 0, smallUv, 16, 0,
            int.MaxValue, 2, LibDrmInterop.DRM_FORMAT_NV12,
            0UL, 0UL, 4UL << 16, 2UL << 16, 0, 0, 4, 2, dst, 4, 4));

        // 4) Kích thước lẻ 5x3 (BT.709 Full) + srcX16/Y16/W16/H16 vượt biên FB + CRTC ngoài màn hình
        var oddBuf = BuildSolidYuvBuffer(5, 3, 5, 0, 6, 5 * 3, isNv21: false, 255, 0, 0, DrmYuvColorEncoding.Bt709, DrmYuvColorRange.Full);
        var oddDst = new byte[5 * 3 * 4];
        Assert.True(DrmPixelConverter.ClearToOpaqueBlack(oddDst, 5, 3));
        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
            oddBuf, 5, 0, oddBuf, 6, 5 * 3,
            5, 3, LibDrmInterop.DRM_FORMAT_NV12,
            100UL << 16, 100UL << 16, 500UL << 16, 500UL << 16, // vượt hẳn 5x3 -> clamp về [0..4, 0..2]
            0, 0, 5, 3, oddDst, 5, 3,
            DrmBlendMode.None, 65535u, DrmYuvColorEncoding.Bt709, DrmYuvColorRange.Full));
        AssertSolidColorBgra(oddDst, 5, 3, 255, 0, 0, tolerance: 2);

        // CRTC nằm hoàn toàn ngoài khung hình -> trả true nhưng không ghi đè buffer
        Assert.True(DrmPixelConverter.ClearToOpaqueBlack(oddDst, 5, 3));
        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
            oddBuf, 5, 0, oddBuf, 6, 5 * 3,
            5, 3, LibDrmInterop.DRM_FORMAT_NV12,
            0UL, 0UL, 5UL << 16, 3UL << 16,
            -100, -100, 50, 50, oddDst, 5, 3));
        AssertPixelExact(oddDst, 5, 0, 0, 0, 0, 0, 255);
    }

    [Fact]
    public void TC_DRM_18_FastPath1To1_Nv12AndNv21_BitExactParityWithGeneralPath()
    {
        var formats = new[] { LibDrmInterop.DRM_FORMAT_NV12, LibDrmInterop.DRM_FORMAT_NV21 };
        var encodings = new[] { DrmYuvColorEncoding.Bt601, DrmYuvColorEncoding.Bt709 };
        var ranges = new[] { DrmYuvColorRange.Limited, DrmYuvColorRange.Full };
        var cases = new (int FbW, int FbH, int YPitch, int YOff, int UvPitch, int UvOff, int CrtcX, int CrtcY, int ScrW, int ScrH)[]
        {
            (16, 8, 16, 0, 16, 16 * 8, 0, 0, 16, 8),           // Fullscreen chẵn khít
            (15, 7, 20, 12, 24, 12 + 20 * 7 + 8, 0, 0, 15, 7), // Lẻ + padding + offset
            (16, 8, 24, 8, 24, 8 + 24 * 8 + 16, -3, 0, 12, 8), // Cắt mép trái lẻ (srcStartX=3) + cắt mép phải
            (15, 7, 20, 4, 20, 4 + 20 * 7 + 4, 5, 2, 16, 8),   // Dịch phải/dưới + cắt mép phải/dưới
            (15, 9, 20, 8, 20, 8 + 20 * 9 + 4, -1, -3, 12, 5), // Cắt cả trên & trái (srcStartX=1, srcStartY=3)
        };

        foreach (var fourcc in formats)
        {
            foreach (var enc in encodings)
            {
                foreach (var rng in ranges)
                {
                    foreach (var c in cases)
                    {
                        var src = BuildGradientYuvBuffer(c.FbW, c.FbH, c.YPitch, c.YOff, c.UvPitch, c.UvOff);
                        var refDst = new byte[c.ScrW * c.ScrH * 4];
                        var fastDst = new byte[c.ScrW * c.ScrH * 4];
                        FillSentinelBackground(refDst);
                        FillSentinelBackground(fastDst);

                        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888Core(
                            src, c.YPitch, c.YOff,
                            src, c.UvPitch, c.UvOff,
                            c.FbW, c.FbH, fourcc,
                            0UL, 0UL, (ulong)c.FbW << 16, (ulong)c.FbH << 16,
                            c.CrtcX, c.CrtcY, c.FbW, c.FbH,
                            refDst, c.ScrW, c.ScrH,
                            DrmBlendMode.None, 65535u, enc, rng, allowFastPath: false));

                        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888Core(
                            src, c.YPitch, c.YOff,
                            src, c.UvPitch, c.UvOff,
                            c.FbW, c.FbH, fourcc,
                            0UL, 0UL, (ulong)c.FbW << 16, (ulong)c.FbH << 16,
                            c.CrtcX, c.CrtcY, c.FbW, c.FbH,
                            fastDst, c.ScrW, c.ScrH,
                            DrmBlendMode.None, 65535u, enc, rng, allowFastPath: true));

                        Assert.Equal(refDst, fastDst);
                    }
                }
            }
        }
    }

    [Fact]
    public void TC_DRM_19_FastPath1To1_Ar24AndXr24_UlongBlock_BitExactParityWithGeneralPath()
    {
        // Ma trận 15 cột phủ đủ cặp alpha: [0,0], [255,255], [0,255], [255,0], [0,128], [128,255], [64,192], [32]
        byte[] alphas = [0, 0, 255, 255, 0, 255, 255, 0, 0, 128, 128, 255, 64, 192, 32];
        const int fbW = 15, fbH = 6, pitch = 68, offset = 12; // pitch > 15*4, offset > 0
        var src = new byte[offset + pitch * fbH];
        Array.Fill(src, (byte)0x55);

        for (var y = 0; y < fbH; y++)
        {
            for (var x = 0; x < fbW; x++)
            {
                var a = alphas[(x + y) % alphas.Length];
                var b = (byte)Math.Min(a == 0 ? 0 : (x * 17 + y * 31) & 0xFF, (int)a);
                var g = (byte)Math.Min(a == 0 ? 0 : (x * 41 + y * 13) & 0xFF, (int)a);
                var r = (byte)Math.Min(a == 0 ? 0 : (x * 73 + y * 29) & 0xFF, (int)a);
                // Ở test Coverage/None vẫn giữ BGR khác 0 kể cả khi a=0 để kiểm tra nhánh bỏ qua alpha=0 vs forceOpaque.
                if (x == 0 && y == 1) { b = 12; g = 34; r = 56; }

                var idx = offset + y * pitch + x * 4;
                src[idx]     = b;
                src[idx + 1] = g;
                src[idx + 2] = r;
                src[idx + 3] = a;
            }
        }

        var configs = new (uint Fourcc, DrmBlendMode Blend)[]
        {
            (LibDrmInterop.DRM_FORMAT_ARGB8888, DrmBlendMode.PreMultiplied),
            (LibDrmInterop.DRM_FORMAT_ARGB8888, DrmBlendMode.Coverage),
            (LibDrmInterop.DRM_FORMAT_ARGB8888, DrmBlendMode.None),
            (LibDrmInterop.DRM_FORMAT_XRGB8888, DrmBlendMode.PreMultiplied),
            (LibDrmInterop.DRM_FORMAT_XRGB8888, DrmBlendMode.None),
        };

        // Bao phủ: dstW lẻ (15, 3, 1), srcStartX lẻ (1, 3), dstX0 lẻ (3, 5), và crop dọc crtcY=-2 (minSy > 0)
        var placements = new (int CrtcX, int CrtcY, int ScrW, int ScrH)[]
        {
            (0, 0, 15, 6),
            (3, 1, 20, 8),   // dstX0 = 3 (lệch 4-byte), dstW = 15
            (5, -2, 22, 6),  // dstX0 = 5, srcStartY = 2 (minSy > 0)
            (-1, 0, 12, 6),  // srcStartX = 1 (lẻ), dstW = 12
            (-3, -1, 6, 5),  // srcStartX = 3 (lẻ), srcStartY = 1, dstW = 6
            (-12, 0, 3, 6),  // dstW = 3
            (19, 2, 20, 6),  // dstX0 = 19, dstW = 1
        };

        foreach (var (fourcc, blend) in configs)
        {
            foreach (var p in placements)
            {
                var refDst = new byte[p.ScrW * p.ScrH * 4];
                var fastDst = new byte[p.ScrW * p.ScrH * 4];
                FillPatternBackground(refDst);
                FillPatternBackground(fastDst);

                Assert.True(DrmPixelConverter.CompositePlaneToBgra8888Core(
                    src, pitch, offset, ReadOnlySpan<byte>.Empty, 0, 0,
                    fbW, fbH, fourcc,
                    0UL, 0UL, (ulong)fbW << 16, (ulong)fbH << 16,
                    p.CrtcX, p.CrtcY, fbW, fbH,
                    refDst, p.ScrW, p.ScrH,
                    blend, 65535u, allowFastPath: false));

                Assert.True(DrmPixelConverter.CompositePlaneToBgra8888Core(
                    src, pitch, offset, ReadOnlySpan<byte>.Empty, 0, 0,
                    fbW, fbH, fourcc,
                    0UL, 0UL, (ulong)fbW << 16, (ulong)fbH << 16,
                    p.CrtcX, p.CrtcY, fbW, fbH,
                    fastDst, p.ScrW, p.ScrH,
                    blend, 65535u, allowFastPath: true));

                Assert.Equal(refDst, fastDst);
            }
        }
    }

    [Fact]
    public unsafe void TC_DRM_20_CopyMappedRowsToStaging_BoundsPaddingCropAndBufferReuse()
    {
        const int fbW = 10, fbH = 8, minRowBytes = fbW * 4;

        // 1) Fast contiguous copy (srcPitch <= minRowBytes + 256) giữ stagedPitch == srcPitch, bỏ srcOffset
        {
            const int srcOffset = 16, srcPitch = minRowBytes + 32; // +32 <= 256
            var src = new byte[srcOffset + srcPitch * fbH];
            for (var i = 0; i < src.Length; i++) src[i] = (byte)(i * 7 + 3);

            byte[] stage = [];
            fixed (byte* pSrc = src)
            {
                Assert.True(DrmPixelConverter.CopyMappedRowsToStaging(
                    pSrc, src.Length, srcPitch, srcOffset, fbH, minRowBytes,
                    0, fbH - 1, ref stage, out var stagedPitch, out var stagedLen));

                Assert.Equal(srcPitch, stagedPitch);
                Assert.Equal((fbH - 1) * srcPitch + minRowBytes, stagedLen);
                for (var y = 0; y < fbH; y++)
                {
                    Assert.Equal(
                        src.AsSpan(srcOffset + y * srcPitch, minRowBytes).ToArray(),
                        stage.AsSpan(y * stagedPitch, minRowBytes).ToArray());
                }

                // Tái sử dụng đúng reference byte[] ở khung thứ 2
                var firstRef = stage;
                Assert.True(DrmPixelConverter.CopyMappedRowsToStaging(
                    pSrc, src.Length, srcPitch, srcOffset, fbH, minRowBytes,
                    0, fbH - 1, ref stage, out _, out _));
                Assert.Same(firstRef, stage);
            }
        }

        // 2) Tight row-by-row copy (srcPitch > minRowBytes + 256) nén stagedPitch == minRowBytes
        {
            const int srcOffset = 8, srcPitch = minRowBytes + 300;
            var src = new byte[srcOffset + srcPitch * fbH];
            for (var y = 0; y < fbH; y++)
            {
                for (var x = 0; x < minRowBytes; x++)
                    src[srcOffset + y * srcPitch + x] = (byte)((y * 37 + x) & 0xFF);
            }

            byte[] stage = [];
            fixed (byte* pSrc = src)
            {
                Assert.True(DrmPixelConverter.CopyMappedRowsToStaging(
                    pSrc, src.Length, srcPitch, srcOffset, fbH, minRowBytes,
                    0, fbH - 1, ref stage, out var stagedPitch, out var stagedLen));

                Assert.Equal(minRowBytes, stagedPitch);
                Assert.Equal(fbH * minRowBytes, stagedLen);
                for (var y = 0; y < fbH; y++)
                {
                    Assert.Equal(
                        src.AsSpan(srcOffset + y * srcPitch, minRowBytes).ToArray(),
                        stage.AsSpan(y * stagedPitch, minRowBytes).ToArray());
                }
            }
        }

        // 3) Vertical crop (minSy > 0, maxSy < fbH - 1): chỉ copy [minSy..maxSy], hàng ngoài giữ sentinel
        // và kiểm tra đồng nhất row-offset invariant với CompositePlaneToBgra8888 khi crtcY < 0 và SRC_Y16 > 0.
        {
            const int srcOffset = 20, srcPitch = minRowBytes + 16;
            const int minSy = 2, maxSy = 5;
            var src = new byte[srcOffset + srcPitch * fbH];
            for (var y = 0; y < fbH; y++)
            {
                for (var x = 0; x < fbW; x++)
                {
                    var idx = srcOffset + y * srcPitch + x * 4;
                    src[idx]     = (byte)(x * 20 + y);
                    src[idx + 1] = (byte)(y * 30 + x);
                    src[idx + 2] = (byte)(100 + x + y);
                    src[idx + 3] = 255;
                }
            }

            var stage = new byte[fbH * srcPitch];
            Array.Fill(stage, (byte)0xCC);
            fixed (byte* pSrc = src)
            {
                Assert.True(DrmPixelConverter.CopyMappedRowsToStaging(
                    pSrc, src.Length, srcPitch, srcOffset, fbH, minRowBytes,
                    minSy, maxSy, ref stage, out var stagedPitch, out var stagedLen));

                // Hàng 0..1 và 6..7 giữ nguyên sentinel 0xCC
                for (var x = 0; x < minRowBytes; x++)
                {
                    Assert.Equal(0xCC, stage[0 * stagedPitch + x]);
                    Assert.Equal(0xCC, stage[1 * stagedPitch + x]);
                    Assert.Equal(0xCC, stage[6 * stagedPitch + x]);
                    Assert.Equal(0xCC, stage[7 * stagedPitch + x]);
                }

                // Crop dọc 1:1 với crtcY = -2 (minSy = 2, maxSy = 5 khi screenH = 4)
                const int scrW = fbW, scrH = 4;
                Assert.True(DrmPixelConverter.TryComputeDestinationClipAndSourceRowRange(
                    fbW, fbH, 0UL, 0UL, (ulong)fbW << 16, (ulong)fbH << 16,
                    0, -2, fbW, fbH, scrW, scrH,
                    out _, out _, out _, out _, out var clipMinSy, out var clipMaxSy));
                Assert.Equal((minSy, maxSy), (clipMinSy, clipMaxSy));

                var refDst = new byte[scrW * scrH * 4];
                var stagedDst = new byte[scrW * scrH * 4];
                Assert.True(DrmPixelConverter.CompositePlaneToBgra8888Core(
                    src, srcPitch, srcOffset, ReadOnlySpan<byte>.Empty, 0, 0,
                    fbW, fbH, LibDrmInterop.DRM_FORMAT_ARGB8888,
                    0UL, 0UL, (ulong)fbW << 16, (ulong)fbH << 16,
                    0, -2, fbW, fbH, refDst, scrW, scrH, allowFastPath: false));

                Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
                    stage.AsSpan(0, stagedLen), stagedPitch, 0, ReadOnlySpan<byte>.Empty, 0, 0,
                    fbW, fbH, LibDrmInterop.DRM_FORMAT_ARGB8888,
                    0UL, 0UL, (ulong)fbW << 16, (ulong)fbH << 16,
                    0, -2, fbW, fbH, stagedDst, scrW, scrH));

                Assert.Equal(refDst, stagedDst);

                // Crop dọc qua SRC_Y16 = 2 << 16 (minSy > 0 trên NV12 + UV chroma minSy>>1 .. maxSy>>1)
                const int yOff = 12, yPitch = 16, uvPitch = 16, uvOff = 12 + 16 * fbH + 8;
                var yuvSrc = BuildGradientYuvBuffer(fbW, fbH, yPitch, yOff, uvPitch, uvOff);
                Assert.True(DrmPixelConverter.TryComputeDestinationClipAndSourceRowRange(
                    fbW, fbH, 0UL, 2UL << 16, (ulong)fbW << 16, 4UL << 16,
                    0, 0, scrW, scrH, scrW, scrH,
                    out _, out _, out _, out _, out var yMinSy, out var yMaxSy));
                Assert.Equal((2, 5), (yMinSy, yMaxSy));

                byte[] stageY = [], stageUv = [];
                fixed (byte* pYuv = yuvSrc)
                {
                    Assert.True(DrmPixelConverter.CopyMappedRowsToStaging(
                        pYuv, yuvSrc.Length, yPitch, yOff, fbH, fbW,
                        yMinSy, yMaxSy, ref stageY, out var stagedYPitch, out var stagedYLen));
                    Assert.True(DrmPixelConverter.CopyMappedRowsToStaging(
                        pYuv, yuvSrc.Length, uvPitch, uvOff, (fbH + 1) / 2, ((fbW + 1) / 2) * 2,
                        yMinSy >> 1, yMaxSy >> 1, ref stageUv, out var stagedUvPitch, out var stagedUvLen));

                    var refYuvDst = new byte[scrW * scrH * 4];
                    var stagedYuvDst = new byte[scrW * scrH * 4];
                    Assert.True(DrmPixelConverter.CompositePlaneToBgra8888Core(
                        yuvSrc, yPitch, yOff, yuvSrc, uvPitch, uvOff,
                        fbW, fbH, LibDrmInterop.DRM_FORMAT_NV12,
                        0UL, 2UL << 16, (ulong)fbW << 16, 4UL << 16,
                        0, 0, scrW, scrH, refYuvDst, scrW, scrH, allowFastPath: false));
                    Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
                        stageY.AsSpan(0, stagedYLen), stagedYPitch, 0,
                        stageUv.AsSpan(0, stagedUvLen), stagedUvPitch, 0,
                        fbW, fbH, LibDrmInterop.DRM_FORMAT_NV12,
                        0UL, 2UL << 16, (ulong)fbW << 16, 4UL << 16,
                        0, 0, scrW, scrH, stagedYuvDst, scrW, scrH));
                    Assert.Equal(refYuvDst, stagedYuvDst);
                }
            }
        }

        // 4) Các ca từ chối biên an toàn
        {
            var buf = new byte[1024];
            byte[] stage = [];
            Assert.False(DrmPixelConverter.CopyMappedRowsToStaging(null, 1024, 40, 0, 4, 40, 0, 3, ref stage, out _, out _));

            fixed (byte* pBuf = buf)
            {
                Assert.False(DrmPixelConverter.CopyMappedRowsToStaging(pBuf, 100, 40, 0, 4, 40, 0, 3, ref stage, out _, out _));     // thiếu byte
                Assert.False(DrmPixelConverter.CopyMappedRowsToStaging(pBuf, 1024, 36, 0, 4, 40, 0, 3, ref stage, out _, out _));    // srcPitch < minRowBytes
                Assert.False(DrmPixelConverter.CopyMappedRowsToStaging(pBuf, 1024, 40, -1, 4, 40, 0, 3, ref stage, out _, out _));   // srcOffset < 0
                Assert.False(DrmPixelConverter.CopyMappedRowsToStaging(pBuf, 1024, 40, 0, 0, 40, 0, 0, ref stage, out _, out _));    // fbHeight <= 0
                Assert.False(DrmPixelConverter.CopyMappedRowsToStaging(pBuf, 1024, 40, 0, 4, 0, 0, 3, ref stage, out _, out _));     // minRowBytes <= 0
                Assert.False(DrmPixelConverter.CopyMappedRowsToStaging(pBuf, 1024, 40, 0, 4, 40, -1, 3, ref stage, out _, out _));   // minSy < 0
                Assert.False(DrmPixelConverter.CopyMappedRowsToStaging(pBuf, 1024, 40, 0, 4, 40, 3, 2, ref stage, out _, out _));    // maxSy < minSy
                Assert.False(DrmPixelConverter.CopyMappedRowsToStaging(pBuf, 1024, 40, 0, 4, 40, 0, 4, ref stage, out _, out _));    // maxSy >= fbHeight
                Assert.False(DrmPixelConverter.CopyMappedRowsToStaging(pBuf, int.MaxValue, 4096, 0, 1_000_000, 4096, 0, 1, ref stage, out _, out _)); // tràn int
            }
        }
    }

    [Fact]
    public void TC_DRM_21_ClipAndRowRange_And_CoversScreenOpaquely_EdgeCases()
    {
        // 1) TryComputeDestinationClipAndSourceRowRange
        Assert.True(DrmPixelConverter.TryComputeDestinationClipAndSourceRowRange(
            800, 1280, 0UL, 0UL, 800UL << 16, 1280UL << 16,
            0, 0, 800, 1280, 800, 1280,
            out var x0, out var y0, out var x1, out var y1, out var minSy, out var maxSy));
        Assert.Equal((0, 0, 800, 1280, 0, 1279), (x0, y0, x1, y1, minSy, maxSy));

        // Cắt âm phía trên-trái (minSy > 0)
        Assert.True(DrmPixelConverter.TryComputeDestinationClipAndSourceRowRange(
            200, 200, 0UL, 0UL, 200UL << 16, 200UL << 16,
            -10, -25, 100, 100, 800, 1280,
            out x0, out y0, out x1, out y1, out minSy, out maxSy));
        Assert.Equal((0, 0, 90, 75, 50, 198), (x0, y0, x1, y1, minSy, maxSy));

        // SRC_Y16 crop
        Assert.True(DrmPixelConverter.TryComputeDestinationClipAndSourceRowRange(
            400, 400, 0UL, 100UL << 16, 400UL << 16, 200UL << 16,
            0, 0, 400, 200, 800, 1280,
            out x0, out y0, out x1, out y1, out minSy, out maxSy));
        Assert.Equal((0, 0, 400, 200, 100, 299), (x0, y0, x1, y1, minSy, maxSy));

        // Offscreen hoàn toàn -> false
        Assert.False(DrmPixelConverter.TryComputeDestinationClipAndSourceRowRange(
            100, 100, 0UL, 0UL, 100UL << 16, 100UL << 16,
            -100, 0, 100, 100, 800, 1280,
            out _, out _, out _, out _, out _, out _));
        Assert.False(DrmPixelConverter.TryComputeDestinationClipAndSourceRowRange(
            100, 100, 0UL, 0UL, 100UL << 16, 100UL << 16,
            800, 0, 100, 100, 800, 1280,
            out _, out _, out _, out _, out _, out _));
        Assert.False(DrmPixelConverter.TryComputeDestinationClipAndSourceRowRange(
            100, 100, 0UL, 0UL, 100UL << 16, 100UL << 16,
            0, 1280, 100, 100, 800, 1280,
            out _, out _, out _, out _, out _, out _));

        // Tham số không hợp lệ -> false
        Assert.False(DrmPixelConverter.TryComputeDestinationClipAndSourceRowRange(
            0, 100, 0UL, 0UL, 100UL << 16, 100UL << 16, 0, 0, 100, 100, 800, 1280,
            out _, out _, out _, out _, out _, out _));
        Assert.False(DrmPixelConverter.TryComputeDestinationClipAndSourceRowRange(
            100, 100, 0UL, 0UL, 0UL, 100UL << 16, 0, 0, 100, 100, 800, 1280,
            out _, out _, out _, out _, out _, out _));

        // 2) CoversScreenOpaquely & ScalePlaneAlpha
        Assert.Equal(255, DrmPixelConverter.ScalePlaneAlpha(65535u));
        Assert.Equal(0, DrmPixelConverter.ScalePlaneAlpha(0u));
        Assert.Equal(128, DrmPixelConverter.ScalePlaneAlpha(32768u));

        Assert.True(DrmPixelConverter.CoversScreenOpaquely(0, 0, 800, 1280, 800, 1280, LibDrmInterop.DRM_FORMAT_NV12, DrmBlendMode.PreMultiplied, 65535u));
        Assert.True(DrmPixelConverter.CoversScreenOpaquely(0, 0, 800, 1280, 800, 1280, LibDrmInterop.DRM_FORMAT_NV21, DrmBlendMode.Coverage, 65535u));
        Assert.True(DrmPixelConverter.CoversScreenOpaquely(0, 0, 800, 1280, 800, 1280, LibDrmInterop.DRM_FORMAT_XRGB8888, DrmBlendMode.PreMultiplied, 65535u));
        Assert.True(DrmPixelConverter.CoversScreenOpaquely(0, 0, 800, 1280, 800, 1280, LibDrmInterop.DRM_FORMAT_XBGR8888, DrmBlendMode.PreMultiplied, 65535u));
        Assert.True(DrmPixelConverter.CoversScreenOpaquely(0, 0, 800, 1280, 800, 1280, LibDrmInterop.DRM_FORMAT_RGB565, DrmBlendMode.PreMultiplied, 65535u));
        Assert.True(DrmPixelConverter.CoversScreenOpaquely(0, 0, 800, 1280, 800, 1280, LibDrmInterop.DRM_FORMAT_ARGB8888, DrmBlendMode.None, 65535u));
        Assert.True(DrmPixelConverter.CoversScreenOpaquely(-10, -10, 820, 1300, 800, 1280, LibDrmInterop.DRM_FORMAT_NV12, DrmBlendMode.None, 65535u));

        // AR24/AB24 với PreMultiplied/Coverage có thể có alpha=0 trong từng pixel -> false
        Assert.False(DrmPixelConverter.CoversScreenOpaquely(0, 0, 800, 1280, 800, 1280, LibDrmInterop.DRM_FORMAT_ARGB8888, DrmBlendMode.PreMultiplied, 65535u));
        Assert.False(DrmPixelConverter.CoversScreenOpaquely(0, 0, 800, 1280, 800, 1280, LibDrmInterop.DRM_FORMAT_ABGR8888, DrmBlendMode.Coverage, 65535u));

        // planeAlpha < 255 sau quy đổi -> false
        Assert.False(DrmPixelConverter.CoversScreenOpaquely(0, 0, 800, 1280, 800, 1280, LibDrmInterop.DRM_FORMAT_NV12, DrmBlendMode.None, 65000u));

        // CRTC nhỏ hơn hoặc lệch khỏi biên màn hình -> false
        Assert.False(DrmPixelConverter.CoversScreenOpaquely(1, 0, 800, 1280, 800, 1280, LibDrmInterop.DRM_FORMAT_NV12, DrmBlendMode.None, 65535u));
        Assert.False(DrmPixelConverter.CoversScreenOpaquely(0, 0, 799, 1280, 800, 1280, LibDrmInterop.DRM_FORMAT_NV12, DrmBlendMode.None, 65535u));
        Assert.False(DrmPixelConverter.CoversScreenOpaquely(0, 0, 800, 1279, 800, 1280, LibDrmInterop.DRM_FORMAT_NV12, DrmBlendMode.None, 65535u));
    }

    [Fact]
    public unsafe void TC_DRM_22_MultiPlane_800x1280_RealisticCameraOverlay_StagedParity()
    {
        const int width = 800, height = 1280;
        const int nv12Pitch = 832, nv12Offset1 = 1064960; // đúng bố cục Plane 74 trên 192.168.21.59
        const int ar24Pitch = 3200;                        // đúng bố cục Plane 59 trên 192.168.21.59

        var nv12Buf = BuildGradientYuvBuffer(width, height, nv12Pitch, 0, nv12Pitch, nv12Offset1);
        var ar24Buf = new byte[ar24Pitch * height];

        // Tạo overlay AR24 giống UI Kiosk: lỗ camera trong suốt ở giữa, viền bán trong suốt, thanh header/footer đục.
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var idx = y * ar24Pitch + x * 4;
                if (y < 140 || y >= 1120)
                {
                    // Thanh UI đục (alpha=255)
                    ar24Buf[idx]     = (byte)((x * 3 + y) & 0xFF);
                    ar24Buf[idx + 1] = (byte)((x + y * 2) & 0xFF);
                    ar24Buf[idx + 2] = 240;
                    ar24Buf[idx + 3] = 255;
                }
                else if (x >= 100 && x < 700 && y >= 200 && y < 1060)
                {
                    // Lỗ camera trong suốt (alpha=0)
                    ar24Buf[idx] = ar24Buf[idx + 1] = ar24Buf[idx + 2] = ar24Buf[idx + 3] = 0;
                }
                else
                {
                    // Viền bán trong suốt PreMultiplied
                    byte a = (byte)(1 + ((x + y) % 253));
                    ar24Buf[idx]     = (byte)(a / 3);
                    ar24Buf[idx + 1] = (byte)(a / 2);
                    ar24Buf[idx + 2] = a;
                    ar24Buf[idx + 3] = a;
                }
            }
        }

        // Đường tham chiếu không stage, không fast-path
        var refDst = new byte[width * height * 4];
        Assert.True(DrmPixelConverter.ClearToOpaqueBlack(refDst, width, height));
        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888Core(
            nv12Buf, nv12Pitch, 0, nv12Buf, nv12Pitch, nv12Offset1,
            width, height, LibDrmInterop.DRM_FORMAT_NV12,
            0UL, 0UL, (ulong)width << 16, (ulong)height << 16,
            0, 0, width, height, refDst, width, height,
            DrmBlendMode.PreMultiplied, 65535u, DrmYuvColorEncoding.Bt601, DrmYuvColorRange.Limited,
            allowFastPath: false));
        Assert.True(DrmPixelConverter.CompositePlaneToBgra8888Core(
            ar24Buf, ar24Pitch, 0, ReadOnlySpan<byte>.Empty, 0, 0,
            width, height, LibDrmInterop.DRM_FORMAT_ARGB8888,
            0UL, 0UL, (ulong)width << 16, (ulong)height << 16,
            0, 0, width, height, refDst, width, height,
            DrmBlendMode.PreMultiplied, 65535u, allowFastPath: false));

        // Đường tối ưu: staging dùng lại _staging0/_staging1 qua 2 khung hình + bỏ qua ClearToOpaqueBlack cho Plane 74
        Assert.True(DrmPixelConverter.CoversScreenOpaquely(
            0, 0, width, height, width, height, LibDrmInterop.DRM_FORMAT_NV12, DrmBlendMode.PreMultiplied, 65535u));

        byte[] staging0 = [];
        byte[] staging1 = [];
        var fastDst = new byte[width * height * 4];
        byte[]? iter1Stage0Ref = null;
        byte[]? iter1Stage1Ref = null;

        for (var iter = 0; iter < 2; iter++)
        {
            // Điền rác vào fastDst để chứng minh CoversScreenOpaquely ghi đè sạch toàn bộ 4,096,000 bytes không cần clear trước.
            Array.Fill(fastDst, (byte)0xA5);

            Assert.True(DrmPixelConverter.TryComputeDestinationClipAndSourceRowRange(
                width, height, 0UL, 0UL, (ulong)width << 16, (ulong)height << 16,
                0, 0, width, height, width, height,
                out _, out _, out _, out _, out var minSy0, out var maxSy0));

            int yStagedPitch, yStagedLen, uvStagedPitch, uvStagedLen;
            fixed (byte* pNv12 = nv12Buf)
            {
                Assert.True(DrmPixelConverter.CopyMappedRowsToStaging(
                    pNv12, nv12Buf.Length, nv12Pitch, 0, height, width,
                    minSy0, maxSy0, ref staging0, out yStagedPitch, out yStagedLen));
                Assert.True(DrmPixelConverter.CopyMappedRowsToStaging(
                    pNv12, nv12Buf.Length, nv12Pitch, nv12Offset1, height / 2, width,
                    minSy0 >> 1, maxSy0 >> 1, ref staging1, out uvStagedPitch, out uvStagedLen));
            }

            if (iter == 1)
            {
                Assert.Same(iter1Stage0Ref, staging0);
                Assert.Same(iter1Stage1Ref, staging1);
            }

            Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
                staging0.AsSpan(0, yStagedLen), yStagedPitch, 0,
                staging1.AsSpan(0, uvStagedLen), uvStagedPitch, 0,
                width, height, LibDrmInterop.DRM_FORMAT_NV12,
                0UL, 0UL, (ulong)width << 16, (ulong)height << 16,
                0, 0, width, height, fastDst, width, height,
                DrmBlendMode.PreMultiplied, 65535u, DrmYuvColorEncoding.Bt601, DrmYuvColorRange.Limited));

            Assert.True(DrmPixelConverter.TryComputeDestinationClipAndSourceRowRange(
                width, height, 0UL, 0UL, (ulong)width << 16, (ulong)height << 16,
                0, 0, width, height, width, height,
                out _, out _, out _, out _, out var minSy1, out var maxSy1));

            int arStagedPitch, arStagedLen;
            fixed (byte* pAr24 = ar24Buf)
            {
                Assert.True(DrmPixelConverter.CopyMappedRowsToStaging(
                    pAr24, ar24Buf.Length, ar24Pitch, 0, height, width * 4,
                    minSy1, maxSy1, ref staging0, out arStagedPitch, out arStagedLen));
            }

            if (iter == 0)
            {
                iter1Stage0Ref = staging0;
                iter1Stage1Ref = staging1;
            }
            else
            {
                Assert.Same(iter1Stage0Ref, staging0);
            }

            Assert.True(DrmPixelConverter.CompositePlaneToBgra8888(
                staging0.AsSpan(0, arStagedLen), arStagedPitch, 0, ReadOnlySpan<byte>.Empty, 0, 0,
                width, height, LibDrmInterop.DRM_FORMAT_ARGB8888,
                0UL, 0UL, (ulong)width << 16, (ulong)height << 16,
                0, 0, width, height, fastDst, width, height,
                DrmBlendMode.PreMultiplied, 65535u));

            Assert.Equal(refDst, fastDst);
        }
    }

    [Fact]
    public void TC_DRM_23_ArmDrmTurboJpegEncoder_FallbackToSkiaWhenNativeUnavailable_ProducesValidJpeg()
    {
        const int w = 64, h = 48;
        var bgra = new byte[w * h * 4];
        for (var i = 0; i < bgra.Length; i += 4)
        {
            bgra[i]     = (byte)((i * 3) & 0xFF);
            bgra[i + 1] = (byte)((i * 5) & 0xFF);
            bgra[i + 2] = (byte)((i * 7) & 0xFF);
            bgra[i + 3] = 255;
        }
        var frame = new CapturedFrame
        {
            PixelData   = bgra,
            Width       = w,
            Height      = h,
            BytesPerRow = w * 4,
        };

        // 1) Không có native library (Windows/x64 hoặc api=null) -> fallback sạch sang SkiaSharp JpegEncoder
        using var encoderNoLib = new ArmDrmTurboJpegEncoder(
            NullLogger<ArmDrmTurboJpegEncoder>.Instance,
            NullLogger<JpegEncoder>.Instance);
        Assert.False(encoderNoLib.IsUsingNativeTurboJpeg);

        var jpeg1 = encoderNoLib.EncodeJpeg(frame, 70);
        Assert.True(jpeg1.Length > 100);
        Assert.Equal(0xFF, jpeg1.Span[0]);
        Assert.Equal(0xD8, jpeg1.Span[1]);
        Assert.Equal(0xFF, jpeg1.Span[^2]);
        Assert.Equal(0xD9, jpeg1.Span[^1]);

        // 2) InitCompress trả IntPtr.Zero -> tự giải phóng API và fallback SkiaSharp
        var failingInitApi = new MockTurboJpegApi { InitReturnHandle = IntPtr.Zero };
        using var encoderInitFail = new ArmDrmTurboJpegEncoder(
            NullLogger<ArmDrmTurboJpegEncoder>.Instance,
            new JpegEncoder(NullLogger<JpegEncoder>.Instance),
            failingInitApi);
        Assert.False(encoderInitFail.IsUsingNativeTurboJpeg);
        Assert.True(failingInitApi.Disposed);

        var jpeg2 = encoderInitFail.EncodeJpeg(frame, 75);
        Assert.True(jpeg2.Length > 100);
        Assert.Equal(0xFF, jpeg2.Span[0]);
        Assert.Equal(0xD8, jpeg2.Span[1]);

        encoderInitFail.Dispose(); // idempotent
        Assert.True(encoderInitFail.EncodeJpeg(frame, 75).IsEmpty);
    }

    [Fact]
    public void TC_DRM_24_ArmDrmTurboJpegEncoder_NativeSuccessAndFailureFallback_Mocked()
    {
        const int w = 32, h = 24;
        var bgra = new byte[w * h * 4];
        Array.Fill(bgra, (byte)0x80);
        var frame = new CapturedFrame
        {
            PixelData   = bgra,
            Width       = w,
            Height      = h,
            BytesPerRow = w * 4,
        };

        var mockApi = new MockTurboJpegApi { BufferSizeReturn = 4096 };
        var encoder = new ArmDrmTurboJpegEncoder(
            NullLogger<ArmDrmTurboJpegEncoder>.Instance,
            new JpegEncoder(NullLogger<JpegEncoder>.Instance),
            mockApi);

        Assert.True(encoder.IsUsingNativeTurboJpeg);
        Assert.Equal(1, mockApi.InitCount);

        // Lần 1: quality = 0 phải được clamp về 1; kiểm tra exact flags & format
        var out1 = encoder.EncodeJpeg(frame, 0);
        Assert.Equal(ArmDrmTurboJpegEncoder.TJPF_BGRX, mockApi.LastPixelFormat);
        Assert.Equal(ArmDrmTurboJpegEncoder.TJSAMP_420, mockApi.LastSubsamp);
        Assert.Equal(ArmDrmTurboJpegEncoder.TJFLAG_FASTDCT | ArmDrmTurboJpegEncoder.TJFLAG_NOREALLOC, mockApi.LastFlags);
        Assert.Equal(1, mockApi.LastQuality);
        Assert.Equal([0xFF, 0xD8, 0xAA, 0xBB, 0xFF, 0xD9], out1.ToArray());
        Assert.True(MemoryMarshal.TryGetArray(out1, out var seg1));

        // Lần 2: quality = 150 clamp về 100; buffer cùng capacity được tái sử dụng (cùng mảng byte[] khi BufSize không đổi).
        // So sánh MẢNG, không so địa chỉ IntPtr: buffer không ghim nên GC có thể dời nó giữa 2 lần gọi (test từng chập chờn).
        var out2 = encoder.EncodeJpeg(frame, 150);
        Assert.Equal(100, mockApi.LastQuality);
        Assert.Equal([0xFF, 0xD8, 0xAA, 0xBB, 0xFF, 0xD9], out2.ToArray());
        Assert.True(MemoryMarshal.TryGetArray(out2, out var seg2));
        Assert.Same(seg1.Array, seg2.Array);

        // Lần 3: quality = 70 bình thường
        _ = encoder.EncodeJpeg(frame, 70);
        Assert.Equal(70, mockApi.LastQuality);

        // Lần 4: tjCompress2 trả lỗi -1 -> fallback sạch sang SkiaSharp trả JPEG thật
        mockApi.NextCompressRc = -1;
        var fallbackOut = encoder.EncodeJpeg(frame, 70);
        Assert.Equal(1, mockApi.ErrorStrCount);
        Assert.True(fallbackOut.Length > 100);
        Assert.Equal(0xFF, fallbackOut.Span[0]);
        Assert.Equal(0xD8, fallbackOut.Span[1]);
        Assert.Equal(0xFF, fallbackOut.Span[^2]);
        Assert.Equal(0xD9, fallbackOut.Span[^1]);

        encoder.Dispose();
        Assert.Equal(1, mockApi.DestroyCount);
        Assert.True(mockApi.Disposed);
    }

    [Fact]
    public async Task TC_DRM_25_ArmDrmPipelinedBroadcaster_PingPongConcurrency_NoBufferCorruptionAndDropsGracefully()
    {
        const int w = 32, h = 16;
        var capturer = new PingPongPatternCapturer(w, h);
        // Với 2 subscribers, broadcaster giới hạn 15 FPS (chu kỳ ~67ms); encodeDelayMs=90ms > 67ms
        // bảo đảm Stage 1 luôn thức dậy bắt đầu Frame tiếp theo trong lúc Stage 2 vẫn đang encode.
        var slowEncoder = new VerifyingSlowEncoder(capturer, encodeDelayMs: 90);
        var options = Options.Create(new AgentOptions
        {
            TargetFps = 60,
            JpegQuality = 70,
            SkipUnchangedFrames = false,
            CpuAdaptive = false,
        });

        using var broadcaster = new ArmDrmPipelinedBroadcaster(
            capturer,
            new CopyingFrameEncoder(slowEncoder),
            new FakePlatform(),
            options,
            NullLogger<ArmDrmPipelinedBroadcaster>.Instance);

        var readerFast = broadcaster.Subscribe("fast-ccu");
        var readerSlow = broadcaster.Subscribe("slow-ccu");

        await broadcaster.StartAsync(CancellationToken.None);
        try
        {
            var receivedIds = new List<uint>();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

            while (receivedIds.Count < 5)
            {
                var f = await readerFast.ReadAsync(timeout.Token);
                Assert.True(f.JpegData.Length >= 5);
                Assert.Equal(0xFF, f.JpegData.Span[0]);
                Assert.Equal(0xD8, f.JpegData.Span[1]);
                if (receivedIds.Count > 0)
                    Assert.True(f.FrameId > receivedIds[^1]);
                receivedIds.Add(f.FrameId);
            }

            // Chậm hơn rồi mới đọc từ slow-ccu: channel capacity 1 DropOldest phải giao frame mới nhất mà không treo
            await Task.Delay(80, timeout.Token);
            var slowFrame = await readerSlow.ReadAsync(timeout.Token);
            Assert.True(slowFrame.FrameId >= 1u);
            Assert.Equal(0, slowEncoder.CorruptionCount);
            Assert.True(capturer.ConcurrentOverlapCount > 0,
                "Stage 1 (Capture) phải chạy song song với Stage 2 (Encode) trên 2 ping-pong buffers.");
        }
        finally
        {
            await broadcaster.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task TC_DRM_26_ArmDrmPipelinedBroadcaster_ZeroSubscribersIdleAndCleanShutdown()
    {
        var capturer = new PingPongPatternCapturer(16, 16);
        var encoder = new FreshArrayEncoder();
        var options = Options.Create(new AgentOptions
        {
            TargetFps = 30,
            SkipUnchangedFrames = false,
            CpuAdaptive = false,
        });

        using var broadcaster = new ArmDrmPipelinedBroadcaster(
            capturer,
            encoder,
            new FakePlatform(),
            options,
            NullLogger<ArmDrmPipelinedBroadcaster>.Instance);

        await broadcaster.StartAsync(CancellationToken.None);
        await Task.Delay(250);
        Assert.Equal(0, capturer.CaptureCalls);

        var reader = broadcaster.Subscribe("s1");
        using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3)))
        {
            var first = await reader.ReadAsync(timeout.Token);
            Assert.True(first.FrameId >= 1u);
        }

        broadcaster.Unsubscribe("s1");
        await Task.Delay(120);
        var snapshotCalls = Volatile.Read(ref capturer.CaptureCalls);
        await Task.Delay(250);
        Assert.Equal(snapshotCalls, Volatile.Read(ref capturer.CaptureCalls));

        var sw = System.Diagnostics.Stopwatch.StartNew();
        await broadcaster.StopAsync(CancellationToken.None);
        sw.Stop();
        Assert.True(sw.ElapsedMilliseconds < 1000, $"StopAsync mất {sw.ElapsedMilliseconds}ms (>= 1000ms)");

        // Kiểm chứng thêm persistent YUV overlap worker của DrmScreenCapturer (overlap + lan truyền exception + Dispose sạch)
        using var drmCap = new DrmScreenCapturer(NullLogger<DrmScreenCapturer>.Instance);
        var overlapOk = drmCap.ExecuteOnYuvWorkerForTest(
            workerJob: () => { Thread.Sleep(15); return true; },
            callerParallelJob: () => true);
        Assert.True(overlapOk);

        Assert.Throws<InvalidOperationException>(() =>
            drmCap.ExecuteOnYuvWorkerForTest(
                workerJob: () => throw new InvalidOperationException("simulated worker fault"),
                callerParallelJob: () => true));
    }

    [Fact]
    public async Task TC_DRM_27_SkipChangeDetection_SkipsCompareOnlyWhenFlaggedTrue()
    {
        var capturer = new StaticIdenticalCapturer(16, 16) { SkipChangeDetection = true };
        var encoder = new CountingFrameEncoder();
        var options = Options.Create(new AgentOptions
        {
            TargetFps = 30,
            SkipUnchangedFrames = true,
            CpuAdaptive = false,
        });

        // 1) ArmDrmPipelinedBroadcaster
        using (var armBroadcaster = new ArmDrmPipelinedBroadcaster(
                   capturer, encoder, new FakePlatform(), options,
                   NullLogger<ArmDrmPipelinedBroadcaster>.Instance))
        {
            var reader = armBroadcaster.Subscribe("cam-viewer");
            await armBroadcaster.StartAsync(CancellationToken.None);
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                _ = await reader.ReadAsync(timeout.Token);
                await Task.Delay(250, timeout.Token);

                // Khi SkipChangeDetection == true, các frame giống hệt vẫn đi qua encoder (>= 4 lần trong 250ms)
                Assert.True(Volatile.Read(ref encoder.EncodeCalls) >= 4,
                    $"Kỳ vọng >= 4 lần encode khi SkipChangeDetection=true, thực tế={encoder.EncodeCalls}");

                // Chuyển về Home tĩnh (SkipChangeDetection = false): các frame giống hệt bị bỏ qua
                capturer.SkipChangeDetection = false;
                await Task.Delay(80, timeout.Token); // cho transition frame đi qua
                var baseCalls = Volatile.Read(ref encoder.EncodeCalls);
                await Task.Delay(300, timeout.Token);
                var deltaCalls = Volatile.Read(ref encoder.EncodeCalls) - baseCalls;
                Assert.True(deltaCalls <= 1,
                    $"Kỳ vọng <= 1 lần encode khi Home tĩnh (SkipChangeDetection=false), thực tế delta={deltaCalls}");
            }
            finally
            {
                await armBroadcaster.StopAsync(CancellationToken.None);
            }
        }

        // 2) ScreenCaptureBroadcaster (ZcuAgent) tương thích ngược SkipChangeDetection
        var zcuCap = new StaticIdenticalCapturer(16, 16) { SkipChangeDetection = true };
        var zcuEnc = new CountingFrameEncoder();
        using var zcuBroadcaster = new ScreenCaptureBroadcaster(
            zcuCap, zcuEnc, new FakePlatform(), options,
            NullLogger<ScreenCaptureBroadcaster>.Instance);
        var zcuReader = zcuBroadcaster.Subscribe("zcu-viewer");
        await zcuBroadcaster.StartAsync(CancellationToken.None);
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            _ = await zcuReader.ReadAsync(timeout.Token);
            await Task.Delay(250, timeout.Token);
            Assert.True(Volatile.Read(ref zcuEnc.EncodeCalls) >= 4);

            zcuCap.SkipChangeDetection = false;
            await Task.Delay(80, timeout.Token);
            var baseZcu = Volatile.Read(ref zcuEnc.EncodeCalls);
            await Task.Delay(300, timeout.Token);
            Assert.True(Volatile.Read(ref zcuEnc.EncodeCalls) - baseZcu <= 1);
        }
        finally
        {
            await zcuBroadcaster.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public void TC_DRM_28_CompositeRgbRows1To1_4xUlongUnrolled_BitExactParityWithGeneralPath()
    {
        const int fbW = 810, fbH = 6, pitch = 816 * 4, offset = 16;
        var src = new byte[offset + pitch * fbH];
        Array.Fill(src, (byte)0x55);

        for (var y = 0; y < fbH; y++)
        {
            for (var x = 0; x < fbW; x++)
            {
                byte a, b, g, r;
                if (x < 64)
                {
                    // Khối >= 8 pixel alpha == 0 (kiểm tra skip 4x ulong)
                    a = 0; b = 12; g = 34; r = 56;
                }
                else if (x < 128)
                {
                    // Khối >= 8 pixel alpha == 255 (kiểm tra write thẳng 4x ulong)
                    a = 255;
                    b = (byte)((x * 3 + y * 11) & 0xFF);
                    g = (byte)((x * 5 + y * 17) & 0xFF);
                    r = (byte)((x * 7 + y * 23) & 0xFF);
                }
                else
                {
                    // Khối pha tạp: 0, 255, và bán trong suốt 1..254
                    var m = (x + y) % 19;
                    a = m switch
                    {
                        < 7 => 0,
                        < 14 => 255,
                        _ => (byte)(1 + ((x * 13 + y * 29) % 254)),
                    };
                    b = (byte)Math.Min(a == 0 ? 11 : (x * 19 + y) & 0xFF, a == 0 ? 11 : (int)a);
                    g = (byte)Math.Min(a == 0 ? 22 : (x * 37 + y) & 0xFF, a == 0 ? 22 : (int)a);
                    r = (byte)Math.Min(a == 0 ? 33 : (x * 53 + y) & 0xFF, a == 0 ? 33 : (int)a);
                }

                var idx = offset + y * pitch + x * 4;
                src[idx]     = b;
                src[idx + 1] = g;
                src[idx + 2] = r;
                src[idx + 3] = a;
            }
        }

        var configs = new (uint Fourcc, DrmBlendMode Blend)[]
        {
            (LibDrmInterop.DRM_FORMAT_ARGB8888, DrmBlendMode.PreMultiplied),
            (LibDrmInterop.DRM_FORMAT_ARGB8888, DrmBlendMode.Coverage),
            (LibDrmInterop.DRM_FORMAT_ARGB8888, DrmBlendMode.None),
            (LibDrmInterop.DRM_FORMAT_XRGB8888, DrmBlendMode.PreMultiplied),
            (LibDrmInterop.DRM_FORMAT_XRGB8888, DrmBlendMode.None),
        };

        // Bao phủ dstW = 33, 64, 129, 800 với srcStartX = 1, 3 và dstX0 = 3, 5
        var cases = new (int CrtcX, int CrtcY, int ScrW, int ScrH)[]
        {
            (0, 0, 33, 6),
            (3, 0, 67, 6),     // dstX0 = 3, dstW = 64
            (5, 1, 134, 8),    // dstX0 = 5, dstW = 129
            (-1, 0, 800, 6),   // srcStartX = 1, dstW = 800
            (-3, -1, 129, 5),  // srcStartX = 3, srcStartY = 1, dstW = 129
            (-3, 0, 33, 6),    // srcStartX = 3, dstW = 33
        };

        foreach (var (fourcc, blend) in configs)
        {
            foreach (var c in cases)
            {
                var refDst = new byte[c.ScrW * c.ScrH * 4];
                var fastDst = new byte[c.ScrW * c.ScrH * 4];
                FillPatternBackground(refDst);
                FillPatternBackground(fastDst);

                Assert.True(DrmPixelConverter.CompositePlaneToBgra8888Core(
                    src, pitch, offset, ReadOnlySpan<byte>.Empty, 0, 0,
                    fbW, fbH, fourcc,
                    0UL, 0UL, (ulong)fbW << 16, (ulong)fbH << 16,
                    c.CrtcX, c.CrtcY, fbW, fbH,
                    refDst, c.ScrW, c.ScrH,
                    blend, 65535u, allowFastPath: false));

                Assert.True(DrmPixelConverter.CompositePlaneToBgra8888Core(
                    src, pitch, offset, ReadOnlySpan<byte>.Empty, 0, 0,
                    fbW, fbH, fourcc,
                    0UL, 0UL, (ulong)fbW << 16, (ulong)fbH << 16,
                    c.CrtcX, c.CrtcY, fbW, fbH,
                    fastDst, c.ScrW, c.ScrH,
                    blend, 65535u, allowFastPath: true));

                Assert.Equal(refDst, fastDst);
            }
        }
    }

    private sealed unsafe class MockTurboJpegApi : ITurboJpegApi
    {
        public IntPtr InitReturnHandle { get; init; } = new IntPtr(0x123456);
        public nuint BufferSizeReturn { get; init; } = 4096;
        public int NextCompressRc { get; set; }
        public int InitCount { get; private set; }
        public int DestroyCount { get; private set; }
        public int ErrorStrCount { get; private set; }
        public bool Disposed { get; private set; }
        public int LastPixelFormat { get; private set; }
        public int LastSubsamp { get; private set; }
        public int LastQuality { get; private set; }
        public int LastFlags { get; private set; }
        public IntPtr LastOutPtr { get; private set; }

        public IntPtr InitCompress() { InitCount++; return InitReturnHandle; }
        public int Destroy(IntPtr handle) { DestroyCount++; return 0; }
        public nuint BufSize(int width, int height, int jpegSubsamp) => BufferSizeReturn;

        public int Compress2(
            IntPtr handle, byte* srcBuf, int width, int pitch, int height, int pixelFormat,
            ref IntPtr jpegBuf, ref nuint jpegSize, int jpegSubsamp, int jpegQual, int flags)
        {
            LastPixelFormat = pixelFormat;
            LastSubsamp = jpegSubsamp;
            LastQuality = jpegQual;
            LastFlags = flags;
            LastOutPtr = jpegBuf;

            if (NextCompressRc != 0)
                return NextCompressRc;

            byte[] payload = [0xFF, 0xD8, 0xAA, 0xBB, 0xFF, 0xD9];
            fixed (byte* p = payload)
                Buffer.MemoryCopy(p, (void*)jpegBuf, (long)jpegSize, payload.Length);
            jpegSize = (nuint)payload.Length;
            return 0;
        }

        public string GetErrorStr(IntPtr handle) { ErrorStrCount++; return "mock tj error"; }
        public void Dispose() => Disposed = true;
    }

    private sealed class PingPongPatternCapturer : IBufferTargetScreenCapturer
    {
        private readonly int _w;
        private readonly int _h;
        private int _seq;
        public int CaptureCalls;
        public int ConcurrentOverlapCount;
        private int _isEncoding;

        public PingPongPatternCapturer(int w, int h) { _w = w; _h = h; ScreenSize = new ScreenSize(w, h); }
        public ScreenSize ScreenSize { get; }

        public void EnterEncode() => Interlocked.Increment(ref _isEncoding);
        public void ExitEncode() => Interlocked.Decrement(ref _isEncoding);

        public CapturedFrame? Capture() => throw new NotSupportedException("Broadcaster phải gọi CaptureIntoBuffer");

        public CapturedFrame? CaptureIntoBuffer(byte[] targetBuffer)
        {
            Interlocked.Increment(ref CaptureCalls);
            if (Volatile.Read(ref _isEncoding) > 0)
                Interlocked.Increment(ref ConcurrentOverlapCount);

            var tag = (byte)((Interlocked.Increment(ref _seq) % 250) + 1);
            Thread.Sleep(10);
            Array.Fill(targetBuffer, tag, 0, _w * _h * 4);
            return new CapturedFrame
            {
                PixelData           = targetBuffer,
                Width               = _w,
                Height              = _h,
                BytesPerRow         = _w * 4,
                SkipChangeDetection = true,
            };
        }

        public void Initialize() { }
        public void Dispose() { }
    }

    private sealed class VerifyingSlowEncoder : IFrameEncoder
    {
        private readonly PingPongPatternCapturer _cap;
        private readonly int _delayMs;
        public int CorruptionCount;

        public VerifyingSlowEncoder(PingPongPatternCapturer cap, int encodeDelayMs)
        {
            _cap = cap;
            _delayMs = encodeDelayMs;
        }

        public ReadOnlyMemory<byte> EncodeJpeg(CapturedFrame frame, int quality)
        {
            _cap.EnterEncode();
            try
            {
                var expectedTag = frame.PixelData[0];
                Thread.Sleep(_delayMs);
                var len = frame.Width * frame.Height * 4;
                for (var i = 0; i < len; i++)
                {
                    if (frame.PixelData[i] != expectedTag)
                    {
                        Interlocked.Increment(ref CorruptionCount);
                        break;
                    }
                }
                return new byte[] { 0xFF, 0xD8, expectedTag, 0xFF, 0xD9 };
            }
            finally
            {
                _cap.ExitEncode();
            }
        }
    }

    private sealed class StaticIdenticalCapturer : IBufferTargetScreenCapturer
    {
        private readonly int _w;
        private readonly int _h;
        public volatile bool SkipChangeDetection;

        public StaticIdenticalCapturer(int w, int h) { _w = w; _h = h; ScreenSize = new ScreenSize(w, h); }
        public ScreenSize ScreenSize { get; }

        public CapturedFrame? Capture()
        {
            var buf = new byte[_w * _h * 4];
            Array.Fill(buf, (byte)0x42);
            return new CapturedFrame
            {
                PixelData           = buf,
                Width               = _w,
                Height              = _h,
                BytesPerRow         = _w * 4,
                SkipChangeDetection = SkipChangeDetection,
            };
        }

        public CapturedFrame? CaptureIntoBuffer(byte[] targetBuffer)
        {
            Array.Fill(targetBuffer, (byte)0x42, 0, _w * _h * 4);
            return new CapturedFrame
            {
                PixelData           = targetBuffer,
                Width               = _w,
                Height              = _h,
                BytesPerRow         = _w * 4,
                SkipChangeDetection = SkipChangeDetection,
            };
        }

        public void Initialize() { }
        public void Dispose() { }
    }

    private sealed class CountingFrameEncoder : IFrameEncoder
    {
        public int EncodeCalls;
        public ReadOnlyMemory<byte> EncodeJpeg(CapturedFrame frame, int quality)
        {
            Interlocked.Increment(ref EncodeCalls);
            return new byte[] { 0xFF, 0xD8, 0x01, 0xFF, 0xD9 };
        }
    }

    private static byte[] BuildGradientYuvBuffer(
        int width, int height,
        int yPitch, int yOffset,
        int uvPitch, int uvOffset)
    {
        var chromaH = (height + 1) / 2;
        var total = Math.Max(yOffset + yPitch * height, uvOffset + uvPitch * chromaH);
        var buf = new byte[total];
        Array.Fill(buf, (byte)0x5A);

        for (var y = 0; y < height; y++)
        {
            var row = yOffset + y * yPitch;
            for (var x = 0; x < width; x++)
                buf[row + x] = (byte)((x * 19 + y * 29 + 16) & 0xFF);
        }

        var chromaPairs = (width + 1) / 2;
        for (var cy = 0; cy < chromaH; cy++)
        {
            var row = uvOffset + cy * uvPitch;
            for (var cx = 0; cx < chromaPairs; cx++)
            {
                buf[row + cx * 2]     = (byte)((40 + cx * 23 + cy * 31) & 0xFF);
                buf[row + cx * 2 + 1] = (byte)((210 - cx * 17 + cy * 19) & 0xFF);
            }
        }

        return buf;
    }

    private static void FillSentinelBackground(byte[] dst)
    {
        for (var i = 0; i < dst.Length; i += 4)
        {
            dst[i]     = 33;
            dst[i + 1] = 77;
            dst[i + 2] = 155;
            dst[i + 3] = 255;
        }
    }

    private static void FillPatternBackground(byte[] dst)
    {
        for (var i = 0; i < dst.Length; i += 4)
        {
            var px = i >> 2;
            dst[i]     = (byte)((33 + px * 3) & 0xFF);
            dst[i + 1] = (byte)((77 + px * 5) & 0xFF);
            dst[i + 2] = (byte)((155 + px * 7) & 0xFF);
            dst[i + 3] = 255;
        }
    }

    private static byte[] BuildSolidYuvBuffer(
        int width, int height,
        int yPitch, int yOffset,
        int uvPitch, int uvOffset,
        bool isNv21,
        byte r, byte g, byte b,
        DrmYuvColorEncoding encoding,
        DrmYuvColorRange range)
    {
        var (yVal, uVal, vVal) = RgbToYuv(r, g, b, encoding, range);
        var chromaH = (height + 1) / 2;
        var total = Math.Max(yOffset + yPitch * height, uvOffset + uvPitch * chromaH);
        var buf = new byte[total];
        Array.Fill(buf, (byte)0x5A); // Sentinel padding bytes

        for (var y = 0; y < height; y++)
            Array.Fill(buf, yVal, yOffset + y * yPitch, width);

        var chromaPairs = (width + 1) / 2;
        for (var cy = 0; cy < chromaH; cy++)
        {
            var rowStart = uvOffset + cy * uvPitch;
            for (var cx = 0; cx < chromaPairs; cx++)
            {
                buf[rowStart + cx * 2]     = isNv21 ? vVal : uVal;
                buf[rowStart + cx * 2 + 1] = isNv21 ? uVal : vVal;
            }
        }

        return buf;
    }

    private static (byte[] YPlane, byte[] UvPlane) BuildSeparateSolidYuvPlanes(
        int width, int height,
        int yPitch, int yOffset,
        int uvPitch, int uvOffset,
        bool isNv21,
        byte r, byte g, byte b,
        DrmYuvColorEncoding encoding,
        DrmYuvColorRange range)
    {
        var (yVal, uVal, vVal) = RgbToYuv(r, g, b, encoding, range);
        var chromaH = (height + 1) / 2;
        var yPlane = new byte[yOffset + yPitch * height];
        var uvPlane = new byte[uvOffset + uvPitch * chromaH];
        Array.Fill(yPlane, (byte)0x33);
        Array.Fill(uvPlane, (byte)0x77);

        for (var y = 0; y < height; y++)
            Array.Fill(yPlane, yVal, yOffset + y * yPitch, width);

        var chromaPairs = (width + 1) / 2;
        for (var cy = 0; cy < chromaH; cy++)
        {
            var rowStart = uvOffset + cy * uvPitch;
            for (var cx = 0; cx < chromaPairs; cx++)
            {
                uvPlane[rowStart + cx * 2]     = isNv21 ? vVal : uVal;
                uvPlane[rowStart + cx * 2 + 1] = isNv21 ? uVal : vVal;
            }
        }

        return (yPlane, uvPlane);
    }

    private static byte[] BuildQuadrantNv12Buffer(
        int width,
        int height,
        (byte R, byte G, byte B) tl,
        (byte R, byte G, byte B) tr,
        (byte R, byte G, byte B) bl,
        (byte R, byte G, byte B) br)
    {
        var ySize = width * height;
        var chromaH = (height + 1) / 2;
        var buf = new byte[ySize + width * chromaH];
        var halfW = width / 2;
        var halfH = height / 2;

        var qTl = RgbToYuv(tl.R, tl.G, tl.B, DrmYuvColorEncoding.Bt601, DrmYuvColorRange.Limited);
        var qTr = RgbToYuv(tr.R, tr.G, tr.B, DrmYuvColorEncoding.Bt601, DrmYuvColorRange.Limited);
        var qBl = RgbToYuv(bl.R, bl.G, bl.B, DrmYuvColorEncoding.Bt601, DrmYuvColorRange.Limited);
        var qBr = RgbToYuv(br.R, br.G, br.B, DrmYuvColorEncoding.Bt601, DrmYuvColorRange.Limited);

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var q = (y < halfH) ? (x < halfW ? qTl : qTr) : (x < halfW ? qBl : qBr);
                buf[y * width + x] = q.Y;
            }
        }

        for (var cy = 0; cy < chromaH; cy++)
        {
            for (var cx = 0; cx < width / 2; cx++)
            {
                var q = (cy * 2 < halfH) ? (cx * 2 < halfW ? qTl : qTr) : (cx * 2 < halfW ? qBl : qBr);
                var idx = ySize + cy * width + cx * 2;
                buf[idx]     = q.U;
                buf[idx + 1] = q.V;
            }
        }

        return buf;
    }

    private static (byte Y, byte U, byte V) RgbToYuv(
        byte r, byte g, byte b,
        DrmYuvColorEncoding encoding,
        DrmYuvColorRange range)
    {
        double kr, kb;
        if (encoding == DrmYuvColorEncoding.Bt709) { kr = 0.2126; kb = 0.0722; }
        else                                     { kr = 0.2990; kb = 0.1140; }
        var kg = 1.0 - kr - kb;

        var rn = r / 255.0;
        var gn = g / 255.0;
        var bn = b / 255.0;

        var y01 = kr * rn + kg * gn + kb * bn;
        var pb = 0.5 * (bn - y01) / (1.0 - kb);
        var pr = 0.5 * (rn - y01) / (1.0 - kr);

        int yInt, uInt, vInt;
        if (range == DrmYuvColorRange.Full)
        {
            yInt = (int)Math.Round(y01 * 255.0);
            uInt = (int)Math.Round(pb * 255.0 + 128.0);
            vInt = (int)Math.Round(pr * 255.0 + 128.0);
        }
        else
        {
            yInt = (int)Math.Round(16.0 + y01 * 219.0);
            uInt = (int)Math.Round(128.0 + pb * 224.0);
            vInt = (int)Math.Round(128.0 + pr * 224.0);
        }

        return (
            (byte)Math.Clamp(yInt, 0, 255),
            (byte)Math.Clamp(uInt, 0, 255),
            (byte)Math.Clamp(vInt, 0, 255));
    }

    private static void AssertSolidColorBgra(byte[] bgra, int width, int height, byte r, byte g, byte b, int tolerance)
    {
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
                AssertPixelApprox(bgra, width, x, y, b, g, r, 255, tolerance);
        }
    }

    private static void AssertPixelApprox(
        byte[] bgra, int stridePixels, int x, int y,
        byte expB, byte expG, byte expR, byte expA, int tolerance)
    {
        var i = (y * stridePixels + x) * 4;
        Assert.InRange(Math.Abs(bgra[i] - expB), 0, tolerance);
        Assert.InRange(Math.Abs(bgra[i + 1] - expG), 0, tolerance);
        Assert.InRange(Math.Abs(bgra[i + 2] - expR), 0, tolerance);
        Assert.Equal(expA, bgra[i + 3]);
    }

    private static void AssertPixelExact(
        byte[] bgra, int stridePixels, int x, int y,
        byte expB, byte expG, byte expR, byte expA)
    {
        var i = (y * stridePixels + x) * 4;
        Assert.Equal(expB, bgra[i]);
        Assert.Equal(expG, bgra[i + 1]);
        Assert.Equal(expR, bgra[i + 2]);
        Assert.Equal(expA, bgra[i + 3]);
    }
}
