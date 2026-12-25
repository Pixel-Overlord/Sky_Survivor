using UnityEngine;

/// <summary>Breaks the ship apart where it hit: a flash that lights the cave, flying parts, sparks and a camera shake.</summary>
public class ShipCrash : MonoBehaviour
{
    [SerializeField] private ShipVisual visual;
    [SerializeField] private Transform view;
    [Tooltip("Parts that fly off. Everything else on the model disappears.")]
    [SerializeField] private Transform[] parts;
    [SerializeField] private Transform model;
    [SerializeField] private Material glowMaterial;
    [SerializeField] private float shakeSize = 0.35f;
    [SerializeField] private int sparkCount = 14;
    [ColorUsage(false, true)]
    [SerializeField] private Color fire = new Color(2.6f, 1.0f, 0.25f);

    private struct Piece
    {
        public Transform item;
        public Vector3 velocity;
        public Vector3 spin;
    }

    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private Piece[] pieces;
    private Renderer[] sparks;
    private Renderer flash;
    private MaterialPropertyBlock block;
    private Vector3 viewPosition;
    private float time = -1f;

    private void LateUpdate()
    {
        if (time < 0f)
        {
            if (!GameManager.Instance.IsGameOver)
                return;
            Break();
        }

        time += Time.deltaTime;
        MovePieces();
        UpdateFire();

        float shake = shakeSize * Mathf.Exp(-time * 5f);
        view.localPosition = viewPosition + new Vector3(Mathf.Sin(time * 61f), Mathf.Sin(time * 47f + 1f), 0f) * shake;
    }

    private void Break()
    {
        time = 0f;
        block = new MaterialPropertyBlock();
        viewPosition = view.localPosition;
        visual.enabled = false;

        pieces = new Piece[parts.Length + sparkCount];
        for (int i = 0; i < parts.Length; i++)
        {
            parts[i].SetParent(transform, true);
            pieces[i] = Throw(parts[i], 5f);
        }
        model.gameObject.SetActive(false);

        sparks = new Renderer[sparkCount];
        for (int i = 0; i < sparkCount; i++)
        {
            sparks[i] = MakeGlow("Spark", Random.Range(0.25f, 0.6f));
            pieces[parts.Length + i] = Throw(sparks[i].transform, 13f);
        }
        flash = MakeGlow("Flash", 1f);
    }

    private static Piece Throw(Transform item, float speed)
    {
        // Mostly back towards the camera, because the ship has just hit something in front of it.
        Vector3 direction = Random.onUnitSphere;
        direction.z = -Mathf.Abs(direction.z) * 0.4f;
        return new Piece { item = item, velocity = direction * speed * Random.Range(0.6f, 1.2f), spin = Random.onUnitSphere * 260f };
    }

    private Renderer MakeGlow(string label, float size)
    {
        GameObject glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
        glow.name = label;
        Destroy(glow.GetComponent<Collider>());
        glow.transform.SetParent(transform, false);
        glow.transform.localScale = Vector3.one * size;
        Renderer look = glow.GetComponent<Renderer>();
        look.sharedMaterial = glowMaterial;
        return look;
    }

    private void MovePieces()
    {
        for (int i = 0; i < pieces.Length; i++)
        {
            pieces[i].velocity += Vector3.down * 7f * Time.deltaTime;
            pieces[i].item.position += pieces[i].velocity * Time.deltaTime;
            pieces[i].item.Rotate(pieces[i].spin * Time.deltaTime, Space.World);
        }
    }

    private void UpdateFire()
    {
        float burst = Mathf.Exp(-time * 3.2f);
        flash.transform.localScale = Vector3.one * Mathf.Lerp(2f, 9f, 1f - Mathf.Exp(-time * 9f));
        Tint(flash, fire * (1.4f * burst));
        foreach (Renderer spark in sparks)
            Tint(spark, fire * Mathf.Clamp01(1.5f - time));

        // The beacon's light is free after a crash, so the blast borrows it to light the cave.
        Vector3 p = transform.position;
        float embers = 0.22f * (0.85f + 0.15f * Mathf.Sin(time * 11f));
        Shader.SetGlobalVector("_CaveBeacon", new Vector4(p.x, p.y, p.z - 2f, 70f));
        Shader.SetGlobalColor("_CaveBeaconColor", fire * (1.6f * burst + embers));
    }

    private void Tint(Renderer look, Color color)
    {
        block.SetColor(ColorId, color);
        look.SetPropertyBlock(block);
    }
}
