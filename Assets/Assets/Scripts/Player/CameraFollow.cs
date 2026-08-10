using UnityEngine;

/// <summary>
/// Responsible for keeping the camera behind the plane, looking down the tunnel, and not clipping into the rock.
/// </summary>
public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;

    [Header("Framing")]
    [SerializeField] private Vector3 offset = new(0f, 3.5f, -13f);
    [SerializeField] private float lookAheadDistance = 30f;

    [Header("Damping")]
    [SerializeField] private float positionSmoothTime = 0.12f;
    [SerializeField] private float rotationSmoothSpeed = 8f;

    [Header("Cave")]
    [Tooltip("Optional. Pulls the camera towards the centre of the tunnel so bends do not push it into a wall.")]
    [SerializeField] private CaveGenerator cave;
    [Range(0f, 1f)]
    [SerializeField] private float pathBlend = 0.6f;

    [Header("Occlusion")]
    [Tooltip("Pulls the camera in when rock gets between it and the plane.")]
    [SerializeField] private bool avoidOccluders = true;

    [Tooltip("Fattens the check so the camera stops before the rock fills the near plane.")]
    [SerializeField] private float probeRadius = 0.8f;
    [SerializeField] private float occluderClearance = 0.5f;
    [Tooltip("Below this the camera is already on top of the plane, so probing is skipped. It is not a floor " +
             "on the pull-in: an occluder closer than this must still be stopped short of.")]
    [SerializeField] private float minimumDistance = 2.5f;

    private readonly RaycastHit[] probeHits = new RaycastHit[8];

    private Vector3 followVelocity;
    private bool framed;

    private void Start()
    {
        if (target == null)
        {
            Debug.LogError("CameraFollow has no target assigned.", this);
            enabled = false;
        }
    }

    private void LateUpdate()
    {
        Vector3 desired = DesiredPosition();

        // The generator moves the player to the cave mouth in its own Start, and
        // script order between the two is not defined. Framing on the first
        // LateUpdate instead means the plane has already been placed.
        if (!framed)
        {
            transform.SetPositionAndRotation(Unblock(desired), DesiredRotation(desired));
            framed = true;
            return;
        }

        transform.position = Unblock(Vector3.SmoothDamp(
            transform.position,
            desired,
            ref followVelocity,
            positionSmoothTime));

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            DesiredRotation(transform.position),
            1f - Mathf.Exp(-rotationSmoothSpeed * Time.deltaTime));
    }

    /*
     * Keeps the line from the plane to the camera clear.
     *
     * Applied after the damping rather than before it, so it is a hard
     * guarantee: a stalactite or a lane divider passing between the two pulls
     * the camera in immediately instead of easing in and clipping on the way.
     * Sliding back out is smooth, because the damped position it is clamping is
     * still travelling normally underneath.
     */
    private Vector3 Unblock(Vector3 desired)
    {
        if (!avoidOccluders)
            return desired;

        Vector3 origin = target.position;
        Vector3 toCamera = desired - origin;

        float distance = toCamera.magnitude;

        if (distance < minimumDistance)
            return desired;

        Vector3 direction = toCamera / distance;

        int count = Physics.SphereCastNonAlloc(
            origin,
            probeRadius,
            direction,
            probeHits,
            distance,
            ~0,
            QueryTriggerInteraction.Ignore);

        float nearest = distance;

        for (int i = 0; i < count; i++)
        {
            // The cast starts inside the plane's own collider - ignore itself.
            if (probeHits[i].transform.IsChildOf(target))
                continue;

            // A zero distance hit means the sphere started overlapping, which
            // gives no usable normal or point. Nothing sane to pull back to.
            if (probeHits[i].distance <= 0f)
                continue;

            if (probeHits[i].distance < nearest)
                nearest = probeHits[i].distance;
        }

        if (nearest >= distance)
            return desired;

        // Stopping short of the occluder always wins over holding the minimum
        // distance. Clamping the other way round pushes the camera straight
        // through anything closer than the minimum - which is exactly what a
        // Gate is at the moment the plane passes through it.
        float allowed = Mathf.Max(0.1f, nearest - occluderClearance);

        return origin + direction * allowed;
    }

    private Vector3 DesiredPosition()
    {
        Quaternion frame = TunnelFrame();
        Vector3 desired = target.position + frame * offset;

        // Keep the camera the same height above the tunnel centre that it sits
        // above the plane, so it rides the cave rather than the aircraft.
        return BlendTowardsTunnel(desired, frame * new Vector3(offset.x, offset.y, 0f));
    }

    /*
     * The tunnel's heading where the plane is. Sitting the camera back along
     * the cave rather than along world -Z is what keeps it inside the tunnel
     * on a bend, instead of swinging wide into the rock.
     */
    private Quaternion  TunnelFrame()
    {
        return cave != null
            ? cave.Path.Rotation(target.position.z)
            : Quaternion.identity;
    }

    /*
     * Aims at a point down the tunnel rather than at the plane, so the player
     * can read the next fork instead of the back of their own aircraft.
     */
    private Quaternion DesiredRotation(Vector3 from)
    {
        Vector3 focus = target.position + TunnelFrame() * (Vector3.forward * lookAheadDistance);
        focus = BlendTowardsTunnel(focus, Vector3.zero);

        Vector3 direction = focus - from;

        return direction.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(direction.normalized, Vector3.up)
            : transform.rotation;
    }

    // Slides a point sideways towards the centre line of the cave at its own z.
    private Vector3 BlendTowardsTunnel(Vector3 point, Vector3 centreOffset)
    {
        if (cave == null || pathBlend <= 0f)
            return point;

        Vector3 centre = cave.Path.Evaluate(point.z) + centreOffset;

        return new Vector3(
            Mathf.Lerp(point.x, centre.x, pathBlend),
            Mathf.Lerp(point.y, centre.y, pathBlend),
            point.z);
    }
}
