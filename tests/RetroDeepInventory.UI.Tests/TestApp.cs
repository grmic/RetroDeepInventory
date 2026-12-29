using System.Globalization;
using Avalonia;
using Avalonia.Headless;
using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.UI.Tests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace RetroDeepInventory.UI.Tests;

public sealed class TestApp : Avalonia.Application
{
    public override void Initialize()
    {
        CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("fr-CH");
        DateFormats.Use(null);
        Styles.Add(new Theme());
    }
}

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<TestApp>()
        .UseSkia()
        .WithInterFont()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
