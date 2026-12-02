using UnityEngine;

// Explicit resource references keep the added encounters in player builds.
public sealed class HighwayRevisionAssets : ScriptableObject
{
    public GameObject motorcycle, bottle, smoke, fire, balconyResident;
    public Material outline, flightDangerZone, flightDangerBorder;
    public string[] cutPaths;
    public Mesh[] cutMeshes;
}
