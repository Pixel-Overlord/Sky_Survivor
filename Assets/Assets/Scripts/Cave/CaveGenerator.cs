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
    [SerializeField] private int openingEverySegments = 4;
    [Range(0f, 1f)]
    [SerializeField] private float openingChance = 0.7f;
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
    [SerializeField] private Color fogColor = new(0.03f, 0.03f, 0.05f);
    [SerializeField] private float fogDensity = 0.012f;

    private readonly List<CaveSegment> activeSegments = new();
    private readonly List<int> activeIndices = new();

    private CaveSegmentPool pool;

    private int nextSegmentIndex;

    public CavePath Path => path;

    private void Awake()
    {
        pool = GetComponent<CaveSegmentPool>();

        path.Init(seed);

        if (applyCaveAmbience)
            ApplyAmbience();
    }

    private void Start()
    {
        if (player == null)
        {
            Debug.LogError("CaveGenerator has no player assigned - the cave cannot stream.", this);
            enabled = false;
            return;
        }

        pool.Initialize(style, LiveSegmentCount() + 4);

        // Segment 0 is the mouth. The cave never extends behind it.
        nextSegmentIndex = 0;

        if (startPlayerAtMouth)
            MovePlayerToMouth();

        while (SegmentZ(nextSegmentIndex) < player.position.z + spawnAheadDistance)
            SpawnSegment();

        if (buildMouthFacade)
            BuildMouthFacade();
    }

    /*
     * Drops the player in the open air in front of the entrance, lined up with
     * the centre of the opening so the run starts by flying into the cave
     * rather than already being inside it.
     */
    private void MovePlayerToMouth()
    {
        Vector3 mouth = path.Evaluate(caveMouthZ);

        player.position = new Vector3(mouth.x, mouth.y, caveMouthZ - approachDistance);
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
        segment.Apply(BuildShape(index, z));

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
     * Decides what a given segment contains. Pure function of the index, so it
     * survives pooling and stays identical between runs with the same seed.
     */
    private CaveSegmentShape BuildShape(int index, float z)
    {
        float progress = Mathf.Clamp01((z - caveMouthZ) / Mathf.Max(1f, difficultyDistance));

        CaveSegmentShape shape = new()
        {
            width = Mathf.Lerp(startWidth, endWidth, progress),
            height = Mathf.Lerp(startHeight, endHeight, progress),
            wallThickness = wallThickness,
            length = segmentLength * segmentOverlap
        };

        // Slow breathing of the cross section so the tunnel never reads as a pipe.
        float breathe = 1f + 0.12f * Mathf.Sin(z * 0.021f);
        shape.width *= breathe;
        shape.height *= breathe;

        bool inJunction = IsInJunction(index, progress, out bool verticalDivider);

        if (inJunction)
        {
            // A junction needs room for two real lanes either side of the wall.
            shape.width += dividerThickness;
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

        // The hole has to leave real ceiling either side of it, however tight
        // the tunnel has become by this point in the run.
        float span = shape.width + wallThickness * 2f;

        shape.hasOpening = true;
        shape.openingWidth = Mathf.Min(
            HashRange(index, 11, openingWidthRange.x, openingWidthRange.y),
            span * 0.55f);
        shape.openingOffset = HashRange(index, 13, -shape.width * 0.25f, shape.width * 0.25f);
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
     * A slab of rock with a tunnel sized hole in it, sitting at the front of
     * segment 0. Built from four cubes framing the opening: without it the cave
     * reads as a pipe hanging in mid air when the player flies up to it.
     *
     * Created once and never recycled, so it costs four renderers for the run.
     */
    private void BuildMouthFacade()
    {
        CaveSegmentShape mouth = BuildShape(0, caveMouthZ);

        GameObject facade = new GameObject("Cave Mouth");
        facade.transform.SetParent(transform, false);
        facade.transform.SetPositionAndRotation(
            path.Evaluate(caveMouthZ - segmentLength * 0.5f),
            path.Rotation(caveMouthZ));

        float halfWidth = mouth.width * 0.5f;
        float halfHeight = mouth.height * 0.5f;
        float thickness = Mathf.Max(2f, wallThickness);
        float outerHeight = mouth.height + facadeExtent * 2f;

        CreateFacadeSlab(facade.transform, "Left",
            new Vector3(facadeExtent, outerHeight, thickness),
            new Vector3(-(halfWidth + facadeExtent * 0.5f), 0f, 0f));

        CreateFacadeSlab(facade.transform, "Right",
            new Vector3(facadeExtent, outerHeight, thickness),
            new Vector3(halfWidth + facadeExtent * 0.5f, 0f, 0f));

        CreateFacadeSlab(facade.transform, "Top",
            new Vector3(mouth.width, facadeExtent, thickness),
            new Vector3(0f, halfHeight + facadeExtent * 0.5f, 0f));

        CreateFacadeSlab(facade.transform, "Bottom",
            new Vector3(mouth.width, facadeExtent, thickness),
            new Vector3(0f, -(halfHeight + facadeExtent * 0.5f), 0f));
    }

    private void CreateFacadeSlab(Transform parent, string slabName, Vector3 scale, Vector3 localPosition)
    {
        GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.name = slabName;
        slab.transform.SetParent(parent, false);
        slab.transform.localScale = scale;
        slab.transform.localPosition = localPosition;

        if (!string.IsNullOrEmpty(style.obstacleTag))
            slab.tag = style.obstacleTag;

        MeshRenderer renderer = slab.GetComponent<MeshRenderer>();

        if (style.rockMaterial != null)
            renderer.sharedMaterial = style.rockMaterial;

        renderer.shadowCastingMode = style.castShadows
            ? UnityEngine.Rendering.ShadowCastingMode.On
            : UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void ApplyAmbience()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = ambientColor;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogDensity = fogDensity;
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
