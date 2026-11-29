using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace RelicPoolReset;

/// <summary>
/// Entry point. The mod is deliberately dependency-free: it only needs Harmony, which the game already ships.
/// </summary>
[ModInitializer(nameof(OnModLoaded))]
public static class ModEntry
{
    public const string HarmonyId = "wu.gq.relicpoolreset";

    private const string LogPrefix = "[RelicPoolReset]";

    private static bool _initialized;

    public static void OnModLoaded()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;

        var harmony = new Harmony(HarmonyId);
        try
        {
            harmony.PatchAll(typeof(ModEntry).Assembly);
        }
        catch (Exception ex)
        {
            // A failed patch must not take the game down; unpatched means "vanilla Circlet behaviour".
            Log.Error($"{LogPrefix} Could not apply Harmony patches: {ex}");
            return;
        }

        var targets = harmony.GetPatchedMethods()
            .OrderBy(m => m.DeclaringType?.Name)
            .ThenBy(m => m.Name)
            .Select(m => m.Name)
            .ToList();

        Log.Info($"{LogPrefix} Loaded. Patched {targets.Count} method(s): {string.Join(", ", targets)}.");
    }
}
