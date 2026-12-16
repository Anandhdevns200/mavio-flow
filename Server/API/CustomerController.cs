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

public sealed record CustomerCredentials([Required, EmailAddress, MaxLength(254)] string Email,
    [Required, StringLength(128, MinimumLength = 12)] string Password);
public sealed record OrganizationRequest([Required, StringLength(120)] string Name);
public sealed record InvitationRequest([Required, EmailAddress, MaxLength(254)] string Email);
public sealed record AcceptanceRequest([Required, RegularExpression("[0-9A-F]{64}")] string Code);

[ApiController]
[Route("api/customer")]
[Authorize(AuthenticationSchemes = Scheme, Roles = "Customer")]
public sealed class CustomerController(ICustomerRepository accounts, IOrganizationRepository organizations,
    IInvitationRepository invitations, IPasswordHasher<CustomerAccount> passwords, TimeProvider time) : ControllerBase
{
    public const string Scheme = "Customer";
    private Guid CustomerId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("session")]
    public IActionResult Session() => Ok(new CustomerSummary(CustomerId, User.FindFirstValue(ClaimTypes.Email)!));

    [HttpPost("signup")]
    [AllowAnonymous]
    [EnableRateLimiting("customer-auth")]
    public async Task<IActionResult> Signup(CustomerCredentials request, CancellationToken ct)
    {
        var account = new CustomerAccount(Guid.NewGuid(), Normalize(request.Email), "");
        account = account with { PasswordHash = passwords.HashPassword(account, request.Password) };
        if (!await accounts.Add(account, ct))
            return Conflict(new ProblemDetails { Title = "An account already exists for this email." });
        return await StartSession(account);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("customer-auth")]
    public async Task<IActionResult> Login(CustomerCredentials request, CancellationToken ct)
    {
        var account = await accounts.Find(Normalize(request.Email), ct);
        return account is not null &&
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
    public async Task<IActionResult> Invite(Guid organizationId, InvitationRequest request, CancellationToken ct)
    {
        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var email = Normalize(request.Email);
        var expires = time.GetUtcNow().AddDays(2);
        return await invitations.Issue(CustomerId, organizationId, email, Hash(code), expires, ct)
            ? Ok(new EmployeeInvitation(organizationId, email, code, expires)) : NotFound();
    }

    [HttpPost("invitations/accept")]
    [EnableRateLimiting("customer-invite")]
    public async Task<IActionResult> Accept(AcceptanceRequest request, CancellationToken ct) =>
        await invitations.Accept(CustomerId, Hash(request.Code), time.GetUtcNow(), ct) is { } organization
            ? Ok(organization) : NotFound();

    private async Task<IActionResult> StartSession(CustomerAccount account)
    {
        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, account.Id.ToString()),
            new Claim(ClaimTypes.Email, account.Email),
            new Claim(ClaimTypes.Role, "Customer")
        ], Scheme);
        await HttpContext.SignInAsync(Scheme, new ClaimsPrincipal(identity));
        return Ok(new CustomerSummary(account.Id, account.Email));
    }

    private static string Normalize(string email) => email.Trim().ToUpperInvariant();
    private static string Hash(string code) => Convert.ToHexString(SHA256.HashData(Convert.FromHexString(code)));
}
