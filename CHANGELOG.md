# Changelog

## 2.1.0 - 2026-12-31

- Reuse the WebP pixel buffer after copying each tile. Copy matching tiles by row and fall back to full-size tiles when small ones are missing.

## 2.0.0 — 2026-12-23

Updated for SPT 5.0.

- After a location is chosen, the picker shows that location’s Satellite scan and the spawn points for your side. The point you click is where you spawn.
- MapVariants selections use the matching Satellite folder (`bigmap`, `bigmap~classic`, and the same pattern for other locations).
- Fika is optional. A choice made here overrides spawning together.
- Hard incompatibility with Infil (`net.liquidwarp.infil`). This plugin does not load while that one is installed.
- Plugin id `com.dark.satelliteinfil`.
- Satellite scans are decoded with the bundled libwebp library.

## 1.0.1 — 2026-12-18

- Satellite scans are decoded with the bundled libwebp library. The spawn picker no longer needs the Windows WebP Image Extension, so it opens on Windows 11 IoT, LTSC, and other installs that do not have that codec.

## 1.0.0 — 2026-12-05

First release. By dark, for SPT 4.1.6.

- After a location is chosen, the picker shows that location’s Satellite scan and the spawn points for your side. The point you click is where you spawn.
- MapVariants selections use the matching Satellite folder (`bigmap`, `bigmap~classic`, and the same pattern for other locations).
- Fika is optional. A choice made here overrides spawning together.
- Hard incompatibility with Infil (`net.liquidwarp.infil`). This plugin does not load while that one is installed.
- Plugin id `com.dark.satelliteinfil`.
