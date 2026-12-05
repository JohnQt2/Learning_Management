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
            builder.Services.AddHttpClient<IAIClient, GeminiAiClient>(client => client.Timeout = Timeout.InfiniteTimeSpan)
                .RemoveAllLoggers();
        else if (aiMode.Equals("Mock", StringComparison.OrdinalIgnoreCase) && builder.Environment.IsDevelopment())
            builder.Services.AddSingleton<IAIClient, MockAiClient>();
        else if (aiMode.Equals("Disabled", StringComparison.OrdinalIgnoreCase))
            builder.Services.AddSingleton<IAIClient, DisabledAiClient>();
        else throw new InvalidOperationException("Ai:Mode must be Disabled, Gemini, or Mock (Development only).");
        return aiMode;
    }
}
