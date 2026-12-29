using LMS.CoreApplicationServices.SystemReportModule.Dtos;
namespace LMS.CoreApplicationServices.SystemReportModule.Abstracts;
public interface ISystemReportService
{
    Task<SystemOverviewDto> OverviewAsync(CancellationToken ct);
    /// <summary>action: mã thao tác cụ thể (Login.Failed) hoặc tiền tố nhóm (Login, User, Course...). from/to: ngày Việt Nam, to tính hết ngày.</summary>
    Task<AuditLogPage> AuditAsync(string? actor, string? action, DateTime? from, DateTime? to, int page, int pageSize, CancellationToken ct);
}
