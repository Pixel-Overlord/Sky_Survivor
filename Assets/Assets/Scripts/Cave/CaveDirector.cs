using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds caves from random tunnel pieces, fills them with obstacles and crystals, and blends lighting and
/// steering while the plane is inside. A chapter ends at a beacon, endless never ends, and WithCity
/// alternates cave runs with stretches of city.
/// </summary>
public class CaveDirector : MonoBehaviour
{
    public enum CaveMode { Chapter, Endless, WithCity }

    private const int GlowCount = 12;

    public static CaveDirector Instance { get; private set; }

    [Header("Scene")]
    [SerializeField] private PlaneController plane;
    [SerializeField] private BuildingSpawner city;
    [SerializeField] private Light sun;
    [SerializeField] private Text message;
    [SerializeField] private Material rockMaterial;
    [SerializeField] private Material obstacleMaterial;
    [SerializeField] private Material crystalMaterial;

    [Header("Pieces")]
    [SerializeField] private CavePiece entrance;
    [SerializeField] private CavePiece exit;
    [SerializeField] private CavePiece[] tunnels;
    [SerializeField] private GameObject[] stalactites;
    [SerializeField] private GameObject[] stalagmites;
    [SerializeField] private GameObject[] pillars;
    [SerializeField] private GameObject[] boulders;
    [SerializeField] private GameObject[] crystals;
    [Tooltip("Widens and raises tunnel pieces without changing their length or obstacle sizes.")]
    [SerializeField, Range(1f, 2f)] private float caveWidth = 1.4f;

    [Header("Endless")]
    [Tooltip("Chance of a glowing plant at each spot once the run is deep, so light gets harder to find.")]
    [SerializeField, Range(0f, 1f)] private float deepLightChance = 0.5f;
    [Tooltip("Tunnels until lights are that rare.")]
    [SerializeField] private int deepTunnels = 80;

    [Header("Pacing")]
    [Tooltip("Chapter: ends at the beacon. Endless: never ends. WithCity: alternates with the city, which must then be enabled.")]
    [SerializeField] private CaveMode mode = CaveMode.Chapter;
    [Tooltip("The chapter to start with. Its look, length and goal come from the chapter asset.")]
    [SerializeField] private ChapterData firstChapter;
    [Tooltip("Chapter and Endless: how far ahead of the plane the tunnel is built. Keep it beyond the theme's fog.")]
    [SerializeField] private float tunnelAhead = 900f;
    [SerializeField] private float firstCaveDistance = 270f;
    [SerializeField] private float cityLength = 2600f;
    [SerializeField] private float buildDistance = 2150f;
    [SerializeField] private float clearApproach = 350f;
    [SerializeField] private int firstCaveTunnels = 10;
    [SerializeField] private int maxTunnels = 18;
    [SerializeField, Range(0.2f, 1f)] private float caveSteering = 0.5f;
    [SerializeField] private int caveScoreMultiplier = 1;

    private readonly Dictionary<GameObject, Stack<GameObject>> pool = new();
    private readonly List<KeyValuePair<GameObject, GameObject>> active = new();
    private readonly List<Vector4> glows = new();
    private readonly Vector4[] nearestGlows = new Vector4[GlowCount];

    private float startZ;
    private float endZ;
    private int tunnelCount;
    private int cavesBuilt;
    private bool built;
    private CaveTheme theme;
    private Vector3 mouth;
    private float nameUntilZ;
    private CavePiece[] tunnelChoices;
    private readonly Dictionary<Material, Material> ownMaterials = new();
    private Transform farCap;

    // Clear tunnels around the beacon, so the ending plays without obstacles.
    private const int FinaleTunnels = 3;

    /// <summary>The tunnel is built ahead of the plane bit by bit, instead of all at once.</summary>
    private bool Streaming => mode != CaveMode.WithCity;

    /// <summary>The chapter being played. It also gives the look of the endless and city caves.</summary>
    public ChapterData Chapter { get; private set; }
    public ChapterData FirstChapter => firstChapter;
    public CaveTheme Theme => theme;
    public float CaveWidth => caveWidth;

    /// <summary>The co-pilot's beacon, once the end of the chapter has been built.</summary>
    public Transform Beacon { get; private set; }

    /// <summary>How far through the chapter the plane is, from 0 at the cave mouth to 1 at the beacon.</summary>
    public float Progress => mode == CaveMode.Chapter ? Mathf.InverseLerp(startZ, BeaconZ, PlaneZ) : 0f;
    public float DistanceToBeacon => BeaconZ - PlaneZ;
    public bool IsChapter => mode == CaveMode.Chapter;
    public bool IsEndless => mode == CaveMode.Endless;

    private float BeaconZ => startZ + entrance.length + (Chapter.tunnels + FinaleTunnels - 1) * tunnels[0].length;
    private float sunIntensity;
    private float skyIntensity;

    /// <summary>True from the cave mouth to the exit.</summary>
    public bool InCave { get; private set; }
    public int ScoreMultiplier => InCave ? caveScoreMultiplier : 1;

    private bool StartInside => Streaming && Chapter.startInside;
    private float PlaneZ => plane.transform.position.z;

    private void Awake()
    {
        Instance = this;
        sunIntensity = sun.intensity;
        skyIntensity = RenderSettings.ambientIntensity;
        tunnelCount = firstCaveTunnels;
        if (ChapterData.Current == null)
            ChapterData.Current = firstChapter.FurthestUnlocked();
        Chapter = ChapterData.Current;
        theme = Chapter.theme;
        if (Chapter.endless)
            mode = CaveMode.Endless;
        tunnelChoices = theme.extraTunnels.Length == 0 ? tunnels : tunnels.Concat(theme.extraTunnels).ToArray();

        rockMaterial = Copy(rockMaterial);
        obstacleMaterial = Copy(obstacleMaterial);
        crystalMaterial = Copy(crystalMaterial);
        ApplyTheme();

        // Starting inside, the cave mouth is already behind the ship.
        PlanCave(StartInside ? PlaneZ - entrance.length - 40f : PlaneZ + firstCaveDistance);
        nameUntilZ = Mathf.Max(startZ, PlaneZ) + 260f;
    }

    private void OnDestroy()
    {
        RenderSettings.ambientIntensity = skyIntensity;
        foreach (Material copy in ownMaterials.Values)
            Destroy(copy);
    }

    // Each cave colours its own copies, so the material files never change while playing in the Editor.
    private Material Copy(Material original)
    {
        Material copy = new Material(original);
        ownMaterials[original] = copy;
        return copy;
    }

    private GameObject Create(GameObject prefab)
    {
        GameObject item = Instantiate(prefab, transform);
        foreach (Renderer look in item.GetComponentsInChildren<Renderer>(true))
            look.sharedMaterials = System.Array.ConvertAll(look.sharedMaterials,
                m => m != null && ownMaterials.TryGetValue(m, out Material copy) ? copy : m);
        return item;
    }

    private void PlanCave(float z)
    {
        startZ = z;
        endZ = Streaming ? 1000000f : startZ + entrance.length + tunnelCount * tunnels[0].length + exit.length;
        built = false;
        if (!Streaming)
            city.SetGap(startZ - clearApproach, endZ + 120f);
        Shader.SetGlobalVector("_CaveBounds", new Vector4(startZ, endZ, theme.fogDistance, 1350f));
    }

    private void ApplyTheme()
    {
        rockMaterial.color = theme.rock;
        obstacleMaterial.color = theme.obstacle;
        crystalMaterial.color = theme.crystal;
        crystalMaterial.SetColor("_Emission", theme.crystal);
        Shader.SetGlobalColor("_CaveGlowColor", theme.glow);
        Shader.SetGlobalColor("_CaveAmbient", theme.ambient);
        Shader.SetGlobalColor("_CaveFogColor", theme.fog);
        Shader.SetGlobalFloat("_CaveShipLight", theme.shipLight);
        Shader.SetGlobalColor("_CaveExitColor", theme.exitLight);
        Shader.SetGlobalColor("_CaveHazeColor", new Color(0.4f, 0.52f, 0.66f));
    }

    private void Update()
    {
        float z = PlaneZ;

        if (!built && z > startZ - buildDistance)
        {
            built = true;
            StartCoroutine(BuildCave());
        }

        InCave = z > startZ && z < endZ;
        UpdateAtmosphere(z);
        UpdateMessage(z);

        if (Streaming)
        {
            ReleaseBehind(z - 40f);
            return;
        }

        // Wait until the exit is behind the camera before recycling.
        if (built && z > endZ + 40f)
        {
            ReleaseAll();
            cavesBuilt++;
            tunnelCount = Mathf.Min(tunnelCount + 2, maxTunnels);
            PlanCave(endZ + cityLength);
        }
    }

    private void UpdateAtmosphere(float z)
    {
        float inside = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(startZ, startZ + entrance.length, z))
            * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(endZ - exit.length, endZ, z)));

        plane.SteerScale = Mathf.Lerp(1f, caveSteering, inside);
        sun.intensity = Mathf.Lerp(sunIntensity, sunIntensity * 0.45f, inside);
        RenderSettings.ambientIntensity = Mathf.Lerp(skyIntensity, skyIntensity * 0.5f, inside);

        Vector3 p = plane.transform.position;
        Shader.SetGlobalVector("_CaveHeadlight", new Vector4(p.x, p.y, p.z + 8f, theme.headlightRange));

        // Glows are stored in order of distance, so the next ones ahead are simply the first not yet passed.
        int first = 0;
        while (first < glows.Count && glows[first].z < z - 35f) first++;
        for (int i = 0; i < GlowCount; i++)
            nearestGlows[i] = first + i < glows.Count ? glows[first + i] : Vector4.zero;
        Shader.SetGlobalVectorArray("_CaveGlows", nearestGlows);
    }

    private void UpdateMessage(float z)
    {
        string text = "";

        if (GameManager.Instance.HasStarted && !GameManager.Instance.IsGameOver && built)
        {
            float ahead = startZ - z;
            if (ahead > 0f && ahead < 1100f)
            {
                float side = mouth.x - plane.transform.position.x;
                text = Mathf.Abs(side) < 60f ? "CAVE AHEAD" : side < 0f ? "<<  CAVE" : "CAVE  >>";
            }
            else if (InCave && z < nameUntilZ)
            {
                string place = IsEndless ? "FLY CLOSE TO KEEP YOUR LIGHT" : theme.displayName;
                text = caveScoreMultiplier > 1 ? place + "  x" + caveScoreMultiplier : place;
            }
        }

        if (message.text != text)
            message.text = text;
    }

    private IEnumerator BuildCave()
    {
        // Line the mouth up with the plane so the player always has time to reach it.
        Vector3 at = new Vector3(Mathf.Clamp(plane.transform.position.x, -300f, 300f), StartInside ? plane.transform.position.y : 12f, startZ);
        mouth = at;

        CavePiece piece = PlacePiece(entrance, ref at);
        for (int i = 0; i < 3; i++)
        {
            AddCrystal(piece, 0.12f + i * 0.3f, 200f, 2.2f);
            AddCrystal(piece, 0.12f + i * 0.3f, 340f, 2.2f);
        }
        if (!StartInside)
            yield return null;

        CavePiece previous = null;
        int count = mode == CaveMode.Endless ? int.MaxValue : mode == CaveMode.Chapter ? Chapter.tunnels : tunnelCount;
        for (int i = 0; i < count; i++)
        {
            while (Streaming && at.z > PlaneZ + tunnelAhead)
                yield return null;

            CavePiece prefab = PickTunnel(at, previous, i == 0);
            previous = prefab;
            piece = PlacePiece(prefab, ref at);
            // The first and last tunnels stay clear so entering and leaving feel fair.
            Decorate(piece, i > (StartInside ? 1 : 0) && i < count - 1, ObstacleChance(i, count),
                IsEndless ? Mathf.Lerp(1f, deepLightChance, i / (float)deepTunnels) : 1f);
            if (Streaming)
                MoveFarCap(at);
            // Inside, the tunnel around the ship must be complete before the first picture is drawn.
            if (!StartInside || at.z > PlaneZ + 450f)
                yield return null;
        }

        if (mode == CaveMode.Chapter)
        {
            BuildFinale(ref at);
            yield break;
        }

        piece = PlacePiece(exit, ref at);
        AddCrystal(piece, 0.3f, 205f, 1.3f);
        AddCrystal(piece, 0.45f, 335f, 1.3f);
    }

    private float ObstacleChance(int tunnel, int count)
    {
        switch (mode)
        {
            case CaveMode.Chapter: return Mathf.Lerp(0.4f, 1f, tunnel / (count - 1f));
            case CaveMode.Endless: return Mathf.Lerp(0.45f, 1f, tunnel / 45f);
            default: return 0.65f + cavesBuilt * 0.1f;
        }
    }

    /// <summary>Ends the chapter with empty, darkening tunnels and the beacon floating in the middle of them.</summary>
    private void BuildFinale(ref Vector3 at)
    {
        for (int i = 0; i < FinaleTunnels + 2; i++)
        {
            CavePiece piece = PlacePiece(tunnels[0], ref at);
            // Fewer crystals each time: the next cave is the dark one.
            if (i < 2)
            {
                AddCrystal(piece, 0.3f, 205f, 1.2f - i * 0.4f);
                AddCrystal(piece, 0.5f, 335f, 1.2f - i * 0.4f);
            }
            if (i == FinaleTunnels - 1)
            {
                Beacon = Create(Chapter.goal).transform;
                Beacon.position = piece.CenterAt(0f);
            }
        }
        MoveFarCap(at);
    }

    private CavePiece PickTunnel(Vector3 at, CavePiece previous, bool first)
    {
        if (first)
            return tunnels[0];

        for (int tries = 0; tries < 20; tries++)
        {
            CavePiece p = tunnelChoices[Random.Range(0, tunnelChoices.Length)];
            Vector2 end = (Vector2)at + p.endOffset * caveWidth;
            // Stay above the ground (y -50) and inside the city walls.
            if (p != previous && end.y > -10f && end.y < 60f && Mathf.Abs(end.x) < 420f)
                return p;
        }
        return tunnels[0];
    }

    private CavePiece PlacePiece(CavePiece prefab, ref Vector3 at)
    {
        CavePiece piece = Take(prefab.gameObject, at, Quaternion.identity, 1f).GetComponent<CavePiece>();
        piece.Widen(caveWidth);
        at += new Vector3(piece.EndPoint.x, piece.EndPoint.y, piece.length);
        // Obstacles are placed by raycasting this wall, so its collider must move now.
        Physics.SyncTransforms();
        return piece;
    }

    private void Decorate(CavePiece piece, bool obstacles, float chance, float lightChance)
    {
        float[] rows = { 0.22f, 0.52f, 0.82f };

        foreach (float row in rows)
        {
            float t = row + Random.Range(-0.04f, 0.04f);
            // Crystals go on both side walls just ahead of each row, so they light it up and mark the edges.
            // Plants keep to the lower walls.
            float highest = theme.lightsGrowUp ? -20f : 30f;
            bool leftOnly = theme.lightOneSide && Random.value < 0.5f;
            bool rightOnly = theme.lightOneSide && !leftOnly;
            bool lit = Random.value < lightChance;
            if (lit && !rightOnly)
                AddCrystal(piece, t - 0.08f, 180f - Random.Range(-55f, highest), Random.Range(0.8f, 1.8f));
            if (lit && !leftOnly)
                AddCrystal(piece, t - 0.08f, Random.Range(-55f, highest), Random.Range(0.8f, 1.8f));

            if (obstacles && piece.allowObstacles && Random.value < chance)
                AddObstacleRow(piece, t);
        }
    }

    private void AddObstacleRow(CavePiece piece, float t)
    {
        float side = Random.value < 0.5f ? -1f : 1f;

        switch (Random.Range(0, theme.floaters.Length > 0 ? 6 : 5))
        {
            case 0:
                AddSpike(stalactites, piece, t, 90f + side * Random.Range(0f, 40f), Vector3.down);
                break;
            case 1:
                AddSpike(stalagmites, piece, t, 270f + side * Random.Range(0f, 40f), Vector3.up);
                break;
            case 2:
                AddSpike(stalactites, piece, t, 90f + side * 35f, Vector3.down);
                AddSpike(stalagmites, piece, t + 0.05f, 270f + side * 35f, Vector3.up);
                break;
            case 3:
                Vector3 c = piece.CenterAt(t) + Vector3.right * side * Random.Range(4f, 13f) * caveWidth;
                GameObject pillar = Take(Pick(pillars), c, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), 1f);
                pillar.transform.localScale = new Vector3(1f, caveWidth, 1f);
                break;
            case 5:
                AddFloater(piece, t, side);
                break;
            default:
                AddSpike(stalactites, piece, t, 60f, Vector3.down);
                AddSpike(stalactites, piece, t, 120f, Vector3.down);
                AddSpike(boulders, piece, t, 270f + side * 20f, Vector3.up);
                break;
        }
    }

    private void AddSpike(GameObject[] set, CavePiece piece, float t, float angle, Vector3 vertical)
    {
        if (!piece.FindWall(Mathf.Clamp01(t), angle, out RaycastHit hit))
            return;

        Vector3 direction = Vector3.Slerp(hit.normal, vertical, 0.75f);
        Quaternion rotation = Quaternion.FromToRotation(Vector3.up, direction) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        GameObject spike = Take(Pick(set), hit.point, rotation, Random.Range(0.9f, 1.15f));

        // Spikes are reused, so one that fell last time must be switched off again.
        if (spike.TryGetComponent(out FallingSpike falling))
            falling.enabled = false;
        if (set == stalactites && Random.value < theme.fallingChance)
            MakeFalling(spike, falling, piece, hit.point);
    }

    private void MakeFalling(GameObject spike, FallingSpike falling, CavePiece piece, Vector3 top)
    {
        if (!piece.FindFloor(top, out RaycastHit floor))
            return;

        if (falling == null)
            falling = spike.AddComponent<FallingSpike>();
        // About a third of the spike sinks into the floor. The distance gives it time to land before the ship arrives.
        float length = spike.GetComponent<MeshFilter>().sharedMesh.bounds.max.y * spike.transform.localScale.y;
        float notice = Mathf.Max(210f, plane.TopSpeed * 1.7f) * Mathf.Sqrt(caveWidth);
        falling.Arm(plane.transform, notice, floor.point.y + length * 0.65f);
    }

    private void AddFloater(CavePiece piece, float t, float side)
    {
        Vector3 c = piece.CenterAt(t) + new Vector3(side * Random.Range(5f, 12f), Random.Range(-7f, 4f), 0f) * caveWidth;
        Take(Pick(theme.floaters), c, Quaternion.Euler(0f, Random.Range(-15f, 15f), 0f), 1f);
        glows.Add(new Vector4(c.x, c.y + 4f, c.z, 45f * theme.glowSize));
    }

    private void AddCrystal(CavePiece piece, float t, float angle, float scale)
    {
        if (!piece.FindWall(Mathf.Clamp01(t), angle, out RaycastHit hit))
            return;

        Vector3 direction = theme.lightsGrowUp ? Vector3.Slerp(hit.normal, Vector3.up, 0.75f) : hit.normal;
        Take(Pick(theme.lights.Length > 0 ? theme.lights : crystals), hit.point, Quaternion.FromToRotation(Vector3.up, direction), scale);
        Vector3 g = hit.point + direction * 5f * scale;
        glows.Add(new Vector4(g.x, g.y, g.z, 42f * theme.glowSize * Mathf.Sqrt(scale)));
    }

    /// <summary>Counts the glowing things the ship has just flown past, closer than reach.</summary>
    public int GlowsPassed(float fromZ, Vector3 ship, float reach)
    {
        int count = 0;
        foreach (Vector4 glow in glows)
            if (glow.z > fromZ && glow.z <= ship.z && ((Vector2)glow - (Vector2)ship).sqrMagnitude < reach * reach)
                count++;
        return count;
    }

    private static GameObject Pick(GameObject[] set) => set[Random.Range(0, set.Length)];

    private GameObject Take(GameObject prefab, Vector3 position, Quaternion rotation, float scale)
    {
        GameObject item;
        if (pool.TryGetValue(prefab, out Stack<GameObject> free) && free.Count > 0)
            item = free.Pop();
        else
            item = Create(prefab);

        item.transform.SetPositionAndRotation(position, rotation);
        item.transform.localScale = Vector3.one * scale;
        item.SetActive(true);
        active.Add(new KeyValuePair<GameObject, GameObject>(prefab, item));
        return item;
    }

    /// <summary>Closes the unfinished end of the tunnel, deep in the fog, so the sky never shows through.</summary>
    private void MoveFarCap(Vector3 end)
    {
        if (farCap == null)
        {
            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(cap.GetComponent<Collider>());
            cap.GetComponent<Renderer>().sharedMaterial = rockMaterial;
            farCap = cap.transform;
            farCap.SetParent(transform);
            farCap.localScale = Vector3.one * (80f * caveWidth);
        }
        farCap.position = end;
    }

    private void ReleaseBehind(float z)
    {
        for (int i = active.Count - 1; i >= 0; i--)
        {
            GameObject item = active[i].Value;
            float end = item.transform.position.z;
            if (item.TryGetComponent(out CavePiece piece))
                end += piece.length;

            if (end < z)
            {
                Release(active[i]);
                active.RemoveAt(i);
            }
        }
        glows.RemoveAll(g => g.z < z);
    }

    private void ReleaseAll()
    {
        foreach (KeyValuePair<GameObject, GameObject> entry in active)
            Release(entry);
        active.Clear();
        glows.Clear();
    }

    private void Release(KeyValuePair<GameObject, GameObject> entry)
    {
        entry.Value.SetActive(false);
        if (!pool.TryGetValue(entry.Key, out Stack<GameObject> free))
            pool[entry.Key] = free = new Stack<GameObject>();
        free.Push(entry.Value);
    }
}
