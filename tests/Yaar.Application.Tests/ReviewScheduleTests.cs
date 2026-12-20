using Yaar.Core.Review;

namespace Yaar.Application.Tests;

/// <summary>One answer for every client (change unify-review-schedule).</summary>
public class ReviewScheduleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 8, 0, 0, TimeSpan.Zero);

    private static PullRequestInfo At(string commit) =>
        new(42, "Add order worker", "Demo Author", "refs/heads/feature", "refs/heads/main", commit, "t1", Now, "file:///x");

    [Theory]
    [InlineData("abc", "ABC", true)]
    [InlineData("abc", "abd", false)]
    [InlineData(null, "abc", false)]
    [InlineData("", "", false)]
    public void A_review_is_current_for_the_same_commit_only(string? reviewed, string now, bool current) =>
        Assert.Equal(current, ReviewSchedule.IsCurrent(reviewed, At(now)));

    [Fact]
    public void Work_is_due_at_the_interval_and_when_it_never_ran()
    {
        Assert.True(ReviewSchedule.IsDue(null, Now, TimeSpan.FromDays(1)));
        Assert.False(ReviewSchedule.IsDue(Now.AddMinutes(-14), Now, TimeSpan.FromMinutes(15)));
        Assert.True(ReviewSchedule.IsDue(Now.AddMinutes(-15), Now, TimeSpan.FromMinutes(15)));
    }
}
