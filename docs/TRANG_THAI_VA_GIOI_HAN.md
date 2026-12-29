# Trạng thái và giới hạn

Cập nhật ngày 29/12/2026.

## Đã có

| Nhóm | Nội dung |
|---|---|
| Tài khoản | Admin cấp tài khoản, nhập danh sách, bắt đổi mật khẩu tạm, khóa/mở khóa, thu hồi phiên, hồ sơ cá nhân, mỗi email một tài khoản |
| Khóa học | Tạo, ẩn, xóa mềm và khôi phục; nhóm chuyên môn, học kỳ; mã tham gia, ghi danh theo danh sách; danh sách thành viên; sao chép khóa học |
| Chủ đề | Tóm tắt, thứ tự, ẩn/hiện, giới hạn theo thời gian hoặc điểm bài kiểm tra; áp dụng cho học liệu, liên kết, bài tập và bài kiểm tra |
| Học liệu | TXT, Markdown, PDF có lớp chữ, DOCX, PPTX; liên kết và video YouTube; xem trước, tải, xóa mềm |
| Bài tập | Hạn nộp, hạn khóa, nộp tệp hoặc văn bản, chấm điểm, nhận xét, tải tất cả bài nộp |
| Bài kiểm tra | Một đáp án, nhiều đáp án, Đúng/Sai; giờ mở/đóng, giới hạn thời gian, nhiều lượt, trộn câu, tùy chọn xem lại, thống kê từng câu |
| Điểm | Sổ điểm có trọng số, xuất Excel, gợi ý ôn tập theo quy tắc dưới 60% |
| Trao đổi | Thông báo của giảng viên, chuông thông báo, diễn đàn có ẩn bài |
| AI | Sinh câu hỏi, tóm tắt học liệu, giải thích câu sai, gợi ý nhận xét; bật/tắt theo khóa học; nhật ký lượt gọi |
| Quản trị | Tổng quan, quản lý mọi khóa học, danh mục nhóm chuyên môn, nhật ký hệ thống |

## Giới hạn đã biết

- Bài kiểm tra có giờ: hết giờ thì trình duyệt tự nộp các câu đã chọn. Máy chủ không lưu lựa chọn khi chưa nộp, nên nếu đã đóng trình duyệt thì lượt đó được chốt 0 điểm. Tải lại trang trong giờ làm vẫn tiếp tục được lượt cũ nhưng phải chọn lại.
- Giảng viên kết thúc nhận bài thì lượt đang làm dở không nộp được nữa.
- Câu nhiều đáp án chấm đúng hết hoặc không có điểm, chưa chấm điểm từng phần.
- Gợi ý ôn tập là quy tắc tỷ lệ đúng dưới 60%, không phải AI.
- Chưa có OCR: PDF scan và slide chỉ có ảnh không trích xuất được chữ.
- Chưa gửi email; quên mật khẩu do quản trị viên đặt lại.
- Sao chép khóa học giữ hạn nộp cũ của bài tập, cần đặt lại cho lớp mới.
- Phần lớn danh sách tải một lần, chỉ trang quản trị phân trang ở máy chủ. Chưa đo tải với số lượng người dùng lớn.
- Xóa học liệu giữ lại tệp trên máy chủ để bảo toàn lịch sử, chưa có chức năng dọn dung lượng.

## Chưa nghiệm thu

| Mục | Trạng thái |
|---|---|
| SQL Server đang chạy thật | Có migration và script; chưa chạy ứng dụng trên SQL Server thật |
| Gemini với mọi loại tệp | Đã chạy thật với một tài liệu ngắn ngày 29/10; các nhánh còn lại kiểm thử bằng dữ liệu giả lập |
| Máy chủ thật, HTTPS, tên miền | Chưa triển khai |
