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

    [Tooltip("Tag put on everything the player can crash into. Must exist in the Tag Manager.")]
    public string obstacleTag = "Obstacle";

    [Tooltip("Rock casting real time shadows looks better but costs a lot on mobile.")]
    public bool castShadows = false;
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
    public float wallThickness;
    public float length;

    // Ceiling opening that lets daylight in.
    public bool hasOpening;
    public float openingWidth;
    public float openingOffset;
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
