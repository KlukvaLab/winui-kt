using Wcl.Runtime;
using Xunit;

namespace Wcl.Tests;

public sealed class VisualStateSetterTests
{
    [Fact]
    public void SwitchingStateAppliesNewValueAndRestoresLocalValue()
    {
        var control = new WclButton();
        var part = new WclTextBlock { Name = "Label", Text = "local" };
        part.Text = "local";
        part.SetValue(WclTextBlock.TextProperty, "local");
        var group = new WclVisualStateGroup("CommonStates");
        var normal = new WclVisualState("Normal");
        var hover = new WclVisualState("PointerOver");
        normal.AddSetter(WclVisualStateManager.Setter<WclTextBlock, string>(
            "Label", WclTextBlock.TextProperty, "normal"));
        hover.AddSetter(WclVisualStateManager.Setter<WclTextBlock, string>(
            "Label", WclTextBlock.TextProperty, "hover"));
        group.AddState(normal);
        group.AddState(hover);
        var root = new WclStackPanel();
        root.AddChild(part);
        WclVisualStateManager.GetVisualStateGroups(root).Add(group);
        control.Template = new WclControlTemplate(_ => root);

        Assert.True(WclVisualStateManager.GoToState(control, "Normal"));
        Assert.Equal("normal", part.Text);
        Assert.True(WclVisualStateManager.GoToState(control, "PointerOver"));
        Assert.Equal("hover", part.Text);

        Assert.True(WclVisualStateManager.GoToState(control, "Normal"));
        Assert.Equal("normal", part.Text);
        Assert.True(part.HasLocalValue(WclTextBlock.TextProperty));
    }

    [Fact]
    public void LeavingStateWithoutSetterRestoresLatestLocalValue()
    {
        var control = new WclButton();
        var part = new WclTextBlock { Name = "Label", Text = "initial" };
        var group = new WclVisualStateGroup("CommonStates");
        var normal = new WclVisualState("Normal");
        var disabled = new WclVisualState("Disabled");
        normal.AddSetter(WclVisualStateManager.Setter<WclTextBlock, string>(
            "Label", WclTextBlock.TextProperty, "state"));
        group.AddState(normal);
        group.AddState(disabled);
        var root = new WclStackPanel();
        root.AddChild(part);
        WclVisualStateManager.GetVisualStateGroups(root).Add(group);
        control.Template = new WclControlTemplate(_ => root);

        Assert.True(WclVisualStateManager.GoToState(control, "Normal"));
        part.Text = "changed-local";
        Assert.Equal("state", part.Text);
        Assert.True(WclVisualStateManager.GoToState(control, "Disabled"));
        Assert.Equal("changed-local", part.Text);
    }

    [Fact]
    public void MissingOrWrongTargetDoesNotChangeCurrentStateOrOldValue()
    {
        var control = new WclButton();
        var part = new WclTextBlock { Name = "Label", Text = "initial" };
        var group = new WclVisualStateGroup("CommonStates");
        var normal = new WclVisualState("Normal");
        var bad = new WclVisualState("Bad");
        normal.AddSetter(WclVisualStateManager.Setter<WclTextBlock, string>(
            "Label", WclTextBlock.TextProperty, "normal"));
        bad.AddSetter(WclVisualStateManager.Setter<WclTextBlock, string>(
            "Missing", WclTextBlock.TextProperty, "bad"));
        group.AddState(normal);
        group.AddState(bad);
        var root = new WclStackPanel();
        root.AddChild(part);
        WclVisualStateManager.GetVisualStateGroups(root).Add(group);
        control.Template = new WclControlTemplate(_ => root);
        Assert.True(WclVisualStateManager.GoToState(control, "Normal"));

        Assert.Throws<InvalidOperationException>(() => WclVisualStateManager.GoToState(control, "Bad"));
        Assert.Same(normal, group.CurrentState);
        Assert.Equal("normal", part.Text);
    }

    [Fact]
    public void PublicCreateFactoryProducesAUsableSetter()
    {
        var control = new WclButton();
        var part = new WclTextBlock { Name = "Label", Text = "initial" };
        var group = new WclVisualStateGroup("CommonStates");
        var state = new WclVisualState("Ready");
        state.AddSetter(WclVisualStateSetter.Create<WclTextBlock, string>(
            "Label", WclTextBlock.TextProperty, "from public factory"));
        group.AddState(state);
        var root = new WclStackPanel();
        root.AddChild(part);
        WclVisualStateManager.GetVisualStateGroups(root).Add(group);
        control.Template = new WclControlTemplate(_ => root);

        Assert.True(WclVisualStateManager.GoToState(control, "Ready"));
        Assert.Equal("from public factory", part.Text);
    }

    [Fact]
    public void NullableDependencyPropertyCanBeSetToNull()
    {
        var control = new WclButton();
        var presenter = new WclContentPresenter { Content = "initial" };
        var group = new WclVisualStateGroup("ContentStates");
        var clear = new WclVisualState("Clear");
        clear.AddSetter(WclVisualStateManager.Setter<WclContentPresenter, object?>(
            "Presenter", WclContentPresenter.ContentProperty, null));
        group.AddState(clear);
        var root = new WclStackPanel();
        presenter.Name = "Presenter";
        root.AddChild(presenter);
        WclVisualStateManager.GetVisualStateGroups(root).Add(group);
        control.Template = new WclControlTemplate(_ => root);

        Assert.True(WclVisualStateManager.GoToState(control, "Clear"));
        Assert.Null(presenter.Content);
    }

    [Fact]
    public void IndependentGroupsCanSetDifferentProperties()
    {
        var control = new WclButton();
        var part = new WclTextBlock { Name = "Label" };
        var common = new WclVisualStateGroup("CommonStates");
        var focus = new WclVisualStateGroup("FocusStates");
        var hover = new WclVisualState("PointerOver");
        var focused = new WclVisualState("Focused");
        hover.AddSetter(WclVisualStateManager.Setter<WclTextBlock, string>(
            "Label", WclTextBlock.TextProperty, "hover"));
        focused.AddSetter(WclVisualStateManager.Setter<WclTextBlock, double>(
            "Label", FrameworkElement.OpacityProperty, 0.5));
        common.AddState(hover);
        focus.AddState(focused);
        var root = new WclStackPanel();
        root.AddChild(part);
        var groups = WclVisualStateManager.GetVisualStateGroups(root);
        groups.Add(common);
        groups.Add(focus);
        control.Template = new WclControlTemplate(_ => root);

        Assert.True(WclVisualStateManager.GoToState(control, "PointerOver"));
        Assert.True(WclVisualStateManager.GoToState(control, "Focused"));
        Assert.Equal("hover", part.Text);
        Assert.Equal(0.5, part.Opacity);
    }
}
