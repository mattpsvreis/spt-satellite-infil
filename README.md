# Satellite Infil
Satellite Infil is a client-sided BepInEx plugin that allows the player to pick a specific spawn point in Tushonka. Right after you pick a map, you then choose a spawn point on that location's Satellite map.

This build is for SPT 5.0.

**New in 2.1.0** — Satellite maps reuse memory while loading tiles, reducing temporary allocations on the spawn selection screen.

## Behaviour
- Shows the Satellite scan for the selected map, including alternative versions (backports, classics) when one is selected, working out of the box with MapVariants by LennoxP90 as an optional.
- The spawn point you click is where you spawn.
- Does not change Satellite's files.

## Compatibility
- Needs Satellite and its maps.
- Is Map Variants aware, and if you have it, will respect your pick.
- Compatible with FIKA (raid host/party leader picks) `[untested, would appreciate someone playing FIKA to confirm as I don't play FIKA]`.
- NOT compatible with Infil by Liquidwarp for obvious reasons.

## Install
1. Download the provided release files.
2. Drop the files into your root SPT folder, this is where the `SPT_Runtime` and `BepInEx` folders are located at.

## Credits
- Satellite, by Fums. The maps this plugin shows are Satellite's own scans. Fums authorized the existance of this mod using his map renders.
- Infil, by Liquidwarp. Liquidwarp authorized me to recreate Infil's functionality, using Infil as reference, as a mod for Satellite. Infil's code and license are credited in THIRD-PARTY.md. Huge thanks to liquidwarp's hard work, which without this mod wouldn't be possible.

## License
MIT
