namespace LMS.CoreApplicationServices.CourseCategoryModule.Dtos;
public record CourseCategoryDto(int Id, string Name, string Description, int SortOrder, int CourseCount);
public record CourseCategoryRequest(string Name, string? Description = null, int? SortOrder = null);
