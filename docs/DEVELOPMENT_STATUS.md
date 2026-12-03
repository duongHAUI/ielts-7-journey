# IELTS 7.0 Journey — Development Status

_Cập nhật: 2026-12-02_

## Audit (trước PHASE 1 của đợt hoàn thiện)

| Tab | Trạng thái | Ghi chú |
|---|---|---|
| Trang chủ (Dashboard) | ✅ Hoàn thành | Dữ liệu thật: tiến độ, kỹ năng, plan hôm nay, điểm yếu, streak |
| Lộ trình học | ✅ Hoàn thành | 6 giai đoạn, 41 bài, khóa/mở theo tiến độ, quiz chấm server |
| Onboarding + Placement | ✅ Hoàn thành | 4 bước, autosave, phân tích trình độ |
| Từ vựng | ⛔ Chưa triển khai | Entity VocabularyItem/UserVocabulary/VocabularyReview đã có, chưa có API/UI/nội dung |
| Listening | 🟡 Cần nâng cấp | Chỉ liệt kê bài Listening trong lộ trình; chưa có bài luyện, audio workspace, transcript, kết quả |
| Reading | 🟡 Cần nâng cấp | Tương tự Listening |
| Writing | ⛔ Chưa triển khai | Entity đầy đủ, chưa có AI layer/API/UI |
| Speaking | ⛔ Chưa triển khai | Entity đầy đủ, chưa có voice/AI |
| Thi thử | 🟡 Một phần | Test engine (attempt, autosave, chấm, band theo cấu hình) đã có cho placement; chưa có đề & UI |
| Thống kê | ⛔ Chưa triển khai | SkillAssessment/LearningEvent/UserWeakness đã được ghi |
| Cài đặt | ⛔ Chưa triển khai | API profile/preferences/xóa tài khoản đã có, chưa có UI |

## Tái sử dụng
- **Test engine** (`TestService`, `TestScorer`, `AnswerMatcher`, `ScoringConfig`) → Listening, Reading, Mock Test.
- **TestRunner** (frontend) + `useAttemptAutosave` → workspace Listening/Reading/Mock.
- **WeaknessTracker + LessonRecommender + DailyPlanBuilder** → cá nhân hóa cho mọi module.
- **StudyTracker** → thời gian học/streak/analytics.
- **ContentSeeder** → nội dung JSON cho từ vựng, đề, prompt.

## Kế hoạch
Xem [TASKS.md](./TASKS.md).

## Nhật ký các phase
### PHASE 1 — Vocabulary · Listening · Reading ✅ (2026-12-02)

**Hoàn thành & đã kiểm thử**
- Từ vựng: dashboard (6 chỉ số + biểu đồ 14 ngày), danh mục 6 nhóm trình độ + 14 chủ đề, tìm kiếm/lọc/phân trang, chi tiết từ (IPA, phát âm TTS, nghĩa Việt/Anh, ví dụ + dịch, đồng/trái nghĩa, collocation), flashcards (lật 3D, trước/sau, đã học, yêu thích, trộn), ôn tập SRS Again/Hard/Good/Easy (SM-2 biến thể, lưu lịch sử), quiz 7 dạng chấm phía server, trang tiến độ (trạng thái, tỷ lệ ghi nhớ 30 ngày, 30 ngày/12 tuần, từ hay sai, lịch sử quiz), sổ tay từ cá nhân, tra từ có xử lý biến thể.
- Listening: dashboard (bài hoàn thành, kết quả gần nhất, band chỉ khi đề có bảng quy đổi, độ chính xác, thời gian, theo dạng câu & Section, lịch sử), 11 đề (Beginner/Elementary/IELTS S1–4) gồm Form/Note completion, MCQ, Matching, Map labelling; workspace chế độ Luyện tập (nghe lại, tạm dừng, tua, tốc độ, không giờ) / Thi thật (1 lần, có giờ, tự nộp).
- Reading: dashboard (tốc độ đọc), 10 bài (Beginner/Elementary/IELTS) đủ 10 dạng câu; workspace chia đôi kéo đổi kích thước, tab Bài đọc/Câu hỏi trên mobile, tô sáng (CSS Highlight API), tra từ → lưu sổ tay, timer.
- Kết quả dùng chung: đúng/sai/bỏ trống, theo phần, thời gian vs khuyến nghị, tốc độ đọc, phân tích lỗi + mẹo theo dạng câu, bài học đề xuất, transcript/bài đọc với highlight bằng chứng từng câu.
- Liên kết: ôn từ/quiz → điểm yếu (vocab.<topic>), thời gian học, streak, nhiệm vụ “Ôn từ vựng” trong Daily Plan; bài học đạt → từ trong bài vào sổ ôn; Listening/Reading → SkillAssessment, UserWeakness, đề xuất bài học, Dashboard.
- Kiểm thử: 67 test backend (SRS, quiz 7 dạng, scoring, isolation, practice modes); Playwright desktop + mobile 12 bước, không lỗi console, không tràn ngang. Lỗi phát hiện & đã sửa: button lồng button ở flashcard, nút icon thiếu aria-label trên mobile, từ sai trong quiz chưa đến hạn ôn ngay.

**Còn hạn chế**
- Âm thanh Listening và phát âm từ dùng giọng máy trình duyệt (đã ghi chú trên UI). Khi cấu hình TTS provider (PHASE 3) sẽ sinh file audio thật.
- “Dịch nghĩa đoạn khó” cần AI Tutor (PHASE 2).
- Band ước tính cho bài luyện từng Section không hiển thị (đúng yêu cầu: chỉ dùng bảng quy đổi của từng đề); band có ở Mock Test (PHASE 4).

**File chính**: `backend/src/Ielts.Application/Vocabulary/*`, `Tests/PracticeService.cs`, `Tests/TestService.cs`, migration `Phase1PracticeAndVocabulary`; `frontend/src/app/(app)/vocabulary/**`, `listening/**`, `reading/**`, `results/**`, `components/practice/*`, `components/tests/{passage-panel,result-view,test-runner}.tsx`, `components/shared/{charts,speech-player}.tsx`; `content/vocabulary/core.json`, `content/tests/{listening,reading}-*.json`, `frontend/public/content/maps/riverside.svg`.

### PHASE 2 — AI Writing Coach ✅ (2026-12-03)

**Hoàn thành & đã kiểm thử**
- Tầng AI độc lập provider: `IAiTextClient` + `AnthropicTextClient` (SDK Anthropic chính thức, `claude-opus-5-5`, structured output `output_config.format`, server-side refusal fallback, timeout/retry, bắt lỗi theo kiểu exception, log số token – không log nội dung bài). Không có key → `UnavailableAiTextClient`; `Ai:AllowMock` (chỉ Development) bật đánh giá DEMO bằng quy tắc, gắn nhãn rõ ở mọi nơi.
- `WritingEvaluationService`: prompt theo dạng bài + rubric, ngữ cảnh người học tối thiểu (trình độ, band mục tiêu, ≤5 điểm yếu), ngôn ngữ giải thích theo trình độ; validate JSON (band 0–9 làm tròn 0.5, overall server tự tính theo quy tắc IELTS, loại câu sửa không có trong bài, lọc tag); retry 1 lần khi JSON hỏng.
- Writing workspace: lộ trình Beginner (viết câu, đoạn văn) → Elementary → IELTS Task 1 (có biểu đồ) / Task 2 (4 dạng), 12 đề + gợi ý/cụm từ; editor đếm từ/ký tự, đồng hồ, autosave + sao lưu localStorage khi mất mạng, lưu phiên bản có ghi chú, nộp chấm (xác nhận khi thiếu từ), không ghi đè bản gốc (Submit revision bất biến), so sánh 2 phiên bản (diff theo từ).
- Kết quả: tổng quan (overall + 4 tiêu chí, ưu/nhược điểm, vấn đề đề bài), sửa từng câu (phân loại Lỗi/Chưa tự nhiên/Nâng cao/Phong cách, mức độ, giải thích, vì sao tốt hơn, kiến thức cần học), từ vựng, ngữ pháp, cấu trúc, kế hoạch (3 điểm yếu, bài tập, đề tiếp theo, bài học đề xuất).
- Revision mode: người học tự viết lại câu → áp dụng vào bản nháp thành phiên bản mới; chấm lại → lỗi cũ không còn trong bài được đánh dấu “Đã khắc phục” và ghi nhận tiến bộ vào UserWeakness.
- AI Tutor chat theo từng bài (trả lời dựa trên bài + kết quả chấm, có thể hỏi về câu cụ thể), lưu lịch sử.
- Dashboard Writing: số bài, band gần nhất, xu hướng, trung bình 4 tiêu chí, lỗi thường gặp, bài cần cải thiện, bài gần đây.
- Liên kết: SkillAssessment Writing (cờ IsDemo), UserWeakness, đề xuất bài học, Daily Plan (nhiệm vụ writing hoàn thành), thời gian học.
- Kiểm thử: 78 test backend (validator, schema, demo rules, retry AI giả lập, luồng tích hợp nháp→chấm→viết lại→chấm lại→tutor→isolation); Playwright desktop + mobile 7 bước. Lỗi đã sửa: editor không đồng bộ sau khi viết lại câu (có thể ghi đè), mã tag thô hiển thị cho người học, selector câu “i” quá ngắn ở demo.

**Cần cấu hình**: `ANTHROPIC_API_KEY` (xem `docs/AI_SETUP.md`). Chưa gọi thử API thật trong phiên này vì chưa có key.

_(các phase tiếp theo cập nhật bên dưới)_
