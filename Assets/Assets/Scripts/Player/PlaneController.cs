using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PlaneController : MonoBehaviour
{
    [SerializeField] private FlightControls controls;

    [Header("Movement")]
    [SerializeField] private float forwardSpeed = 20f;
    [SerializeField] private float movementSpeed = 10f;

    [SerializeField] private float maxAltitude = 200f;

    [Header("Boost")]
    [SerializeField] private float boostSpeed = 130f;
    [Tooltip("How quickly the speed changes when boost starts or stops.")]
    [SerializeField] private float boostAcceleration = 140f;
    [Tooltip("Seconds of boost in a full meter.")]
    [SerializeField] private float boostDuration = 2.5f;
    [Tooltip("Seconds to refill an empty meter.")]
    [SerializeField] private float boostRecharge = 6f;
    [Tooltip("Meter needed before boost can start, so an empty meter does not stutter.")]
    [SerializeField, Range(0f, 1f)] private float boostMinimum = 0.2f;

    [Header("Dodge")]
    [SerializeField] private float dodgeDistance = 9f;
    [SerializeField] private float dodgeTime = 0.28f;
    [SerializeField] private float dodgeCooldown = 0.7f;

    /// <summary>Scales sideways and vertical speed. Caves lower it so tight spaces stay controllable.</summary>
    public float SteerScale { get; set; } = 1f;

    /// <summary>Speeds up normal flight. The endless run raises it with distance.</summary>
    public float SpeedScale { get; set; } = 1f;

    /// <summary>Extra steering to go with the speed of the endless run.</summary>
    public float RunSteering { get; set; } = 1f;

    /// <summary>Speed while boosting right now.</summary>
    public float TopSpeed => boostSpeed + forwardSpeed * (SpeedScale - 1f);

    /// <summary>Remaining boost, 0 to 1.</summary>
    public float BoostEnergy { get; private set; } = 1f;
    public bool IsBoosting { get; private set; }

    /// <summary>-1 while dodging left, 1 while dodging right, otherwise 0.</summary>
    public int DodgeDirection { get; private set; }

    /// <summary>Current steering input, -1 to 1 on each axis. Used for banking.</summary>
    public Vector2 Steering => new Vector2(horizontalInput, verticalInput);

    private Rigidbody rb;

    public Rigidbody planeGetter => rb;

    private float verticalInput;
    private float horizontalInput;
    private float currentForwardSpeed;
    private Vector3? autopilotTarget;
    private float dodgeEndTime;
    private float nextDodgeTime;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        currentForwardSpeed = forwardSpeed;
    }

    private void Update()
    {
        if (GameManager.Instance.IsGameOver || autopilotTarget.HasValue || !GameManager.Instance.HasStarted)
        {
            IsBoosting = false;
            DodgeDirection = 0;
            horizontalInput = verticalInput = 0f;
            return;
        }

        controls.Read();
        horizontalInput = controls.Steer.x;
        verticalInput = controls.Steer.y;

        // Ignore boost and dodge while the game is paused.
        if (Time.timeScale == 0f)
            return;

        updateBoost(controls.BoostHeld, controls.BoostPressed);

        if (controls.Dodge != 0)
            Dodge(controls.Dodge);
    }

    private void updateBoost(bool held, bool pressed)
    {
        // An empty meter ends the boost until it is pressed again.
        if (IsBoosting)
            IsBoosting = held && BoostEnergy > 0f;
        else
            IsBoosting = pressed && BoostEnergy >= boostMinimum;

        float change = IsBoosting ? -Time.deltaTime / boostDuration : Time.deltaTime / boostRecharge;
        BoostEnergy = Mathf.Clamp01(BoostEnergy + change);
    }

    /// <summary>Starts a quick sideways jump. Direction is -1 for left or 1 for right.</summary>
    public bool Dodge(int direction)
    {
        if (Time.time < nextDodgeTime || GameManager.Instance.IsGameOver)
            return false;

        DodgeDirection = direction;
        dodgeEndTime = Time.time + dodgeTime;
        nextDodgeTime = dodgeEndTime + dodgeCooldown;
        return true;
    }

    /// <summary>Takes over the controls and glides to a point, slowing to a hover. Used for the end of a chapter.</summary>
    public void FlyTo(Vector3 target)
    {
        autopilotTarget = target;
    }

    private void FixedUpdate()
    {
        if (GameManager.Instance.IsGameOver)
            return;

        // Hover in place behind the title screen.
        if (!GameManager.Instance.HasStarted)
        {
            rb.linearVelocity = Vector3.zero;
            return;
        }

        if (autopilotTarget.HasValue)
        {
            Vector3 glide = (autopilotTarget.Value - rb.position) * 1.1f;
            rb.linearVelocity = Vector3.ClampMagnitude(glide, Mathf.Max(forwardSpeed, currentForwardSpeed));
            return;
        }

        if (DodgeDirection != 0 && Time.time >= dodgeEndTime)
            DodgeDirection = 0;

        move();
    }

    private void move()
    {
        currentForwardSpeed = Mathf.MoveTowards(currentForwardSpeed, IsBoosting ? TopSpeed : forwardSpeed * SpeedScale, boostAcceleration * Time.fixedDeltaTime);

        Vector3 movement = new Vector3(
        horizontalInput * movementSpeed * SteerScale * RunSteering,
        verticalInput * movementSpeed * SteerScale * RunSteering,
        currentForwardSpeed);

        // A dodge replaces sideways steering, so it always covers the same distance.
        if (DodgeDirection != 0)
            movement.x = DodgeDirection * dodgeDistance / dodgeTime;

        // Stops the plane from climbing over the cave's mountain.
        if (rb.position.y > maxAltitude && movement.y > 0f)
            movement.y = 0f;

        rb.linearVelocity = movement;
    }

    /*
     * If there is any collision between player and the Obstacle, Game Manager sets the Game as over and log a message.
     */
    private void OnCollisionEnter(Collision collision)
    {
        Debug.Log("Hit: " + collision.gameObject.name);

        if (collision.gameObject.CompareTag("Obstacle"))
        {
            GameManager.Instance.GameOver();

            // Stop dead at the wall. The end of a chapter ignores hits, so check that the crash counted.
            if (GameManager.Instance.IsGameOver)
                rb.isKinematic = true;
        }
    }
}
