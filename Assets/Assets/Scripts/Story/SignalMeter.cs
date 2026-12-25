using UnityEngine;
using UnityEngine.UI;

/// <summary>The distress signal: bars that fill up and a beep that speeds up as the plane nears the beacon.</summary>
public class SignalMeter : MonoBehaviour
{
    [SerializeField] private Image[] bars;
    [SerializeField] private AudioSource speaker;
    [SerializeField] private Color onColor = new Color(1f, 0.68f, 0.3f);
    [SerializeField] private Color offColor = new Color(1f, 1f, 1f, 0.16f);
    [SerializeField] private float slowestBeep = 2.2f;
    [SerializeField] private float fastestBeep = 0.35f;

    private AudioClip beep;
    private float nextBeep;

    /// <summary>1 right after a beep, fading to 0. The beacon's light pulses with it.</summary>
    public float Pulse { get; private set; }

    private void Awake()
    {
        beep = MakeBeep();
    }

    /// <summary>Strength runs from 0 (no signal) to 1 (at the beacon).</summary>
    public void Show(float strength, bool audible)
    {
        Pulse = Mathf.Max(0f, Pulse - Time.deltaTime * 3f);

        if (Time.time >= nextBeep)
        {
            nextBeep = Time.time + Mathf.Lerp(slowestBeep, fastestBeep, strength);
            Pulse = 1f;
            if (audible)
            {
                speaker.pitch = Mathf.Lerp(0.85f, 1.2f, strength);
                speaker.PlayOneShot(beep, Mathf.Lerp(0.12f, 0.35f, strength));
            }
        }

        // At least one bar always shows; the leading bar blinks with the beep.
        int lit = Mathf.Clamp(Mathf.CeilToInt(strength * bars.Length), 1, bars.Length);
        for (int i = 0; i < bars.Length; i++)
        {
            bool leading = i == lit - 1;
            bars[i].color = i >= lit ? offColor : leading ? Color.Lerp(offColor, onColor, 0.35f + 0.65f * Pulse) : onColor;
        }
    }

    // A short soft tone made in code, so no sound file is needed.
    private static AudioClip MakeBeep()
    {
        const int rate = 44100;
        float[] samples = new float[rate / 5];
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)rate;
            float volume = Mathf.Min(1f, t * 200f) * Mathf.Exp(-t * 22f);
            samples[i] = volume * (Mathf.Sin(2f * Mathf.PI * 880f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * 1320f * t)) * 0.7f;
        }
        AudioClip clip = AudioClip.Create("Beep", samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
