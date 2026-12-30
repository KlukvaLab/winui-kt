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


    [Fact]
    public void DisposeDetachesCollectionAndSourceItemNotifications()
    {
        var person = new TrackingPerson("Ada");
        var source = new TrackingCollection(person);
        var view = new WclItemsSourceView { DisplayMemberPath = "Name", ItemsSource = source };

        Assert.Equal(1, source.ActiveSubscriptions);
        Assert.Equal(1, person.ActiveSubscriptions);

        view.Dispose();
        view.Dispose();

        Assert.Equal(0, source.ActiveSubscriptions);
        Assert.Equal(0, person.ActiveSubscriptions);
        Assert.Empty(view.SourceItems);
        Assert.Empty(view.DisplayValues);
        Assert.Throws<ObjectDisposedException>(() => view.ItemsSource = source);
        Assert.Throws<ObjectDisposedException>(() => view.SetStaticItems(Array.Empty<object?>()));
    }

    [Fact]
    public void ThrowingItemSubscriptionAccessorDoesNotAbortTheSnapshot()
    {
        var view = new WclItemsSourceView
        {
            DisplayMemberPath = "Name",
            ItemsSource = new object?[] { new ThrowingSubscriptionModel("Ada") }
        };

        Assert.Equal(new[] { "Ada" }, view.DisplayValues);
        view.Dispose();
    }

    [Fact]
    public void ThrowingCollectionSubscriptionAccessorKeepsEnumerableSnapshotUsable()
    {
        var source = new ThrowingCollectionSubscription("first", "second");
        var view = new WclItemsSourceView { ItemsSource = source };

        Assert.Equal(new object?[] { "first", "second" }, view.SourceItems);
        Assert.Equal(new[] { "first", "second" }, view.DisplayValues);
        view.Dispose();
    }

    [Fact]
    public void ViewRefreshesDisplayValuesWhenSourceItemPropertiesChange()
    {
        var first = new ObservableCollection<MutablePerson> { new("Ada") };
        var view = new WclItemsSourceView { DisplayMemberPath = "Name", ItemsSource = first };
        var changes = 0;
        view.Changed += (_, _) => changes++;

        first[0].Name = "Grace";

        Assert.Equal(new[] { "Grace" }, view.DisplayValues);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void ViewDetachesItemPropertyNotificationsWhenItemsLeaveTheSource()
    {
        var person = new MutablePerson("Ada");
        var source = new ObservableCollection<MutablePerson> { person };
        var view = new WclItemsSourceView { DisplayMemberPath = "Name", ItemsSource = source };
        var changes = 0;
        view.Changed += (_, _) => changes++;

        source.Clear();
        Assert.Empty(view.SourceItems);
        var afterRemoval = changes;
        person.Name = "Grace";

        Assert.Equal(afterRemoval, changes);
        Assert.Empty(view.DisplayValues);
    }
    [Fact]
    public void DisplayMemberPathRejectsIndexersAndContainsThrowingGetters()
    {
        var view = new WclItemsSourceView
        {
            DisplayMemberPath = "Item",
            ItemsSource = new object?[] { new IndexedModel(), new ThrowingDisplayModel() }
        };

        Assert.Equal(new[] { "", "" }, view.DisplayValues);

        view.DisplayMemberPath = "ThrowingValue";
        view.SetStaticItems(new object?[] { new ThrowingDisplayModel() });
        Assert.Equal(new[] { "" }, view.DisplayValues);
    }

    [Fact]
    public void ViewContainsThrowingToStringAndRejectsOversizedOrThrowingEnumerables()
    {
        var view = new WclItemsSourceView { ItemsSource = new object?[] { new ThrowingToStringModel() } };
        Assert.Equal(new[] { string.Empty }, view.DisplayValues);
        var previous = view.SourceItems;
        view.ItemsSource = new ThrowingEnumerable();
        Assert.Same(previous, view.SourceItems);
        view.ItemsSource = Enumerable.Range(0, 100_001);
        Assert.Same(previous, view.SourceItems);
    }

    private sealed class TrackingCollection(params object?[] items) : System.Collections.IEnumerable, System.Collections.Specialized.INotifyCollectionChanged
    {
        private readonly List<object?> _items = [.. items];
        private System.Collections.Specialized.NotifyCollectionChangedEventHandler? _collectionChanged;
        public int ActiveSubscriptions { get; private set; }
        public event System.Collections.Specialized.NotifyCollectionChangedEventHandler? CollectionChanged
        {
            add { _collectionChanged += value; ActiveSubscriptions++; }
            remove { _collectionChanged -= value; ActiveSubscriptions--; }
        }
        public System.Collections.IEnumerator GetEnumerator() => _items.GetEnumerator();
    }

    private sealed class TrackingPerson(string name) : System.ComponentModel.INotifyPropertyChanged
    {
        private System.ComponentModel.PropertyChangedEventHandler? _propertyChanged;
        public int ActiveSubscriptions { get; private set; }
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged
        {
            add { _propertyChanged += value; ActiveSubscriptions++; }
            remove { _propertyChanged -= value; ActiveSubscriptions--; }
        }
        public string Name { get; } = name;
    }

    private sealed class ThrowingCollectionSubscription(params object?[] items) : System.Collections.IEnumerable, System.Collections.Specialized.INotifyCollectionChanged
    {
        private readonly object?[] _items = items;
        public event System.Collections.Specialized.NotifyCollectionChangedEventHandler? CollectionChanged
        {
            add => throw new InvalidOperationException("custom collection event add failed");
            remove => throw new InvalidOperationException("custom collection event remove failed");
        }
        public System.Collections.IEnumerator GetEnumerator() => _items.GetEnumerator();
    }

    private sealed class ThrowingSubscriptionModel(string name) : System.ComponentModel.INotifyPropertyChanged
    {
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged
        {
            add => throw new InvalidOperationException("custom event add failed");
            remove => throw new InvalidOperationException("custom event remove failed");
        }
        public string Name { get; } = name;
    }

    private sealed class ThrowingToStringModel
    {
        public override string ToString() => throw new InvalidOperationException("ToString failed");
    }

    private sealed class ThrowingEnumerable : System.Collections.IEnumerable
    {
        public System.Collections.IEnumerator GetEnumerator() => throw new InvalidOperationException("enumeration failed");
    }

    private sealed class IndexedModel
    {
        public string this[int index] => index.ToString();
    }

    private sealed class ThrowingDisplayModel
    {
        public string ThrowingValue => throw new InvalidOperationException("getter failed");
    }

    private sealed record Person(Details Details);
    private sealed record Details(string Name);

    private sealed class MutablePerson(string name) : System.ComponentModel.INotifyPropertyChanged
    {
        private string _name = name;
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        public string Name
        {
            get => _name;
            set
            {
                if (_name == value) return;
                _name = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Name)));
            }
        }
    }
}
