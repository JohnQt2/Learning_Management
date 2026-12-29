# Báo cáo phần Frontend – LMS-AI

| | |
|---|---|
| **Phụ trách trong nhóm** | TV5 Nguyễn Tuấn Anh – 0203768 |
| **Phần bổ sung đợt 4 đến đợt 7** | TV3 Nguyễn Nam Anh – 1650564 |
| **Ngày cập nhật** | 29/12/2026 |

Bản này mô tả giao diện React đang chạy trong thư mục `FE/`. Bản báo cáo ngày 14/11 mô tả ứng dụng TypeScript dùng dữ liệu mẫu; ứng dụng đó đã được gỡ khỏi repo ngày 18/11 và thay bằng giao diện gọi API thật.

## 1. Mục tiêu

Một giao diện web tiếng Việt cho ba vai trò: sinh viên học, nộp bài và xem điểm; giảng viên soạn nội dung, chấm bài và theo dõi lớp; quản trị viên cấp tài khoản và quản lý toàn hệ thống. Giao diện dùng được trên máy tính và điện thoại.

## 2. Công nghệ

| Công nghệ | Mục đích |
|---|---|
| React 19, JavaScript (JSX) | Xây dựng giao diện |
| Vite 7 | Chạy môi trường phát triển và build |
| `fetch` qua `src/api.js` | Gọi API, gắn token, chuẩn hóa lỗi, tải tệp có xác thực |
| Định tuyến bằng hash trong `src/utils.js` | Mỗi trang có địa chỉ riêng, không cần thư viện router |
| CSS thuần, biến CSS trong `src/theme.css` | Màu, chữ, khoảng cách, bố cục cho màn hình hẹp |
| Be Vietnam Pro, đóng gói sẵn | Phông chữ tiếng Việt, không tải từ mạng ngoài |
| Node test runner, Prettier | Kiểm thử và định dạng mã |

## 3. Cấu trúc

```
FE/src/
├── main.jsx        Phiên đăng nhập, thanh điều hướng, chọn trang theo vai trò
├── api.js          Gọi API, tải tệp, xử lý lỗi và hết phiên
├── shared.jsx      Thành phần dùng chung: Panel, Field, Notice, Tag, useLoad, useAction
├── utils.js        Địa chỉ trang, ngày giờ, kiểm tra dữ liệu, CSV
├── ui/pattern.js   Hình vẽ bìa khóa học, tách họ tên, bảng chữ cái tiếng Việt
├── theme.css, styles.css
└── pages/          21 tệp màn hình theo nghiệp vụ
```

## 4. Màn hình theo vai trò

| Vai trò | Màn hình |
|---|---|
| Sinh viên | Tổng quan, Khóa học, trang khóa học theo chủ đề, trang từng hoạt động (tài liệu, bài tập, bài kiểm tra), Thành viên, Điểm của tôi, Diễn đàn, Lịch sử bài làm, Gợi ý ôn tập, Hồ sơ |
| Giảng viên | Các màn hình trên và chế độ soạn nội dung, Ngân hàng câu hỏi, soạn và thống kê bài kiểm tra, chấm bài tập, sổ điểm và trọng số, báo cáo lớp, cài đặt khóa học, sao chép khóa học, cài đặt AI |
| Quản trị viên | Tổng quan hệ thống, Tài khoản, Khóa học, Nhóm chuyên môn, Nhật ký, Lượt gọi AI |

## 5. Nguyên tắc thiết kế

- Mỗi vai trò chỉ thấy mục liên quan; quyền thật do backend kiểm tra.
- Mỗi màn hình có trạng thái đang tải, lỗi (nêu cách xử lý) và trống (gợi ý việc cần làm).
- Nút dùng động từ rõ nghĩa: "Nộp bài", "Lưu điểm", "Kết thúc nhận bài".
- Bìa khóa học là nét vẽ công trình trên giấy kẻ ô, sinh theo mã khóa học, gợi đến trường Xây dựng.
- Từ 860 px trở xuống, menu chính chuyển thành thanh dưới cùng; bảng rộng cuộn ngang trong khung riêng.
- Có viền focus khi dùng bàn phím và tôn trọng cài đặt giảm chuyển động.

## 6. Kết nối backend

Địa chỉ API đặt bằng `VITE_API_BASE` trong `FE/.env.local`, mặc định `http://localhost:5088`. Danh sách API ở [docs/API_COBAN.md](docs/API_COBAN.md). Token lưu trong `sessionStorage`; khi máy chủ trả 401, giao diện về trang đăng nhập. Ngày giờ nhận theo UTC và hiển thị theo giờ máy người dùng. Frontend không chứa khóa AI; mọi lượt gọi AI đi qua backend.

## 7. Kiểm thử

- `npm test`: 40 kiểm thử cho gọi API, phiên đăng nhập, địa chỉ trang, kiểm tra câu hỏi, đáp án gửi đi, ngày giờ và CSV.
- `npm run format:check` và `npm run build` chạy trên GitHub Actions ở mỗi PR.
- Ngày 29/12/2026 đã đi hết các trang bằng trình duyệt Chromium với API thật, ba vai trò, ở hai cỡ 1366×820 và 390×844: không có lỗi JavaScript, không tràn ngang. Đã chạy trọn luồng làm bài kiểm tra có giờ, nộp và chấm bài tập, đặt trọng số, cấp tài khoản và đổi mật khẩu tạm.

## 8. Hạn chế

- Lựa chọn trong bài kiểm tra chưa nộp không được lưu; tải lại trang phải chọn lại.
- Chưa có kiểm thử giao diện tự động trong CI.
- Chưa kiểm tra đầy đủ bằng trình đọc màn hình.
