namespace LMS.Core.API.Configuration;

/// <summary>CORS cho Frontend: Development mặc định cho Vite (5173); môi trường khác bắt buộc cấu hình Cors:AllowedOrigins.</summary>
public static class CorsSetup
{
    public const string PolicyName = "frontend";

    public static WebApplicationBuilder AddLmsCors(this WebApplicationBuilder builder)
    {
        var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? (builder.Environment.IsDevelopment()
                ? new[] { "http://localhost:5173", "http://127.0.0.1:5173" }
                : throw new InvalidOperationException("Configure Cors:AllowedOrigins explicitly outside Development."));
        if (corsOrigins.Length == 0 || corsOrigins.Any(x => !Uri.TryCreate(x, UriKind.Absolute, out var u) ||
            (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps) ||
            u.AbsolutePath != "/" || !string.IsNullOrEmpty(u.Query) || !string.IsNullOrEmpty(u.Fragment) ||
            !string.IsNullOrEmpty(u.UserInfo) || x.EndsWith('/')))
            throw new InvalidOperationException("Cors:AllowedOrigins must contain valid http(s) origins.");
        builder.Services.AddCors(options => options.AddPolicy(PolicyName, p => p
            .WithOrigins(corsOrigins).AllowAnyMethod().AllowAnyHeader()
            .WithExposedHeaders("Content-Disposition", "Retry-After")));
        return builder;
    }
}
