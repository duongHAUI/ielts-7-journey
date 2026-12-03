# API Reference (tóm tắt)

Tài liệu tương tác đầy đủ (OpenAPI + Scalar): `http://localhost:5080/docs` (Development).
Tất cả endpoint (trừ auth/health) yêu cầu cookie phiên `ielts.session`. Lỗi trả về RFC 7807 (`title`, `status`, `code`, `errors`).

## Auth & Profile
| Method | Path | Mô tả |
|---|---|---|
| POST | /api/auth/register, /login, /logout | Tài khoản & phiên (rate limit) |
| GET | /api/auth/me | Phiên hiện tại |
| DELETE | /api/auth/account | Xóa tài khoản (cần mật khẩu) |
| GET/PUT | /api/profile, PUT /api/profile/preferences | Hồ sơ & tùy chọn |

## Onboarding · Roadmap · Lessons · Plan · Dashboard
| Method | Path |
|---|---|
| GET /api/onboarding · PUT /profile · POST /placement/start · POST /placement/skip · GET /analysis | Onboarding |
| GET /api/roadmap · GET /stages · POST /generate · POST /confirm | Lộ trình |
| GET /api/lessons/{idOrSlug} · POST /{id}/start · POST /api/progress/complete-lesson | Bài học (quiz chấm server) |
| GET /api/plan/today · POST /today/regenerate · PATCH /tasks/{id} | Kế hoạch ngày |
| GET /api/dashboard · GET /api/progress/streak | Dashboard |

## Vocabulary (PHASE 1)
| Method | Path | Mô tả |
|---|---|---|
| GET | /api/vocabulary/summary · /facets · /stats | Dashboard, danh mục, tiến độ |
| GET | /api/vocabulary/words?search&category&topic&status&page&pageSize | Duyệt/lọc |
| GET | /api/vocabulary/words/{id} · /lookup?q= | Chi tiết, tra từ |
| POST/DELETE | /api/vocabulary/words · /words/{id} | Từ cá nhân |
| POST | /api/vocabulary/words/{id}/learn · PUT /words/{id}/favorite | Sổ từ |
| GET | /api/vocabulary/review/queue?topic&category&limit | Hàng đợi SRS |
| POST | /api/vocabulary/review `{itemId, rating: Again|Hard|Good|Easy}` | Đánh giá thẻ |
| POST | /api/vocabulary/quiz · /quiz/{id}/submit | Quiz 7 dạng |

## Tests / Practice
| Method | Path | Mô tả |
|---|---|---|
| GET | /api/tests?category&level | Danh mục đề |
| GET | /api/tests/{id} | Đề (không có đáp án) |
| POST | /api/tests/{id}/attempts?mode=Practice|Exam | Bắt đầu/tiếp tục |
| GET/PUT | /api/tests/attempts/{id} · /answers | Trạng thái, autosave |
| POST | /api/tests/attempts/{id}/submit · /abandon | Nộp / hủy |
| GET | /api/tests/attempts/{id}/result | Kết quả + bằng chứng + transcript |
| GET | /api/tests/practice/{Listening|Reading}/summary | Dashboard luyện tập |
| GET | /api/tests/attempts | Lịch sử |

## Writing (PHASE 2)
| Method | Path | Mô tả |
|---|---|---|
| GET | /api/writing/prompts?level&taskType | Đề theo lộ trình |
| GET | /api/writing/dashboard · /history | Dashboard, lịch sử |
| POST | /api/writing/submissions `{promptId}` hoặc `{taskType, customPrompt}` | Tạo/tiếp tục bản nháp |
| GET | /api/writing/submissions/{id} | Bài viết + phiên bản + đánh giá mới nhất |
| PUT | /api/writing/submissions/{id}/text `{text, mode: autosave|manual, note, elapsedSeconds}` | Autosave / lưu phiên bản |
| GET | /api/writing/submissions/{id}/revisions/{revisionId} | Nội dung một phiên bản |
| POST | /api/writing/submissions/{id}/evaluate | Chấm AI (rate limit) |
| POST | /api/writing/submissions/{id}/corrections/{cid}/rewrite | Người học viết lại câu |
| GET/POST | /api/writing/submissions/{id}/tutor | AI Tutor (rate limit) |
| DELETE | /api/writing/submissions/{id} | Xóa mềm |
