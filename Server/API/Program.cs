using System.Security.Claims;
using Mavio.Flow.API;
using Microsoft.AspNetCore.Identity;
using System.Net;
using System.Threading.RateLimiting;
using Mavio.Flow.Application;
using Mavio.Flow.Domain;
using Mavio.Flow.Infrastructure;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("Product") ??
    throw new InvalidOperationException("Configure ConnectionStrings__Product.");
builder.Services.AddDbContext<ProductDb>(options => options.UseNpgsql(connection));
builder.Services.AddScoped<IWorkspaceRepository, WorkspaceStore>();
builder.Services.AddScoped<WorkspaceService>();
builder.Services.AddScoped<CustomerStore>();
builder.Services.AddScoped<ICustomerRepository>(services => services.GetRequiredService<CustomerStore>());
builder.Services.AddScoped<IInvitationRepository>(services => services.GetRequiredService<CustomerStore>());
builder.Services.AddScoped<IPasswordHasher<CustomerAccount>, PasswordHasher<CustomerAccount>>();
var customerEnabled = builder.Configuration.GetValue<bool>("Customer:Enabled");
if (customerEnabled)
{
    if (!Uri.TryCreate(builder.Configuration["Customer:PublicOrigin"], UriKind.Absolute, out var origin) ||
        origin.AbsolutePath != "/" || !string.IsNullOrEmpty(origin.Query + origin.Fragment + origin.UserInfo) ||
        (origin.Scheme != Uri.UriSchemeHttps && !(builder.Environment.IsDevelopment() && origin.IsLoopback && origin.Scheme == Uri.UriSchemeHttp)))
        throw new InvalidOperationException("Set Customer__PublicOrigin to the public HTTPS origin.");
    var pickup = builder.Configuration["Customer:Email:PickupDirectory"];
    if (builder.Environment.IsDevelopment() && !string.IsNullOrWhiteSpace(pickup))
    {
        builder.Services.AddSingleton<ICustomerEmail>(new PickupCustomerEmail(pickup));
    }
    else
    {
        var from = builder.Configuration["Customer:Email:From"];
        var apiKey = builder.Configuration["Customer:Email:ApiKey"];
        if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("Configure the customer email sender and API key.");
        builder.Services.AddHttpClient("customer-email", client => client.Timeout = TimeSpan.FromSeconds(10));
        builder.Services.AddScoped<ICustomerEmail>(services => new CustomerEmail(
            services.GetRequiredService<IHttpClientFactory>().CreateClient("customer-email"), from, apiKey,
            message => services.GetRequiredService<ILogger<CustomerEmail>>().LogWarning("{EmailDeliveryFailure}", message)));
    }
}
builder.Services.AddScoped<IOrganizationRepository, OrganizationStore>();
builder.Services.AddScoped<IStaffRepository, StaffStore>();
builder.Services.AddScoped<IPasswordHasher<StaffAccount>, PasswordHasher<StaffAccount>>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Cookie.Name = "Mavio.Flow.Demo";
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(12);
    options.SlidingExpiration = false;
    options.Events.OnValidatePrincipal = async context =>
    {
        if (context.Principal?.IsInRole("Demo") == true) return;
        var scope = context.HttpContext.RequestServices;
        if (!scope.GetRequiredService<IConfiguration>().GetValue<bool>("Staff:Enabled") ||
            !Guid.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
            await scope.GetRequiredService<IStaffRepository>().Find(id, context.HttpContext.RequestAborted) is not { Enabled: true } staff ||
            !context.Principal.IsInRole(staff.Role))
            context.RejectPrincipal();
    };
    options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; };
    options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; };
});
builder.Services.AddAuthentication().AddCookie(CustomerController.Scheme, options =>
{
    options.Cookie.Name = "Mavio.Flow.Customer";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = false;
    options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; };
    options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; };
    options.Events.OnValidatePrincipal = async context =>
    {
        if (!Guid.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
            !Guid.TryParse(context.Principal?.FindFirstValue(CustomerController.SessionVersionClaim), out var version) ||
            !await context.HttpContext.RequestServices.GetRequiredService<ICustomerRepository>()
                .HasSession(id, version, context.HttpContext.RequestAborted))
            context.RejectPrincipal();
    };
});
builder.Services.AddAuthorization(options => options.AddPolicy("Demo", policy => policy.RequireRole("Demo")));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("customer-auth", context => RateLimitPartition.GetFixedWindowLimiter(
        (context.Connection.RemoteIpAddress, context.Request.Path.Value?.ToUpperInvariant()),
        _ => new FixedWindowRateLimiterOptions { Window = TimeSpan.FromMinutes(5), PermitLimit = 12 }));
    options.AddPolicy("customer-invite", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { Window = TimeSpan.FromMinutes(5), PermitLimit = 30 }));
    options.AddPolicy("staff-login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { Window = TimeSpan.FromMinutes(5), PermitLimit = 8 }));
    options.AddPolicy("start-demo", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { Window = TimeSpan.FromMinutes(5), PermitLimit = 12 }));
});

var app = builder.Build();
if (app.Configuration.GetValue<bool>("TrustRenderIngress"))
{
    var forwarded = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto };
    forwarded.KnownIPNetworks.Clear();
    forwarded.KnownProxies.Clear();
    app.UseForwardedHeaders(forwarded);
}
app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is ProductConflict ? 409 : 500,
    ExceptionHandler = context =>
    {
        var exception = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
        return Results.Problem(statusCode: exception is ProductConflict ? 409 : 500,
            detail: exception is ProductConflict ? exception.Message : null).ExecuteAsync(context);
    }
});
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.Headers.CacheControl = "no-store";
        if (context.Request.Path.StartsWithSegments("/api/customer") &&
            !customerEnabled)
        {
            context.Response.StatusCode = 404;
            return;
        }
        if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method) &&
            (context.Request.Headers["X-Product-Request"] != "1" || context.Request.Headers["Sec-Fetch-Site"] == "cross-site"))
        {
            context.Response.StatusCode = 403;
            return;
        }
    }
    await next(context);
});
if (app.Environment.WebRootFileProvider.GetFileInfo("index.html").Exists)
{
    app.UseDefaultFiles();
    app.UseStaticFiles();
    app.MapFallback((HttpContext context) => context.Request.Path.StartsWithSegments("/api")
        ? Results.NotFound() : Results.File(Path.Combine(app.Environment.WebRootPath, "index.html"), "text/html"));
}
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapOpenApi();
app.MapGet("/docs", () => Results.Content("""
    <!doctype html><html lang="en"><meta charset="utf-8"><title>Inventory API</title>
    <link rel="stylesheet" href="https://cdn.jsdelivr.net/npm/swagger-ui-dist@5.19.0/swagger-ui.css">
    <div id="swagger-ui"></div>
    <script src="https://cdn.jsdelivr.net/npm/swagger-ui-dist@5.19.0/swagger-ui-bundle.js"></script>
    <script>SwaggerUIBundle({url:'/openapi/v1.json',dom_id:'#swagger-ui'});</script></html>
    """, "text/html"));
app.MapControllers();
app.MapGet("/health", () => Results.Ok());
app.MapGet("/health/ready", async (ProductDb db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok() : Results.StatusCode((int)HttpStatusCode.ServiceUnavailable));
await using (var scope = app.Services.CreateAsyncScope())
{
    var services = scope.ServiceProvider;
    await services.GetRequiredService<ProductDb>().Database.MigrateAsync();
    if (app.Configuration.GetValue<bool>("Staff:Enabled"))
    {
        var repository = services.GetRequiredService<IStaffRepository>();
        var email = app.Configuration["Staff:BootstrapEmail"];
        if (!string.IsNullOrWhiteSpace(email) && await repository.Find(StaffController.Normalize(email), CancellationToken.None) is null)
        {
            var password = app.Configuration["Staff:BootstrapPassword"];
            if (password is null || password.Length < 12 || password.Length > 128)
                throw new InvalidOperationException("A bootstrap staff password must contain 12 to 128 characters.");
            var staff = new StaffAccount(Guid.NewGuid(), StaffController.Normalize(email), "", "StaffAdmin", true);
            var hasher = services.GetRequiredService<IPasswordHasher<StaffAccount>>();
            await repository.Add(staff with { PasswordHash = hasher.HashPassword(staff, password) }, CancellationToken.None);
        }
    }
}
await app.RunAsync();
