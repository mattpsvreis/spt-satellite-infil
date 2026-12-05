using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace dark.SatelliteInfil.Map;

// Which version of a location MapVariants (LennoxP90) has selected, asked by reflection so the mod need not be installed.
// Satellite names the same choice as a map folder: "bigmap" for the game's own, "bigmap~classic" for another version.
static class MapVariantGuess
{
    public readonly struct Guess
    {
        public readonly bool Known;
        public readonly bool Vanilla;
        public readonly string Token;
        public readonly string Alt;
        public readonly string Display;

        public Guess(bool known, bool vanilla, string token, string alt, string display)
        {
            Known = known;
            Vanilla = vanilla;
            Token = token;
            Alt = alt;
            Display = display;
        }

        public static Guess Unknown => default;
        public static Guess Base() => new(true, true, null, null, null);
    }

    public static Guess For(string locationId)
    {
        Look();
        try
        {
            if (_isManaged == null || _isManaged.Invoke(null, new object[] { locationId }) is not true)
                return Guess.Base();

            var currentLocation = _currentLocation?.GetValue(null) as string;
            if (!string.IsNullOrEmpty(currentLocation) && !string.Equals(currentLocation, locationId, StringComparison.OrdinalIgnoreCase))
                return Guess.Unknown;

            if (_decided?.GetValue(null) is false)
                return Guess.Unknown;

            var variant = _current?.GetValue(null) as string;
            if (string.IsNullOrEmpty(variant))
                return Guess.Unknown;

            var word = Word(_selected?.GetValue(null) as string);
            var token = Clean(word ?? variant);
            var alt = _idFor?.Invoke(null, new object[] { locationId, variant }) as string;
            var display = _displayName?.Invoke(null, new object[] { locationId, variant }) as string;
            if (string.IsNullOrEmpty(display))
                display = _selectedName?.GetValue(null) as string;

            if (IsVanilla(variant) || IsVanilla(word) || IsVanilla(token) || IsVanilla(display))
                return Guess.Base();

            return new Guess(true, false, token, alt, display);
        }
        catch (Exception ex)
        {
            Plugin.LogSource.LogWarning($"Could not ask MapVariants which version of {locationId} is selected: {ex.Message}");
            return Guess.Unknown;
        }
    }

    // MapVariants' default for this location, used when it has not picked one for the raid yet.
    // The section is the map's English name, which is also how its config file is written.
    public static string DefaultSelection(string locationId, string localizedName)
    {
        var section = Section(locationId);
        var value = ReadSelection(section);
        if (value == null && !string.IsNullOrEmpty(localizedName) && !string.Equals(localizedName, section, StringComparison.OrdinalIgnoreCase))
            value = ReadSelection(localizedName);
        return IsVanilla(value) ? null : value;
    }

    private static string Section(string locationId) => locationId switch
    {
        "bigmap" => "Customs",
        "factory4_day" or "factory4_night" => "Factory",
        "Interchange" => "Interchange",
        "Lighthouse" => "Lighthouse",
        "laboratory" => "The Lab",
        "RezervBase" => "Reserve",
        "Shoreline" => "Shoreline",
        "TarkovStreets" => "Streets of Tarkov",
        "Woods" => "Woods",
        "Sandbox" or "Sandbox_high" => "Ground Zero",
        "Labyrinth" => "The Labyrinth",
        _ => null,
    };

    private static string ReadSelection(string section)
    {
        if (string.IsNullOrEmpty(section))
            return null;

        var root = Directory.GetParent(Application.dataPath)?.FullName;
        if (root == null)
            return null;

        var path = Path.Combine(root, "BepInEx", "config", "com.lennoxp90.mapvariants.cfg");
        if (!File.Exists(path))
            return null;

        string current = null;
        foreach (var raw in File.ReadLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;
            if (line[0] == '[' && line[line.Length - 1] == ']')
            {
                current = line.Substring(1, line.Length - 2);
                continue;
            }

            if (!string.Equals(current, section, StringComparison.OrdinalIgnoreCase))
                continue;

            var split = line.IndexOf('=');
            if (split < 0 || line.Substring(0, split).Trim() != "DefaultSelection")
                continue;

            var value = line.Substring(split + 1).Trim();
            return value.Length == 0 ? null : value;
        }

        return null;
    }

    private static bool IsVanilla(string value)
    {
        var clean = Clean(value);
        return clean is "original" or "vanilla" or "shipped" or "sptshipped";
    }

    // "owner:variant" from SelectedId. The game's own map is "spt:shipped".
    private static string Word(string selected)
    {
        var colon = selected?.LastIndexOf(':') ?? -1;
        if (colon <= 0 || colon == selected.Length - 1)
            return null;

        return selected == "spt:shipped" ? "original" : selected.Substring(colon + 1);
    }

    internal static string Clean(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var builder = new StringBuilder(value.Length);
        foreach (var c in value.Trim().ToLowerInvariant())
        {
            if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-')
                builder.Append(c);
        }

        if (builder.Length == 0)
            return null;
        if (builder.Length > 24)
            builder.Length = 24;
        return builder.ToString();
    }

    private static bool _looked;
    private static MethodInfo _isManaged;
    private static MethodInfo _displayName;
    private static MethodInfo _idFor;
    private static PropertyInfo _current;
    private static PropertyInfo _currentLocation;
    private static PropertyInfo _selected;
    private static PropertyInfo _selectedName;
    private static PropertyInfo _decided;

    private static void Look()
    {
        if (_looked)
            return;

        _looked = true;
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type maps;
            try
            {
                maps = assembly.GetType("MapVariants.Client.Api.Maps", false);
            }
            catch (Exception)
            {
                continue;
            }

            if (maps == null)
                continue;

            const BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
            _isManaged = maps.GetMethod("IsManaged", flags, null, new[] { typeof(string) }, null);
            _displayName = maps.GetMethod("DisplayName", flags, null, new[] { typeof(string), typeof(string) }, null);
            _idFor = maps.GetMethod("IdFor", flags, null, new[] { typeof(string), typeof(string) }, null);
            _current = maps.GetProperty("CurrentVariant", flags);
            _currentLocation = maps.GetProperty("CurrentLocationId", flags);
            _selected = maps.GetProperty("SelectedId", flags);
            _selectedName = maps.GetProperty("SelectedName", flags);
            _decided = maps.GetProperty("Decided", flags);
            return;
        }
    }
}
