using System;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using dark.SatelliteInfil.Compat;
using dark.SatelliteInfil.Map;
using dark.SatelliteInfil.Patches;
using dark.SatelliteInfil.UI;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;

namespace dark.SatelliteInfil;

// Keep optional dependencies out of class layouts, including compiler-generated
// closures and async state. check-load-safety.ps1 checks the compiled assembly.
//
// Fika and MapVariants may both be absent. Satellite is not a referenced assembly:
// its map scans are files under SPT_Runtime/user/mods/Satellite/maps. This addon does not patch Satellite.
[BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
[BepInIncompatibility("net.liquidwarp.infil")]
[BepInDependency("com.sptushonka.custom", ModInfo.SptVersion)]
[BepInDependency("com.fums.satellite", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(FikaCompat.Guid, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("com.lennoxp90.mapvariants", BepInDependency.DependencyFlags.SoftDependency)]
public class Plugin : BasePlugin
{
    public static ManualLogSource LogSource;
    private PatchManager _patches;
    private ModulePatch _fika;

    public override void Load()
    {
        LogSource = Log;
        MainThread.Install(this);
        ClassInjector.RegisterTypeInIl2Cpp<SpawnPickerWindow>();
        ClassInjector.RegisterTypeInIl2Cpp<SpawnPickerWindow.Cover>();
        LogMapSource();

        _patches = new PatchManager(this, autoPatch: true);
        _patches.EnablePatches();

        try
        {
            if (FikaClientSpawnPatch.Create() is { } patch)
            {
                _patches.EnablePatch(patch);
                _fika = patch;
                FikaClientSpawnPatch.Enabled = true;
            }
        }
        catch (Exception ex)
        {
            Log.LogWarning($"Could not enable Fika group spawn support: {ex}");
        }
    }

    public override bool Unload()
    {
        if (_fika != null)
        {
            _patches.DisablePatch(_fika);
            FikaClientSpawnPatch.Enabled = false;
        }
        _patches.DisablePatches();
        SpawnPickerWindow.CloseOpen();
        SpawnPickerWindow.CloseCover();
        ConfirmationScreenPatch.RemoveText();
        Spawn.SpawnChoiceStore.Clear();
        return true;
    }

    private static void LogMapSource()
    {
        var satellite = SatelliteMaps.MapsFolder() != null;
        LogSource.LogInfo(satellite
            ? "Spawn picker maps: Satellite"
            : "Spawn picker maps: none (Satellite map folder was not found)");
    }
}
