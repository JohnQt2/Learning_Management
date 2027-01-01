// Kiểm thử chức năng quản trị (đợt 6): sửa/thao tác hàng loạt tài khoản, bắt đổi mật khẩu, quản lý khóa học toàn hệ thống,
// ghi danh từ phía admin, danh mục nhóm chuyên môn, nhật ký hệ thống và trang tổng quan.
using LMS.Constants;
using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.AdminCourseModule.Dtos;
using LMS.CoreApplicationServices.AdminCourseModule.Implements;
using LMS.CoreApplicationServices.AdminModule.Dtos;
using LMS.CoreApplicationServices.AdminModule.Implements;
using LMS.CoreApplicationServices.AuthenticationModule.Dtos;
using LMS.CoreApplicationServices.AuthenticationModule.Implements;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.CourseCategoryModule.Dtos;
using LMS.CoreApplicationServices.CourseCategoryModule.Implements;
using LMS.CoreApplicationServices.CourseModule.Dtos;
using LMS.CoreApplicationServices.CourseModule.Implements;
using LMS.CoreApplicationServices.ResultModule.Implements;
using LMS.CoreApplicationServices.SystemReportModule.Implements;
using LMS.CoreApplicationServices.TimelineModule.Implements;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

static class AdminTests
{
    public static async Task<int> RunAsync()
    {
        var passed = 0;
        void Check(bool condition, string label)
        {
            if (!condition) throw new Exception("FAIL: " + label);
            passed++;
            Console.WriteLine("PASS: " + label);
        }
        async Task Reject(Func<Task> action, int status, string label)
        {
            try { await action(); throw new Exception("FAIL: " + label + " was accepted"); }
            catch (AppException e) when (e.StatusCode == status) { passed++; Console.WriteLine("PASS: " + label); }
        }

        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<LmsDbContext>().UseSqlite(connection).Options;
        await using var db = new LmsDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var password = "Adm!" + Guid.NewGuid().ToString("N");
        await DemoSeeder.SeedAsync(db, password);
        var hasher = new PasswordHasher<User>();
        var auth = new AuthService(db, hasher);
        var admins = new AdminService(db, hasher);
        var admin = await auth.LoginAsync(new LoginRequest("admin", password), default);
        var lecturer = await auth.LoginAsync(new LoginRequest("lecturer", password), default);
        var student = await auth.LoginAsync(new LoginRequest("student", password), default);
        var clock = new ManualClock(new DateTimeOffset(2026, 12, 23, 2, 0, 0, TimeSpan.Zero));
        var courses = new CourseService(db);
        var adminCourses = new AdminCourseService(db, courses, clock);
        var categories = new CourseCategoryService(db);
        var reports = new SystemReportService(db, clock);

        // ---------- Nhật ký đăng nhập
        await Reject(() => auth.LoginAsync(new LoginRequest("student", "sai-mat-khau"), default), 401, "Đăng nhập sai mật khẩu bị từ chối");
        Check(await db.AuditLogs.CountAsync(a => a.Action == AuditAction.LoginFailed && a.ActorId == student.Id) == 1, "Đăng nhập thất bại được ghi nhật ký");
        await Reject(() => auth.LoginAsync(new LoginRequest("khong_ton_tai", "x12345678"), default), 401, "Tài khoản không tồn tại bị từ chối");
        Check(await db.AuditLogs.AnyAsync(a => a.Action == AuditAction.LoginFailed && a.ActorId == null && a.ActorName.Contains("khong_ton_tai")), "Đăng nhập tài khoản lạ ghi nhật ký không gắn người");
        Check(await db.AuditLogs.CountAsync(a => a.Action == AuditAction.LoginSuccess) >= 3, "Đăng nhập thành công được ghi nhật ký");
        Check((await db.Users.SingleAsync(u => u.Id == student.Id)).LastLoginAt is not null, "Lưu thời điểm đăng nhập gần nhất");

        // ---------- Tạo tài khoản và bắt đổi mật khẩu
        var temp = await admins.CreateUserAsync(new CreateUserRequest("sv_moi", "Sinh Viên Mới", Roles.Student), default, admin.Id);
        Check(temp.User.MustChangePassword && temp.TemporaryPassword is not null, "Mật khẩu tạm do hệ thống cấp thì bắt đổi ở lần đăng nhập sau");
        var typed = await admins.CreateUserAsync(new CreateUserRequest("sv_tu_dat", "Sinh Viên Tự Đặt", Roles.Student, "MatKhau#2026"), default, admin.Id);
        Check(!typed.User.MustChangePassword, "Admin tự đặt mật khẩu thì mặc định không bắt đổi");
        var forced = await admins.CreateUserAsync(new CreateUserRequest("sv_bat_doi", "Sinh Viên Bắt Đổi", Roles.Student, "MatKhau#2026", null, true), default, admin.Id);
        Check(forced.User.MustChangePassword, "Admin chọn bắt đổi mật khẩu cho tài khoản tự đặt");
        var newcomer = await auth.LoginAsync(new LoginRequest("sv_moi", temp.TemporaryPassword!), default);
        Check(newcomer.MustChangePassword && await auth.MustChangePasswordAsync(newcomer.Id, default), "Đăng nhập bằng mật khẩu tạm vẫn được nhưng bị đánh dấu bắt đổi");
        Check((await auth.ProfileAsync(newcomer.Id, default)).MustChangePassword, "Hồ sơ trả về cờ bắt đổi mật khẩu");
        await auth.ChangePasswordAsync(newcomer.Id, new ChangePasswordRequest(temp.TemporaryPassword!, "MatKhauMoi#2026"), default);
        Check(!await auth.MustChangePasswordAsync(newcomer.Id, default), "Đổi mật khẩu xong thì bỏ cờ bắt đổi");
        Check(await db.AuditLogs.AnyAsync(a => a.Action == AuditAction.PasswordChanged && a.ActorId == newcomer.Id), "Đổi mật khẩu được ghi nhật ký");
        var imported = await admins.ImportUsersAsync(new ImportUsersRequest(new()
        {
            new CreateUserRequest("sv_nhap1", "Sinh Viên Nhập Một", Roles.Student),
            new CreateUserRequest("sv_nhap2", "Sinh Viên Nhập Hai", Roles.Student, "MatKhau#2026")
        }), default, admin.Id);
        Check(await db.Users.Where(u => u.Username.StartsWith("sv_nhap")).CountAsync(u => u.MustChangePassword) == 1, "Nhập danh sách: chỉ dòng mật khẩu tạm bị bắt đổi");
        Check(await db.AuditLogs.AnyAsync(a => a.Action == AuditAction.UserImport && a.ActorId == admin.Id), "Nhập danh sách được ghi nhật ký");

        // ---------- Sửa tài khoản
        var edited = await admins.UpdateUserAsync(typed.User.Id, admin.Id, new UpdateUserRequest("Sinh Viên Đã Sửa", "sv.sua@huce.edu.vn", Roles.Student), default);
        Check(edited.FullName == "Sinh Viên Đã Sửa" && edited.Email == "sv.sua@huce.edu.vn", "Admin sửa họ tên và email");
        var version = (await db.Users.AsNoTracking().SingleAsync(u => u.Id == typed.User.Id)).SecurityVersion;
        Check((await admins.UpdateUserAsync(typed.User.Id, admin.Id, new UpdateUserRequest("Sinh Viên Đã Sửa", "sv.sua@huce.edu.vn", Roles.Lecturer), default)).Role == Roles.Lecturer,
            "Admin đổi vai trò Sinh viên → Giảng viên");
        Check((await db.Users.AsNoTracking().SingleAsync(u => u.Id == typed.User.Id)).SecurityVersion > version, "Đổi vai trò làm phiên đăng nhập cũ hết hiệu lực");
        await Reject(() => admins.UpdateUserAsync(admin.Id, admin.Id, new UpdateUserRequest("Quản trị", null, Roles.Lecturer), default), 400, "Không tự đổi vai trò của chính mình");
        await Reject(() => admins.UpdateUserAsync(student.Id, admin.Id, new UpdateUserRequest("Sinh viên", null, Roles.Admin), default), 400, "Không phong vai trò Admin qua sửa tài khoản");
        await Reject(() => admins.UpdateUserAsync(student.Id, admin.Id, new UpdateUserRequest("X", null, Roles.Student), default), 400, "Họ tên quá ngắn bị từ chối");
        var owned = await courses.CreateAsync(lecturer.Id, new CourseCreateRequest("GVCU", "Khóa của giảng viên", null, null, null), default);
        await Reject(() => admins.UpdateUserAsync(lecturer.Id, admin.Id, new UpdateUserRequest("Giảng viên", null, Roles.Student), default), 409,
            "Giảng viên còn phụ trách khóa học thì không đổi sang Sinh viên");
        Check(await db.AuditLogs.AnyAsync(a => a.Action == AuditAction.UserUpdate && a.TargetId == typed.User.Id && a.Detail.Contains("vai trò")), "Sửa tài khoản ghi chi tiết thay đổi");
        await courses.EnrollAsync(student.Id, owned.Id, new EnrollmentRequest(owned.JoinCode!), default);
        await Reject(() => admins.UpdateUserAsync(student.Id, admin.Id, new UpdateUserRequest("Sinh viên", null, Roles.Lecturer), default), 409,
            "Sinh viên còn ghi danh thì không đổi sang Giảng viên");

        // ---------- Thao tác hàng loạt
        var targets = new List<int> { (await db.Users.SingleAsync(u => u.Username == "sv_nhap1")).Id,
            (await db.Users.SingleAsync(u => u.Username == "sv_nhap2")).Id, admin.Id, 999999 };
        var locked = await admins.BulkAsync(admin.Id, new BulkUserRequest(targets, "lock"), default);
        Check(locked.Count(r => r.Status == "Done") == 2, "Khóa hàng loạt 2 tài khoản");
        Check(locked.Single(r => r.UserId == admin.Id).Status == "Skipped" && locked.Single(r => r.UserId == 999999).Status == "NotFound",
            "Hàng loạt bỏ qua tài khoản của chính mình và báo tài khoản không có");
        Check((await admins.BulkAsync(admin.Id, new BulkUserRequest(targets.Take(1).ToList(), "lock"), default))[0].Status == "Skipped", "Khóa lại tài khoản đã khóa thì bỏ qua");
        await admins.BulkAsync(admin.Id, new BulkUserRequest(targets.Take(2).ToList(), "unlock"), default);
        Check(!await db.Users.AnyAsync(u => u.Username.StartsWith("sv_nhap") && u.IsLocked), "Mở khóa hàng loạt");
        var reset = await admins.BulkAsync(admin.Id, new BulkUserRequest(targets.Take(2).ToList(), "reset-password"), default);
        Check(reset.All(r => r.TemporaryPassword is { Length: >= 8 }) && await db.Users.Where(u => u.Username.StartsWith("sv_nhap")).AllAsync(u => u.MustChangePassword),
            "Đặt lại mật khẩu hàng loạt trả mật khẩu tạm và bắt đổi mật khẩu");
        await Reject(() => admins.BulkAsync(admin.Id, new BulkUserRequest(new() { student.Id }, "delete"), default), 400, "Thao tác hàng loạt không hợp lệ bị từ chối");
        await Reject(() => admins.BulkAsync(admin.Id, new BulkUserRequest(Enumerable.Range(1, 201).ToList(), "lock"), default), 400, "Quá 200 tài khoản mỗi lần bị từ chối");
        var single = await admins.ResetPasswordAsync(student.Id, admin.Id, default);
        Check(await auth.MustChangePasswordAsync(student.Id, default), "Đặt lại mật khẩu từng người cũng bắt đổi ở lần đăng nhập sau");
        await auth.ChangePasswordAsync(student.Id, new ChangePasswordRequest(single.TemporaryPassword, password), default);
        var csv = await admins.ExportCsvAsync("sv_nhap", null, null, default);
        Check(csv.StartsWith("\uFEFFId,Username") && csv.Contains("\"sv_nhap1\"") && !csv.Contains("\"student\""), "Xuất CSV theo bộ lọc");
        Check(!csv.Contains("PasswordHash") && !csv.Contains("AQAAAA"), "CSV không chứa mật khẩu");

        // ---------- Danh mục nhóm chuyên môn
        Check((await categories.ListAsync(default)).Count == 0, "Chưa khai báo danh mục thì danh sách trống");
        var free = await courses.CreateAsync(lecturer.Id, new CourseCreateRequest("TUDO", "Khóa tự do", null, "Nhóm gõ tự do", null), default);
        Check(free.Category == "Nhóm gõ tự do", "Chưa có danh mục: giảng viên vẫn gõ tự do được");
        await DemoCourseSeeder.SeedCategoriesAsync(db);
        var seeded = await categories.ListAsync(default);
        Check(seeded.Any(c => c.Name == DemoCourseSeeder.DemoCategory) && seeded.Any(c => c.Name == "Nhóm gõ tự do" && c.CourseCount == 1),
            "Tạo danh mục mẫu và gom nhóm khóa học đang dùng");
        var se = await categories.CreateAsync(admin.Id, new CourseCategoryRequest("Nhóm chuyên môn Kỹ thuật xây dựng số", "Khóa học BIM"), default);
        await Reject(() => categories.CreateAsync(admin.Id, new CourseCategoryRequest(" Nhóm chuyên môn  Kỹ thuật xây dựng số "), default), 409, "Trùng tên nhóm chuyên môn bị từ chối");
        await Reject(() => courses.CreateAsync(lecturer.Id, new CourseCreateRequest("GOTAY", "Gõ tay", null, "Nhóm không có trong danh mục", null), default), 400,
            "Đã có danh mục: giảng viên phải chọn trong danh sách");
        var picked = await courses.CreateAsync(lecturer.Id, new CourseCreateRequest("BIM1", "Mô hình BIM", null, se.Name, "HK2 2026-2027"), default);
        Check(picked.Category == se.Name, "Giảng viên vẫn tự tạo khóa học, chọn nhóm từ danh mục");
        Check((await courses.CreateAsync(lecturer.Id, new CourseCreateRequest("KHONGNHOM", "Không nhóm", null, null, null), default)).Category == "",
            "Để trống nhóm chuyên môn vẫn được");
        var renamed = await categories.UpdateAsync(admin.Id, se.Id, new CourseCategoryRequest("Nhóm chuyên môn BIM", "Đổi tên"), default);
        Check(renamed.CourseCount == 1 && (await db.Courses.SingleAsync(c => c.Id == picked.Id)).Category == "Nhóm chuyên môn BIM", "Đổi tên nhóm cập nhật khóa học đang dùng");
        await Reject(() => categories.DeleteAsync(admin.Id, se.Id, default), 409, "Không xóa nhóm còn khóa học");
        var empty = await categories.CreateAsync(admin.Id, new CourseCategoryRequest("Nhóm tạm"), default);
        await categories.DeleteAsync(admin.Id, empty.Id, default);
        Check(!(await categories.ListAsync(default)).Any(c => c.Id == empty.Id), "Xóa nhóm chưa có khóa học");
        Check(await db.AuditLogs.CountAsync(a => a.Action.StartsWith("Category.")) == 4, "Thao tác danh mục được ghi nhật ký");

        // ---------- Quản lý khóa học toàn hệ thống
        var lecturer2 = await admins.CreateLecturerAsync(new CreateLecturerRequest("gv_hai", "Giảng Viên Hai", "MatKhau#2026"), default, admin.Id);
        var made = await adminCourses.CreateAsync(admin.Id, new AdminCourseCreateRequest("ADM1", "Khóa do admin tạo", lecturer.Id, "Mô tả", "Nhóm chuyên môn BIM", "HK2 2026-2027"), default);
        Check(made.LecturerId == lecturer.Id && made.Category == "Nhóm chuyên môn BIM", "Admin tạo khóa học và gán giảng viên");
        Check((await courses.ListAsync(lecturer.Id, Roles.Lecturer, default)).Any(c => c.Id == made.Id), "Giảng viên được gán thấy khóa học");
        await Reject(() => adminCourses.CreateAsync(admin.Id, new AdminCourseCreateRequest("ADM2", "Sai người phụ trách", student.Id), default), 400, "Không gán sinh viên làm người phụ trách");
        await Reject(() => adminCourses.CreateAsync(admin.Id, new AdminCourseCreateRequest("ADM1", "Trùng mã", lecturer.Id), default), 409, "Trùng mã khóa học bị từ chối");
        var moved = await adminCourses.UpdateAsync(admin.Id, made.Id, new AdminCourseUpdateRequest("Khóa do admin tạo (sửa)", lecturer2.Id, "Mô tả", null, null), default);
        Check(moved.LecturerId == lecturer2.Id && moved.Title.EndsWith("(sửa)"), "Admin đổi giảng viên phụ trách");
        Check(!(await courses.ListAsync(lecturer.Id, Roles.Lecturer, default)).Any(c => c.Id == made.Id), "Giảng viên cũ không còn thấy khóa học");
        Check(await db.AuditLogs.AnyAsync(a => a.Action == AuditAction.CourseAssignLecturer && a.Detail.Contains("gv_hai")), "Đổi giảng viên được ghi nhật ký");

        // ---------- Ghi danh từ phía admin
        var rows = await adminCourses.EnrollAsync(admin.Id, made.Id, new BulkEnrollRequest(new() { "student", "sv_nhap1", "lecturer", "khong_co" }), default);
        Check(rows.Count(r => r.Status == "Enrolled") == 2 && rows.Any(r => r.Status == "NotStudent") && rows.Any(r => r.Status == "NotFound"),
            "Admin ghi danh theo danh sách, báo dòng lỗi");
        Check((await adminCourses.StudentsAsync(made.Id, default)).Count == 2, "Admin xem danh sách học viên của khóa bất kỳ");
        await adminCourses.UnenrollAsync(admin.Id, made.Id, (await db.Users.SingleAsync(u => u.Username == "sv_nhap1")).Id, default);
        Check((await adminCourses.StudentsAsync(made.Id, default)).Count == 1, "Admin gỡ ghi danh");
        Check(await db.AuditLogs.AnyAsync(a => a.Action == AuditAction.EnrollmentRemove && a.Detail.Contains("sv_nhap1")), "Gỡ ghi danh được ghi nhật ký");

        // ---------- Ẩn/hiện khóa học, xem nội dung
        await courses.CreateTopicAsync(made.Id, lecturer2.Id, new TopicRequest("Chủ đề 1"), default);
        Check((await courses.ListTopicsAsync(made.Id, admin.Id, Roles.Admin, default)).Count >= 1, "Admin mở xem nội dung khóa học bất kỳ");
        Check((await adminCourses.SetVisibilityAsync(admin.Id, made.Id, new CourseVisibilityRequest(true), default)).IsHidden, "Admin ẩn khóa học");
        Check(!(await courses.ListAsync(student.Id, Roles.Student, default)).Any(c => c.Id == made.Id), "Sinh viên không thấy khóa học đang ẩn");
        await Reject(() => courses.ListTopicsAsync(made.Id, student.Id, Roles.Student, default), 403, "Sinh viên không vào được khóa học đang ẩn");
        Check((await courses.ListAsync(lecturer2.Id, Roles.Lecturer, default)).Single(c => c.Id == made.Id).IsHidden, "Giảng viên vẫn thấy khóa học ẩn kèm trạng thái");
        await adminCourses.SetVisibilityAsync(admin.Id, made.Id, new CourseVisibilityRequest(false), default);
        Check((await courses.ListAsync(student.Id, Roles.Student, default)).Any(c => c.Id == made.Id), "Hiện lại thì sinh viên thấy khóa học");
        Check((await adminCourses.ListAsync(null, null, "hidden", 1, 20, default)).Total == 0, "Lọc khóa học đang ẩn");
        Check((await adminCourses.ListAsync("gv_hai", null, "active", 1, 20, default)).Items.Single().Id == made.Id, "Tìm khóa học theo giảng viên");
        Check((await adminCourses.ListAsync(null, "Nhóm chuyên môn BIM", "active", 1, 20, default)).Total == 2, "Lọc khóa học theo nhóm chuyên môn");

        // ---------- Xóa có xác nhận, khôi phục
        await Reject(() => adminCourses.DeleteAsync(admin.Id, made.Id, new CourseDeleteRequest("SAI"), default), 400, "Xóa khóa học cần nhập đúng mã để xác nhận");
        await adminCourses.DeleteAsync(admin.Id, made.Id, new CourseDeleteRequest("adm1"), default);
        Check(!(await courses.ListAsync(lecturer2.Id, Roles.Lecturer, default)).Any(c => c.Id == made.Id)
            && !(await courses.ListAsync(admin.Id, Roles.Admin, default)).Any(c => c.Id == made.Id), "Khóa đã xóa không còn trong danh sách");
        await Reject(() => courses.GetAsync(made.Id, student.Id, Roles.Student, default), 404, "Khóa đã xóa không mở được");
        await Reject(() => courses.CreateTopicAsync(made.Id, lecturer2.Id, new TopicRequest("Mới"), default), 404, "Giảng viên không sửa được khóa đã xóa");
        Check((await adminCourses.ListAsync(null, null, "deleted", 1, 20, default)).Items.Single().DeletedAt == clock.GetUtcNow().UtcDateTime, "Thùng rác giữ khóa đã xóa");
        await Reject(() => adminCourses.SetVisibilityAsync(admin.Id, made.Id, new CourseVisibilityRequest(true), default), 409, "Khóa trong thùng rác phải khôi phục trước");
        Check(!(await new TimelineService(db, clock).MineAsync(student.Id, Roles.Student, default)).Items.Any(x => x.CourseId == made.Id), "Timeline bỏ khóa đã xóa");
        var restored = await adminCourses.RestoreAsync(admin.Id, made.Id, default);
        Check(restored.DeletedAt is null && (await courses.ListAsync(student.Id, Roles.Student, default)).Any(c => c.Id == made.Id), "Khôi phục khóa học, dữ liệu ghi danh còn nguyên");
        await Reject(() => adminCourses.RestoreAsync(admin.Id, made.Id, default), 409, "Khôi phục khóa không ở thùng rác bị từ chối");

        // ---------- Nhật ký và tổng quan
        var log = await reports.AuditAsync(null, "Course", null, null, 1, 50, default);
        Check(log.Items.All(a => a.Action.StartsWith("Course.")) && log.Items.Any(a => a.Action == AuditAction.CourseDelete), "Lọc nhật ký theo nhóm thao tác");
        Check((await reports.AuditAsync(null, AuditAction.LoginFailed, null, null, 1, 50, default)).Total == 2, "Lọc nhật ký theo một thao tác");
        Check((await reports.AuditAsync("gv_hai", null, null, null, 1, 50, default)).Total >= 2, "Lọc nhật ký theo người");
        var today = VietnamTime.FromUtc(DateTime.UtcNow).Date; // bộ lọc nhật ký tính theo ngày Việt Nam
        Check((await reports.AuditAsync(null, null, today.AddDays(1), today.AddDays(2), 1, 50, default)).Total == 0, "Lọc nhật ký theo khoảng thời gian");
        await Reject(() => reports.AuditAsync(null, null, today, today.AddDays(-1), 1, 50, default), 400, "Khoảng thời gian ngược bị từ chối");
        Check(log.Actions.Contains(AuditAction.LoginSuccess), "Trả danh sách loại thao tác để lọc");
        var overview = await reports.OverviewAsync(default);
        Check(overview.TotalUsers == await db.Users.CountAsync() && overview.Roles.Sum(r => r.Total) == overview.TotalUsers, "Tổng quan: số tài khoản theo vai trò");
        Check(overview.ActiveCourses == await db.Courses.CountAsync(c => c.DeletedAt == null && !c.IsHidden), "Tổng quan: số khóa học đang mở");
        Check(overview.ActiveUsers7d >= 3 && overview.Logins7d.Count == 7, "Tổng quan: người dùng hoạt động 7 ngày và lượt đăng nhập theo ngày");
        Check(overview.MustChangePassword >= 2 && overview.RecentActions.Count == 8, "Tổng quan: số tài khoản phải đổi mật khẩu, thao tác gần đây");
        return passed;
    }
}
