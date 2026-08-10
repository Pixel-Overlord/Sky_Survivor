using System.Collections.Generic;
using UnityEngine;

/*
 * Endless cave streamer - the replacement for BuildingSpawner.
 *
 * The cave is a chain of fixed length segments laid along CavePath. Segments
 * ahead of the player are pulled from the pool, segments behind it are handed
 * back, so the number of live objects stays flat no matter how far the run gets.
 *
 * Every feature of a segment (opening, junction, decoration) is derived from a
 * hash of its index, so a segment always looks the same whether it is spawned
 * now or after a recycle, and a whole run can be reproduced from one seed.
 */
[RequireComponent(typeof(CaveSegmentPool))]
public class CaveGenerator : MonoBehaviour
{
    [SerializeField] private Transform player;

    [Header("Look")]
    [SerializeField] private CaveStyle style = new();

    [Header("Path")]
    [SerializeField] private int seed = 12345;
    [SerializeField] private CavePath path = new();
    [Tooltip("The shape of the rock around the centre line. The mesh, the wall collision and the decoration all read from this.")]
    [SerializeField] private CaveProfile profile = new();

    [Header("Cave mouth")]
    [Tooltip("Where the tunnel begins. There is open sky before this, and no cave is ever built behind it.")]
    [SerializeField] private float caveMouthZ = 0f;
    [Tooltip("Put the player in the open this far in front of the mouth, lined up to fly straight in.")]
    [SerializeField] private float approachDistance = 35f;
    [SerializeField] private bool startPlayerAtMouth = true;
    [Tooltip("Rock face around the entrance, so the cave reads as a hole in a cliff and not a floating pipe.")]
    [SerializeField] private bool buildMouthFacade = true;
    [SerializeField] private float facadeExtent = 45f;

    [Header("Tunnel")]
    [SerializeField] private float segmentLength = 10f;
    [Tooltip("Slabs are made slightly longer than a segment so the joints stay closed on bends.")]
    [SerializeField] private float segmentOverlap = 1.3f;
    [SerializeField] private float wallThickness = 2f;
    [SerializeField] private float startWidth = 30f;
    [SerializeField] private float startHeight = 22f;
    [SerializeField] private float endWidth = 18f;
    [SerializeField] private float endHeight = 14f;
    [Tooltip("Distance over which the cave tightens from start size to end size.")]
    [SerializeField] private float difficultyDistance = 2500f;

    [Header("Streaming")]
    [Tooltip("Fog hides anything past ~80 units, so streaming further than this is wasted draw calls.")]
    [SerializeField] private float spawnAheadDistance = 140f;
    [Tooltip("Must stay larger than how far the camera sits behind the aircraft, or the cave vanishes on screen.")]
    [SerializeField] private float despawnBehindDistance = 40f;

    [Header("Junctions")]
    [Tooltip("A rock wall splits the tunnel into two lanes this often (in segments).")]
    [SerializeField] private int junctionEverySegments = 14;
    [SerializeField] private int junctionEverySegmentsLate = 8;
    [SerializeField] private int junctionLengthSegments = 3;
    [SerializeField] private float dividerThickness = 5f;

    [Header("Openings (daylight)")]
    [Tooltip("Openings are meant to be a moment of relief. One every couple of hundred units reads as daylight; one every few segments reads as a colander.")]
    [SerializeField] private int openingEverySegments = 9;
    [Range(0f, 1f)]
    [SerializeField] private float openingChance = 0.55f;
    [SerializeField] private Vector2 openingWidthRange = new(6f, 14f);
    [SerializeField] private float lightIntensity = 3.2f;
    [SerializeField] private float lightRange = 55f;
    [SerializeField] private Color lightColor = new(0.85f, 0.93f, 1f);

    [Header("Decoration")]
    [Range(0f, 1f)]
    [SerializeField] private float stalactiteChance = 0.55f;
    [Range(0f, 1f)]
    [SerializeField] private float boulderChance = 0.35f;
    [Range(0f, 1f)]
    [SerializeField] private float columnChance = 0.18f;

    [Header("Ambience")]
    [Tooltip("Darkens ambient light and turns on fog so the openings actually read as light.")]
    [SerializeField] private bool applyCaveAmbience = true;
    [SerializeField] private Color ambientColor = new(0.06f, 0.07f, 0.09f);
    [Tooltip("Tinted towards the rock rather than black, so distance reads as depth instead of a hole in the world.")]
    [SerializeField] private Color fogColor = new(0.07f, 0.06f, 0.06f);
    [SerializeField] private float fogDensity = 0.012f;
    [Tooltip("How many lights get a per pixel pass. Each one is another draw of the tunnel, so keep it low for WebGL.")]
    [Range(1, 8)]
    [SerializeField] private int maxPixelLights = 3;

    [Header("Headlight")]
    [Tooltip("A spot light on the aircraft. Without it the rock is only ever lit from the openings and the cave reads flat.")]
    [SerializeField] private bool attachHeadlight = true;
    [SerializeField] private float headlightAngle = 70f;
    [SerializeField] private float headlightRange = 90f;
    [SerializeField] private float headlightIntensity = 2.6f;
    [SerializeField] private Color headlightColor = new(1f, 0.95f, 0.85f);

    private readonly List<CaveSegment> activeSegments = new();
    private readonly List<int> activeIndices = new();

    private const string HeadlightName = "Cave Headlight";

    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");

    private CaveSegmentPool pool;

    private int nextSegmentIndex;

    public CavePath Path => path;

    public CaveProfile Profile => profile;

    public float SegmentLength => segmentLength;

    private void Awake()
    {
        pool = GetComponent<CaveSegmentPool>();

        path.Init(seed);
        profile.Init(seed);

        PrepareRockMaterial();

        if (applyCaveAmbience)
            ApplyAmbience();
    }

    /*
     * Hands the generated rock maps to the material.
     *
     * Done on a copy rather than on the asset itself: assigning a run time
     * texture to a shared material would dirty CaveRock.mat on disk every time
     * the game is played in the editor, and leave a dangling reference behind.
     */
    private void PrepareRockMaterial()
    {
        if (style.rockMaterial == null)
            return;

        Material instance = new Material(style.rockMaterial)
        {
            name = style.rockMaterial.name + " (generated)"
        };

        if (instance.HasProperty(MainTexId))
            instance.SetTexture(MainTexId, CaveTextures.Albedo);

        if (instance.HasProperty(BumpMapId))
        {
            instance.SetTexture(BumpMapId, CaveTextures.Normal);

            // Standard gates its normal map behind a keyword, so this is what
            // makes the rock still look like rock if the material was never
            // moved onto the cave shader. Harmless on the cave shader itself.
            instance.EnableKeyword("_NORMALMAP");
        }

        style.rockMaterial = instance;
    }

    private void Start()
    {
        if (player == null)
        {
            Debug.LogError("CaveGenerator has no player assigned - the cave cannot stream.", this);
            enabled = false;
            return;
        }

        pool.Initialize(style, this, LiveSegmentCount() + 4);

        // Segment 0 is the mouth. The cave never extends behind it.
        nextSegmentIndex = 0;

        if (startPlayerAtMouth)
            MovePlayerToMouth();

        while (SegmentZ(nextSegmentIndex) < player.position.z + spawnAheadDistance)
            SpawnSegment();

        if (attachHeadlight)
            AttachHeadlight();

        if (buildMouthFacade)
            BuildMouthFacade();
    }

    /*
     * Drops the player in the open air in front of the entrance, lined up with
     * the centre of the opening so the run starts by flying into the cave
     * rather than already being inside it.
     *
     * The centre line is sampled at the spawn z rather than at the mouth: over
     * approachDistance the path has already drifted, so the mouth's x/y would put
     * the player off to one side of the line they are about to fly along. The
     * rotation comes from the path too, so the plane is lined up with the tunnel
     * on the very first frame instead of sitting flat while the camera is not.
     */
    private void MovePlayerToMouth()
    {
        float z = caveMouthZ - approachDistance;

        player.SetPositionAndRotation(path.Evaluate(z), path.Rotation(z));
    }

    private void Update()
    {
        while (SegmentZ(nextSegmentIndex) < player.position.z + spawnAheadDistance)
            SpawnSegment();

        RecycleSegmentsBehindPlayer();
    }

    /*
     * Takes the next segment from the pool, drops it on the path and gives it
     * the recipe worked out for its index.
     */
    private void SpawnSegment()
    {
        CaveSegment segment = pool.GetSegment();

        int index = nextSegmentIndex;
        float z = SegmentZ(index);

        segment.transform.SetPositionAndRotation(path.Evaluate(z), path.Rotation(z));
        segment.Apply(BuildShape(index, z), z);

        activeSegments.Add(segment);
        activeIndices.Add(index);

        nextSegmentIndex++;
    }

    private void RecycleSegmentsBehindPlayer()
    {
        for (int i = activeSegments.Count - 1; i >= 0; i--)
        {
            if (SegmentZ(activeIndices[i]) < player.position.z - despawnBehindDistance)
            {
                pool.ReturnSegment(activeSegments[i]);
                activeSegments.RemoveAt(i);
                activeIndices.RemoveAt(i);
            }
        }
    }

    /*
     * The nominal half width and half height of the tunnel at a world z.
     *
     * This has to be a smooth function of z rather than a per segment constant,
     * because the shell mesh evaluates it at every ring: if two segments meeting
     * at a boundary disagreed about the size by even a little, the joint would
     * show as a step in the rock. It is also why a junction no longer widens the
     * tunnel - that widening was a per segment jump, and there is nowhere to put
     * one now. Tune dividerThickness instead if the lanes feel tight.
     */
    public void CrossSection(float z, out float halfWidth, out float halfHeight)
    {
        float progress = Mathf.Clamp01((z - caveMouthZ) / Mathf.Max(1f, difficultyDistance));

        // Slow breathing of the cross section so the tunnel never reads as a pipe.
        float breathe = 1f + 0.12f * Mathf.Sin(z * 0.021f);

        halfWidth = Mathf.Lerp(startWidth, endWidth, progress) * breathe * 0.5f;
        halfHeight = Mathf.Lerp(startHeight, endHeight, progress) * breathe * 0.5f;
    }

    /*
     * Whether a point is in the rock rather than in the tunnel.
     *
     * This is the wall collision, and it replaces putting a mesh collider on
     * every segment. It asks the profile the same question the mesh asked when
     * it was built, so it agrees with what the player can see exactly, it cannot
     * be tunnelled through at speed, and it costs no PhysX cook while the cave
     * streams - which is what would otherwise hitch a WebGL build.
     */
    public bool IsOutsideTunnel(Vector3 world, float clearance)
    {
        // There is open sky in front of the mouth. Nothing to hit out there, and
        // the cliff face itself is a real collider. The boundary is the front of
        // segment 0, which is where the shell actually starts.
        if (world.z < caveMouthZ - segmentLength * 0.5f)
            return false;

        Vector3 centre = path.Evaluate(world.z);
        Vector3 local = Quaternion.Inverse(path.Rotation(world.z)) * (world - centre);

        float distance = new Vector2(local.x, local.y).magnitude;

        if (distance <= 0.0001f)
            return false;

        float angle = Mathf.Atan2(local.y, local.x);

        CrossSection(world.z, out float halfWidth, out float halfHeight);

        return distance + clearance >= profile.Radius(angle, world.z, halfWidth, halfHeight);
    }

    /*
     * Decides what a given segment contains. Pure function of the index, so it
     * survives pooling and stays identical between runs with the same seed.
     */
    private CaveSegmentShape BuildShape(int index, float z)
    {
        float progress = Mathf.Clamp01((z - caveMouthZ) / Mathf.Max(1f, difficultyDistance));

        CrossSection(z, out float halfWidth, out float halfHeight);

        CaveSegmentShape shape = new()
        {
            width = halfWidth * 2f,
            height = halfHeight * 2f,
            wallThickness = wallThickness,
            length = segmentLength * segmentOverlap
        };

        bool inJunction = IsInJunction(index, progress, out bool verticalDivider);

        if (inJunction)
        {
            shape.hasDivider = true;
            shape.dividerIsVertical = verticalDivider;
            shape.dividerThickness = dividerThickness;

            return shape;
        }

        ApplyOpeningTo(ref shape, index);
        ApplyDecorationTo(ref shape, index);

        return shape;
    }

    /*
     * Junctions run for a few segments in a row. Each of those segments carries
     * its own piece of the dividing wall, which is what lets the fork bend with
     * the path instead of poking through the tunnel on a curve.
     */
    private bool IsInJunction(int index, float progress, out bool verticalDivider)
    {
        verticalDivider = true;

        int spacing = Mathf.Max(
            junctionLengthSegments + 3,
            Mathf.RoundToInt(Mathf.Lerp(junctionEverySegments, junctionEverySegmentsLate, progress)));

        // Give the player a clean run in before the first fork.
        if (index < spacing)
            return false;

        int offset = index % spacing;

        if (offset >= junctionLengthSegments)
            return false;

        // Half the forks are left/right, half are over/under.
        verticalDivider = Hash01(index / spacing, 31) < 0.6f;

        return true;
    }

    private void ApplyOpeningTo(ref CaveSegmentShape shape, int index)
    {
        if (openingEverySegments <= 0 || index % openingEverySegments != 0)
            return;

        if (Hash01(index, 7) > openingChance)
            return;

        // The hole has to leave real roof either side of it, however tight the
        // tunnel has become by this point in the run.
        shape.hasOpening = true;
        shape.openingWidth = Mathf.Min(
            HashRange(index, 11, openingWidthRange.x, openingWidthRange.y),
            shape.width * 0.3f);
        shape.lightIntensity = lightIntensity * HashRange(index, 17, 0.8f, 1.2f);
        shape.lightRange = lightRange;
        shape.lightColor = lightColor;
    }

    private void ApplyDecorationTo(ref CaveSegmentShape shape, int index)
    {
        float halfLength = segmentLength * 0.5f;

        if (Hash01(index, 23) < stalactiteChance)
        {
            shape.hasStalactite = true;
            shape.stalactiteRadius = HashRange(index, 29, 1.2f, 3.5f);
            shape.stalactiteLength = shape.height * HashRange(index, 37, 0.2f, 0.45f);
            shape.stalactiteOffset = new Vector2(
                HashRange(index, 41, -shape.width * 0.4f, shape.width * 0.4f),
                HashRange(index, 43, -halfLength, halfLength));
        }

        if (Hash01(index, 47) < boulderChance)
        {
            shape.hasBoulder = true;
            shape.boulderSize = HashRange(index, 53, 2f, 4.5f);
            shape.boulderOffset = new Vector2(
                HashRange(index, 59, -shape.width * 0.4f, shape.width * 0.4f),
                HashRange(index, 61, -halfLength, halfLength));
        }

        // Floor to ceiling pillars are the one piece of decoration the player
        // genuinely has to steer around, so they stay rare.
        if (Hash01(index, 67) < columnChance)
        {
            shape.hasColumn = true;
            shape.columnRadius = HashRange(index, 71, 1.5f, 3f);
            shape.columnOffset = new Vector2(
                HashRange(index, 73, -shape.width * 0.35f, shape.width * 0.35f),
                HashRange(index, 79, -halfLength, halfLength));
        }
    }

    /*
     * The cliff face the tunnel is a hole in. Without it the cave reads as a
     * pipe hanging in mid air when the player flies up to it.
     *
     * It used to be four cubes framing a rectangle, which only worked while the
     * tunnel was a rectangle too. Now it is a ring of quads whose inner edge is
     * the tunnel profile itself, so the hole is exactly the shape of the cave
     * behind it. Built once at start up and never recycled, so a mesh collider
     * on it is free - it is only the streaming segments that could not afford one.
     */
    private void BuildMouthFacade()
    {
        // The front face of segment 0, not its centre - the first segment
        // straddles caveMouthZ, and the cliff has to sit at the open end of it.
        float mouthZ = caveMouthZ - segmentLength * 0.5f;

        GameObject facade = new GameObject("Cave Mouth");
        facade.transform.SetParent(transform, false);
        facade.transform.SetPositionAndRotation(path.Evaluate(mouthZ), path.Rotation(mouthZ));

        CrossSection(mouthZ, out float halfWidth, out float halfHeight);

        int sides = Mathf.Max(8, style.shellSides);

        Vector3[] vertices = new Vector3[sides * 2];
        Vector2[] uvs = new Vector2[sides * 2];
        Color32[] colors = new Color32[sides * 2];
        int[] triangles = new int[sides * 6];

        for (int i = 0; i < sides; i++)
        {
            float angle = i / (float)sides * Mathf.PI * 2f;

            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);

            float inner = profile.Radius(angle, mouthZ, halfWidth, halfHeight);
            float outer = inner + facadeExtent;

            vertices[i] = new Vector3(cos * inner, sin * inner, 0f);
            vertices[i + sides] = new Vector3(cos * outer, sin * outer, 0f);

            uvs[i] = new Vector2(i / (float)sides * style.uvScaleAround, 0f);
            uvs[i + sides] = new Vector2(i / (float)sides * style.uvScaleAround, facadeExtent * style.uvScaleAlong);

            // The rock shader multiplies by vertex colour for its baked
            // occlusion; the rim of the hole is darker than the open cliff.
            colors[i] = new Color32(120, 120, 120, 255);
            colors[i + sides] = new Color32(255, 255, 255, 255);

            int next = (i + 1) % sides;
            int t = i * 6;

            // Facing back down the approach, towards the incoming player.
            triangles[t] = i;
            triangles[t + 1] = next;
            triangles[t + 2] = i + sides;

            triangles[t + 3] = next;
            triangles[t + 4] = next + sides;
            triangles[t + 5] = i + sides;
        }

        Mesh mesh = new Mesh { name = "Cave Mouth" };
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.colors32 = colors;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateTangents(); // the rock shader's normal map needs somewhere to sit
        mesh.RecalculateBounds();

        facade.AddComponent<MeshFilter>().sharedMesh = mesh;

        MeshRenderer renderer = facade.AddComponent<MeshRenderer>();

        if (style.rockMaterial != null)
            renderer.sharedMaterial = style.rockMaterial;

        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        MeshCollider collider = facade.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;

        if (!string.IsNullOrEmpty(style.obstacleTag))
            facade.tag = style.obstacleTag;
    }

    /*
     * A shadowless spot light on the aircraft. This is the single biggest reason
     * the tunnel reads as a cave rather than a lit corridor: the rock is only
     * revealed as the player sweeps past it, so the shape of the wall registers.
     */
    private void AttachHeadlight()
    {
        // Hung off the camera, not the aircraft. The plane's transform carries
        // PlaneController's modelYawOffset so its forward axis points backwards
        // down the tunnel, whereas the camera is always already looking the way
        // the player is going.
        Camera camera = Camera.main;

        if (camera == null || camera.transform.Find(HeadlightName) != null)
            return;

        GameObject holder = new GameObject(HeadlightName);
        holder.transform.SetParent(camera.transform, false);
        holder.transform.localRotation = Quaternion.identity;

        Light headlight = holder.AddComponent<Light>();
        headlight.type = LightType.Spot;
        headlight.shadows = LightShadows.None;
        headlight.renderMode = LightRenderMode.ForcePixel;
        headlight.spotAngle = headlightAngle;
        headlight.range = headlightRange;
        headlight.intensity = headlightIntensity;
        headlight.color = headlightColor;
    }

    private void ApplyAmbience()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = ambientColor;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogDensity = fogDensity;

        // Several openings are in view at once and in forward rendering every
        // per pixel light is another draw pass over the tunnel. Capping this
        // keeps the nearest ones sharp and demotes the rest to vertex lights,
        // which is the difference between a smooth WebGL build and a slideshow.
        QualitySettings.pixelLightCount = Mathf.Max(1, maxPixelLights);
    }

    private float SegmentZ(int index) => caveMouthZ + index * segmentLength;

    private int LiveSegmentCount()
    {
        return Mathf.CeilToInt((spawnAheadDistance + despawnBehindDistance) / segmentLength);
    }

    private float Hash01(int index, int salt)
    {
        unchecked
        {
            uint h = (uint)(index * 73856093) ^ (uint)(salt * 19349663) ^ (uint)seed;
            h ^= h >> 13;
            h *= 0x85EBCA6B;
            h ^= h >> 16;

            return (h & 0xFFFFFF) / (float)0xFFFFFF;
        }
    }

    private float HashRange(int index, int salt, float min, float max)
    {
        return Mathf.Lerp(min, max, Hash01(index, salt));
    }

#if UNITY_EDITOR
    // Draws the centre line so the path can be tuned without entering play mode.
    private void OnDrawGizmosSelected()
    {
        path.Init(seed);

        Gizmos.color = Color.cyan;

        Vector3 previous = path.Evaluate(0f);

        for (float z = segmentLength; z < 1500f; z += segmentLength)
        {
            Vector3 current = path.Evaluate(z);
            Gizmos.DrawLine(previous, current);
            previous = current;
        }
    }
#endif
}
