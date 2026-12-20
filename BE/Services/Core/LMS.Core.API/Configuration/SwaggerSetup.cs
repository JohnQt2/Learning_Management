using Microsoft.OpenApi;

namespace LMS.Core.API.Configuration;

/// <summary>Swagger (chỉ bật ở Development) có nút Authorize để thử API bằng JWT.</summary>
public static class SwaggerSetup
{
    public static IServiceCollection AddLmsSwagger(this IServiceCollection services)
    {
        services.AddSwaggerGen(options =>
        {
            // Dán accessToken nhận từ POST /api/auth/login vào nút Authorize để thử các API cần đăng nhập.
            options.AddSecurityDefinition("bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "JWT trả về từ POST /api/auth/login"
            });
            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("bearer", document)] = []
            });
        });
        return services;
    }
}
