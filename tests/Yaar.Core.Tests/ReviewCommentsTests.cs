using System.Net;
using System.Text;
using Yaar.Core.Review;

namespace Yaar.Core.Tests;

/// <summary>Rule discovery from review comments (change add-rule-discovery): who opened review threads and which threads
/// are kept. All people and texts are invented.</summary>
public sealed class ReviewCommentsTests
{
    private static readonly DateTimeOffset Closed = new(2026, 11, 2, 10, 0, 0, TimeSpan.Zero);

    private static PullRequestInfo Pr(int id, string author) =>
        new(id, "Change " + id, author, "refs/heads/f", "refs/heads/main", new string('a', 40), new string('b', 40), Closed, "https://devops.example.local/tfs/C/Demo/_git/app");

    private static PullRequestThread Thread(int id, string author, string text, bool isText = true) =>
        new(id, "fixed", text, "src/Orders.cs", 12, author, author.Replace(' ', '.') + "@example.local", Closed, isText);

    private static List<PullRequestThreads> Sample() =>
    [
        new(Pr(1, "Ana Author"), Closed,
        [
            Thread(1, "Zoe Reviewer", "Catch block swallows the exception, log it at least."),
            Thread(2, "Ben Reviewer", "Bitte keine leeren catch-Blöcke, mindestens loggen."),
            Thread(3, "Ana Author", "I answered this in the description, please have a look."),
            Thread(4, "Ben Reviewer", "LGTM"),
            Thread(5, "Build Bot", "Coverage dropped below the threshold of the branch policy."),
            Thread(6, "Zoe Reviewer", "**critical** · L3\nThe worker blocks the UI thread.\n_YAAR · rule DEMO-001_"),
            Thread(7, "Policy", "Ben Reviewer voted 10 on this pull request.", isText: false),
        ]),
        new(Pr(2, "Ben Reviewer"), Closed,
        [
            Thread(8, "Ben Reviewer", "My own pull request, note to self: rename the worker later."),
            Thread(9, "Carla Reviewer", "Empty catch block hides the failure of the import job."),
        ]),
    ];

    [Fact]
    public void Reviewers_are_alphabetical_without_bots_yaar_authors_and_remarks()
    {
        var reviewers = ReviewComments.Reviewers(Sample());

        Assert.Equal(new[] { "Ben Reviewer", "Carla Reviewer", "Zoe Reviewer" }, reviewers.Select(r => r.Name));
        Assert.Equal("Ben.Reviewer@example.local", reviewers[0].Id);
    }

    [Fact]
    public void Collect_keeps_only_threads_of_the_chosen_people_and_names_no_one()
    {
        var comments = ReviewComments.Collect(Sample(), [new DiscoveryReviewer("Ben", "ben.reviewer@example.local"), new DiscoveryReviewer("Carla", "Carla.Reviewer@example.local")]);

        Assert.Equal(new[] { (1, 2), (2, 9) }, comments.Select(c => (c.PullRequest, c.Thread)));
        Assert.All(comments, c => Assert.Equal("fixed", c.Status));
        Assert.Equal("src/Orders.cs", comments[0].File);
        Assert.Equal(new string('a', 40), comments[0].SourceCommit);
        Assert.True(ReviewComments.Tokens(comments) > 0);
    }

    [Theory]
    [InlineData("LGTM", true)]
    [InlineData("ok 👍", true)]
    [InlineData("Looks good to me!", true)]
    [InlineData("Please log the exception in this catch block.", false)]
    public void Short_remarks_are_dropped(string text, bool remark) => Assert.Equal(remark, ReviewComments.IsRemark(text));

    [Fact]
    public async Task Threads_carry_author_date_and_whether_a_person_wrote_them()
    {
        using var http = new HttpClient(new ThreadsHandler());
        var host = new AzureDevOpsHost(http, AzureDevOpsRepo.Parse("https://devops.example.local/tfs/C/Demo/_git/app"), "token");

        var threads = await host.ThreadsAsync(1, TestContext.Current.CancellationToken);

        Assert.Equal(3, threads.Count);
        Assert.Equal("Zoe Reviewer", threads[0].Author);
        Assert.Equal("zoe@example.local", threads[0].AuthorId);
        Assert.Equal(new DateTimeOffset(2026, 11, 1, 9, 30, 0, TimeSpan.Zero), threads[0].Published);
        Assert.True(threads[0].IsText);
        Assert.False(threads[1].IsText);
        Assert.False(threads[2].IsText);
    }

    private sealed class ThreadsHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            const string json = """
                {"value":[
                  {"id":1,"status":"fixed","comments":[{"content":"Log the exception.","commentType":"text","publishedDate":"2026-11-01T09:30:00Z","author":{"displayName":"Zoe Reviewer","uniqueName":"zoe@example.local"}}]},
                  {"id":2,"status":null,"properties":{"CodeReviewThreadType":{"$type":"System.String","$value":"VoteUpdate"}},"comments":[{"content":"Zoe voted 10","commentType":"system","author":{"displayName":"Zoe Reviewer"}}]},
                  {"id":3,"status":"active","isDeleted":true,"comments":[{"content":"removed","commentType":1,"author":{"displayName":"Ben Reviewer"}}]}
                ]}
                """;
            return Task.FromResult(Json(json));
        }

        /// <summary>The response goes to the caller, which disposes it.</summary>
        private static HttpResponseMessage Json(string json) =>
            new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}
