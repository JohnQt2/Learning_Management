using System.Text.RegularExpressions;

namespace LMS.Core.Infrastructure.Adapters;

/// <summary>Lưu tệp bài nộp (FR22, NFR13): tên trên đĩa do server sinh, kiểm tra đuôi tệp, chữ ký tệp và dung lượng thực nhận.</summary>
public interface ISubmissionStorage
{
    Task<StoredSubmissionFile> SaveAsync(Stream input, string originalName, long maxBytes, CancellationToken ct);
    Stream OpenRead(string storedName);
    void Delete(string storedName);
}

public sealed record StoredSubmissionFile(string StoredName, long SizeBytes, string ContentType);

public static class SubmissionFormats
{
    private static readonly Dictionary<string, string> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".zip"] = "application/zip",
        [".txt"] = "text/plain",
        [".md"] = "text/markdown",
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".sql"] = "text/plain",
        [".cs"] = "text/plain",
        [".java"] = "text/plain",
        [".py"] = "text/plain",
        [".cpp"] = "text/plain",
        [".c"] = "text/plain",
        [".js"] = "text/plain",
    };
    public static IReadOnlyCollection<string> Extensions => Types.Keys;
    public static string ContentType(string extension) => Types.TryGetValue(extension, out var type)
        ? type : throw new InvalidDataException("Định dạng tệp bài nộp không được hỗ trợ");

    /// <summary>Chữ ký đầu tệp phải khớp đuôi tệp; tệp văn bản không được chứa byte 0.</summary>
    public static void ValidateSignature(string extension, ReadOnlySpan<byte> head)
    {
        var ok = extension.ToLowerInvariant() switch
        {
            ".pdf" => StartsWith(head, 0x25, 0x50, 0x44, 0x46),
            ".docx" or ".pptx" or ".xlsx" or ".zip" => StartsWith(head, 0x50, 0x4B, 0x03, 0x04) || StartsWith(head, 0x50, 0x4B, 0x05, 0x06),
            ".png" => StartsWith(head, 0x89, 0x50, 0x4E, 0x47),
            ".jpg" or ".jpeg" => StartsWith(head, 0xFF, 0xD8, 0xFF),
            _ => !head.Contains((byte)0)
        };
        if (!ok) throw new InvalidDataException("Nội dung tệp không khớp với đuôi tệp");
    }
    private static bool StartsWith(ReadOnlySpan<byte> head, params byte[] magic)
        => head.Length >= magic.Length && head[..magic.Length].SequenceEqual(magic);
}

public sealed class SubmissionFileStorage : ISubmissionStorage
{
    private static readonly Regex StoredPattern = new(@"\A[a-f0-9]{32}\.[a-z0-9]{1,5}\z", RegexOptions.Compiled);
    private readonly string _root;
    public SubmissionFileStorage(string root)
    {
        _root = Path.GetFullPath(root);
        Directory.CreateDirectory(_root);
        if ((new DirectoryInfo(_root).Attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Thư mục bài nộp không được là liên kết");
    }

    public async Task<StoredSubmissionFile> SaveAsync(Stream input, string originalName, long maxBytes, CancellationToken ct)
    {
        var extension = Path.GetExtension(originalName).ToLowerInvariant();
        var contentType = SubmissionFormats.ContentType(extension);
        var storedName = $"{Guid.NewGuid():N}{extension}";
        var path = PathFor(storedName);
        try
        {
            long copied = 0;
            var head = new byte[4096];
            var headLength = 0;
            await using (var dest = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[81920];
                int read;
                while ((read = await input.ReadAsync(buffer.AsMemory(), ct)) != 0)
                {
                    if (headLength < head.Length)
                    {
                        var take = Math.Min(read, head.Length - headLength);
                        Array.Copy(buffer, 0, head, headLength, take);
                        headLength += take;
                    }
                    copied += read;
                    if (copied > maxBytes) throw new InvalidDataException($"Tệp {originalName} vượt dung lượng cho phép");
                    await dest.WriteAsync(buffer.AsMemory(0, read), ct);
                }
            }
            if (copied == 0) throw new InvalidDataException($"Tệp {originalName} trống");
            SubmissionFormats.ValidateSignature(extension, head.AsSpan(0, headLength));
            return new(storedName, copied, contentType);
        }
        catch
        {
            TryDelete(path);
            throw;
        }
    }

    private string PathFor(string storedName)
    {
        if (string.IsNullOrWhiteSpace(storedName) || !StoredPattern.IsMatch(storedName))
            throw new FileNotFoundException("Không tìm thấy tệp bài nộp");
        return Path.Combine(_root, storedName);
    }
    public Stream OpenRead(string storedName) => File.OpenRead(PathFor(storedName));
    public void Delete(string storedName)
    {
        try { TryDelete(PathFor(storedName)); }
        catch (FileNotFoundException) { /* Không có tệp để xóa */ }
    }
    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException) { /* Giữ lỗi gốc */ }
        catch (UnauthorizedAccessException) { /* Giữ lỗi gốc */ }
    }
}
