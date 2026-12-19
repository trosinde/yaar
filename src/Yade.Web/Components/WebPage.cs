using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Yade.Web.Data;
using Yade.Web.Services;

namespace Yade.Web.Components;

/// <summary>Base of every signed-in page: the person's rights, the projects they may see and the chosen project, read on
/// the server for each request (design D6).</summary>
public abstract class WebPage : ComponentBase
{
    [Inject]
    protected ProjectStore Store { get; set; } = default!;

    [Inject]
    protected UserManager<WebUser> Users { get; set; } = default!;

    [Inject]
    protected NavigationManager Navigation { get; set; } = default!;

    [CascadingParameter]
    protected HttpContext? HttpContext { get; set; }

    [CascadingParameter]
    private Task<AuthenticationState>? Authentication { get; set; }

    protected Permissions Rights { get; private set; } = Permissions.Anonymous;

    protected IReadOnlyList<WebProject> Visible { get; private set; } = [];

    /// <summary>The project of the header, or null when the person sees none.</summary>
    protected WebProject? Project { get; private set; }

    /// <summary>False when the page refused the person; the page then shows only the refusal.</summary>
    protected bool Allowed { get; set; } = true;

    protected override async Task OnInitializedAsync()
    {
        if (Authentication is not null)
        {
            Rights = await Store.PermissionsOfAsync((await Authentication).User);
        }

        Visible = Rights.Visible(await Store.AllAsync());
        Project = CurrentProject.Pick(HttpContext, Visible);
        await OnPageAsync();
    }

    /// <summary>The page's own loading, after rights and project are known.</summary>
    protected virtual Task OnPageAsync() => Task.CompletedTask;

    /// <summary>Refuses the page with status 403; the page renders <see cref="Refusal"/>.</summary>
    protected void Refuse()
    {
        Allowed = false;
        if (HttpContext is not null && !HttpContext.Response.HasStarted)
        {
            HttpContext.Response.StatusCode = StatusCodes.Status403Forbidden;
        }
    }

    /// <summary>The text of a refused page.</summary>
    protected const string Refusal = "You have no access to this page.";
}
