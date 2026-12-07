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

### 5.2. QUY TẮC KIỂM DUYỆT TÀI LIỆU SDLC (Document Quality Gate Protocol)

1. **Tuân thủ bộ 17 tài liệu SDLC:** Mọi dự án phần mềm Kztek-Futech bắt buộc thiết lập và duy trì đầy đủ 17 tài liệu SDLC theo 6 phase phát triển (§15.5 GEMINI.md).
2. **Quy chuẩn chất lượng & Đồng bộ:** Tài liệu không được trễ pha quá 14 ngày so với commit code gần nhất (No Documentation Drift).
3. **Quyền chặn (Block Gate):**
   - Developer tự chạy `/check-docs --strict` trong `/verify-pr` trước khi nộp PR.
   - Tech Lead BẮT BUỘC từ chối review và merge nếu phát hiện tài liệu liên quan bị MISSING hoặc OUTDATED.
   - QA Lead chỉ ký duyệt sign-off khi có đầy đủ RTM, Test Summary Report (TSR) và kết quả thẩm định APPROVED từ Documentation Reviewer.
   - DevOps Lead chỉ deploy production khi có đầy đủ bộ tứ vận hành: Deployment Guide, Release Notes, User Manual, Admin Guide và xác nhận thông qua Document Quality Gate.
4. **Cơ chế khắc phục tức thì:** Khi tài liệu bị thiếu, Agent phụ trách dùng cờ `--fix` để khởi tạo từ template trong `.gemini/templates/` và bổ sung nội dung thực tế ngay trong cùng session.
5. **Thẩm định độc lập 5 trục (Two-Eyes Review):** Mọi tài liệu SDLC mới tạo hoặc chỉnh sửa (đặc biệt là User Manual, SRS, HLD, LLD, Deployment Guide) PHẢI qua thẩm định độc lập của Documentation Reviewer theo 5 trục (Độ chính xác kỹ thuật, Template chuẩn, Định dạng/chính tả, Ảnh chụp app thật/Avalonia Headless, và Xuất bản DOCX/PDF R1). Documentation Reviewer có toàn quyền VETO/BLOCK release nếu còn tồn tại lỗi Critical hoặc thiếu ảnh chụp thực tế.

### 5.3. QUY TẮC ĐỒNG BỘ & CẬP NHẬT TEST CASE KHI SỬA CODE (Rule R16)

1. **Bắt buộc xác định Defect Cluster & rà soát test hiện có:** Trước và ngay sau khi sửa mã nguồn (trong `WF-FEATURE`, `WF-BUGFIX`, `WF-HOTFIX`, `WF-REFACTOR`, `WF-FASTTRACK`), Developer PHẢI xác định **Defect Cluster** bị tác động (`[Trait("Cluster", "Cxx-...")]`, tra `docs/testing/TEST-CATALOG.md`, ví dụ `C06-ProvisioningInstall`, `C08-DeviceMgmt`) và tìm toàn bộ test case (unit, integration, E2E) liên quan đến class/method/luồng vừa chạm tới.
2. **Cập nhật test lỗi thời & Bổ sung test mới theo Defect Cluster:**
   - Nếu hành vi thay đổi có chủ đích làm test cũ lỗi thời → cập nhật test cũ khớp hành vi mới (cấm xóa/skip test chỉ để cho qua build).
   - Nếu vá bug hoặc thêm nhánh xử lý/edge case mới mà chưa có test bao phủ → PHẢI bổ sung test case mới tái hiện và khóa chặt hành vi đúng ngay trong cùng session, đồng thời gắn đúng `[Trait("Cluster", "Cxx-...")]` ở cấp class theo quy ước Defect Cluster (`docs/testing/TEST-CATALOG.md`).
3. **Bằng chứng thực thi theo Defect Cluster & Quyền chặn (Two-Eyes Gate):** Developer PHẢI chạy toàn bộ test theo cụm Defect Cluster liên quan (`--filter "Cluster=Cxx-..."`) + regression (`Status!=KnownDefect`) đạt 100% PASS sau chỉnh sửa cuối và đính kèm kết quả vào PR / VERIFICATION REPORT (`/verify-pr`). Tech Lead và QA Lead PHẢI từ chối review/merge/sign-off nếu phát hiện sửa code mà bỏ sót kiểm tra cụm Defect Cluster hoặc chưa cập nhật/bổ sung test case tương ứng.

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
