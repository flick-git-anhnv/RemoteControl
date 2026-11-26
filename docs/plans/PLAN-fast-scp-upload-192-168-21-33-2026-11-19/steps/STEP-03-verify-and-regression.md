---
step: 3
title: Kiểm chứng upload SCP tốc độ cao thực tế trên 192.168.21.33, Full Regression, cập nhật CODE-GRAPH / GOTCHAS / TEST-CATALOG & QA Sign-off
agents: [qa-engineer, qa-lead, devops-engineer]
status: done
---

# STEP 03: Kiểm chứng Thực tế trên `192.168.21.33`, Full Regression, Đồng bộ Tài liệu & QA Sign-Off

## 1. Mục tiêu Step 3

1. Nhận Handoff Payload từ `steps/STEP-02-implement-and-tests.md`.
2. Kiểm chứng E2E thực tế trên `root@192.168.21.33` với gói `ilocker_latest_arm64_1.deb` (`141.97 MiB`):
   - Đo thời gian & tốc độ upload SCP `64 KB` (kỳ vọng nhanh gấp nhiều lần SFTP `4 KB`, 0 treo `sftp-server`, 0 lỗi `10054`).
   - Kiểm tra cài đặt `dpkg -i` thành công, dọn sạch file tạm, `ilocker-fb.service` `active`.
3. Chạy Full Regression (`Status!=KnownDefect`) và build `Release` (`0 Warning(s), 0 Error(s)`).
4. Cập nhật `code-graph/CODE-GRAPH.md`, `.gemini/shared/GOTCHAS.md`, `docs/testing/TEST-CATALOG.md` và xuất `.docx` (Rule R1, R3, R16).
5. QA Lead & DevOps Engineer xác nhận hoàn tất workflow `WF-FEATURE`.

## 2. Checklist Thực thi

- [x] Kiểm thử E2E upload SCP + `InstallAsync` trên `root@192.168.21.33`.
- [x] Chạy `dotnet test --filter "Cluster=C06-ProvisioningInstall"` & `dotnet test --filter "Status!=KnownDefect"`.
- [x] Cập nhật `CODE-GRAPH.md`, `GOTCHAS.md`, `TEST-CATALOG.md` + xuất `.docx`.
- [x] Ghi Handoff Log & cập nhật `PLAN-MASTER.md` (`status: done`).

---

## 3. Bằng chứng Kiểm chứng Thực tế (E2E trên `root@192.168.21.33`)

- **Gói kiểm thử:** `ilocker_latest_arm64_1.deb` (`148,862,548` bytes = `141.97 MiB`).
- **Điều kiện đầu:** Reset `end0` MTU về `1500` (`MTU_BEFORE: mtu 1500`).
- **Kết quả thực thi `RemoteAppInstallService.InstallAsync`:**
  - Tự động clamp `end0` từ `mtu 1500` xuống **`mtu 1400` (`MTU_AFTER: mtu 1400`)** trước khi truyền tải.
  - Truyền tải hoàn toàn qua **SCP (`ScpClient` `64 KB` buffer)**, **không fallback sang SFTP**:
    - `0%` (`14:06:50.320`) → `100%` (`14:07:31.702`): **`41.382 s`** (`42.8 s` toàn pha SCP).
    - Tốc độ duy trì: **`3.43 MB/s`** (`3.32 MB/s` trung bình pha SCP) — **nhanh gấp ~36×** so với mức `~25 phút` (`~0.095 MB/s`) của `4 KB` SFTP trước đây, **`0` bloat `sftp-server`**.
  - Tổng thời gian `InstallAsync` (`upload + dpkg -i + post-install`): **`151.224 s`** (`14:06:44.873` → `14:09:16.108`).
  - Hậu kiểm trên board `192.168.21.33`: `UPLOADS_LEFT: NONE`, `dpkg -l | grep ilocker` → `ii ilocker 0.1.0.20261119040336 arm64`, `ilocker-fb`: `active`.

## 4. Kết quả Build & Regression Suite (Rule R16)

- `dotnet build IPGS.RemoteControl.sln -c Release -v minimal`: **0 Warning(s), 0 Error(s)** (`13.24 s`).
- `dotnet build IPGS.RemoteControl.sln -c Debug -p:BaseOutputPath=bin_verify\`: **0 Error(s)** (`bin\Debug` mặc định đang được khóa bởi tiến trình `IPGS.RemoteControl.CcuUI (32188)`).
- `dotnet test --filter "Cluster=C06-ProvisioningInstall"`: **212/212 Passed, 0 Failed** (`4.06 s`, gồm +3 tests mới `TC_APP_15`..`17`; tổng cụm gồm `3` `KnownDefect` = `215`).
- `dotnet test --filter "Status!=KnownDefect"`: **912 Passed, 0 Failed, 36 Skipped, Total: 948** (`14 s`; tổng toàn assembly `IPGS.RemoteControl.Tests`: `976`).

## 5. Đồng bộ Tài liệu & QA Lead Sign-Off

- Đã đồng bộ:
  - `.gemini/shared/GOTCHAS.md`: bổ sung **`G051`** (chi tiết nghẽn `sftp-server` `4 KB` `93.9%` CPU / `207 MB` RSS và hiệu quả `ScpClient` `64 KB` + `MTU=1400` đạt `3.43 MB/s`).
  - `code-graph/CODE-GRAPH.md`: nâng lên **Version `5.2`** (Rule R3), cập nhật `CreateScp`, `ResolveLinuxUploadDirectory`, `UploadInstallerViaScp`, `ExecuteLinuxUploadWithFallback`, `DefaultScpBufferSize = 65536u`, `DefaultSftpBufferSize = 32768u` và số liệu test `912/948` (`976` tổng).
  - `docs/testing/TEST-CATALOG.md`: bổ sung `TC_APP_15`..`17` (`C06-ProvisioningInstall`: `212` active) và đồng bộ bảng tổng hợp (`948` `Status!=KnownDefect` / `976` assembly).
  - Xuất `.docx` toàn bộ 5 tài liệu qua `scripts/md_to_docx_kztek.py` (Rule R1).
- **QA Lead Sign-Off:** **APPROVED — 0 P0/P1** (tất cả tiêu chí E2E, Build, Regression R16 và Tài liệu đạt 100%).

## 6. Handoff Log

- **Từ:** `qa-engineer`, `qa-lead`, `devops-engineer`
- **Tới:** `END` (Hoàn tất workflow `WF-FEATURE` `PLAN-fast-scp-upload-192-168-21-33-2026-11-19`)
- **Trạng thái:** `APPROVED — 0 P0/P1`, sẵn sàng bàn giao & sử dụng trên `192.168.21.33`.
