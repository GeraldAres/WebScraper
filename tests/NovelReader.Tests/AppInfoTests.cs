using NovelReader.Shared;

namespace NovelReader.Tests;

public sealed class AppInfoTests
{
    [Fact]
    public void Exposes_product_name_and_version()
    {
        Assert.Equal("Web Novel Offline Reader", AppInfo.Name);
        Assert.False(string.IsNullOrWhiteSpace(AppInfo.Version));
    }
}
