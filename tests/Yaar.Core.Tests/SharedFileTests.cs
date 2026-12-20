namespace Yaar.Core.Tests;

/// <summary>Files several processes use at the same time (change lock-shared-files).</summary>
public class SharedFileTests
{
    [Fact]
    public async Task A_reader_never_sees_half_a_file()
    {
        using var temp = new TempRoot();
        var file = Path.Join(temp.Root, "data.json");
        var texts = new[] { new string('a', 200_000), new string('b', 300_000) };
        SharedFile.WriteText(file, texts[0]);
        var writer = Task.Run(() =>
        {
            for (var i = 0; i < 100; i++)
            {
                SharedFile.WriteText(file, texts[i % 2]);
            }
        }, TestContext.Current.CancellationToken);

        while (!writer.IsCompleted)
        {
            Assert.Contains(SharedFile.ReadText(file), texts);
        }

        await writer;
        Assert.Equal(new[] { file }, Directory.GetFiles(temp.Root));
    }

    [Fact]
    public void Only_one_holds_the_lock()
    {
        using var temp = new TempRoot();
        var file = Path.Join(temp.Root, "locks", "x.lock");

        using (SharedFile.Lock(file, "decisions", TimeSpan.FromSeconds(5)))
        {
            var error = Assert.Throws<InvalidOperationException>(() => SharedFile.Lock(file, "decisions", TimeSpan.FromMilliseconds(100)));
            Assert.Equal("decisions: in use by another YAAR process; try again", error.Message);
        }

        SharedFile.Lock(file, "decisions", TimeSpan.Zero).Dispose();
    }
}
