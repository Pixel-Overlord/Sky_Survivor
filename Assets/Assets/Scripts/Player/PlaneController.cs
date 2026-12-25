using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PlaneController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float forwardSpeed = 20f;
    [SerializeField] private float movementSpeed = 10f;

    [SerializeField] private float maxAltitude = 200f;

    [SerializeField] private Transform ground;

    /// <summary>Scales sideways and vertical speed. Caves lower it so tight spaces stay controllable.</summary>
    public float SteerScale { get; set; } = 1f;

    private Rigidbody rb;

    public Rigidbody planeGetter => rb;

    private float verticalInput;
    private float horizontalInput;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    private void Update()
    {
        if (GameManager.Instance.IsGameOver)
            return;

        verticalInput = Input.GetAxis("Vertical");
        horizontalInput = Input.GetAxis("Horizontal");
    }

    private void FixedUpdate()
    {
        if (GameManager.Instance.IsGameOver)
            return;

        move();
    }

    private void move()
    {
        if (horizontalInput < 0)    // Player has pressed A
        {
            rb.GetComponent<Animator>().Play("Tilt Left");
        }
        else if (horizontalInput > 0)
        {
            rb.GetComponent<Animator>().Play("Tilt Right");
        }

        Vector3 movement = new Vector3(
        horizontalInput * movementSpeed * SteerScale,
        verticalInput * movementSpeed * SteerScale,
        forwardSpeed);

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
        }
    }
}