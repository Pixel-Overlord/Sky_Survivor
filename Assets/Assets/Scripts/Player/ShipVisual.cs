using UnityEngine;

/// <summary>
/// Moves the ship model to match how it is flying: banks while steering, folds the wings for boost,
/// rolls through a dodge, and drives the flames, glow, camera view and boost meter.
/// </summary>
public class ShipVisual : MonoBehaviour
{
    [SerializeField] private PlaneController plane;
    [SerializeField] private Transform model;
    [SerializeField] private Transform leftWing;
    [SerializeField] private Transform rightWing;
    [Tooltip("Wing colliders. They switch off while the wings are folded, so boosting fits through smaller gaps.")]
    [SerializeField] private Collider[] wingColliders;

    [Header("Flames")]
    [SerializeField] private Transform mainFlame;
    [SerializeField] private Transform[] sideFlames;
    [SerializeField] private Transform leftJet;
    [SerializeField] private Transform rightJet;
    [SerializeField] private Renderer engineGlow;
    [SerializeField] private Transform engineHalo;

    [Header("Fold (matches Ship_concept_v2)")]
    [SerializeField] private float foldBack = 64f;
    [SerializeField] private float foldDown = 32f;
    [SerializeField] private float foldTime = 0.22f;

    [Header("Movement")]
    [SerializeField] private float bankAngle = 32f;
    [SerializeField] private float pitchAngle = 12f;
    [SerializeField] private float leanSpeed = 9f;
    [SerializeField] private float rollTime = 0.42f;

    [Header("Camera and UI")]
    [SerializeField] private Camera view;
    [SerializeField] private float boostViewAngle = 74f;
    [SerializeField] private RectTransform boostFill;

    private static readonly int Intensity = Shader.PropertyToID("_Intensity");

    private MaterialPropertyBlock block;
    private Vector2 lean;
    private float fold;
    private float normalViewAngle;
    private float roll;
    private int rollDirection;
    private float thrust;
    private float jet;
    private int jetSide = 1;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        normalViewAngle = view.fieldOfView;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;

        fold = Mathf.MoveTowards(fold, plane.IsBoosting ? 1f : 0f, dt / foldTime);
        float eased = Mathf.SmoothStep(0f, 1f, fold);
        FoldWing(rightWing, 1f, eased);
        FoldWing(leftWing, -1f, eased);
        foreach (Collider wing in wingColliders)
            wing.enabled = fold < 0.5f;

        UpdateLean(dt);
        UpdateFlames(dt, eased);

        view.fieldOfView = Mathf.Lerp(normalViewAngle, boostViewAngle, eased);
        boostFill.anchorMax = new Vector2(plane.BoostEnergy, 1f);
    }

    private void FoldWing(Transform wing, float side, float amount)
    {
        // Swing back around the ring first, then tilt down against the body.
        wing.localRotation = Quaternion.AngleAxis(-side * foldDown * amount, Vector3.forward)
            * Quaternion.AngleAxis(side * foldBack * amount, Vector3.up);
    }

    private void UpdateLean(float dt)
    {
        lean = Vector2.Lerp(lean, plane.Steering, 1f - Mathf.Exp(-leanSpeed * dt));

        if (plane.DodgeDirection != 0 && roll <= 0f)
        {
            rollDirection = plane.DodgeDirection;
            roll = 1f;
        }
        roll = Mathf.Max(0f, roll - dt / rollTime);

        // One full roll per dodge, slowing towards the end.
        float spin = roll > 0f ? 360f * Mathf.SmoothStep(0f, 1f, 1f - roll) : 0f;
        model.localRotation = Quaternion.Euler(-lean.y * pitchAngle, lean.x * bankAngle * 0.25f, -lean.x * bankAngle - rollDirection * spin);
    }

    private void UpdateFlames(float dt, float boost)
    {
        bool crashed = GameManager.Instance.IsGameOver;
        thrust = Mathf.MoveTowards(thrust, crashed ? 0f : 1f, dt * 4f);
        float flicker = 1f + 0.12f * Mathf.Sin(Time.time * 47f) + 0.08f * Mathf.Sin(Time.time * 81f);

        SetFlame(mainFlame, 0.135f + 0.035f * boost, (0.55f + 1.75f * boost) * flicker * thrust);
        foreach (Transform flame in sideFlames)
            SetFlame(flame, 0.085f, (0.18f + 0.75f * boost) * flicker * thrust);

        if (plane.DodgeDirection != 0)
            jetSide = plane.DodgeDirection;
        jet = Mathf.MoveTowards(jet, plane.DodgeDirection != 0 ? 1f : 0f, dt * 9f);
        // A jet on the left pushes the ship right, and the other way round.
        SetFlame(leftJet, 0.075f, jetSide > 0 ? jet * 1.3f * flicker : 0f);
        SetFlame(rightJet, 0.075f, jetSide < 0 ? jet * 1.3f * flicker : 0f);

        float glow = Mathf.Lerp(0.15f, 1f + boost * 0.9f, thrust);
        engineGlow.GetPropertyBlock(block);
        block.SetFloat(Intensity, glow);
        engineGlow.SetPropertyBlock(block);
        engineHalo.localScale = Vector3.one * (0.9f + 0.9f * boost) * flicker * thrust;
    }

    private static void SetFlame(Transform flame, float width, float length)
    {
        bool visible = length > 0.02f;
        if (flame.gameObject.activeSelf != visible)
            flame.gameObject.SetActive(visible);
        if (visible)
            flame.localScale = new Vector3(width, width, length);
    }
}
