using LoanDesk.Api.Auth;
using LoanDesk.Application.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoanDesk.Api.Dashboard;

/// <summary>US-13: counts by status and average processing times, for Loan Officers and Approvers.</summary>
[ApiController]
[Route("api/dashboard")]
[Authorize(Policy = Policies.Staff)]
public sealed class DashboardController(IDashboardQueries queries) : ControllerBase
{
    [HttpGet]
    public Task<DashboardResponse> Get(CancellationToken ct) => queries.GetAsync(ct);
}
