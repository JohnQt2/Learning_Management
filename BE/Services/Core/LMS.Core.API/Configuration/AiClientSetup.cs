using LMS.Core.Infrastructure.Adapters;

namespace LMS.Core.API.Configuration;

/// <summary>Chọn adapter AI theo Ai:Mode: Disabled (mặc định), Gemini, Mock (chỉ Development).</summary>
public static class AiClientSetup
{
    /// <returns>Ai:Mode đang dùng, để health check báo trạng thái.</returns>
    public static string AddLmsAiClient(this WebApplicationBuilder builder)
    {
        // Real AI is opt-in; all manual LMS functionality works with no external service.
        var aiMode = builder.Configuration["Ai:Mode"] ?? "Disabled";
        if (aiMode.Equals("Gemini", StringComparison.OrdinalIgnoreCase))
        {
            builder.Services.AddHttpClient<GeminiAiClient>(client => client.Timeout = Timeout.InfiniteTimeSpan).RemoveAllLoggers();
            builder.Services.AddTransient<IAIClient>(sp => sp.GetRequiredService<GeminiAiClient>());
            builder.Services.AddTransient<IAiTextClient>(sp => sp.GetRequiredService<GeminiAiClient>());
        }
        else if (aiMode.Equals("Mock", StringComparison.OrdinalIgnoreCase) && builder.Environment.IsDevelopment())
        {
            builder.Services.AddSingleton<MockAiClient>();
            builder.Services.AddSingleton<IAIClient>(sp => sp.GetRequiredService<MockAiClient>());
            builder.Services.AddSingleton<IAiTextClient>(sp => sp.GetRequiredService<MockAiClient>());
        }
        else if (aiMode.Equals("Disabled", StringComparison.OrdinalIgnoreCase))
        {
            builder.Services.AddSingleton<DisabledAiClient>();
            builder.Services.AddSingleton<IAIClient>(sp => sp.GetRequiredService<DisabledAiClient>());
            builder.Services.AddSingleton<IAiTextClient>(sp => sp.GetRequiredService<DisabledAiClient>());
        }
        else throw new InvalidOperationException("Ai:Mode must be Disabled, Gemini, or Mock (Development only).");
        return aiMode;
    }
}
