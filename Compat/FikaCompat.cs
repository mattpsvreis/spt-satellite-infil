using BepInEx.Unity.IL2CPP;

namespace dark.SatelliteInfil.Compat;

public static class FikaCompat
{
    public const string Guid = "com.fika.core";

    public static readonly bool Loaded = IL2CPPChainloader.Instance.Plugins.ContainsKey(Guid);
}
