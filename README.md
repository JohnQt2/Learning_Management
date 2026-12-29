# LMS-AI

Hệ thống quản lý học tập của Nhóm 2 (HUCE): khóa học theo chủ đề, học liệu, bài tập, bài kiểm tra, sổ điểm, diễn đàn và trợ lý AI cho giảng viên. Backend ASP.NET Core 10 và EF Core 10, kiến trúc Layered N-Tier Modular Monolith; frontend React 19 + Vite 7; chạy được với SQLite hoặc SQL Server.

Cập nhật ngày 29/12/2026.

| | |
|---|---|
| Backend | 21 module nghiệp vụ, 19 controller, 127 API |
| Dữ liệu | 29 bảng, 10 migration cho mỗi hệ quản trị |
| Kiểm thử | 11 bộ test backend, 40 test frontend, chạy tự động trên GitHub Actions |

## Chức năng

**Sinh viên:** trang tổng quan và lịch sắp đến hạn; khóa học theo chủ đề có điều kiện mở (thời gian, điểm bài kiểm tra); xem và tải học liệu; nộp bài tập (tệp hoặc văn bản); làm bài kiểm tra có giờ, nhiều lượt, ba loại câu hỏi; điểm của tôi; diễn đàn; thông báo; gợi ý ôn tập.

**Giảng viên:** tạo khóa học và soạn nội dung theo chủ đề; giao và chấm bài tập; ngân hàng câu hỏi có danh mục; cấu hình, phát hành và thống kê bài kiểm tra; sổ điểm có trọng số, xuất Excel; ghi danh theo danh sách; sao chép khóa học; bật/tắt từng tính năng AI (sinh câu hỏi, tóm tắt học liệu, giải thích câu sai, gợi ý nhận xét).

**Quản trị viên:** cấp tài khoản từng người hoặc nhập danh sách; khóa, đặt lại mật khẩu, xuất CSV hàng loạt; quản lý mọi khóa học (tạo, đổi giảng viên, ẩn, xóa vào thùng rác, khôi phục, ghi danh); nhóm chuyên môn; nhật ký hệ thống; thống kê lượt gọi AI.

Tài khoản do quản trị viên cấp. Tự đăng ký tắt sẵn; chỉ mở khi đặt `Auth__AllowSelfRegistration=true`. Người dùng nhận mật khẩu tạm phải đổi mật khẩu ở lần đăng nhập đầu.

## Chạy trên Windows

Cần .NET 10 SDK và Node.js 22.12 trở lên. Từ thư mục gốc:

```powershell
if (-not (Test-Path -LiteralPath '.env')) { Copy-Item '.env.example' '.env' }
dotnet build BE/LMS.sln -c Release -m:1
dotnet run --project BE/Services/Core/LMS.Core.API -c Release --no-build --launch-profile LMS.Core.API
```

Cửa sổ thứ hai:

```powershell
cd FE
npm ci
npm run dev
```

Mở http://localhost:5173. API ở http://localhost:5088, Swagger (chỉ Development) ở http://localhost:5088/swagger, kiểm tra sẵn sàng ở http://localhost:5088/api/health/ready.

Backend đọc `.env` ở gốc repo; frontend đọc `FE/.env.local` (`VITE_API_BASE=http://localhost:5088`). Khóa JWT, khóa Gemini và mật khẩu chỉ đặt ở backend và không commit. Chi tiết: [ENV_SETUP](docs/ENV_SETUP.md).

### Dữ liệu mẫu

Chỉ chạy ở Development. Đặt trong `.env`: `Demo__Seed=true`, `Demo__SeedCourse=true` và `Demo__Password` (10–128 ký tự, có chữ hoa, chữ thường, số, ký hiệu). Khi bảng Users còn trống, hệ thống tạo `admin`, `lecturer`, `student`, `student2` và khóa `DEMO-MOODLE`. Dữ liệu có sẵn không bị ghi đè.

### Tài khoản quản trị đầu tiên

Với database mới không dùng dữ liệu mẫu, đặt `Bootstrap__AdminUsername`, `Bootstrap__AdminFullName`, `Bootstrap__AdminPassword` cho lần chạy đầu rồi bỏ đi.

### Docker

`docker compose --profile app up -d --build` chạy SQL Server, migration, API (8080) và frontend (8081). Biến môi trường: [DEPLOYMENT](DEPLOYMENT.md).

## Kiểm thử

```powershell
dotnet build BE/LMS.sln -c Release -m:1
foreach ($t in 'Smoke','Security','Integration','Hosting','Profile','Material','AiAdapter','AiWorkflow','Progress','Feature','Moodle') {
    dotnet run --project "BE/Tests/LMS.${t}Tests" -c Release --no-build
}
cd FE
npm run format:check
npm test
npm run build
```

Các bộ test là chương trình console, dùng database và thư mục tạm riêng; AI chạy bằng dữ liệu giả lập nên không tốn quota. Kết quả gần nhất: [VERIFICATION](docs/VERIFICATION.md).

## Tài liệu

- [Kiến trúc](docs/KIEN_TRUC.md), [cơ sở dữ liệu](docs/DATABASE.md), [API](docs/API_COBAN.md)
- [Cấu hình môi trường](docs/ENV_SETUP.md), [triển khai, sao lưu và nâng cấp](DEPLOYMENT.md), [bảo mật AI](docs/AI_SECURITY.md)
- [Trạng thái và giới hạn](docs/TRANG_THAI_VA_GIOI_HAN.md), [kết quả kiểm thử](docs/VERIFICATION.md), [phân công](docs/PHAN_CONG_6TV.md), [báo cáo frontend](BAO_CAO_FRONTEND.md)
- Biên bản cũ của tháng 10/2026 nằm trong [docs/archive](docs/archive/2026-10-29).
