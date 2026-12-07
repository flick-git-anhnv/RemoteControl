---
step: 3
title: Kiểm thử thực tế Cài đặt / Gỡ cài đặt trên 192.168.21.33, Full Regression, cập nhật CODE-GRAPH / GOTCHAS / TEST-CATALOG & QA Sign-off
agents: [qa-engineer, qa-lead, devops-engineer]
status: done
started: 2026-11-19 12:23
completed: 2026-11-19
---

# STEP 03: Kiểm thử thực tế Cài đặt / Gỡ cài đặt trên `192.168.21.33`, Full Regression (`Status!=KnownDefect`), cập nhật `CODE-GRAPH` / `GOTCHAS` / `TEST-CATALOG` & QA Sign-off

## 1. Mục tiêu Step 3

1. Nhận Handoff Payload từ `steps/STEP-02-implement-and-tests.md`.
2. Kiểm chứng thực tế trên board `root@192.168.21.33` qua cầu Wi-Fi↔Ethernet:
   - Kiểm tra clamp MTU `end0` (`1400`) & upload SFTP file lớn qua `RemoteAppInstallService` không còn lỗi `10054 WSAECONNRESET`.
   - Kiểm tra cài đặt & gỡ cài đặt package trên `192.168.21.33` không còn lỗi `10060 WSAETIMEDOUT`, dọn sạch file tạm và tiến trình `sftp-server` treo cũ.
3. Chạy Full Regression (`Status!=KnownDefect`) và build `Release` (`0 Warning(s), 0 Error(s)`).
4. Cập nhật `code-graph/CODE-GRAPH.md`, `.gemini/shared/GOTCHAS.md`, `docs/testing/TEST-CATALOG.md` và xuất `.docx` (Rule R1, R3, R16).
5. QA Lead & DevOps Engineer xác nhận hoàn tất workflow `WF-BUGFIX`.

## 2. Checklist Thực thi

- [x] Kiểm thử thực tế SFTP upload & Install/Uninstall trên `root@192.168.21.33`.
- [x] Chạy `dotnet test --filter "Cluster=C06-ProvisioningInstall"` & `dotnet test --filter "Status!=KnownDefect"`.
- [x] Cập nhật `CODE-GRAPH.md`, `GOTCHAS.md`, `TEST-CATALOG.md` + xuất `.docx`.
- [x] Ghi Handoff Log & cập nhật `PLAN-MASTER.md` (`status: done`).

---

## 3. Kết quả Kiểm thử Thực tế E2E trên `root@192.168.21.33` & Regression (Step 3a — QA Engineer L5)

### 3.1. Môi trường & Dọn dẹp trước kiểm thử (`root@192.168.21.33`)
- **Thiết bị đích:** `root@192.168.21.33` (Rockchip RV1126B-P EVB V14, Debian GNU/Linux 13 `trixie`, `OpenSSH_10.0p2`, kết nối từ máy Windows Wi-Fi qua cầu Wi-Fi↔Ethernet có PMTUD Black Hole `> 1466` B).
- **Pre-Test Cleanup:**
  - Kill 2 tiến trình `sftp-server` mồ côi (`PID 2090, 2327`) từ phiên lỗi `10054` trước đó đang giữ `/root/ilocker_latest_arm64_1.deb (deleted)`.
  - Đặt lại MTU của `end0` về `1500` (`MTU_BEFORE=1500`) để kiểm chứng cơ chế tự động hạ nóng MTU (`TryClampLinuxMtuForLargeTransfer`) từ đầu.

### 3.2. Kết quả Kiểm thử E2E Trực tiếp qua `RemoteAppInstallService` với gói thật `C:\Users\tam01\Downloads\ilocker_latest_arm64_1.deb` (`148,862,548` bytes = `141.97 MB`)

| Bước E2E | Thao tác thực tế | Kết quả đo & Bằng chứng trên `192.168.21.33` | Trạng thái |
|---|---|---|---|
| **Step A** | `InstallAsync` (`ilocker_latest_arm64_1.deb`, `148,862,548` bytes = `141.97 MB`) | - Tự động hạ nóng `end0` MTU từ `1500` xuống `1400` (`MTU_AFTER=1400`) trên phiên `ssh` điều khiển trước khi mở SFTP.<br>- Upload SFTP `141.97 MB` (`0%` → `100%`) thành công với **0 lỗi `10054 WSAECONNRESET`**.<br>- Giải nén & cấu hình `ilocker (0.1.0.20261119040336)`, xoá sạch file tạm `/root/ilocker_latest_arm64_1.deb` (`UPLOADS_LEFT=NONE`), khởi động `ilocker-fb.service` (`SVC_ACTIVE=active`) và ghi log `=== HOÀN THÀNH CÀI ĐẶT ỨNG DỤNG ===`. | ✅ **PASS** |
| **Step B1** | `ListInstalledAppsAsync` (sau khi cài) | Trả về `3 [ilocker, python3.13, vim-common]`, `Contains 'ilocker' = True`. | ✅ **PASS** |
| **Step B2** | `UninstallAsync("ilocker")` | - Dừng `ilocker-fb.service` + `sync` trước khi chạy `dpkg -P ilocker`.<br>- Hoàn tất `dpkg -P ilocker` và lệnh gộp dọn `.desktop`/`/opt/ilocker` trong **`34.22 s`** với **0 lỗi `10060 WSAETIMEDOUT`** và **0 reboot board** (`uptime` liên tục tại `1:05`), ghi log `=== HOÀN THÀNH GỠ CÀI ĐẶT ===`.<br>- Xác nhận trên board: `dpkg-query: no packages found matching ilocker`. | ✅ **PASS** |
| **Step B3** | `ListInstalledAppsAsync` (sau khi gỡ) | Trả về `2 [python3.13, vim-common]`, `Contains 'ilocker' = False`. | ✅ **PASS** |
| **Step C** | Re-`InstallAsync` (`141.97 MB`) + `LaunchAsync("ilocker")` (khôi phục trạng thái sẵn sàng cho User) | Cài đặt lại `ilocker_latest_arm64_1.deb` (`141.97 MB`) và restart `ilocker-fb.service` thành công (`SVC_ACTIVE=active`, `DPKG=ii ilocker 0.1.0.20261119040336 arm64`, `UPLOADS_LEFT=NONE`, `PS_SFTP=NONE`, `uptime 1:33` liên tục). | ✅ **PASS** |

### 3.3. Kết quả Build Release & Regression Suite (Rule R16 — Chạy sau chỉnh sửa `.cs` cuối cùng)
- **`dotnet build IPGS.RemoteControl.sln -c Release -v minimal`:** **0 Warning(s), 0 Error(s)**.
- **`Cluster=C06-ProvisioningInstall`:** **209/209 Passed, 0 Failed** (`3.74 s`, gồm +8 test mới: `CreateSftp_ConfiguresPmtudSafeBufferSize_OperationTimeout_AndKeepAlive` + `TC_APP_08`..`TC_APP_14`).
- **Full Regression (`Status!=KnownDefect`):** **909 Passed, 0 Failed, 36 Skipped, Total: 945** (`13 s`).

---

## 4. Đồng bộ Tài liệu, Gotcha G050, Code-Graph v5.1, Test-Catalog & QA Lead Sign-Off (Step 3b — QA Lead L3 + DevOps Engineer L5)

1. **Cập nhật `.gemini/shared/GOTCHAS.md` (`G050`):**
   - Ghi nhận đầy đủ 2 nguyên nhân gốc rễ và cách khắc phục đã kiểm chứng trên `root@192.168.21.33` (upload SFTP `141 MB` đứt kết nối `10054` ở `0 bytes` do `end0 mtu 1500` quảng bá `TCP MSS = 1460` đụng PMTUD Black Hole `> 1466` B; và `UninstallAsync` `dpkg -P ilocker` xoá `/opt/ilocker` khi `ilocker-fb.service` đang mở camera/MPP/NPU gây hard-reset board đúng lúc chạy 5 lệnh `find` tuần tự không timeout dẫn đến lỗi `10060`).
2. **Cập nhật `code-graph/CODE-GRAPH.md` (Version `5.1`, Rule R3):**
   - Cập nhật lịch sử phiên bản `5.1`, mô tả chi tiết các hàm mới trong `SshClientFactory.cs`, `RemoteAppInstallService.cs`, `RemoteAppInstallWindow.axaml.cs`, và số liệu test mới (`C06-ProvisioningInstall`: `209` active + `3` KnownDefect = `212`; `Status!=KnownDefect`: `909` Passed / `36` Skipped / `945` Total; tổng assembly `973`).
3. **Cập nhật `docs/testing/TEST-CATALOG.md` (Rule R16):**
   - Bổ sung `CreateSftp_ConfiguresPmtudSafeBufferSize_OperationTimeout_AndKeepAlive` vào `SshClientFactoryTests` (`11` hàm / `27` case) và `TC_APP_01`..`TC_APP_14` vào `RemoteAppManagementTests` (`21` hàm / `66` case), nâng cụm `C06-ProvisioningInstall` lên **`209` case `Status!=KnownDefect`** và tổng regression lên **`945` case (`909` đạt, `0` trượt, `36` bỏ qua; tổng assembly `973`)**.
4. **Xuất bản `.docx` đồng bộ theo Rule R1:**
   - Chạy `python scripts/md_to_docx_kztek.py docs/plans/PLAN-fix-remote-app-install-drop-2026-11-19/PLAN-MASTER.md docs/plans/PLAN-fix-remote-app-install-drop-2026-11-19/steps/STEP-03-verify-and-regression.md code-graph/CODE-GRAPH.md .gemini/shared/GOTCHAS.md docs/testing/TEST-CATALOG.md --no-pdf --no-open` (`5 thành công, 0 thất bại`).
5. **QA Lead Sign-Off:**
   - **Quyết định của QA Lead (L3):** **APPROVED — 0 P0/P1** (Sẵn sàng bàn giao bản sửa hoàn chỉnh và thiết bị `192.168.21.33` đang chạy `ilocker-fb.service` `active`).

---

## 5. Handoff Log (Kết thúc Workflow `WF-BUGFIX`)

```yaml
handoff:
  from_step: 3
  to_step: END
  status: COMPLETED
  qa_lead_signoff: "APPROVED — 0 P0/P1"
  live_device_verified: "root@192.168.21.33 (Rockchip RV1126B-P EVB V14, Debian 13, OpenSSH_10.0p2)"
  live_e2e_summary:
    package: "C:\\Users\\tam01\\Downloads\\ilocker_latest_arm64_1.deb (148,862,548 bytes = 141.97 MB)"
    step_a_install: "PASS — end0 MTU auto-clamped 1500 -> 1400, 141.97 MB uploaded 0%->100% with 0 Winsock 10054, ilocker (0.1.0.20261119040336) configured, ilocker-fb.service active, UPLOADS_LEFT=NONE"
    step_b1_list: "PASS — 3 [ilocker, python3.13, vim-common] (Contains 'ilocker' = True)"
    step_b2_uninstall: "PASS — pre-stopped ilocker-fb.service + sync, dpkg -P ilocker + post-purge cleanup completed in 34.22 s with 0 Winsock 10060 and 0 board reboot (continuous uptime 1:05)"
    step_b3_list: "PASS — 2 [python3.13, vim-common] (Contains 'ilocker' = False)"
    step_c_reinstall_launch: "PASS — re-installed 141.97 MB + LaunchAsync('ilocker'), SVC_ACTIVE=active, DPKG=ii ilocker 0.1.0.20261119040336 arm64, UPLOADS_LEFT=NONE, PS_SFTP=NONE, continuous uptime 1:33"
  build_and_regression:
    release_build: "0 Warning(s), 0 Error(s)"
    cluster_c06: "209/209 Passed, 0 Failed (3.74 s)"
    full_regression: "909 Passed, 0 Failed, 36 Skipped, Total: 945 (13 s)"
  synced_docs_and_docx:
    - "docs/plans/PLAN-fix-remote-app-install-drop-2026-11-19/PLAN-MASTER.md (.docx)"
    - "docs/plans/PLAN-fix-remote-app-install-drop-2026-11-19/steps/STEP-03-verify-and-regression.md (.docx)"
    - "code-graph/CODE-GRAPH.md (v5.1, .docx)"
    - ".gemini/shared/GOTCHAS.md (G050, .docx)"
    - "docs/testing/TEST-CATALOG.md (.docx)"
```
