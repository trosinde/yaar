using Yaar.Application;
using Yaar.Web.Data;

namespace Yaar.Web.Services;

/// <summary>Review results files uploaded to YAAR Web (change add-review-transfer): kept in <c>imports/</c> of the project folder
/// between the upload and the import, under a random token the page carries; deleted after the import, on cancel, and after a
/// day. The files themselves are handled by <see cref="ReviewTransferService"/>.</summary>
public sealed class ReviewUploads(WebPaths paths, WorkspaceFactory workspaces)
{
    private readonly WebPaths _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    private readonly WorkspaceFactory _workspaces = workspaces ?? throw new ArgumentNullException(nameof(workspaces));

    /// <summary>Keeps an upload and returns its token; null when the file is empty or too large.</summary>
    public async Task<string?> SaveAsync(WebProject project, IFormFile file)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(file);
        await using var content = file.OpenReadStream();
        return await ReviewTransferService.ReceiveAsync(content, file.Length, Folder(project)).ConfigureAwait(false);
    }

    /// <summary>The preview of an upload; null when the token names none.</summary>
    public ReviewImportPlan? Open(WebProject project, string? token)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (ReviewTransferService.Received(Folder(project), token) is not { } file)
        {
            return null;
        }

        var workspace = _workspaces.Open(project);
        return Transfer(workspace).Open(file, workspace.CodeRepositories);
    }

    /// <summary>Imports the chosen pull requests of an upload and deletes the file.</summary>
    public ReviewsImported Import(WebProject project, string token, IReadOnlyCollection<string> chosen)
    {
        ArgumentNullException.ThrowIfNull(project);
        var file = ReviewTransferService.Received(Folder(project), token) ?? throw new InvalidOperationException("The uploaded file is gone; upload it again.");
        var workspace = _workspaces.Open(project);
        var transfer = Transfer(workspace);
        try
        {
            return transfer.Import(transfer.Open(file, workspace.CodeRepositories), chosen);
        }
        finally
        {
            File.Delete(file);
        }
    }

    /// <summary>Deletes an upload without importing it.</summary>
    public void Cancel(WebProject project, string? token)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (ReviewTransferService.Received(Folder(project), token) is { } file)
        {
            File.Delete(file);
        }
    }

    /// <summary>The project's review results as a file for a download.</summary>
    public byte[] Export(WebProject project, string? repository, DateTimeOffset? since)
    {
        ArgumentNullException.ThrowIfNull(project);
        var workspace = _workspaces.Open(project);
        return Transfer(workspace).ExportBytes(project.Name, workspace.CodeRepositories, new ReviewExportOptions(repository, since));
    }

    private static ReviewTransferService Transfer(ProjectWorkspace workspace) => new(workspace.ReviewsFolder);

    private string Folder(WebProject project) => Path.Join(_paths.ProjectFolder(project.Name), "imports");
}
