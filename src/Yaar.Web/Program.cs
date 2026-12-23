using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.EntityFrameworkCore;
using Yaar.Application;
using Yaar.Web.Components;
using Yaar.Web.Data;
using Yaar.Web.Services;

// YAAR Web (change add-web-client): one container, HTTPS with its own certificate, accounts with roles, projects with their
// own Azure DevOps user and API key. Logic lives in Yaar.Application (decision 43); this project only shows and asks.
var builder = WebApplication.CreateBuilder(args);
var paths = builder.Configuration[WebPaths.DataVariable] is { Length: > 0 } configured ? new WebPaths(configured) : WebPaths.FromEnvironment();
Directory.CreateDirectory(paths.Root);

builder.Services.AddSingleton(paths);
builder.Services.AddSingleton(_ => new CertificateStore(paths.Tls, WebPaths.HostName()));
builder.Services.AddSingleton<SetupState>();
builder.Services.AddSingleton(new ConnectionCheckService());
builder.Services.AddSingleton<SecretBox>();
builder.Services.AddSingleton<Confirmations>();
builder.Services.AddDbContext<WebDb>(options => options.UseSqlite(WebDb.ConnectionString(paths.Database)));
builder.Services.AddDataProtection().SetApplicationName("Yaar.Web").PersistKeysToFileSystem(new DirectoryInfo(paths.Keys));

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
    options.Cookie.Name = "yaar-web";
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
builder.Services.AddScoped<RuleLinks>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<WorkspaceFactory>();
builder.Services.AddSingleton<ReviewJobs>();
builder.Services.AddSingleton<ReviewUploads>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<ReviewJobs>());
builder.Services.AddSingleton<DecisionSharing>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<DecisionSharing>());
builder.Services.AddSingleton<ReviewScheduler>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<ReviewScheduler>());
builder.Services.AddSingleton(sp => new UpdateNotice(builder.Configuration, paths, sp.GetRequiredService<TimeProvider>()));
builder.Services.AddHostedService(sp => sp.GetRequiredService<UpdateNotice>());
builder.Services.AddRazorComponents().AddInteractiveServerComponents();

builder.WebHost.ConfigureKestrel((context, kestrel) =>
{
    kestrel.AddServerHeader = false;
    // The certificate and its chain come from the store for every handshake, so an imported certificate needs no restart.
    kestrel.ListenAnyIP(WebPaths.Port(), listen => listen.UseHttps(new TlsHandshakeCallbackOptions
    {
        OnConnection = _ => ValueTask.FromResult(new System.Net.Security.SslServerAuthenticationOptions
        {
            ServerCertificateContext = kestrel.ApplicationServices.GetRequiredService<CertificateStore>().Context,
        }),
    }));
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    await WebDb.InitializeAsync(scope.ServiceProvider.GetRequiredService<WebDb>(), scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
    await DecisionPlaces.FillAsync(scope.ServiceProvider.GetRequiredService<WebDb>(), app.Services.GetRequiredService<WorkspaceFactory>(), app.Logger);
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

// Downloads of the quality report (change add-web-reporting): the chosen project of the person, the options of the page, saved
// reviews only, so a download costs nothing.
app.MapGet("/reporting/quality/export", async (HttpContext context, ProjectStore store, WorkspaceFactory workspaces, string? format,
    string? from, string? to, string? open, string? scope, string? compare, string? group, string? repo) =>
{
    var rights = await store.PermissionsOfAsync(context.User);
    if (CurrentProject.Pick(context, rights.Visible(await store.AllAsync())) is not { } project)
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    var workspace = workspaces.Open(project);
    if (workspace.CodeRepositories.Count == 0)
    {
        return Results.NotFound();
    }

    var today = DateOnly.FromDateTime(DateTime.Now);
    var query = ReportQuery.Read(from, to, open, scope, compare, group, repo, today, workspace.CodeRepositories.Count);
    var report = await Task.Run(() => workspace.Quality(query.Repository,
        workspace.PlanQuality(query.Repository, query.Period, query.IncludeOpen, query.Scope), today));
    var html = format == "html";
    var name = string.Create(System.Globalization.CultureInfo.InvariantCulture,
        $"yaar-quality-{project.Name}-{query.Period.From:yyyy-MM-dd}-{query.Period.To:yyyy-MM-dd}.{(html ? "html" : "md")}");
    return Results.File(System.Text.Encoding.UTF8.GetBytes(html ? report.ToHtml() : report.ToMarkdown()),
        html ? "text/html; charset=utf-8" : "text/markdown; charset=utf-8", name);
}).RequireAuthorization();

// Preview of a comment on a finding (change change-finding-decision-area, D7): rendered by the same function as the stored
// comment, for signed-in members of the chosen project only, with the antiforgery token of the page, at most 20,000 characters.
// comment-editor.js asks only while the text may have formatting and waits for a pause in typing.
app.MapPost("/review/comment-preview", async (HttpContext context, ProjectStore store, [FromForm] string? text) =>
{
    var rights = await store.PermissionsOfAsync(context.User);
    if (CurrentProject.Pick(context, rights.Visible(await store.AllAsync())) is null)
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    text ??= "";
    if (text.Length > Yaar.Application.CommentMarkdown.MaxPreviewLength)
    {
        return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
    }

    return Results.Json(new { formatted = Yaar.Application.CommentMarkdown.HasFormatting(text), html = Yaar.Application.CommentMarkdown.Html(text) });
}).RequireAuthorization();

// Downloads of the cost overview (change add-web-costs): admins of the chosen project and server admins only.
app.MapGet("/reporting/costs/export", async (HttpContext context, ProjectStore store, WorkspaceFactory workspaces, string? format, string? planned) =>
{
    var rights = await store.PermissionsOfAsync(context.User);
    if (CurrentProject.Pick(context, rights.Visible(await store.AllAsync())) is not { } project || !rights.CanSeeCosts(project.Id))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    int? rules = int.TryParse(planned, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) && n <= 10_000 ? n : null;
    var overview = await Task.Run(() => workspaces.Open(project).Costs(false, rules, DateTimeOffset.Now));
    var csv = format == "csv";
    var name = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"yaar-costs-{project.Name}.{(csv ? "csv" : "md")}");
    return Results.File(System.Text.Encoding.UTF8.GetBytes(csv ? overview.Report.ToCsv() : overview.Report.ToMarkdown(project.Name)),
        csv ? "text/csv; charset=utf-8" : "text/markdown; charset=utf-8", name);
}).RequireAuthorization();

// Service hook of Azure DevOps Server per project (change add-web-webhook): checks the project's secret, reads only the
// pull request id and repository, fetches the pull request with the project's token and queues a review when its
// current commit has none.
app.MapPost("/hooks/{name}", async (string name, HttpContext context, WebDb db, SecretBox secrets, WorkspaceFactory workspaces, ReviewJobs jobs) =>
{
    // Azure DevOps reads the status code; no HTML error page for a machine.
    if (context.Features.Get<Microsoft.AspNetCore.Diagnostics.IStatusCodePagesFeature>() is { } pages)
    {
        pages.Enabled = false;
    }

    var project = await db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Name == name);
    if (project is null || !project.WebhookActive || project.ProtectedWebhookSecret is null)
    {
        return Results.NotFound();
    }

    if (!WebhookReceiver.Authorized(context.Request.Headers, secrets.Unprotect(project.ProtectedWebhookSecret)))
    {
        return Results.Unauthorized();
    }

    using var reader = new StreamReader(context.Request.Body);
    var body = await reader.ReadToEndAsync();
    var request = WebhookReceiver.Read(body, ProjectStore.Lines(project.CodeRepositories));
    if (request.Ignored is not null || request.Repository is null)
    {
        return Results.Ok(new { result = "ignored", reason = request.Ignored });
    }

    if (!project.HasModelAccess)
    {
        // A success, so Azure DevOps does not switch the service hook off (decision 87).
        return Results.Ok(new { result = "ignored", reason = "no model access" });
    }

    var workspace = workspaces.Open(project);
    var open = await Task.Run(() => workspace.OpenPullRequests());
    var pullRequest = open.PullRequests.FirstOrDefault(p => p.Repository == request.Repository && p.PullRequest.Id == request.PullRequest);
    if (pullRequest is null)
    {
        return Results.Ok(new { result = "ignored", reason = "pull request is not open" });
    }

    if (!workspace.NeedsReview(pullRequest))
    {
        return Results.Ok(new { result = "unchanged" });
    }

    var job = jobs.Enqueue(project, pullRequest.Repository, pullRequest.PullRequest.Id, pullRequest.PullRequest.Title, ReviewTrigger.Webhook, "webhook");
    return Results.Accepted(null, new { result = "queued", job = job.Id });
}).AllowAnonymous().DisableAntiforgery();

// Certificate of the server (change add-web-webhook): signing request for IT with the key of this server, import of the
// signed certificate with its chain, switched without a restart. Server admins only; the forms carry the antiforgery token.
app.MapPost("/admin/certificate/csr", async ([FromForm] string host, [FromForm] string? names, [FromForm] string? organisation, [FromForm] string? country,
    CertificateStore certificate, AccountService accounts, HttpContext context) =>
{
    var pem = certificate.SigningRequest(host, ProjectStore.Lines(names), organisation, country);
    await accounts.AuditAsync(context.User.Identity?.Name ?? "", $"downloaded a signing request for {host}");
    return Results.File(System.Text.Encoding.ASCII.GetBytes(pem), "application/pkcs10", "yaar-web.csr");
}).RequireAuthorization(policy => policy.RequireRole(WebDb.ServerAdminRole));

app.MapPost("/admin/certificate/import", async (IFormFile certificate, IFormFile? chain, CertificateStore store, AccountService accounts, TimeProvider time, HttpContext context) =>
{
    static async Task<byte[]> Read(IFormFile file)
    {
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream);
        return stream.ToArray();
    }

    var problem = certificate.Length is 0 or > 1_000_000
        ? "Choose the certificate file."
        : store.Import(await Read(certificate), chain is { Length: > 0 and < 1_000_000 } ? await Read(chain) : null, time.GetUtcNow());
    await accounts.AuditAsync(context.User.Identity?.Name ?? "", problem is null ? "imported a signed certificate" : "tried to import a certificate: " + problem);
    return Results.LocalRedirect(problem is null ? "/admin/certificate?imported=1" : "/admin/certificate?problem=" + Uri.EscapeDataString(problem));
}).RequireAuthorization(policy => policy.RequireRole(WebDb.ServerAdminRole));

// Review results of a manager or another server (change add-review-transfer, decision 124): admins of the chosen project and
// server admins only; reviewers get 403. The upload waits in the project folder until the person imports or cancels it on
// Admin › Settings.
app.MapPost("/admin/reviews/upload", async (IFormFile? file, HttpContext context, ProjectStore store, ReviewUploads uploads, AccountService accounts) =>
{
    var rights = await store.PermissionsOfAsync(context.User);
    if (CurrentProject.Pick(context, rights.Visible(await store.AllAsync())) is not { } project || !rights.CanEditProject(project.Id))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    var token = file is null ? null : await uploads.SaveAsync(project, file);
    if (token is null)
    {
        return Results.LocalRedirect("/admin/settings?reviewsProblem=" + Uri.EscapeDataString("Choose a review results file of at most 200 MB.") + "#review-results");
    }

    await accounts.AuditAsync(context.User.Identity?.Name ?? "", $"uploaded review results to {project.Name}");
    return Results.LocalRedirect("/admin/settings?reviews=" + token + "#review-results");
}).RequireAuthorization()
    .WithMetadata(new RequestSizeLimitAttribute(ReviewTransferService.MaxBytes + 1_000_000))
    .WithFormOptions(multipartBodyLengthLimit: ReviewTransferService.MaxBytes + 1_000_000);

app.MapPost("/admin/reviews/import", async ([FromForm] string? token, [FromForm] string? action, HttpContext context,
    ProjectStore store, ReviewUploads uploads, ReviewJobs jobs, AccountService accounts) =>
{
    var rights = await store.PermissionsOfAsync(context.User);
    if (CurrentProject.Pick(context, rights.Visible(await store.AllAsync())) is not { } project || !rights.CanEditProject(project.Id))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    if (action == "cancel")
    {
        uploads.Cancel(project, token);
        return Results.LocalRedirect("/admin/settings#review-results");
    }

    if (jobs.Busy(project.Id))
    {
        return Results.LocalRedirect("/admin/settings?reviews=" + Uri.EscapeDataString(token ?? "") + "&reviewsProblem="
            + Uri.EscapeDataString("Reviews or other jobs of this project are running. Import when they are done.") + "#review-results");
    }

    try
    {
        // The chosen pull requests come from the form directly: a string[] parameter does not bind on .NET 10.
        string[] chosen = [.. context.Request.Form["key"].OfType<string>()];
        var done = await Task.Run(() => uploads.Import(project, token ?? "", chosen));
        await accounts.AuditAsync(context.User.Identity?.Name ?? "",
            string.Create(System.Globalization.CultureInfo.InvariantCulture, $"imported review results of {done.PullRequests} pull requests into {project.Name}"));
        return Results.LocalRedirect("/admin/settings?reviewsImported=" + done.PullRequests.ToString(System.Globalization.CultureInfo.InvariantCulture) + "#review-results");
    }
    catch (InvalidOperationException ex)
    {
        return Results.LocalRedirect("/admin/settings?reviewsProblem=" + Uri.EscapeDataString(ex.Message) + "#review-results");
    }
}).RequireAuthorization();

app.MapGet("/admin/reviews/export", async (HttpContext context, ProjectStore store, ReviewUploads uploads, AccountService accounts, string? repo, string? since) =>
{
    var rights = await store.PermissionsOfAsync(context.User);
    if (CurrentProject.Pick(context, rights.Visible(await store.AllAsync())) is not { } project || !rights.CanEditProject(project.Id))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    DateTimeOffset? from = DateOnly.TryParseExact(since, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var day)
        ? new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
        : null;
    try
    {
        var bytes = await Task.Run(() => uploads.Export(project, string.IsNullOrWhiteSpace(repo) ? null : repo, from));
        await accounts.AuditAsync(context.User.Identity?.Name ?? "", $"downloaded the review results of {project.Name}");
        var name = new ReviewTransferService(Path.GetTempPath()).SuggestedName(project.Name);
        return Results.File(bytes, "application/json", name);
    }
    catch (InvalidOperationException ex)
    {
        return Results.LocalRedirect("/admin/settings?reviewsProblem=" + Uri.EscapeDataString(ex.Message) + "#review-results");
    }
}).RequireAuthorization();

// Review results for managers (change add-review-results-sync, decision 125): the results key of the project in the header,
// nothing else; no cookies, no antiforgery. Wrong key 401, a key of another project 404. Posting and decisions stay in the
// managers.
var results = app.MapGroup("/api/projects/{name}/reviews").AllowAnonymous().DisableAntiforgery();
results.MapGet("", async (string name, HttpContext context, WebDb db, SecretBox secrets, ReviewUploads uploads) =>
{
    var (project, refusal) = await ResultsAccess.CheckAsync(name, context, db, secrets);
    if (project is null)
    {
        return refusal!;
    }

    var list = await Task.Run(() => uploads.List(project));
    return Results.Json(new
    {
        reviews = list.Select(r => new
        {
            repository = r.Repository,
            pullRequest = r.PullRequest,
            sourceCommit = r.SourceCommit,
            saved = r.Saved.ToUniversalTime().ToString("O", System.Globalization.CultureInfo.InvariantCulture),
        }),
    });
});
results.MapGet("/{pr:int}", async (string name, int pr, string? repository, HttpContext context, WebDb db, SecretBox secrets, ReviewUploads uploads,
    AccountService accounts) =>
{
    var (project, refusal) = await ResultsAccess.CheckAsync(name, context, db, secrets);
    if (project is null)
    {
        return refusal!;
    }

    var bytes = await Task.Run(() => uploads.Download(project, repository ?? "", pr));
    if (bytes is null)
    {
        return Results.NotFound();
    }

    await accounts.AuditAsync("manager", string.Create(System.Globalization.CultureInfo.InvariantCulture, $"downloaded the review of pull request {pr} of {project.Name}"));
    return Results.File(bytes, "application/json");
});
results.MapPut("", async (string name, HttpContext context, WebDb db, SecretBox secrets, ReviewUploads uploads, AccountService accounts) =>
{
    var (project, refusal) = await ResultsAccess.CheckAsync(name, context, db, secrets);
    if (project is null)
    {
        return refusal!;
    }

    if (context.Request.ContentLength is not { } length)
    {
        return Results.StatusCode(StatusCodes.Status411LengthRequired);
    }

    IReadOnlyList<ReviewImportRow>? rows;
    try
    {
        rows = await uploads.ReceiveAsync(project, context.Request.Body, length);
    }
    catch (InvalidOperationException ex)
    {
        return Results.BadRequest(new { problem = ex.Message });
    }

    if (rows is null)
    {
        return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
    }

    await accounts.AuditAsync("manager", string.Create(System.Globalization.CultureInfo.InvariantCulture,
        $"received review results of {rows.Count(r => r.Blocked is null)} pull requests for {project.Name}"));
    return Results.Json(new
    {
        pullRequests = rows.Select(r => new { repository = r.Repository, pullRequest = r.PullRequest, state = r.Blocked is null ? r.StateText : "not possible: " + r.Blocked }),
    });
}).WithMetadata(new RequestSizeLimitAttribute(ReviewTransferService.MaxBytes + 1_000_000));

app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
await app.RunAsync();
return 0;

/// <summary>Entry point, public for the tests of the web application.</summary>
public partial class Program;
