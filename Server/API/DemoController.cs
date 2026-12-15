using System.Security.Claims;
using System.Text;
using Mavio.Flow.Application;
using Mavio.Flow.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Mavio.Flow.API;

[ApiController]
[Route("api")]
[Authorize(Policy = "Demo")]
public sealed class DemoController(WorkspaceService service) : ControllerBase
{
    private Guid WorkspaceId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpPost("demo")]
    [AllowAnonymous]
    [EnableRateLimiting("start-demo")]
    public async Task<IActionResult> Start(CancellationToken ct)
    {
        if (User.IsInRole("Demo") && Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var current) &&
            await service.Read(current, ct) is { } existing)
            return Ok(existing.View());

        var workspace = await service.Start(ct);
        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, workspace.Id.ToString()),
            new Claim(ClaimTypes.Role, "Demo")
        ], CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identity));
        return Ok(workspace.State.View());
    }

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct) => ResponseFor(await service.Read(WorkspaceId, ct));

    [HttpPost("demo/reset")]
    public async Task<IActionResult> Reset(CancellationToken ct) => ResponseFor(await service.Reset(WorkspaceId, ct));

    [HttpPost("actions/{command}")]
    public async Task<IActionResult> Apply(string command, Dictionary<string, string> fields, CancellationToken ct) =>
        ResponseFor(await service.Update(WorkspaceId, command, fields, ct));

    [HttpGet("reports/export.csv")]
    public async Task<IActionResult> Export(CancellationToken ct)
    {
        var state = await service.Read(WorkspaceId, ct);
        return state is null ? Unauthorized() : File(Encoding.UTF8.GetBytes(state.Export()), "text/csv; charset=utf-8", "mavio-flow-report.csv");
    }

    private IActionResult ResponseFor(WorkspaceState? state) => state is null ? Unauthorized() : Ok(state.View());
}
