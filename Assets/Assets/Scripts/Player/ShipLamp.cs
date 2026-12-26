using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The ship's lamp for dark caves. It slowly fades, and flying close to glowing mushrooms charges it again.
/// In the story it never goes out completely; the endless run sets a much weaker EmptyBeam. Caves without a beam in their theme do not use it.
/// </summary>
public class ShipLamp : MonoBehaviour
{
    [SerializeField] private PlaneController plane;
    [SerializeField] private ScoreController score;
    [SerializeField] private AudioSource speaker;

    [Header("Charge")]
    [Tooltip("Seconds until a full lamp has faded to its weakest.")]
    [SerializeField] private float fadeTime = 12f;
    [Tooltip("How much one group of mushrooms gives back, where 1 is a full lamp.")]
    [SerializeField, Range(0f, 1f)] private float chargePerGlow = 0.3f;
    [Tooltip("How close the ship must pass.")]
    [SerializeField] private float reach = 14f;
    [SerializeField] private int points = 50;

    [Header("Beam")]
    [Tooltip("Range of the weakest lamp, as a part of the full range.")]
    [SerializeField, Range(0f, 1f)] private float weakest = 0.45f;
    [Tooltip("How far the beam turns towards where the ship is steering.")]
    [SerializeField] private float turn = 0.2f;
    [Tooltip("Where the light leaves the ship, at its nose.")]
    [SerializeField] private Vector3 nose = new Vector3(0f, 0f, 1.35f);
    [Tooltip("Additive material for the beam you can see in the air.")]
    [SerializeField] private Material beamMaterial;
    [SerializeField, Range(0f, 1f)] private float beamHaze = 0.1f;

    [Header("Meter")]
    [SerializeField] private GameObject meter;
    [SerializeField] private RectTransform fill;
    [SerializeField] private Image fillImage;
    [SerializeField] private Color fullColor = new Color(0.55f, 1f, 0.5f);
    [SerializeField] private Color lowColor = new Color(1f, 0.35f, 0.2f);

    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private AudioClip chime;
    private Renderer beam;
    private MaterialPropertyBlock block;
    private Vector3 lastPosition;
    private Vector2 aim;
    private float brightness = 1f;
    private float flash;

    /// <summary>Lamp charge, 0 to 1.</summary>
    public float Energy { get; private set; } = 1f;

    /// <summary>How many groups of mushrooms have charged the lamp this flight.</summary>
    public int Charges { get; private set; }

    /// <summary>Points for one group of mushrooms.</summary>
    public int Points => points;

    /// <summary>How many times faster than normal the lamp fades.</summary>
    public float Drain { get; set; } = 1f;

    /// <summary>Replaces the weakest beam, as a part of the full range. Null keeps the normal one.</summary>
    public float? EmptyBeam { get; set; }

    /// <summary>Replaces how close the ship must pass a mushroom. Null keeps the normal distance.</summary>
    public float? CloseReach { get; set; }

    /// <summary>Gives back a part of the lamp, without the chime or points of a mushroom.</summary>
    public void AddCharge(float amount)
    {
        Energy = Mathf.Min(1f, Energy + amount);
        flash = Mathf.Max(flash, 0.5f);
    }

    private static CaveTheme Theme => CaveDirector.Instance.Theme;

    private void Start()
    {
        bool used = (CaveDirector.Instance.IsChapter || CaveDirector.Instance.IsEndless) && Theme.beamRange > 0f;
        meter.SetActive(used);
        enabled = used;
        Shader.SetGlobalColor("_CaveBeamColor", Color.black);
        lastPosition = transform.position;
        if (used)
        {
            chime = MakeChime();
            MakeBeam();
        }
    }

    private void OnDestroy()
    {
        Shader.SetGlobalColor("_CaveBeamColor", Color.black);
    }

    private void LateUpdate()
    {
        GameManager game = GameManager.Instance;
        Vector3 position = transform.position;

        if (game.HasStarted && !game.IsGameOver && !game.IsChapterComplete)
        {
            Energy = Mathf.Max(0f, Energy - Time.deltaTime * Drain / fadeTime);
            int passed = CaveDirector.Instance.GlowsPassed(lastPosition.z, position, CloseReach ?? reach * CaveDirector.Instance.CaveWidth);
            for (int i = 0; i < passed; i++)
                Charge();
        }
        lastPosition = position;

        UpdateBeam(position, game.IsGameOver);
        UpdateMeter();
    }

    private void Charge()
    {
        Energy = Mathf.Min(1f, Energy + chargePerGlow);
        Charges++;
        flash = 1f;
        score.AddPoints(points);
        speaker.pitch = Mathf.Lerp(0.9f, 1.25f, Energy);
        speaker.PlayOneShot(chime, 0.4f);
    }

    private void UpdateBeam(Vector3 position, bool crashed)
    {
        flash = Mathf.Max(0f, flash - Time.deltaTime * 2f);
        aim = Vector2.Lerp(aim, plane.Steering * turn, 1f - Mathf.Exp(-6f * Time.deltaTime));

        // A weak lamp stutters now and then, as a warning.
        float stutter = Energy < 0.25f && Mathf.PerlinNoise(Time.time * 9f, 0f) < 0.35f ? 0.55f : 1f;
        brightness = Mathf.MoveTowards(brightness, crashed ? 0f : stutter, Time.deltaTime * 6f);

        float strength = Mathf.Lerp(EmptyBeam ?? weakest, 1f, Energy);
        Vector3 direction = new Vector3(aim.x, aim.y, 1f).normalized;
        Vector3 from = position + nose;
        Shader.SetGlobalVector("_CaveBeamFrom", new Vector4(from.x, from.y, from.z, Theme.beamRange * strength));
        Shader.SetGlobalVector("_CaveBeamDirection", direction);
        Color light = Theme.beam * (brightness * (0.55f + 0.45f * strength + 0.5f * flash));
        Shader.SetGlobalColor("_CaveBeamColor", light);

        beam.transform.localRotation = Quaternion.LookRotation(direction);
        beam.transform.localScale = new Vector3(1f, 1f, strength);
        block.SetColor(ColorId, light * beamHaze);
        beam.SetPropertyBlock(block);
    }

    private void UpdateMeter()
    {
        fill.anchorMax = new Vector2(Energy, 1f);
        Color color = Color.Lerp(lowColor, fullColor, Energy * 2f);
        fillImage.color = Color.Lerp(color, Color.white, flash);
    }

    // The beam seen in the air: an open cone, brightest at the nose and gone at its wide end.
    private void MakeBeam()
    {
        const int sides = 24;
        const int rings = 6;
        const float length = 34f;
        Vector3[] points = new Vector3[(sides + 1) * (rings + 1)];
        Color[] colors = new Color[points.Length];
        int[] triangles = new int[sides * rings * 6];

        for (int r = 0, i = 0; r <= rings; r++)
        {
            float along = Mathf.Pow(r / (float)rings, 1.6f);
            for (int s = 0; s <= sides; s++, i++)
            {
                float angle = 2f * Mathf.PI * s / sides;
                float width = 0.06f + along * length * 0.2f;
                points[i] = new Vector3(Mathf.Cos(angle) * width, Mathf.Sin(angle) * width, along * length);
                colors[i] = new Color(1f, 1f, 1f, (1f - along) * (1f - along));
            }
        }
        for (int r = 0, t = 0; r < rings; r++)
        {
            for (int s = 0; s < sides; s++)
            {
                int a = r * (sides + 1) + s;
                int b = a + sides + 1;
                triangles[t++] = a; triangles[t++] = b; triangles[t++] = a + 1;
                triangles[t++] = a + 1; triangles[t++] = b; triangles[t++] = b + 1;
            }
        }

        Mesh mesh = new Mesh { name = "Lamp Beam", vertices = points, colors = colors, triangles = triangles };
        GameObject item = new GameObject("Lamp Beam", typeof(MeshFilter), typeof(MeshRenderer));
        item.transform.SetParent(transform, false);
        item.transform.localPosition = nose;
        item.GetComponent<MeshFilter>().mesh = mesh;
        beam = item.GetComponent<Renderer>();
        beam.sharedMaterial = beamMaterial;
        block = new MaterialPropertyBlock();
    }

    // Two soft rising notes made in code, so no sound file is needed.
    private static AudioClip MakeChime()
    {
        const int rate = 44100;
        float[] samples = new float[rate * 2 / 5];
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)rate;
            float second = Mathf.Max(0f, t - 0.08f);
            float sound = Mathf.Sin(2f * Mathf.PI * 660f * t) * Mathf.Min(1f, t * 200f) * Mathf.Exp(-t * 14f);
            sound += Mathf.Sin(2f * Mathf.PI * 990f * second) * Mathf.Min(1f, second * 200f) * Mathf.Exp(-second * 12f);
            samples[i] = sound * 0.45f;
        }
        AudioClip clip = AudioClip.Create("Charge", samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
