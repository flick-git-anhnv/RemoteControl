# [BUG-001] Gãy 2 ca Regression (`C12-Lubuntu`) sau merge `origin/tamth` do thiếu rule `.gitattributes` làm Git Windows (`core.autocrlf=true`) chuyển script đóng gói sang CRLF

- **Ngày ghi nhận:** 2026-12-07 15:05
- **Ngày xác minh & đóng (Re-Verified):** 2026-12-07 15:17
- **Trạng thái:** ✅ **VERIFIED & CLOSED** (Bản vá commit `3fbe13e` của Senior Developer — Tech Lead `APPROVED` & QA Engineer Re-Verified `100% PASS`)
- **Người ghi nhận:** QA Engineer (L5) — Bước 2.1 (`PLAN-merge-tamth-standardize-branches-2026-12-07`)
- **Severity:** High | **Priority:** P1 (Chặn cổng Quality Gate trước khi phân nhánh & push `origin`)
- **Môi trường:** Windows (`core.autocrlf = true`) | `.NET SDK` (`net8.0` / `net9.0`) | Nhánh `main` tại Merge Commit `29ec333` (hợp nhất `origin/tamth` `b96a208`)
- **Cụm kiểm thử bị ảnh hưởng:** `C12-Lubuntu` (`IPGS.RemoteControl.Tests/OsScriptTests.cs`)

---

## 1. Mô tả lỗi & Tác động thực tế

Khi thực thi kiểm thử hồi quy chuẩn (`dotnet test IPGS.RemoteControl.Tests/IPGS.RemoteControl.Tests.csproj --no-build --filter "Status!=KnownDefect"`) ngay sau Merge Commit `29ec333` trên Windows, phát hiện **2/1.206 ca kiểm thử hồi quy bị FAILED** (`1.168 Passed, 2 Failed, 36 Skipped`):

1. `IPGS.RemoteControl.Tests.LubuntuTargetTests.LubuntuKioskScripts_SupportSkipEnvVars_AndVerifyLxqtPanelWithLfOnly` (`OsScriptTests.cs:334`)
2. `IPGS.RemoteControl.Tests.ScriptPackagingTests.BundledScripts_AreIdenticalToSourceScripts` (`OsScriptTests.cs:400`)

**Tác động sản phẩm thực tế (không chỉ là lỗi test):**
- Trên bất kỳ máy Windows nào bật `core.autocrlf=true` (mặc định của Git for Windows) thực hiện `git clone`, `git checkout` hoặc `git merge` nhánh mới, các tệp `lubuntu-kiosk/1-install-software.sh` và `2-configure-system.sh` trong cả `scripts/` lẫn `IPGS.RemoteControl.CcuUI/Resources/scripts/` đều bị chuyển từ `LF` sang `CRLF` trên đĩa.
- Khi build/publish `IPGS.RemoteControl.CcuUI`, bộ script đóng gói kèm theo ứng dụng sẽ mang ký tự `\r` (`CRLF`), gây lỗi `$'\r': command not found` nếu kỹ thuật viên chạy bộ cài Lubuntu Kiosk trực tiếp trên máy Linux đích, đồng thời làm lệch byte giữa thư mục nguồn `scripts/` và thư mục đóng gói `CcuUI/Resources/scripts/`.

---

## 2. Các bước tái hiện (Steps to Reproduce)

1. Trên máy Windows có `git config --get core.autocrlf` = `true`, đứng tại nhánh `main` sau khi merge `origin/tamth` (`29ec333`).
2. Chạy `dotnet build IPGS.RemoteControl.sln --no-incremental` → Build PASS (`0 Error(s)`).
3. Chạy `dotnet test IPGS.RemoteControl.Tests/IPGS.RemoteControl.Tests.csproj --no-build --filter "Status!=KnownDefect"`.
4. Kiểm tra trạng thái EOL thực tế bằng `git ls-files --eol scripts/ IPGS.RemoteControl.CcuUI/Resources/scripts/` và đối chiếu mã băm blob bằng `git ls-tree -r HEAD -- scripts IPGS.RemoteControl.CcuUI/Resources/scripts`.

---

## 3. Bằng chứng thực nghiệm (Empirical Evidence)

### 3.1. Output lỗi từ xUnit (`TestResults/qa-step21-regression.trx`)

```text
Failed IPGS.RemoteControl.Tests.LubuntuTargetTests.LubuntuKioskScripts_SupportSkipEnvVars_AndVerifyLxqtPanelWithLfOnly [7 ms]
Error Message:
  1-install-software.sh chứa CRLF
Stack Trace:
  at IPGS.RemoteControl.Tests.LubuntuTargetTests.LubuntuKioskScripts_SupportSkipEnvVars_AndVerifyLxqtPanelWithLfOnly() in E:\KZTEK\Code_Git\6.RemoteControlTool\IPGS.RemoteControl.Tests\OsScriptTests.cs:line 334

Failed IPGS.RemoteControl.Tests.ScriptPackagingTests.BundledScripts_AreIdenticalToSourceScripts [517 ms]
Error Message:
  khác nội dung: linux-deb\build-deb.sh
  khác nội dung: linux-kiosk\1-install-software.sh
  khác nội dung: linux-kiosk\2-configure-system.sh
  khác nội dung: linux-kiosk\Kiosk-Setup.desktop
  khác nội dung: windows-tools\KioskDeployTool.ps1
Stack Trace:
  at IPGS.RemoteControl.Tests.ScriptPackagingTests.BundledScripts_AreIdenticalToSourceScripts() in E:\KZTEK\Code_Git\6.RemoteControlTool\IPGS.RemoteControl.Tests\OsScriptTests.cs:line 400

Failed! - Failed: 2, Passed: 1168, Skipped: 36, Total: 1206, Duration: 13 s
```

### 3.2. Phân tích Root Cause từ `git ls-tree` và `git ls-files --eol`

Đối chiếu `git ls-tree -r HEAD` xác nhận **100% các cặp tệp trong Git object database (`i/lf`) có mã băm SHA-1 trùng khớp tuyệt đối**, nhưng `.gitattributes` hiện chỉ có đúng 1 dòng:

```gitattributes
scripts/linux-kiosk/*.sh text eol=lf
```

Do thiếu quy tắc `.gitattributes` đồng bộ cho `scripts/lubuntu-kiosk/*.sh` và toàn bộ cây đối xứng `IPGS.RemoteControl.CcuUI/Resources/scripts/**`, Git trên Windows (`core.autocrlf=true`) đã ghi lệch EOL trên working tree (`w/lf` vs `w/crlf`):

| Tệp tương đối | Blob SHA-1 trong `HEAD` (cả 2 nơi) | `scripts/` (`Scripts.Root`) | `CcuUI/Resources/scripts/` (`Scripts.Bundled`) | Nguyên nhân lệch |
|---|---|---|---|---|
| `lubuntu-kiosk/1-install-software.sh` | `879c409b93...` | `i/lf w/crlf` (`attr/` trống) | `i/lf w/crlf` (`attr/` trống) | Checkout mới từ `tamth` dưới `autocrlf=true` → dính `CRLF` |
| `lubuntu-kiosk/2-configure-system.sh` | `d7673ba350...` | `i/lf w/crlf` (`attr/` trống) | `i/lf w/crlf` (`attr/` trống) | Checkout mới từ `tamth` dưới `autocrlf=true` → dính `CRLF` |
| `linux-kiosk/1-install-software.sh` | `3331665af0...` | `i/lf w/lf` (`attr/text eol=lf`) | `i/lf w/crlf` (`attr/` trống) | `.gitattributes` chỉ áp cho `scripts/linux-kiosk/*.sh`, bỏ sót `Resources/` |
| `linux-kiosk/2-configure-system.sh` | `f2168eb2a1...` | `i/lf w/lf` (`attr/text eol=lf`) | `i/lf w/crlf` (`attr/` trống) | `.gitattributes` chỉ áp cho `scripts/linux-kiosk/*.sh`, bỏ sót `Resources/` |
| `linux-deb/build-deb.sh` | `85c285a3d4...` | `i/lf w/lf` (`attr/` trống) | `i/lf w/crlf` (`attr/` trống) | Bản `scripts/` có sẵn trên đĩa trước merge (`w/lf`), bản `Resources/` mới checkout (`w/crlf`) |
| `linux-kiosk/Kiosk-Setup.desktop` | `5ffbf8c491...` | `i/lf w/lf` (`attr/` trống) | `i/lf w/crlf` (`attr/` trống) | Bản `scripts/` có sẵn trên đĩa trước merge (`w/lf`), bản `Resources/` mới checkout (`w/crlf`) |
| `windows-tools/KioskDeployTool.ps1` | `2a96d5348b...` | `i/lf w/lf` (`attr/` trống) | `i/lf w/crlf` (`attr/` trống) | Bản `scripts/` có sẵn trên đĩa trước merge (`w/lf`), bản `Resources/` mới checkout (`w/crlf`) |

---

## 4. Kết quả mong đợi & Đề xuất hướng khắc phục

- **Kết quả mong đợi:**
  - `dotnet test IPGS.RemoteControl.Tests/IPGS.RemoteControl.Tests.csproj --no-build --filter "Status!=KnownDefect"` đạt **`0 Failed`** (`1.170 Passed, 36 Skipped / 1.206 Total`, hoặc cao hơn nếu đồng thời xử lý dứt điểm `D-LNX-01`) trên mọi máy Windows `core.autocrlf=true` sau khi checkout sạch từ Git.
- **Hướng khắc phục đề xuất cho Senior Developer:**
  1. Bổ sung quy tắc EOL tường minh trong `.gitattributes` áp dụng đồng nhất cho cả `scripts/**` và `IPGS.RemoteControl.CcuUI/Resources/scripts/**` (ví dụ `*.sh text eol=lf`, `*.desktop text eol=lf`, `*.ps1 text eol=crlf`, `*.bat text eol=crlf`, `*.cmd text eol=crlf`, `*.py text eol=lf`) để bất kỳ OS / cấu hình `core.autocrlf` nào checkout ra cũng giữ đúng định dạng chuẩn và khớp byte-for-byte giữa 2 thư mục.
  2. Làm mới working tree theo `.gitattributes` mới (ví dụ xóa cache/checkout lại các file script bị lệch EOL trên working tree) và kiểm tra đồng thời các test trong `ScriptPackagingTests`:
     - `BundledScripts_AreIdenticalToSourceScripts`
     - `PowerShellScriptsWithVietnamese_HaveUtf8Bom_ForWindowsPowerShell51`
     - `BatchFiles_ArePureAscii_WithCrlf`
     - `LubuntuKioskScripts_SupportSkipEnvVars_AndVerifyLxqtPanelWithLfOnly`
     - Lưu ý: Nếu áp dụng `*.sh text eol=lf` toàn repo làm toàn bộ 13 case của `ShellScript_UsesLfLineEndings_AndNoBom` (`D-LNX-01`, đang gắn `[Trait("Status", "KnownDefect")]`) chuyển sang PASS 100%, cần đối chiếu quy ước tại `docs/testing/TEST-CATALOG.md` §1 & §3 để gỡ nhãn `KnownDefect` (nâng lên test hồi quy chính thức) hoặc cập nhật đồng bộ catalog.

---

## 5. Kết quả Khắc phục & Tái Xác Minh Độc Lập (QA Re-Verification — `VERIFIED & CLOSED`)

- **Bản vá (`3fbe13e` — Senior Developer, được Tech Lead Two-Eyes `APPROVED`):**
  - Chuẩn hóa `.gitattributes` đối xứng toàn cục (`*.sh`, `*.desktop`, `*.service`, `*.py` ép `text eol=lf`; `*.ps1`, `*.bat`, `*.cmd`, `*.ini`, `*.xml` ép `text eol=crlf`), đồng bộ working tree, gỡ nhãn `[Trait("Status", "KnownDefect")]` cho `ShellScript_UsesLfLineEndings_AndNoBom` (đóng dứt điểm `D-LNX-01`), cập nhật `TEST-CATALOG.md`, `CODE-GRAPH.md` và bổ sung Gotcha `G055`.
- **Bằng chứng Re-Verification thực nghiệm của QA Engineer (`2026-12-07 15:16`):**
  - `dotnet build IPGS.RemoteControl.sln --no-incremental`: **PASS (`0 Error(s)`, `7 Warning(s)` baseline, `23.62 s`)**.
  - `dotnet build IPGS.RemoteControl.sln -c Release --no-incremental`: **PASS (`0 Error(s)`, `7 Warning(s)` baseline, `20.80 s`)**.
  - `dotnet test IPGS.RemoteControl.Tests/IPGS.RemoteControl.Tests.csproj --no-build --filter "Status!=KnownDefect"`: **PASS 100% — `Total: 1.219 | Passed: 1.183 | Failed: 0 | Skipped: 36` (`12 s`, `TestResults/qa-step21-reverify-regression.trx`)** — cả 2 ca lỗi `BUG-001` và toàn bộ 13 ca `D-LNX-01` mới nâng lên hồi quy đều PASS tuyệt đối.
  - `dotnet test IPGS.RemoteControl.Tests/IPGS.RemoteControl.Tests.csproj --no-build --filter "Status=KnownDefect"`: **`Total: 15 | Failed: 15 | Passed: 0 | Skipped: 0` (`10 s`)** — khớp chính xác 15 defect mở còn lại trong `TEST-CATALOG.md`.
- **Kết luận:** **✅ VERIFIED & CLOSED** — Gỡ bỏ chốt chặn VETO Bước 2.1, cấp chứng nhận `QA QUALITY GATE: PASSED`.
