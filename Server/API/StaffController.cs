using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Mavio.Flow.Application;
using Mavio.Flow.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Mavio.Flow.API;

public record StaffLogin([EmailAddress, MaxLength(254)] string Email, [MaxLength(128)] string Password);
public record CreateStaff([EmailAddress, MaxLength(254)] string Email, [StringLength(128, MinimumLength = 12)] string Password, string Role);
public record StaffStatus(bool Enabled);

[ApiController]
[Route("api/staff")]
[Authorize(Roles = "StaffAdmin,StaffAuditor")]
public sealed class StaffController(IStaffRepository staff, IPasswordHasher<StaffAccount> passwords, IConfiguration config) : ControllerBase
{
    [HttpGet("available")]
    [AllowAnonymous]
    public IActionResult Available() => Ok(new { enabled = config.GetValue<bool>("Staff:Enabled") });

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("staff-login")]
    public async Task<IActionResult> Login(StaffLogin request, CancellationToken ct)
    {
        if (!config.GetValue<bool>("Staff:Enabled")) return NotFound();
        var account = await staff.Find(Normalize(request.Email), ct);
        if (account is not { Enabled: true } ||
            passwords.VerifyHashedPassword(account, account.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
            return Unauthorized();
        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, account.Id.ToString()),
            new Claim(ClaimTypes.Role, account.Role),
            new Claim(ClaimTypes.Email, account.Email)
        ], CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identity));
        return Ok(Summary(account));
    }

    [HttpGet("session")]
    public IActionResult Session() => Ok(new
    {
        id = User.FindFirstValue(ClaimTypes.NameIdentifier),
        email = User.FindFirstValue(ClaimTypes.Email),
        role = User.FindFirstValue(ClaimTypes.Role)
    });

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return NoContent();
    }

    [HttpGet("accounts")]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await staff.List(ct));

    [HttpPost("accounts")]
    [Authorize(Roles = "StaffAdmin")]
    public async Task<IActionResult> Create(CreateStaff request, CancellationToken ct)
    {
        if (request.Role is not ("StaffAdmin" or "StaffAuditor")) throw new ProductConflict("Choose a valid role.");
        var account = new StaffAccount(Guid.NewGuid(), Normalize(request.Email), "", request.Role, true);
        await staff.Add(account with { PasswordHash = passwords.HashPassword(account, request.Password) }, ct);
        return Ok(Summary(account));
    }

    [HttpPut("accounts/{id:guid}")]
    [Authorize(Roles = "StaffAdmin")]
    public async Task<IActionResult> Status(Guid id, StaffStatus request, CancellationToken ct)
    {
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) == id.ToString())
            throw new ProductConflict("You cannot disable your own account.");
        return await staff.SetEnabled(id, request.Enabled, ct) ? NoContent() : NotFound();
    }

    internal static string Normalize(string email) => email.Trim().ToUpperInvariant();
    private static StaffSummary Summary(StaffAccount account) => new(account.Id, account.Email, account.Role, account.Enabled);
}
