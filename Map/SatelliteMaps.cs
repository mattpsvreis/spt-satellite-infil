using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using dark.SatelliteInfil.UI;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.UI;
using Vector3 = System.Numerics.Vector3;

namespace dark.SatelliteInfil.Map;

// Satellite's scans live next to the server, one folder per location and per version a mod swapped in
// (bigmap, bigmap~classic, bigmap~backport). The picture is a grid of WebP tiles. Column 0 is the west edge
// and row 0 the south edge; a tile covers `tile` metres. The game's x is east and its z is north.
public static class SatelliteMaps
{
    private const int MaxSide = 2048;
    internal const float NearLandmark = 150f;

    internal static readonly string[] Directions = ["east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east"];

    public static string MapsFolder()
    {
        var data = Application.dataPath;
        if (string.IsNullOrEmpty(data))
            return null;

        var root = Directory.GetParent(data)?.FullName;
        if (root == null)
            return null;

        var maps = Path.Combine(root, "SPT_Runtime", "user", "mods", "Satellite", "maps");
        return Directory.Exists(maps) ? maps : null;
    }

    internal static SatellitePrepared Prepare(string mapsRoot, string locationId, MapVariantGuess.Guess guess, string fallbackDisplay, bool scav)
    {
        var folder = Choose(mapsRoot, locationId, guess, fallbackDisplay);
        if (folder == null)
            return null;

        var metaPath = Path.Combine(folder, "meta.json");
        using var document = JsonDocument.Parse(File.ReadAllText(metaPath));
        var meta = document.RootElement;
        if (!meta.TryGetProperty("min", out var min) || min.ValueKind != JsonValueKind.Array || min.GetArrayLength() < 2)
            return null;

        var tile = Number(meta, "tile");
        var cols = (int)Number(meta, "cols");
        var rows = (int)Number(meta, "rows");
        var version = Text(meta, "v");
        if (tile <= 0f || cols <= 0 || rows <= 0 || cols > 64 || rows > 64 || string.IsNullOrEmpty(version))
            return null;

        var versionFolder = Path.Combine(folder, version);
        if (!Directory.Exists(versionFolder))
            return null;

        using var tiles = new Tiles(versionFolder);
        var webp = new WebpDecoder();
        var rgba = Compose(tiles, webp, cols, rows, Flag(meta, "small"), out var width, out var height);
        if (rgba == null)
            return null;

        var name = Path.GetFileName(folder);
        return new SatellitePrepared
        {
            Key = name,
            VersionName = StringField(meta, "vname"),
            Rgba = rgba,
            Width = width,
            Height = height,
            MinEast = min[0].GetSingle(),
            MinNorth = min[1].GetSingle(),
            SpanEast = cols * tile,
            SpanNorth = rows * tile,
            Rotation = Turn(name),
            Landmarks = ReadExits(Path.Combine(folder, "places.json"), scav),
            Buildings = ReadBuildings(meta),
        };
    }

    private static string Choose(string mapsRoot, string locationId, MapVariantGuess.Guess guess, string fallbackDisplay)
    {
        if (guess.Known && guess.Vanilla)
            return Find(mapsRoot, locationId);

        if (guess.Known)
        {
            var exact = MatchToken(mapsRoot, locationId, guess.Token) ?? MatchToken(mapsRoot, locationId, MapVariantGuess.Clean(guess.Alt));
            if (exact == null && !string.IsNullOrEmpty(guess.Alt))
                exact = Find(mapsRoot, guess.Alt);
            if (exact != null)
                return exact;

            var named = MatchDisplay(mapsRoot, locationId, guess.Display);
            if (named != null)
                return named;
        }
        else if (!string.IsNullOrEmpty(fallbackDisplay))
        {
            var named = MatchDisplay(mapsRoot, locationId, fallbackDisplay);
            if (named != null)
                return named;
        }

        return Find(mapsRoot, locationId);
    }

    private static string MatchToken(string mapsRoot, string locationId, string token)
    {
        if (string.IsNullOrEmpty(token) || token is "original" or "vanilla" or "shipped")
            return null;

        return Find(mapsRoot, locationId + "~" + token);
    }

    private static string MatchDisplay(string mapsRoot, string locationId, string display)
    {
        if (string.IsNullOrWhiteSpace(display))
            return null;

        foreach (var dir in Directory.EnumerateDirectories(mapsRoot))
        {
            var name = Path.GetFileName(dir);
            if (!IsVersionOf(name, locationId) || !File.Exists(Path.Combine(dir, "meta.json")))
                continue;

            var versionName = ReadField(Path.Combine(dir, "meta.json"), "vname");
            if (NamesMatch(versionName, display))
                return dir;
        }

        return null;
    }

    private static bool NamesMatch(string versionName, string display)
    {
        if (string.IsNullOrWhiteSpace(versionName))
            return false;

        if (string.Equals(versionName, display, StringComparison.OrdinalIgnoreCase))
            return true;

        return versionName.EndsWith(" - " + display, StringComparison.OrdinalIgnoreCase)
            || display.EndsWith(" - " + versionName, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsVersionOf(string folderName, string locationId)
    {
        if (folderName.IndexOf('@') >= 0)
            return false;

        return string.Equals(folderName, locationId, StringComparison.OrdinalIgnoreCase)
            || folderName.StartsWith(locationId + "~", StringComparison.OrdinalIgnoreCase);
    }

    private static string Find(string mapsRoot, string key)
    {
        if (string.IsNullOrEmpty(key))
            return null;

        foreach (var dir in Directory.EnumerateDirectories(mapsRoot))
        {
            if (string.Equals(Path.GetFileName(dir), key, StringComparison.OrdinalIgnoreCase)
                && File.Exists(Path.Combine(dir, "meta.json")))
                return dir;
        }

        return null;
    }

    private static string ReadField(string path, string field)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return StringField(document.RootElement, field);
    }

    private static string StringField(JsonElement element, string field) =>
        element.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string Text(JsonElement element, string field)
    {
        if (!element.TryGetProperty(field, out var value))
            return null;
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null,
        };
    }

    private static float Number(JsonElement element, string field) =>
        element.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetSingle() : 0f;

    private static bool Flag(JsonElement element, string field)
    {
        if (!element.TryGetProperty(field, out var token))
            return false;
        return token.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False or JsonValueKind.Null => false,
            JsonValueKind.Number => token.GetInt32() != 0,
            _ => false,
        };
    }

    private static Building[] ReadBuildings(JsonElement meta)
    {
        if (!meta.TryGetProperty("floors", out var floors) || floors.ValueKind != JsonValueKind.Object ||
            !floors.TryGetProperty("buildings", out var buildings) || buildings.ValueKind != JsonValueKind.Array)
            return null;

        try
        {
            return JsonSerializer.Deserialize<Building[]>(buildings.GetRawText());
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static byte[] Compose(Tiles tiles, WebpDecoder webp, int cols, int rows, bool small, out int width, out int height)
    {
        width = height = 0;
        byte[] sample = null;
        var sampleName = "";
        for (var row = 0; row < rows && sample == null; row++)
        for (var col = 0; col < cols && sample == null; col++)
        {
            sampleName = TileName(col, row, small);
            sample = ReadTile(tiles, sampleName, col, row, small);
        }

        if (sample == null)
            return null;

        var decoded = webp.Decode(sample, out var tileW, out var tileH);
        var scale = Math.Min(1f, MaxSide / (float)Math.Max(cols * tileW, rows * tileH));
        var destW = Math.Max(1, (int)Math.Round(tileW * scale));
        var destH = Math.Max(1, (int)Math.Round(tileH * scale));
        width = destW * cols;
        height = destH * rows;
        var atlas = new byte[width * height * 4];
        var drawn = 0;
        // Each tile is copied into the atlas before the next decode. The first tile is
        // also the sample, so its buffer becomes available once we have drawn it.
        byte[] scratch = null;

        for (var row = 0; row < rows; row++)
        for (var col = 0; col < cols; col++)
        {
            var name = TileName(col, row, small);
            byte[] bytes;
            byte[] pixels;
            int sw, sh;
            if (name == sampleName)
            {
                pixels = decoded;
                sw = tileW;
                sh = tileH;
            }
            else
            {
                bytes = ReadTile(tiles, name, col, row, small);
                if (bytes == null)
                    continue;
                try
                {
                    pixels = webp.Decode(bytes, out sw, out sh, scratch);
                }
                catch (InvalidOperationException)
                {
                    continue;
                }
            }

            Blit(pixels, sw, sh, atlas, width, col * destW, row * destH, destW, destH);
            scratch = pixels;
            drawn++;
        }

        return drawn == 0 ? null : atlas;
    }

    private static byte[] ReadTile(Tiles tiles, string name, int col, int row, bool small)
    {
        var tile = tiles.Read(name);
        return tile == null && small ? tiles.Read(TileName(col, row, small: false)) : tile;
    }

    private static string TileName(int col, int row, bool small) => small ? $"{col}_{row}_s.jpg" : $"{col}_{row}.jpg";

    private static void Blit(byte[] src, int sw, int sh, byte[] dst, int dstWidth, int x0, int y0, int dw, int dh)
    {
        if (sw == dw && sh == dh)
        {
            var rowBytes = sw * 4;
            for (var row = 0; row < sh; row++)
            {
                var offset = ((y0 + row) * dstWidth + x0) * 4;
                Buffer.BlockCopy(src, row * rowBytes, dst, offset, rowBytes);
            }
            return;
        }

        for (var y = 0; y < dh; y++)
        {
            var sy0 = y * sh / dh;
            var sy1 = Math.Max(sy0 + 1, (y + 1) * sh / dh);
            for (var x = 0; x < dw; x++)
            {
                var sx0 = x * sw / dw;
                var sx1 = Math.Max(sx0 + 1, (x + 1) * sw / dw);
                var r = 0;
                var g = 0;
                var b = 0;
                var a = 0;
                var n = 0;
                for (var sy = sy0; sy < sy1; sy++)
                for (var sx = sx0; sx < sx1; sx++)
                {
                    var i = (sy * sw + sx) * 4;
                    r += src[i];
                    g += src[i + 1];
                    b += src[i + 2];
                    a += src[i + 3];
                    n++;
                }

                var at = ((y0 + y) * dstWidth + (x0 + x)) * 4;
                dst[at] = (byte)(r / n);
                dst[at + 1] = (byte)(g / n);
                dst[at + 2] = (byte)(b / n);
                dst[at + 3] = (byte)(a / n);
            }
        }
    }

    private static List<Landmark> ReadExits(string path, bool scav)
    {
        var marks = new List<Landmark>();
        if (!File.Exists(path))
            return marks;

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        if (!document.RootElement.TryGetProperty("exits", out var exits) || exits.ValueKind != JsonValueKind.Array)
            return marks;

        foreach (var exit in exits.EnumerateArray())
        {
            if (exit.ValueKind != JsonValueKind.Object)
                continue;

            var text = StringField(exit, "text");
            var isScav = exit.TryGetProperty("scav", out var scavFlag) && scavFlag.ValueKind == JsonValueKind.True;
            if (!TryPoint(exit, out var east, out var north))
                continue;

            if (isScav == scav && !string.IsNullOrWhiteSpace(text))
                marks.Add(new Landmark(text, east, north));
        }

        return marks;
    }

    private static bool TryPoint(JsonElement exit, out float east, out float north)
    {
        east = north = 0f;
        if (!exit.TryGetProperty("p", out var point) || point.ValueKind != JsonValueKind.Array || point.GetArrayLength() < 2)
            return false;
        if (point[0].ValueKind != JsonValueKind.Number || point[1].ValueKind != JsonValueKind.Number)
            return false;

        east = point[0].GetSingle();
        north = point[1].GetSingle();
        return true;
    }

    // The same quarter-turns Satellite uses, so the map is the way up the usual pictures are.
    private static float Turn(string folderName)
    {
        var name = folderName;
        var season = name.IndexOf('@');
        if (season >= 0)
            name = name.Substring(0, season);
        var variant = name.IndexOf('~');
        if (variant >= 0)
            name = name.Substring(0, variant);

        return name switch
        {
            "bigmap" or "Interchange" or "Lighthouse" or "RezervBase" or "Sandbox" or "Sandbox_high"
                or "Shoreline" or "TarkovStreets" or "Woods" => 180f,
            "factory4_day" or "factory4_night" => 90f,
            "laboratory" or "Labyrinth" => 270f,
            _ => 0f,
        };
    }

    private sealed class Tiles : IDisposable
    {
        private readonly string _folder;
        private readonly Dictionary<string, (long Offset, int Length)> _index;
        private readonly FileStream _pack;

        public Tiles(string folder)
        {
            _folder = folder;
            var pack = Path.Combine(folder, "tiles.pack");
            if (!File.Exists(pack))
                return;

            _pack = File.Open(pack, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            try
            {
                _index = ReadIndex(_pack);
            }
            catch
            {
                _pack.Dispose();
                throw;
            }
        }

        public byte[] Read(string name)
        {
            if (_index != null && _index.TryGetValue(name, out var at))
            {
                if (at.Offset < 0 || at.Length < 0 || at.Offset > _pack.Length - at.Length)
                    return null;

                var bytes = new byte[at.Length];
                _pack.Position = at.Offset;
                var done = 0;
                while (done < bytes.Length)
                {
                    var read = _pack.Read(bytes, done, bytes.Length - done);
                    if (read == 0)
                        return null;
                    done += read;
                }

                return bytes;
            }

            var loose = Path.Combine(_folder, name);
            return File.Exists(loose) ? File.ReadAllBytes(loose) : null;
        }

        public void Dispose() => _pack?.Dispose();

        private static Dictionary<string, (long Offset, int Length)> ReadIndex(Stream stream)
        {
            using var reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen: true);
            var magic = Encoding.ASCII.GetString(reader.ReadBytes(8));
            if (magic != "SATTILE1")
                throw new InvalidDataException("Satellite tile pack has an unexpected header");

            var count = reader.ReadInt32();
            if (count < 0 || count > 100_000)
                throw new InvalidDataException("Satellite tile pack has an unexpected size");

            var tiles = new Dictionary<string, (long, int)>(count, StringComparer.Ordinal);
            for (var i = 0; i < count; i++)
            {
                var name = Encoding.ASCII.GetString(reader.ReadBytes(reader.ReadByte()));
                tiles[name] = (reader.ReadInt64(), reader.ReadInt32());
            }

            return tiles;
        }
    }

    internal sealed class Building
    {
        [JsonPropertyName("l")] public float[][] Loops { get; set; }
        [JsonPropertyName("parts")] public Part[] Parts { get; set; }
    }

    internal sealed class Part
    {
        [JsonPropertyName("n")] public int Number { get; set; }
        [JsonPropertyName("h")] public float Bottom { get; set; }
        [JsonPropertyName("t")] public float Top { get; set; }
        [JsonPropertyName("l")] public float[][] Loops { get; set; }
    }

    internal readonly struct Landmark
    {
        public readonly string Text;
        public readonly float East;
        public readonly float North;

        public Landmark(string text, float east, float north)
        {
            Text = text;
            East = east;
            North = north;
        }
    }
}

internal sealed class SatellitePrepared
{
    internal string Key;
    internal string VersionName;
    internal byte[] Rgba;
    internal int Width;
    internal int Height;
    internal float MinEast;
    internal float MinNorth;
    internal float SpanEast;
    internal float SpanNorth;
    internal float Rotation;
    internal List<SatelliteMaps.Landmark> Landmarks;
    internal SatelliteMaps.Building[] Buildings;

    public IPickerMap Upload() => new SatellitePicker(this);
}

sealed class SatellitePicker : IPickerMap
{
    private readonly float _minEast;
    private readonly float _minNorth;
    private readonly float _spanEast;
    private readonly float _spanNorth;
    private readonly float _rotation;
    private readonly List<SatelliteMaps.Landmark> _landmarks;
    private readonly SatelliteMaps.Building[] _buildings;
    private Texture2D _texture;
    private Sprite _sprite;

    public SatellitePicker(SatellitePrepared prepared)
    {
        Name = string.IsNullOrEmpty(prepared.VersionName) ? prepared.Key : $"{prepared.VersionName} ({prepared.Key})";
        _minEast = prepared.MinEast;
        _minNorth = prepared.MinNorth;
        _spanEast = prepared.SpanEast;
        _spanNorth = prepared.SpanNorth;
        _rotation = prepared.Rotation;
        _landmarks = prepared.Landmarks;
        _buildings = prepared.Buildings;

        _texture = new Texture2D(prepared.Width, prepared.Height, TextureFormat.RGBA32, false, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = "Infil " + prepared.Key,
            hideFlags = HideFlags.DontUnloadUnusedAsset,
        };
        _texture.LoadRawTextureData((Il2CppStructArray<byte>)prepared.Rgba);
        _texture.Apply(false, true);
        _sprite = Sprite.Create(_texture, new Rect(0f, 0f, prepared.Width, prepared.Height), new Vector2(0.5f, 0.5f));
        _sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
    }

    public string Source => "Satellite";
    public string Name { get; }
    public float Rotation => _rotation;

    public RectTransform Build(GameObject parent)
    {
        var map = UiHelpers.Create(parent, "InfilMap");
        map.AddComponent<Canvas>();
        map.AddComponent<GraphicRaycaster>();

        var imageObject = UiHelpers.Create(map, "Scan");
        var rect = imageObject.GetRectTransform();
        rect.sizeDelta = new Vector2(_spanEast, _spanNorth);
        rect.anchoredPosition = new Vector2(_minEast + _spanEast / 2f, _minNorth + _spanNorth / 2f);
        var image = imageObject.AddComponent<Image>();
        image.sprite = _sprite;
        image.raycastTarget = false;
        return map.GetRectTransform();
    }

    public float Fit(RectTransform rect, RectTransform area)
    {
        rect.sizeDelta = new Vector2(_spanEast, _spanNorth);
        rect.localRotation = Quaternion.Euler(0f, 0f, _rotation);
        var rad = _rotation * Mathf.Deg2Rad;
        var cos = Mathf.Abs(Mathf.Cos(rad));
        var sin = Mathf.Abs(Mathf.Sin(rad));
        var bounds = new Vector2(_spanEast * cos + _spanNorth * sin, _spanEast * sin + _spanNorth * cos);
        var zoom = Mathf.Min(area.rect.width / Mathf.Max(bounds.x, 1f), area.rect.height / Mathf.Max(bounds.y, 1f)) / 1.1f;
        rect.localScale = UnityEngine.Vector3.one * zoom;

        var center = new Vector2(_minEast + _spanEast / 2f, _minNorth + _spanNorth / 2f);
        rect.anchoredPosition = -Rotate(center, _rotation) * zoom;
        return zoom;
    }

    public Vector2 ToMap(Vector3 world) => new(world.X, world.Z);

    public string Describe(Vector3 world)
    {
        var near = Nearest(world);
        if (near != null)
            return $"near {near}";

        return Direction(world);
    }

    public string Levels(IReadOnlyList<Vector3> positions)
    {
        if (_buildings == null || _buildings.Length == 0 || positions == null || positions.Count == 0)
            return null;

        var counts = new Dictionary<string, int>();
        var outside = 0;
        foreach (var position in positions)
        {
            var floor = FloorAt(position);
            if (floor == null)
                outside++;
            else
                counts[floor] = counts.TryGetValue(floor, out var count) ? count + 1 : 1;
        }

        if (counts.Count == 0)
            return null;

        var lines = new List<(int Order, string Text)>();
        foreach (var (floor, count) in counts)
        {
            var order = floor.StartsWith("Floor ", StringComparison.Ordinal) && int.TryParse(floor.Substring(6), out var number) ? number : int.MaxValue - 1;
            lines.Add((order, $"{floor}: {count}"));
        }

        if (outside > 0)
            lines.Add((int.MaxValue, $"Outside: {outside}"));
        lines.Sort();
        return string.Join("\n", lines.ConvertAll(line => line.Text));
    }

    public void Dispose()
    {
        if (_sprite != null)
            UnityEngine.Object.Destroy(_sprite);
        if (_texture != null)
            UnityEngine.Object.Destroy(_texture);
        _sprite = null;
        _texture = null;
    }

    private string Nearest(Vector3 world)
    {
        if (_landmarks == null)
            return null;

        string best = null;
        var bestDistance = SatelliteMaps.NearLandmark;
        foreach (var mark in _landmarks)
        {
            var distance = new Vector2(world.X - mark.East, world.Z - mark.North).magnitude;
            if (distance < bestDistance)
                (best, bestDistance) = (mark.Text, distance);
        }

        return best;
    }

    private string Direction(Vector3 world)
    {
        var center = new Vector2(_minEast + _spanEast / 2f, _minNorth + _spanNorth / 2f);
        var half = new Vector2(_spanEast / 2f, _spanNorth / 2f);
        if (half.x < 1f || half.y < 1f)
            return null;

        var offset = new Vector2((world.X - center.x) / half.x, (world.Z - center.y) / half.y);
        if (offset.magnitude < 0.33f)
            return "middle";

        var shown = Rotate(offset, _rotation);
        var sector = Mathf.RoundToInt(Mathf.Atan2(shown.y, shown.x) * Mathf.Rad2Deg / 45f);
        return $"in the {SatelliteMaps.Directions[(sector % 8 + 8) % 8]}";
    }

    private string FloorAt(Vector3 world)
    {
        foreach (var building in _buildings)
        {
            if (!Inside(building.Loops, world.X, world.Z))
                continue;

            SatelliteMaps.Part best = null;
            foreach (var part in building.Parts ?? [])
            {
                var loops = part.Loops != null && part.Loops.Length > 0 ? part.Loops : building.Loops;
                if (!Inside(loops, world.X, world.Z))
                    continue;

                var top = part.Top > part.Bottom ? part.Top : part.Bottom + 3f;
                if (world.Y + 1f < part.Bottom || world.Y > top + 1f)
                    continue;
                if (best == null || part.Bottom >= best.Bottom)
                    best = part;
            }

            return best != null ? $"Floor {best.Number}" : "Inside";
        }

        return null;
    }

    private static bool Inside(float[][] loops, float x, float y)
    {
        var inside = false;
        if (loops == null)
            return false;

        foreach (var loop in loops)
        {
            if (loop == null || loop.Length < 6)
                continue;

            var crossings = false;
            for (int i = 0, j = loop.Length - 2; i < loop.Length; j = i, i += 2)
            {
                var ay = loop[i + 1];
                var by = loop[j + 1];
                if ((ay > y) != (by > y) && x < loop[i] + (loop[j] - loop[i]) * (y - ay) / (by - ay))
                    crossings = !crossings;
            }

            if (crossings)
                inside = !inside;
        }

        return inside;
    }

    private static Vector2 Rotate(Vector2 value, float degrees)
    {
        var rad = degrees * Mathf.Deg2Rad;
        var cos = Mathf.Cos(rad);
        var sin = Mathf.Sin(rad);
        return new Vector2(value.x * cos - value.y * sin, value.x * sin + value.y * cos);
    }
}
