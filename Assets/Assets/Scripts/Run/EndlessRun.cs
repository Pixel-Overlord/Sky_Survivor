using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Rules of the endless dark run: it gets faster and darker with distance, and flying close to danger
/// refills the lamp and builds a combo. Switches itself off in the story chapters.
/// </summary>
public class EndlessRun : MonoBehaviour
{
    private const string BestKey = "EndlessBest";

    [SerializeField] private PlaneController plane;
    [SerializeField] private ShipLamp lamp;
    [SerializeField] private ScoreController score;

    [Header("Difficulty, from the start to full depth")]
    [Tooltip("Metres until the run is at its hardest.")]
    [SerializeField] private float fullDepth = 14000f;
    [SerializeField] private float topSpeed = 1.5f;
    [Tooltip("Steering grows less than speed, so the deep cave stays the harder one.")]
    [SerializeField] private float topSteering = 1.25f;
    [Tooltip("How many times faster than in the story the lamp fades, at the start and at full depth.")]
    [SerializeField] private float startDrain = 1f;
    [SerializeField] private float topDrain = 1.8f;
    [Tooltip("What is left of the beam when the lamp is empty.")]
    [SerializeField, Range(0f, 1f)] private float emptyBeam = 0.12f;

    [Tooltip("How close to pass a mushroom. Smaller than in the story, so light always costs some risk.")]
    [SerializeField] private float mushroomReach = 15f;

    [Header("Near misses")]
    [Tooltip("Closest distance to rock, from the middle of the ship, that counts.")]
    [SerializeField] private float nearDistance = 4.5f;
    [SerializeField] private int nearPoints = 50;
    [SerializeField, Range(0f, 1f)] private float nearCharge = 0.15f;
    [SerializeField] private float comboTime = 3f;
    [SerializeField] private int highestCombo = 9;

    [Header("Screen")]
    [SerializeField] private Text distanceText;
    [SerializeField] private Text comboText;

    private readonly Collider[] touched = new Collider[24];
    private readonly HashSet<Collider> close = new();
    private readonly List<Collider> passed = new();
    private float startZ;
    private float comboLeft;
    private float punch;
    private int lastCharges;
    private int shownDistance = -1;

    public static int Best => PlayerPrefs.GetInt(BestKey, 0);

    public int Distance { get; private set; }
    public int NearMisses { get; private set; }
    public int BestCombo { get; private set; } = 1;

    /// <summary>What the next bonus is multiplied by.</summary>
    public int Combo { get; private set; } = 1;

    /// <summary>0 at the start of the run, 1 at full depth.</summary>
    public float Depth { get; private set; }

    /// <summary>Raised for each near miss, with the combo it was worth.</summary>
    public event Action<int> NearMissed;

    private void Start()
    {
        bool used = CaveDirector.Instance.IsEndless;
        distanceText.gameObject.SetActive(used);
        comboText.gameObject.SetActive(used);
        enabled = used;
        comboText.text = "";
        startZ = plane.transform.position.z;
        lamp.EmptyBeam = used ? emptyBeam : null;
        lamp.CloseReach = used ? mushroomReach : null;
    }

    private void Update()
    {
        if (GameManager.Instance.IsGameOver)
        {
            comboText.text = "";
            return;
        }

        float metres = Mathf.Max(0f, plane.transform.position.z - startZ);
        Distance = (int)metres;
        if (Distance != shownDistance)
        {
            shownDistance = Distance;
            distanceText.text = Distance + " M";
        }

        Depth = Mathf.Clamp01(metres / fullDepth);
        plane.SpeedScale = Mathf.Lerp(1f, topSpeed, Depth);
        plane.RunSteering = Mathf.Lerp(1f, topSteering, Depth);
        lamp.Drain = Mathf.Lerp(startDrain, topDrain, Depth);

        // Mushrooms keep a combo going too. The lamp has already paid their basic points.
        for (; lastCharges < lamp.Charges; lastCharges++)
        {
            score.AddPoints(lamp.Points * (Combo - 1));
            Celebrate("LAMP CHARGED", lamp.Points * Combo);
        }

        comboLeft -= Time.deltaTime;
        if (comboLeft <= 0f)
            Combo = 1;
        ShowCombo();
    }

    private void FixedUpdate()
    {
        if (!GameManager.Instance.HasStarted || GameManager.Instance.IsGameOver)
            return;

        int count = Physics.OverlapSphereNonAlloc(plane.transform.position, nearDistance, touched);

        // Paid only once the rock is behind, so a crash never counts.
        passed.Clear();
        foreach (Collider rock in close)
            if (Array.IndexOf(touched, rock, 0, count) < 0)
                passed.Add(rock);
        foreach (Collider rock in passed)
        {
            close.Remove(rock);
            NearMiss();
        }

        for (int i = 0; i < count; i++)
            if (touched[i].CompareTag("Obstacle") && !touched[i].TryGetComponent(out CavePiece _))
                close.Add(touched[i]);
    }

    private void NearMiss()
    {
        NearMisses++;
        // Boosting past is braver, so it pays double like everything else.
        int points = nearPoints * Combo * (plane.IsBoosting ? 2 : 1);
        score.AddPoints(points);
        lamp.AddCharge(nearCharge);
        NearMissed?.Invoke(Combo);
        Celebrate("NEAR MISS", points);
    }

    private void Celebrate(string what, int points)
    {
        comboText.text = what + "  +" + points + (Combo > 1 ? "\nCOMBO  x" + Combo : "");
        BestCombo = Mathf.Max(BestCombo, Combo);
        Combo = Mathf.Min(Combo + 1, highestCombo);
        comboLeft = comboTime;
        punch = 1f;
    }

    private void ShowCombo()
    {
        punch = Mathf.MoveTowards(punch, 0f, Time.deltaTime * 5f);
        comboText.rectTransform.localScale = Vector3.one * (1f + 0.35f * punch);
        Color color = comboText.color;
        color.a = Mathf.Clamp01(comboLeft / comboTime * 1.6f);
        comboText.color = color;
    }

    /// <summary>Saves the score if it is the best so far, and says whether it was.</summary>
    public bool SaveBest()
    {
        if (score.Score <= Best)
            return false;
        PlayerPrefs.SetInt(BestKey, score.Score);
        PlayerPrefs.Save();
        return true;
    }
}
