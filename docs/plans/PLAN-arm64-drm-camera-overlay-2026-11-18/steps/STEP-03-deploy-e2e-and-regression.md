---
step: 03
title: Deploy lên 192.168.21.59, Kiểm chứng 2 DRM Planes, E2E & Regression + Docs
agent: qa-engineer, devops-engineer, qa-lead
status: done
started: 2026-11-18
completed: 2026-11-18
---

# STEP 03: Deploy lên `192.168.21.59`, Kiểm chứng 2 DRM Planes, E2E & Regression + Docs

## 1. Mục tiêu
1. Triển khai bản `ArmDrmAgent` mới (`linux-arm64 --self-contained true`) lên board `192.168.21.59` **không làm ảnh hưởng** `ilocker-fb.service`, `IPGS.RemoteControl.WinAgent` và `IPGS.RemoteControl.ZcuAgent`.
2. Kiểm chứng thực tế cả:
   - Luồng hoạt động bình thường của `ILocker.App` (`ArmDrmE2ETests` `9/9 PASS`).
   - Kịch bản thực nghiệm **2 DRM planes (`NV12` overlay `zpos=0` + `AR24` UI có vùng `alpha=0` `zpos=1`)** trên phần cứng `/dev/dri/card0` của `192.168.21.59` (bật camera trên `ILocker.App` hoặc kích hoạt kiểm tra trực tiếp nếu khả dụng, chụp từ CCU/ArmDrmAgent xác nhận vùng camera hiển thị hình thật sắc nét, không đen).
3. Theo dõi tài nguyên (0 rò rỉ FD/DMA-BUF, RAM `VmRSS`/cgroup ổn định, thời gian capture mượt trên 4× Cortex-A53).
4. Regression toàn bộ solution, cập nhật `code-graph/CODE-GRAPH.md` (R3) và `.gemini/shared/GOTCHAS.md` (nếu phát hiện ràng buộc ngầm mới).

## 2. Đầu việc chi tiết

### 2.1. Deploy & Kiểm thử thực tế trên `192.168.21.59`
- Đóng gói và triển khai `IPGS.RemoteControl.ArmDrmAgent` lên `192.168.21.59` (`/opt/ipgs-remote-agent`), bảo toàn `appsettings.json` và `agent-tls.pfx` (G028).
- Xác nhận `ilocker-fb.service` giữ nguyên trạng thái `active` không bị restart hay ảnh hưởng.
- Chạy `ArmDrmE2ETests` (`E2E01`..`E2E09` với `RC_E2E_TARGETS`): xác nhận `9/9 PASS`, hình ảnh `800×1280` khác đen, màu sắc chính xác.
- Kiểm chứng trực tiếp kịch bản **2 DRM planes (`NV12` `zpos=0` + `AR24` `zpos=1` với vùng `alpha=0`)** trên `/dev/dri/card0`:
  - Khi bật camera trên `ILocker.App` (hoặc kích hoạt test 2 DRM planes không phá `ilocker-fb.service`), xác nhận frame remote hiển thị đồng thời video camera từ `Plane 74` (`NV12`) qua vùng `alpha=0` và lớp UI từ `Plane 59` (`AR24`).
- Kiểm tra `/proc/<pid>/fd` (đếm số FD trước/trong/sau stream 30+ giây, xác nhận 0 leak FD/DMA-BUF), `VmRSS`, CPU và log `journalctl -u ipgs-remote-agent`.

### 2.2. Regression toàn Solution & Cô lập
- Chạy `dotnet build IPGS.RemoteControl.sln` — 0 error.
- Chạy `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build --filter "Status!=KnownDefect"` — 0 failed.
- Kiểm tra `IPGS.RemoteControl.WinAgent` và `IPGS.RemoteControl.ZcuAgent` build `-c Release` sạch sẽ và 0 thay đổi file nguồn.

### 2.3. Cập nhật Tài liệu & QA Sign-off
- DevOps Engineer cập nhật `code-graph/CODE-GRAPH.md` (R3) và `.gemini/shared/GOTCHAS.md` (nếu có gotcha mới về DRM multi-plane / `pixel blend mode` trên Rockchip RV1126B).
- QA Lead đối soát kết quả và ký `APPROVED`.
- Xuất `.docx` theo R1 cho các file `.md` cập nhật.

## 3. Tiêu chí hoàn thành
- Khi bật camera trên `192.168.21.59`, màn hình remote hiển thị rõ video camera + UI overlay (không còn đen sì).
- Fast path UI bình thường không giảm hiệu năng; 0 leak FD/DMABUF; `ilocker-fb.service`, `WinAgent`, `ZcuAgent` an toàn 100%.
- Toàn bộ unit test + E2E + regression PASS, QA Lead ký `APPROVED`, `CODE-GRAPH.md` đã cập nhật.

## 4. Handoff Log

**Thực hiện bởi:** QA Engineer (L5), QA Lead (L3), DevOps Engineer (L5) | **Ngày:** 2026-11-18  
**QA Lead Sign-off:** ✅ **APPROVED (0 P0/P1 bug)**

### 4.1. Kết quả Deploy & Kiểm chứng thực tế trên `192.168.21.59` (QA Engineer)
- **Deploy ARM64 DRM Agent:** Thành công qua `ZcuRemoteInstallerService.InstallZcuAgentAsync`:
  - `agent-tls.pfx` giữ nguyên SHA-256 `b9b2a5207f7e20ea4500d5665ee14efc753fb304c7d8feea0688c628247a0086` (bảo toàn TLS pinning — G028).
  - `ilocker-fb.service` giữ nguyên `active` (PID `1685` không bị restart hay gián đoạn).
  - `ipgs-remote-agent.service` `active` (PID `3307`, listen `:17600`).
- **E2E `ArmDrmE2ETests` (`E2E01`..`E2E09`):** **9/9 PASS** (`FPS ≈ 11.0`, `RTT ≈ 9 ms`, `decoded 800x1280, sampledColors=270, nonBlack=True`).
- **Kiểm chứng Camera / 2 DRM Planes thật trên `/dev/dri/card0` của `192.168.21.59`:**
  - Chạm nút **"LẤY ĐỒ"** `(400, 670)` qua `RemoteControlClient.SendMouseButtonAsync` → mở `FaceIdentityViewModel` (camera live).
  - `/sys/kernel/debug/dri/0/state` xác nhận đồng thời 2 planes active trên CRTC `73`:
    - `plane[74]` (`NV12`, `800x1280`, `pitch=832`, `offset[1]=1064960`, `normalized-zpos=0`, BT.601 limited).
    - `plane[59]` (`AR24`, `800x1280`, `pitch=3200`, `normalized-zpos=1`).
  - JPEG chụp qua `RemoteControlClient` (`800x1280`, `60646 bytes`, `centerNonBlack=7500/7500`) hiển thị đồng thời video camera thật từ `Plane 74` qua vùng `alpha=0` và đầy đủ UI overlay từ `Plane 59` (nút Back, logo KZtek, khung xanh, chữ); sau đó tự quay lại `HomeViewModel`.
- **Tài nguyên & Độ ổn định (stream 32.06s liên tục):**
  - FD count: `154 -> 155..156 -> 154` (`dmabuf=0` sau ngắt kết nối) → **0 leak FD/DMA-BUF**.
  - `VmRSS ~79.8 MB`, hiệu năng đạt `14.7 fps`, `RTT 3.6..11.9 ms`, `journalctl -u ipgs-remote-agent` sạch.

### 4.2. Regression Solution & Đối soát QA Lead (L3)
- **Build & Cô lập:**
  - `dotnet build IPGS.RemoteControl.sln -c Release`: **0 Error(s)**.
  - `dotnet build WinAgent` & `ZcuAgent` `-c Release`: **0 Warning(s), 0 Error(s)** (không thay đổi mã nguồn `WinAgent`/`ZcuAgent`).
- **Regression Tests (với `RC_E2E_TARGETS` trỏ `192.168.21.59` — QA Engineer):**
  - `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build --filter "Status!=KnownDefect"`: **861 Passed, 27 Skipped, 0 Failed** (`852` unit tests + `9` `ArmDrmE2ETests`).
- **Đối soát độc lập của QA Lead (L3):**
  - Rà soát lại 4 file mã nguồn (`LibDrmInterop.cs`, `DrmPixelConverter.cs`, `DrmScreenCapturer.cs`, `ArmDrmAgentTests.cs`): xác nhận đầy đủ bounds checks chống tràn số `int`, sắp xếp plane theo `(Zpos, PlaneId)`, fast path RGB 1-plane được bảo toàn, và toàn bộ tài nguyên `libdrm`/DMA-BUF (`DrmModeFreeObjectProperties`, `DrmModeFreeProperty`, `DrmModeFreeFB2`, `CloseFb2Handles`, `Munmap`, `Close(primeFd)`, `DMA_BUF_IOCTL_SYNC`) đều nằm trong `try/finally`.
  - Chạy lại offline `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build --filter "Status!=KnownDefect"`: **852 Passed, 36 Skipped, 0 Failed** (Total `888`, `36` test E2E thiết bị thật skip do chạy offline). Đối chiếu khớp hoàn toàn với `861 Passed, 27 Skipped, 0 Failed` khi chạy kèm `192.168.21.59`.
  - **Kết luận QA Lead:** **APPROVED — 0 P0/P1 bug.**

### 4.3. Cập nhật Tài liệu & R1/R3 (DevOps Engineer)
- Cập nhật `code-graph/CODE-GRAPH.md` (Version `4.6`, ghi nhận Multi-Plane DRM Compositor `NV12`/`NV21`, `DRM_CLIENT_CAP_ATOMIC`, alpha blending & `TC_DRM_12`..`17`, tổng `888` tests).
- Bổ sung entry **G045** vào `.gemini/shared/GOTCHAS.md` ghi nhận kiến trúc 2 DRM planes (`Plane 74 NV12` + `Plane 59 AR24` `alpha=0`) và `DRM_CLIENT_CAP_ATOMIC` trên Rockchip RV1126B.
- Cập nhật `STEP-03-deploy-e2e-and-regression.md`, `PLAN-MASTER.md` (`status: done`) và xuất `.docx` (`--no-pdf --no-open`) theo R1 cho các file `.md` vừa cập nhật.
