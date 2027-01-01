using Microsoft.IdentityModel.Tokens;
using System.Net;
using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Adapters;
using LMS.Core.Infrastructure.Persistence;
using LMS.Core.API.Middleware;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using LMS.Core.API.Configuration;

var builder = WebApplication.CreateBuilder(args);
builder.AddLocalDotEnv();
builder.Services.AddControllers().ConfigureApiBehaviorOptions(options =>
    options.InvalidModelStateResponseFactory = context => new BadRequestObjectResult(new
    {
        error = "Dữ liệu đầu vào không hợp lệ",
        errors = context.ModelState.Where(x => x.Value?.Errors.Count > 0)
            .ToDictionary(x => x.Key, x => x.Value!.Errors.Select(_ => "Giá trị không hợp lệ").ToArray())
    }));
var storageOptions = builder.Configuration.GetSection("Storage").Get<MaterialStorageOptions>() ?? new MaterialStorageOptions();
storageOptions.Validate();
var maxUploadRequestBytes = storageOptions.MaxUploadBytes + 65_536;
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = maxUploadRequestBytes);
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = maxUploadRequestBytes);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddLmsSwagger();
builder.AddLmsCors();
var provider = builder.AddLmsDatabase();
builder.AddLmsJwtAuthentication();
builder.Services.AddAuthorization();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
// Service nghiệp vụ: mỗi module đăng ký theo lớp và theo interface I*Service (xem Configuration/ServiceRegistration.cs).
builder.Services.AddLmsApplicationServices();
var storageRoot = builder.Configuration["Storage:RootPath"] ?? "Uploads";
builder.Services.AddSingleton<IFileStorage>(_ => new LocalFileStorage(Path.GetFullPath(storageRoot, builder.Environment.ContentRootPath), storageOptions));
// Bài nộp bài tập lưu ở thư mục con riêng; không đi qua bộ trích xuất văn bản của học liệu.
builder.Services.AddSingleton<ISubmissionStorage>(_ => new SubmissionFileStorage(
    Path.Combine(Path.GetFullPath(storageRoot, builder.Environment.ContentRootPath), "submissions")));
var aiMode = builder.AddLmsAiClient();
builder.AddLmsRateLimiting();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Trust only explicitly configured reverse proxy IP addresses (loopback is trusted by default).
    foreach (var proxy in builder.Configuration.GetSection("ReverseProxy:KnownProxies").Get<string[]>() ?? [])
        options.KnownProxies.Add(IPAddress.Parse(proxy));
});

var app = builder.Build();
app.UseMiddleware<ApiExceptionMiddleware>();
app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment() && app.Configuration.GetValue("Security:RequireHttps", true))
{
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.Use(async (context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "same-origin";
    context.Response.Headers.CacheControl = "no-store";
    await next();
});
app.UseCors(CorsSetup.PolicyName);
app.UseAuthentication();
app.UseMiddleware<PasswordChangeGate>();
app.UseRateLimiter();
app.UseAuthorization();
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }
app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok", provider, version = "1.1.0",
    aiEnabled = aiMode.Equals("Gemini", StringComparison.OrdinalIgnoreCase) &&
        !string.IsNullOrWhiteSpace(app.Configuration["Ai:GeminiApiKey"]),
    aiMode = app.Environment.IsDevelopment() ? aiMode : null,
    selfRegistration = app.Configuration.GetValue("Auth:AllowSelfRegistration", false)
}));
app.MapGet("/api/health/ready", async (LmsDbContext db, CancellationToken ct) =>
{
    try { return await db.Database.CanConnectAsync(ct) &&
            (!db.Database.IsRelational() || !(await db.Database.GetPendingMigrationsAsync(ct)).Any())
        ? Results.Ok(new { status = "ready" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable); }
    catch { return Results.StatusCode(StatusCodes.Status503ServiceUnavailable); }
});
app.MapControllers();

// Migrate only in local Development by default. Production upgrades are explicit commands.
var migrateOnly = args.Contains("--migrate-only", StringComparer.OrdinalIgnoreCase);
if (migrateOnly || (app.Environment.IsDevelopment() && builder.Configuration.GetValue("Database:AutoMigrate", true)))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<LmsDbContext>();
    if (provider == "InMemory") await db.Database.EnsureCreatedAsync();
    else await DatabaseBootstrap.MigrateAsync(db);
}
if (builder.Configuration.GetValue("Demo:Seed", false))
{
    if (!app.Environment.IsDevelopment()) throw new InvalidOperationException("Demo seed is restricted to Development.");
    using var scope = app.Services.CreateScope();
    await DemoSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<LmsDbContext>(),
        builder.Configuration["Demo:Password"] ?? "");
    // Khóa mẫu DEMO-MOODLE để kiểm thử thủ công; bật riêng bằng Demo__SeedCourse=true.
    if (builder.Configuration.GetValue("Demo:SeedCourse", false))
        await DemoCourseSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<LmsDbContext>(), builder.Configuration["Demo:Password"] ?? "");
}
if (!string.IsNullOrWhiteSpace(builder.Configuration["Bootstrap:AdminUsername"]))
{
    using var scope = app.Services.CreateScope();
    await DemoSeeder.BootstrapAdminAsync(scope.ServiceProvider.GetRequiredService<LmsDbContext>(),
        builder.Configuration["Bootstrap:AdminUsername"]!, builder.Configuration["Bootstrap:AdminPassword"] ?? "",
        builder.Configuration["Bootstrap:AdminFullName"] ?? "Quản trị viên");
}
if (migrateOnly) return;
app.Run();

public sealed record TokenConfig(string Issuer, string Audience, SymmetricSecurityKey Key);
public partial class Program { } // Integration test host
