using UnityEngine;

/*
 * The shape of the rock around the centre line.
 *
 * Answers one question: how far is the wall from the path at angle theta and
 * world z. Everything that needs to know where the rock is - the tunnel mesh,
 * the wall collision check, the decoration placement - calls in here, so they
 * cannot drift apart and put a stalactite inside the ceiling.
 *
 * The shape is an ellipse (so the existing width/height difficulty curve still
 * means something) multiplied by a sum of sine waves, the same trick CavePath
 * uses for the centre line. Two properties of that sum matter:
 *
 *   - the angular terms are *integer* harmonics, so the noise is exactly
 *     2*pi periodic and a ring of vertices closes with no seam;
 *   - it is continuous in z, so two segments meeting at the same world z build
 *     the same wall and the joint is invisible.
 *
 * No state, no lookups, no allocation - a ring can be rebuilt any time.
 */
[System.Serializable]
public class CaveProfile
{
    // Integer harmonics keep the noise periodic around the ring. The primes are
    // there so the lobes do not line up into an obvious flower shape.
    private static readonly int[] Harmonics = { 2, 3, 5, 7 };
    private static readonly float[] Weights = { 0.45f, 0.28f, 0.17f, 0.10f };
    private static readonly float[] FrequencyScale = { 1f, 1.7f, 2.6f, 3.9f };

    [Tooltip("How far the wall deviates from the ellipse, as a fraction of the radius. This is rock, not a pipe - do not set it to 0.")]
    [Range(0f, 0.6f)]
    [SerializeField] private float roughness = 0.22f;

    [Tooltip("How quickly the wall changes along the tunnel. Higher is craggier, lower is smoother and easier to read at speed.")]
    [SerializeField] private float lengthFrequency = 0.045f;

    [Tooltip("Extra roughness on the ceiling relative to the floor. Caves are lumpy overhead and worn smooth underneath.")]
    [Range(0f, 1f)]
    [SerializeField] private float ceilingBias = 0.4f;

    private readonly float[] phases = new float[Harmonics.Length];

    public void Init(int seed)
    {
        System.Random rng = new System.Random(seed ^ 0x5F3759DF);

        for (int i = 0; i < phases.Length; i++)
            phases[i] = (float)rng.NextDouble() * Mathf.PI * 2f;
    }

    /*
     * Worst case fraction of the ellipse the rock can eat into. The flyable
     * corridor is never narrower than this times the nominal width, which is
     * what the editor check wants to know.
     */
    public float MinRadiusScale => Mathf.Max(0.1f, 1f - roughness * (1f + ceilingBias));

    public float Radius(float angle, float z, float halfWidth, float halfHeight)
    {
        Sample(angle, z, halfWidth, halfHeight, out float radius, out _, out _);

        return radius;
    }

    /*
     * The radius and both of its derivatives in one go.
     *
     * The mesh needs the derivatives to work out a normal analytically. Doing it
     * this way rather than through Mesh.RecalculateNormals matters: recalculating
     * allocates and runs over the whole mesh every time a segment recycles, which
     * is exactly the per-frame garbage the streaming design is trying to avoid.
     */
    public void Sample(
        float angle,
        float z,
        float halfWidth,
        float halfHeight,
        out float radius,
        out float dRadiusDAngle,
        out float dRadiusDZ)
    {
        float cos = Mathf.Cos(angle);
        float sin = Mathf.Sin(angle);

        // Radius of the ellipse at this angle, and how fast it is changing.
        float invW2 = 1f / (halfWidth * halfWidth);
        float invH2 = 1f / (halfHeight * halfHeight);

        float ellipse = 1f / Mathf.Sqrt(cos * cos * invW2 + sin * sin * invH2);
        float dEllipse = -ellipse * ellipse * ellipse * cos * sin * (invH2 - invW2);

        // The lumpiness itself, plus its slope around the ring and along the tunnel.
        float noise = 0f;
        float dNoiseDAngle = 0f;
        float dNoiseDZ = 0f;

        for (int i = 0; i < Harmonics.Length; i++)
        {
            float amplitude = roughness * Weights[i];
            float frequency = lengthFrequency * FrequencyScale[i];
            float phase = Harmonics[i] * angle + frequency * z + phases[i];

            noise += amplitude * Mathf.Sin(phase);
            dNoiseDAngle += amplitude * Harmonics[i] * Mathf.Cos(phase);
            dNoiseDZ += amplitude * frequency * Mathf.Cos(phase);
        }

        // Weighting the noise by height is what stops the tunnel reading as a
        // pipe: the roof breaks up while the floor stays flyable.
        float weight = 1f + ceilingBias * sin;
        float dWeight = ceilingBias * cos;

        float shaped = weight * noise;
        float dShapedDAngle = dWeight * noise + weight * dNoiseDAngle;
        float dShapedDZ = weight * dNoiseDZ;

        radius = ellipse * (1f + shaped);
        dRadiusDAngle = dEllipse * (1f + shaped) + ellipse * dShapedDAngle;
        dRadiusDZ = ellipse * dShapedDZ;
    }

    /*
     * Inward normal at a point on the wall, in the tunnel's own frame
     * (x right, y up, z along the tunnel).
     *
     * Derived from the cross product of the two surface tangents. The path's own
     * curvature is ignored - it bends over hundreds of units while the tunnel is
     * tens across, so the error is far below what a normal map hides anyway.
     */
    public Vector3 Normal(float cos, float sin, float radius, float dRadiusDAngle, float dRadiusDZ)
    {
        Vector3 outward = new Vector3(
            dRadiusDAngle * sin + radius * cos,
            radius * sin - dRadiusDAngle * cos,
            -radius * dRadiusDZ);

        return -outward.normalized;
    }
}
