using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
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

    [Theory]
    [InlineData("ItemsControl")]
    [InlineData("ComboBox")]
    [InlineData("ListView")]
    public void DetachedItemControlsSkipQueuedSyncAndResynchronizeWhenReattached(string controlType)
    {
        var xaml = "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><StackPanel><"
            + controlType + " ItemsSource=\"{Binding Items}\" DisplayMemberPath=\"Name\" /></StackPanel></Window>";
        var model = new ItemsModel();
        var initialItem = new TrackingItem("initial");
        model.Items.Add(initialItem);
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), model);
        var presenter = Assert.IsType<WclAvaloniaPresenter>(window.Content);
        var nativeItems = Assert.Single(presenter.Children.OfType<ItemsControl>());
        var wasAttached = false;
        var wasDetached = false;
        var reattached = false;
        nativeItems.AttachedToVisualTree += (_, _) =>
        {
            if (wasDetached) reattached = true;
            wasAttached = true;
        };
        nativeItems.DetachedFromVisualTree += (_, _) => wasDetached = true;
        TrackingItem? queuedItem = null;
        TrackingItem? detachedItem = null;
        TrackingItem? attachedWorkerItem = null;

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.True(wasAttached, $"The native {controlType} should attach after showing its Window.");
            Assert.Single(nativeItems.Items);
            Assert.Equal(1, initialItem.ActiveSubscriptions);

            // The Runtime model currently has a documented single-thread ownership
            // contract. This test narrowly exercises the Avalonia adapter's queued
            // native synchronization behavior for an already-delivered notification.
            queuedItem = new TrackingItem("queued");
            var worker = new Thread(() => model.Items.Add(queuedItem));
            worker.Start();
            Assert.True(worker.Join(TimeSpan.FromSeconds(5)), "The collection notification worker did not finish.");
            Assert.Equal(1, queuedItem.ActiveSubscriptions);
            presenter.Children.Remove(nativeItems);
            Assert.True(wasDetached, $"Removing the native {controlType} should raise DetachedFromVisualTree.");
            Dispatcher.UIThread.RunJobs();

            Assert.Single(nativeItems.Items);

            Assert.True(Dispatcher.UIThread.CheckAccess(), "The test continuation should run on the Avalonia UI thread.");
            detachedItem = new TrackingItem("detached-ui");
            model.Items.Add(detachedItem);
            Assert.Equal(1, detachedItem.ActiveSubscriptions);
            Assert.Single(nativeItems.Items);

            presenter.Children.Add(nativeItems);
            Dispatcher.UIThread.RunJobs();
            Assert.True(reattached, $"Reinserting the native {controlType} should raise AttachedToVisualTree again.");
            Assert.Equal(3, nativeItems.Items.Count);

            attachedWorkerItem = new TrackingItem("attached-worker");
            var attachedWorker = new Thread(() => model.Items.Add(attachedWorkerItem));
            attachedWorker.Start();
            Assert.True(attachedWorker.Join(TimeSpan.FromSeconds(5)), "The attached collection notification worker did not finish.");
            Assert.Equal(3, nativeItems.Items.Count);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(4, nativeItems.Items.Count);
            Assert.Equal(1, attachedWorkerItem.ActiveSubscriptions);
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }

        Assert.Equal(0, model.Items.ActiveSubscriptions);
        Assert.Equal(0, initialItem.ActiveSubscriptions);
        Assert.Equal(0, queuedItem!.ActiveSubscriptions);
        Assert.Equal(0, detachedItem!.ActiveSubscriptions);
        Assert.Equal(0, attachedWorkerItem!.ActiveSubscriptions);
    }

    private sealed class ItemsModel
    {
        public TrackingCollection Items { get; } = new();
    }

    private sealed class TrackingItem(string name) : INotifyPropertyChanged
    {
        private PropertyChangedEventHandler? _propertyChanged;
        public int ActiveSubscriptions { get; private set; }
        public string Name { get; } = name;
        public event PropertyChangedEventHandler? PropertyChanged
        {
            add { _propertyChanged += value; ActiveSubscriptions++; }
            remove { _propertyChanged -= value; ActiveSubscriptions--; }
        }
    }

    private sealed class TrackingCollection : IEnumerable, INotifyCollectionChanged
    {
        private readonly List<object?> _items = [];
        private NotifyCollectionChangedEventHandler? _collectionChanged;

        public int ActiveSubscriptions { get; private set; }

        public event NotifyCollectionChangedEventHandler? CollectionChanged
        {
            add
            {
                _collectionChanged += value;
                ActiveSubscriptions++;
            }
            remove
            {
                _collectionChanged -= value;
                ActiveSubscriptions--;
            }
        }

        public void Add(object? item)
        {
            _items.Add(item);
            _collectionChanged?.Invoke(this,
                new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, item));
        }

        public IEnumerator GetEnumerator() => _items.GetEnumerator();
    }
}
