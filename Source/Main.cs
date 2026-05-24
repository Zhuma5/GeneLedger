using Verse;

namespace GeneLedger
{
    /// <summary>
    /// Mod entry-point. No Harmony patches are required — the tab window is
    /// hooked in purely through the MainButtonDef XML definition.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class ModBase
    {
        static ModBase()
        {
            Log.Message("[GeneLedger] Mod loaded successfully.");
        }
    }
}