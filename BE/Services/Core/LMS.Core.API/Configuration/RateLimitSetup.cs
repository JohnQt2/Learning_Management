using System.Security.Claims;
using System.Threading.RateLimiting;

namespace LMS.Core.API.Configuration;

/// <summary>Giới hạn tần suất: "auth" theo IP cho đăng nhập/đăng ký, "ai" theo người dùng cho sinh câu hỏi.</summary>
public static class RateLimitSetup
{
    public static WebApplicationBuilder AddLmsRateLimiting(this WebApplicationBuilder builder)
    {
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = 429;
            options.OnRejected = async (context, ct) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                await context.HttpContext.Response.WriteAsJsonAsync(new { error = "Quá nhiều yêu cầu. Vui lòng thử lại sau một phút." }, ct);
            };
            options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = Math.Clamp(builder.Configuration.GetValue("RateLimiting:AuthPermitLimit", 30), 1, 300),
                    Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true
                }));
            options.AddPolicy("ai", context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 6, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true
                }));
        });
        return builder;
    }
}
