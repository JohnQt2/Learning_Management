using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using LMS.CoreApplicationServices.AuthenticationModule.Abstracts;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace LMS.Core.API.Configuration;

/// <summary>Xác thực JWT 8 giờ; mỗi request kiểm tra lại tài khoản (khóa, đổi vai trò, SecurityVersion).</summary>
public static class JwtSetup
{
    public static WebApplicationBuilder AddLmsJwtAuthentication(this WebApplicationBuilder builder)
    {
        var jwtKey = builder.Configuration["Jwt:Key"];
        // Use an ephemeral secret only for local Development demos. Production always requires an explicit secret.
        if (string.IsNullOrWhiteSpace(jwtKey) && builder.Environment.IsDevelopment())
        {
            jwtKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(48));
            Console.WriteLine("[DEV] A temporary JWT signing key was generated (new login after restart).");
        }
        if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
            throw new InvalidOperationException("Set Jwt__Key to a random secret of at least 32 UTF-8 bytes; do not commit it.");
        var issuer = builder.Configuration["Jwt:Issuer"] ?? "LMS-AI";
        var audience = builder.Configuration["Jwt:Audience"] ?? "LMS-AI-Frontend";
        var secretKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
        builder.Services.AddSingleton(new TokenConfig(issuer, audience, secretKey));
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
        {
            o.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true, IssuerSigningKey = secretKey,
                ValidateIssuer = true, ValidIssuer = issuer,
                ValidateAudience = true, ValidAudience = audience,
                ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(20)
            };
            o.Events = new JwtBearerEvents
            {
                OnTokenValidated = async ctx =>
                {
                    var raw = ctx.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                    if (!int.TryParse(raw, out var userId)) { ctx.Fail("Invalid user ID"); return; }
                    // Quy tắc phiên hợp lệ nằm ở AuthService (tầng ApplicationServices), API chỉ gọi interface.
                    var auth = ctx.HttpContext.RequestServices.GetRequiredService<IAuthService>();
                    var role = ctx.Principal?.FindFirst(ClaimTypes.Role)?.Value;
                    if (!int.TryParse(ctx.Principal?.FindFirst("sv")?.Value, out var securityVersion) ||
                        !await auth.IsSessionValidAsync(userId, role, securityVersion, ctx.HttpContext.RequestAborted))
                        ctx.Fail("Session is no longer valid");
                    else if (await auth.MustChangePasswordAsync(userId, ctx.HttpContext.RequestAborted))
                        ctx.HttpContext.Items[LMS.Core.API.Middleware.PasswordChangeGate.ItemKey] = true;
                },
                OnChallenge = async ctx =>
                {
                    ctx.HandleResponse();
                    ctx.Response.StatusCode = 401;
                    ctx.Response.Headers.WWWAuthenticate = "Bearer";
                    await ctx.Response.WriteAsJsonAsync(new { error = "Phiên đăng nhập không hợp lệ hoặc đã hết hạn" });
                },
                OnForbidden = async ctx =>
                {
                    ctx.Response.StatusCode = 403;
                    await ctx.Response.WriteAsJsonAsync(new { error = "Bạn không có quyền thực hiện thao tác này" });
                }
            };
        });
        return builder;
    }
}
