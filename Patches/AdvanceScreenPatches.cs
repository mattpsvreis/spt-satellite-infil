using System;
using System.Reflection;
using System.Threading.Tasks;
using EFT;
using EFT.UI;
using HarmonyLib;
using JsonType;
using dark.SatelliteInfil.Map;
using dark.SatelliteInfil.Spawn;
using dark.SatelliteInfil.UI;
using SPTushonka.Reflection.Patching;
using LocationScreen = EFT.UI.Matchmaker.MatchMakerSelectionLocationScreen;

namespace dark.SatelliteInfil.Patches;

// On EFT 48982 the button listeners invoke the delegates inline. Patching the
// shared controller methods misses the clicks and intercepts unrelated screens.
public class AdvanceScreenPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(LocationScreen), nameof(LocationScreen._Awake_b__33_0));

    [PatchPrefix]
    [HarmonyPriority(Priority.Low)]
    public static bool Prefix(LocationScreen __instance, bool __runOriginal) =>
        LocationScreenAdvance.Intercept(__instance, __runOriginal, ready: false);
}

public class ReadyScreenPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(LocationScreen), nameof(LocationScreen._Awake_b__33_2));

    [PatchPrefix]
    [HarmonyPriority(Priority.Low)]
    public static bool Prefix(LocationScreen __instance, bool __runOriginal) =>
        LocationScreenAdvance.Intercept(__instance, __runOriginal, ready: true);
}

internal static class LocationScreenAdvance
{
    internal static bool Intercept(LocationScreen screen, bool runOriginal, bool ready)
    {
        if (!runOriginal)
            return true;

        try
        {
            if (SpawnPickerWindow.IsOpen)
                return false;

            var controller = screen.ScreenController;
            var location = screen.SelectedLocation;
            if (controller == null || location == null || controller.RaidSettings.isInTransition)
            {
                SpawnChoiceStore.Clear();
                return true;
            }

            var callback = ready ? controller.OnShowReadyScreenField : controller.OnShowNextScreenField;
            if (callback == null)
                return true;

            Offer(screen, controller, location, ready ? screen._readyButton : screen._acceptButton, callback.Invoke);
            return false;
        }
        catch (Exception ex)
        {
            Plugin.LogSource.LogError($"Could not offer the spawn picker, using default spawns: {ex}");
            SpawnChoiceStore.Clear();
            return true;
        }
    }

    private static async void Offer(LocationScreen screen, LocationScreen.SelectionLocationScreenController controller,
        LocationSettings.Location location, DefaultUIButton owner, Action advance)
    {
        string fallback;
        try
        {
            SpawnPickerWindow.OpenCover(screen, owner);
            var data = await ServerLocations.Fetch(location._Id);
            if (!StillSelected())
                return;

            fallback = data == null
                ? $"The server sent no data for {location.Id}"
                : await OpenPicker(screen, location, data, owner, advance);
        }
        catch (Exception ex)
        {
            Plugin.LogSource.LogError($"Could not open the spawn picker: {ex}");
            fallback = "The spawn picker failed";
        }
        finally
        {
            SpawnPickerWindow.CloseCover();
        }

        if (fallback == null)
            return;

        SpawnChoiceStore.Clear();
        Plugin.LogSource.LogInfo($"{fallback}, using default spawns");
        try
        {
            if (StillSelected())
                advance();
        }
        catch (Exception ex)
        {
            Plugin.LogSource.LogError($"Could not advance from the location screen: {ex}");
        }

        bool StillSelected() => screen != null && screen.isActiveAndEnabled &&
            screen.ScreenController?.Pointer == controller.Pointer && screen.SelectedLocation?.Pointer == location.Pointer;
    }

    private static async Task<string> OpenPicker(LocationScreen screen, LocationSettings.Location location, SpawnLocation data, DefaultUIButton owner, Action advance)
    {
        var controller = screen.ScreenController;
        var side = controller.RaidSettings.Side;
        var playerSide = side == ESideType.Savage ? EPlayerSide.Savage : controller.Session.Profile.Info.Side;
        var spots = SpawnSpots.For(data, playerSide);
        if (spots.Count == 0)
            return $"No {playerSide} spawn point on {data.Id}";

        var map = await LoadMap(location, side);
        if (map == null)
            return $"No Satellite map for {location.Id}";

        try
        {
            foreach (var spot in spots)
                spot.Where = map.Describe(spot.Position);

            Plugin.LogSource.LogInfo($"Spawn picker map: {map.Source} {map.Name}");
            SpawnPickerWindow.Open(map, location, spots, side, screen, owner, advance);
            return null;
        }
        catch
        {
            map.Dispose();
            throw;
        }
    }

    private static async Task<IPickerMap> LoadMap(LocationSettings.Location location, ESideType side)
    {
        var folder = SatelliteMaps.MapsFolder();
        if (folder == null)
            return null;

        try
        {
            var locationId = location.Id;
            var guess = MapVariantGuess.For(locationId);
            var fallback = guess.Known ? null : MapVariantGuess.DefaultSelection(locationId, location.LocalizedName);
            var scav = side == ESideType.Savage;
            var prepared = await Task.Run(() => SatelliteMaps.Prepare(folder, locationId, guess, fallback, scav));
            return prepared?.Upload();
        }
        catch (Exception ex)
        {
            Plugin.LogSource.LogError($"Could not read the Satellite map for {location.Id}: {ex}");
            return null;
        }
    }
}
