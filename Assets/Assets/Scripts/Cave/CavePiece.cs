using UnityEngine;

/// <summary>One tunnel section. Every opening is identical and faces forward, so any piece can follow any other.</summary>
public class CavePiece : MonoBehaviour
{
    public float length = 160f;
    [Tooltip("Where the far opening sits relative to the near one.")]
    public Vector2 endOffset;
    [Tooltip("Allows spikes and pillars in this piece.")]
    public bool allowObstacles = true;

    public float Width { get; private set; } = 1f;
    public Vector2 EndPoint => endOffset * Width;

    private MeshCollider wall;

    private void Awake()
    {
        wall = GetComponent<MeshCollider>();
    }

    public void Widen(float width)
    {
        Width = width;
        transform.localScale = new Vector3(width, width, 1f);
    }

    /// <summary>Centre of the tunnel at t = 0 (near end) to 1 (far end). Matches the curve used in Blender.</summary>
    public Vector3 CenterAt(float t)
    {
        float s = Mathf.SmoothStep(0f, 1f, t);
        return transform.position + new Vector3(EndPoint.x * s, EndPoint.y * s, t * length);
    }

    /// <summary>Finds the wall from the tunnel centre. Angle 0 is right, 90 is the ceiling, 270 is the floor.</summary>
    public bool FindWall(float t, float angle, out RaycastHit hit)
    {
        float rad = angle * Mathf.Deg2Rad;
        Ray ray = new Ray(CenterAt(t), new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f));
        return wall.Raycast(ray, out hit, 200f);
    }

    /// <summary>Finds the floor straight below a point on the ceiling.</summary>
    public bool FindFloor(Vector3 ceiling, out RaycastHit hit)
    {
        return wall.Raycast(new Ray(ceiling + Vector3.down * 2f, Vector3.down), out hit, 200f);
    }
}
