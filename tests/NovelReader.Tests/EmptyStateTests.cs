using Bunit;
using NovelReader.Client.Components;

namespace NovelReader.Tests;

public sealed class EmptyStateTests : TestContext
{
    [Fact]
    public void Renders_title_message_and_action_link()
    {
        var cut = RenderComponent<EmptyState>(parameters => parameters
            .Add(p => p.Title, "Your library is empty")
            .Add(p => p.Message, "Add a novel to get started.")
            .Add(p => p.ActionHref, "/add")
            .Add(p => p.ActionText, "Add a novel"));

        Assert.Contains("Your library is empty", cut.Markup);
        Assert.Contains("href=\"/add\"", cut.Markup);
        Assert.Contains("Add a novel", cut.Markup);
    }
}
