using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using dark.SatelliteInfil.Compat;
using dark.SatelliteInfil.Map;
using dark.SatelliteInfil.Patches;
using dark.SatelliteInfil.UI;
using SPT.Reflection.Patching;

namespace dark.SatelliteInfil;

// NOTE: No class layout (base type, interfaces, fields) in this mod may use a type from other mods directly!
//
// Fika and MapVariants may both be absent. A class whose layout uses a missing type throws when loaded.
// Unity's JSON converter scan loads every class. It would fail, leaving the game without its default JSON settings,
// causing catastrophical issues downstream.
//
// Lambdas, closures and locals in async methods count, the compiler turning them into fields.
//
// Fika and MapVariants are reached by name, through reflection. Satellite is not a referenced assembly:
// its map scans are files under SPT_Runtime/user/mods/Satellite/maps. This addon does not patch Satellite.
//
// The build enforces this rule on the built assembly (check-load-safety.ps1).

[BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
[BepInIncompatibility("net.liquidwarp.infil")]
[BepInDependency("com.SPT.custom", ModInfo.SptVersion)]
[BepInDependency(FikaCompat.Guid, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("com.lennoxp90.mapvariants", BepInDependency.DependencyFlags.SoftDependency)]
public class Plugin : BaseUnityPlugin
{
    public static ManualLogSource LogSource;

    private readonly List<ModulePatch> _patches = [];

    private void Awake()
    {
        LogSource = Logger;
        LogMapSource();

        Enable(new SelectSpawnPointPatch());
        Enable(new AdvanceScreenPatch(ready: false));
        Enable(new AdvanceScreenPatch(ready: true));
        Enable(new ConfirmationScreenPatch());
        Enable(new RaidStartedPatch());

        if (FikaClientSpawnPatch.Create() is { } fikaPatch)
            FikaClientSpawnPatch.Enabled = Enable(fikaPatch);
    }

    private static void LogMapSource()
    {
        var satellite = SatelliteMaps.MapsFolder() != null;
        LogSource.LogInfo(satellite
            ? "Spawn picker maps: Satellite"
            : "Spawn picker maps: none (Satellite map folder was not found)");
    }

    private bool Enable(ModulePatch patch)
    {
        try
        {
            patch.Enable();
            _patches.Add(patch);
            return true;
        }
        catch (Exception ex)
        {
            LogSource.LogError($"Could not enable {patch.GetType().Name}: {ex}");
            return false;
        }
    }

    private void OnDestroy()
    {
        SpawnPickerWindow.CloseOpen();
        SpawnPickerWindow.CloseCover();
        ConfirmationScreenPatch.RemoveText();
        foreach (var patch in _patches)
            patch.Disable();
    }
}
