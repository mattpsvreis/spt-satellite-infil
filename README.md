# Satellite Infil

Version 1.0.0. By dark. Changes are in [CHANGELOG.md](CHANGELOG.md). A client addon for Satellite (Fums). After you pick a location, it shows that location’s Satellite scan with the spawn points for your side. The point you click is where you spawn.

It does not change Satellite’s files. It reads the map folders Satellite already installed (`SPT_Runtime/user/mods/Satellite/maps`), including variant folders such as `bigmap~classic` when MapVariants (LennoxP90) has one selected. Spawn placement is the same flow as Infil (liquidwarp): the location screen waits, the picker opens, and the chosen point is applied when the raid’s spawn system selects a player spawn.

The picker draws the scan itself (Satellite’s WebP tiles, composed in the menu). SatelliteOverlay is the in-raid map and is not required here.

Infil (`net.liquidwarp.infil`) is a hard incompatibility. If that plugin is installed, BepInEx will not load this one. Infil’s source declares the same against this plugin, so an Infil build from that source will not load either. An older Infil DLL does not know about this plugin and will still load; this addon will stay off until that DLL is removed.

## Requirements

- SPT 4.1.x
- Satellite, with its maps installed
- MapVariants and Fika are optional. Without MapVariants, the base Satellite folder for that location is used.

## Build

`dotnet build` compiles against `D:\SPT` and installs into `BepInEx\plugins\dark-SatelliteInfil\`. The game assembly is publicized at build time (`BepInEx.AssemblyPublicizer.MSBuild`), the same way SatelliteOverlay is built, so private game members are used directly. References come from that SPT install and are not copied next to the plugin.

Another install: `dotnet build -p:SptPath="D:\other\SPT"`, or a git-ignored `Spt.User.props` next to `Directory.Build.props`:

```xml
<Project><PropertyGroup><SptPath>D:\other\SPT</SptPath></PropertyGroup></Project>
```

`dotnet build -p:SptDeploy=false` builds without copying. `dotnet build -t:SptUndeploy` removes the installed folder. The plugin id is `net.dark.satelliteinfil`.

## License

MIT. See [LICENSE](LICENSE) and [THIRD-PARTY.md](THIRD-PARTY.md).
