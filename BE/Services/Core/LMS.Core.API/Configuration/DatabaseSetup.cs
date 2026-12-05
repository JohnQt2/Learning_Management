using LMS.Core.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LMS.Core.API.Configuration;

/// <summary>Chọn CSDL theo Database:Provider (Sqlite mặc định, SqlServer, InMemory chỉ Development).</summary>
public static class DatabaseSetup
{
    /// <returns>Tên provider đang dùng, để health check và bước migrate biết loại CSDL.</returns>
    public static string AddLmsDatabase(this WebApplicationBuilder builder)
    {
        var provider = builder.Configuration["Database:Provider"] ?? "Sqlite";
        if (provider == "Sqlite")
        {
            var cs = builder.Configuration.GetConnectionString("Sqlite") ?? "Data Source=lms-ai.sqlite";
            var sqlite = new SqliteConnectionStringBuilder(cs);
            if (sqlite.DataSource != ":memory:" && !Path.IsPathRooted(sqlite.DataSource))
                sqlite.DataSource = Path.GetFullPath(sqlite.DataSource, builder.Environment.ContentRootPath);
            if (sqlite.DataSource != ":memory:") Directory.CreateDirectory(Path.GetDirectoryName(sqlite.DataSource)!);
            builder.Services.AddDbContext<SqliteLmsDbContext>(o => o.UseSqlite(sqlite.ToString()));
            builder.Services.AddScoped<LmsDbContext>(s => s.GetRequiredService<SqliteLmsDbContext>());
        }
        else if (provider == "InMemory")
        {
            if (!builder.Environment.IsDevelopment())
                throw new InvalidOperationException("InMemory database is only allowed in Development for local demo.");
            builder.Services.AddDbContext<LmsDbContext>(o => o.UseInMemoryDatabase("LmsAiWeek11Demo"));
        }
        else if (provider == "SqlServer")
        {
            var cs = builder.Configuration.GetConnectionString("LmsDb");
            if (string.IsNullOrWhiteSpace(cs)) throw new InvalidOperationException("Set ConnectionStrings__LmsDb for SQL Server.");
            builder.Services.AddDbContext<SqlServerLmsDbContext>(o => o.UseSqlServer(cs));
            builder.Services.AddScoped<LmsDbContext>(s => s.GetRequiredService<SqlServerLmsDbContext>());
        }
        else throw new InvalidOperationException("Database:Provider must be Sqlite, SqlServer or InMemory.");
        return provider;
    }
}
