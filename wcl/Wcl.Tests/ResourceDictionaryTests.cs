using Wcl.Runtime;
using Xunit;

namespace Wcl.Tests;

public sealed class ResourceDictionaryTests
{
    [Fact]
    public void StoresOrdinalKeysAndRejectsDuplicateEntries()
    {
        var resources = new WclResourceDictionary();
        var value = new object();
        resources.Add("Accent", value);
        Assert.Same(value, resources.Get("Accent"));
        Assert.Throws<ArgumentException>(() => resources.Add("Accent", new object()));
        Assert.False(resources.TryGetValue("accent", out _));
    }

    [Fact]
    public void SetReplacesAndRemoveDeletesLocalEntries()
    {
        var resources = new WclResourceDictionary();
        var first = new object();
        var second = new object();
        resources.Add("Item", first);
        resources.Set("Item", second);
        Assert.Same(second, resources.Get("Item"));
        Assert.True(resources.Remove("Item"));
        Assert.False(resources.Remove("Item"));
        Assert.False(resources.TryGetValue("Item", out _));
    }

    [Fact]
    public void MergedDictionariesUseReverseDeclarationPrecedenceAndLocalWins()
    {
        var first = new WclResourceDictionary();
        var second = new WclResourceDictionary();
        var local = new WclResourceDictionary();
        var firstValue = new object();
        var secondValue = new object();
        var localValue = new object();
        first.Add("Shared", firstValue);
        second.Add("Shared", secondValue);
        local.AddMergedDictionary(first);
        local.AddMergedDictionary(second);
        Assert.Same(secondValue, local.Get("Shared"));
        local.Add("Shared", localValue);
        Assert.Same(localValue, local.Get("Shared"));
    }

    [Fact]
    public void RejectsAddingTheSameMergedDictionaryTwice()
    {
        var merged = new WclResourceDictionary();
        var owner = new WclResourceDictionary();
        owner.AddMergedDictionary(merged);

        Assert.Throws<InvalidOperationException>(() => owner.AddMergedDictionary(merged));
        Assert.Single(owner.MergedDictionaries);
    }

    [Fact]
    public void MergedDictionaryChangesPropagateAndCanBeDetached()
    {
        var merged = new WclResourceDictionary();
        var owner = new WclResourceDictionary();
        owner.AddMergedDictionary(merged);
        var changes = 0;
        owner.Changed += (_, _) => changes++;
        merged.Add("Later", new object());
        Assert.Equal(1, changes);
        Assert.True(owner.TryGetValue("Later", out _));
        Assert.True(owner.RemoveMergedDictionary(merged));
        merged.Add("Detached", new object());
        Assert.Equal(2, changes);
        Assert.False(owner.TryGetValue("Detached", out _));
    }

    [Fact]
    public void RejectsMergedDictionaryCycles()
    {
        var first = new WclResourceDictionary();
        var second = new WclResourceDictionary();
        first.AddMergedDictionary(second);
        Assert.Throws<InvalidOperationException>(() => second.AddMergedDictionary(first));
        Assert.Throws<InvalidOperationException>(() => first.AddMergedDictionary(first));
    }

    [Fact]
    public void ElementLookupWalksVisualAncestorsAndHonorsNearestScope()
    {
        var root = new WclStackPanel();
        var nested = new WclStackPanel();
        var child = new WclTextBlock();
        var rootValue = new object();
        var nestedValue = new object();
        root.Resources.Add("Accent", rootValue);
        nested.Resources.Add("Accent", nestedValue);
        root.AddChild(nested);
        nested.AddChild(child);
        Assert.Same(nestedValue, child.FindResource("Accent"));
        Assert.Same(rootValue, root.FindResource("Accent"));
        Assert.False(child.TryFindResource("Missing", out _));
        var detached = new WclTextBlock();
        Assert.Throws<KeyNotFoundException>(() => detached.FindResource("Accent"));
    }
}


public sealed class ThemeResourceTests
{
    [Fact]
    public void ThemeDictionaryOverridesDefaultAndLocalEntryOverridesBoth()
    {
        var resources = new WclResourceDictionary(); var defaults = new WclResourceDictionary(); var dark = new WclResourceDictionary();
        defaults.Add("Accent", "default"); dark.Add("Accent", "dark");
        resources.SetThemeDictionary(WclThemeVariant.Default, defaults); resources.SetThemeDictionary(WclThemeVariant.Dark, dark);
        Assert.Equal("dark", resources.Get("Accent", WclThemeVariant.Dark));
        Assert.Equal("default", resources.Get("Accent", WclThemeVariant.Light));
        resources.Add("Accent", "local"); Assert.Equal("local", resources.Get("Accent", WclThemeVariant.Dark));
    }

    [Fact]
    public void ThemeDictionaryChangesPropagateAndRejectCycles()
    {
        var theme = new WclResourceDictionary(); var owner = new WclResourceDictionary(); owner.SetThemeDictionary(WclThemeVariant.Dark, theme);
        var changes = 0; owner.Changed += (_, _) => changes++;
        theme.Add("Accent", "dark"); Assert.Equal(1, changes);
        Assert.Throws<InvalidOperationException>(() => theme.AddMergedDictionary(owner));
        Assert.True(owner.RemoveThemeDictionary(WclThemeVariant.Dark)); theme.Set("Accent", "updated"); Assert.Equal(2, changes);
    }

    [Fact]
    public void RequestedThemeIsInheritedAndCanBeOverriddenLocally()
    {
        var root = new WclStackPanel { RequestedThemeVariant = WclThemeVariant.Dark }; var child = new WclTextBlock(); root.AddChild(child);
        Assert.Equal(WclThemeVariant.Dark, child.EffectiveThemeVariant);
        child.RequestedThemeVariant = WclThemeVariant.Light; Assert.Equal(WclThemeVariant.Light, child.EffectiveThemeVariant);
        root.RequestedThemeVariant = WclThemeVariant.Light; Assert.Equal(WclThemeVariant.Light, child.EffectiveThemeVariant);
        child.RequestedThemeVariant = null; Assert.Equal(WclThemeVariant.Light, child.EffectiveThemeVariant);
    }

    [Fact]
    public void DynamicResourceUpdatesOnDictionaryMutationAndThemeChange()
    {
        var root = new WclStackPanel(); var child = new WclTextBlock(); var light = new WclResourceDictionary(); var dark = new WclResourceDictionary();
        light.Add("Accent", "light-1"); dark.Add("Accent", "dark-1");
        root.Resources.SetThemeDictionary(WclThemeVariant.Light, light); root.Resources.SetThemeDictionary(WclThemeVariant.Dark, dark); root.AddChild(child);
        var observed = new List<string>(); using var binding = child.BindDynamicResource<string>("Accent", observed.Add);
        light.Set("Accent", "light-2"); root.RequestedThemeVariant = WclThemeVariant.Dark; dark.Set("Accent", "dark-2");
        Assert.Equal(new[] { "light-1", "light-2", "dark-1", "dark-2" }, observed);
    }

    [Fact]
    public void DynamicResourceRebindsWhenElementIsReparented()
    {
        var firstRoot = new WclStackPanel(); var secondRoot = new WclStackPanel(); var child = new WclTextBlock();
        firstRoot.Resources.Add("Accent", "first"); secondRoot.Resources.Add("Accent", "second"); firstRoot.AddChild(child);
        var observed = new List<string>(); using var binding = child.BindDynamicResource<string>("Accent", observed.Add);
        Assert.Equal("first", observed[^1]); firstRoot.RemoveChild(child); secondRoot.AddChild(child); Assert.Equal("second", observed[^1]);
    }
    [Fact]
    public void ThemeDictionariesExposeOnlyAReadOnlyView()
    {
        var resources = new WclResourceDictionary();
        var dictionary = new WclResourceDictionary();

        Assert.IsNotType<Dictionary<WclThemeVariant, WclResourceDictionary>>(resources.ThemeDictionaries);
        Assert.Throws<NotSupportedException>(() =>
            ((IDictionary<WclThemeVariant, WclResourceDictionary>)resources.ThemeDictionaries)
                .Add(WclThemeVariant.Dark, dictionary));
        Assert.False(resources.TryGetValue("Missing", WclThemeVariant.Dark, out _));
    }

    [Fact]
    public void DynamicResourceDescendantsRefreshWhenAnAncestorSubtreeIsReparented()
    {
        var firstRoot = new WclStackPanel();
        var secondRoot = new WclStackPanel();
        var subtree = new WclStackPanel();
        var child = new WclTextBlock();
        firstRoot.Resources.Add("Accent", "first");
        secondRoot.Resources.Add("Accent", "second");
        subtree.AddChild(child);
        firstRoot.AddChild(subtree);

        var observed = new List<string>();
        using var binding = child.BindDynamicResource<string>("Accent", observed.Add);
        Assert.Equal("first", observed[^1]);

        firstRoot.RemoveChild(subtree);
        secondRoot.AddChild(subtree);

        Assert.Equal("second", observed[^1]);
        Assert.Equal(new[] { "first", "second" }, observed);
    }

    [Fact]
    public void DynamicResourceRetriesSameResolvedValueAfterApplyCallbackThrows()
    {
        var root = new WclStackPanel();
        var resources = root.Resources;
        resources.Add("Accent", "initial");
        var attempts = 0;
        var observed = new List<string>();
        using var binding = root.BindDynamicResource<string>("Accent", value =>
        {
            attempts++;
            if (value == "next" && attempts == 2)
                throw new InvalidOperationException("Synthetic apply failure.");
            observed.Add(value);
        });

        Assert.Throws<InvalidOperationException>(() => resources.Set("Accent", new string("next".ToCharArray())));
        resources.Set("Accent", new string("next".ToCharArray()));

        Assert.Equal(3, attempts);
        Assert.Equal(new[] { "initial", "next" }, observed);
    }

}