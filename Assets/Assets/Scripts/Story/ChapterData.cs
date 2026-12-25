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
    public bool nextIsReady;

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
