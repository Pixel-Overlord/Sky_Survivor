using UnityEngine;

/*
 * Flight model for the plane.
 *
 * The old version wrote the raw input straight into rb.velocity, which had two
 * problems in the cave. Steering authority was 10 against a forward speed of 20,
 * so the plane could only cover half a unit sideways per unit travelled - barely
 * more than the tunnel itself drifts, which is why it felt like it could not
 * keep up. And because the velocity snapped to the input, the plane slid around
 * flat like a cursor instead of flying.
 *
 * Now the input drives a *target* velocity that the plane eases towards, and the
 * attitude is derived from the velocity it actually has: bank into the turn,
 * pitch into the climb, a little yaw to follow through.
 *
 * On top of that the plane carries the tunnel's own sideways drift, so a centred
 * stick holds station in the *cave* rather than in the world. Without it the
 * whole steering budget went on cancelling the bend and the plane read as flying
 * straight while the cave went somewhere else.
 *
 * Rotation is visual only. The Rigidbody keeps FreezeRotation so physics never
 * spins the plane; the transform is turned directly, and the collider banks with
 * it, which is what a real aircraft's silhouette does anyway.
 */
[RequireComponent(typeof(Rigidbody))]
public class PlaneController : MonoBehaviour
{
    [Header("Speed")]
    [SerializeField] private float forwardSpeed = 22f;
    [Tooltip("Sideways units per second at full stick. Keep this comfortably above forwardSpeed * the path's MaxSlopeX.")]
    [SerializeField] private float strafeSpeed = 26f;
    [SerializeField] private float climbSpeed = 20f;
    [Tooltip("How sharply the plane reaches the speed the stick is asking for. Higher is twitchier.")]
    [SerializeField] private float responsiveness = 7f;

    [Header("Attitude")]
    [SerializeField] private float maxBankAngle = 45f;
    [SerializeField] private float maxPitchAngle = 22f;
    [SerializeField] private float yawIntoTurn = 10f;
    [SerializeField] private float attitudeSmoothing = 8f;
    [Tooltip("Yaw baked into the model so it faces the way it flies. This mesh is authored backwards, hence 180.")]
    [SerializeField] private float modelYawOffset = 180f;

    [Header("Path following")]
    [Tooltip("The cave whose centre line the plane rides. Found in the scene if left empty.")]
    [SerializeField] private CaveGenerator cave;
    [Tooltip("1 tracks the tunnel's bend exactly, 0 flies straight down world +Z.")]
    [SerializeField, Range(0f, 1f)] private float pathFollow = 1f;
    [Tooltip("How close to the rock counts as hitting it. Roughly the half span of the aircraft.")]
    [SerializeField] private float hullRadius = 1.5f;

    private Rigidbody rb;

    private Vector2 stick;
    private Vector3 steerVelocity;

    public Rigidbody planeGetter => rb;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();

        if (cave == null)
            cave = FindObjectOfType<CaveGenerator>();

        // The flight model owns the motion completely - nothing here wants
        // gravity, physics driven rotation, or a frame of interpolation lag.
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
    }

    private void Update()
    {
        if (GameManager.Instance.IsGameOver)
            return;

        // Raw input, because the easing below is doing the smoothing and the two
        // filters stacked on top of each other is what made the controls mushy.
        stick = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));

        if (stick.sqrMagnitude > 1f)
            stick.Normalize();

        UpdateAttitude();
    }

    private void FixedUpdate()
    {
        if (GameManager.Instance.IsGameOver)
            return;

        Move();

        // The tunnel wall has no collider - it is a streamed mesh and cooking one
        // twice a second is the sort of thing that hitches a WebGL build. Instead
        // the generator is asked directly, against the same profile the visible
        // rock was built from, so this agrees with what the player can see and
        // cannot be flown through at speed.
        if (cave != null && cave.IsOutsideTunnel(rb.position, hullRadius))
            GameManager.Instance.GameOver();
    }

    private void Move()
    {
        Vector3 target = new Vector3(stick.x * strafeSpeed, stick.y * climbSpeed, 0f);

        // Frame rate independent ease towards the requested velocity.
        steerVelocity = Vector3.Lerp(
            steerVelocity,
            target,
            1f - Mathf.Exp(-responsiveness * Time.fixedDeltaTime));

        // The drift is added outside the ease on purpose: the easing is there to
        // smooth the player's intent, not to lag behind the geometry.
        Vector3 drift = PathDrift();

        rb.velocity = new Vector3(
            steerVelocity.x + drift.x,
            steerVelocity.y + drift.y,
            forwardSpeed);
    }

    /*
     * The tunnel bends by Derivative(z) lateral units per unit of forward travel,
     * so covering forwardSpeed every second means the centre line slides sideways
     * by this much every second. Matching it exactly means the stick commands an
     * offset from the centre line instead of a position in the world - let go and
     * the plane keeps whatever offset it had, it does not snap back.
     */
    private Vector3 PathDrift()
    {
        if (cave == null || pathFollow <= 0f)
            return Vector3.zero;

        Vector3 slope = cave.Path.Derivative(rb.position.z);

        return new Vector3(slope.x, slope.y, 0f) * (forwardSpeed * pathFollow);
    }

    /*
     * Attitude follows the velocity rather than the stick, so the plane rolls
     * out of a turn as it settles instead of snapping upright the instant the
     * key is released.
     *
     * Bank and pitch are measured in the tunnel's frame, the same frame the
     * camera sits in, so the plane does not look tilted against the walls when
     * the cave itself is turning. The stick still owns the attitude - the cave
     * bending underneath the plane must not read as the player banking.
     *
     * The model offset is applied last, in the plane's own space, so the bank
     * and pitch signs stay correct no matter which way the mesh was authored.
     */
    private void UpdateAttitude()
    {
        float rollRatio = strafeSpeed > 0f ? steerVelocity.x / strafeSpeed : 0f;
        float pitchRatio = climbSpeed > 0f ? steerVelocity.y / climbSpeed : 0f;

        Quaternion attitude = Quaternion.Euler(
            -pitchRatio * maxPitchAngle,
            rollRatio * yawIntoTurn,
            -rollRatio * maxBankAngle);

        Quaternion frame = cave != null
            ? cave.Path.Rotation(transform.position.z)
            : Quaternion.identity;

        Quaternion desired = frame * attitude * Quaternion.Euler(0f, modelYawOffset, 0f);

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            desired,
            1f - Mathf.Exp(-attitudeSmoothing * Time.deltaTime));
    }

    /*
     * Anything tagged Obstacle ends the run - the cave walls, the lane dividers,
     * the pillars and the rock face around the entrance all carry that tag.
     */
    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Obstacle"))
            GameManager.Instance.GameOver();
    }
}
