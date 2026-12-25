using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.CourseModule.Abstracts;
using LMS.CoreApplicationServices.QuestionModule.Dtos;
using Microsoft.EntityFrameworkCore;
using LMS.Constants;
using LMS.CoreApplicationServices.QuestionModule.Abstracts;

namespace LMS.CoreApplicationServices.QuestionModule.Implements;
public sealed class QuestionService : IQuestionService
{
    private readonly LmsDbContext _db;
    private readonly ICourseService _courses;
    public QuestionService(LmsDbContext db, ICourseService courses) { _db = db; _courses = courses; }
    public static QuestionDto Map(Question q) => new(q.Id, q.CourseId, q.TopicId, q.MaterialId, q.Content, q.Explanation, q.Status, q.Source, q.Options.OrderBy(o => o.Id).Select(o => new OptionDisplay(o.Id, o.Content, o.IsCorrect)).ToList(),
        q.Difficulty, q.SourceChunkIndex, q.SourceStartCharacter, q.SourceEndCharacter, q.Type, q.CategoryId);
    private static string? ValidateDifficulty(string? difficulty)
    {
        if (string.IsNullOrWhiteSpace(difficulty)) return null;
        if (difficulty is not ("Easy" or "Medium" or "Hard")) throw new AppException(400, "Độ khó phải là Easy, Medium hoặc Hard");
        return difficulty;
    }
    public async Task<List<QuestionDto>> ListAsync(int courseId, int lecturerId, CancellationToken ct)
    {
        await _courses.RequireOwnerAsync(courseId, lecturerId, ct);
        return (await _db.Questions.AsNoTracking().Include(x => x.Options).Where(x => x.CourseId == courseId).OrderByDescending(x => x.Id).ToListAsync(ct)).Select(Map).ToList();
    }
    /// <summary>Single: 4 phương án, đúng 1 đáp án. Multi: 4–6 phương án, ít nhất 2 đáp án đúng và 1 sai. TrueFalse: 2 phương án, 1 đúng.</summary>
    public static void ValidateOptions(string content, string? explanation, List<OptionInput>? options, string? type = QuestionType.Single)
    {
        type ??= QuestionType.Single;
        if (!QuestionType.IsValid(type)) throw new AppException(400, "Loại câu hỏi chỉ nhận Single, Multi hoặc TrueFalse");
        var basic = !string.IsNullOrWhiteSpace(content) && content.Trim().Length <= 4000 && (explanation?.Length ?? 0) <= 4000 &&
            options is not null && options.All(o => o is not null && !string.IsNullOrWhiteSpace(o.Content) && o.Content.Trim().Length <= 2000) &&
            options.Select(o => o.Content.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() == options.Count;
        switch (type)
        {
            case QuestionType.Multi:
                if (!basic || options!.Count is < 4 or > 6 || options.Count(o => o.IsCorrect) < 2 || options.All(o => o.IsCorrect))
                    throw new AppException(400, "Câu nhiều đáp án cần 4–6 lựa chọn khác nhau, ít nhất 2 đáp án đúng và 1 đáp án sai");
                break;
            case QuestionType.TrueFalse:
                if (!basic || options!.Count != 2 || options.Count(o => o.IsCorrect) != 1)
                    throw new AppException(400, "Câu Đúng/Sai cần đúng 2 lựa chọn và một đáp án đúng");
                break;
            default:
                if (!basic || options!.Count != 4 || options.Count(o => o.IsCorrect) != 1)
                    throw new AppException(400, "Cần nội dung, 4 lựa chọn không rỗng và đúng một đáp án");
                break;
        }
    }
    /// <summary>Kiểm tra câu đã lưu trước khi đưa vào Quiz hoặc chấm điểm.</summary>
    public static bool IsValidStored(Question q)
    {
        try { ValidateOptions(q.Content, q.Explanation, q.Options.Select(o => new OptionInput(o.Content, o.IsCorrect)).ToList(), q.Type); return true; }
        catch (AppException) { return false; }
    }
    private async Task<int?> ValidateCategoryAsync(int courseId, int? categoryId, CancellationToken ct)
    {
        if (categoryId is int id && !await _db.QuestionCategories.AnyAsync(c => c.Id == id && c.CourseId == courseId, ct))
            throw new AppException(400, "Danh mục không thuộc khóa học");
        return categoryId;
    }
    public async Task<QuestionDto> CreateAsync(int lecturerId, QuestionCreateRequest request, CancellationToken ct)
    {
        await _courses.RequireOwnerAsync(request.CourseId, lecturerId, ct);
        if (!await _db.Topics.AnyAsync(t => t.Id == request.TopicId && t.CourseId == request.CourseId, ct))
            throw new AppException(400, "Topic không thuộc Course");
        ValidateOptions(request.Content, request.Explanation, request.Options, request.Type);
        var q = new Question
        {
            CourseId = request.CourseId, TopicId = request.TopicId, Type = request.Type ?? QuestionType.Single,
            CategoryId = await ValidateCategoryAsync(request.CourseId, request.CategoryId, ct),
            Content = request.Content.Trim(), Explanation = request.Explanation?.Trim() ?? "",
            Source = QuestionSource.Manual, Status = QuestionStatus.Draft, Difficulty = ValidateDifficulty(request.Difficulty),
            Options = request.Options.Select(o => new AnswerOption { Content = o.Content.Trim(), IsCorrect = o.IsCorrect }).ToList()
        };
        _db.Questions.Add(q);
        await _db.SaveChangesAsync(ct);
        return Map(q);
    }
    public async Task<QuestionDto> EditAsync(int id, int lecturerId, QuestionEditRequest request, CancellationToken ct)
    {
        var q = await _db.Questions.Include(x => x.Options).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new AppException(404, "Không tìm thấy câu hỏi");
        await _courses.RequireOwnerAsync(q.CourseId, lecturerId, ct);
        if (q.Status != QuestionStatus.Draft) throw new AppException(409, "Chỉ chỉnh sửa Question Draft");
        if (await _db.QuizQuestions.AnyAsync(qq => qq.QuestionId == id, ct) || await _db.StudentAnswers.AnyAsync(a => a.QuestionId == id, ct))
            throw new AppException(409, "Không sửa câu hỏi đã dùng trong Quiz; hãy tạo câu hỏi mới");
        var type = request.Type ?? q.Type;
        ValidateOptions(request.Content, request.Explanation, request.Options, type);
        q.Type = type;
        if (request.CategoryId is not null) q.CategoryId = await ValidateCategoryAsync(q.CourseId, request.CategoryId, ct);
        q.Content = request.Content.Trim(); q.Explanation = request.Explanation?.Trim() ?? "";
        if (request.Difficulty is not null) q.Difficulty = ValidateDifficulty(request.Difficulty);
        _db.AnswerOptions.RemoveRange(q.Options);
        q.Options = request.Options.Select(o => new AnswerOption { Content = o.Content.Trim(), IsCorrect = o.IsCorrect }).ToList();
        // Child-only changes must still check the parent's original Draft status atomically.
        _db.Entry(q).Property(x => x.Status).IsModified = true;
        await _db.SaveChangesAsync(ct);
        return Map(q);
    }
    public async Task<QuestionDto> ApproveAsync(int id, int lecturerId, CancellationToken ct)
    {
        var q = await _db.Questions.Include(x => x.Options).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new AppException(404, "Không tìm thấy câu hỏi");
        await _courses.RequireOwnerAsync(q.CourseId, lecturerId, ct);
        if (q.Status != QuestionStatus.Draft) throw new AppException(409, "Question đã duyệt hoặc không còn Draft");
        ValidateOptions(q.Content, q.Explanation, q.Options.Select(o => new OptionInput(o.Content, o.IsCorrect)).ToList(), q.Type);
        q.Status = QuestionStatus.Approved; await _db.SaveChangesAsync(ct);
        return Map(q);
    }
    public async Task<QuestionDto> RejectAsync(int id, int lecturerId, CancellationToken ct)
    {
        var q = await _db.Questions.Include(x => x.Options).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new AppException(404, "Không tìm thấy câu hỏi");
        await _courses.RequireOwnerAsync(q.CourseId, lecturerId, ct);
        // Chỉ loại câu Draft: câu Draft chưa thể nằm trong Quiz nên không ảnh hưởng bài nộp. Không xóa cứng để giữ nguồn gốc AI.
        if (q.Status != QuestionStatus.Draft) throw new AppException(409, "Chỉ loại được Question Draft");
        q.Status = QuestionStatus.Rejected; await _db.SaveChangesAsync(ct);
        return Map(q);
    }
    private static Question Copy(Question source, int courseId, int topicId, int? categoryId) => new()
    {
        CourseId = courseId, TopicId = topicId, Content = source.Content, Explanation = source.Explanation, Type = source.Type,
        Source = QuestionSource.Manual, Status = QuestionStatus.Draft, Difficulty = source.Difficulty, CategoryId = categoryId,
        Options = source.Options.OrderBy(o => o.Id).Select(o => new AnswerOption { Content = o.Content, IsCorrect = o.IsCorrect }).ToList()
    };
    public async Task<QuestionDto> DuplicateAsync(int id, int lecturerId, CancellationToken ct)
    {
        var q = await _db.Questions.AsNoTracking().Include(x => x.Options).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new AppException(404, "Không tìm thấy câu hỏi");
        await _courses.RequireOwnerAsync(q.CourseId, lecturerId, ct);
        // Bản sao luôn là Draft nhập tay để giảng viên sửa rồi duyệt lại; giữ chủ đề, loại câu và danh mục.
        var copy = Copy(q, q.CourseId, q.TopicId, q.CategoryId);
        copy.Content = q.Content.Length > 3990 ? q.Content : q.Content + " (bản sao)";
        _db.Questions.Add(copy);
        await _db.SaveChangesAsync(ct);
        return Map(copy);
    }
    public async Task<QuestionDto> AssignCategoryAsync(int id, int lecturerId, CategoryAssignRequest request, CancellationToken ct)
    {
        var q = await _db.Questions.Include(x => x.Options).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new AppException(404, "Không tìm thấy câu hỏi");
        await _courses.RequireOwnerAsync(q.CourseId, lecturerId, ct);
        q.CategoryId = await ValidateCategoryAsync(q.CourseId, request.CategoryId, ct);
        await _db.SaveChangesAsync(ct);
        return Map(q);
    }
    public async Task<List<QuestionDto>> ImportAsync(int courseId, int lecturerId, QuestionImportRequest request, CancellationToken ct)
    {
        await _courses.RequireOwnerAsync(courseId, lecturerId, ct);
        if (!await _db.Topics.AnyAsync(t => t.Id == request.TopicId && t.CourseId == courseId, ct)) throw new AppException(400, "Topic không thuộc Course");
        var ids = (request.QuestionIds ?? new List<int>()).Distinct().ToList();
        if (ids.Count is < 1 or > 200) throw new AppException(400, "Chọn từ 1 đến 200 câu hỏi");
        var sources = await _db.Questions.AsNoTracking().Include(x => x.Options).Include(x => x.Course)
            .Where(x => ids.Contains(x.Id)).ToListAsync(ct);
        if (sources.Count != ids.Count || sources.Any(x => x.Course.LecturerId != lecturerId || x.Status == QuestionStatus.Rejected))
            throw new AppException(403, "Chỉ dùng lại câu hỏi chưa bị loại trong các khóa học bạn phụ trách");
        var copies = sources.OrderBy(x => x.Id).Select(x => Copy(x, courseId, request.TopicId, null)).ToList();
        _db.Questions.AddRange(copies);
        await _db.SaveChangesAsync(ct);
        return copies.Select(Map).ToList();
    }
    public async Task<List<CategoryDto>> CategoriesAsync(int courseId, int lecturerId, CancellationToken ct)
    {
        await _courses.RequireOwnerAsync(courseId, lecturerId, ct);
        return await _db.QuestionCategories.AsNoTracking().Where(c => c.CourseId == courseId).OrderBy(c => c.Name)
            .Select(c => new CategoryDto(c.Id, c.CourseId, c.Name, _db.Questions.Count(q => q.CategoryId == c.Id))).ToListAsync(ct);
    }
    public async Task<CategoryDto> CreateCategoryAsync(int courseId, int lecturerId, CategoryRequest request, CancellationToken ct)
    {
        await _courses.RequireOwnerAsync(courseId, lecturerId, ct);
        var name = request.Name?.Trim() ?? "";
        if (name.Length is < 1 or > 100) throw new AppException(400, "Tên danh mục từ 1 đến 100 ký tự");
        if (await _db.QuestionCategories.AnyAsync(c => c.CourseId == courseId && c.Name == name, ct)) throw new AppException(409, "Danh mục đã tồn tại");
        var category = new QuestionCategory { CourseId = courseId, Name = name };
        _db.QuestionCategories.Add(category);
        await _db.SaveChangesAsync(ct);
        return new(category.Id, courseId, name, 0);
    }
    public async Task DeleteCategoryAsync(int categoryId, int lecturerId, CancellationToken ct)
    {
        var category = await _db.QuestionCategories.SingleOrDefaultAsync(c => c.Id == categoryId, ct) ?? throw new AppException(404, "Không tìm thấy danh mục");
        await _courses.RequireOwnerAsync(category.CourseId, lecturerId, ct);
        // Xóa danh mục không xóa câu hỏi: câu trong danh mục chuyển về "Chưa phân loại".
        foreach (var q in await _db.Questions.Where(q => q.CategoryId == categoryId).ToListAsync(ct)) q.CategoryId = null;
        _db.QuestionCategories.Remove(category);
        await _db.SaveChangesAsync(ct);
    }
}
