using Wcl.Runtime;
using Xunit;

namespace Wcl.Tests;

public sealed class WclTemplateBindingLifecycleTests
{
    [Fact]
    public void FailedLiveApplyDoesNotEscapeAndLaterUpdatesCanRecover()
    {
        var source = new WclControl();
        var target = new WclTextBlock();
        var shouldThrow = false;
        var applyCalls = 0;
        using var binding = WclTemplateBindingExpression.Bind(source, target,
            nameof(FrameworkElement.Opacity), value =>
            {
                applyCalls++;
                if (shouldThrow) throw new InvalidOperationException("live template apply failed");
                target.Opacity = Assert.IsType<double>(value);
            });

        source.Opacity = 0.25;
        Assert.Equal(0.25, target.Opacity);

        shouldThrow = true;
        var exception = Record.Exception(() => source.Opacity = 0.5);
        Assert.Null(exception);
        Assert.Equal(0.25, target.Opacity);

        shouldThrow = false;
        source.Opacity = 0.75;
        Assert.Equal(0.75, target.Opacity);
        Assert.Equal(4, applyCalls);

        binding.Dispose();
        source.Opacity = 0.9;
        Assert.Equal(4, applyCalls);
    }

    [Fact]
    public void FailedInitialApplyDetachesSourceStateSubscription()
    {
        var source = new WclControl();
        var target = new WclTextBlock();
        var applyCalls = 0;

        var exception = Record.Exception(() =>
            WclTemplateBindingExpression.Bind(source, target, nameof(FrameworkElement.Opacity), _ =>
            {
                applyCalls++;
                throw new InvalidOperationException("initial template apply failed");
            }));

        Assert.IsType<InvalidOperationException>(exception);
        Assert.Equal(1, applyCalls);

        var sourceChange = Record.Exception(() => source.Opacity = 0.5);

        Assert.Null(sourceChange);
        Assert.Equal(1, applyCalls);
    }
}
