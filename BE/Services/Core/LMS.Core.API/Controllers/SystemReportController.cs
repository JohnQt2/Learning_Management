using LMS.Constants;
using LMS.CoreApplicationServices.SystemReportModule.Abstracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace LMS.Core.API.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = Roles.Admin)]
public sealed class SystemReportController : ControllerBase
{
    private readonly ISystemReportService _service;
    public SystemReportController(ISystemReportService service) => _service = service;
    [HttpGet("overview")]
    public async Task<IActionResult> Overview(CancellationToken ct) => Ok(await _service.OverviewAsync(ct));
    [HttpGet("audit")]
    public async Task<IActionResult> Audit([FromQuery] string? actor = null, [FromQuery] string? action = null,
        [FromQuery] DateTime? from = null, [FromQuery] DateTime? to = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
        => Ok(await _service.AuditAsync(actor, action, from, to, page, pageSize, ct));
}
