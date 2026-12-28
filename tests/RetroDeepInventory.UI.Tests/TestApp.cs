using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;
using RetroDeepInventory.UI.Tests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace RetroDeepInventory.UI.Tests;

public sealed class TestApp : Avalonia.Application
{
    public override void Initialize() => Styles.Add(new FluentTheme());
}

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<TestApp>()
        .UseSkia()
        .WithInterFont()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
