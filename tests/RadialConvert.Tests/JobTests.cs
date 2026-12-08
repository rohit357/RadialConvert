using RadialConvert.Core;
using RadialConvert.Core.Backends;
using Xunit;

namespace RadialConvert.Tests;

public class JobTests
{
    [Theory]
    [InlineData(WheelState.Done)]
    [InlineData(WheelState.Cancelled)]
    [InlineData(WheelState.Failed)]
    public void ConversionIgnoresOutsideAndRequiresExplicitConfirmation(WheelState result)
    {
        var job = new WheelJob();
        Assert.True(job.CloseOnOutside);
        job.Start();
        Assert.False(job.CloseOnOutside);
        var now = DateTimeOffset.UtcNow;
        Assert.False(job.RequestCancel(now));
        Assert.False(job.RequestCancel(now.AddSeconds(4)));
        Assert.True(job.RequestCancel(now.AddSeconds(5)));
        job.Finish(result);
        Assert.Equal(result, job.State);
        Assert.Equal(result == WheelState.Done, job.CloseOnOutside);
    }

    [Fact]
    public void ProgressUsesMediaTimeAndScalesDeadline()
    {
        var progress = MediaProgress.Parse("out_time_us=15000000", 60, TimeSpan.FromSeconds(2));
        Assert.Equal(25, progress!.Percent);
        Assert.Equal(TimeSpan.FromSeconds(6), progress.Eta);
        Assert.Null(MediaProgress.Parse("out_time_us=N/A", 60, TimeSpan.Zero));
        Assert.Null(MediaProgress.Parse("out_time_us=100", null, TimeSpan.Zero));
        Assert.True(MediaProgress.TimeoutFor(3600) > MediaProgress.TimeoutFor(100));
    }

    [Fact]
    public async Task TwoLeasesQueueTheThirdAndReleaseOnCancel()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            using var first = await EncoderSlots.AcquireAsync(default, () => { }, dir);
            using var second = await EncoderSlots.AcquireAsync(default, () => { }, dir);
            using var cancel = new CancellationTokenSource();
            bool queued = false;
            var waiting = EncoderSlots.AcquireAsync(cancel.Token, () => queued = true, dir);
            Assert.True(queued);
            Assert.False(waiting.IsCompleted);
            cancel.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await waiting);
            second.Dispose();
            using var third = await EncoderSlots.AcquireAsync(default, () => { }, dir);
        }
        finally { Directory.Delete(dir, true); }
    }

    private sealed class TestTool(string executable) : ProcessConverter(executable);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PartialOutputPublishedOnlyOnSuccess(bool success)
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var input = Path.Combine(dir,"source.txt");
            await File.WriteAllTextAsync(input,"source");
            var tool = new TestTool(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"));
            var route = new Conversion("bin","test",["-NoProfile","-Command",
                $"[IO.File]::WriteAllText('{{output}}','data'); exit {(success ? 0 : 1)}"]);
            if (success)
                Assert.Equal("data", await File.ReadAllTextAsync(await tool.ConvertAsync(input, route, default)));
            else
            {
                await Assert.ThrowsAsync<ToolFailure>(() => tool.ConvertAsync(input, route, default));
                Assert.False(File.Exists(Path.ChangeExtension(input,"bin")));
            }
            Assert.Empty(Directory.GetFiles(dir,".radial-*"));
        }
        finally { Directory.Delete(dir,true); }
    }
}
