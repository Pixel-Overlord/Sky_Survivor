using UnityEngine;
using UnityEngine.Rendering;

/*
 * One slice of the cave, built out of Unity primitives.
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

    private Transform floor;
    private Transform ceilingLeft;
    private Transform ceilingRight;
    private Transform wallLeft;
    private Transform wallRight;
    private Transform divider;
    private Transform stalactite;
    private Transform boulder;
    private Transform column;
    private Transform shaft;

    private Light openingLight;

    public bool IsBuilt => style != null;

    /*
     * Creates the primitives this segment will reuse for its whole life.
     * Called once by the pool.
     */
    public void Build(CaveStyle caveStyle)
    {
        style = caveStyle;

        floor = CreateRock(PrimitiveType.Cube, "Floor");
        ceilingLeft = CreateRock(PrimitiveType.Cube, "Ceiling Left");
        ceilingRight = CreateRock(PrimitiveType.Cube, "Ceiling Right");
        wallLeft = CreateRock(PrimitiveType.Cube, "Wall Left");
        wallRight = CreateRock(PrimitiveType.Cube, "Wall Right");
        divider = CreateRock(PrimitiveType.Cube, "Lane Divider");
        stalactite = CreateRock(PrimitiveType.Cylinder, "Stalactite");
        boulder = CreateRock(PrimitiveType.Capsule, "Boulder");
        column = CreateRock(PrimitiveType.Cylinder, "Column");

        CreateOpeningLight();
        CreateLightShaft();
    }

    /*
     * Pushes a recipe into the primitives. Anything the recipe does not ask for
     * is simply switched off, so a plain stretch of tunnel costs five renderers.
     */
    public void Apply(in CaveSegmentShape shape)
    {
        float halfHeight = shape.height * 0.5f;
        float halfWidth = shape.width * 0.5f;
        float thickness = shape.wallThickness;
        float span = shape.width + thickness * 2f;

        floor.localScale = new Vector3(span, thickness, shape.length);
        floor.localPosition = new Vector3(0f, -(halfHeight + thickness * 0.5f), 0f);

        wallLeft.localScale = new Vector3(thickness, shape.height, shape.length);
        wallLeft.localPosition = new Vector3(-(halfWidth + thickness * 0.5f), 0f, 0f);

        wallRight.localScale = wallLeft.localScale;
        wallRight.localPosition = new Vector3(halfWidth + thickness * 0.5f, 0f, 0f);

        ApplyCeiling(shape, span, halfHeight, thickness);
        ApplyOpening(shape, halfHeight);
        ApplyDivider(shape);
        ApplyDecoration(shape, halfHeight);
    }

    /*
     * The ceiling is always two slabs. With no opening they simply meet in the
     * middle; with one they part to leave a hole for the daylight.
     */
    private void ApplyCeiling(in CaveSegmentShape shape, float span, float halfHeight, float thickness)
    {
        float gap = shape.hasOpening ? shape.openingWidth : 0f;
        float centre = shape.hasOpening ? shape.openingOffset : 0f;

        float half = span * 0.5f;

        // Keep the hole fully inside the ceiling so neither slab collapses.
        centre = Mathf.Clamp(centre, -half + gap * 0.5f + 1f, half - gap * 0.5f - 1f);

        float leftWidth = Mathf.Max(0.01f, centre - gap * 0.5f + half);
        float rightWidth = Mathf.Max(0.01f, half - centre - gap * 0.5f);

        float ceilingY = halfHeight + thickness * 0.5f;

        ceilingLeft.localScale = new Vector3(leftWidth, thickness, shape.length);
        ceilingLeft.localPosition = new Vector3(-half + leftWidth * 0.5f, ceilingY, 0f);

        ceilingRight.localScale = new Vector3(rightWidth, thickness, shape.length);
        ceilingRight.localPosition = new Vector3(half - rightWidth * 0.5f, ceilingY, 0f);
    }

    /*
     * Light coming in from outside. The point light does the actual lighting,
     * the stretched cylinder is the visible shaft of dusty daylight.
     */
    private void ApplyOpening(in CaveSegmentShape shape, float halfHeight)
    {
        if (openingLight != null)
        {
            openingLight.gameObject.SetActive(shape.hasOpening);

            if (shape.hasOpening)
            {
                openingLight.transform.localPosition = new Vector3(shape.openingOffset, halfHeight - 1f, 0f);
                openingLight.intensity = shape.lightIntensity;
                openingLight.range = shape.lightRange;
                openingLight.color = shape.lightColor;
            }
        }

        if (shaft == null)
            return;

        shaft.gameObject.SetActive(shape.hasOpening);

        if (!shape.hasOpening)
            return;

        float shaftLength = shape.height * 0.85f;
        float radius = shape.openingWidth * 0.45f;

        shaft.localScale = new Vector3(radius, shaftLength * 0.5f, radius);
        shaft.localPosition = new Vector3(shape.openingOffset, halfHeight - shaftLength * 0.5f, 0f);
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

    private void ApplyDecoration(in CaveSegmentShape shape, float halfHeight)
    {
        stalactite.gameObject.SetActive(shape.hasStalactite);

        if (shape.hasStalactite)
        {
            stalactite.localScale = new Vector3(
                shape.stalactiteRadius,
                shape.stalactiteLength / StalactiteMeshHeight,
                shape.stalactiteRadius);

            stalactite.localPosition = new Vector3(
                shape.stalactiteOffset.x,
                halfHeight - shape.stalactiteLength * 0.5f,
                shape.stalactiteOffset.y);
        }

        boulder.gameObject.SetActive(shape.hasBoulder);

        if (shape.hasBoulder)
        {
            boulder.localScale = Vector3.one * shape.boulderSize;

            boulder.localPosition = new Vector3(
                shape.boulderOffset.x,
                -halfHeight + shape.boulderSize * (BoulderMeshHeight * 0.5f) * 0.55f,
                shape.boulderOffset.y);
        }

        column.gameObject.SetActive(shape.hasColumn);

        if (shape.hasColumn)
        {
            column.localScale = new Vector3(
                shape.columnRadius,
                shape.height * 0.5f,
                shape.columnRadius);

            column.localPosition = new Vector3(shape.columnOffset.x, 0f, shape.columnOffset.y);
        }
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
        openingLight.renderMode = LightRenderMode.ForcePixel;

        holder.SetActive(false);
    }

    private void CreateLightShaft()
    {
        if (style.shaftMaterial == null)
            return;

        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        part.name = "Light Shaft";
        part.transform.SetParent(transform, false);

        // Pure decoration - the player must be able to fly straight through it.
        Collider shaftCollider = part.GetComponent<Collider>();

        if (shaftCollider != null)
            Destroy(shaftCollider);

        MeshRenderer renderer = part.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = style.shaftMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        shaft = part.transform;
        shaft.gameObject.SetActive(false);
    }
}
