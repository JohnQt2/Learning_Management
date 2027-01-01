# Phân công của Nhóm 2

Bảng ghi phần việc theo commit trên GitHub đến ngày 27/12/2026. Tên và mã số lấy theo danh sách nhóm.

| Thành viên | Phụ trách chính | Phần đã commit |
|---|---|---|
| TV1 Hoàng Hữu Hiếu, 0207768 | Lõi backend, cơ sở dữ liệu, tích hợp | Cấu trúc solution, thực thể và migration các đợt đầu, đợt 5 và đợt 6, đăng ký dịch vụ, dữ liệu mẫu, tài liệu kiến trúc; gộp PR |
| TV2 Nguyễn Tuấn Anh, 0203868 | Tài khoản, khóa học, ghi danh | Đăng nhập và thu hồi phiên, hồ sơ, quản lý tài khoản, ghi danh; đợt 5: giới hạn chủ đề, ghi danh theo danh sách, sao chép khóa học, thông báo, diễn đàn, cấp tài khoản |
| TV3 Nguyễn Nam Anh, 1650564 | Học liệu, câu hỏi, bài kiểm tra | Học liệu, ngân hàng câu hỏi, soạn và phát hành bài kiểm tra; đợt 4: bài tập, cấu hình bài kiểm tra, sổ điểm, thông báo, lịch, giao diện; đợt 5: câu hỏi nhiều loại, danh mục, thống kê câu hỏi, giao diện; đợt 6: thành viên, quản trị khóa học và tài khoản, nhóm chuyên môn, tổng quan, nhật ký, giao diện mới; đợt 7: rà soát và sửa lỗi |
| TV4 Mai Văn Thành, 0213068 | AI, kết quả học tập | Kết nối Gemini, chia đoạn tài liệu, kiểm tra câu hỏi AI, gợi ý ôn tập; đợt 5: cài đặt AI theo khóa học, giải thích, tóm tắt, gợi ý nhận xét, nhật ký lượt gọi |
| TV5, 0203768 | Giao diện React | Bản giao diện đầu tiên (06/11), định tuyến theo trang, màn hình sửa học liệu và đặt lại mật khẩu |
| TV6 Nguyễn Quốc Khánh, 0209468 | Kiểm thử, CI, tài liệu | Bộ kiểm thử backend và frontend, GitHub Actions, Docker, tài liệu API và nghiệm thu các đợt |

## Quy trình

1. Mỗi phần việc làm trên một nhánh `feature/tvN-...` tách từ `develop`.
2. Mở PR vào `develop`; GitHub Actions phải xanh trước khi gộp. Người khác tác giả xem lại PR.
3. `develop` ổn định thì mở PR sang `main`.
4. Không commit `.env`, khóa API, `.sqlite`, `Uploads`, `bin`, `obj`, `node_modules`, `dist`. Không force push.
