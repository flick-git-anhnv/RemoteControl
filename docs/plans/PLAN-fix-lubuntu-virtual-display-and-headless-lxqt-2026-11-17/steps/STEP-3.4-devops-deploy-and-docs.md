---
step: 3.4
plan: ../PLAN-MASTER.md
agent: devops-engineer
status: done
completed_at: 2026-11-17 14:31
deps: ["3.3"]
---

# STEP 3.4 — DevOps Build/Publish & Cập nhật CODE-GRAPH / GOTCHAS

## Input nhận
- `do_not_redo`: QA Lead đã đối soát và ký Sign-off P1 (`P0=0`, `P1=0`, `370/370 PASS`, ảnh & log máy thật `192.168.21.16` đạt chuẩn). Không cần chạy lại Bước 3.2/3.3.
- `watch_out`: Lưu ý `git` CLI không có sẵn trên host; khi build/publish `IPGS.RemoteControl.CcuUI` dùng `-c Release` (giữ nguyên tiến trình `CcuUI` PID 19912 đang mở của user). Đảm bảo `Resources/zcu-agent/linux-x64` đồng bộ sạch G024 (không có `libhost*.so`/`libclr*.so`) và bổ sung entry vào `.gemini/shared/GOTCHAS.md` + cập nhật `code-graph/CODE-GRAPH.md`.
- `next_inputs`: Toàn bộ thay đổi Phase 2 đã được QA Lead sign-off tại `steps/STEP-3.3-qa-lead-signoff.md` và artifact publish tại `IPGS.RemoteControl.CcuUI/Resources/zcu-agent/linux-x64` cho Bước 3.4 (`devops-engineer`).

## Nhiệm vụ
- Đảm bảo bản build `IPGS.RemoteControl.CcuUI` + `Resources/zcu-agent/linux-x64` đồng bộ với code mới nhất, chạy kiểm tra cuối trên `192.168.21.16`, cập nhật `code-graph/CODE-GRAPH.md` và thêm entry lỗi ngầm (`G041`: SDDM `/tmp/xauth_*` & LXQt `pcmanfm-qt`/`lxqt-panel` không resize trên output `disconnected`) vào `.gemini/shared/GOTCHAS.md`.

## Definition of Done
- [x] Build `CcuUI` & `ZcuAgent` sạch, `192.168.21.16` hoạt động ổn định.
- [x] `code-graph/CODE-GRAPH.md` và `.gemini/shared/GOTCHAS.md` đã được cập nhật đầy đủ.

## Đã làm
1. **Kiểm tra tài nguyên `ZcuAgent` (G024) & Build Release sạch `IPGS.RemoteControl.CcuUI`:**
   - Xác minh `IPGS.RemoteControl.CcuUI/Resources/zcu-agent/linux-x64/` có đúng `36` file, `0` file `libhost*.so` / `libclr*.so`.
   - Phát hiện thư mục output cũ `IPGS.RemoteControl.CcuUI/bin/Release/net8.0/Resources/zcu-agent/linux-x64/` còn tồn `218` file cũ (gồm `libhostfxr.so`, `libhostpolicy.so`, `libclrgc.so`, `libclrjit.so`) do cơ chế copy tăng dần của MSBuild → đã dọn sạch thư mục output `Resources/zcu-agent/linux-x64` trước khi chạy `dotnet build IPGS.RemoteControl.CcuUI/IPGS.RemoteControl.CcuUI.csproj -c Release`.
   - Kết quả build Release: `Build succeeded. 0 Warning(s), 0 Error(s)` (`3.53s`), thư mục output `IPGS.RemoteControl.CcuUI/bin/Release/net8.0/Resources/zcu-agent/linux-x64` đồng bộ đúng `36` file sạch (không còn `libhost*`/`libclr*`). Không làm gián đoạn tiến trình `CcuUI` đang chạy của user.
2. **Xác nhận trạng thái thực tế trên `192.168.21.16`:**
   - Kiểm tra TCP port `22` & `17600` mở (`True`/`True`), SSH vào `192.168.21.16`: `systemctl --user is-active ipgs-remote-agent.service` trả về `active`, `systemctl is-system-running` trả về `running`.
3. **Cập nhật tài liệu kiến trúc & lỗi ngầm:**
   - Cập nhật `code-graph/CODE-GRAPH.md` lên **Version 4.4 (2026-11-17)**: bổ sung ghi chú thay đổi ở `LinuxVirtualDisplayCleaner.cs`, `ZcuRemoteInstallerService.cs`, `HeadlessResolutionAdapter.cs`, `370/370` unit tests pass, và cập nhật bảng `Thay đổi gần đây` + `Ghi chú đặc biệt`.
   - Bổ sung entry **`G041`** vào `.gemini/shared/GOTCHAS.md` (cả bảng `Mục lục nhanh` và mục chi tiết): SDDM lưu `XAUTHORITY` tại `/tmp/xauth_*` (+ `systemctl --user show-environment`), bẫy fallback DRM `HDMI-A-1` → Xorg `HDMI-1`, lỗi LXQt `pcmanfm-qt`/`lxqt-panel` kẹt `1024x768` trên nền đen `1920x1080` khi output `disconnected`, và kiến trúc tách biệt Ubuntu (`video=<ext_drm>:e`) vs Lubuntu (không `:e`, làm mới LXQt kèm guard `gnome-shell`).
4. **Xuất DOCX theo Rule R1:**
   - `python scripts/md_to_docx_kztek.py code-graph/CODE-GRAPH.md` → tạo `code-graph/CODE-GRAPH.docx` thành công (`1 thành công, 0 thất bại`; PDF cảnh báo thiếu `docx2pdf | LibreOffice | pypandoc+pandoc`).
   - `python scripts/md_to_docx_kztek.py .gemini/shared/GOTCHAS.md` → tạo `.gemini/shared/GOTCHAS.docx` thành công (`1 thành công, 0 thất bại`; PDF cảnh báo thiếu `docx2pdf | LibreOffice | pypandoc+pandoc`).

## Deploy Checklist
```
[x] PR/Code reviewed bởi Tech Lead (STEP-3.1 APPROVED)
[x] Unit test pass toàn bộ (370/370 PASS)
[x] QA sign-off trên thiết bị thật 192.168.21.16 (STEP-3.3 APPROVED — P0=0, P1=0)
[x] Build Release CcuUI + đồng bộ Resources/zcu-agent/linux-x64 sạch G024 (36 files, 0 warning/error)
[x] Xác nhận target 192.168.21.16 active & running (port 22/17600, ipgs-remote-agent.service active)
[x] Rollback plan sẵn sàng (tách biệt Ubuntu/Lubuntu, giữ nguyên agent-tls.pfx & appsettings.json, có thể revert GRUB/10-monitor-ignore-virtual.conf)
```

## Artifact
- `IPGS.RemoteControl.CcuUI/bin/Release/net8.0/IPGS.RemoteControl.CcuUI.dll` & `Resources/zcu-agent/linux-x64/` (36 files sạch G024)
- `code-graph/CODE-GRAPH.md` & `code-graph/CODE-GRAPH.docx`
- `.gemini/shared/GOTCHAS.md` & `.gemini/shared/GOTCHAS.docx`
- `docs/plans/PLAN-fix-lubuntu-virtual-display-and-headless-lxqt-2026-11-17/PLAN-MASTER.md`

## Quyết định quan trọng
- Dọn sạch thư mục đích `IPGS.RemoteControl.CcuUI/bin/Release/net8.0/Resources/zcu-agent/linux-x64/` trước khi build Release để loại bỏ `libhost*.so`/`libclr*.so` sót lại từ các bản build cũ mà MSBuild không tự xóa khi copy tăng dần.
- Xuất thành công DOCX cho cả `CODE-GRAPH.md` và `GOTCHAS.md`; ghi nhận môi trường Windows hiện tại chưa cài `LibreOffice` / `docx2pdf` / `pandoc` nên PDF chưa tạo được.

## Handoff Payload — bước sau đọc phần này
- do_not_redo: Đã hoàn tất toàn bộ workflow `WF-BUGFIX` (Steps 1.1 → 3.4): Build Release `CcuUI` + đồng bộ `zcu-agent/linux-x64` sạch G024 (`36` files), xác nhận `192.168.21.16` `active`/`running`, cập nhật `CODE-GRAPH.md` v4.4 + `GOTCHAS.md` G041 và xuất `.docx`.
- watch_out: `git` CLI không có sẵn trên host (chưa commit/push); `md_to_docx_kztek.py` xuất `.docx` thành công nhưng chưa xuất `.pdf` do thiếu `docx2pdf`/`LibreOffice`/`pandoc` trên host Windows.
- next_inputs: Workflow hoàn tất (`PLAN-MASTER.md` `status: done`). Nếu cần xuất PDF hoặc commit git, thực hiện trên máy có `LibreOffice` và `git`.

## Commit
- Hash: N/A (git CLI không có sẵn trong PATH trên host này)
- Đã push: không
