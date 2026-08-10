using UnityEngine;

/*
 * The centre line of the endless cave.
 *
 * Instead of storing a list of way points, the path is a sum of two sine waves
 * per axis. That gives us an infinitely long, perfectly smooth curve that can be
 * evaluated at any z with no allocation and no state, so a segment always lands
 * in exactly the same place no matter when it is spawned or recycled.
 *
 * The steepness of the curve is what decides how hard the cave is to fly through:
 * amplitude * frequency is the lateral units the player has to cover per unit of
 * forward travel. Keep MaxSlopeX below (movementSpeed / forwardSpeed) of the
 * plane or the tunnel will out run the player.
 */
[System.Serializable]
public class CavePath
{
    [SerializeField] private float baseHeight = 22f;

    [Header("Horizontal sway")]
    [SerializeField] private float swayAmplitudeX = 18f;
    [SerializeField] private float swayFrequencyX = 0.010f;
    [SerializeField] private float detailAmplitudeX = 6f;
    [SerializeField] private float detailFrequencyX = 0.025f;

    [Header("Vertical sway")]
    [SerializeField] private float swayAmplitudeY = 6f;
    [SerializeField] private float swayFrequencyY = 0.014f;
    [SerializeField] private float detailAmplitudeY = 3f;
    [SerializeField] private float detailFrequencyY = 0.031f;

    private float phaseX1, phaseX2, phaseY1, phaseY2;
    private float offsetX, offsetY;

    /*
     * Randomises the shape of the run, then shifts the whole curve so that
     * z = 0 always evaluates to (0, baseHeight, 0). The player starts dead
     * centre in the tunnel however the phases came out.
     */
    public void Init(int seed)
    {
        System.Random rng = new System.Random(seed);

        phaseX1 = NextAngle(rng);
        phaseX2 = NextAngle(rng);
        phaseY1 = NextAngle(rng);
        phaseY2 = NextAngle(rng);

        offsetX = 0f;
        offsetY = 0f;

        Vector3 start = Evaluate(0f);

        offsetX = -start.x;
        offsetY = baseHeight - start.y;
    }

    public Vector3 Evaluate(float z)
    {
        float x = offsetX
            + swayAmplitudeX * Mathf.Sin(z * swayFrequencyX + phaseX1)
            + detailAmplitudeX * Mathf.Sin(z * detailFrequencyX + phaseX2);

        float y = baseHeight + offsetY
            + swayAmplitudeY * Mathf.Sin(z * swayFrequencyY + phaseY1)
            + detailAmplitudeY * Mathf.Sin(z * detailFrequencyY + phaseY2);

        return new Vector3(x, y, z);
    }

    /*
     * Rate of change of the centre line per unit of forward travel. Because the
     * path is parameterised by z, dz/dz is 1 and the x/y components are exactly
     * the lateral units the plane has to cover to stay level with the tunnel.
     * MaxSlopeX/MaxSlopeY below are just this at its worst case.
     */
    public Vector3 Derivative(float z)
    {
        float dx = swayAmplitudeX * swayFrequencyX * Mathf.Cos(z * swayFrequencyX + phaseX1)
            + detailAmplitudeX * detailFrequencyX * Mathf.Cos(z * detailFrequencyX + phaseX2);

        float dy = swayAmplitudeY * swayFrequencyY * Mathf.Cos(z * swayFrequencyY + phaseY1)
            + detailAmplitudeY * detailFrequencyY * Mathf.Cos(z * detailFrequencyY + phaseY2);

        return new Vector3(dx, dy, 1f);
    }

    // Direction the tunnel is heading at z, sampled either side to stay cheap.
    public Quaternion Rotation(float z)
    {
        Vector3 forward = Evaluate(z + 1f) - Evaluate(z - 1f);

        return Quaternion.LookRotation(forward.normalized, Vector3.up);
    }

    public float BaseHeight => baseHeight;

    // Worst case lateral units the player must cover per unit of forward travel.
    public float MaxSlopeX => swayAmplitudeX * swayFrequencyX + detailAmplitudeX * detailFrequencyX;

    public float MaxSlopeY => swayAmplitudeY * swayFrequencyY + detailAmplitudeY * detailFrequencyY;

    private static float NextAngle(System.Random rng)
    {
        return (float)rng.NextDouble() * Mathf.PI * 2f;
    }
}
