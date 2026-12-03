# IELTS 7.0 Journey

Nền tảng học IELTS cá nhân hóa từ mất gốc đến 7.0 — Next.js (frontend) + ASP.NET Core 10 (backend) + PostgreSQL.

## Chạy nhanh (Windows)

| File | Tác dụng |
|---|---|
| **`start.bat`** | Nhấp đúp để chạy: kiểm tra PostgreSQL, cài thư viện lần đầu, mở API (cổng 5080) + Web (cổng 3000) trong 2 cửa sổ riêng, rồi tự mở trình duyệt `http://localhost:3000` |
| **`share.bat`** | Tạo **link công khai tạm thời** để gửi người khác test: build bản production, chạy API + Web, mở Cloudflare Tunnel, in link `https://xxxx.trycloudflare.com` (tự copy vào clipboard). Nhấn Enter trong cửa sổ để tắt link |
| **`stop.bat`** | Tắt API, Web và link chia sẻ |

**Máy mới chưa cài gì?** `start.bat` tự kiểm tra và đề nghị cài (qua `winget` của Windows 10/11, hỏi Y/N trước khi cài):

| Thiếu | Cách xử lý |
|---|---|
| .NET 10 SDK (hoặc chỉ có bản cũ) | Cài `Microsoft.DotNet.SDK.10` |
| Node.js 20+ | Cài `OpenJS.NodeJS.LTS` |
| PostgreSQL | Cài PostgreSQL 17, tài khoản `postgres / postgres`, cổng 5432 |
| PostgreSQL đã có nhưng mật khẩu khác | Hỏi mật khẩu một lần, lưu ở `scripts/db.local` (không đưa lên git) |
| Thư viện frontend | Tự `npm install` lần đầu |
| cloudflared (chỉ cho `share.bat`) | Cài `Cloudflare.cloudflared` |

Database và dữ liệu mẫu được tạo tự động khi API khởi động. Nếu máy không có `winget`, script in link tải để cài tay. Cài phần mềm có thể hiện hộp thoại xin quyền Administrator; sau khi cài .NET/Node lần đầu, nếu script báo vẫn chưa thấy, hãy đóng và chạy lại `start.bat`.

## Chạy thủ công
```bash
cd backend && dotnet run --project src/Ielts.Api      # http://localhost:5080 (API docs: /docs)
cd frontend && npm install && npm run dev              # http://localhost:3000
```

## Kiểm thử
```bash
cd backend && dotnet test        # cần PostgreSQL đang chạy (tạo DB ielts_journey_test)
cd frontend && npm run lint && npx tsc --noEmit
```

## Tài liệu
- [docs/DEVELOPMENT_STATUS.md](docs/DEVELOPMENT_STATUS.md) – trạng thái từng phase
- [docs/TASKS.md](docs/TASKS.md) – danh sách công việc
- [docs/API.md](docs/API.md) · [docs/DATABASE.md](docs/DATABASE.md)
- [docs/AI_SETUP.md](docs/AI_SETUP.md) – cấu hình AI (Claude, OpenAI, Azure Speech)
