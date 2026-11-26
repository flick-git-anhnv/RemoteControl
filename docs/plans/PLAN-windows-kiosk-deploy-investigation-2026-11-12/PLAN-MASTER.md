---
task: windows-kiosk-deploy-investigation
created: 2026-11-12
updated: 2026-11-12
status: done
workflow: WF-FEATURE
priority: P1
---

# PLAN MASTER: Thử nghiệm Policy Kiosk trên Windows 10 Home Thật & Khảo sát Bộ Cấu hình Deploy Config

> File này CHỈ chứa tổng quan + trạng thái. Chi tiết từng bước (mô tả đầy đủ, Handoff Log, artifact chi tiết) nằm ở `steps/STEP-[N.M]-[tên].md` tương ứng.

## Mô tả
Thực hiện kết nối từ xa vào máy Windows 10 Home thật (`192.168.21.14`), chạy kiểm thử thực nghiệm 4 chính sách Registry (NoDesktop, DisableTaskMgr, DisableLockWorkstation, AllowEdgeSwipe) kèm hoàn tác, chụp ảnh/ghi log bằng chứng thực tế, và khảo sát toàn diện các cấu hình Kiosk khả thi trên Windows 10 Home để thiết kế tính năng Deploy Kiosk Windows cho CCU.

## Nguồn yêu cầu
- Yêu cầu gốc: User yêu cầu chạy thử 4 lệnh policy trên máy Windows 10 Home thật qua tài khoản kztek admin kèm hoàn tác, kiểm tra policy có tác dụng không, và khảo sát các cấu hình có thể làm thêm cho phần Deploy Config.
- Workflow: WF-FEATURE — Technical Investigation & Policy Feasibility Test
- Agent chain: TECH LEAD → SENIOR DEVELOPER → QA ENGINEER → TECH LEAD

## Phases & Steps

### Phase 1: Thử nghiệm Thực nghiệm 4 Chính Sách Registry trên Windows 10 Home
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 1.1 | Kết nối SSH/Agent tới máy Win10 Home (192.168.21.14), chạy thử 4 lệnh (NoDesktop, DisableTaskMgr, DisableLockWorkstation, AllowEdgeSwipe), kiểm tra kết quả & hoàn tác sạch | senior-developer | ✅ | `steps/STEP-1.1-test-4-policies-real-hardware.md` | 2026-11-12 09:14 |

### Phase 2: Khảo sát & Đánh giá Toàn Diện Các Cấu hình Kiosk Khả Thi trên Windows Home
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 2.1 | Rà soát & kiểm chứng các policy/config bổ sung (Custom Shell, NoWinKeys, Auto-hide Taskbar, Powercfg, Firewall, Autologin, Update block...) tương ứng với bảng Deploy Linux | tech-lead | ✅ | `steps/STEP-2.1-survey-additional-kiosk-configs.md` | 2026-11-12 09:16 |

### Phase 3: Tổng hợp Báo cáo Thực nghiệm & Đề xuất Thiết kế UI/Script Deploy Windows
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 3.1 | QA kiểm chứng kết quả thực tế, Tech Lead tổng kết kiến trúc & đề xuất tích hợp UI Deploy Kiosk Setup | qa-engineer | ✅ | `steps/STEP-3.1-qa-verification-and-summary.md` | 2026-11-12 09:18 |

## Artifacts dự kiến (tổng)
- [x] `docs/plans/PLAN-windows-kiosk-deploy-investigation-2026-11-12/steps/STEP-1.1-test-4-policies-real-hardware.md`
- [x] `docs/plans/PLAN-windows-kiosk-deploy-investigation-2026-11-12/steps/STEP-2.1-survey-additional-kiosk-configs.md`
- [x] `docs/plans/PLAN-windows-kiosk-deploy-investigation-2026-11-12/steps/STEP-3.1-qa-verification-and-summary.md`
- [x] `scratch/test_policies_runner.py`
- [x] Ảnh chụp màn hình bằng chứng thực nghiệm (`scratch/evidence_*.jpg`, `scratch/test1_*.jpg`)

## Blockers
Không có. Đã xác nhận máy thật `192.168.21.14` chạy Windows 10 Home Build 19045, OpenSSH Server và WinAgent 17600 hoạt động tốt.

## Lịch sử cập nhật
| Ngày | Cập nhật | Agent |
|------|----------|-------|
| 2026-11-12 | Khởi tạo Plan Master & bắt đầu Phase 1 thử nghiệm trên máy thật | task-planner |
| 2026-11-12 | Hoàn thành Phase 1 (Senior Dev thử nghiệm máy thật), Phase 2 (Tech Lead khảo sát kiosk config), Phase 3 (QA xác minh độc lập & hoàn tác sạch sẽ) | senior-developer, tech-lead, qa-engineer |
