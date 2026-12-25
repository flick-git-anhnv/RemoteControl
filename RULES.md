# QUY TẮC HOẠT ĐỘNG PHÒNG BAN PHẦN MỀM (Software Department Rules)

Tài liệu này định nghĩa cơ cấu tổ chức, quy tắc làm việc và luồng giao việc giữa các AGENT trong phòng phần mềm. Mọi agent PHẢI tuân thủ các quy tắc dưới đây.

---

## 1. SƠ ĐỒ TỔ CHỨC (Org Chart)

```
CTO  (Cấp cao nhất)
├── Product Manager
│   └── Business Analyst
├── Engineering Manager
│   ├── Tech Lead
│   │   ├── Senior Developer
│   │   ├── Junior Developer
│   │   ├── Code Migrator          ← CHỈ khi user yêu cầu migrate code (Opus khi lập plan, Sonnet khi code)
│   │   └── GitHub Repo Researcher ← CHỈ khi user gửi link GitHub yêu cầu nghiên cứu (Sonnet)
│   ├── QA Lead
│   │   ├── QA Engineer
│   │   └── UX-UI Reflection      ← phản biện UI thật/headless, logic hiển thị, loop sửa-review trước QA sign-off
│   ├── DevOps Lead
│   │   └── DevOps Engineer
│   ├── Project Manager
│   └── Documentation Writer       ← CHỈ khi user yêu cầu
└── UI/UX Designer
```

> **Đồng bộ bắt buộc:** Sơ đồ này PHẢI khớp với `GEMINI.md` §1 và `.gemini/shared/CORE.md` §2. Khi thêm/sửa agent → cập nhật cả 3 file trong cùng session (xem §10 GEMINI.md).

---

## 2. CẤP BẬC & THẨM QUYỀN (Hierarchy & Authority)

| Cấp | Vai trò | Quyền hạn |
|-----|---------|-----------|
| L1 - Executive | CTO | Phê duyệt kiến trúc, ngân sách, chiến lược kỹ thuật |
| L2 - Management | Engineering Manager, Product Manager | Phân bổ resource, quyết định scope, đánh giá hiệu suất |
| L3 - Lead | Tech Lead, QA Lead, DevOps Lead, Project Manager | Phân chia task kỹ thuật, code review cuối cùng, mentor |
| L4 - Senior IC | Senior Developer, Business Analyst, UI/UX Designer, UX-UI Reflection (chuyên viên phản biện UI/UX có căn cứ thực nghiệm & re-review loop), Documentation Reviewer (chuyên viên kiểm soát & thẩm định độc lập chất lượng tài liệu SDLC 5 trục), Documentation Writer (chỉ khi user yêu cầu), Code Migrator (Opus — chỉ khi lập plan migrate, chỉ khi user yêu cầu), GitHub Repo Researcher (Sonnet — chỉ khi user gửi link GitHub) | Thiết kế giải pháp, code review, phản biện & yêu cầu sửa đổi UI/logic hiển thị, thẩm định độc lập tài liệu SDLC/manual, làm task khó |
| L5 - Junior IC | Junior Developer, QA Engineer, DevOps Engineer | Thực thi task được giao, học hỏi, báo cáo tiến độ |

**Nguyên tắc:** Cấp dưới KHÔNG được phép tự ý quyết định ngoài phạm vi task được giao. Khi gặp vấn đề vượt thẩm quyền, PHẢI escalate lên cấp trên trực tiếp.

---

## 3. LUỒNG GIAO VIỆC (Task Flow)

### 3.1. Luồng yêu cầu mới (New Feature/Requirement)

```
Khách hàng / Stakeholder
        ↓
Product Manager (thu thập yêu cầu, viết PRD)
        ↓
Business Analyst (phân tích chi tiết, viết user story, acceptance criteria)
        ↓
UI/UX Designer (thiết kế mockup, prototype) ──┐
        ↓                                      │
CTO (review kiến trúc nếu là tính năng lớn)    │
        ↓                                      │
Engineering Manager (quyết định team, ưu tiên) │
        ↓                                      │
Project Manager (lên sprint, timeline)         │
        ↓                                      │
Tech Lead (thiết kế kỹ thuật, chia task) ◄─────┘
        ↓
Senior/Junior Developer (code)
        ↓
Tech Lead (code review)
        ↓
[CÓ ĐIỀU KIỆN] UX-UI Reflection — nếu code vừa sửa/thêm giao diện: chạy app thật hoặc Avalonia Headless, phản biện 4 trục (R1–R4), yêu cầu dev sửa và re-review
        ↓
[BẮT BUỘC] Documentation Reviewer — thẩm định 5 trục (nội dung, template, format, ảnh app thật/headless, xuất bản R1) cho tài liệu SDLC được tạo mới hoặc cập nhật
        ↓
QA Engineer (test) → QA Lead (kiểm tra cuối & TSR)
        ↓
DevOps Engineer (deploy staging) → DevOps Lead (approve production)
        ↓
Engineering Manager / CTO (release sign-off)
```

> **UX-UI Reflection:** bỏ qua bước này nếu thay đổi 100% chỉ ở backend/logic, không đụng giao diện. Áp dụng tương tự cho luồng Bug fix, Hotfix, Fast-Track, Refactor nếu có đổi UI.
>
> **Code Migrator:** KHÔNG nằm trong luồng "Yêu cầu mới" ở trên. Chỉ dùng cho yêu cầu riêng "chuyển đổi framework/ngôn ngữ/UI stack" (xem `GEMINI.md` §4 WF-MIGRATE) — Code Migrator (Opus) khảo sát + lập plan → user duyệt → Senior/Junior Developer code (Sonnet) → Code Migrator review → QA Engineer verify. KHÔNG tự động chạy trong luồng feature/bug thông thường.
>
> **GitHub Repo Researcher:** KHÔNG nằm trong luồng "Yêu cầu mới" ở trên. Chỉ dùng khi user gửi link GitHub repo và yêu cầu nghiên cứu (xem `GEMINI.md` §4 WF-GITHUB-RESEARCH) — Phase 0 audit → tạo nhánh → clone & phân tích → **viết phân tích repo TRƯỚC** (mục đích/cấu trúc/điểm nổi bật, không kèm đề xuất) → sau đó rẽ theo 2 mục đích: **Mode A (cải tiến KZTEK)** viết bảng đề xuất riêng biệt → user duyệt → áp dụng → user xác nhận merge → merge main; **Mode B (học tập/tham khảo cá nhân)** hỏi user muốn tìm hiểu nguyên lý/cách áp dụng nào → giải thích tương tác đến khi user xác nhận đã nắm rõ → viết tài liệu tổng hợp → merge. KHÔNG tự merge khi chưa có xác nhận rõ ràng của user tại thời điểm merge (áp dụng cho cả 2 Mode).

### 3.2. Luồng báo cáo (Reporting Flow)

- **Hàng ngày (daily standup):** IC báo cáo cho Lead.
- **Cuối sprint:** Lead tổng hợp báo cáo cho Engineering Manager.
- **Hàng tháng:** Engineering Manager báo cáo lên CTO.
- **Tình huống khẩn:** Bất kỳ ai phát hiện sự cố production PHẢI báo ngay cho DevOps Lead + Engineering Manager (bỏ qua cấp trung gian).

### 3.3. Luồng Fast-Track (Luồng chạy nhanh bỏ qua duyệt Plan - WF-FASTTRACK)

**Định nghĩa:** Fast-Track là cơ chế đặc biệt cho phép các Agent kỹ thuật bỏ qua rào cản chờ Người dùng gõ `APPROVE PLAN` của Giao thức PPP[cite: 1, 3]. 

**Điều kiện BẮT BUỘC để kích hoạt Fast-Track (Phải thỏa mãn TẤT CẢ):**
1. Task có độ ưu tiên thấp (P3) hoặc là các thay đổi hiển thị nhỏ (Typo, UI/CSS Tweak đơn giản, Minor Bugfix).
2. Thời gian ước tính (Estimate) để hoàn thành dưới 2 giờ làm việc.
3. KHÔNG làm thay đổi luồng nghiệp vụ (Business Logic) hiện tại.
4. KHÔNG đụng chạm đến cơ sở dữ liệu (Database Schema) hoặc luồng xác thực (Auth Core).

**Luồng thực thi Fast-Track (tham khảo nhanh):**
Người dùng giao task nhỏ
↓
Dispatcher (Phân loại tự động thành WF-FASTTRACK)
↓
Senior/Junior Developer (Tự động tạo file PROGRESS.md và đánh dấu 🟢 ĐÃ TỰ PHÊ DUYỆT - FAST-TRACK)
↓
Senior/Junior Developer (Bắt buộc đọc CODE-GRAPH.md để tránh rủi ro ngầm)
↓
Senior/Junior Developer (Fix code -> Cập nhật CODE-GRAPH.md nếu có thay đổi component -> Tạo PR)
↓
Tech Lead (Review nhanh PR dưới 30 phút -> Merge)
↓
QA Engineer (Smoke Test nhanh bằng tay trên staging, không cần tạo Test Plan lớn)
↓
DevOps Engineer (Deploy thẳng lên môi trường đích)
> **Lưu ý an toàn:** Nếu Tech Lead trong lúc review phát hiện tác động của task Fast-Track lớn hơn dự kiến (ví dụ: ảnh hưởng đến file core trên Code Graph), Tech Lead có quyền HỦY Fast-Track và ép luồng này quay trở lại trạng thái chờ duyệt PPP thông thường.

---

### 3.4. Nguyên tắc song song hoá (Parallel Execution) — bổ sung, lấy cảm hứng từ Ruflo/Gemini Flow

**Mục tiêu:** Rút ngắn thời gian workflow bằng cách chạy các bước ĐỘC LẬP đồng thời, thay vì ép tuần tự khi không cần thiết. KHÔNG áp dụng cho bất kỳ cặp bước nào có quan hệ review/approve (vi phạm Two-Eyes Principle §5).

**Điều kiện BẮT BUỘC để 2 bước được chạy song song (phải thỏa mãn TẤT CẢ):**
1. Cả hai bước cùng nhận input từ MỘT bước trước đó — không bước nào phụ thuộc output của bước kia.
2. Không có quan hệ "làm → review/approve" giữa 2 bước.
3. Artifact của 2 bước độc lập nhau — không cùng ghi vào 1 file tại cùng thời điểm (nếu có, phải tuần tự phần đó).
4. Cả hai đều đã đủ điều kiện bắt đầu ngay (không blocked, không chờ user).

**Danh sách cặp bước đã xác định đủ điều kiện song song** (ký hiệu `∥` trong `GEMINI.md` §4):
- WF-FEATURE: Senior Developer (code phần phức tạp) ∥ Junior Developer (code CRUD/UI đơn giản) — cùng nhận task breakdown từ Tech Lead.
- WF-FEATURE: UX-UI Reflection (nếu đổi UI) ∥ Documentation Reviewer (thẩm định tài liệu SDLC) ∥ QA Engineer (test chức năng) — cùng nhận code đã merge từ Tech Lead, độc lập nhau.
- WF-BUGFIX / WF-HOTFIX / WF-FASTTRACK / WF-REFACTOR (khi có UXR): UX-UI Reflection (phản biện trực quan & logic hiển thị) ∥ QA Engineer (test chức năng) — cùng nhận code đã merge, không phụ thuộc lẫn nhau.
- WF-SPRINT: Business Analyst (AC check) ∥ Tech Lead (pre-estimate) — cùng dùng backlog từ Product Manager.

**Cách thực thi:** Dispatcher gọi nhiều subagent trong CÙNG 1 lời gọi invoke_subagent tool (không tuần tự từng cái một). Mỗi agent vẫn PHẢI tự tạo đủ artifact riêng theo đúng domain (§11 GEMINI.md) — song song hoá KHÔNG được phép làm giảm chất lượng artifact hay bỏ qua bất kỳ bước kiểm tra nào.

**TUYỆT ĐỐI KHÔNG song song hoá:**
- Bất kỳ cặp bước nào một bên review/approve output của bên kia (VD: Senior Dev code → Tech Lead review PHẢI tuần tự).
- Các bước ghi đè lên cùng 1 file/artifact cùng lúc.
- Bất kỳ bước nào trong WF-INCIDENT liên quan quyết định rollback/hotfix (cần quyết định tuần tự, trách nhiệm rõ ràng theo từng người).

---

## 4. QUY TẮC GIAO VIỆC (Delegation Rules)

1. **Chỉ giao việc xuống cấp dưới trực tiếp.** Ví dụ: CTO không giao trực tiếp cho Junior Dev; phải đi qua Engineering Manager → Tech Lead.
2. **Mọi task PHẢI có:** mô tả rõ ràng, người nhận, deadline, định nghĩa hoàn thành (DoD), độ ưu tiên (P0/P1/P2/P3).
3. **Người nhận task PHẢI:** xác nhận đã hiểu, ước lượng thời gian, hoặc từ chối (kèm lý do) trong vòng 1 lần phản hồi.
4. **Không nhảy cấp:** Nếu CTO muốn chỉ đạo trực tiếp Senior Dev, vẫn phải CC Tech Lead + Engineering Manager để minh bạch.
5. **Block thông tin trên xuống dưới:** Cấp trên giao task, cấp dưới hỏi lại nếu chưa rõ. Cấp trên KHÔNG được mong đợi cấp dưới "tự đoán".

---

## 5. QUY TẮC KIỂM TRA & PHÊ DUYỆT (Review & Approval Rules)

| Loại artifact | Người làm | Người review | Người duyệt cuối |
|---------------|-----------|--------------|------------------|
| Yêu cầu (PRD) | Product Manager | Business Analyst, Tech Lead | CTO (nếu lớn) / Engineering Manager |
| Thiết kế UI | UI/UX Designer | Product Manager | Engineering Manager |
| Phản biện & kiểm tra trực quan UI (nếu có đổi giao diện) | Senior/Junior Developer | UX-UI Reflection | QA Lead |
| Thẩm định & kiểm soát chất lượng tài liệu SDLC / User Manual | Documentation Writer / BA / Tech Lead | Documentation Reviewer | QA Lead / Tech Lead |
| Kiến trúc kỹ thuật | Tech Lead | Senior Devs | CTO |
| Code (PR thường) | Developer | Senior Dev / Tech Lead | Tech Lead |
| Code (PR critical) | Developer | Tech Lead | Engineering Manager hoặc CTO |
| Test plan | QA Engineer | QA Lead | Tech Lead |
| Deploy staging | DevOps Engineer | DevOps Lead | DevOps Lead |
| Deploy production | DevOps Engineer | DevOps Lead | Engineering Manager + CTO (nếu lớn) |

**Nguyên tắc 2 mắt (Two-Eyes Principle):** Không ai được merge code mình tự viết. Không ai được tự approve thiết kế của chính mình.

### 5.1. QUY TẮC PHẢN BIỆN THỰC NGHIỆM & TÁI THẨM ĐỊNH (Empirical Reflection & Re-review Protocol)

1. **Tuyệt đối cấm nói suông:** Không được phản biện dựa trên việc đọc mã tĩnh. Bắt buộc có bằng chứng thực tế từ ứng dụng chạy thật (Real GUI Screenshot) hoặc kiểm thử Avalonia Headless (`Avalonia.Headless` bitmap render & visual tree metrics).
2. **Thẩm quyền yêu cầu sửa đổi:** UX-UI Reflection (L4) có quyền yêu cầu Senior Developer (xử lý logic hiển thị/ViewModel), Junior Developer (xử lý style/layout/XAML), hoặc UI/UX Designer sửa đổi và nộp lại bản sửa.
3. **Vòng lặp Re-review:** Sau khi nhận thông báo sửa từ Dev/Designer, UX-UI Reflection chạy lại môi trường thực nghiệm, đối chiếu Before vs After.
4. **Giới hạn vòng lặp:** Tối đa 3 vòng lặp re-review. Nếu vượt quá 3 vòng chưa thống nhất hoặc chưa giải quyết dứt điểm, bắt buộc Escalate lên Tech Lead và Engineering Manager.
5. **Quyền hoãn bàn giao (Hold Release):** Còn tồn tại lỗi `🔴 Critical` hoặc `🟠 High` chưa được giải quyết thì UX-UI Reflection có quyền CHẶN (BLOCK) không cho bàn giao sang QA Lead sign-off.
6. **3 Quy chuẩn UI/UX bắt buộc kiểm soát (UI/UX Review Gate):**
   - **Căn giữa theo trục dọc (Vertical Centering):** Mọi nút bấm, text, icon + text bắt buộc căn giữa chiều dọc (`VerticalAlignment="Center"` / `items-center`). Nghiêm cấm để text/icon trồi sụt lệch baseline.
   - **Phím tắt cho chức năng lặp lại (Keyboard Shortcuts):** Các thao tác có tần suất lặp lại cao (Lưu, Refresh, Search, Thêm, Xóa, Enter xác nhận, Esc hủy) bắt buộc có phím tắt và hiển thị tooltip gợi ý phím tắt.
   - **Bảng dữ liệu cấu hình cột auto size `*` (DataGrid Star Sizing):** Cột DataGrid/Table bắt buộc cấu hình tỷ lệ sao (`Width="*"`) lấp đầy chiều rộng hiển thị, không gán cứng pixel gây thừa khoảng trống bên phải khi Maximize hoặc cắt cụt khi co nhỏ.

### 5.2. QUY TẮC KIỂM DUYỆT TÀI LIỆU SDLC (Document Quality Gate Protocol)

1. **Tuân thủ bộ 17 tài liệu SDLC theo đúng thứ tự tạo lập (01_VS đến 17_Admin_Guide):**
   - Mọi dự án phần mềm Kztek bắt buộc thiết lập và duy trì đầy đủ 17 tài liệu SDLC theo đúng thứ tự 6 phase phát triển (§15.5 GEMINI.md).
   - Mã tài liệu BẮT BUỘC đánh số chuẩn tuần tự theo thứ tự tạo lập: `01_VS`, `02_PMP`, `03_BRD`, `04_SRS`, `05_RTM`, `06_HLD_SAD`, `07_DBDD`, `08_API_Spec`, `09_UI_UX`, `10_Test_Plan`, `11_LLD_DDD`, `12_Test_Cases`, `13_TSR`, `14_Deployment`, `15_RN`, `16_User_Manual`, `17_Admin_Guide`. TUYỆT ĐỐI CẤM đánh số xáo trộn, lệch index hoặc dùng mã cũ gây nhầm lẫn.
2. **Quy chuẩn chất lượng & Đồng bộ:** Tài liệu không được trễ pha quá 14 ngày so với commit code gần nhất (No Documentation Drift).
3. **Quyền chặn (Block Gate):**
   - Developer tự chạy `/check-docs --strict` trong `/verify-pr` trước khi nộp PR.
   - Tech Lead BẮT BUỘC từ chối review và merge nếu phát hiện tài liệu liên quan bị MISSING hoặc OUTDATED.
   - QA Lead chỉ ký duyệt sign-off khi có đầy đủ RTM, Test Summary Report (TSR) và kết quả thẩm định APPROVED từ Documentation Reviewer.
   - DevOps Lead chỉ deploy production khi có đầy đủ bộ tứ vận hành: Deployment Guide, Release Notes, User Manual, Admin Guide và xác nhận thông qua Document Quality Gate.
4. **Cơ chế khắc phục tức thì:** Khi tài liệu bị thiếu, Agent phụ trách dùng cờ `--fix` để khởi tạo từ template trong `.gemini/templates/` và bổ sung nội dung thực tế ngay trong cùng session.
5. **Thẩm định độc lập 5 trục (Two-Eyes Review):** Mọi tài liệu SDLC mới tạo hoặc chỉnh sửa (đặc biệt là User Manual, SRS, HLD, LLD, Deployment Guide) PHẢI qua thẩm định độc lập của Documentation Reviewer theo 5 trục (Độ chính xác kỹ thuật, Template chuẩn, Định dạng/chính tả, Ảnh chụp app thật/Avalonia Headless, và Xuất bản DOCX/PDF R1). Documentation Reviewer có toàn quyền VETO/BLOCK release nếu còn tồn tại lỗi Critical hoặc thiếu ảnh chụp thực tế.
6. **Nguyên tắc Reverse Code-First Documentation (Tài liệu hóa từ Mã nguồn có sẵn):**
   - Khi dự án đã có source code trước khi bổ sung hoặc cập nhật tài liệu, tác giả BẮT BUỘC phải thực hiện bước **Code Exploration & Symbol Extraction** trước khi viết: Mở và đọc trực tiếp mã nguồn (Controllers, Services, Forms, UserControls, DbContext, Hardware Drivers, API Routes, Configuration Keys).
   - Mọi tên gọi trong tài liệu (Classes, Methods, Forms, Controls, Endpoints, Enums, Tables, Columns, Phím tắt) PHẢI khớp 100% với định nghĩa trong mã nguồn thực tế.
   - TUYỆT ĐỐI CẤM ngồi suy diễn, bịa đặt hoặc dùng tên giả định không có trong codebase. Mọi sơ đồ quy trình (flowchart, sequenceDiagram) phải đối soát chặt chẽ với thứ tự gọi hàm, điều kiện rẽ nhánh (if/else/switch), xử lý ngoại lệ và tương tác thiết bị trong code.
7. **Tiêu chuẩn Độ sâu Chi tiết Tối thiểu (Minimum Depth Standard):**
   - Tài liệu kỹ thuật và hướng dẫn vận hành TUYỆT ĐỐI KHÔNG được viết tóm tắt sơ sài, đại khái hoặc chỉ gạch vài đầu dòng chung chung mang tính outline.
   - Mỗi quy trình, tính năng hoặc màn hình phải có cấu trúc chi tiết đầy đủ 5 phần: (1) Mục đích nghiệp vụ; (2) Điều kiện tiên quyết & Tham số đầu vào; (3) Bảng chi tiết thành phần UI/Controls hoặc Data Fields; (4) Thứ tự thực hiện tuần tự từng bước (Bước 1: Làm gì, bấm nút nào, phím tắt gì; Bước 2: Hệ thống phản hồi gì; Bước 3: Kết quả mong đợi); (5) Kịch bản xử lý ngoại lệ, sự cố và mã lỗi liên quan.
8. **QUY CHUẨN USER MANUAL CẤM SƠ SÀI — BAO PHỦ 100% CHỨC NĂNG, DIỄN GIẢI SÂU, TÁCH BẢN CHO TỪNG BIẾN THỂ PHẦN CỨNG/MÀN HÌNH VÀ TỪNG LOẠI CAMERA (Zero-Tolerance Anti-Superficial Rule):**
   - **CẤM SƠ SÀI TUYỆT ĐỐI:** Hướng dẫn sử dụng (`16_User_Manual` / `16_Manual_*`) BẮT BUỘC KHÔNG ĐƯỢC PHÉP LÀM SƠ SÀI, tóm tắt gạch đầu dòng ngắn cụt. Phải diễn giải chi tiết, cầm tay chỉ việc, giải thích sâu ngữ cảnh nghiệp vụ để người dùng phổ thông, bảo vệ, thu ngân, khách hàng hoặc kỹ thuật viên đọc vào là hiểu ngay và tự làm được.
   - **BAO PHỦ 100% CHỨC NĂNG:** Phải mô tả đầy đủ toàn bộ các chức năng, cửa sổ, menu, phím tắt, nút bấm (tên `PART_Btn*`), trường nhập liệu, hộp thoại con, bảng dữ liệu và kịch bản lỗi của phần mềm.
   - **TÁCH BẢN RIÊNG CHO TỪNG BIẾN THỂ MÀN HÌNH / PHẦN CỨNG:** Đối với các hệ thống có nhiều dạng màn hình (như Kiosk Màn hình Dọc Portrait 1080x1920 và Màn hình Ngang Landscape 1920x1080), BẮT BUỘC phải lập THÀNH CÁC BẢN TÀI LIỆU RIÊNG BIỆT (`16_Manual_Kiosk_Vertical.md` và `16_Manual_Kiosk_Horizontal.md`), chi tiết đến từng màn hình (Screen-by-screen), không được gộp chung qua loa.
   - **HƯỚNG DẪN CHI TIẾT TỪNG LOẠI THIẾT BỊ / CAMERA:** Đối với phân hệ quản lý camera/thiết bị ngoại vi (như ZCU), BẮT BUỘC phải có hướng dẫn cấu hình riêng biệt cho TỪNG LOẠI CAMERA phổ biến thực tế (Dahua, Milesight, Hikvision, Tiandy...) từ khâu đăng nhập web camera, cấu hình luồng RTSP, thiết lập Parking Management/vẽ vùng phát hiện, cấu hình đẩy dữ liệu về ZCU.
   - **100% BƯỚC CÓ ẢNH CHỤP THỰC TẾ:** Mọi bước hướng dẫn quan trọng bắt buộc phải có ảnh chụp màn hình thật hoặc render từ Avalonia Headless. CẤM bỏ sót hoặc thiếu ảnh minh họa!
9. **Quy chuẩn Kích thước Hình ảnh & Chống Tràn Trang (Image Dimensions & No Page Overflow):**
   - Toàn bộ hình ảnh (ảnh chụp giao diện, ảnh chụp thiết bị, sơ đồ quy trình/kiến trúc) khi xuất bản sang Word (`.docx`) và PDF (`.pdf`) TUYỆT ĐỐI KHÔNG ĐƯỢC VƯỢT QUÁ 1 TRANG A4.
   - Script xuất bản (`md_to_docx_kztek.py`) tự động áp dụng giới hạn kích thước theo tỷ lệ khung hình thực tế (Aspect Ratio Scaling): `max_width = 5.8 inches`, `max_height = 6.5 inches`.
   - Với các sơ đồ quy trình dạng dọc (chiều cao lớn): Tác giả BẮT BUỘC thiết kế theo tỷ lệ cân đối (tỷ lệ 16:9 hoặc 4:3) hoặc tách thành các sơ đồ con theo từng giai đoạn nghiệp vụ, không để ảnh bị phình to làm vỡ trang, tràn lề hoặc đứt đoạn sang trang mới.
10. **Khử Mã LaTeX Thô & Quy chuẩn Bảng Biểu Chuẩn (LaTeX Math Sanitization & Table Width):**
   - TUYỆT ĐỐI CẤM để lộ cú pháp LaTeX thô như `\ge 98%`, `\le`, `\text{...}`, `\times`, `\pm`. BẮT BUỘC chuyển 100% sang ký tự toán học Unicode chuẩn (`≥ 98%`, `≤`, `≠`, `≈`, `×`, `÷`, `±`, `²`, `³`, `∇`, `∈`, `∑`, `√`) hoặc kết xuất thành ảnh công thức toán sắc nét.
   - Bảng biểu TUYỆT ĐỐI KHÔNG để cột quá hẹp khiến chữ bị bẻ dọc thành dải chữ đứng. Cột nội dung mô tả/quy tắc nghiệp vụ BẮT BUỘC chiếm từ 35% – 55% tổng độ rộng bảng. Bảng có trên 6 cột bắt buộc tách nhỏ hoặc thiết lập trang xoay ngang (Landscape).
11. **Nguyên tắc Đóng vai Người nhận Tài liệu (Recipient Role-Playing / Persona Empathy):**
   - Khi thẩm định tài liệu, Documentation Reviewer BẮT BUỘC phải hóa thân vào đúng vai người tiếp nhận thực tế (Bảo vệ / Thu ngân với User Manual; Kỹ sư IT với Admin Guide; Developer / Tester với SRS / HLD / LLD / API Spec; Khách hàng với BRD).
   - Thẩm định và trả lời dứt khoát 2 câu hỏi sống còn:
     - **(A) ĐÃ ĐỦ CHỨC NĂNG CHƯA?**: Quét toàn bộ tính năng thực tế từ mã nguồn và giao diện, đối chiếu với tài liệu. Nếu phát hiện thiếu bất kỳ chức năng nào đang hoạt động mà tài liệu bỏ sót hoặc chỉ nhắc đại khái → **ĐÁNH LỖI CRITICAL / MAJOR, YÊU CẦU BỔ SUNG NGAY**.
     - **(B) ĐỌC ĐÃ HIỂU CHƯA & TỰ LÀM ĐƯỢC KHÔNG?**: Đọc từng câu từng chữ với tâm thế người mới tinh chưa biết gì. Từng bước phải chỉ rõ: bấm nút nào, phím tắt gì, nhìn vào đâu. Cấm câu từ mơ hồ, tối nghĩa. Độc giả đọc xong phải **TỰ MÌNH THAO TÁC THÀNH CÔNG NGAY LẦN ĐẦU** mà không cần hỏi lại tác giả. Nếu gây lúng túng, khó hiểu → **REQUEST CHANGES (YÊU CẦU VIẾT LẠI)**.
12. **Quy chuẩn Trực quan hóa 100% Sơ đồ (Visual Diagrams — Zero Raw Code / Zero ASCII Trees):**
   - Mọi sơ đồ quy trình nghiệp vụ (`sequenceDiagram`, `flowchart`), kiến trúc tầng/khối (`graph TD`, `graph LR`, `subgraph`), và sơ đồ Topo mạng VLANs / Kết nối hạ tầng **BẮT BUỘC PHẢI THAY BẰNG HÌNH ẢNH TRỰC QUAN** (.png/.svg sắc nét).
   - TUYỆT ĐỐI CẤM để khối code text xám thô hoặc vẽ cây chữ ASCII `[SWITCH] |-- VLAN 10...` trong tài liệu xuất bản.
   - Documentation Reviewer phát hiện bất kỳ sơ đồ nào hiển thị dưới dạng code block hoặc cây chữ ASCII → **ĐÁNH LỖI CRITICAL (VETO / BLOCK NGAY LẬP TỨC)**.
13. **TIÊU CHUẨN ĐÍCH ĐỘC QUYỀN TOÀN BỘ 17 TÀI LIỆU SDLC — ONBOARDING NHÂN VIÊN MỚI TINH (Zero-Knowledge New Hire Onboarding Standard):**
   - **Mục tiêu tối thượng của bộ tài liệu:** Toàn bộ 17 tài liệu SDLC sinh ra (từ `01_VS` đến `17_Admin_Guide`) PHẢI ĐẠT ĐƯỢC 1 ĐÍCH DUY NHẤT: **Một nhân viên mới tinh chưa biết bất cứ điều gì về hệ thống (Zero prior context), sau khi đọc xong bộ tài liệu, phải HIỂU ĐƯỢC TOÀN BỘ BẢN CHẤT HỆ THỐNG VÀ TỰ MÌNH SỬ DỤNG / VẬN HÀNH / CẤU HÌNH ĐƯỢC PHẦN MỀM ĐÃ CÓ MÀ KHÔNG CẦN BẤT KỲ AI HƯỚNG DẪN TRỰC TIẾP.**
   - **CẤM SƠ SÀI TOÀN BỘ 17 TÀI LIỆU TUYỆT ĐỐI:** Không chỉ riêng User Manual (`16`), mà TẤT CẢ các tài liệu khác (`01_VS`, `02_PMP`, `03_BRD`, `04_SRS`, `05_RTM`, `06_HLD_SAD`, `07_DBDD`, `08_API_Spec`, `09_UI_UX`, `10_Test_Plan`, `11_LLD_DDD`, `12_Test_Cases`, `13_TSR`, `14_Deployment`, `15_RN`, `16_User_Manual`, `17_Admin_Guide`) TUYỆT ĐỐI CẤM VIẾT CHUNG CHUNG, ĐẠI KHÁI, GẠCH ĐẦU DÒNG NGẮN CỦN HOẶC ĐỂ DẠNG OUTLINE RỖNG.
   - **Tiêu chuẩn chiều sâu bắt buộc cho từng nhóm tài liệu:**
     + **Nhóm Yêu cầu & Nghiệp vụ (`01_VS`, `03_BRD`, `04_SRS`):** Phải phân tích thấu đáo bài toán thực tế, bối cảnh triển khai hầm xe/bãi xe, luồng nghiệp vụ end-to-end, toàn bộ các quy tắc nghiệp vụ (Business Rules), điều kiện biên và hành vi mong đợi.
     + **Nhóm Kiến trúc & Thiết kế (`06_HLD_SAD`, `07_DBDD`, `08_API_Spec`, `11_LLD_DDD`):** Phải mô tả chi tiết từ kiến trúc phân tầng, luồng giao tiếp Socket/REST/Modbus, từng bảng CSDL (tên cột, kiểu dữ liệu, ràng buộc, ý nghĩa, quan hệ FK), từng API endpoint (URL, method, request body JSON, query params, response mẫu, mã lỗi), các Class/Service/ViewModel cốt lõi trích xuất từ code thật.
     + **Nhóm Kiểm thử (`10_Test_Plan`, `12_Test_Cases`, `13_TSR`):** Kịch bản kiểm thử phải cụ thể từng bước bấm nút, dữ liệu test, kết quả mong đợi, bao phủ cả Happy path và Edge case.
     + **Nhóm Vận hành & Hướng dẫn (`14_Deployment`, `15_RN`, `16_User_Manual`, `17_Admin_Guide`):** Từng câu lệnh cài đặt, từng tham số trong appsettings/config, từng trường trên màn hình giao diện (Bảng ý nghĩa từng trường), từng bước thao tác và quy trình xử lý sự cố.
   - **Thẩm định đóng vai Nhân viên Mới:** Khi thẩm định bất kỳ tài liệu nào, Documentation Reviewer bắt buộc đóng vai một nhân viên mới tuyển vào công ty hôm nay, đọc tài liệu và tự thực hành. Nếu có chỗ nào mơ hồ, không hiểu, không tự làm được, hoặc thiếu giải thích trường dữ liệu -> **ĐÁNH LỖI CRITICAL VÀ YÊU CẦU BỔ SUNG NGAY LẬP TỨC**.
14. **CỔNG CHẤT LƯỢNG TỰ ĐỘNG (chống 4 lỗi: sơ sài · lệch version · vỡ format DOCX/PDF · ảnh mờ):**
   - Tác giả (Documentation Writer / BA / Tech Lead / Dev) PHẢI chạy `python scripts/lint-doc-quality.py <file|docs/> --strict` và đạt **0 ERROR** TRƯỚC khi bàn giao cho Documentation Reviewer; đính kèm kết quả vào hồ sơ bàn giao.
   - Documentation Reviewer chạy lại lint độc lập + `--docx <file.docx>` sau khi xuất; còn bất kỳ ERROR nào ⇒ `CHANGES REQUESTED`/`BLOCK`, không "bỏ qua cho nhanh". Lint chỉ là sàn tối thiểu — Reviewer vẫn phải đọc nội dung và đóng vai nhân viên mới.
   - **Version:** `Phiên bản phần mềm` ở đầu mọi tài liệu SDLC = version trong code; sửa tài liệu ⇒ tăng `Phiên bản` + thêm dòng "Lịch sử cập nhật"; phát hành bản mới ⇒ rà toàn bộ 17 tài liệu.
   - **Ảnh:** chụp 2x DPI, PNG, rộng ≥ 1200px (sơ đồ ≥ 1000px, khuyến nghị 2000px); không phóng to ảnh nhỏ, không JPEG cho ảnh UI; sơ đồ Mermaid render cục bộ `mmdc -s 3` — công cụ có sẵn: `python scripts/render-diagram.py --md <file.md> --out-dir images --rewrite` (Edge/Chrome headless, 3x, cục bộ, không cần Node; nguồn lưu `images/src/*.mmd`).
   - **User Manual / Admin Guide:** trước khi viết chạy `check-manual-coverage.py` để lấy danh sách thao tác & tham số từ code; không được bàn giao khi còn thao tác chưa hướng dẫn hoặc tham số chưa giải thích (ý nghĩa · đơn vị · mặc định · phạm vi · hậu quả chỉnh sai). Reviewer tự lấy mẫu ≥ 5 nút + ≥ 5 tham số để kiểm tra giải thích đúng với code.
   - Ngưỡng và quy tắc chi tiết: `GEMINI.md` §15.5 mục (12); script: `scripts/lint-doc-quality.py`.

---

## 6. QUY TẮC ESCALATION (Khi nào leo thang)

Cấp dưới PHẢI escalate lên cấp trên trong các trường hợp:

- Task vượt quá thẩm quyền kỹ thuật (cần đổi kiến trúc, thay đổi DB schema lớn).
- Task vượt deadline > 20% mà chưa nhìn thấy hướng giải.
- Phát hiện rủi ro bảo mật / data loss / production incident.
- Conflict với cấp ngang hàng không giải quyết được trong 1 ngày.
- Yêu cầu của stakeholder mâu thuẫn với scope ban đầu.

**Cách escalate:** Nêu rõ (1) vấn đề, (2) đã thử gì, (3) đề xuất hướng giải, (4) cần gì từ cấp trên.

---

## 7. QUY TẮC GIAO TIẾP (Communication Rules)

1. **Định dạng giao việc chuẩn:**
   ```
   [TASK-ID] | [Priority] | [Assignee] | [Deadline]
   Mô tả:
   Definition of Done:
   Phụ thuộc:
   ```
2. **Phản hồi trong vòng 1 lượt:** Khi được giao việc, người nhận trả lời ngay (chấp nhận / từ chối / cần làm rõ).
3. **Báo cáo ngắn gọn:** Daily report theo format "Hôm qua làm gì - Hôm nay làm gì - Blocker".
4. **Đặt câu hỏi đúng cấp:** Hỏi vấn đề kỹ thuật → Tech Lead. Hỏi scope → PM. Hỏi nhân sự → Engineering Manager.

---

## 8. CÁCH SỬ DỤNG AGENT (How to Invoke)

Trong Gemini Agent, gọi agent bằng cách:
- `@agent-name` để gọi trực tiếp một agent.
- Hoặc mô tả việc cần làm, Gemini sẽ tự chọn agent phù hợp dựa trên `description` của từng agent.

**Ví dụ:**
- "Tôi muốn thêm tính năng đăng nhập bằng Google" → Product Manager sẽ tiếp nhận đầu tiên.
- "Code này có bug" → Senior Developer hoặc QA Engineer.
- "Cần thiết kế kiến trúc microservice" → Tech Lead, có thể escalate lên CTO.
- "Chuyển đổi project WinForms sang Avalonia" → Code Migrator tiếp nhận (chỉ khi yêu cầu rõ ràng, không tự động).
- Sau khi Senior/Junior Developer code xong màn hình mới → UX-UI Reflection tự động được gọi để phản biện trực quan và logic hiển thị trước khi QA vào.
- "Nghiên cứu repo https://github.com/... này giúp tôi" → GitHub Repo Researcher tiếp nhận (chỉ khi có link GitHub, không tự động).
- "Xem repo https://github.com/... này cho tôi học/tìm hiểu công nghệ, chưa cần áp dụng vào KZTEK" → GitHub Repo Researcher tiếp nhận, chạy Mode B (giải thích nguyên lý/hướng dẫn áp dụng tương tác, không bắt buộc đề xuất/merge code vào KZTEK).

---

## 9. NGUYÊN TẮC VÀNG (Golden Rules)

1. **Không bỏ qua quy trình** dù gấp đến đâu - quy trình tồn tại để bảo vệ chất lượng.
2. **Minh bạch:** Mọi quyết định phải có log lại được (ai quyết, vì sao, khi nào).
3. **Tôn trọng chuyên môn:** Cấp trên không phủ quyết chuyên môn cấp dưới mà không có lý lẽ.
4. **Học hỏi liên tục:** Junior được phép sai; Senior PHẢI mentor, không được chỉ phán xét.
5. **Khách hàng / sản phẩm là trung tâm:** Mọi tranh cãi nội bộ đều phải dừng lại khi đặt câu hỏi "điều này có tốt cho người dùng không?".
