using System.Globalization;
using System.Runtime.CompilerServices;

namespace RetroDeepInventory.Tests;

internal static class FrenchTests
{
#pragma warning disable CA2255 // Les textes sont lus dès la découverte des tests.
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void Initialize() => CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("fr");
}
