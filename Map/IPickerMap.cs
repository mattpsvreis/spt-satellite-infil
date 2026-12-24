using System;
using System.Collections.Generic;
using UnityEngine;
using Vector3 = System.Numerics.Vector3;

namespace dark.SatelliteInfil.Map;

public interface IPickerMap : IDisposable
{
    string Source { get; }
    string Name { get; }
    float Rotation { get; }
    RectTransform Build(GameObject parent);
    float Fit(RectTransform map, RectTransform area);
    Vector2 ToMap(Vector3 world);
    string Describe(Vector3 world);
    string Levels(IReadOnlyList<Vector3> positions);
}
