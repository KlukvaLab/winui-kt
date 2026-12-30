using Wcl.Runtime;
using Xunit;

namespace Wcl.Tests;

public sealed class WclTemplateBindingLifecycleTests
{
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
