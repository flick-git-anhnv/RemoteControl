---
task: kiosk-app-search-filter-and-cleanup
created: 2026-11-13
updated: 2026-11-13
status: done
workflow: WF-FASTTRACK
priority: P2
---

# PLAN MASTER: Sửa Lỗi Dọn Dẹp Watchdog/Autostart Windows & Cải Tiến Tìm Kiếm Lọc Ứng Dụng Kiosk

> Quản lý tiến độ sửa bug logic dọn dẹp Kiosk Windows và cải tiến AutoCompleteBox tìm kiếm ứng dụng trên CCU.

## Mô tả
1. Xử lý triệt để sự cố máy Windows .14: Xóa vĩnh viễn Task `KztekKioskWatchdog` và Registry `KioskApp` qua SSH.
2. Sửa lỗi logic trong `KioskDeployService.cs`: Cho phép xóa Watchdog/Autostart ngay cả khi `AppExec` bị để trống.
3. Cải tiến `KioskDeployWindow`: Đổi `KzComboBox` sang `AutoCompleteBox` (`FilterMode="Contains"`) cho phép gõ tìm kiếm lọc ứng dụng trực tiếp, kèm nút xem toàn bộ danh sách.
4. Bổ sung Unit Test và thẩm định UX-UI.

## Nguồn yêu cầu
- Yêu cầu người dùng: "cho phép nhập nữa để lọc theo tên tìm kiếm (htai chỉ xem cuộn thả xuống được)" và sửa lỗi "CÁCH 1 không dọn dẹp được Watchdog khi bỏ tích".
- Workflow: WF-FASTTRACK

## Phases & Steps

### Phase 1: Dọn Dẹp Máy Đích .14 & Sửa Backend Service `KioskDeployService`
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 1.1 | Dọn dẹp dứt điểm máy .14 qua SSH; sửa bug gating `!string.IsNullOrWhiteSpace(AppExec)` trong `GenerateWindowsDeployScript` | senior-developer | ✅ | `steps/STEP-1.1-cleanup-and-service-fix.md` | 2026-11-13 09:01:00 |

### Phase 2: Cải Tiến Giao Diện `KioskDeployWindow` (AutoCompleteBox)
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 2.1 | Thay thế `KzComboBox` bằng `AutoCompleteBox` (`FilterMode="Contains"`, `MinimumPrefixLength="0"`), thêm nút chevron xổ danh sách | senior-developer | ✅ | `steps/STEP-2.1-ui-autocomplete-box.md` | 2026-11-13 09:14:00 |

### Phase 3: Review Kỹ Thuật, Thẩm Định UX-UI & Kiểm Thử QA
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 3.1 | Tech Lead Review ∥ UX-UI Reflection thẩm định giao diện ∥ QA Engineer kiểm thử unit test & verify | tech-lead | ✅ | `steps/STEP-3.1-review-uxr-qa.md` | 2026-11-13 09:15:00 |

## Artifacts Dự Kiến
- `IPGS.RemoteControl.CcuClient/KioskDeployService.cs`
- `IPGS.RemoteControl.CcuUI/Views/KioskDeployWindow.axaml`
- `IPGS.RemoteControl.CcuUI/Views/KioskDeployWindow.axaml.cs`
- `IPGS.RemoteControl.Tests/WindowsKioskDeployTests.cs`
