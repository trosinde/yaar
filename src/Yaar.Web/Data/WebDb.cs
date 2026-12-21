using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Yaar.Application;

namespace Yaar.Web.Data;

/// <summary>A person who signs in to YAAR Web (design D3). Roles per project are in <see cref="Membership"/>; the server
/// admin role is an Identity role.</summary>
public sealed class WebUser : IdentityUser
{
    public string DisplayName { get; set; } = "";

    /// <summary>Company ID (UPN) for single sign-on later (concept section 5); optional.</summary>
    public string? CompanyId { get; set; }

    /// <summary>True after a one-time password: every page leads to "Change password" until a new one is saved.</summary>
    public bool MustChangePassword { get; set; }

    public string CreatedBy { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? LastSignIn { get; set; }
}

/// <summary>Role of a user in one project.</summary>
public enum ProjectRole
{
    Reviewer = 0,
    ProjectAdmin = 1,
}

/// <summary>One project of the server: its Azure DevOps user, repositories and its own model key (design D3, D4).
/// Secrets are stored only encrypted.</summary>
public sealed class WebProject
{
    public int Id { get; set; }

    /// <summary>Short name, unique, letters, digits and hyphens.</summary>
    public string Name { get; set; } = "";

    public string TechnicalUser { get; set; } = "";

    public string? ProtectedToken { get; set; }

    public string RulesRepository { get; set; } = "";

    public string RulesBranch { get; set; } = "main";

    /// <summary>Code repository addresses, one per line.</summary>
    public string CodeRepositories { get; set; } = "";

    public string ModelEndpoint { get; set; } = "";

    public string? ProtectedApiKey { get; set; }

    /// <summary>Endpoint and API key are there; without them no review and no measurement starts (decision 87).</summary>
    [NotMapped]
    public bool HasModelAccess => ModelAccessRule.OfEndpoint(ModelEndpoint, ProtectedApiKey is not null) == ModelAccessState.Available;

    public int PollMinutes { get; set; } = 15;

    /// <summary>Reviews open pull requests with a new commit every <see cref="PollMinutes"/> (change add-web-review).
    /// Off by default: every review costs money.</summary>
    public bool AutoReview { get; set; }

    /// <summary>The webhook of the Azure DevOps service hook answers only while this is on (change add-web-webhook).</summary>
    public bool WebhookActive { get; set; }

    public string? ProtectedWebhookSecret { get; set; }

    /// <summary>Key with which managers share review results of this project (change add-review-results-sync); only upload and
    /// download of results, nothing else.</summary>
    public string? ProtectedResultsKey { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>A user's role in a project.</summary>
public sealed class Membership
{
    public int Id { get; set; }

    public string UserId { get; set; } = "";

    public int ProjectId { get; set; }

    public ProjectRole Role { get; set; }

    public string AddedBy { get; set; } = "";

    public DateTimeOffset AddedAt { get; set; }
}

/// <summary>What a person decided about one finding of a saved review (change add-web-review). The finding is known by commit,
/// rule, file, line and occurrence (change unify-finding-decisions): a review that runs again gives the numbers anew.</summary>
public sealed class FindingDecision
{
    public int Id { get; set; }

    public int ProjectId { get; set; }

    public string Repository { get; set; } = "";

    public int PullRequest { get; set; }

    public string SourceCommit { get; set; } = "";

    /// <summary>The finding's number when it was decided; only to read the log, never to find it again.</summary>
    public int Number { get; set; }

    public string RuleId { get; set; } = "";

    public string? File { get; set; }

    public int? Line { get; set; }

    /// <summary>0 for the first finding of the rule at this place, 1 for the second.</summary>
    public int Occurrence { get; set; }

    /// <summary>False for a decision stored by number before change unify-finding-decisions whose finding is not known any
    /// more: it stays as history and counts for no finding.</summary>
    public bool HasPlace { get; set; }

    /// <summary>posted, wrong or skipped.</summary>
    public string Decision { get; set; } = "";

    public string? Reason { get; set; }

    /// <summary>The test case a "wrong" decision added, path below the rule folder; taken back when the decision changes
    /// (change add-shared-triage, decision 86).</summary>
    public string? TestCase { get; set; }

    public string By { get; set; } = "";

    public DateTimeOffset At { get; set; }

    /// <summary>The id of the decision on the branch <c>yaar-stats</c> (change share-web-decisions); null in rows from before.</summary>
    public string? SharedId { get; set; }

    /// <summary>The decision is on the branch.</summary>
    public bool Shared { get; set; }
}

/// <summary>A job that waits or runs (change change-web-jobs), so a restart of the container loses none; deleted when the job
/// ends.</summary>
public sealed class StoredJob
{
    public int Id { get; set; }

    public int ProjectId { get; set; }

    /// <summary>review, gym or rules.</summary>
    public string Kind { get; set; } = "";

    public string? RuleId { get; set; }

    public string Repository { get; set; } = "";

    public int PullRequest { get; set; }

    public string Title { get; set; } = "";

    /// <summary>Hand, Schedule or Webhook.</summary>
    public string Trigger { get; set; } = "";

    public string StartedBy { get; set; } = "";

    public DateTimeOffset Queued { get; set; }

    /// <summary>The job had started; still set at the next start, the server was killed in the middle of it.</summary>
    public bool Running { get; set; }
}

/// <summary>Who did what and when; metadata only, never secrets, code or findings.</summary>
public sealed class AuditEntry
{
    public int Id { get; set; }

    public DateTimeOffset At { get; set; }

    public string Who { get; set; } = "";

    public string What { get; set; } = "";
}

/// <summary>The database of YAAR Web: Identity tables plus projects, memberships and the audit log.</summary>
public sealed class WebDb(DbContextOptions<WebDb> options) : IdentityDbContext<WebUser>(options)
{
    public DbSet<WebProject> Projects => Set<WebProject>();

    public DbSet<Membership> Memberships => Set<Membership>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    public DbSet<FindingDecision> FindingDecisions => Set<FindingDecision>();

    public DbSet<StoredJob> StoredJobs => Set<StoredJob>();

    /// <summary>One decision per finding; <see cref="SchemaUpgrade"/> makes the same index in an older database.</summary>
    public const string DecisionIndex = "IX_FindingDecisions_Finding";

    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        base.OnModelCreating(builder);
        builder.Entity<WebProject>().HasIndex(p => p.Name).IsUnique();
        builder.Entity<Membership>().HasIndex(m => new { m.UserId, m.ProjectId }).IsUnique();
        builder.Entity<Membership>().HasOne<WebUser>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<Membership>().HasOne<WebProject>().WithMany().HasForeignKey(m => m.ProjectId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<FindingDecision>().HasIndex(d => new { d.ProjectId, d.Repository, d.PullRequest, d.SourceCommit, d.RuleId, d.File, d.Line, d.Occurrence })
            .IsUnique().HasDatabaseName(DecisionIndex);
        builder.Entity<StoredJob>().HasOne<WebProject>().WithMany().HasForeignKey(j => j.ProjectId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<FindingDecision>().HasOne<WebProject>().WithMany().HasForeignKey(d => d.ProjectId).OnDelete(DeleteBehavior.Cascade);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);
        // SQLite cannot order or compare DateTimeOffset; store it as text in round-trip format.
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToStringConverter>();
    }

    /// <summary>The Identity role name of the server admins.</summary>
    public const string ServerAdminRole = "ServerAdmin";

    /// <summary>How long a command waits for a database another connection is writing to (change fix-web-sqlite-concurrency).</summary>
    public const int BusySeconds = 30;

    /// <summary>The one connection string of the database file (change fix-web-sqlite-concurrency, design D2): a busy database
    /// is retried for <see cref="BusySeconds"/>, connections are pooled.</summary>
    public static string ConnectionString(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return new SqliteConnectionStringBuilder { DataSource = path, DefaultTimeout = BusySeconds, Pooling = true }.ToString();
    }

    /// <summary>Creates or upgrades the schema and switches the file to the write-ahead log, so reading never waits for a
    /// write (change fix-web-sqlite-concurrency, design D1). The mode is kept in the file, also for <c>reset-admin</c>.</summary>
    public static async Task PrepareAsync(WebDb db)
    {
        ArgumentNullException.ThrowIfNull(db);
        await db.Database.EnsureCreatedAsync().ConfigureAwait(false);
        await SchemaUpgrade.ApplyAsync(db).ConfigureAwait(false);
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;").ConfigureAwait(false);
    }

    /// <summary>The journal mode of the open database, lower case ("wal").</summary>
    public static async Task<string> JournalModeAsync(WebDb db)
    {
        ArgumentNullException.ThrowIfNull(db);
        var connection = db.Database.GetDbConnection();
        var opened = connection.State != System.Data.ConnectionState.Open;
        if (opened)
        {
            await connection.OpenAsync().ConfigureAwait(false);
        }

        try
        {
            var command = connection.CreateCommand();
            await using (command.ConfigureAwait(false))
            {
                command.CommandText = "PRAGMA journal_mode;";
                return (Convert.ToString(await command.ExecuteScalarAsync().ConfigureAwait(false), System.Globalization.CultureInfo.InvariantCulture) ?? "")
                    .ToLowerInvariant();
            }
        }
        finally
        {
            if (opened)
            {
                await connection.CloseAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>Creates the schema and the server admin role if missing.</summary>
    public static async Task InitializeAsync(WebDb db, RoleManager<IdentityRole> roles)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(roles);
        await PrepareAsync(db).ConfigureAwait(false);
        if (!await roles.RoleExistsAsync(ServerAdminRole).ConfigureAwait(false))
        {
            await roles.CreateAsync(new IdentityRole(ServerAdminRole)).ConfigureAwait(false);
        }
    }
}
