using System.Globalization;
using System.Runtime.CompilerServices;

namespace PieceOfCake.Application.Tests;

// Run every test in en-US, the neutral resource language of PieceOfCake.Core,
// so the translations come from the main assembly and do not depend on the
// machine's culture or on a satellite assembly loading.
internal static class AssemblyCulture
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        var culture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}
