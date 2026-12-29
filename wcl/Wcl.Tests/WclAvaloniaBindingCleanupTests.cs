using System.ComponentModel;
using Avalonia.Controls;
using Wcl.Avalonia;
using Wcl.Parser;
using Xunit;

namespace Wcl.Tests;

[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class WclAvaloniaBindingCleanupTests
{
    public WclAvaloniaBindingCleanupTests(AvaloniaHeadlessFixture fixture) => _ = fixture;

    [Fact]
    public void ClosingRuntimeWindowDisposesSourceBindings()
    {
        const string xaml = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <TextBlock Text="{Binding Value}" />
            </Window>
            """;
        var source = new ObservableModel("before close");
        var window = new WclAvaloniaBuilder().BuildRuntimeWindow(WclXamlParser.Parse(xaml), source);
        var text = Assert.IsType<TextBlock>(window.Content);

        Assert.Equal("before close", text.Text);
        Assert.Equal(1, source.ActiveSubscriptions);
        source.Value = "live update";
        Assert.Equal("live update", text.Text);

        window.Close();
        Assert.Equal(0, source.ActiveSubscriptions);
        source.Value = "after close";
        Assert.Equal("live update", text.Text);
    }

    private sealed class ObservableModel(string value) : INotifyPropertyChanged
    {
        private string _value = value;
        private PropertyChangedEventHandler? _propertyChanged;

        public int ActiveSubscriptions { get; private set; }

        public string Value
        {
            get => _value;
            set
            {
                if (_value == value) return;
                _value = value;
                _propertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged
        {
            add
            {
                _propertyChanged += value;
                ActiveSubscriptions++;
            }
            remove
            {
                _propertyChanged -= value;
                ActiveSubscriptions--;
            }
        }
    }
}
