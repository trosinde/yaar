using Microsoft.AspNetCore.DataProtection;
using Yaar.Web.Services;

namespace Yaar.Web.Tests;

/// <summary>The signed confirmation before paid work (change add-web-cost-estimate, design D3).</summary>
public sealed class ConfirmationsTests
{
    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly Clock _clock = new(DateTimeOffset.UtcNow);

    private Confirmations Create() => new(new EphemeralDataProtectionProvider(), _clock);

    [Fact]
    public void The_same_selection_in_any_order_is_confirmed()
    {
        var confirm = Create();
        var token = confirm.Sign(1, "review", ["0:42", "1:7"], "user-a");

        Assert.True(confirm.Verify(token, 1, "review", ["1:7", "0:42"], "user-a"));
    }

    [Fact]
    public void Another_selection_project_kind_or_person_is_refused()
    {
        var confirm = Create();
        var token = confirm.Sign(1, "review", ["0:42"], "user-a");

        Assert.False(confirm.Verify(token, 1, "review", ["0:42", "0:43"], "user-a"));
        Assert.False(confirm.Verify(token, 2, "review", ["0:42"], "user-a"));
        Assert.False(confirm.Verify(token, 1, "gym", ["0:42"], "user-a"));
        Assert.False(confirm.Verify(token, 1, "review", ["0:42"], "user-b"));
    }

    [Fact]
    public void An_old_missing_or_broken_token_is_refused()
    {
        var confirm = Create();
        var token = confirm.Sign(1, "gym", ["DEMO-001"], "user-a");

        _clock.Now += Confirmations.Lifetime + TimeSpan.FromSeconds(1);
        Assert.False(confirm.Verify(token, 1, "gym", ["DEMO-001"], "user-a"));
        Assert.False(confirm.Verify(null, 1, "gym", ["DEMO-001"], "user-a"));
        Assert.False(confirm.Verify("not a token", 1, "gym", ["DEMO-001"], "user-a"));
    }
}
