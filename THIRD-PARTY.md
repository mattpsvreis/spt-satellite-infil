# Third-party code and credits

Satellite Infil is an addon. It does not include Satellite, its map scans, MapVariants, or Fika.

## Adapted code

| Project | Author | What came from it | Where |
|---|---|---|---|
| Infil | liquidwarp | The spawn picker: location-screen intercept, Satellite tile compose and MapVariants folder matching, spawn grouping, and applying the chosen point when the raid selects a player spawn. Used with permission. | This repository |

Infil is MIT. Copyright (c) 2026 liquidwarp.

```
MIT License

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Not included, needed to run

- **Satellite** by Fums, CC BY-NC 4.0. *Map scans by Fums (Satellite), CC BY-NC 4.0.* This addon reads the scans from the Satellite install. It does not copy or redistribute them, and it does not patch Satellite.
- **MapVariants** by LennoxP90, optional. Asked by name through reflection so a missing install does not load a missing type. Used to pick the matching `location~variant` Satellite folder.
- **Fika**, optional. Client spawn override is reached by name through reflection.
