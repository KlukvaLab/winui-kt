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
        Assert.Same(normal, common.States[0]);
        Assert.Equal(1, control.ApplyCount);
    }

    [Fact]
    public void GeneratedDurationIsStoredAndRejectsOutOfRangeValues()
    {
        var group = new WclVisualStateGroup("CommonStates");
        group.GeneratedDuration = TimeSpan.FromMilliseconds(250);

        Assert.Equal(TimeSpan.FromMilliseconds(250), group.GeneratedDuration);
        Assert.Throws<ArgumentOutOfRangeException>(() => group.GeneratedDuration = TimeSpan.FromMinutes(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => group.GeneratedDuration = TimeSpan.FromMilliseconds(-1));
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
    public void GroupScopedTransitionOnlyChangesTheRequestedGroup()
    {
        var control = new TestControl();
        var root = new WclTextBlock();
        var common = new WclVisualStateGroup("CommonStates");
        var focus = new WclVisualStateGroup("FocusStates");
        var commonNormal = new WclVisualState("Normal");
        var unfocused = new WclVisualState("Unfocused");
        var focused = new WclVisualState("Focused");
        common.AddState(commonNormal);
        focus.AddState(unfocused);
        focus.AddState(focused);
        var groups = WclVisualStateManager.GetVisualStateGroups(root);
        groups.Add(common);
        groups.Add(focus);
        control.Template = new WclControlTemplate(_ => root);

        Assert.True(WclVisualStateManager.GoToState(control, "CommonStates", "Normal"));
        Assert.True(WclVisualStateManager.GoToState(control, "FocusStates", "Unfocused"));
        Assert.True(WclVisualStateManager.GoToState(control, "FocusStates", "Focused"));

        Assert.Same(commonNormal, common.CurrentState);
        Assert.Same(focused, focus.CurrentState);
        Assert.False(WclVisualStateManager.GoToState(control, "MissingGroup", "Normal"));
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
    public void GroupCannotBeAttachedToTwoTemplateRoots()
    {
        var firstRoot = new WclTextBlock();
        var secondRoot = new WclTextBlock();
        var group = new WclVisualStateGroup("CommonStates");
        group.AddState(new WclVisualState("Normal"));
        WclVisualStateManager.GetVisualStateGroups(firstRoot).Add(group);

        Assert.Throws<InvalidOperationException>(() =>
            WclVisualStateManager.GetVisualStateGroups(secondRoot).Add(group));
    }

    [Fact]
    public void StateNamesMustBeUniqueAcrossGroupsOnOneRoot()
    {
        var root = new WclTextBlock();
        var groups = WclVisualStateManager.GetVisualStateGroups(root);
        var first = new WclVisualStateGroup("CommonStates");
        first.AddState(new WclVisualState("Normal"));
        groups.Add(first);

        var second = new WclVisualStateGroup("FocusStates");
        second.AddState(new WclVisualState("Normal"));
        Assert.Throws<InvalidOperationException>(() => groups.Add(second));
    }

    [Fact]
    public void StateChangesRaiseChangingAndChangedEventsInOrder()
    {
        var control = new TestControl();
        var root = new WclTextBlock();
        var group = new WclVisualStateGroup("CommonStates");
        var normal = new WclVisualState("Normal");
        var hover = new WclVisualState("PointerOver");
        group.AddState(normal);
        group.AddState(hover);
        WclVisualStateManager.GetVisualStateGroups(root).Add(group);
        control.Template = new WclControlTemplate(_ => root);

        var events = new List<string>();
        group.CurrentStateChanging += (_, args) =>
        {
            events.Add("changing");
            Assert.Null(args.OldState);
            Assert.Same(normal, args.NewState);
        };
        group.CurrentStateChanged += (_, args) =>
        {
            events.Add("changed");
            Assert.Same(normal, args.NewState);
            Assert.Same(normal, group.CurrentState);
        };

        Assert.True(WclVisualStateManager.GoToState(control, "Normal"));
        Assert.Equal(new[] { "changing", "changed" }, events);
    }

    [Fact]
    public void ContentWithoutControlTemplateCannotExposeVisualStates()
    {
        var control = new TestControl();
        var root = new WclTextBlock();
        var group = new WclVisualStateGroup("CommonStates");
        group.AddState(new WclVisualState("Normal"));
        WclVisualStateManager.GetVisualStateGroups(root).Add(group);
        control.Content = root;

        Assert.False(WclVisualStateManager.GoToState(control, "Normal"));
        Assert.Null(group.CurrentState);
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
