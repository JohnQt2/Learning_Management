using System.ComponentModel.DataAnnotations;
using LMS.Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LMS.CoreApplicationServices.Common;

public static class ProfileValidation
{
    public static string? NormalizeEmail(string? value)
    {
        var email = value?.Trim();
        if (string.IsNullOrEmpty(email)) return null;
        if (email.Length > 254 || email.Any(char.IsWhiteSpace) || !new EmailAddressAttribute().IsValid(email))
            throw new AppException(400, "Email không hợp lệ (tối đa 254 ký tự)");
        return email;
    }

    /// <summary>Mỗi email chỉ thuộc một tài khoản: ghi danh hàng loạt tìm sinh viên theo email nên email trùng sẽ ghi nhầm người.</summary>
    public static async Task RequireEmailFreeAsync(LmsDbContext db, string? email, int? ownerId, CancellationToken ct)
    {
        if (email is null) return;
        var key = email.ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email != null && u.Email.ToLower() == key && u.Id != ownerId, ct))
            throw new AppException(409, "Email đã được tài khoản khác sử dụng");
    }
}
