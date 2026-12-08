using RadialConvert.Services;
using Xunit;

namespace RadialConvert.Tests;

public class ExplorerMenuTests
{
    [Fact]
    public void RequiresBothSystemExplorerAndAKnownMenuOwnerClass()
    {
        var shell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        Assert.True(ExplorerMenu.IsExplorerTarget(shell, "CabinetWClass"));
        Assert.False(ExplorerMenu.IsExplorerTarget(shell, "Notepad"));
        Assert.False(ExplorerMenu.IsExplorerTarget(@"C:\Temp\explorer.exe", "CabinetWClass"));
    }
}
