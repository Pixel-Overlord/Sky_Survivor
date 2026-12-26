using System.Collections.Generic;
using UnityEngine;

/// <summary>One finger on the screen. The id stays the same until the finger lifts.</summary>
public readonly struct Finger
{
    public readonly int Id;
    public readonly Vector2 Position;

    public Finger(int id, Vector2 position)
    {
        Id = id;
        Position = position;
    }
}

/// <summary>Turns the fingers on the screen into steering, boost and dodge. Each touch style is one layout.</summary>
public abstract class TouchLayout : MonoBehaviour
{
    protected const int None = -1;

    [Tooltip("How far the thumb moves for full steering, in canvas units.")]
    [SerializeField] protected float stickRadius = 120f;
    [Tooltip("Small movements around the centre are ignored, as a part of the radius.")]
    [SerializeField, Range(0f, 0.5f)] private float deadZone = 0.1f;

    /// <summary>Steering, -1 to 1 on each axis.</summary>
    public Vector2 Steer { get; protected set; }
    public bool BoostHeld { get; protected set; }

    /// <summary>-1 or 1 in the frame a dodge is asked for, otherwise 0.</summary>
    public int Dodge { get; protected set; }

    /// <summary>Screen pixels per canvas unit, so distances feel the same on every phone.</summary>
    protected float Scale => transform.lossyScale.x;

    public abstract void Read(List<Finger> fingers);

    protected static bool Find(List<Finger> fingers, int id, out Vector2 position)
    {
        foreach (Finger finger in fingers)
        {
            if (finger.Id != id)
                continue;
            position = finger.Position;
            return true;
        }

        position = default;
        return false;
    }

    /// <summary>Steering from the thumb's distance to the stick's centre. The centre follows once the thumb
    /// passes the edge, so turning back always responds at once.</summary>
    protected Vector2 ReadStick(ref Vector2 center, Vector2 thumb)
    {
        float radius = stickRadius * Scale;
        Vector2 offset = thumb - center;
        if (offset.magnitude > radius)
        {
            offset = offset.normalized * radius;
            center = thumb - offset;
        }

        Vector2 value = offset / radius;
        return value.normalized * Mathf.InverseLerp(deadZone, 1f, value.magnitude);
    }
}
