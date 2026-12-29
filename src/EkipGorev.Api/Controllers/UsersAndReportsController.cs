using EkipGorev.Api.Contracts;
using EkipGorev.Api.Data;
using EkipGorev.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EkipGorev.Api.Controllers;

[ApiController]
[Route("api")]
public class UsersAndReportsController(AppDbContext db, ReportService reports) : ControllerBase
{
    [HttpGet("users")]
    public Task<List<UserResponse>> Users(CancellationToken ct) =>
        db.Users
            .OrderBy(u => u.Id)
            .Select(u => new UserResponse(u.Id, u.Username, u.Role))
            .ToListAsync(ct);

    [HttpGet("reports/workload")]
    public Task<List<WorkloadRow>> Workload(CancellationToken ct) => reports.GetWorkloadAsync(ct);
}
