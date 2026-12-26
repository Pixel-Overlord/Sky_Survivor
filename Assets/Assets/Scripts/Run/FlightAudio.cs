using UnityEngine;

/// <summary>Music, engine, near-miss and crash sounds. The drums fade in as the endless run gets dangerous.</summary>
public class FlightAudio : MonoBehaviour
{
    [SerializeField] private PlaneController plane;
    [SerializeField] private EndlessRun run;

    [Header("Speakers")]
    [SerializeField] private AudioSource music;
    [Tooltip("Same length as the music, and started with it.")]
    [SerializeField] private AudioSource drums;
    [SerializeField] private AudioSource engine;
    [SerializeField] private AudioSource effects;

    [Header("Sounds")]
    [SerializeField] private AudioClip whoosh;
    [SerializeField] private AudioClip crash;

    [Header("Volume")]
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.45f;
    [SerializeField, Range(0f, 1f)] private float drumsVolume = 0.5f;
    [SerializeField, Range(0f, 1f)] private float engineVolume = 0.22f;

    private bool crashed;

    private void Start()
    {
        run.NearMissed += OnNearMiss;
        music.volume = drums.volume = engine.volume = 0f;

        // Both parts start on the same tick, or the drums would drift off the beat.
        double when = AudioSettings.dspTime + 0.1;
        music.PlayScheduled(when);
        drums.PlayScheduled(when);
        engine.Play();
    }

    private void OnDestroy()
    {
        run.NearMissed -= OnNearMiss;
    }

    private void OnNearMiss(int combo)
    {
        // Each step of a combo sounds a little higher.
        effects.pitch = 0.9f + 0.06f * combo;
        effects.PlayOneShot(whoosh, 0.6f);
    }

    private void Update()
    {
        GameManager game = GameManager.Instance;
        if (game.IsGameOver && !crashed)
        {
            crashed = true;
            effects.pitch = 1f;
            effects.PlayOneShot(crash, 0.9f);
        }

        bool flying = game.HasStarted && !game.IsGameOver && Time.timeScale > 0f;
        float danger = flying && run.enabled ? Mathf.Clamp01(0.25f + run.Depth + (run.Combo - 1) * 0.15f) : 0f;

        float step = Time.unscaledDeltaTime * 0.8f;
        music.volume = Mathf.MoveTowards(music.volume, musicVolume * (game.IsGameOver ? 0.45f : 1f), step);
        drums.volume = Mathf.MoveTowards(drums.volume, drumsVolume * danger, step);

        float pitch = plane.IsBoosting ? 1.55f : 0.8f + 0.2f * plane.SpeedScale;
        engine.pitch = Mathf.MoveTowards(engine.pitch, pitch, Time.unscaledDeltaTime * 2.5f);
        engine.volume = Mathf.MoveTowards(engine.volume, flying ? engineVolume * (plane.IsBoosting ? 1.4f : 1f) : 0f, step * 2f);
    }
}
