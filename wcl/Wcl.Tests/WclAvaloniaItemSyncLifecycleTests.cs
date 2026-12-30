using System.Collections.ObjectModel;
using System.Threading;
using Avalonia.Controls;
using Avalonia.Threading;
using Wcl.Avalonia;
using Wcl.Controls;
using Wcl.Parser;
using Xunit;

namespace Wcl.Tests;

[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class WclAvaloniaItemSyncLifecycleTests
{
    public WclAvaloniaItemSyncLifecycleTests(AvaloniaHeadlessFixture fixture) => _ = fixture;

    [Fact]
    public void DetachedItemsControlSkipsQueuedSyncAndResynchronizesWhenReattached()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <StackPanel>
                    <ItemsControl ItemsSource="{Binding Items}" />
                </StackPanel>
            </Window>
            """;
        var model = new ItemsModel();
        model.Items.Add("initial");
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var nativeItems = Assert.Single(presenter.Children.OfType<WclItemsControl>());
        var wasAttached = false;
        var wasDetached = false;
        var reattached = false;
        nativeItems.AttachedToVisualTree += (_, _) =>
        {
            if (wasDetached) reattached = true;
            wasAttached = true;
        };
        nativeItems.DetachedFromVisualTree += (_, _) => wasDetached = true;

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.True(wasAttached, "The native ItemsControl should attach after showing its Window.");
            Assert.Single(nativeItems.Items);

            // The Runtime model currently has a documented single-thread ownership
            // contract. This test narrowly exercises the Avalonia adapter's queued
            // native synchronization behavior for an already-delivered notification.
            var worker = new Thread(() => model.Items.Add("queued"));
            worker.Start();
            Assert.True(worker.Join(TimeSpan.FromSeconds(5)), "The collection notification worker did not finish.");
            presenter.Children.Remove(nativeItems);
            Assert.True(wasDetached, "Removing the native ItemsControl should raise DetachedFromVisualTree.");
            Dispatcher.UIThread.RunJobs();

            Assert.Single(nativeItems.Items);

            presenter.Children.Add(nativeItems);
            Dispatcher.UIThread.RunJobs();
            Assert.True(reattached, "Reinserting the native ItemsControl should raise AttachedToVisualTree again.");
            Assert.Equal(2, nativeItems.Items.Count);
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }

    private sealed class ItemsModel
    {
        public ObservableCollection<string> Items { get; } = [];
    }
}
