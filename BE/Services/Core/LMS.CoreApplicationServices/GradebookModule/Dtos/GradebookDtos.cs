namespace LMS.CoreApplicationServices.GradebookModule.Dtos;
/// <summary>Một cột điểm: Quiz đã phát hành hoặc bài tập. Weight theo %, tổng các cột = 100.</summary>
public record GradeColumnDto(string SourceType, int SourceId, string Title, decimal Weight, decimal MaxGrade);
/// <summary>Điểm từng cột quy về thang 10 (null = chưa có điểm). Total tính trên thang 10, cột chưa có điểm tính 0.</summary>
public record GradeRowDto(int StudentId, string StudentName, string Username, List<decimal?> Scores, decimal Total);
public record GradebookDto(int CourseId, string CourseCode, string CourseTitle, List<GradeColumnDto> Columns, List<GradeRowDto> Rows, bool CustomWeights);
public record GradeWeightItem(string SourceType, int SourceId, decimal Weight);
public record GradeWeightsRequest(List<GradeWeightItem> Items);
