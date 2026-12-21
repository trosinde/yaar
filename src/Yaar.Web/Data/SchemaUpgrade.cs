using Microsoft.EntityFrameworkCore;

namespace Yaar.Web.Data;

/// <summary>Brings a database of an earlier phase up to the current model (design D3 of add-web-review): new tables and
/// columns are added, nothing is dropped. A new database already has them from <c>EnsureCreated</c>.</summary>
public static class SchemaUpgrade
{
    private static readonly (string Table, string Column, string Definition)[] _columns =
    [
        ("Projects", "AutoReview", "INTEGER NOT NULL DEFAULT 0"),
        ("Projects", "WebhookActive", "INTEGER NOT NULL DEFAULT 0"),
        ("Projects", "ProtectedWebhookSecret", "TEXT NULL"),
        ("Projects", "ProtectedResultsKey", "TEXT NULL"),
        ("FindingDecisions", "TestCase", "TEXT NULL"),
        ("FindingDecisions", "File", "TEXT NULL"),
        ("FindingDecisions", "Line", "INTEGER NULL"),
        ("FindingDecisions", "Occurrence", "INTEGER NOT NULL DEFAULT 0"),
        ("FindingDecisions", "HasPlace", "INTEGER NOT NULL DEFAULT 0"),
        ("FindingDecisions", "SharedId", "TEXT NULL"),
        ("FindingDecisions", "Shared", "INTEGER NOT NULL DEFAULT 0"),
    ];

    /// <summary>Run after the columns are there. Decisions were unique by the finding's number before change
    /// unify-finding-decisions; now they are by its place.</summary>
    private static readonly string[] _indexes =
    [
        "DROP INDEX IF EXISTS \"IX_FindingDecisions_ProjectId_Repository_PullRequest_SourceCommit_Number\"",
        "CREATE UNIQUE INDEX IF NOT EXISTS \"" + WebDb.DecisionIndex + "\" ON \"FindingDecisions\" "
            + "(\"ProjectId\", \"Repository\", \"PullRequest\", \"SourceCommit\", \"RuleId\", \"File\", \"Line\", \"Occurrence\")",
    ];

    private static readonly (string Table, string Create)[] _tables =
    [
        ("FindingDecisions", """
            CREATE TABLE "FindingDecisions" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_FindingDecisions" PRIMARY KEY AUTOINCREMENT,
                "ProjectId" INTEGER NOT NULL,
                "Repository" TEXT NOT NULL,
                "PullRequest" INTEGER NOT NULL,
                "SourceCommit" TEXT NOT NULL,
                "Number" INTEGER NOT NULL,
                "RuleId" TEXT NOT NULL,
                "Decision" TEXT NOT NULL,
                "Reason" TEXT NULL,
                "By" TEXT NOT NULL,
                "At" TEXT NOT NULL,
                CONSTRAINT "FK_FindingDecisions_Projects_ProjectId" FOREIGN KEY ("ProjectId") REFERENCES "Projects" ("Id") ON DELETE CASCADE);
            """),
        ("StoredJobs", """
            CREATE TABLE "StoredJobs" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_StoredJobs" PRIMARY KEY AUTOINCREMENT,
                "ProjectId" INTEGER NOT NULL,
                "Kind" TEXT NOT NULL,
                "RuleId" TEXT NULL,
                "Repository" TEXT NOT NULL,
                "PullRequest" INTEGER NOT NULL,
                "Title" TEXT NOT NULL,
                "Trigger" TEXT NOT NULL,
                "StartedBy" TEXT NOT NULL,
                "Queued" TEXT NOT NULL,
                "Running" INTEGER NOT NULL,
                CONSTRAINT "FK_StoredJobs_Projects_ProjectId" FOREIGN KEY ("ProjectId") REFERENCES "Projects" ("Id") ON DELETE CASCADE);
            """),
    ];

    public static async Task ApplyAsync(WebDb db)
    {
        ArgumentNullException.ThrowIfNull(db);
        var connection = db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync().ConfigureAwait(false);
        try
        {
            foreach (var (table, create) in _tables)
            {
                if (!await ExistsAsync(connection, $"SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = '{table}'").ConfigureAwait(false))
                {
                    await ExecuteAsync(connection, create).ConfigureAwait(false);
                }
            }

            foreach (var (table, column, definition) in _columns)
            {
                if (!await ExistsAsync(connection, $"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name = '{column}'").ConfigureAwait(false))
                {
                    await ExecuteAsync(connection, $"ALTER TABLE \"{table}\" ADD COLUMN \"{column}\" {definition}").ConfigureAwait(false);
                }
            }

            foreach (var index in _indexes)
            {
                await ExecuteAsync(connection, index).ConfigureAwait(false);
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync().ConfigureAwait(false);
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA2100", Justification = "Only the fixed statements of this class, no input.")]
    private static async Task<bool> ExistsAsync(System.Data.Common.DbConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(await command.ExecuteScalarAsync().ConfigureAwait(false), System.Globalization.CultureInfo.InvariantCulture) > 0;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA2100", Justification = "Only the fixed statements of this class, no input.")]
    private static async Task ExecuteAsync(System.Data.Common.DbConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }
}
