using Xunit;

namespace RE4RSaveManager.Tests;

public class UpdateTests
{
    sealed class Feed : IUpdateFeed
    {
        public int Checks, Restarts;
        public string? ReadyVersion
        {
            get; set;
        }
        public Task DownloadAsync(IProgress<int> progress, CancellationToken token)
        {
            Checks++;
            return Task.CompletedTask;
        }
        public void Restart() => Restarts++;
    }

    [Fact]
    public async Task StartupChecksOnceAndManualChecksRemainAvailable()
    {
        var feed = new Feed();
        var service = new UpdateService(feed);
        await service.CheckAsync(false, TestContext.Current.CancellationToken);
        await service.CheckAsync(false, TestContext.Current.CancellationToken);
        Assert.Equal(1, feed.Checks);
        await service.CheckAsync(true, TestContext.Current.CancellationToken);
        Assert.Equal(2, feed.Checks);
        Assert.Throws<InvalidOperationException>(service.Restart);
        Assert.Equal(0, feed.Restarts);
    }

    [Fact]
    public async Task StagedUpdateNeedsAnExplicitRestart()
    {
        var feed = new Feed { ReadyVersion = "2.0.0" };
        var service = new UpdateService(feed);
        await service.CheckAsync(false, TestContext.Current.CancellationToken);
        Assert.Equal("2.0.0", service.Ready);
        Assert.Equal(0, feed.Restarts);
        service.Restart();
        Assert.Equal(1, feed.Restarts);
        feed.ReadyVersion = null;
        Assert.Throws<InvalidOperationException>(service.Restart);
    }
}
