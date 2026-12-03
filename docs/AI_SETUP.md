# Cấu hình AI

API key **chỉ** được đặt ở backend (biến môi trường hoặc user-secrets). Frontend không bao giờ nhận key.

## Writing Coach & AI Tutor (Claude)

| Biến môi trường | Ý nghĩa |
|---|---|
| `ANTHROPIC_API_KEY` (hoặc `Ai__Anthropic__ApiKey`) | Bật chấm Writing và AI Tutor bằng Claude |
| `Ai__Anthropic__Model` | Mặc định `claude-opus-5-5` |
| `Ai__Anthropic__ServerSideFallback` | `true` (mặc định): khi model từ chối một yêu cầu, API tự chuyển sang model dự phòng (beta `server-side-fallback-2026-07-01`). Đặt `false` nếu không muốn |
| `Ai__TimeoutSeconds` / `Ai__MaxRetries` | Mặc định 120 giây / 2 lần thử lại (SDK tự retry 408/409/429/5xx) |
| `Ai__RequestsPerHour` | Giới hạn số lần gọi AI mỗi người/giờ (mặc định 30) |
| `Ai__AllowMock` | `true` chỉ dùng cho Development: khi chưa có key, Writing dùng **đánh giá DEMO bằng quy tắc** (gắn nhãn rõ ràng). **Production phải để `false`** – khi đó người dùng thấy thông báo “chưa cấu hình AI” |

Local (PowerShell):
```powershell
cd backend/src/Ielts.Api
dotnet user-secrets init
dotnet user-secrets set "Ai:Anthropic:ApiKey" "sk-ant-..."
```

### Cách hoạt động
- Kết quả trả về dạng JSON theo schema cố định (`output_config.format`), được backend kiểm tra lại: band 0–9 làm tròn 0.5, **overall do server tính** theo quy tắc làm tròn IELTS, câu sửa không có trong bài viết bị loại, tag kiến thức ngoài danh mục bị bỏ. JSON hỏng → thử lại 1 lần kèm thông báo lỗi → vẫn hỏng thì báo lỗi cho người học (bài không mất).
- Chỉ gửi dữ liệu cần thiết: đề bài, bài viết, trình độ, band mục tiêu, tối đa 5 điểm yếu thường gặp. Không gửi email/tên người dùng. Không ghi nội dung bài viết vào log (chỉ ghi số token).
- Ngôn ngữ giải thích tự điều chỉnh: Beginner–Pre-Intermediate → tiếng Việt; Intermediate → tiếng Việt kèm thuật ngữ tiếng Anh; Upper-Intermediate+ → tiếng Anh (người học có thể chọn trong Cài đặt).

## Speaking (PHASE 3)
| Biến | Ý nghĩa |
|---|---|
| `OPENAI_API_KEY` | Realtime voice (WebRTC, ephemeral token cấp từ backend), speech-to-text, text-to-speech |
| `AZURE_SPEECH_KEY`, `AZURE_SPEECH_REGION` | Pronunciation Assessment dựa trên audio thật (bắt buộc để chấm phát âm) |
