using Bunit;
using NovelReader.Client.Components;

namespace NovelReader.Tests;

public sealed class ProgressBarTests : TestContext
{
    [Fact]
    public void Renders_clamped_percentage_and_accessible_name()
    {
        var cut = RenderComponent<ProgressBar>(parameters => parameters
            .Add(p => p.Value, 1)
            .Add(p => p.Max, 2)
            .Add(p => p.Label, "Download"));

        Assert.Contains("50%", cut.Markup);
        Assert.Contains("aria-valuenow=\"50\"", cut.Markup);
        Assert.Contains("aria-label=\"Download\"", cut.Markup);
    }
}
