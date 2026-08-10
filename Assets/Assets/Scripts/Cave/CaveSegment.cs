using UnityEngine;
using UnityEngine.Rendering;

/*
 * One slice of the cave.
 *
 * The rock itself is a generated tube - see CaveTunnelMesh - because the five
 * stretched cubes this used to be built from could only ever read as a square
 * corridor, however it was lit. Everything else the segment carries (the lane
 * divider, the decoration, the light shaft) is still a primitive, since those
 * genuinely are simple shapes and they are the only things the player collides
 * with as real physics bodies.
 *
 * Local space of a segment is: +Z down the tunnel, +X right, +Y up. The
 * generator rotates the root to follow the path, so everything in here can be
 * laid out as if the tunnel were perfectly straight.
 *
 * Every child is created once in Build() and only ever re-scaled, re-positioned
 * or toggled afterwards. That keeps the streaming allocation free.
 */
public class CaveSegment : MonoBehaviour
{
    private const float StalactiteMeshHeight = 2f; // Unity's cylinder and capsule
    private const float BoulderMeshHeight = 2f;    // primitives are 2 units tall

    private CaveStyle style;
    private CaveGenerator cave;

    private CaveTunnelMesh shell;

    private Transform divider;
    private Transform stalactite;
    private Transform boulder;
    private Transform column;
    private Transform shaft;
    private Transform sky;

    private Light openingLight;

    public bool IsBuilt => style != null;

    /*
     * Creates the shell and the primitives this segment will reuse for its whole
     * life. Called once by the pool.
     */
    public void Build(CaveStyle caveStyle, CaveGenerator generator)
    {
        style = caveStyle;
        cave = generator;

        CreateShell();

        divider = CreateRock(PrimitiveType.Cube, "Lane Divider");
        stalactite = CreateRock(PrimitiveType.Cylinder, "Stalactite");
        boulder = CreateRock(PrimitiveType.Capsule, "Boulder");
        column = CreateRock(PrimitiveType.Cylinder, "Column");

        CreateOpeningLight();
        CreateLightShaft();
    }

    /*
     * Pushes a recipe into the segment. centreZ is the world z the generator put
     * the root at, which is what the shell needs to know which stretch of the
     * path it is covering.
     */
    public void Apply(in CaveSegmentShape shape, float centreZ)
    {
        float half = cave.SegmentLength * 0.5f;

        shell.Rebuild(
            cave,
            transform,
            centreZ - half,
            centreZ + half,
            shape,
            style.uvScaleAround,
            style.uvScaleAlong);

        ApplyOpening(shape, centreZ);
        ApplyDivider(shape);
        ApplyDecoration(shape, centreZ);
    }

    /*
     * Light coming in from outside. Three pieces: a point light doing the actual
     * lighting, a cone of additive haze for the beam, and a disc of daylight
     * just above the hole so looking up the shaft lands on something bright
     * instead of on the black inside of the skybox.
     *
     * All three are sized from the hole the shell actually punched, so the beam
     * fills its opening rather than hanging beside it.
     */
    private void ApplyOpening(in CaveSegmentShape shape, float centreZ)
    {
        float roof = RadiusAt(Mathf.PI * 0.5f, centreZ);
        float floor = RadiusAt(-Mathf.PI * 0.5f, centreZ);

        // Half the width of the hole where it meets the roof.
        float holeRadius = roof * Mathf.Sin(CaveTunnelMesh.OpeningHalfAngle(shape));

        if (openingLight != null)
        {
            openingLight.gameObject.SetActive(shape.hasOpening);

            if (shape.hasOpening)
            {
                openingLight.transform.localPosition = new Vector3(0f, roof - 1f, 0f);
                openingLight.intensity = shape.lightIntensity;
                openingLight.range = shape.lightRange;
                openingLight.color = shape.lightColor;
            }
        }

        if (shaft == null)
            return;

        shaft.gameObject.SetActive(shape.hasOpening);

        if (sky != null)
            sky.gameObject.SetActive(shape.hasOpening);

        if (!shape.hasOpening)
            return;

        // The beam stops short of the floor. It is faded out to nothing by then
        // anyway, and reaching all the way down is what made the old cylinder
        // read as a pillar standing in the tunnel.
        float length = (roof + floor) * 0.7f;

        shaft.localPosition = new Vector3(0f, roof, 0f);
        shaft.localScale = new Vector3(holeRadius, length, holeRadius);

        if (sky != null)
        {
            sky.localPosition = new Vector3(0f, roof + holeRadius * 0.3f, 0f);
            sky.localScale = Vector3.one * (holeRadius * 1.15f);
        }
    }

    /*
     * A slab straight down the middle of the tunnel. Because one of these sits
     * on each segment of a junction the wall bends with the path instead of
     * cutting through it, and the player has to commit to a lane.
     */
    private void ApplyDivider(in CaveSegmentShape shape)
    {
        divider.gameObject.SetActive(shape.hasDivider);

        if (!shape.hasDivider)
            return;

        divider.localScale = shape.dividerIsVertical
            ? new Vector3(shape.dividerThickness, shape.height, shape.length)
            : new Vector3(shape.width, shape.dividerThickness, shape.length);

        divider.localPosition = Vector3.zero;
    }

    /*
     * Decoration hangs off the wall rather than off a nominal box, so a
     * stalactite grows out of the roof that is actually there and a boulder
     * sits on the floor instead of floating above a dip in it.
     */
    private void ApplyDecoration(in CaveSegmentShape shape, float centreZ)
    {
        stalactite.gameObject.SetActive(shape.hasStalactite);

        if (shape.hasStalactite)
        {
            float z = shape.stalactiteOffset.y;
            float angle = AngleTowards(shape.stalactiteOffset.x, centreZ + z, true);
            Vector3 anchor = SurfacePoint(angle, centreZ + z, z);

            stalactite.localScale = new Vector3(
                shape.stalactiteRadius,
                shape.stalactiteLength / StalactiteMeshHeight,
                shape.stalactiteRadius);

            stalactite.localPosition = anchor - new Vector3(0f, shape.stalactiteLength * 0.5f, 0f);
        }

        boulder.gameObject.SetActive(shape.hasBoulder);

        if (shape.hasBoulder)
        {
            float z = shape.boulderOffset.y;
            float angle = AngleTowards(shape.boulderOffset.x, centreZ + z, false);
            Vector3 anchor = SurfacePoint(angle, centreZ + z, z);

            boulder.localScale = Vector3.one * shape.boulderSize;

            boulder.localPosition = anchor
                + new Vector3(0f, shape.boulderSize * (BoulderMeshHeight * 0.5f) * 0.55f, 0f);
        }

        column.gameObject.SetActive(shape.hasColumn);

        if (shape.hasColumn)
        {
            float z = centreZ + shape.columnOffset.y;

            float roof = RadiusAt(Mathf.PI * 0.5f, z);
            float floor = RadiusAt(-Mathf.PI * 0.5f, z);

            // Unity's cylinder is two units tall, so the scale is half the span
            // it has to bridge, and it sits at the middle of that span.
            column.localScale = new Vector3(shape.columnRadius, (roof + floor) * 0.5f, shape.columnRadius);
            column.localPosition = new Vector3(
                shape.columnOffset.x,
                (roof - floor) * 0.5f,
                shape.columnOffset.y);
        }
    }

    /*
     * The ring angle that lands nearest a given sideways offset, on the roof or
     * on the floor. Solved directly rather than searched: on an ellipse the x
     * offset alone fixes the angle once the half is chosen.
     */
    private float AngleTowards(float sidewaysOffset, float worldZ, bool ceiling)
    {
        cave.CrossSection(worldZ, out float halfWidth, out _);

        float ratio = Mathf.Clamp(sidewaysOffset / halfWidth, -0.9f, 0.9f);
        float angle = Mathf.Acos(ratio);

        return ceiling ? angle : -angle;
    }

    private Vector3 SurfacePoint(float angle, float worldZ, float localZ)
    {
        float radius = RadiusAt(angle, worldZ);

        return new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, localZ);
    }

    private float RadiusAt(float angle, float worldZ)
    {
        cave.CrossSection(worldZ, out float halfWidth, out float halfHeight);

        return cave.Profile.Radius(angle, worldZ, halfWidth, halfHeight);
    }

    private void CreateShell()
    {
        GameObject part = new GameObject("Shell");
        part.transform.SetParent(transform, false);

        shell = new CaveTunnelMesh(style.shellSides, style.shellRings);

        part.AddComponent<MeshFilter>().sharedMesh = shell.Mesh;

        MeshRenderer renderer = part.AddComponent<MeshRenderer>();

        if (style.rockMaterial != null)
            renderer.sharedMaterial = style.rockMaterial;

        renderer.shadowCastingMode = style.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

        // No collider. The wall is checked analytically against the same profile
        // the mesh was built from - see CaveGenerator.IsOutsideTunnel - which is
        // exact, cannot be tunnelled through at speed, and saves cooking a mesh
        // collider twice a second while the cave streams.
    }

    private Transform CreateRock(PrimitiveType type, string partName)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = partName;
        part.transform.SetParent(transform, false);

        if (!string.IsNullOrEmpty(style.obstacleTag))
            part.tag = style.obstacleTag;

        MeshRenderer renderer = part.GetComponent<MeshRenderer>();

        if (style.rockMaterial != null)
            renderer.sharedMaterial = style.rockMaterial;

        renderer.shadowCastingMode = style.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

        return part.transform;
    }

    private void CreateOpeningLight()
    {
        GameObject holder = new GameObject("Opening Light");
        holder.transform.SetParent(transform, false);

        openingLight = holder.AddComponent<Light>();
        openingLight.type = LightType.Point;
        openingLight.shadows = LightShadows.None;

        // Auto rather than ForcePixel: several openings are in view at once and
        // in forward rendering each per pixel light is another draw pass. The
        // quality setting decides how many of the nearest ones earn one.
        openingLight.renderMode = LightRenderMode.Auto;

        holder.SetActive(false);
    }

    private void CreateLightShaft()
    {
        if (style.shaftMaterial == null)
            return;

        shaft = CreateGlow("Light Shaft", CaveShaftMesh.Shaft);

        if (style.useSkyDome)
            sky = CreateGlow("Sky", CaveShaftMesh.Sky);
    }

    /*
     * Unlit additive geometry: no collider, because the player flies straight
     * through it, and no shadows or lighting, because it is light rather than
     * something being lit.
     */
    private Transform CreateGlow(string partName, Mesh mesh)
    {
        GameObject part = new GameObject(partName);
        part.transform.SetParent(transform, false);

        part.AddComponent<MeshFilter>().sharedMesh = mesh;

        MeshRenderer renderer = part.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = style.shaftMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;

        part.SetActive(false);

        return part.transform;
    }

    private void OnDestroy()
    {
        shell?.Dispose();
    }
}
