using System.Reflection;
using EFT;
using HarmonyLib;
using dark.SatelliteInfil.Spawn;
using SPT.Reflection.Patching;

namespace dark.SatelliteInfil.Patches;

public class RaidStartedPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.Method(typeof(GameWorld), nameof(GameWorld.OnGameStarted));

    [PatchPostfix]
    public static void Postfix(GameWorld __instance)
    {
        if (SpawnChoiceStore.Unreached is { } unreached)
        {
            if (SpawnChoiceStore.IsFor(__instance.LocationId))
                Plugin.LogSource.LogWarning($"{unreached} was never applied: the spawn was chosen without Satellite Infil");
            else
                Plugin.LogSource.LogInfo($"Dropping {unreached}: this game is on {__instance.LocationId}");
        }

        SpawnChoiceStore.Clear();
    }
}
