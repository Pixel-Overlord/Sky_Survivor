using System;
using UnityEngine;

/// <summary>Names and story text for one chapter. Edit the asset in the Inspector to change them; no code needed.</summary>
[CreateAssetMenu(menuName = "Sky Survivor/Chapter")]
public class ChapterData : ScriptableObject
{
    public enum Speaker { Pilot, CoPilot, Ship }

    [Serializable]
    public struct Line
    {
        public Speaker speaker;
        [Tooltip("{pilot} and {copilot} are replaced with the names below.")]
        [TextArea] public string text;
    }

    [Serializable]
    public struct TimedLine
    {
        [Tooltip("When to play it: 0 is the cave mouth, 1 is the beacon.")]
        [Range(0f, 1f)] public float progress;
        public Line line;
    }

    [Serializable]
    public struct Picture
    {
        public Texture2D image;
        [TextArea] public string caption;
    }

    public int number = 1;
    public string title = "CRYSTAL CAVE";
    public string nextTitle = "THE DARK CAVE";
    [Tooltip("The chapter after this one. Leave empty until it exists.")]
    public ChapterData next;

    [Tooltip("Never ends: no story and no goal, just distance and score.")]
    public bool endless;

    [Header("Cave")]
    public CaveTheme theme;
    [Tooltip("Number of tunnels before the end. Each one takes 2 seconds at normal speed.")]
    public int tunnels = 34;
    [Tooltip("Begin deep inside the cave instead of outside the mountain.")]
    public bool startInside;

    [Header("Goal")]
    [Tooltip("What the player finds at the end.")]
    public GameObject goal;
    public bool goalSpins = true;
    [Tooltip("Where the ship hovers at the end, relative to the goal.")]
    public Vector3 hoverOffset = new Vector3(-1.6f, -2.2f, -9f);

    [Header("Names")]
    public string pilotName = "NOVA";
    public string coPilotName = "KAI";
    public string shipName = "SHIP";

    [Header("Story")]
    [Tooltip("Pictures shown before the first flight.")]
    public Picture[] prologue;
    public Line[] intro;
    public TimedLine[] during;
    public Line[] beacon;

    /// <summary>The chapter being played. Survives scene reloads; null until the game has picked one.</summary>
    public static ChapterData Current { get; set; }

    /// <summary>Chapter 1 is always open; the others open when the one before is finished.</summary>
    public bool IsUnlocked => number <= PlayerPrefs.GetInt("ChaptersDone", 0) + 1;

    /// <summary>The furthest chapter the player may play, starting the search from this one.</summary>
    public ChapterData FurthestUnlocked()
    {
        ChapterData chapter = this;
        while (chapter.next != null && chapter.next.IsUnlocked)
            chapter = chapter.next;
        return chapter;
    }

    // Play mode can start without reloading scripts, which would keep the last chapter.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetCurrent() => Current = null;

    public string NameOf(Speaker speaker)
    {
        switch (speaker)
        {
            case Speaker.Pilot: return pilotName;
            case Speaker.CoPilot: return coPilotName;
            default: return shipName;
        }
    }

    public string Fill(string text) => text.Replace("{pilot}", pilotName).Replace("{copilot}", coPilotName);
}
