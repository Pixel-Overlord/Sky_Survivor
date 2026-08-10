using UnityEngine;

/*
 * The two shapes an opening is made of.
 *
 * Both are built once at unit size and then scaled by their transform, because
 * every opening is the same shape - only how wide and how tall it is changes.
 * One mesh each, shared by every segment for the whole run.
 *
 * Shaft: a cone, apex up at the hole and flaring out towards the floor, with no
 * caps and an alpha gradient down its length. The gradient is the whole trick -
 * a beam of light has no bottom edge, it just thins out, and a cylinder with a
 * flat lid on it was never going to read as anything but a pipe.
 *
 * Sky: a disc that sits just above the hole, so looking up the shaft lands on
 * daylight instead of on the inside of the skybox.
 */
public static class CaveShaftMesh
{
    private const int Sides = 14;
    private const float Flare = 1.5f;

    private static Mesh shaft;
    private static Mesh sky;

    public static Mesh Shaft
    {
        get
        {
            if (shaft == null)
                shaft = BuildShaft();

            return shaft;
        }
    }

    public static Mesh Sky
    {
        get
        {
            if (sky == null)
                sky = BuildSky();

            return sky;
        }
    }

    /*
     * Unit cone: the top ring sits at y = 0 with radius 1, the bottom at y = -1
     * with radius Flare. Scaling the transform by (radius, length, radius) then
     * puts it wherever it is needed.
     */
    private static Mesh BuildShaft()
    {
        int columns = Sides + 1;

        Vector3[] vertices = new Vector3[columns * 2];
        Color32[] colors = new Color32[columns * 2];
        Vector2[] uvs = new Vector2[columns * 2];
        int[] triangles = new int[Sides * 6];

        for (int i = 0; i < columns; i++)
        {
            float angle = (i % Sides) / (float)Sides * Mathf.PI * 2f;

            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);

            vertices[i] = new Vector3(cos, 0f, sin);
            vertices[i + columns] = new Vector3(cos * Flare, -1f, sin * Flare);

            // Bright where it comes through the roof, gone by the floor.
            colors[i] = new Color32(255, 255, 255, 255);
            colors[i + columns] = new Color32(255, 255, 255, 0);

            uvs[i] = new Vector2(i / (float)Sides, 1f);
            uvs[i + columns] = new Vector2(i / (float)Sides, 0f);
        }

        for (int i = 0; i < Sides; i++)
        {
            int t = i * 6;

            triangles[t] = i;
            triangles[t + 1] = i + columns;
            triangles[t + 2] = i + 1;

            triangles[t + 3] = i + 1;
            triangles[t + 4] = i + columns;
            triangles[t + 5] = i + columns + 1;
        }

        return Assemble("Cave Light Shaft", vertices, colors, uvs, triangles);
    }

    /*
     * A shallow dome rather than a flat disc: the player is nearly always below
     * and behind an opening, and a flat lid would be edge on - which is to say
     * invisible - until they were directly underneath it. Brightest at the top
     * so the rim does not read as a hard circle against the dark.
     */
    private static Mesh BuildSky()
    {
        Vector3[] vertices = new Vector3[Sides + 2];
        Color32[] colors = new Color32[Sides + 2];
        Vector2[] uvs = new Vector2[Sides + 2];
        int[] triangles = new int[Sides * 3];

        vertices[0] = new Vector3(0f, 0.6f, 0f);
        colors[0] = new Color32(255, 255, 255, 255);
        uvs[0] = new Vector2(0.5f, 0.5f);

        for (int i = 0; i <= Sides; i++)
        {
            float angle = (i % Sides) / (float)Sides * Mathf.PI * 2f;

            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);

            vertices[i + 1] = new Vector3(cos, 0f, sin);
            colors[i + 1] = new Color32(255, 255, 255, 40);
            uvs[i + 1] = new Vector2(cos * 0.5f + 0.5f, sin * 0.5f + 0.5f);
        }

        for (int i = 0; i < Sides; i++)
        {
            int t = i * 3;

            triangles[t] = 0;
            triangles[t + 1] = i + 1;
            triangles[t + 2] = i + 2;
        }

        return Assemble("Cave Sky Disc", vertices, colors, uvs, triangles);
    }

    private static Mesh Assemble(
        string meshName, Vector3[] vertices, Color32[] colors, Vector2[] uvs, int[] triangles)
    {
        Mesh mesh = new Mesh { name = meshName };

        mesh.vertices = vertices;
        mesh.colors32 = colors;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();

        // Unlit and additive, so normals would only be dead weight in the buffer.
        return mesh;
    }
}
