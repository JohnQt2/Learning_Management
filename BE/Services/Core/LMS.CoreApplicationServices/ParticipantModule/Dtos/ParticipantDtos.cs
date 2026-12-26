namespace LMS.CoreApplicationServices.ParticipantModule.Dtos;

/// <summary>
/// Một dòng trong "Danh sách thành viên" (như Moodle/HUCE LMS). Sinh viên chỉ nhận họ tên và vai trò;
/// giảng viên chủ khóa nhận thêm tên đăng nhập, email, ngày ghi danh, lần truy cập gần nhất và trạng thái tài khoản.
/// </summary>
public record ParticipantDto(int UserId, string FullName, string Role, bool IsMe,
    string? Username = null, string? Email = null, DateTime? EnrolledAt = null, DateTime? LastAccessAt = null, bool? IsLocked = null);
public record ParticipantListDto(int CourseId, bool FullDetails, List<ParticipantDto> Participants);
public record QuizTopicRequest(int? TopicId);
