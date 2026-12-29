# Kết quả kiểm thử

Ngày 29/12/2026, nhánh `feature/tv3-1650564-dot7-ra-soat`. Chạy trên Windows với .NET 10 và SQLite; các bộ test dùng database và thư mục tạm riêng.

## Tự động

| Bộ kiểm thử | Kết quả | Phạm vi |
|---|---|---|
| Build Release | 0 lỗi, 1 cảnh báo ở mã kiểm thử | 16 project |
| LMS.SmokeTests | 96 đạt | Nghiệp vụ cơ bản, chấm điểm, nộp đồng thời |
| LMS.SecurityTests | 73 đạt | Phân quyền, lưu tệp, kiểm tra dữ liệu AI |
| LMS.IntegrationTests | 106 đạt | API theo vai trò, khởi động lại vẫn còn dữ liệu |
| LMS.HostingTests | 56 đạt | Cấu hình Production, giới hạn tần suất, tắt tự đăng ký |
| LMS.ProfileTests | 67 đạt | Hồ sơ, đổi mật khẩu, thu hồi phiên |
| LMS.MaterialTests | 128 đạt | TXT, PDF, DOCX, PPTX, Markdown và các giới hạn |
| LMS.AiAdapterTests | 55 đạt | Lỗi, thử lại, ngân sách gọi AI (phản hồi giả lập) |
| LMS.AiWorkflowTests | 120 đạt | Sinh câu hỏi, duyệt, đưa vào bài kiểm tra (AI giả lập) |
| LMS.ProgressTests | 82 đạt | Tổng quan, thống kê, gợi ý ôn tập |
| LMS.FeatureTests | 39 đạt | Đóng bài kiểm tra, loại câu hỏi, gỡ sinh viên, đặt lại mật khẩu |
| LMS.MoodleTests | 256 đạt | Đợt 4 đến đợt 7: bài tập, nhiều lượt làm, sổ điểm, diễn đàn, AI mở rộng, quản trị, quyền theo chủ đề |
| Frontend `npm test` | 40 đạt | Gọi API, phiên, địa chỉ trang, ngày giờ, CSV |
| `dotnet list package --vulnerable` | Không còn gói có lỗ hổng đã biết | Sau khi ghim `Microsoft.Bcl.Cryptography` 10.0.16 |

Tổng cộng 1.078 kiểm tra backend và 40 kiểm thử frontend.

## Trên hệ thống đang chạy

- Kiểm tra qua HTTP với dữ liệu mẫu: 35/35 bước đạt (đăng nhập ba vai trò, chủ đề khóa, thành viên, thống kê, cấp tài khoản, bắt đổi mật khẩu, ẩn/xóa/khôi phục khóa học, nhật ký, xuất CSV).
- Trình duyệt Chromium, API thật, ba vai trò, cỡ 1366×820 và 390×844: mở hết các trang, không có lỗi JavaScript, không tràn ngang.
- Luồng thao tác: làm bài kiểm tra có giờ và xem kết quả; nộp bài tập, chấm và nhận xét; đặt trọng số và xuất Excel; nhập danh sách tài khoản, đăng nhập bằng mật khẩu tạm, đổi mật khẩu.

## Chưa kiểm tra

- Ứng dụng chạy trên SQL Server thật.
- Gemini thật với PDF, DOCX, PPTX và tài liệu dài; lần chạy thật gần nhất là 29/10/2026 với tài liệu 419 ký tự.
- Máy chủ Internet, HTTPS, tải nhiều người dùng.

Biên bản tháng 10/2026: [archive](archive/2026-10-29/VERIFICATION.md).
