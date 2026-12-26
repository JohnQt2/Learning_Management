using LMS.Constants;
using LMS.Core.Domain.Entities;
using LMS.Core.Infrastructure.Persistence;
using LMS.CoreApplicationServices.Common;
using LMS.CoreApplicationServices.CourseCategoryModule.Abstracts;
using LMS.CoreApplicationServices.CourseCategoryModule.Dtos;
using Microsoft.EntityFrameworkCore;

namespace LMS.CoreApplicationServices.CourseCategoryModule.Implements;

/// <summary>
/// Danh mục nhóm chuyên môn quản lý tập trung. Khóa học lưu tên nhóm (Course.Category) nên khi đổi tên,
/// mọi khóa học đang dùng tên cũ được cập nhật theo; không xóa được nhóm còn khóa học.
/// </summary>
public sealed class CourseCategoryService : ICourseCategoryService
{
    private readonly LmsDbContext _db;
    public CourseCategoryService(LmsDbContext db) => _db = db;

    private async Task<string> ActorAsync(int actorId, CancellationToken ct)
        => AuditTrail.NameOf(await _db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == actorId, ct));

    private async Task<CourseCategoryDto> DtoAsync(CourseCategory c, CancellationToken ct)
        => new(c.Id, c.Name, c.Description, c.SortOrder, await _db.Courses.CountAsync(x => x.Category == c.Name && x.DeletedAt == null, ct));

    public async Task<List<CourseCategoryDto>> ListAsync(CancellationToken ct)
    {
        var counts = await _db.Courses.AsNoTracking().Where(c => c.DeletedAt == null && c.Category != "")
            .GroupBy(c => c.Category).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var items = await _db.CourseCategories.AsNoTracking().OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync(ct);
        return items.Select(c => new CourseCategoryDto(c.Id, c.Name, c.Description, c.SortOrder, counts.GetValueOrDefault(c.Name))).ToList();
    }

    private static (string Name, string Description) Validate(CourseCategoryRequest request)
    {
        var name = string.Join(' ', (request.Name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (name.Length is < 2 or > 150) throw new AppException(400, "Tên nhóm chuyên môn cần 2–150 ký tự");
        var description = request.Description?.Trim() ?? "";
        if (description.Length > 500) throw new AppException(400, "Mô tả tối đa 500 ký tự");
        return (name, description);
    }

    public async Task<CourseCategoryDto> CreateAsync(int actorId, CourseCategoryRequest request, CancellationToken ct)
    {
        var (name, description) = Validate(request);
        if (await _db.CourseCategories.AnyAsync(c => c.Name == name, ct)) throw new AppException(409, "Nhóm chuyên môn đã tồn tại");
        var sort = request.SortOrder ?? ((await _db.CourseCategories.MaxAsync(c => (int?)c.SortOrder, ct)) ?? 0) + 1;
        var category = new CourseCategory { Name = name, Description = description, SortOrder = sort };
        _db.CourseCategories.Add(category);
        AuditTrail.Add(_db, actorId, await ActorAsync(actorId, ct), AuditAction.CategoryCreate, "Category", null, name);
        await _db.SaveChangesAsync(ct);
        return await DtoAsync(category, ct);
    }

    public async Task<CourseCategoryDto> UpdateAsync(int actorId, int id, CourseCategoryRequest request, CancellationToken ct)
    {
        var category = await _db.CourseCategories.SingleOrDefaultAsync(c => c.Id == id, ct) ?? throw new AppException(404, "Không tìm thấy nhóm chuyên môn");
        var (name, description) = Validate(request);
        if (name != category.Name)
        {
            if (await _db.CourseCategories.AnyAsync(c => c.Name == name && c.Id != id, ct)) throw new AppException(409, "Nhóm chuyên môn đã tồn tại");
            var old = category.Name;
            // Đổi tên: các khóa học (kể cả đang ở thùng rác) theo tên mới.
            foreach (var course in await _db.Courses.Where(c => c.Category == old).ToListAsync(ct)) course.Category = name;
            AuditTrail.Add(_db, actorId, await ActorAsync(actorId, ct), AuditAction.CategoryUpdate, "Category", id, $"{old} → {name}");
            category.Name = name;
        }
        else AuditTrail.Add(_db, actorId, await ActorAsync(actorId, ct), AuditAction.CategoryUpdate, "Category", id, name);
        category.Description = description;
        if (request.SortOrder is int sort) category.SortOrder = sort;
        await _db.SaveChangesAsync(ct);
        return await DtoAsync(category, ct);
    }

    public async Task DeleteAsync(int actorId, int id, CancellationToken ct)
    {
        var category = await _db.CourseCategories.SingleOrDefaultAsync(c => c.Id == id, ct) ?? throw new AppException(404, "Không tìm thấy nhóm chuyên môn");
        var used = await _db.Courses.CountAsync(c => c.Category == category.Name, ct);
        if (used > 0) throw new AppException(409, $"Còn {used} khóa học thuộc nhóm này (kể cả trong thùng rác); chuyển chúng sang nhóm khác trước");
        _db.CourseCategories.Remove(category);
        AuditTrail.Add(_db, actorId, await ActorAsync(actorId, ct), AuditAction.CategoryDelete, "Category", id, category.Name);
        await _db.SaveChangesAsync(ct);
    }
}
