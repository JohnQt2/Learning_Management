namespace LMS.Core.API.Middleware;

/// <summary>
/// Tài khoản bị bắt đổi mật khẩu (do admin cấp hoặc vừa đặt lại) chỉ được xem hồ sơ, đổi mật khẩu và đăng xuất.
/// Cờ do JwtSetup đặt sau khi xác thực token; các API khác trả 403 với mã PasswordChangeRequired.
/// </summary>
public sealed class PasswordChangeGate
{
    public const string ItemKey = "PasswordChangeRequired";
    private static readonly string[] Allowed = ["/api/auth/me", "/api/auth/change-password", "/api/auth/logout", "/api/health"];
    private readonly RequestDelegate _next;
    public PasswordChangeGate(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? "";
        if (context.Items.ContainsKey(ItemKey) && !Allowed.Any(a => path.StartsWith(a, StringComparison.OrdinalIgnoreCase)))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new { error = "Bạn cần đổi mật khẩu trước khi tiếp tục", code = ItemKey });
            return;
        }
        await _next(context);
    }
}
