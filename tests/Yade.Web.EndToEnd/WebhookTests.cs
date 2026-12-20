using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Playwright;

namespace Yade.Web.EndToEnd;

/// <summary>Phase 4 (change add-web-webhook) in the browser: the webhook of a project with its secret, and the certificate
/// page – signing request downloaded, signed by a test CA, imported and used without a restart.</summary>
public sealed class WebhookTests : IAsyncDisposable
{
    private const string Event = """{"eventType":"git.pullrequest.updated","resource":{"pullRequestId":42,"title":"Add order worker","status":"active","repository":{"name":"app","remoteUrl":"http://fake:8080/tfs/DefaultCollection/Demo/_git/app"}}}""";
    private readonly Browser _browser = new();

    public ValueTask DisposeAsync() => _browser.DisposeAsync();

    [Fact]
    public async Task Webhook_with_secret_and_certificate_import()
    {
        Browser.RequireStage("webhook");
        var admin = await _browser.NewPageAsync();
        await Browser.SignInAsync(admin, "admin", Browser.AdminPassword);

        // Webhook: a new secret, shown once, then active.
        await admin.GotoAsync("/project/select?name=review-demo&back=/admin/settings");
        await admin.GetByRole(AriaRole.Button, new() { Name = "New secret", Exact = true }).ClickAsync();
        var secret = (await admin.GetByTestId("webhook-secret").InnerTextAsync()).Trim();
        await admin.GetByLabel("Webhook active").CheckAsync();
        await admin.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(admin.GetByText("Settings saved.")).ToBeVisibleAsync();
        Assert.DoesNotContain(secret, await admin.ContentAsync(), StringComparison.Ordinal);

        var wrong = await admin.APIRequest.PostAsync("/hooks/review-demo", new() { Headers = new Dictionary<string, string> { ["X-YADE-Secret"] = "wrong" }, DataString = Event });
        Assert.True(wrong.Status == 401, $"wrong secret: {wrong.Status} {await wrong.TextAsync()}");
        var unknown = await admin.APIRequest.PostAsync("/hooks/no-such-project", new() { Headers = new Dictionary<string, string> { ["X-YADE-Secret"] = secret }, DataString = Event });
        Assert.True(unknown.Status == 404, $"unknown project: {unknown.Status} {await unknown.TextAsync()}");
        var hook = await admin.APIRequest.PostAsync("/hooks/review-demo", new() { Headers = new Dictionary<string, string> { ["X-YADE-Secret"] = secret }, DataString = Event });
        Assert.True(hook.Status == 200, $"webhook: {hook.Status} {await hook.TextAsync()}");
        Assert.Contains("unchanged", await hook.TextAsync(), StringComparison.Ordinal);

        // Certificate: signing request with the server's key, signed by a test CA, imported, used without a restart.
        await admin.GotoAsync("/admin/certificate");
        await Assertions.Expect(admin.GetByTestId("certificate-state")).ToHaveTextAsync("self-signed · browsers warn");
        var download = await admin.RunAndWaitForDownloadAsync(() => admin.GetByRole(AriaRole.Button, new() { Name = "Download signing request (.csr)" }).ClickAsync());
        var csrFile = await download.PathAsync();
        var csr = await File.ReadAllTextAsync(csrFile, TestContext.Current.CancellationToken);
        Assert.Contains("BEGIN CERTIFICATE REQUEST", csr, StringComparison.Ordinal);

        var folder = Directory.CreateTempSubdirectory("yade-e2e-cert").FullName;
        var now = DateTimeOffset.UtcNow;
        using var caKey = RSA.Create(2048);
        var caRequest = new CertificateRequest("CN=YADE Test CA", caKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        caRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using var ca = caRequest.CreateSelfSigned(now.AddDays(-1), now.AddYears(5));
        var request = CertificateRequest.LoadSigningRequestPem(csr, HashAlgorithmName.SHA256, CertificateRequestLoadOptions.UnsafeLoadCertificateExtensions, RSASignaturePadding.Pkcs1);
        using var signed = request.Create(ca, now.AddMinutes(-5), now.AddYears(1), [9, 8, 7, 6, 5, 4, 3, 2]);
        var certificateFile = Path.Join(folder, "yade-web.cer");
        var chainFile = Path.Join(folder, "chain.pem");
        await File.WriteAllTextAsync(certificateFile, signed.ExportCertificatePem(), TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(chainFile, ca.ExportCertificatePem(), TestContext.Current.CancellationToken);

        await admin.GetByLabel("Signed certificate (.cer, .crt, .pem)").SetInputFilesAsync(certificateFile);
        await admin.GetByLabel("Chain of IT, optional (.pem)").SetInputFilesAsync(chainFile);
        await admin.GetByRole(AriaRole.Button, new() { Name = "Switch to this certificate" }).ClickAsync();
        await Assertions.Expect(admin.GetByText("The signed certificate is in use.")).ToBeVisibleAsync();
        await Assertions.Expect(admin.GetByTestId("certificate-state")).ToHaveTextAsync("signed");
        await Assertions.Expect(admin.GetByText("CN=YADE Test CA")).ToBeVisibleAsync();
    }
}
