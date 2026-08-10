using UnityEngine;

/*
 * The rock shell of one segment: a tube of vertices wrapped around the centre
 * line, rebuilt in place every time the segment is recycled.
 *
 * Two things make the joints between segments invisible.
 *
 * First, every vertex is worked out in *world* space from the path and the
 * profile and only then pulled into the segment's local space. Two neighbouring
 * segments sharing a boundary z therefore compute bit for bit the same wall
 * there - nothing has to be lined up by hand, and the tube bends smoothly
 * through a segment instead of kinking at its ends.
 *
 * Second, the topology never changes. Triangles and the index buffer are written
 * once when the segment is created; recycling only rewrites positions, normals,
 * colours and uvs into arrays that were allocated up front. Streaming a new
 * stretch of cave allocates nothing.
 */
public class CaveTunnelMesh
{
    private const float TwoPi = Mathf.PI * 2f;

    private readonly int sides;
    private readonly int rings;
    private readonly int columns; // sides + 1: the seam vertex is duplicated so uvs wrap

    private readonly Vector3[] vertices;
    private readonly Vector3[] normals;
    private readonly Vector4[] tangents;
    private readonly Vector2[] uvs;
    private readonly Color32[] colors;
    private readonly int[] triangles;

    private readonly Mesh mesh;

    public Mesh Mesh => mesh;

    public CaveTunnelMesh(int sideCount, int ringCount)
    {
        sides = Mathf.Max(6, sideCount);
        rings = Mathf.Max(2, ringCount);
        columns = sides + 1;

        int vertexCount = rings * columns;

        vertices = new Vector3[vertexCount];
        normals = new Vector3[vertexCount];
        tangents = new Vector4[vertexCount];
        uvs = new Vector2[vertexCount];
        colors = new Color32[vertexCount];
        triangles = new int[(rings - 1) * sides * 6];

        mesh = new Mesh { name = "Cave Shell" };
        mesh.MarkDynamic();

        BuildTriangles();
    }

    /*
     * Wound so the faces point inwards - the player only ever sees this tube
     * from the inside, so the outward facing half would be pure waste.
     */
    private void BuildTriangles()
    {
        int t = 0;

        for (int ring = 0; ring < rings - 1; ring++)
        {
            for (int side = 0; side < sides; side++)
            {
                int a = ring * columns + side;
                int b = a + 1;
                int c = a + columns;
                int d = c + 1;

                triangles[t++] = a;
                triangles[t++] = c;
                triangles[t++] = b;

                triangles[t++] = b;
                triangles[t++] = c;
                triangles[t++] = d;
            }
        }
    }

    /*
     * Rebuilds the shell for the stretch of tunnel between startZ and endZ.
     *
     * root is the transform the segment sits on; the generator has already put it
     * on the path, so the world space vertices are brought back into its space.
     */
    public void Rebuild(
        CaveGenerator cave,
        Transform root,
        float startZ,
        float endZ,
        in CaveSegmentShape shape,
        float uvScaleAround,
        float uvScaleAlong)
    {
        CavePath path = cave.Path;
        CaveProfile profile = cave.Profile;

        Vector3 rootPosition = root.position;
        Quaternion intoLocal = Quaternion.Inverse(root.rotation);

        Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

        for (int ring = 0; ring < rings; ring++)
        {
            float t = ring / (float)(rings - 1);
            float z = Mathf.Lerp(startZ, endZ, t);

            cave.CrossSection(z, out float halfWidth, out float halfHeight);

            Vector3 centre = path.Evaluate(z);
            Quaternion frame = path.Rotation(z);

            Vector3 right = frame * Vector3.right;
            Vector3 up = frame * Vector3.up;
            Vector3 forward = frame * Vector3.forward;

            for (int side = 0; side < columns; side++)
            {
                // The last column repeats the first vertex position so the uv
                // seam has somewhere to land.
                float angle = (side % sides) / (float)sides * TwoPi;

                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);

                profile.Sample(angle, z, halfWidth, halfHeight,
                    out float radius, out float dAngle, out float dZ);

                Vector3 world = centre + (right * cos + up * sin) * radius;

                Vector3 localNormal = profile.Normal(cos, sin, radius, dAngle, dZ);
                Vector3 worldNormal = right * localNormal.x + up * localNormal.y + forward * localNormal.z;

                // u runs around the ring, so the tangent is the direction the
                // surface moves as the angle grows. The normal map is useless
                // without this - a surface shader has nowhere to put it.
                Vector3 localTangent = new Vector3(
                    dAngle * cos - radius * sin,
                    dAngle * sin + radius * cos,
                    0f).normalized;

                Vector3 worldTangent = right * localTangent.x + up * localTangent.y + forward * localTangent.z;

                int index = ring * columns + side;

                Vector3 local = intoLocal * (world - rootPosition);

                vertices[index] = local;
                normals[index] = intoLocal * worldNormal;

                Vector3 segmentTangent = intoLocal * worldTangent;
                tangents[index] = new Vector4(segmentTangent.x, segmentTangent.y, segmentTangent.z, -1f);

                uvs[index] = new Vector2(side / (float)sides * uvScaleAround, z * uvScaleAlong);
                colors[index] = Shade(radius, halfWidth, halfHeight, cos, sin);

                min = Vector3.Min(min, local);
                max = Vector3.Max(max, local);
            }
        }

        PunchOpening(shape);

        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.tangents = tangents;
        mesh.uv = uvs;
        mesh.colors32 = colors;
        mesh.triangles = triangles;

        // Set by hand rather than through RecalculateBounds, which walks every
        // vertex a second time for something already known here.
        mesh.bounds = new Bounds((min + max) * 0.5f, max - min);
    }

    /*
     * Cheap baked ambient occlusion in the vertex colours: crevices where the
     * rock has closed in go dark, and the floor stays darker than the roof
     * because that is where the light never reaches. Costs nothing at runtime
     * and does more for the sense of depth than another real time light would.
     */
    private static Color32 Shade(float radius, float halfWidth, float halfHeight, float cos, float sin)
    {
        float ellipse = 1f / Mathf.Sqrt(
            cos * cos / (halfWidth * halfWidth) + sin * sin / (halfHeight * halfHeight));

        float bulge = Mathf.Clamp01((radius / ellipse - 0.8f) / 0.4f);
        float height = Mathf.InverseLerp(-1f, 1f, sin);

        float shade = Mathf.Lerp(0.35f, 1f, bulge * 0.65f + height * 0.35f);
        byte level = (byte)(Mathf.Clamp01(shade) * 255f);

        return new Color32(level, level, level, 255);
    }

    /*
     * A ceiling opening is a real hole, not a bulge: the triangles covering it
     * are collapsed onto a single vertex so they render to nothing. That keeps
     * the index buffer the same size every frame, which is the whole reason the
     * topology is written once.
     */
    /*
     * How far round the ring the hole reaches, either side of straight up. The
     * shaft and the patch of sky are sized from this too, so the light always
     * fills the hole it is coming through rather than guessing at it.
     */
    public static float OpeningHalfAngle(in CaveSegmentShape shape)
    {
        // Capped well short of a quarter turn: past that the hole is eating most
        // of the roof and the tunnel stops feeling enclosed.
        return Mathf.Clamp(
            shape.openingWidth / Mathf.Max(1f, shape.width) * Mathf.PI * 0.5f, 0.1f, 0.7f);
    }

    private void PunchOpening(in CaveSegmentShape shape)
    {
        bool restoreOnly = !shape.hasOpening;

        float halfAngle = restoreOnly ? 0f : OpeningHalfAngle(shape);

        int t = 0;

        for (int ring = 0; ring < rings - 1; ring++)
        {
            for (int side = 0; side < sides; side++)
            {
                int a = ring * columns + side;
                int b = a + 1;
                int c = a + columns;
                int d = c + 1;

                bool hole = false;

                if (!restoreOnly)
                {
                    // Straight up is +Y, a quarter turn round the ring. Both
                    // quads of the cell share the near edge's angle, which is
                    // close enough at 24 sides.
                    float angle = side / (float)sides * TwoPi;
                    float away = Mathf.Abs(angle - Mathf.PI * 0.5f);

                    hole = Mathf.Min(away, TwoPi - away) < halfAngle;
                }

                if (hole)
                {
                    // Degenerate: three identical indices draw nothing at all.
                    triangles[t++] = a;
                    triangles[t++] = a;
                    triangles[t++] = a;

                    triangles[t++] = a;
                    triangles[t++] = a;
                    triangles[t++] = a;

                    continue;
                }

                triangles[t++] = a;
                triangles[t++] = c;
                triangles[t++] = b;

                triangles[t++] = b;
                triangles[t++] = c;
                triangles[t++] = d;
            }
        }
    }

    public void Dispose()
    {
        if (mesh != null)
            Object.Destroy(mesh);
    }
}
