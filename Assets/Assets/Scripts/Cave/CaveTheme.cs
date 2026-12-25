using UnityEngine;

/// <summary>Look of one cave style. Make a new asset per style (dark, jewel, water...) and reuse the same tunnel pieces.</summary>
[CreateAssetMenu(menuName = "Sky Survivor/Cave Theme")]
public class CaveTheme : ScriptableObject
{
    public string displayName = "CRYSTAL CAVE";
    public Color rock = new Color(0.4f, 0.48f, 0.62f);
    public Color obstacle = new Color(0.72f, 0.82f, 0.95f);
    [ColorUsage(false, true)] public Color crystal = new Color(0.05f, 0.85f, 1f);
    [ColorUsage(false, true)] public Color glow = new Color(0.03f, 0.85f, 1.1f);
    public Color ambient = new Color(0.1f, 0.13f, 0.21f);
    public Color fog = new Color(0.012f, 0.035f, 0.065f);
    [ColorUsage(false, true)] public Color exitLight = new Color(1.5f, 0.85f, 0.35f);
    public float fogDistance = 330f;
    [Tooltip("Soft light all around the ship. 0 leaves only the lamp's beam.")]
    public float headlightRange = 75f;
    [Tooltip("How far crystals or mushrooms light the rock, compared to the crystal cave.")]
    public float glowSize = 1f;
    [Tooltip("How bright the ship itself looks. Lower it in dark caves.")]
    [Range(0f, 1f)] public float shipLight = 1f;

    [Header("Glowing things on the walls (empty: the crystals set on CaveDirector)")]
    public GameObject[] lights;
    [Tooltip("Grow upwards from the lower walls, like mushrooms, instead of straight out of any side wall.")]
    public bool lightsGrowUp;
    [Tooltip("Light only one side at a time, so the player has to choose a side.")]
    public bool lightOneSide;

    [Header("Ship lamp (range 0: this cave does not need it)")]
    public float beamRange;
    [ColorUsage(false, true)] public Color beam = new Color(1.5f, 1.3f, 0.95f);

    [Header("Extra dangers")]
    [Tooltip("Rocks that float in the open.")]
    public GameObject[] floaters;
    [Tooltip("Tunnel shapes only this cave has.")]
    public CavePiece[] extraTunnels;
    [Tooltip("Chance that a ceiling spike drops when the ship comes near.")]
    [Range(0f, 1f)] public float fallingChance;
}
