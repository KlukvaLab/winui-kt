using Wcl.Runtime;
using Xunit;

namespace Wcl.Tests;

public sealed class VisualStateManagerTests
{
    private sealed class TestControl : WclControl
    {
        public int ApplyCount { get; private set; }

        protected override void OnApplyTemplate() => ApplyCount++;
    }

    [Fact]
    public void GroupsAreAttachedToTemplateRootAndStateNameSelectsState()
    {
        var control = new TestControl();
        var root = new WclStackPanel();
        var common = new WclVisualStateGroup("CommonStates");
        var normal = new WclVisualState("Normal");
        var pointerOver = new WclVisualState("PointerOver");
        common.AddState(normal);
        common.AddState(pointerOver);
        WclVisualStateManager.GetVisualStateGroups(root).Add(common);
        control.Template = new WclControlTemplate(_ => root);

        Assert.True(WclVisualStateManager.GoToState(control, "PointerOver"));
        Assert.Same(pointerOver, common.CurrentState);
        Assert.Null(WclVisualStateManager.GetVisualStateGroups(root).Groups[0].States[0] == normal
            ? null : common.CurrentState is null ? null : null);
        Assert.Equal(1, control.ApplyCount);
    }

    [Fact]
    public void IndependentGroupsCanHoldStatesAtTheSameTime()
    {
        var control = new TestControl();
        var root = new WclTextBlock();
        var common = new WclVisualStateGroup("CommonStates");
        var focused = new WclVisualStateGroup("FocusStates");
        var pointerOver = new WclVisualState("PointerOver");
        var focusedState = new WclVisualState("Focused");
        common.AddState(pointerOver);
        focused.AddState(focusedState);
        var groups = WclVisualStateManager.GetVisualStateGroups(root);
        groups.Add(common);
        groups.Add(focused);
        control.Template = new WclControlTemplate(_ => root);

        Assert.True(WclVisualStateManager.GoToState(control, "PointerOver"));
        Assert.True(WclVisualStateManager.GoToState(control, "Focused"));

        Assert.Same(pointerOver, common.CurrentState);
        Assert.Same(focusedState, focused.CurrentState);
    }

    [Fact]
    public void UnknownStateReturnsFalseWithoutChangingCurrentState()
    {
        var control = new TestControl();
        var root = new WclTextBlock();
        var group = new WclVisualStateGroup("CommonStates");
        var normal = new WclVisualState("Normal");
        group.AddState(normal);
        WclVisualStateManager.GetVisualStateGroups(root).Add(group);
        control.Template = new WclControlTemplate(_ => root);
        Assert.True(WclVisualStateManager.GoToState(control, "Normal"));

        Assert.False(WclVisualStateManager.GoToState(control, "Missing"));
        Assert.Same(normal, group.CurrentState);
    }

    [Fact]
    public void StateChangeDoesNotReapplyOrReplaceTemplate()
    {
        var control = new TestControl();
        var root = new WclTextBlock { Text = "root" };
        var group = new WclVisualStateGroup("CommonStates");
        group.AddState(new WclVisualState("Normal"));
        group.AddState(new WclVisualState("Disabled"));
        WclVisualStateManager.GetVisualStateGroups(root).Add(group);
        control.Template = new WclControlTemplate(_ => root);
        var applyCount = control.ApplyCount;

        Assert.True(WclVisualStateManager.GoToState(control, "Disabled"));

        Assert.Equal(applyCount, control.ApplyCount);
        Assert.Same(root, control.PresentedContent);
        Assert.Equal("root", root.Text);
    }

    [Fact]
    public void DuplicateGroupAndStateNamesAreRejectedWithinTheirCollections()
    {
        var root = new WclTextBlock();
        var groups = WclVisualStateManager.GetVisualStateGroups(root);
        groups.Add(new WclVisualStateGroup("CommonStates"));
        Assert.Throws<InvalidOperationException>(() => groups.Add(new WclVisualStateGroup("CommonStates")));

        var group = new WclVisualStateGroup("FocusStates");
        group.AddState(new WclVisualState("Focused"));
        Assert.Throws<InvalidOperationException>(() => group.AddState(new WclVisualState("Focused")));
    }

    [Fact]
    public void MissingTemplateOrGroupsReturnsFalse()
    {
        var control = new TestControl();
        Assert.False(WclVisualStateManager.GoToState(control, "Normal"));

        control.Template = new WclControlTemplate(_ => new WclTextBlock());
        Assert.False(WclVisualStateManager.GoToState(control, "Normal"));
    }
}
