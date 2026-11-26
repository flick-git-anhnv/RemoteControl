---
task: fix-windows-system-key-interception
created: 2026-11-18
updated: 2026-11-18
status: done
workflow: WF-BUGFIX
priority: P2
---

# PLAN MASTER: Khắc Phục Lỗi Bắt Phím Windows (Win Key) & Tổ Hợp Phím Win+R Khi Điều Khiển Từ Xa

> Quản lý tiến độ điều tra nguyên nhân gốc và kế hoạch khắc phục lỗi bàn phím hệ thống (Windows Key & Win+R, Win+...) trên CCU.

## 1. Mô tả sự cố
1. **Sự cố 1 (Nút Win mở cả 2 máy):** Khi đang điều khiển remote máy ZCU (hoặc Windows), bấm phím `Windows` thì Start Menu / Activities mở đồng thời trên cả máy quản trị CCU (máy cục bộ) lẫn máy đích (ZCU).
2. **Sự cố 2 (Tổ hợp Win+R không hoạt động):** Khi bấm tổ hợp `Windows + R` (hoặc các phím tắt Windows khác như `Win+E`, `Win+D`...), lệnh không có tác dụng trên máy đích, hoặc bị Windows cục bộ nuốt mất.

## 2. Nguồn yêu cầu
- Yêu cầu người dùng: "lại bị lỗi liên quan tới bấm windows trên máy zcu khi điều khiển: nó vẫn mở ở cả 2 máy ccu lẫn zcu... và khi ấn windows + R thì không được... kiểm tra kĩ xem lỗi do đâu"
- Workflow: WF-BUGFIX
- Mức độ ưu tiên: P2

## 3. Phases & Steps

### Phase 1: Điều Tra & Xác Định Nguyên Nhân Gốc (Root Cause Analysis)
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 1.1 | Điều tra chi tiết cơ chế LL Keyboard Hook, Focus Management trong `RemoteScreenControl` và Windows Shell Hotkey Dispatch | senior-developer | ✅ | `steps/STEP-1.1-root-cause-analysis.md` | 2026-11-18 10:35:00 |

### Phase 2: Đề Xuất Giải Pháp Kỹ Thuật & Xin Ý Kiến User
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 2.1 | Báo cáo chi tiết kết quả kiểm tra cho User, nêu rõ 2 nguyên nhân gốc và các điểm cần làm rõ trước khi sửa code | senior-developer | ✅ | `steps/STEP-2.1-solution-proposal.md` | 2026-11-18 10:39:00 |

### Phase 3: Thực Hiện Sửa Lỗi & Thẩm Định (Sau khi User xác nhận)
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 3.1 | Cải tiến `WindowsSystemKeyHook` (bắt tổ hợp `Win + <Key>`, nạp module handle chuẩn) & sửa điều kiện `IsCapturing` trong `RemoteScreenControl` | senior-developer | ✅ | `steps/STEP-3.1-fix-hook-and-focus.md` | 2026-11-18 10:40:00 |
| 3.2 | Tech Lead Review ∥ UX-UI Reflection ∥ QA Engineer kiểm thử unit test & verify | tech-lead | ✅ | `steps/STEP-3.2-review-and-verify.md` | 2026-11-18 10:41:00 |

## 4. Artifacts Dự Kiến
- `IPGS.RemoteControl.CcuUI/Input/WindowsSystemKeyHook.cs`
- `IPGS.RemoteControl.CcuUI/Views/RemoteScreenControl.axaml.cs`
- `IPGS.RemoteControl.CcuUI/Views/RemoteScreenWindow.axaml.cs`
- `IPGS.RemoteControl.Tests/RemoteScreenInteractionTests.cs`
