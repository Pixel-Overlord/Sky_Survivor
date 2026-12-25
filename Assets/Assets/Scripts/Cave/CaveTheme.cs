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
    public float headlightRange = 75f;
}
