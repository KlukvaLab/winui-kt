using Xunit;
using Avalonia;
using Avalonia.Headless;

namespace Wcl.Tests;

public sealed class AvaloniaHeadlessFixture
{
    public AvaloniaHeadlessFixture()
    {
        AppBuilder.Configure<HeadlessTestApplication>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions())
            .SetupWithoutStarting();
    }

    private sealed class HeadlessTestApplication : Application
    {
    }
}

[CollectionDefinition("Avalonia headless")]
public sealed class AvaloniaHeadlessCollection : ICollectionFixture<AvaloniaHeadlessFixture>
{
    public const string Name = "Avalonia headless";
}
