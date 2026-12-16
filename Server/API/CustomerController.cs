using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using Mavio.Flow.Application;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Mavio.Flow.API;

public sealed record CustomerEmailRequest([Required, EmailAddress, MaxLength(254)] string Email);
public sealed record CustomerCredentials([Required, EmailAddress, MaxLength(254)] string Email,
    [Required, StringLength(128, MinimumLength = 12)] string Password);
public sealed record CustomerActionRequest([Required, EmailAddress, MaxLength(254)] string Email,
    [Required, StringLength(128, MinimumLength = 12)] string Password,
    [Required, RegularExpression("[0-9A-F]{64}")] string Code);
public sealed record OrganizationRequest([Required, StringLength(120)] string Name);
public sealed record AcceptanceRequest([Required, RegularExpression("[0-9A-F]{64}")] string Code);

[ApiController]
[Route("api/customer")]
[Authorize(AuthenticationSchemes = Scheme, Roles = "Customer")]
public sealed class CustomerController(ICustomerRepository accounts, IOrganizationRepository organizations,
    IInvitationRepository invitations, IPasswordHasher<CustomerAccount> passwords, ICustomerEmail email,
    TimeProvider time, IConfiguration configuration) : ControllerBase
{
    public const string Scheme = "Customer";
    public const string SessionVersionClaim = "customer_session_version";
    private Guid CustomerId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("session")]
    public IActionResult Session() => Ok(new CustomerSummary(CustomerId, User.FindFirstValue(ClaimTypes.Email)!));

    [HttpPost("signup")]
    [AllowAnonymous]
    [EnableRateLimiting("customer-auth")]
    public Task<IActionResult> Signup(CustomerEmailRequest request, CancellationToken ct) =>
        RequestCode(request.Email, reset: false, ct);

    [HttpPost("password/reset/request")]
    [AllowAnonymous]
    [EnableRateLimiting("customer-auth")]
    public Task<IActionResult> RequestPasswordReset(CustomerEmailRequest request, CancellationToken ct) =>
        RequestCode(request.Email, reset: true, ct);

    [HttpPost("verify")]
    [AllowAnonymous]
    [EnableRateLimiting("customer-auth")]
    public Task<IActionResult> Verify(CustomerActionRequest request, CancellationToken ct) =>
        CompleteCode(request, reset: false, ct);

    [HttpPost("password/reset")]
    [AllowAnonymous]
    [EnableRateLimiting("customer-auth")]
    public Task<IActionResult> ResetPassword(CustomerActionRequest request, CancellationToken ct) =>
        CompleteCode(request, reset: true, ct);

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("customer-auth")]
    public async Task<IActionResult> Login(CustomerCredentials request, CancellationToken ct)
    {
        var account = await accounts.Find(Normalize(request.Email), ct);
        return account is { EmailVerified: true } &&
            passwords.VerifyHashedPassword(account, account.PasswordHash, request.Password) != PasswordVerificationResult.Failed
            ? await StartSession(account) : Unauthorized();
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(Scheme);
        return NoContent();
    }

    [HttpGet("organizations")]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await organizations.ListForMember(CustomerId, ct));

    [HttpPost("organizations")]
    public async Task<IActionResult> Create(OrganizationRequest request, CancellationToken ct) =>
        Ok(await organizations.Create(CustomerId, request.Name, ct));

    [HttpPost("organizations/{organizationId:guid}/invitations")]
    [EnableRateLimiting("customer-invite")]
    public async Task<IActionResult> Invite(Guid organizationId, CustomerEmailRequest request, CancellationToken ct)
    {
        var code = NewCode();
        var expires = time.GetUtcNow().AddDays(2);
        if (!await invitations.Issue(CustomerId, organizationId, Normalize(request.Email), Hash(code), expires, ct))
            return NotFound();
        var delivered = await SendCode(request.Email, "MAVIO Flow organization invitation",
            "Sign in with this email address to accept your invitation. The code expires in 48 hours.",
            code, "invite", ct);
        return delivered ? Accepted() : Problem(statusCode: 503, title: "Invitation email could not be sent. Try again.");
    }

    [HttpPost("invitations/accept")]
    [EnableRateLimiting("customer-invite")]
    public async Task<IActionResult> Accept(AcceptanceRequest request, CancellationToken ct) =>
        await invitations.Accept(CustomerId, Hash(request.Code), time.GetUtcNow(), ct) is { } organization
            ? Ok(organization) : NotFound();

    private async Task<IActionResult> RequestCode(string address, bool reset, CancellationToken ct)
    {
        var code = NewCode();
        var hash = Hash(code);
        var normalized = Normalize(address);
        var expires = time.GetUtcNow().AddMinutes(30);
        var issued = reset
            ? await accounts.IssuePasswordReset(normalized, hash, expires, ct)
            : await accounts.IssueVerification(normalized, hash, expires, ct);
        if (issued)
        {
            await SendCode(address, reset ? "Reset your MAVIO Flow password" : "Verify your MAVIO Flow email",
                reset ? "Use this code to reset your password." : "Use this code to verify your email and choose your password.",
                code, reset ? "reset" : "verify", ct);
        }
        return Accepted();
    }

    private async Task<IActionResult> CompleteCode(CustomerActionRequest request, bool reset, CancellationToken ct)
    {
        var normalized = Normalize(request.Email);
        var account = await accounts.Find(normalized, ct);
        if (account is null || !await accounts.CompleteAction(normalized, Hash(request.Code), reset,
            passwords.HashPassword(account, request.Password), time.GetUtcNow(), ct))
            return BadRequest(new ProblemDetails { Title = "The code is invalid or expired." });
        await HttpContext.SignOutAsync(Scheme);
        return NoContent();
    }

    private Task<bool> SendCode(string address, string subject, string instructions, string code, string action, CancellationToken ct)
    {
        var origin = configuration["Customer:PublicOrigin"]!.TrimEnd('/');
        return email.Send(address.Trim(), subject, $"{instructions}\n\n{code}\n\n{origin}/customer#{action}", ct);
    }

    private async Task<IActionResult> StartSession(CustomerAccount account)
    {
        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, account.Id.ToString()),
            new Claim(ClaimTypes.Email, account.Email),
            new Claim(ClaimTypes.Role, "Customer"),
            new Claim(SessionVersionClaim, account.SessionVersion.ToString())
        ], Scheme);
        await HttpContext.SignInAsync(Scheme, new ClaimsPrincipal(identity));
        return Ok(new CustomerSummary(account.Id, account.Email));
    }

    private static string Normalize(string address) => address.Trim().ToUpperInvariant();
    private static string NewCode() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private static string Hash(string code) => Convert.ToHexString(SHA256.HashData(Convert.FromHexString(code)));
}
