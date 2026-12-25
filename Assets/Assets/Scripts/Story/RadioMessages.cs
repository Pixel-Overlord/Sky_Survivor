using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shows story lines one at a time, typed out next to the speaker's name.</summary>
public class RadioMessages : MonoBehaviour
{
    [SerializeField] private CanvasGroup panel;
    [SerializeField] private Text speakerText;
    [SerializeField] private Text lineText;
    [SerializeField] private float lettersPerSecond = 38f;
    [Tooltip("Reading time after a line is fully shown: a base time plus a little per letter.")]
    [SerializeField] private float holdTime = 1.3f;
    [SerializeField] private float holdPerLetter = 0.025f;
    [SerializeField] private Color pilotColor = new Color(0.92f, 0.97f, 1f);
    [SerializeField] private Color coPilotColor = new Color(1f, 0.7f, 0.32f);
    [SerializeField] private Color shipColor = new Color(0.45f, 0.9f, 1f);

    private readonly Queue<ChapterData.Line> waiting = new();
    private ChapterData chapter;
    private string current = "";
    private float shown;
    private float hold;

    public bool IsBusy => current.Length > 0 || waiting.Count > 0;

    public void Setup(ChapterData data)
    {
        chapter = data;
        panel.alpha = 0f;
    }

    public void Say(ChapterData.Line line) => waiting.Enqueue(line);

    /// <summary>Drops everything not finished yet, so the next line can start at once.</summary>
    public void Clear()
    {
        waiting.Clear();
        current = "";
    }

    private void Update()
    {
        if (current.Length == 0 && waiting.Count > 0)
            StartLine(waiting.Dequeue());

        if (current.Length > 0)
        {
            shown = Mathf.Min(shown + lettersPerSecond * Time.deltaTime, current.Length);
            lineText.text = current.Substring(0, (int)shown);

            if (shown >= current.Length)
            {
                hold -= Time.deltaTime;
                if (hold <= 0f)
                    current = "";
            }
        }

        panel.alpha = Mathf.MoveTowards(panel.alpha, current.Length > 0 ? 1f : 0f, Time.deltaTime * 5f);
    }

    private void StartLine(ChapterData.Line line)
    {
        current = chapter.Fill(line.text);
        shown = 0f;
        hold = holdTime + current.Length * holdPerLetter;
        speakerText.text = chapter.NameOf(line.speaker);
        speakerText.color = line.speaker == ChapterData.Speaker.Pilot ? pilotColor
            : line.speaker == ChapterData.Speaker.CoPilot ? coPilotColor : shipColor;
    }
}
