using UnityEngine;
using UnityEngine.UI;

/// <summary>Runs one chapter: plays the story lines, updates the signal, and stages the ending at the beacon.</summary>
public class ChapterManager : MonoBehaviour
{
    [SerializeField] private PlaneController plane;
    [SerializeField] private ScoreController score;
    [SerializeField] private RadioMessages radio;
    [SerializeField] private SignalMeter signal;
    [Tooltip("How far before the beacon the ship takes over. Must stay inside the clear tunnels at the end.")]
    [SerializeField] private float finaleDistance = 260f;
    [ColorUsage(false, true)]
    [SerializeField] private Color beaconLight = new Color(3.4f, 1.25f, 0.22f);

    [Header("Hidden at the end")]
    [SerializeField] private GameObject[] flightUI;

    [Header("Chapter complete screen")]
    [SerializeField] private CanvasGroup endScreen;
    [SerializeField] private Text endTitle;
    [SerializeField] private Text endScore;
    [SerializeField] private Text endNext;
    [SerializeField] private Button continueButton;

    private ChapterData chapter;
    private int nextLine;
    private bool introPlayed;
    private bool finale;
    private bool finished;

    private static CaveDirector Cave => CaveDirector.Instance;
    private string BestKey => "Chapter" + chapter.number + "Best";

    private void Start()
    {
        chapter = Cave.Chapter;
        radio.Setup(chapter);
        endScreen.gameObject.SetActive(false);
        Shader.SetGlobalVector("_CaveBeacon", Vector4.zero);

        // Endless and city modes have no story.
        if (!Cave.IsChapter)
        {
            Destroy(signal.gameObject);
            enabled = false;
        }
    }

    private void OnDestroy()
    {
        Shader.SetGlobalVector("_CaveBeacon", Vector4.zero);
    }

    private void Update()
    {
        if (GameManager.Instance.IsGameOver)
        {
            radio.Clear();
            return;
        }

        if (!GameManager.Instance.HasStarted)
            return;

        if (!introPlayed)
        {
            introPlayed = true;
            foreach (ChapterData.Line line in chapter.intro)
                radio.Say(line);
        }

        float progress = Cave.Progress;
        signal.Show(progress, !finished);
        LightBeacon();

        if (!finale)
        {
            while (nextLine < chapter.during.Length && progress >= chapter.during[nextLine].progress)
                radio.Say(chapter.during[nextLine++].line);

            if (Cave.Beacon != null && Cave.DistanceToBeacon < finaleDistance)
                StartFinale();
        }
        else if (!finished && !radio.IsBusy)
        {
            ShowEndScreen();
        }

        if (finished)
            endScreen.alpha = Mathf.MoveTowards(endScreen.alpha, 1f, Time.deltaTime * 1.5f);
    }

    private void LightBeacon()
    {
        if (Cave.Beacon == null)
            return;

        Transform beacon = Cave.Beacon;
        if (chapter.goalSpins)
            beacon.rotation = Quaternion.Euler(4f * Mathf.Sin(Time.time * 0.9f), Time.time * 22f, 5f * Mathf.Sin(Time.time * 0.7f));
        Vector3 p = beacon.position;
        Shader.SetGlobalVector("_CaveBeacon", new Vector4(p.x, p.y, p.z, 95f));
        Shader.SetGlobalColor("_CaveBeaconColor", beaconLight * (0.45f + 0.55f * signal.Pulse));
    }

    private void StartFinale()
    {
        finale = true;
        GameManager.Instance.CompleteChapter();
        plane.FlyTo(Cave.Beacon.position + chapter.hoverOffset);
        foreach (GameObject item in flightUI)
            item.SetActive(false);

        radio.Clear();
        foreach (ChapterData.Line line in chapter.beacon)
            radio.Say(line);
    }

    private void ShowEndScreen()
    {
        finished = true;

        int best = PlayerPrefs.GetInt(BestKey, 0);
        bool newBest = score.Score > best;
        if (newBest)
            PlayerPrefs.SetInt(BestKey, score.Score);
        PlayerPrefs.SetInt("ChaptersDone", Mathf.Max(PlayerPrefs.GetInt("ChaptersDone", 0), chapter.number));
        PlayerPrefs.Save();

        endTitle.text = "CHAPTER " + chapter.number + " COMPLETE";
        endScore.text = "SCORE  " + score.Score + (newBest ? "     NEW BEST" : "     BEST  " + best);
        endNext.text = "NEXT :  " + chapter.nextTitle;
        endScreen.alpha = 0f;
        endScreen.gameObject.SetActive(true);
    }

    /// <summary>Called by the Replay button.</summary>
    public void Replay() => GameManager.Instance.RestartGame();

    /// <summary>Called by the Title button.</summary>
    public void ToTitle() => GameManager.Instance.GoToTitle();

    /// <summary>Called by the Continue button. Flies straight into the next chapter if there is one.</summary>
    public void Continue()
    {
        if (chapter.next != null)
        {
            ChapterData.Current = chapter.next;
            GameManager.Instance.RestartGame();
            return;
        }

        endNext.text = chapter.nextTitle + "  -  COMING SOON";
        continueButton.interactable = false;
    }
}
