using System.Text.Json;

namespace LMS.Core.Infrastructure.Adapters;

public interface IAIClient
{
    Task<string> GenerateJsonAsync(string sourceText, int count, string difficulty, CancellationToken ct);
    Task<string> GenerateJsonAsync(string sourceText, int count, string difficulty, AiRequestBudget budget, CancellationToken ct)
    {
        budget.Reserve(ct);
        return GenerateJsonAsync(sourceText, count, difficulty, ct);
    }
    /// <summary>Sinh câu hỏi theo loại (FR36). Adapter cũ chỉ hỗ trợ Single.</summary>
    Task<string> GenerateJsonAsync(string sourceText, int count, string difficulty, string questionType, AiRequestBudget budget, CancellationToken ct)
        => questionType == "Single" ? GenerateJsonAsync(sourceText, count, difficulty, budget, ct)
            : throw new AiClientException(400, "Adapter AI hiện tại chỉ sinh câu một đáp án");
}

/// <summary>Sinh văn bản ngắn cho tóm tắt học liệu, giải thích câu sai, gợi ý nhận xét (FR33–FR35).</summary>
public interface IAiTextClient
{
    Task<string> GenerateTextAsync(string instructions, string payloadJson, int maxOutputChars, AiRequestBudget budget, CancellationToken ct);
}

public sealed class MockAiClient : IAIClient, IAiTextClient
{
    public Task<string> GenerateJsonAsync(string sourceText, int count, string difficulty, string questionType, AiRequestBudget budget, CancellationToken ct)
    {
        budget.Reserve(ct);
        if (questionType == "Single") return GenerateJsonAsync(sourceText, count, difficulty, ct);
        var sentences = sourceText.Split(new[] { '.', '\n', '!', '?' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(x => x.Length >= 8).ToArray();
        if (sentences.Length == 0) sentences = new[] { sourceText.Trim() };
        var rows = Enumerable.Range(0, count).Select(i =>
        {
            var sentence = sentences[i % sentences.Length];
            var excerpt = sentence[..Math.Min(160, sentence.Length)];
            if (excerpt.Length < sentence.Length && char.IsHighSurrogate(excerpt[^1])) excerpt = excerpt[..^1];
            return questionType == "TrueFalse"
                ? new
                {
                    content = $"Phát biểu sau đúng theo tài liệu: “{excerpt}” (Câu {i + 1}, {difficulty})",
                    explanation = "Câu Đúng/Sai demo lấy nguyên văn từ tài liệu; giảng viên cần rà soát.",
                    options = new[] { new { content = "Đúng", isCorrect = true }, new { content = "Sai", isCorrect = false } }
                }
                : new
                {
                    content = $"Những phát biểu nào phù hợp với đoạn “{excerpt}”? (Câu {i + 1}, {difficulty})",
                    explanation = "Câu nhiều đáp án demo; giảng viên cần rà soát và duyệt.",
                    options = new[]
                    {
                        new { content = excerpt, isCorrect = true },
                        new { content = "Nội dung trên có trong tài liệu đã cho", isCorrect = true },
                        new { content = "Nội dung không liên quan đến tài liệu", isCorrect = false },
                        new { content = "Tài liệu không đề cập chủ đề này", isCorrect = false },
                    }
                };
        }).ToArray();
        return Task.FromResult(JsonSerializer.Serialize(rows));
    }
    public Task<string> GenerateTextAsync(string instructions, string payloadJson, int maxOutputChars, AiRequestBudget budget, CancellationToken ct)
    {
        budget.Reserve(ct);
        var text = "[AI demo] " + (instructions.Contains("tóm tắt", StringComparison.OrdinalIgnoreCase)
            ? "Tóm tắt demo: tài liệu trình bày các khái niệm chính của chủ đề; sinh viên nên đọc kỹ phần định nghĩa và ví dụ."
            : instructions.Contains("giải thích", StringComparison.OrdinalIgnoreCase)
                ? "Giải thích demo: phương án đã chọn chưa khớp với nội dung tài liệu; hãy đối chiếu lại đoạn trích được dẫn và đáp án đúng."
                : "Gợi ý nhận xét demo: bài làm có cấu trúc rõ; cần bổ sung ví dụ minh họa và kiểm tra lại phần kết luận.");
        return Task.FromResult(text.Length > maxOutputChars ? text[..maxOutputChars] : text);
    }
    public Task<string> GenerateJsonAsync(string sourceText, int count, string difficulty, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var sentences = sourceText.Split(new[] { '.', '\n', '!', '?' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(x => x.Length >= 8).ToArray();
        if (sentences.Length == 0) sentences = new[] { sourceText.Trim() };
        var rows = Enumerable.Range(0, count).Select(i =>
        {
            var sentence = sentences[i % sentences.Length];
            var excerpt = sentence[..Math.Min(180, sentence.Length)];
            if (excerpt.Length < sentence.Length && char.IsHighSurrogate(excerpt[^1])) excerpt = excerpt[..^1];
            return new
            {
                content = $"Theo đoạn “{excerpt}”, phát biểu nào phù hợp nhất? (Câu {i + 1}, {difficulty})",
                explanation = "Câu hỏi demo dùng trích đoạn tài liệu, giảng viên cần rà soát và duyệt.",
                options = new[]
                {
                    new { content = excerpt, isCorrect = true },
                    new { content = "Nội dung không liên quan đến tài liệu", isCorrect = false },
                    new { content = "Bỏ qua khái niệm quan trọng của chủ đề", isCorrect = false },
                    new { content = "Không có thông tin nào trong tài liệu", isCorrect = false },
                }
            };
        }).ToArray();
        return Task.FromResult(JsonSerializer.Serialize(rows));
    }
}

/// <summary>Explicitly unavailable AI. Manual question authoring remains fully functional.</summary>
public sealed class DisabledAiClient : IAIClient, IAiTextClient
{
    public Task<string> GenerateTextAsync(string instructions, string payloadJson, int maxOutputChars, AiRequestBudget budget, CancellationToken ct)
        => throw new AiClientException(503, "AI chưa được cấu hình trên Backend");
    public Task<string> GenerateJsonAsync(string sourceText, int count, string difficulty, CancellationToken ct)
        => throw new AiClientException(503, "AI chưa được cấu hình trên Backend");
}
