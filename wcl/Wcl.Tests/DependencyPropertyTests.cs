using Wcl.Runtime;
using Xunit;

namespace Wcl.Tests;

public sealed class DependencyPropertyTests
{
    [Fact]
    public void ReturnsDefaultThenLocalValueAndCanClearIt()
    {
        var owner = new SampleOwner();

        Assert.Equal(12, owner.GetValue(SampleOwner.CountProperty));
        Assert.False(owner.HasLocalValue(SampleOwner.CountProperty));

        owner.SetValue(SampleOwner.CountProperty, 24);
        Assert.Equal(24, owner.GetValue(SampleOwner.CountProperty));
        Assert.True(owner.HasLocalValue(SampleOwner.CountProperty));

        owner.ClearValue(SampleOwner.CountProperty);
        Assert.Equal(12, owner.GetValue(SampleOwner.CountProperty));
        Assert.False(owner.HasLocalValue(SampleOwner.CountProperty));
    }

    [Fact]
    public void ValidatesValuesAndInvokesChangeCallback()
    {
        var owner = new SampleOwner();
        owner.SetValue(SampleOwner.CountProperty, 5);

        Assert.Equal((12, 5), owner.LastChange);
        Assert.Throws<ArgumentException>(() => owner.SetValue(SampleOwner.CountProperty, -1));
        Assert.Equal(5, owner.GetValue(SampleOwner.CountProperty));
    }

    [Fact]
    public void AttachedPropertyCanBeSetOnUnrelatedDependencyObject()
    {
        var target = new OtherObject();

        Assert.Equal(0, target.GetValue(SampleOwner.RowProperty));
        target.SetValue(SampleOwner.RowProperty, 3);

        Assert.Equal(3, target.GetValue(SampleOwner.RowProperty));
        Assert.True(target.HasLocalValue(SampleOwner.RowProperty));
    }

    [Fact]
    public void NonAttachedPropertyRejectsWrongOwnerType()
    {
        var target = new OtherObject();

        Assert.Throws<InvalidOperationException>(() =>
            target.GetValue(SampleOwner.CountProperty));
    }

    private sealed class SampleOwner : DependencyObject
    {
        public (int OldValue, int NewValue)? LastChange { get; private set; }

        public static readonly DependencyProperty<int> CountProperty =
            DependencyProperty<int>.Register<SampleOwner>(
                "Count",
                new PropertyMetadata<int>(12, value => value >= 0,
                    (owner, oldValue, newValue) =>
                        ((SampleOwner)owner).LastChange = (oldValue, newValue)));

        public static readonly DependencyProperty<int> RowProperty =
            DependencyProperty<int>.RegisterAttached<SampleOwner>(
                "Row",
                new PropertyMetadata<int>(0, value => value >= 0));
    }

    private sealed class OtherObject : DependencyObject { }
}
