using System.Runtime.CompilerServices;
using PaneKeys.Native;

namespace PaneKeys;

internal static class DpiBootstrap
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        AppEdition.ExitIfNotExtracted();

        // The manifest also requests PerMonitorV2. This call covers launches where the manifest was ignored.
        NativeMethods.TryEnablePerMonitorV2();
    }
}
