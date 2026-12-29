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
    [Fact]
    public void ThemeLookupUsesLocalThenMatchingThemeThenDefaultThenMerged()
    {
        var resources = new WclResourceDictionary();
        var merged = new WclResourceDictionary();
        var light = new WclResourceDictionary();
        var dark = new WclResourceDictionary();
        var fallback = new WclResourceDictionary();
        var mergedValue = new object();
        var lightValue = new object();
        var darkValue = new object();
        var fallbackValue = new object();
        var localValue = new object();

        merged.Add("Shared", mergedValue);
        light.Add("Shared", lightValue);
        dark.Add("Shared", darkValue);
        fallback.Add("FallbackOnly", fallbackValue);
        resources.AddMergedDictionary(merged);
        resources.SetThemeDictionary(WclTheme.Light, light);
        resources.SetThemeDictionary(WclTheme.Dark, dark);
        resources.SetThemeDictionary(WclTheme.Default, fallback);

        Assert.Same(lightValue, resources.Get("Shared", WclTheme.Light));
        Assert.Same(darkValue, resources.Get("Shared", WclTheme.Dark));
        Assert.Same(fallbackValue, resources.Get("FallbackOnly", WclTheme.Dark));
        Assert.Same(mergedValue, resources.Get("Shared", WclTheme.Default));

        resources.Add("Shared", localValue);
        Assert.Same(localValue, resources.Get("Shared", WclTheme.Dark));
    }

    [Fact]
    public void ThemeDictionaryChangesPropagateAndCanBeDetached()
    {
        var theme = new WclResourceDictionary();
        var owner = new WclResourceDictionary();
        owner.SetThemeDictionary(WclTheme.Dark, theme);
        var changes = 0;
        owner.Changed += (_, _) => changes++;

        theme.Add("Accent", new object());
        Assert.Equal(1, changes);
        Assert.True(owner.TryGetValue("Accent", WclTheme.Dark, out _));

        Assert.True(owner.RemoveThemeDictionary(WclTheme.Dark));
        theme.Add("Detached", new object());
        Assert.Equal(2, changes);
        Assert.False(owner.TryGetValue("Detached", WclTheme.Dark, out _));
    }

    [Fact]
    public void ThemeDictionariesRejectDuplicateInstancesAndCycles()
    {
        var owner = new WclResourceDictionary();
        var nested = new WclResourceDictionary();
        owner.SetThemeDictionary(WclTheme.Dark, nested);
        Assert.Throws<InvalidOperationException>(() => owner.AddMergedDictionary(nested));
        Assert.Throws<InvalidOperationException>(() => nested.SetThemeDictionary(WclTheme.Light, owner));
    }

    [Fact]
    public void FrameworkElementsInheritThemeAndUseItForResourceLookup()
    {
        var root = new WclStackPanel();
        var child = new WclTextBlock();
        var dark = new WclResourceDictionary();
        var light = new WclResourceDictionary();
        var darkValue = new object();
        var lightValue = new object();
        dark.Add("Accent", darkValue);
        light.Add("Accent", lightValue);
        root.Resources.SetThemeDictionary(WclTheme.Dark, dark);
        root.Resources.SetThemeDictionary(WclTheme.Light, light);
        root.RequestedTheme = WclTheme.Dark;
        root.AddChild(child);

        Assert.Equal(WclTheme.Dark, child.ActualTheme);
        Assert.Same(darkValue, child.FindResource("Accent"));

        child.RequestedTheme = WclTheme.Light;
        Assert.Equal(WclTheme.Light, child.ActualTheme);
        Assert.Same(lightValue, child.FindResource("Accent"));

        child.RequestedTheme = WclTheme.Default;
        root.RequestedTheme = WclTheme.Light;
        Assert.Equal(WclTheme.Light, child.ActualTheme);
        Assert.Same(lightValue, child.FindResource("Accent"));

        root.RemoveChild(child);
        Assert.Equal(WclTheme.Light, child.ActualTheme);
    }

}