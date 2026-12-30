using System.Collections.ObjectModel;
using Wcl.Runtime;
using Xunit;

namespace Wcl.Tests;

public sealed class WclItemsSourceViewTests
{
    [Fact]
    public void ViewSnapshotsObservableSourceAndResolvesNestedDisplayMemberPath()
    {
        var first = new ObservableCollection<Person>
        {
            new(new Details("Ada")),
            new(new Details("Grace"))
        };
        var view = new WclItemsSourceView { DisplayMemberPath = "Details.Name", ItemsSource = first };
        var changes = 0;
        view.Changed += (_, _) => changes++;

        Assert.Equal(new[] { "Ada", "Grace" }, view.DisplayValues);
        Assert.Same(first[0], view.SourceItems[0]);

        first.Add(new Person(new Details("Linus")));
        Assert.Equal(new[] { "Ada", "Grace", "Linus" }, view.DisplayValues);
        Assert.Equal(1, changes);

        view.DisplayMemberPath = "Details.Missing";
        Assert.Equal(new[] { "", "", "" }, view.DisplayValues);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void ViewDetachesPreviousObservableSourceWhenReplacedOrMadeStatic()
    {
        var first = new ObservableCollection<string> { "first" };
        var second = new ObservableCollection<string> { "second" };
        var view = new WclItemsSourceView { ItemsSource = first };

        view.ItemsSource = second;
        first.Add("ignored");
        Assert.Equal(new[] { "second" }, view.DisplayValues);

        view.SetStaticItems(new object?[] { "static" });
        second.Add("ignored too");
        Assert.Equal(new object?[] { "static" }, view.SourceItems);
        Assert.Equal(new[] { "static" }, view.DisplayValues);
    }

    private sealed record Person(Details Details);
    private sealed record Details(string Name);
}
