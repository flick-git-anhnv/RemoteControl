---
task: windows-kiosk-deploy-implementation
created: 2026-11-12
updated: 2026-11-12
status: done
workflow: WF-FEATURE
priority: P1
---

# PLAN MASTER: Triển khai Tính năng Deploy Kiosk Setup Đa Nền Tảng Cho Windows trên CCU

> File này CHỈ chứa tổng quan + trạng thái. Chi tiết từng bước (mô tả đầy đủ, Handoff Log, artifact chi tiết) nằm ở `steps/STEP-[N.M]-[tên].md` tương ứng.

## Mô tả
Sau khi đã hoàn thành thử nghiệm thực tế 100% trên phần cứng máy Windows 10 Home (`192.168.21.14`), tiến hành mở khóa nút Deploy cho Windows trong `KioskDeployWindow`, xây dựng kịch bản PowerShell cấu hình Kiosk tự động trong `KioskDeployService`, nạp danh sách app từ xa cho Windows và bổ sung Unit Tests.

## Nguồn yêu cầu
- Yêu cầu gốc: Mở khóa nút Deploy cho Windows và thêm đúng những mục cấu hình đã chạy được vào chức năng Deploy Kiosk Setup trên CCU.
- Workflow: WF-FEATURE
- Agent chain: TECH LEAD → SENIOR DEVELOPER → TECH LEAD (Review) → QA ENGINEER

## Phases & Steps

### Phase 1: Mở rộng Backend Service `KioskDeployService` & `KioskDeployOptions`
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 1.1 | Mở rộng `KioskDeployOptions`, xây dựng bộ sinh script & luồng deploy PowerShell (`DeployWindowsAsync`), hỗ trợ quét ứng dụng Kiosk Windows (`LoadWindowsKioskAppsAsync`) | senior-developer | ✅ | `steps/STEP-1.1-windows-kiosk-deploy-service.md` | 2026-11-12 10:15 |

### Phase 2: Mở khóa Giao diện `KioskDeployWindow` & Thích ứng Đa Nền Tảng
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 2.1 | Thêm lựa chọn Windows 10/11 vào `PART_CmbOsFamily`, mở khóa nút Deploy, điều chỉnh nhãn Checkbox/Tooltip phù hợp khi phát hiện máy Windows | senior-developer | ✅ | `steps/STEP-2.1-ui-windows-kiosk-adaptation.md` | 2026-11-12 10:25 |

### Phase 3: Kiểm thử Tự động, Thử nghiệm Thực tế trên Máy Thật & Review
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 3.1 | Bổ sung Unit Tests trong `IPGS.RemoteControl.Tests`, chạy thử nghiệm thực tế từ CCU tới máy `192.168.21.14`, Tech Lead review & nghiệm thu | qa-engineer | ✅ | `steps/STEP-3.1-tests-real-verify-and-review.md` | 2026-11-12 10:35 |

## Artifacts Đã Tạo / Cập Nhật
- [x] `IPGS.RemoteControl.CcuClient/KioskDeployService.cs`
- [x] `IPGS.RemoteControl.CcuUI/Views/KioskDeployWindow.axaml`
- [x] `IPGS.RemoteControl.CcuUI/Views/KioskDeployWindow.axaml.cs`
- [x] `IPGS.RemoteControl.Tests/WindowsKioskDeployTests.cs`
- [x] `docs/plans/PLAN-windows-kiosk-deploy-implementation-2026-11-12/steps/STEP-1.1-windows-kiosk-deploy-service.md`
- [x] `docs/plans/PLAN-windows-kiosk-deploy-implementation-2026-11-12/steps/STEP-2.1-ui-windows-kiosk-adaptation.md`
- [x] `docs/plans/PLAN-windows-kiosk-deploy-implementation-2026-11-12/steps/STEP-3.1-tests-real-verify-and-review.md`

## Kết Luận
Toàn bộ tính năng đã hoàn thiện, 307/307 unit test đạt 100%, máy đích Windows 10 Home thử nghiệm sạch sẽ.
