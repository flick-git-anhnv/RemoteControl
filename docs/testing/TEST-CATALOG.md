# TEST CATALOG — IPGS.RemoteControl (tổ chức theo cụm defect)

> Cập nhật: 2026-12-07 (chuẩn hóa `.gitattributes` & đóng `D-LNX-01` / `BUG-001` cho cụm `C12-Lubuntu`) · Dự án test: `IPGS.RemoteControl.Tests` (xUnit, net9.0)
> Lượt chạy regression gần nhất (`Status!=KnownDefect`, offline): **1.219 case — 1.183 đạt, 0 trượt, 36 bỏ qua** (`Cluster=C12-Lubuntu`: **24 đạt, 0 trượt**; `Cluster=C07-Kiosk`: **82 đạt, 0 trượt**; `Cluster=C09-CcuUI`: **127 đạt, 0 trượt**; `Cluster=C06-ProvisioningInstall`: **212 đạt, 0 trượt**; `Cluster=C14-ArmDrm`: **28 đạt, 0 trượt**; `Cluster=C03-AgentStreaming&Status!=KnownDefect`: **72 đạt, 0 trượt**).
> Lưu ý: Bảng chi tiết §2 dưới đây giữ mốc nền trước đó cho các cụm chưa kiểm đếm lại (`C01`–`C02`, `C04`–`C05`, `C10`–`C11`); các cụm **`C03-AgentStreaming` (`77` case: `72` đạt + `5` KnownDefect)**, **`C06-ProvisioningInstall` (`212` case `Status!=KnownDefect` / `215` tổng cụm)**, **`C07-Kiosk` (`82` case)**, **`C08-DeviceMgmt` (`65` case)**, **`C09-CcuUI` (`127` case)**, **`C12-Lubuntu` (`24` case, 0 KnownDefect sau khi đóng `D-LNX-01`)**, **`C13-E2E` (`36` case / 4 target)** và **`C14-ArmDrm` (`28` case)** đã được đồng bộ số liệu thực tế (tổng `Status!=KnownDefect` ngày 2026-12-07 là **1.219** case: `1.183` Passed + `36` Skipped).

## 1. Triết lý & cách dùng

**Defect clustering (nguyên lý Pareto trong kiểm thử):** lỗi thường tụ ở một số ít module, nên test được gom theo **cụm chức năng/rủi ro** chứ không theo file. Mỗi class test gắn `[Trait("Cluster", "Cxx-...")]`: sửa module nào thì chạy cụm đó; cụm nào bắt đầu lộ nhiều lỗi thì review sâu cụm đó.

| Việc cần làm | Lệnh (thư mục gốc repo, máy Windows có .NET SDK) |
|---|---|
| Chạy toàn bộ | `run-tests.bat` (hoặc double-click) |
| **Trước khi commit** — chỉ bắt lỗi hồi quy, bỏ qua defect đã biết | `run-tests.bat regression` |
| Xem defect nào đã được sửa | `run-tests.bat known` (test nào chuyển sang đạt → gỡ nhãn `KnownDefect`, giữ test làm hồi quy) |
| Chạy 1 cụm | `run-tests.bat C05-FileTransfer` |
| Test trên máy đích thật | Copy `e2e-targets.example.json` → `e2e-targets.json`, điền IP + token, rồi `run-tests.bat C13-E2E`. Phần phải nhìn bằng mắt: [E2E-MANUAL-CHECKLIST.md](E2E-MANUAL-CHECKLIST.md) |
| Chạy 1 class / 1 test | `dotnet test IPGS.RemoteControl.Tests --filter FullyQualifiedName~FileTransferHandlerTests` |
| Xem kết quả | `TestResults\last-run.log`, `TestResults\last.trx` |

Lưu ý:
- Test build kèm CcuUI → đang mở app CcuUI thì tắt trước (hoặc chạy `build.bat`).
- `TcpServerSlotTests` nghe trên mọi card mạng → lần đầu Windows Firewall có thể hỏi cho "testhost"; bấm Huỷ vẫn chạy (chỉ dùng 127.0.0.1).
- Các test đo thời gian / dựng agent phát 30 FPS nằm trong collection **`TimingSensitive`** (chạy tuần tự, không song song) để máy bận không làm trượt oan — tổng thời gian ~25 s.
- Test kiểm nội dung script đọc qua `Scripts.Read` — **đã bỏ dòng comment** nên chuỗi chỉ nằm trong chú thích không làm test đạt giả.

**Quy ước khi thêm test:** gắn đúng 1 cụm ở cấp class; tên theo mẫu `ĐốiTượng_TìnhHuống_KếtQuảMongĐợi`; test bắt defect chưa sửa → ghi `DEFECT D-xxx` trong `<summary>`, gắn `[Trait("Status", "KnownDefect")]` và thêm vào §3; test đo thời gian hoặc dựng agent → `[Collection(TimingSensitive.Name)]`.

## 2. Bản đồ cụm

| Cụm | Phạm vi (code production được test) | Case | Trượt | Bỏ qua | Rủi ro |
|---|---|---|---|---|---|
| **C01-Protocol** | `MessageCodec`, đóng khung JPEG 29 byte | 29 | 0 | 0 | Trung bình |
| **C02-AuthSecurity** | `AuthManager` (whitelist/CIDR, token, khoá IP), ghim vân tay TLS, `SecretProtector`, `ShellQuote` | 70 | 3 | 0 | **Cao** |
| **C03-AgentStreaming** | `IScreenCaptureBroadcaster`, `ScreenCaptureBroadcaster`, `ArmDrmPipelinedBroadcaster`, `ClientSession`, `TcpServer`, `RemoteControlClient` ↔ agent thật (TLS, khung, clipboard, che màn hình, kết nối lại), điều tiết FPS | 77 | 5 | 0 | **Cao** |
| **C04-DisplayResolution** | `X11DisplayResolver`, `HeadlessResolutionAdapter`, `LinuxVirtualDisplayCleaner`, map toạ độ CCU | 48 | 0 | 0 | Trung bình |
| **C05-FileTransfer** | `FileTransferHandler` (agent), tải lên/tải về/ghi đè/thư mục lồng/copy trên máy đích, chặn tải vượt kích thước ở CCU | 57 | 6 | 0 | **Cao** |
| **C06-ProvisioningInstall** | Cài agent, SCP (`ScpClient` `64 KB`) ưu tiên + SFTP (`32 KB` → `1 KB`) dự phòng, `OperationTimeout 3m`/`5m`, `KeepAlive 15s`, clamp MTU `1400`, retry `10054`/`10060`, lệnh PowerShell, `SshClientFactory` (loại PQ KEX + fallback Windows), cài/gỡ/update app (`ilocker`, pre-stop systemd service, post-purge cleanup best-effort) | 212 | 0 | 0 | Cao |
| **C07-Kiosk** | Script kiosk Windows, nhận diện máy đích kiosk Linux, xoay màn hình Xorg (`10-monitor.conf`) & cảm ứng độc lập (`99-calibration.conf` / `xinput`) | 82 | 0 | 0 | Trung bình |
| **C08-DeviceMgmt** | Thẻ máy, trạng thái (`ComputerStatusChecker` in-flight dedupe), Health Monitor, mạng, WoL, quét mạng, dò vân tay TLS | 65 | 0 | 0 | Thấp–TB |
| **C09-CcuUI** | `ComputerEditWindow` (`ValidateHostDuplicate`), `BulkAddComputersWindow` (`ClearMessage`, quét/lọc/đánh số), `ConnectionEntryWindow` (bắt buộc tick chọn thiết bị), `MultiRemoteWindow` (Auto-Grid, ô trống, kéo thả đổi chỗ / kéo máy vào, lưới đầy tự mở rộng, scroll/viewport, custom dim clamp, sidebar search/filter), `RemoteScreenViewModel` (Uniform stretch, cleanup), lặp phím Delete, ẩn con trỏ, hook phím hệ thống, ghi phiên AVI | 127 | 0 | 0 | Thấp |
| **C10-Windows** | WinAgent: bảng phím (2 chế độ) đối chiếu với phím CCU gửi, toạ độ chuột nhiều màn hình; `install-win-agent.ps1`, script golden image/USB | 275 | 0 | 0 | Cao |
| **C11-Ubuntu** | Tắt Wayland (GDM), bộ cài tay, tham số kiosk GNOME khớp CCU, keysym X11 hợp lệ | 15 | 1 | 0 | Cao |
| **C12-Lubuntu** | Script kiosk Lubuntu (SDDM/Openbox/LXQt), tham số khớp CCU, bộ cài tay; định dạng mọi script đóng gói (LF/BOM/ASCII, bản Resources = bản nguồn) | 24 | 0 | 0 | Cao |
| **C13-E2E** | 9 kịch bản × 4 target trên máy thật (`Windows`, `Ubuntu`, `Lubuntu`, `ArmDrm`): TLS, khung hình, FPS/RTT, clipboard, file, SysInfo/màn hình, che màn hình, sai token, kết nối lại | 36 | 0 | 36 | — |
| **C14-ArmDrm** | `ArmDrmAgentTests`: `DrmPixelConverter` (RGB + `NV12`/`NV21` `AdvSimd` NEON & 4× `ulong`, 1:1 fast-paths, staging, clipping), `DrmScreenCapturer` (`_yuvWorkerThread` overlap, sorting, fast-path, ABI `libdrm`), `ArmDrmTurboJpegEncoder`, `ArmDrmPipelinedBroadcaster`, `evdev`, `NoopKeyboardInjector`, platform/clipboard/privacy/loopback | 28 | 0 | 0 | **Cao** |
| | **Tổng (bảng cụm §2)** | **1.018** | **15** | **36** | |

## 3. Defect đang mở (test trượt có chủ đích — `Status=KnownDefect`)

| Mã | Cụm | Mức | Mô tả | Test bắt lỗi | Hướng sửa |
|---|---|---|---|---|---|
| **D-STR-01** | C03 | **Cao** | ZcuAgent (Linux): encoder trả **vùng đệm dùng lại**; broadcaster đưa thẳng vùng đệm cho các phiên → phiên đang gửi khung N thì khung N+1 đã đè lên → CCU nhận JPEG hỏng/lẫn khung (kể cả 1 CCU). WinAgent đã có `CopyingFrameEncoder`. | `PublishedFrame_IsNotOverwrittenByNextEncode` | Bọc `CopyingFrameEncoder` cho ZcuAgent. |
| **D-STR-02** | C03 | **Cao** (hồi quy) | Chọn màn hình (multi-monitor) hỏng từ khi chuyển sang broadcaster: gửi nguyên desktop nhưng toạ độ chuột vẫn cộng offset màn hình → click lệch. `CropToMonitor` thành code chết. | `MonitorSelect_FramesAreCroppedToSelectedMonitor` | Cắt khung theo từng phiên trước khi gửi (hoặc tạm ẩn chức năng chọn màn hình). |
| **D-STR-03** | C03 | Trung bình | Kết nối **chưa xác thực** chiếm chỗ trong `MaxConcurrentClients` (mặc định 3) → vài kết nối treo chặn CCU thật ~10 s/lần. | `IdleUnauthenticatedConnection_DoesNotBlockRealClient` | Chỉ tính slot sau AUTH_OK / giới hạn riêng kết nối đang bắt tay. |
| **D-STR-04** | C03 | Thấp | Màn hình đứng yên: CCU vào sau chờ ~2 s mới có khung đầu. | `LateViewer_OnStaticScreen_GetsFirstFrameQuickly` | `detector.Reset()` / ép gửi 1 khung khi `Subscribe`. |
| **D-STR-05** | C03 | Thấp | `AgentOptions.AdaptiveQuality` + `AdaptiveRateController` là **code chết** (option không có tác dụng). | `AdaptiveQualityOption_IsUsedByAgentCode_OrRemoved` | Đưa lại vào vòng phát hoặc bỏ hẳn (xoá luôn test). |
| **D-SEC-01** | C02 | Thấp | CIDR tiền tố âm (`/-24`) trong whitelist → khớp **mọi IP**. | `IsIpAllowed_NegativeCidrPrefix_MustNotAllowAll` (2) | Từ chối prefix ngoài 0–32 / 0–128. |
| **D-SEC-02** | C02 | Thấp | Vân tay TLS không khớp (agent bị thay/giả mạo) bị coi như lỗi mạng: CCU thử lại tới 10 lần (~30 s) thay vì dừng ngay. (Đã xác nhận **không** lùi về TCP không mã hoá.) | `Connect_WithMismatchedFingerprint_FaultsImmediately_WithoutRetrying` | Bắt `AuthenticationException` do pin → Faulted ngay, lý do rõ ràng. |
| **D-FT-01** | C05 | Trung bình | Truyền file (dùng chung cho WinAgent) không chặn tên thiết bị Windows `CON/NUL/AUX/PRN/COM1-9/LPT1-9`. | `SanitizePath_RejectsWindowsReservedDeviceNames` (5) | Từ chối các tên này (không phân biệt hoa/thường, kể cả có đuôi). |
| **D-FT-02** | C05 | Trung bình | CCU tải file không chặn dữ liệu vượt kích thước khai báo → agent lỗi/độc ghi vô hạn lên ổ máy remote; thiếu FileEnd thì treo mãi. | `Download_MoreBytesThanDeclared_FailsImmediately_AndDeletesPartialFile` | So `Received` với `Size` mỗi chunk, vượt là huỷ + xoá file dở. |
| **D-UBU-01** | C11 | Trung bình | Bộ cài tay `setup-zcu-agent.sh` (Ubuntu) **không tắt Wayland**, trong khi Ubuntu 22.04 mặc định Wayland và agent từ chối chạy (thông báo lỗi của agent lại nói script này tự làm). | `ManualSetupScript_Ubuntu_DisablesWaylandInGdm` | Thêm bước `WaylandEnable=false` vào `/etc/gdm3/custom.conf` như bộ cài CCU. |

> **Defect đã đóng & nâng lên hồi quy chính thức:**
> - **D-LNX-01** (`C12-Lubuntu`, đóng ngày 2026-12-07 — `BUG-001` / `G055`): Đã chuẩn hóa `.gitattributes` đối xứng toàn repo (`*.sh`, `*.desktop`, `*.service`, `*.py` → `text eol=lf`; `*.ps1`, `*.bat`, `*.cmd`, `*.ini`, `*.xml` → `text eol=crlf`), gỡ `[Trait("Status", "KnownDefect")]` trên `ShellScript_UsesLfLineEndings_AndNoBom` và nâng toàn bộ 13 case `.sh` lên tập Regression chính thức (`Status!=KnownDefect`).

## 4. Danh sách test case theo cụm

Ký hiệu: 🆕 thêm ngày 2026-11-18 · ❌ đang trượt (defect §3) · ⏭ bỏ qua khi chưa khai báo máy đích · ⏱ chạy tuần tự (`TimingSensitive`) · `(n)` số case của Theory/MemberData.

### C01-Protocol — Giao thức & mã hoá gói tin

**FrameStreamingTests** — `FrameStreamingTests.cs` — 12 hàm / 14 case

- `WriteFrameMetadataHeader_ValidInputs_MatchesBigEndianLayout`
- `WriteFrameMetadataHeader_SmallDestinationSpan_ThrowsArgumentException`
- `WriteFrameMetadataHeader_RoundtripWithDecodeFrameJpeg`
- `MessageCodec_WriteMessageAsync_ZeroAllocationHeader`
- `MessageCodec_WriteEmptyAsync_ProducesExactFiveByteHeader`
- `MessageCodec_ReadMessageAsync_WithRentedBuffer_CorrectPayload`
- `MessageCodec_ReadMessageAsync_MultipleMessagesInSequence`
- `EncodeFrameJpeg_UsesInternalMetadataWriter_ConsistentOutput`
- `FrameStreaming_Direct29ByteFraming_MatchesClientDecode`
- `FrameStreaming_LargeResolutions_EncodesAndDecodesCorrectly` (3)
- `FrameStreaming_ZeroDimension_EncodesCorrectly`
- `MessageCodec_WriteMessageAsync_PayloadExceedsMaxFrameBytes_ThrowsArgumentException`

**MessageCodecTests** — `MessageCodecTests.cs` — 15 hàm / 15 case

- `EncodeDecode_Hello_RoundtripsSuccessfully`
- `EncodeDecode_HelloAck_RoundtripsSuccessfully`
- `EncodeDecode_Auth_RoundtripsSuccessfully`
- `EncodeDecode_MouseMove_RoundtripsSuccessfully`
- `EncodeDecode_MouseButton_RoundtripsSuccessfully`
- `EncodeDecode_KeyEvent_RoundtripsSuccessfully`
- `EncodeDecode_KeyEventRaw_RoundtripsSuccessfully`
- `EncodeDecode_PingPong_RoundtripsSuccessfully`
- `Decode_TruncatedPayload_ThrowsProtocolException`
- `DecodeMouseMove_InvalidLength_ThrowsProtocolException`
- `DecodeFrameJpeg_ValidPayload_DecodesProperly`
- `DecodeFrameJpeg_ExcessiveDimensions_ThrowsProtocolException`
- `DecodeAuthFail_StandardAndTruncated_ReturnsExpectedStrings`
- `EncodeDecode_StringMessage_RoundtripsUnicodeCorrectly`
- `MaxClipboardTextLength_IsEnforcedAtOneMegabyte`

### C02-AuthSecurity — Xác thực & bảo mật

**AuthManagerTests** 🆕 — `AuthManagerTests.cs` — 12 hàm / 30 case

- `IsIpAllowed_EmptyWhitelist_DeniesEverything`
- `IsIpAllowed_ExactAndCidr` (11)
- `IsIpAllowed_Ipv4MappedIpv6Client_IsNormalized`
- `IsIpAllowed_GarbageRemoteIp_IsDenied` (3)
- `IsIpAllowed_MalformedWhitelistEntry_NeverMatches` (3)
- ❌ `IsIpAllowed_NegativeCidrPrefix_MustNotAllowAll` (2)
- `ValidateToken_Correct_Succeeds`
- `ValidateToken_Wrong_Fails` (4)
- `ValidateToken_BansIpAfterThreshold_EvenWithCorrectTokenAfterwards`
- `ValidateToken_BanIsPerIp_OtherIpsUnaffected`
- `ValidateToken_SuccessResetsFailureCounter`
- `IsBanned_UnknownIp_False`

**TlsPinningTests** 🆕 ⏱ — `LogicDefectTests.cs` — 3 hàm / 3 case

- `Connect_WithMatchingExpectedFingerprint_SucceedsOverTls`
- `Connect_WithMismatchedFingerprint_NeverFallsBackToPlaintext_AcrossRetries`
- ❌ `Connect_WithMismatchedFingerprint_FaultsImmediately_WithoutRetrying`

**SecretProtectorTests** — `SecretProtectorTests.cs` — 7 hàm / 9 case

- `Protect_NullOrEmpty_ReturnsSame` (2)
- `Protect_AlreadyProtected_IsIdempotent`
- `Unprotect_NullOrEmpty_ReturnsSame` (2)
- `Unprotect_LegacyPlaintextWithoutPrefix_ReturnsSame`
- `Protect_And_Unprotect_RoundTrip_OnWindows`
- `Unprotect_CorruptedBase64_DoesNotThrowAndReturnsEmpty`
- `IsProtected_CorrectlyIdentifiesEncPrefix`

**ShellQuoteTests** — `ShellQuoteTests.cs` — 9 hàm / 28 case

- `Quote_NormalString_WrapsInSingleQuotes`
- `Quote_StringWithSingleQuotes_EscapesProperly`
- `Quote_StringWithCommandInjection_IsDefanged`
- `ValidateFileName_ValidNames_Succeeds` (4)
- `ValidateRemotePath_ValidPaths_Succeeds` (2)
- `ValidateRemotePath_MaliciousPaths_ThrowsArgumentException` (8)
- `ValidateFileName_MaliciousNames_ThrowsArgumentException` (5)
- `ValidateUsername_ValidUsernames_Succeeds` (3)
- `ValidateUsername_MaliciousUsernames_ThrowsArgumentException` (3)

### C03-AgentStreaming — Phát hình & phiên agent (gồm CCU ↔ agent chạy thật qua 127.0.0.1)

**AdaptiveFpsControllerTests** — `AdaptiveFpsControllerTests.cs` — 9 hàm / 9 case

- `StartsAtMaximum`
- `FloorConstraint_NeverDropsBelow15_EvenUnderSevereLoad`
- `AIMD_FastDrop_OnHighXLatency`
- `AIMD_FastDrop_OnHighCpuPressure`
- `AIMD_FastDrop_OnHighWriteMs`
- `Deadband_PreventsOscillation`
- `AIMD_SlowRecover_AfterSustainedGoodSamples`
- `Disabled_NeverChanges`
- `Constructor_ClampsInvalidInputs`

**BroadcasterFrameIntegrityTests** 🆕 ⏱ — `AgentSessionTests.cs` — 2 hàm / 2 case

- ❌ `PublishedFrame_IsNotOverwrittenByNextEncode`
- `NoSubscribers_CapturesNothing`

**ClientSessionLoopbackTests** 🆕 ⏱ — `AgentSessionTests.cs` — 9 hàm / 9 case

- `Handshake_ReportsScreenSize_ThenStreamsFrames`
- `WrongToken_GetsAuthFail_AndSessionCloses`
- `FirstMessageNotHello_SessionCloses`
- `MouseButton_OutsideScreen_IsClampedToEdges`
- `KeyEvent_IsForwardedToKeyboardInjector`
- `Ping_IsAnsweredWithSameNonce`
- `ClientDisconnect_ReleasesAllKeys_AndUnsubscribes`
- `MonitorSelect_AddsMonitorOffsetToMouseInput`
- ❌ `MonitorSelect_FramesAreCroppedToSelectedMonitor`

**FrameChangeDetectorTests** — `AgentStreamingTests.cs` — 8 hàm / 8 case

- `FirstFrame_IsAlwaysChanged`
- `IdenticalFrame_IsNotChanged`
- `SinglePixelChange_IsDetected_AndReportsRow`
- `ChangeInLastRow_IsDetected`
- `StridePadding_IsIgnored`
- `DimensionChange_IsChanged`
- `Reset_ForcesNextFrameChanged`
- `InvalidInput_IsTreatedAsChanged`

**AdaptiveRateControllerTests** — `AgentStreamingTests.cs` — 8 hàm / 8 case

- `StartsAtMaximum`
- `FastWrites_NeverDegrade_EvenForManyFrames`
- `SlowWrites_LowerQualityFirst_ThenFps`
- `NeverGoesBelowFloors`
- `Recovers_FpsFirst_ThenQuality_BackToMaximum`
- `Disabled_NeverChanges`
- `OccasionalSlowWrite_DoesNotDegrade`
- `ConstructorClampsInvalidLimits`

**StreamStatsTests** — `AgentStreamingTests.cs` — 2 hàm / 2 case

- `Snapshot_ComputesRatesAndTimings_ThenResets`
- `Summarize_P95_UsesNearestRank`

**TcpServerSlotTests** 🆕 ⏱ — `LogicDefectTests.cs` — 1 hàm / 1 case

- ❌ `IdleUnauthenticatedConnection_DoesNotBlockRealClient`

**BroadcasterTuningTests** 🆕 ⏱ — `LogicDefectTests.cs` — 3 hàm / 10 case

- `JpegQuality_IsCappedByNumberOfViewers` (7)
- `CaptureRate_IsCappedByNumberOfViewers` (2)
- ❌ `LateViewer_OnStaticScreen_GetsFirstFrameQuickly`

**AgentOptionsWiringTests** 🆕 — `LogicDefectTests.cs` — 1 hàm / 1 case

- ❌ `AdaptiveQualityOption_IsUsedByAgentCode_OrRemoved`

**InputCoalescingTests** 🆕 ⏱ — `LogicDefectTests.cs` — 1 hàm / 1 case

- `MouseMovesQueuedWhileInjectorBusy_AreCoalescedToLatest`

**CcuAgentIntegrationTests** 🆕 ⏱ — `LogicDefectTests.cs` — 8 hàm / 8 case

- `Connect_UsesTls_ReportsAgent_AndReceivesFrames`
- `WrongToken_EndsFaulted_WithAuthFailReason`
- `UploadThenDownload_RoundTripsBytes_WithVietnameseName`
- `Clipboard_BothDirections_UnicodeText`
- `PrivacyMode_OnOffFromCcu_AndDisconnectWhileOnRestoresScreen`
- `SysInfo_And_Chat_AreDeliveredBetweenCcuAndAgent`
- `NetworkMetrics_AreRaisedDuringStreaming`
- `Reconnect_AfterDisconnect_ReestablishesStreaming`

**MultiClientBroadcastTests** — `MultiClientBroadcastTests.cs` — 8 hàm / 18 case

- `AgentOptions_MaxConcurrentClients_DefaultsToThree`
- `AgentOptions_EffectiveMaxConcurrentClients_NormalizedCorrectly` (11)
- `Broadcaster_Subscribe_IncreasesActiveCount_AndUnsubscribeDecreases`
- `Broadcaster_Unsubscribe_CompletesChannelWriter`
- `Broadcaster_DropsOldest_WhenSubscriberIsSlow`
- `Broadcaster_FanOut_MultipleSubscribersReceiveFrames`
- `Broadcaster_SkipChangeDetection_BypassesCompareOnlyWhenTrue` 🆕
- `TcpServer_DiResolution_WorksForBothConcreteAndInterfaceBroadcaster` 🆕

### C04-DisplayResolution — Màn hình & độ phân giải

**LinuxVirtualDisplayCleanerTests** — `LinuxVirtualDisplayCleanerTests.cs` — 12 hàm / 12 case

- `AnalyzeDisplayProbe_EdpAndHdmiConnected_DisablesEdpAndSetsHdmiPrimary`
- `AnalyzeDisplayProbe_OnlyEdpConnected_LaptopSafetyGuard_DoesNotDisable`
- `AnalyzeDisplayProbe_OnlyHdmiConnected_NoVirtualDisplay_DoesNotDisable`
- `AnalyzeDisplayProbe_LvdsAndVgaConnected_DisablesLvds`
- `AnalyzeDisplayProbe_EmptyOutput_DoesNotDisable`
- `BuildRuntimeDisableCommand_GeneratesXrandrPrimaryAndOff`
- `BuildPersistentDisableSudoScript_UbuntuVsLubuntu_IncludesGrubAndXorgAndWaylandOnlyForUbuntu`
- `BuildDisplayProbeCommand_And_BuildRuntimeDisableCommand_SupportSddmAndDoNotSwallowDisableErrors`
- `AnalyzeDisplayProbe_WhenXrandrEmpty_MapsDrmHdmiAToXrandrHdmiAndTracksEdid`
- `BuildPersistentDisableSudoScript_UbuntuGnome_WithExternalEdidAndNoVirtual_AddsGrubForceEnableAndWaylandFalse`
- `BuildPersistentDisableSudoScript_Lubuntu_WithExternalEdidAndVirtual_NeverAddsGrubForceEnable`
- `BuildPersistentDisableSudoScript_Lubuntu_WhenShouldDisableFalse_ReturnsNull`

**ResolutionAdaptationTests** — `ResolutionAdaptationTests.cs` — 15 hàm / 20 case (cập nhật 2026-11-26)

- `CalculateAutoFitWindowSize_MatchesRemoteAspectRatioWithoutExceedingBounds` (4)
- `MapToZcuCoords_UniformvsFill_MapsAccurately`
- `HeadlessResolutionAdapter_DetectsHeadlessZeroMmFallback_ReturnsApplyHeadless1080p`
- `HeadlessResolutionAdapter_WhenHeadlessAlready1080p_ReturnsNone`
- `HeadlessResolutionAdapter_WhenPhysicalMonitorConnectedNative_LeavesUntouched`
- `HeadlessResolutionAdapter_WhenPhysicalMonitorHotpluggedDuringSyntheticMode_RestoresAuto`
- `HasUndersizedLxqtWindows_Real192_168_21_16StuckAt1024x768_ReturnsTrue`
- `HasUndersizedLxqtWindows_WhenResizedTo1920x1080_ReturnsFalse`
- `HasUndersizedLxqtWindows_EmptyOrNonLxqtDesktop_ReturnsFalse` (3)
- `IsLxqtDesktopSession_DetectsLxqtAndNeverTriggersOnGnome`
- `ShouldAttemptLxqtRefresh_EnforcesCooldownAndMaxAttempts`
- `LxqtRefreshScript_StartsDesktopAndPanelInOwnSystemdScope_NotInsideAgentCgroup` 🆕 (G052)
- `LxqtRefreshScript_ProbesSystemdRunFirst_AndFallsBackToNohup` 🆕 (G052)
- `LxqtRefreshScript_IsLfOnly` 🆕 (G052)
- `HeadlessResolutionAdapter_BuildEnvPreludeAndLxqtRefreshScript_ContainExpectedGuards`

**X11DisplayResolverTests** — `X11DisplayResolverTests.cs` — 8 hàm / 19 case

- `ParseDisplayFromSocketName_ValidNames_ReturnsCorrectDisplay` (6)
- `ParseDisplayFromSocketName_InvalidNames_ReturnsNull` (7)
- `GetCandidateDisplays_PreferredDisplay_HasHighestPriority`
- `GetCandidateDisplays_PreferredDisplayWithoutColon_PrependsColon`
- `GetCandidateDisplays_Deduplication_MaintainsOrder`
- `GetCandidateDisplays_WithSockets_OrdersDisplayNumbersAscending`
- `OpenAvailableDisplay_WithOpener_ResolvesFirstWorkingDisplay`
- `OpenAvailableDisplay_AllFail_ThrowsInvalidOperationException`

### C05-FileTransfer — Truyền file

**FileTransferHandlerTests** 🆕 — `FileTransferHandlerTests.cs` — 23 hàm / 44 case

- `SanitizeName_KeepsOnlyFileName` (4)
- `SanitizeName_RejectsInvalid` (7)
- `SanitizeName_RejectsTooLong`
- `SanitizePath_SplitsIntoSafeSegments` (4)
- `SanitizePath_RejectsTraversalAndInvalid` (6)
- ❌ `SanitizePath_RejectsWindowsReservedDeviceNames` (5)
- `SanitizePath_RejectsMoreThan32Levels`
- `Upload_HappyPath_WritesFileAndRemovesPart`
- `Upload_DuplicateName_IsRenamedNotOverwritten`
- `Upload_OverwriteFlag_ReplacesExistingFile`
- `Upload_TraversalName_IsRejected_AndNothingWrittenOutside`
- `Upload_DeclaredSizeOverLimit_IsRejected`
- `Upload_MoreDataThanDeclared_AbortsAndDeletesPart`
- `Upload_EndWithMissingData_FailsAndLeavesNoFile`
- `Upload_SameIdTwiceWhileInProgress_SecondIsRejected`
- `Upload_DirectoryEntry_CreatesFolderAndCompletesImmediately`
- `Upload_BeginPayloadTooShort_IsRejected`
- `Dispose_WithUploadInProgress_DeletesPartFile`
- `OnGet_UnknownFile_AcksError`
- `OnGet_ExistingFile_StreamsBeginChunksEnd`
- `OnGetPath_NotAdvertised_IsRefused_EvenIfFileExists`
- `OnGetPath_AdvertisedFile_IsStreamed`
- `OnList_ExcludesPartFiles`

**CcuDownloadGuardTests** 🆕 ⏱ — `LogicDefectTests.cs` — 1 hàm / 1 case

- ❌ `Download_MoreBytesThanDeclared_FailsImmediately_AndDeletesPartialFile`

**CcuAgentFileTransferIntegrationTests** 🆕 ⏱ — `LogicDefectTests.cs` — 3 hàm / 3 case

- `UploadFile_WithOverwriteFlag_ReplacesExistingFile_WhileDefaultRenames`
- `CreateRemoteDirectory_AndUploadIntoNestedFolder_WorksEndToEnd`
- `CopyFilesOnTarget_AdvertisesClipboardFileList_AndDownloadsViaGetPath`

**RemoteTextFileServiceTests** 🆕 2026-11-30 — `RemoteTextFileServiceTests.cs` — 12 hàm / 16 case — đọc/sửa file văn bản trên máy đích (giữ BOM + LF/CRLF, chặn file nhị phân, lệnh sudo)

- `Utf8Lf_RoundTrip_IsByteIdentical`
- `Utf8BomCrlf_IsKept_AndTextNormalizedForEditing`
- `Encode_TextFromEditorWithMixedNewlines_UsesFileLineEnding`
- `Utf16LeBom_RoundTrip`
- `Utf16BeBom_RoundTrip`
- `BinaryOrNonUtf8_IsRejected` (3)
- `EmptyFile_UsesDefaultLineEnding`
- `DetectLineEnding_PicksMajority` (3)
- `BuildSudoCommand_PassesPathsAsQuotedArguments_NotInsideScript`
- `SudoScripts_UseDollarArgs_AndSizeLimit`
- `SudoReadOutput_ParsesMetaAndBase64_IgnoringLinesBefore`
- `ParseMeta_Missing_Throws`

**RemoteFileItemTests** — `RemoteFileItemTests.cs` — 5 hàm / 9 case

- `RemoteFileItem_Directory_HasFolderIconAndBold`
- `RemoteFileItem_SymbolicLink_HasFolderIconAndBold`
- `RemoteFileItem_RegularFile_HasFileIconAndNormalWeight`
- `PosixParentPath_CalculatesCorrectly` (5)
- `TargetPath_FallsBackWhenFullNameEmpty`

### C06-ProvisioningInstall — Cài đặt & quản lý ứng dụng từ xa

**AgentUninstallTests** 🆕 2026-11-30 — `AgentUninstallTests.cs` — 5 hàm / 7 case — "Gỡ remote" (Linux x64 / ARM64 / Windows; giữ autologon, linger, .NET, cấu hình màn hình)

- `LinuxUserCommand_StopsUserService_AndRemovesInstallerPaths`
- `LinuxUserCommand_RejectsUnsafeUsername` (3)
- `LinuxRootScript_RemovesFirewallRule_CpuService_AndArmSystemService_ButKeepsLingerAndDotnet`
- `WindowsScript_RemovesServiceTaskFolderAndFirewall_ButKeepsAutoLogon`
- `UninstallAgentAsync_SshUnreachable_Throws`

**LxqtShellRestorerTests** 🆕 — `LxqtShellRestorerTests.cs` — 10 hàm / 16 case (2026-11-26) — *Vùng: Cài lại remote Lubuntu headless không làm đen màn hình (G052)*

- `Probe_ReportsDesktopAndPanelMarkers`
- `Probe_DetectsDesktopByProcessNameAndCmdline_NotPgrepF`
- `Restore_ReturnsNull_WhenNothingWasRunningBeforeStop` (5)
- `Restore_BothWereRunning_RelaunchesBoth_InOwnSystemdScope_WithX11Env`
- `Restore_PanelOnly_DoesNotStartDesktop`
- `Restore_DesktopOnly_DoesNotStartPanel`
- `Restore_SkipsWhatIsStillRunning_NoDuplicates`
- `Restore_AcceptsCrLfProbeOutput`
- `Restore_RejectsUnsafeUsername` (3)
- `ProbeAndRestore_AreSingleLineShellCommands`

**WinAgentInstallerScriptResolveTests** 🆕 — `WinAgentInstallerScriptResolveTests.cs` — 4 hàm / 4 case (2026-11-25) — *Vùng: chọn `install-win-agent.ps1` khi Cài remote máy Windows*

- `StaleScriptsFolderInParent_IsIgnored_BundledScriptWins`
- `StaleScriptsFolderInCurrentDirectory_IsIgnored_BundledScriptWins`
- `NoBundledScript_StaleFolderWithoutSolution_IsNotUsed`
- `NoBundledScript_RunningInsideSourceRepo_UsesRepoScript`

**RemoteAppManagementTests** 🆕 — `RemoteAppManagementTests.cs` — 23 hàm / 68 case (gồm `ComputerProfileTests`)

- `ResolveAppDir_AcceptsAppSpecificFolders` (6)
- `ResolveAppDir_RejectsDangerousOrInvalid` (16)
- `ValidateMountPoint_AcceptsAllowedRoots` (5)
- `ValidateMountPoint_RejectsSystemOrInvalid` (10)
- `PackFolder_EmptyOrMissingFolder_Throws`
- `PackFolder_KeepsRelativePaths_AndSetsExecutableModes`
- `TC_APP_01_LinuxListAppsCommand_IncludesIlockerAlongsideKztekIpgsKiosk` 🆕
- `TC_APP_02_ResolveLinuxUploadPath_UsesWorkingDirOrFallsBackToTmp` 🆕 (10)
- `TC_APP_02_ResolveLinuxUploadPath_RejectsDangerousFileNames` 🆕 (3)
- `TC_APP_03_BuildLinuxInstallCommand_RootVsNonRoot_NonInteractiveConffileSafe` 🆕
- `TC_APP_04_BuildLinuxCleanupUploadedFileCommand_OnlyDeletesWhenUploaded` 🆕
- `TC_APP_05_BuildLinuxUninstallCommands_RootVsNonRoot` 🆕
- `TC_APP_06_LinuxLaunchProbeAndServiceRestart_PrioritizesEnabledUnitAndHandlesRoot` 🆕
- `TC_APP_07_RemoteAppInstallWindow_ResolveSudoPassword_MatchesDeployUninstallAndLaunch` 🆕
- `TC_APP_08_BuildLinuxPmtudMtuClampCommand_ClampsDefaultInterfaceAbove1400To1400` 🆕
- `TC_APP_09_BuildLinuxPreUninstallStopServicesCommand_StopsPackageSystemdUnitsBeforePurge` 🆕
- `TC_APP_10_BuildLinuxPostUninstallCleanupCommand_BatchesDesktopAndOptCleanupSafely` 🆕
- `TC_APP_11_IsTransientSshOrNetworkException_MatchesWinsock10054And10060_AndRejectsAuthOrValidationErrors` 🆕
- `TC_APP_12_ExecuteUploadWithRetry_RetriesOnWinsock10054_AndSucceedsOnSubsequentAttempt` 🆕
- `TC_APP_13_ExecuteUninstallWorkflow_WhenPostPurgeCleanupThrowsWinsock10060_StillSucceedsBecausePurgeCompleted` 🆕
- `TC_APP_14_ExecuteUninstallWorkflow_WhenDpkgPurgeDropsConnectionAtEnd_VerifiesPackageRemovedOnReconnect` 🆕
- `TC_APP_16_ExecuteLinuxUploadWithFallback_UsesScpFirst_AndSkipsSftpWhenScpSucceeds` 🆕
- `TC_APP_17_ExecuteLinuxUploadWithFallback_WhenScpFails_FallsBackToSftpWithMtuReclampAndRetry` 🆕

**SshClientFactoryTests** — `SshClientFactoryTests.cs` — 12 hàm / 28 case

- `ShouldAvoidCurve25519_OnlyForOpenSshForWindows` (7)
- `CreateSsh_AndSftp_LeaveAlgorithmsUntouchedUntilBannerArrives`
- `RemoveCurve25519_KeepsEcdhFallbacks`
- `UploadHelperCommands_StayUnderSafeExecLength` (4)
- `FinalizeScript_VerifiesHash_AndOnlyMovesIntoCacheWhenCaching`
- `IsPostQuantumKex_MatchesMlKemAndSntrupAlgorithmsAndPrefixes` 🆕 (8)
- `CreateSsh_AndSftp_RemovePostQuantumKexOnCreation_WhileKeepingCurve25519AndEcdh` 🆕
- `RemovePostQuantumKex_LinuxVsOpenSshForWindows_PreservesCompactFallback` 🆕
- `RemovePostQuantumKex_WhenOnlyPostQuantumAlgorithmsPresent_KeepsAtLeastOneFallback` 🆕
- `Harden_WhenServerSendsOpenSshForWindowsBanner_RemovesBothPostQuantumAndCurve25519` 🆕
- `CreateSftp_ConfiguresPmtudSafeBufferSize_OperationTimeout_AndKeepAlive` 🆕
- `TC_APP_15_CreateScp_Configures64KbBufferSize_OperationTimeout_KeepAlive_AndHardenedKex` 🆕

**WindowsRemoteProvisioningTests** — `WindowsRemoteProvisioningTests.cs` — 29 hàm / 99 case

- `QuotePowerShell_NormalString_WrapsInSingleQuotes`
- `QuotePowerShell_SingleQuotesInside_DoublesSingleQuotes`
- `QuotePowerShell_CommandInjectionCharacters_AreNeutralizedAndNewlinesStripped`
- `ValidateWindowsUsername_ValidNames_ReturnsInput` (5)
- `ValidateWindowsUsername_MaliciousOrInvalidNames_ThrowsArgumentException` (12)
- `IsWindowsSftpPath_DetectsDrivePathsCorrectly` (9)
- `NormalizeSftpPath_NormalizesWindowsAndLinuxPaths` (9)
- `ToWindowsLocalPath_ConvertsSftpPathToNativeWindowsPath` (4)
- `GetParentSftpPath_NavigatesUpCleanlyOnBothOs` (9)
- `CombineSftpPath_JoinsBaseAndChildCleanly` (4)
- `ParseOsDetectionOutput_IdentifiesLinuxAndWindowsCorrectly` (13)
- `ParseAgentConfigJson_ValidJsonWithBomAndComments_ExtractsPortAndToken`
- `ParseAgentConfigJson_MissingPort_DefaultsTo17600`
- `ParseAgentConfigJson_InvalidOrEmptyToken_ReturnsNull` (4)
- `BuildWindowsMetricsCommand_ContainsExpectedCimQueries`
- `ParseMetricsOutput_StandardThreeLines_ParsesCpuRamAndDisk`
- `ParseMetricsOutput_CommaDecimalLocale_ParsesCorrectly`
- `ParseMetricsOutput_EmptyOutput_ReturnsNullTuple`
- `TranslateQuickCommandForWindows_MapsLinuxQuickCommandsToPowerShell` (5)
- `BuildOpenTerminalHereCommand_AdaptsToWindowsAndLinuxPaths`
- `BuildRecursiveDeleteCommand_AdaptsToWindowsAndLinuxPaths`
- `ParseHealthOutput_WindowsFiveSectionOutput_ExtractsAllMetricsAndProcesses`
- `BuildKillProcessCommand_GeneratesPowerShellForWindowsAndKillForLinux`
- `ValidateInstallerPackagePath_MatchingOsAndExtension_Succeeds` (5)
- `ValidateInstallerPackagePath_CrossOsMismatch_ThrowsInvalidOperationException`
- `ValidateInstallerPackagePath_UnsupportedExtension_ThrowsArgumentException` (3)
- `BuildWindowsInstallCommand_MsiAndExe_GeneratesSilentCommands`
- `BuildWindowsUninstallAndLaunch_EscapeAppName_AndUseEncodedCommand`
- `WindowsBootstrapScripts_ExistAndContainRequiredProvisioningSettings`

### C07-Kiosk — Kiosk

**KioskTargetDetectorTests** — `KioskTargetDetectorTests.cs` — 3 hàm / 13 case

- `ParseLinuxProbe_DecidesOnlyWhenEvidenceIsUnambiguous` (9)
- `ParseLinuxProbe_MissingOrNonLinuxOutput_IsUnknown` (3)
- `ParseLinuxProbe_ToleratesCrlfAndKeepsOsName`

**KioskScriptsResolveTests** 🆕 — `KioskScriptsResolveTests.cs` — 6 hàm / 9 case (2026-11-25) — *Vùng: chọn bộ script khi deploy (cả 2 tab Config máy tính / Config phần mềm)*

- `StaleScriptsFolderInParent_IsIgnored_BundledScriptsWin` (2: linux-kiosk, lubuntu-kiosk) — máy bàn giao có `scripts\` cũ ở thư mục cha → vẫn dùng bộ đi kèm tool
- `StaleScriptsFolderInCurrentDirectory_IsIgnored_BundledScriptsWin` — shortcut "Start in" trỏ vào thư mục cũ
- `NoBundledScripts_StaleFolderWithoutSolution_IsNotUsed`
- `NoBundledScripts_RunningInsideSourceRepo_UsesRepoScripts`
- `IncompleteBundledFolder_IsSkipped`
- `BundledScripts_UseSudoHelper_NeverBareSudo` (2) — bộ đi kèm phải dùng `KIOSK_SUDO_PASS | sudo -S`

**WindowsKioskDeployTests** — `WindowsKioskDeployTests.cs` — 30 hàm / 60 case (cập nhật 2026-12-03)

- `KioskDeployOptions_WindowsProperties_HaveExpectedDefaults`
- `GenerateWindowsDeployScript_MachineScope_AllEnabled_ContainsAllPolicies`
- `GenerateWindowsDeployScript_MachineScope_AllDisabled_RevertsAllPolicies`
- `GenerateWindowsDeployScript_SoftwareScope_AutostartAndWatchdog_GeneratesProperScript`
- `GenerateWindowsDeployScript_SoftwareScope_CustomShell_SetsWinlogonShell`
- `KioskAppEntry_PropertiesAndEquality_WorkCorrectly`
- `Utf8WithBom_StartsWithBomAndKeepsVietnameseText`
- `GenerateWindowsDeployScript_SetsUtf8OutputBeforeFirstOutput`
- `GenerateWindowsDeployScript_NewItemOnRegistryKey_IsGuardedByTestPath`
- `GenerateWindowsDeployScript_SoftwareScope_EmptyAppExec_DeletesWatchdogAndAutostart`
- `WindowsAgentScripts_KeepUtf8BomAndSyncWithCcuResources` (2)
- `InstallWinAgentScript_RegistersLocalSystemWindowsService_AndCleansLegacyTask`
- `RebootCommands_UseDelayedForcedWindowsShutdown_AndSafeLinuxNohup`
- `ShouldPromptRebootAfterDeploy_MatchesRequiredOptions` (11)
- `ShouldPromptRebootAfterDeploy_Lubuntu_OnlyPromptsForRebootRequiredChanges` (7)
- `ParseMachineStateProbeOutput_Lubuntu_ParsesAllFlagsAndIgnoresNoise`
- `ParseMachineStateProbeOutput_UbuntuGnome_ParsesAllGnomeFlags_AndPartialLeavesNull`
- `ParseMachineStateProbeOutput_Windows_ParsesPolicies_AndEmptyReturnsAllNull`
- `BuildProbeCommands_TargetCorrectGnomeKeysAndEncodedWindowsPowerShell`
- `BuildSkipEnvVars_IncludesOnlyEnabledSkipFlags`
- `ComputeMachineDiff_Lubuntu_HandlesNoChanges_PartialChanges_AndNullInitialState`
- `ComputeMachineDiff_UbuntuGnomeAndWindows_HandleNoChanges_Partial_AndNullInitial`
- `GetTouchTransformationMatrix_ReturnsStandardXorgMatrices` 🆕 (4)
- `ParseTouchTransformationMatrix_HandlesFormattingAndRejectsCustomMatrices` 🆕 (5)
- `BuildXorgMonitorConf_ValidatesOutputName_AndFormatsSection` 🆕
- `BuildXorgTouchCalibrationConf_FormatsInputClassSection` 🆕 (4)
- `ParseDisplayProbeOutput_ParsesOutputs_MonitorConf_AndTouchMatrix` 🆕
- `TouchRotationComboMapping_SupportsAutoAndIndependentAngles` 🆕 (5)
- `GetTouchRotationComboIndex_AndPreview_UseIndependentTouchAngleWhenDifferentFromDisplay` 🆕
- `BuildRuntimeX11RotationCommand_UsesEffectiveTouchRotation_AndGuardsTouchpadAndReset` 🆕

### C08-DeviceMgmt — Quản lý máy đích

**BulkComputerPlannerTests** 🆕 2026-11-30 — `BulkComputerPlannerTests.cs` — 10 hàm / 22 case — cửa sổ "Thêm nhiều máy" (sinh dải IP, đánh số tên nối tiếp)

- `ExpandRange_StartToEnd_IsInclusive`
- `ExpandRange_Count_WinsOverEndIp`
- `ExpandRange_NoEndNoCount_IsSingleMachine`
- `ExpandRange_CrossingSubnet_SkipsNetworkAndBroadcast`
- `ExpandRange_FullSlash24_Is254Machines`
- `ExpandRange_InvalidInput_ReturnsNullWithMessage` (13)
- `NextNameNumber_ContinuesAfterHighestExisting_CaseInsensitive`
- `NextNameNumber_NoMatchOrEmptyPrefix_StartsAtOne`
- `NextNameNumber_PrefixWithTrailingSpace_IsKept`
- `BuildName_EmptyPrefix_IsEmpty`

**ComputerProfileStoreTests** — `ComputerProfileStoreTests.cs` — 7 hàm / 7 case

- `Save_NewProfile_AssignsIdAndPersists`
- `SaveMany_AddsNewAndMergesSameHostPort_PersistsAll` 🆕 2026-11-30
- `DeleteMany_RemovesOnlyGivenIds_AndPersists` 🆕 2026-11-30 (xoá hàng loạt)
- `MarkAgentRemoved_ClearsTokenAndPinnedFingerprint_KeepsSsh` 🆕 2026-11-30 (gỡ remote)
- `Save_ExistingProfile_PreservesTlsCertFingerprint`
- `UpdateTlsFingerprint_WhenEmpty_UpdatesAndPersists`
- `Delete_RemovesProfileFromStore`

**ComputerStatusCheckerTests** — `ComputerStatusCheckerTests.cs` — 8 hàm / 11 case

- `ProbeResult_BothReachable_ReturnsOnline`
- `ProbeResult_SshReachableOnly_ReturnsOffline`
- `ProbeResult_AgentReachableOnly_ReturnsOffline`
- `ProbeResult_NeitherReachable_ReturnsOffline`
- `ProbeAsync_InvalidOrUnreachableHost_ReturnsBothFalse`
- `ProbeAsync_EmptyHost_ReturnsImmediatelyWithoutThrowing`
- `BuildMetricsProbeKey_NormalizesHostCasingWhitespaceAndDefaultPort` 🆕 (4)
- `MetricsProbeGuard_PreventsConcurrentDuplicatesForSameHostPort_AndReleasesOnEnd` 🆕

**HealthMonitorSortTests** — `HealthMonitorSortTests.cs` — 4 hàm / 4 case

- `NextSortState_CyclesNoneAscDescNone_AndResetsOnNewColumn`
- `SortProcesses_NumericColumns_SortByNumberNotLexicographical`
- `SortProcesses_TextColumns_SortAlphabeticallyIgnoreCase`
- `SortProcesses_None_PreservesOriginalOrder`

**ComputerProfileTests** 🆕 — `RemoteAppManagementTests.cs` — 4 hàm / 7 case

- `DisplayName_FallsBackToHostPort_WhenNameEmpty`
- `MarkChecking_ResetsReachability_AndRaisesTooltipChanges`
- `ApplyStatusResult_SetsStatusAndPerPortTooltips` (4)
- `NewProfile_IsUnknown_WithNeutralTooltips`

**RemoteNetworkConfigServiceTests** — `RemoteNetworkConfigServiceTests.cs` — 9 hàm / 16 case (cập nhật 2026-11-25)

- `TryParsePrefix_AcceptsPrefixAndContiguousMaskOnly` (8)
- `Validate_RejectsInjectionGatewayOutsideSubnetBadDnsAndLoopback`
- `Validate_AcceptsMultipleAddressesAndGatewaysButRejectsDuplicates`
- `IpEntry_Mask_MatchesPrefix`
- `ParseAdapters_ReadsLinuxAndWindowsLines`
- `ParseAdapters_SameGatewayWithDifferentMetrics_IsMergedKeepingLowestMetric` 🆕 (2 tuyến mặc định cùng gateway khác metric → gộp, cấu hình đọc ra áp dụng lại được)
- `WindowsReadScript_ReadsOnlyActiveRoutes` 🆕
- `BuildLinuxApplyScript_QuotesConnection_UsesRoutesAndRollsBack`
- `BuildWindowsApplyScript_ContainsAllAddressesAndGateways_AndIsAscii`

**TopParserTests** — `TopParserTests.cs` — 6 hàm / 6 case

- `Parse_NullOrEmpty_ReturnsNullCpuAndEmptyProcesses`
- `Parse_EnglishLocale_StandardDot_CalculatesAccurately`
- `Parse_VietnameseLocale_CommaDecimal_CalculatesAccuratelyWithoutDroppingIntegerPart`
- `Parse_TwoIterationsBatchOutput_PicksSecondIterationForSteadyState`
- `Parse_FallbackToUs_WhenIdleMissing`
- `Parse_IdleWithoutSpaceAfterComma_ParsesIdleCorrectly`

**WakeOnLanServiceTests** — `WakeOnLanServiceTests.cs` — 3 hàm / 14 case

- `SendMagicPacketAsync_EmptyOrNullMac_ThrowsArgumentException` (3)
- `SendMagicPacketAsync_InvalidMacFormat_ThrowsArgumentException` (5)
- `SendMagicPacketAsync_ValidMacFormats_DoesNotThrow` (6)

**ZcuAgentDiscoveryServiceTests** — `ZcuAgentDiscoveryServiceTests.cs` — 7 hàm / 11 case (2026-11-30: quét cả /24 `ScanAsync` → quét theo danh sách máy `ScanHostsAsync`, cả cổng SSH lẫn Remote)

- `GetLocalSubnetBases_DoesNotThrow_AndReturnsValidFormat`
- `DiscoveredZcuAgent_RecordEquality_WorksCorrectly`
- `DiscoveredZcuAgent_WithoutFingerprint_DefaultsToNull`
- `ScanHostsAsync_WithCancelledToken_ThrowsOperationCanceledException`
- `IsSshBanner_DetectsSshVersionLine` (5) 🆕
- `ScanHostsAsync_ReportsSshAndRemoteAgent_PerHost_IncludingUnreachable` 🆕
- `ProbeTlsFingerprintAsync_OnTlsAgent_ReturnsSha256Hex_AndNullWhenUnreachable`

### C09-CcuUI — Logic giao diện CCU

**BulkAddComputersWindowTests** 🆕 2026-12-02 — `BulkAddComputersWindowTests.cs` — 9 hàm / 9 case — quét xong bỏ máy không phản hồi, đánh số lại tên tự sinh; chọn máy để thêm (đã tick / tất cả); bộ lọc SSH được / Đã cài remote; đồng bộ bảng không nhảy dòng; nhãn trạng thái sau "Kiểm tra & lấy token" & xoá thông báo lỗi cũ (`ClearMessage`); ánh xạ lỗi SSH

- `RemoveUnresponsive_DropsOnlyScannedRowsWithNeitherSshNorRemote`
- `RemoveUnresponsive_RenumbersAutoNames_KeepsUserEditedNames`
- `RemoveUnresponsive_AllResponding_KeepsRowsAndNames`
- `PickRowsToAdd_Selected_OnlyTickedNewRows_All_EveryNewRow`
- `MatchesFilter_SshOk_IsLoginSuccess_RemoteInstalled_IsTokenRead`
- `SyncCollection_OnlyAddsAndRemovesDifferences_KeepingOrder`
- `RowPills_ReflectCheckResult`
- `DescribeSshError_MapsToShortLabels`
- `ClearMessage_ClearsSaveValidationError_RestoringCheckPill` 🆕

**MultiRemoteTests** — `MultiRemoteTests.cs` — 33 hàm / 96 case (cập nhật 2026-12-02: + `ValidateHostDuplicate_*` check trùng IP trên `ComputerEditWindow`)

*Vùng: chọn máy & thanh bên*
- `SelectMultiRemoteTargets_WhenNoneSelected_ReturnsEmpty_NeverFallsBackToAgentReachable`
- `SelectMultiRemoteTargets_ReturnsOnlyTickedProfiles_RegardlessOfReachability`
- `ComputeSelectionSummary_NullOrEmpty_ReturnsZeroAndNotAllSelected` 🆕
- `ComputeSelectionSummary_CountsExactlyTickedRows` 🆕 — ảnh lỗi: tick 3 máy mà báo "Đã chọn 4"
- `ComputeSelectionSummary_AllTicked_ReportsAllSelected` 🆕
- `ComputeSelectionSummary_UntickAllAfterSelectAll_EndsAtZero_AndSelectAllCleared` 🆕 — ảnh lỗi: "Chọn tất cả" còn tick, 0 dòng tick, báo "Đã chọn 1"
- `ComputeSelectionSummary_FollowsEveryTickAndUntick_NoLag` 🆕
- `ComputeSelectionSummary_IgnoresTickedProfilesHiddenByFilter` 🆕
- `MatchesSidebarFilter_FiltersByStatusAndCaseInsensitiveQuery` (8)

*Vùng: kích thước lưới (Tự động / thủ công)* — Tự động mở rộng 1×1 → 1×2 → 2×2 → 2×3 → 3×3 → 3×4 → 4×4… (ưu tiên vuông, vuông thì thêm cột), quá 10 × 10 thì thêm hàng cuộn
- `ComputeAutoGrid_ReturnsExpectedRowsAndColumns` (17)
- `ComputeAutoGrid_GrowsInSameOrderAsExpandGrid` 🆕
- `ComputeGridDimensions_ComputesScrollAndOverflowRowsCorrectly` (9)
- `ParseGridDimension_ClampsAndFallsBackSafely` (8)
- `ExpandGrid_PrefersSquare_ThenAddsColumn` 🆕 (7)

*Vùng: ô lưới & kéo thả (đổi chỗ, ô trống, kéo máy từ danh sách, lưới đầy tự mở rộng — Tự động vẫn giữ Tự động)*
- `SyncSlots_NewSessions_FillFirstEmptySlots_AndPadToConfiguredCount` 🆕
- `SyncSlots_NoSessions_StillShowsAllEmptySlots` 🆕
- `SyncSlots_ClosedSession_LeavesGap_OthersKeepTheirPlace` 🆕
- `SyncSlots_NewSessionGoesIntoFirstGap` 🆕
- `SyncSlots_GridShrinks_SessionOutsideGridMovesIntoFreeSlot` 🆕
- `MoveSlot_ToEmptySlot_Moves_ToOccupiedSlot_Swaps` 🆕
- `MoveSlot_InvalidTarget_ChangesNothing` 🆕 (3)
- `RemapSlots_KeepsRowAndColumn_OfEachMachine_NewCellsEmpty` 🆕
- `GrowGridForDrop_FullGrid_GrowsOneStep` 🆕 (7)
- `GrowGridForDrop_ManualGridAtMax_ReturnsNull` 🆕
- `AutoGrid_DropOnFull2x2_NewMachineGoesTopRight_OthersKeepRowAndColumn` 🆕
- `AutoGrid_CloseSession_GridShrinks_MachinesKeepRowAndColumn` 🆕
- `AutoGrid_Shrink_MachineInRemovedColumn_MovesIntoFreeCell_NoMachineLost` 🆕

*Vùng: khung hình remote & focus*
- `RemoteScreenViewModel_UniformDisplayMode_DoesNotConflictAndPreservesAspect`
- `RemoteScreenViewModel_PropertyChangedUnsubscription_AndDispose_AreCleanAndIdempotent`
- `ShouldAutoFocusRemoteControl_HandlesActivationLifecycleAndTextInputSafely` 🆕 (6)

*Vùng: kiểm tra trùng IP (`ComputerEditWindow.ValidateHostDuplicate`)*
- `ValidateHostDuplicate_EmptyOrWhitespaceHost_ReturnsNull` 🆕 (3)
- `ValidateHostDuplicate_MatchesExistingHostIgnoringCaseAndWhitespace` 🆕 (4)
- `ValidateHostDuplicate_AllowsOwnProfileId_BlocksDifferentId` 🆕

**RemoteScreenInteractionTests** — `RemoteScreenInteractionTests.cs` — 8 hàm / 17 case (cập nhật 2026-11-26)

- `DeleteRepeatInterval_StartsWithInitialDelay_AndAcceleratesMonotonically`
- `ShouldHideLocalCursor_OnlyTrueWhenStreamingWinAgent` (6)
- `ShouldCaptureSystemKeys_OnlyWhenStreamingActiveAndNotTypingInChat` (4)
- `ShouldCaptureSystemKeys_RespectsControlActiveInMultiSession` 🆕 (2)
- `SystemKeyHook_InterceptsWinPlusR_AndOtherWinCombos_ButPassesPlainKeys`
- `SystemKeyHook_DisablingCapture_ClearsHeldWinState`
- `SystemKeyHook_NotInstalled_DoesNotSwallowWinKeyInControl` 🆕
- `IsForegroundWindowMatch_BlocksCaptureOnlyWhenHostDiffersFromForeground` 🆕

**SessionRecorderTests** — `SessionRecorderTests.cs` — 5 hàm / 5 case

- `Constructor_WithNullStream_ThrowsArgumentNullException`
- `Constructor_WritesRiffAviHeaders_CorrectDimensions`
- `AddFrame_WithOddByteLength_PadsToEvenAlignment`
- `Dispose_PatchesFrameCountAndWritesIdx1`
- `AddFrame_AfterDispose_SilentlyIgnored`

### C10-Windows — Máy đích Windows (WinAgent + script cài)

**WindowsInstallScriptTests** 🆕 — `OsScriptTests.cs` — 7 hàm / 7 case

- `Token_IsGeneratedRandomly_WhenEmptyOrPlaceholder`
- `Firewall_OpensAgentPort_AndPing`
- `WindowsService_AutoStart_RestartsOnFailure_AndReplacesOldScheduledTask` (2026-11-25 — thay test cũ `ScheduledTask_StartsAtLogon…`: từ G043 agent chạy dạng Windows Service LocalSystem)
- `AutoLogon_IsWrittenOnlyWhenAutoLogonUserGiven`
- `Uninstall_RemovesTaskFirewallAndFiles`
- `Reinstall_PreservesExistingConfigAndMigratesTlsCertToDataDir`
- `GoldenImageAndUsbScripts_ExistWithExpectedEncoding`

**WinAgentKeyboardTests** 🆕 — `WindowsAgentTests.cs` — 10 hàm / 259 case

- `EveryPhysicalKeyCcuSends_HasAWindowsScancode` (104)
- `PhysicalKey_MapsToStandardScancodeSet1` (19)
- `Pause_UsesVirtualKey_BecauseItHasNoSingleScancode`
- `UnknownRawKeycode_IsIgnored` (4)
- `EveryKeysymCcuSends_IsTypeableOnWindows` (103)
- `SpecialKey_MapsToCorrectVirtualKey` (16)
- `VietnameseAndPrintableCharacters_AreSentAsUnicode` (7)
- `SupplementaryPlaneKeysym_IsAccepted_ButLoneSurrogateIsRejected`
- `UnknownKeysym_IsIgnored` (3)
- `AllSpecialKeysInCcuTable_ExistInWinAgentTable`

**WinAgentMouseTests** 🆕 — `WindowsAgentTests.cs` — 2 hàm / 9 case

- `Normalize_EveryPixelRoundTripsExactly` (7)
- `Normalize_ClampsOutsideCoordinatesToScreenEdge` (2)

### C11-Ubuntu — Máy đích Ubuntu (GNOME)

**UbuntuTargetTests** 🆕 — `OsScriptTests.cs` — 7 hàm / 7 case

- `CcuInstaller_UbuntuGnome_AlwaysForcesXorg_EvenWithoutVirtualOrExternalDisplay`
- ❌ `ManualSetupScript_Ubuntu_DisablesWaylandInGdm`
- `ManualSetupScript_Ubuntu_InstallsUserServiceThatStartsAtBoot`
- `KioskArgs_Ubuntu_MatchScriptParameterCount`
- `KioskArgs_Ubuntu_PositionsMatchMeaning`
- `GnomeKioskScripts_UseGnomeMechanisms`
- `UbuntuKioskScripts_ConfigureWatchdogAutostartAndLockdown`

**LinuxKeysymTests** 🆕 — `OsScriptTests.cs` — 3 hàm / 8 case

- `EveryKeyCcuSends_IsAValidX11Keysym`
- `CtrlShortcuts_SendLetterKeysym_NotControlCode` (3)
- `VietnameseCharacters_UseXkbUnicodeKeysyms` (4)

### C12-Lubuntu — Máy đích Lubuntu (LXQt) + đóng gói script

**LubuntuTargetTests** 🆕 — `OsScriptTests.cs` — 8 hàm / 8 case

- `KioskArgs_Lubuntu_MatchScriptParameterCount`
- `KioskArgs_Lubuntu_PositionsMatchMeaning`
- `LubuntuKioskScripts_UseSddmAndOpenbox_NotGnome`
- `ManualSetupScript_Lubuntu_InstallsUserService_AndDisablesBlankingWithoutGnome`
- `LubuntuKioskScripts_ConfigureWatchdogAutostartAndLockdown`
- `LubuntuKioskScripts_ApplyPanelAndDesktopIconsImmediately_WithUserSessionAndSystemdScope`
- `LubuntuKioskScripts_ReloadsOpenboxAndGlobalKeysDaemonSafely_Without15CharCommBug`
- `LubuntuKioskScripts_SupportSkipEnvVars_AndVerifyLxqtPanelWithLfOnly` 🆕

**ScriptPackagingTests** 🆕 — `OsScriptTests.cs` — 4 hàm / 16 case

- `BundledScripts_AreIdenticalToSourceScripts`
- `ShellScript_UsesLfLineEndings_AndNoBom` (13 — đã đóng `D-LNX-01` ngày 2026-12-07, nâng lên Regression chính thức)
- `PowerShellScriptsWithVietnamese_HaveUtf8Bom_ForWindowsPowerShell51` (2026-11-25: quét cả `scripts\` nguồn + gói CCU)
- `BatchFiles_AreAsciiOnly` (2026-11-25: quét cả `scripts\` nguồn + gói CCU)

### C13-E2E — Đầu-cuối trên máy đích thật

**WindowsE2ETests** 🆕 — `RealDeviceE2ETests.cs` — 9 hàm / 9 case

- ⏭ `E2E01_Connect_Tls_CorrectAgent`
- ⏭ `E2E02_Frames_MatchScreenSize_AndAreJpeg`
- ⏭ `E2E03_Fps_AndRtt_WithinLimits`
- ⏭ `E2E04_Clipboard_RoundTrip_Vietnamese`
- ⏭ `E2E05_File_UploadDownload_RoundTrip`
- ⏭ `E2E06_SysInfo_And_Monitors_Respond`
- ⏭ `E2E07_PrivacyMode_TurnsOnThenOff`
- ⏭ `E2E08_WrongToken_Rejected_ThenCorrectTokenWorks`
- ⏭ `E2E09_Reconnect_AfterDisconnect`

**UbuntuE2ETests** 🆕 — `RealDeviceE2ETests.cs` — 9 hàm / 9 case

- ⏭ `E2E01_Connect_Tls_CorrectAgent`
- ⏭ `E2E02_Frames_MatchScreenSize_AndAreJpeg`
- ⏭ `E2E03_Fps_AndRtt_WithinLimits`
- ⏭ `E2E04_Clipboard_RoundTrip_Vietnamese`
- ⏭ `E2E05_File_UploadDownload_RoundTrip`
- ⏭ `E2E06_SysInfo_And_Monitors_Respond`
- ⏭ `E2E07_PrivacyMode_TurnsOnThenOff`
- ⏭ `E2E08_WrongToken_Rejected_ThenCorrectTokenWorks`
- ⏭ `E2E09_Reconnect_AfterDisconnect`

**LubuntuE2ETests** 🆕 — `RealDeviceE2ETests.cs` — 9 hàm / 9 case

- ⏭ `E2E01_Connect_Tls_CorrectAgent`
- ⏭ `E2E02_Frames_MatchScreenSize_AndAreJpeg`
- ⏭ `E2E03_Fps_AndRtt_WithinLimits`
- ⏭ `E2E04_Clipboard_RoundTrip_Vietnamese`
- ⏭ `E2E05_File_UploadDownload_RoundTrip`
- ⏭ `E2E06_SysInfo_And_Monitors_Respond`
- ⏭ `E2E07_PrivacyMode_TurnsOnThenOff`
- ⏭ `E2E08_WrongToken_Rejected_ThenCorrectTokenWorks`
- ⏭ `E2E09_Reconnect_AfterDisconnect`

**ArmDrmE2ETests** 🆕 — `RealDeviceE2ETests.cs` (`OS=ArmDrm`, đã verify trên `192.168.21.59`: 9/9 PASS) — 9 hàm / 9 case

- `E2E01_Connect_Tls_CorrectAgent`
- `E2E02_Frames_MatchScreenSize_AndAreJpeg`
- `E2E03_Fps_AndRtt_WithinLimits`
- `E2E04_Clipboard_RoundTrip_Vietnamese`
- `E2E05_File_UploadDownload_RoundTrip`
- `E2E06_SysInfo_And_Monitors_Respond`
- `E2E07_PrivacyMode_TurnsOnThenOff`
- `E2E08_WrongToken_Rejected_ThenCorrectTokenWorks`
- `E2E09_Reconnect_AfterDisconnect`

### C14-ArmDrm — Agent ARM64 DRM/KMS (Rockchip RV1126B)

**ArmDrmAgentTests** 🆕 — `ArmDrmAgentTests.cs` — 28 hàm / 28 case

- `TC_DRM_01_PixelConverter_Ar24AndXr24_WithAndWithoutPadding_ConvertsExactBgra`
- `TC_DRM_02_PixelConverter_Ab24Xb24AndRg16_ConvertsToBgra8888`
- `TC_DRM_03_EvdevTouchMouseInjector_MapToAbs_MapsAndClampsWithoutSwappingAxes`
- `TC_DRM_04_EvdevTouchMouseInjector_InputEventLayoutAndOrder_HoverDoesNotEmit`
- `TC_DRM_05_NoopKeyboardInjector_DoesNotThrow`
- `TC_DRM_06_ArmDrmClipboardService_RoundTripVietnameseAndFilesNoop`
- `TC_DRM_07_ArmDrmMonitorProvider_ReturnsSingleMonitorFromCapturerSize`
- `TC_DRM_08_ArmDrmDesktopPlatformService_AgentNameAndSysInfoJson`
- `TC_DRM_09_ArmDrmPrivacyScreen_TogglesAndRestoresFromCrashMarker`
- `TC_DRM_10_LoopbackAgentHost_ArmDrmMocks_HelloAckAndMultiClientCopyingEncoder`
- `TC_DRM_11_DrmModeFB2_LayoutMatchesLibdrm2AbiOnAarch64`
- `TC_DRM_12_DrmObjectPropsStructs_LayoutMatchesAarch64Lp64`
- `TC_DRM_13_PixelConverter_Nv12AndNv21_ContiguousAndTwoPlaneWithPadding_Bt601AndBt709`
- `TC_DRM_14_PixelConverter_CropAndScaleNv12_AndSafeScreenClipping`
- `TC_DRM_15_MultiPlaneCompositing_Nv12UnderlayAndAr24AlphaModes`
- `TC_DRM_16_PlaneSortingAndFastPathEligibility`
- `TC_DRM_17_PixelConverter_BoundsChecks_OddDimensions_AndOutOfRangeSrcClamping`
- `TC_DRM_18_FastPath1To1_Nv12AndNv21_BitExactParityWithGeneralPath` 🆕
- `TC_DRM_19_FastPath1To1_Ar24AndXr24_UlongBlock_BitExactParityWithGeneralPath` 🆕
- `TC_DRM_20_CopyMappedRowsToStaging_BoundsPaddingCropAndBufferReuse` 🆕
- `TC_DRM_21_ClipAndRowRange_And_CoversScreenOpaquely_EdgeCases` 🆕
- `TC_DRM_22_MultiPlane_800x1280_RealisticCameraOverlay_StagedParity` 🆕
- `TC_DRM_23_ArmDrmTurboJpegEncoder_FallbackToSkiaWhenNativeUnavailable_ProducesValidJpeg` 🆕
- `TC_DRM_24_ArmDrmTurboJpegEncoder_NativeSuccessAndFailureFallback_Mocked` 🆕 (2026-11-25: kiểm tra tái sử dụng buffer bằng cùng mảng `byte[]` thay vì cùng địa chỉ IntPtr — hết chập chờn do GC dời buffer không ghim)
- `TC_DRM_25_ArmDrmPipelinedBroadcaster_PingPongConcurrency_NoBufferCorruptionAndDropsGracefully` 🆕
- `TC_DRM_26_ArmDrmPipelinedBroadcaster_ZeroSubscribersIdleAndCleanShutdown` 🆕
- `TC_DRM_27_SkipChangeDetection_SkipsCompareOnlyWhenFlaggedTrue` 🆕
- `TC_DRM_28_CompositeRgbRows1To1_4xUlongUnrolled_BitExactParityWithGeneralPath` 🆕

## 5. Đối chiếu các phát hiện review trước (R1–R6)

| # | Phát hiện | Trạng thái |
|---|---|---|
| R1 | Kết nối chưa xác thực chiếm slot CCU | Đã có test → **D-STR-03** |
| R2 | CCU vào sau chờ ~2 s mới thấy hình | Đã có test → **D-STR-04** |
| R3 | `AdaptiveQuality` là code chết | Đã có test → **D-STR-05** |
| R4 | 2 test chỉ chép lại thuật toán | **Đã thay** bằng test chạy code thật: `JpegQuality_IsCappedByNumberOfViewers`, `CaptureRate_IsCappedByNumberOfViewers`, `MouseMovesQueuedWhileInjectorBusy_AreCoalescedToLatest` |
| R5 | CCU tải file không chặn vượt kích thước | Đã có test → **D-FT-02** |
| R6 | Mount đè lên `/home/<user>` | Bỏ — đã bỏ tính năng mount |

## 6. Vùng chưa có test tự động

- **CcuUI Views** (~10.000 dòng Avalonia) — cần Avalonia.Headless hoặc tách logic ra ViewModel/hàm tĩnh.
- **Luồng SSH thật** (`ZcuRemoteInstallerService`, `KioskDeployService` Linux, cài/gỡ/update app): chỉ test phần sinh lệnh/tham số; phần chạy qua SSH cần máy đích (nằm trong checklist E2E thủ công).
- **Lớp phụ thuộc HĐH**: chụp X11/GDI, XTest/SendInput thật, clipboard thật, che màn hình thật — kiểm bằng bộ C13-E2E (tự động) + [E2E-MANUAL-CHECKLIST.md](E2E-MANUAL-CHECKLIST.md).
- **Gõ tiếng Việt qua bộ gõ trên máy đích** (UniKey/IBus) và khởi động lại / rút màn hình — chỉ kiểm tay (checklist mục C, A).

## 7. Ghi chú bảo trì bộ test

- Test kiểm nội dung script chỉ xác nhận script **có** đoạn code cần thiết, không chạy script; thay đổi lớn về cách viết script có thể cần sửa test.
- Bộ E2E máy thật để lại 1 file `ipgs-e2e …` 2 MB trong thư mục nhận mỗi lượt, ghi đè clipboard và che đen màn hình thật vài giây — chỉ chạy trên máy thử nghiệm (tắt phần che màn hình bằng `"testPrivacy": false`).
- Đã sửa kèm: đường dẫn mẫu sai `/etc/xdg/lxqt/globalkeyshortcuts.conf/globalkeyshortcuts.conf` trong `lubuntu-kiosk/2-configure-system.sh` (cả bản Resources).

## 8. Ghi chú trước khi release (tạm gác — không phải lỗi logic)

Các mục dưới đây là cấu hình/bảo mật **cố ý để tiện phát triển & thử nghiệm**. Chưa release nên chưa xử lý, nhưng phải rà lại trước khi phát hành cho khách. Không viết test tự động cho nhóm này.

| # | Nhóm | Hiện trạng | Cần làm trước release |
|---|---|---|---|
| P1 | Bản quyền | `LicenseManagerService` có khoá superadmin cố định `ANHNV` trong mã — đọc DLL (ILSpy/strings) là thấy. | Bỏ khoá cứng; dùng license ký bằng private key như các license khác. |
| P2 | Bản quyền | **Chưa có chỗ nào gọi** `ValidateAndLoadLicense()` / `IsLicensed` — app hiện không kiểm tra bản quyền. | Gắn kiểm tra license lúc khởi động CCU. |
| P3 | Bản quyền | `GetHardwareId` lấy MAC của card mạng **đầu tiên đang Up** — thứ tự đổi khi bật/tắt Wi-Fi, VPN, USB tethering → license có thể tự mất hiệu lực. | Chọn card ổn định (vật lý, sắp xếp theo MAC) hoặc kết hợp nhiều nguồn; nên viết test khi làm. |
| P4 | Mật khẩu mặc định | Tài khoản quản trị Windows `kztek` / `123456` (kèm autologon) cố định trong `autounattend.xml`, `bootstrap-windows-ssh.ps1`, `prepare-golden-image.ps1`, `win-setup/config.ini`. | Quyết định chính sách mật khẩu cho máy khách (đổi theo dự án/sinh ngẫu nhiên, đổi sau cài đặt). |
| P5 | Code thử nghiệm trong repo | `check_ssh.cs` (IP `192.168.21.230`, user/pass thật), `TestSsh/Program.cs` (mật khẩu), các file nháp ở gốc `check.cs`, `test.cs`, `GenerateKeys.cs` đều đang được git theo dõi. | Xoá hoặc chuyển ra ngoài repo; không để lộ thông tin đăng nhập. |
| P6 | Khoá ký license | `KeyGen` / `GenerateKeys.cs` in private key ra console. | Đảm bảo private key không nằm trong repo/bản phát hành; không đưa KeyGen vào gói publish. |
| P7 | Whitelist IP | Mặc định `0.0.0.0/0` ở: trình cài từ CCU (`DefaultLanAllowedClientIPs`), `install-win-agent.ps1`, `win-setup`, `appsettings.json` đóng gói — trong khi `setup-zcu-agent.sh` mặc định chỉ 3 dải LAN nội bộ. Không thống nhất. | Chọn 1 mặc định chung (khuyến nghị dải LAN nội bộ hoặc IP máy remote). |
| P8 | Mã hoá kết nối | `RequireTls=false` mặc định (để tương thích CCU cũ); lần kết nối đầu (chưa ghim vân tay) nếu TLS lỗi thì CCU tự lùi về TCP không mã hoá. | Khi mọi CCU đã cập nhật: bật `RequireTls=true`, bỏ đường lùi plaintext. |
| P9 | SSH | CCU không kiểm vân tay host key SSH (không xử lý `HostKeyReceived`) — chấp nhận mọi máy đích, dễ bị giả mạo khi cài/chạy lệnh sudo. | Ghim host key lần đầu (TOFU) giống cách ghim vân tay TLS. |
| P10 | Build | Cảnh báo `SYSLIB0057` ở `TlsCertificateProvider` (constructor `X509Certificate2` lỗi thời trên .NET 9). | Dùng `X509CertificateLoader` khi nâng lên .NET 9. |
| P11 | Quy trình commit | `ZcuAgent/Net/ClientSession.cs` trong working copy bị đổi line ending LF→CRLF toàn file (diff 1.868 dòng, thực chất ~230 dòng). | Chuẩn hoá line ending trước khi commit để diff dễ review. |
| P12 | Token mặc định | `setup-zcu-agent.sh` (Ubuntu & Lubuntu) lùi về token cố định `ZCU_AGENT_DEFAULT_TOKEN_CHANGE_ME` nếu máy đích thiếu `openssl`; agent chỉ chặn token bắt đầu bằng `REPLACE_WITH` nên vẫn chạy với token ai cũng biết. | Sinh token bằng `/dev/urandom` khi thiếu openssl, và cho agent từ chối luôn token mặc định này. |

