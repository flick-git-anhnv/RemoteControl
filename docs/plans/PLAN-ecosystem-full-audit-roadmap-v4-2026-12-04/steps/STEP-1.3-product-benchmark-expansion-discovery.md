---
step: 1.3
plan: ../PLAN-MASTER.md
agent: product-manager
status: todo
completed_at:
deps: []
---

# STEP 1.3 — Phân tích sản phẩm, đối sánh chuẩn thương mại & xác lập hệ sinh thái mở rộng v4.0

## Input nhận
- `docs/plans/PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04/PLAN-MASTER.md`
- `_workspace/CONTEXT-HINTS.md`
- `code-graph/CODE-GRAPH.md` và bối cảnh các dòng sản phẩm thực địa của KZTEK (iPGS, iLocker, Access Control, Kiosk Rockchip RV1126/RV1126B, Trạm thu phí/Bãi xe phân tán)

## Nhiệm vụ
Đánh giá toàn diện danh mục tính năng hiện có của hệ thống Remote Control dưới góc độ Sản phẩm & Nghiệp vụ vận hành thực tế của KZTEK; đối sánh (benchmark) trực tiếp với các nền tảng điều khiển & quản trị thiết bị hàng đầu (RustDesk, MeshCentral, AnyDesk, TeamViewer Tensor). Xác lập bức tranh **Ưu/Nhược điểm sản phẩm** và đề xuất các nhóm ứng dụng mở rộng cùng các tính năng đột phá giá trị cao mà hệ thống hiện tại chưa có.

## Definition of Done
- [ ] Lập ma trận đối sánh tính năng (Feature Parity & Competitive Matrix) giữa KZTEK Remote Control v3.8 với RustDesk / MeshCentral / AnyDesk trên các nhóm: Remote Desktop, File Transfer, Terminal/Fleet Ops, NAT Traversal, Multi-OS/Embedded Support, Security/Compliance & Licensing.
- [ ] Phân tích sâu nhu cầu đặc thù thực địa của KZTEK: hỗ trợ từ xa các bo mạch nhúng Linux ARM64 (Rockchip RV1126/RV1126B chạy Avalonia DRM/KMS không có X11), máy tính làn xe Windows, giám sát hàng trăm thiết bị qua mạng 4G/CGNAT không IP tĩnh, tích hợp nhúng trình xem trực tiếp trên nền Web CMS (Zero-Install).
- [ ] Định hình rõ đặc tả sản phẩm cho **6 nhóm ứng dụng** (bao gồm nâng cấp `KeyGen License Studio` thương mại hóa và danh mục các ứng dụng/tính năng đột phá mới: Relay Server, Linux ARM64 DRM/Wayland Agent, Windows Agent, Web HTML5 Viewer, Multi-Viewer Co-browsing & Screen Annotation, RBAC Audit Vault, Smart Self-Healing Playbooks).
- [ ] Phân tầng giá trị kinh doanh & mức độ cấp thiết (Must-have / Should-have / Differentiator) để chuyển giao cho `UI/UX Designer` (Bước 2.1) và `Tech Lead` (Bước 2.2).
- [ ] Điền đầy đủ `Đã làm`, `Artifact`, `Handoff Payload` vào file step này.

## Đã làm


## Artifact


## Quyết định quan trọng


## Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")
- do_not_redo:
- watch_out:
- next_inputs:

## Commit
- Hash:
- Đã push:

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
