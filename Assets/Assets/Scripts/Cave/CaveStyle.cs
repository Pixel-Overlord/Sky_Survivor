using UnityEngine;

/*
 * Everything a cave segment needs that never changes while the game runs:
 * materials, tag and render settings. Held once on the generator and handed
 * to every segment when it is built.
 */
[System.Serializable]
public class CaveStyle
{
    [Tooltip("Material used by every rock surface. Leave empty to keep Unity's default material.")]
    public Material rockMaterial;

    [Tooltip("Optional transparent/additive material for the light shafts. No shaft is drawn when this is empty.")]
    public Material shaftMaterial;

    [Tooltip("Patch of daylight just above each opening, so looking up the shaft lands on something bright instead of the black inside of the skybox.")]
    public bool useSkyDome = true;

    [Tooltip("Tag put on everything the player can crash into. Must exist in the Tag Manager.")]
    public string obstacleTag = "Obstacle";

    [Tooltip("Rock casting real time shadows looks better but costs a lot on mobile.")]
    public bool castShadows = false;

    [Header("Shell mesh")]
    [Tooltip("Vertices around the tunnel. 24 is smooth enough to read as rock without a WebGL build feeling it.")]
    [Range(8, 48)]
    public int shellSides = 24;

    [Tooltip("Rings along one segment. More rings follow the bend of the path more closely.")]
    [Range(2, 16)]
    public int shellRings = 7;

    [Tooltip("Texture repeats around the tunnel.")]
    public float uvScaleAround = 4f;

    [Tooltip("Texture repeats per world unit along the tunnel. Keyed to world z so the rock does not swim when a segment recycles.")]
    public float uvScaleAlong = 0.12f;
}

/*
 * The per segment recipe. The generator fills one of these in and the segment
 * pushes the numbers into its child primitives - nothing is created or
 * destroyed while the cave streams.
 */
public struct CaveSegmentShape
{
    public float width;
    public float height;

    // Only the mouth facade is a slab with two sides now - the tunnel itself is
    // a tube, and you never see the far side of the rock.
    public float wallThickness;
    public float length;

    // Chimney in the roof that lets daylight in. Always straight overhead, so
    // the hole in the shell, the light and the shaft cannot drift apart.
    public bool hasOpening;
    public float openingWidth;
    public float lightIntensity;
    public float lightRange;
    public Color lightColor;

    // Rock wall that splits the tunnel into two lanes.
    public bool hasDivider;
    public bool dividerIsVertical;
    public float dividerThickness;

    // Decoration / small obstacles.
    public bool hasStalactite;
    public float stalactiteRadius;
    public float stalactiteLength;
    public Vector2 stalactiteOffset;

    public bool hasBoulder;
    public float boulderSize;
    public Vector2 boulderOffset;

    public bool hasColumn;
    public float columnRadius;
    public Vector2 columnOffset;
}
