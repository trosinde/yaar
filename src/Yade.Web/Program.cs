using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Yade.Application;
using Yade.Web.Components;
using Yade.Web.Data;
using Yade.Web.Services;

// YADE Web (change add-web-client): one container, HTTPS with its own certificate, accounts with roles, projects with their
// own Azure DevOps user and API key. Logic lives in Yade.Application (decision 43); this project only shows and asks.
var builder = WebApplication.CreateBuilder(args);
var paths = builder.Configuration[WebPaths.DataVariable] is { Length: > 0 } configured ? new WebPaths(configured) : WebPaths.FromEnvironment();
Directory.CreateDirectory(paths.Root);

builder.Services.AddSingleton(paths);
builder.Services.AddSingleton(_ => new CertificateStore(paths.Tls, WebPaths.HostName()));
builder.Services.AddSingleton<SetupState>();
builder.Services.AddSingleton(new ConnectionCheckService());
builder.Services.AddSingleton<SecretBox>();
builder.Services.AddDbContext<WebDb>(options => options.UseSqlite($"Data Source={paths.Database}"));
builder.Services.AddDataProtection().SetApplicationName("Yade.Web").PersistKeysToFileSystem(new DirectoryInfo(paths.Keys));

builder.Services
    .AddIdentity<WebUser, IdentityRole>(options =>
    {
        options.Password.RequiredLength = 12;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireDigit = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;
        options.User.RequireUniqueEmail = false;
        options.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@";
        options.SignIn.RequireConfirmedAccount = false;
    })
    .AddEntityFrameworkStores<WebDb>()
    .AddClaimsPrincipalFactory<WebClaimsFactory>()
    .AddDefaultTokenProviders();

builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "yade-web";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
    options.SlidingExpiration = true;
    options.LoginPath = "/login";
    options.LogoutPath = "/logout";
    options.AccessDeniedPath = "/denied";
});
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<ProjectStore>();
builder.Services.AddScoped<ReviewBoard>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<WorkspaceFactory>();
builder.Services.AddSingleton<ReviewJobs>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<ReviewJobs>());
builder.Services.AddSingleton<ReviewScheduler>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<ReviewScheduler>());
builder.Services.AddRazorComponents().AddInteractiveServerComponents();

builder.WebHost.ConfigureKestrel((context, kestrel) =>
{
    kestrel.AddServerHeader = false;
    kestrel.ListenAnyIP(WebPaths.Port(), listen => listen.UseHttps(https =>
        https.ServerCertificateSelector = (_, _) => kestrel.ApplicationServices.GetRequiredService<CertificateStore>().Current));
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    await WebDb.InitializeAsync(scope.ServiceProvider.GetRequiredService<WebDb>(), scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
}

if (args.Length > 0 && args[0] == "reset-admin")
{
    return await ResetAdmin.RunAsync(app.Services, args.Length > 1 ? args[1] : null, Console.Out);
}

_ = app.Services.GetRequiredService<CertificateStore>();

app.UseExceptionHandler("/error", createScopeForErrors: true);
app.UseHsts();
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAuthentication();
app.Use(WebGates.RunAsync);
app.UseAuthorization();
app.UseAntiforgery();

app.MapGet("/health", () => Results.Text("ok")).AllowAnonymous();
app.MapPost("/logout", async (SignInManager<WebUser> signIn) =>
{
    await signIn.SignOutAsync();
    return Results.LocalRedirect("/login");
});
app.MapGet("/project/select", (string name, string? back, HttpContext context) =>
{
    context.Response.Cookies.Append(CurrentProject.CookieName, name ?? "", new CookieOptions
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Lax,
        MaxAge = TimeSpan.FromDays(365),
    });
    return Results.LocalRedirect(back is { Length: > 0 } && back.StartsWith('/') && !back.StartsWith("//", StringComparison.Ordinal) ? back : "/");
}).RequireAuthorization();

app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
await app.RunAsync();
return 0;

/// <summary>Entry point, public for the tests of the web application.</summary>
public partial class Program;
