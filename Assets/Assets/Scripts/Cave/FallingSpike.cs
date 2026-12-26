using UnityEngine;

/// <summary>A ceiling spike that shakes as a warning when the ship comes near, then drops and sticks in the floor.</summary>
public class FallingSpike : MonoBehaviour
{
    private const float ShakeTime = 0.5f;
    private const float Gravity = 75f;

    private Transform ship;
    private Vector3 home;
    private float triggerDistance;
    private float landingY;
    private float timer;
    private float speed;

    /// <summary>Gets the spike ready. It stops with its top at landingY.</summary>
    public void Arm(Transform target, float distance, float landing)
    {
        ship = target;
        triggerDistance = distance;
        landingY = landing;
        home = transform.position;
        timer = 0f;
        speed = 0f;
        enabled = true;
    }

    private void Update()
    {
        if (home.z - ship.position.z > triggerDistance)
            return;

        timer += Time.deltaTime;
        if (timer < ShakeTime)
        {
            float strength = 0.35f * timer / ShakeTime;
            transform.position = home + new Vector3(Mathf.Sin(timer * 70f), 0f, Mathf.Cos(timer * 57f)) * strength;
            return;
        }

        speed += Gravity * Time.deltaTime;
        float y = Mathf.Max(landingY, transform.position.y - speed * Time.deltaTime);
        transform.position = new Vector3(home.x, y, home.z);
        if (y <= landingY)
            enabled = false;
    }
}
