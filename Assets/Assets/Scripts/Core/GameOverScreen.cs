using UnityEngine;
using UnityEngine.UI;

/// <summary>Fades in after a crash with the score and the way back into the game. Space or Enter tries again.</summary>
public class GameOverScreen : MonoBehaviour
{
    [SerializeField] private CanvasGroup screen;
    [SerializeField] private Text scoreText;
    [SerializeField] private Text progressText;
    [SerializeField] private ScoreController score;
    [SerializeField] private EndlessRun run;
    [Tooltip("Time to watch the crash before the screen appears.")]
    [SerializeField] private float delay = 1.1f;
    [Tooltip("Shorter in the endless run, where the next try matters most.")]
    [SerializeField] private float endlessDelay = 0.6f;
    [Tooltip("Hidden after a crash.")]
    [SerializeField] private GameObject[] flightUI;

    private float time;
    private bool shown;

    private void Start()
    {
        screen.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!GameManager.Instance.IsGameOver)
            return;

        time += Time.deltaTime;
        if (time < (run.enabled ? endlessDelay : delay))
            return;

        if (!shown)
            Show();
        screen.alpha = Mathf.MoveTowards(screen.alpha, 1f, Time.deltaTime * 3f);

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
            GameManager.Instance.RestartGame();
    }

    private void Show()
    {
        shown = true;
        foreach (GameObject item in flightUI)
            if (item != null)
                item.SetActive(false);

        scoreText.text = "SCORE  " + score.Score;
        CaveDirector cave = CaveDirector.Instance;
        progressText.text = cave.IsChapter
            ? cave.Chapter.title + "  -  " + Mathf.FloorToInt(cave.Progress * 100f) + "% OF THE WAY"
            : "";
        if (run.enabled)
        {
            scoreText.text += run.SaveBest() ? "     NEW BEST" : "     BEST  " + EndlessRun.Best;
            progressText.text = run.Distance + " M     NEAR MISSES  " + run.NearMisses + "     COMBO  x" + run.BestCombo;
        }
        screen.alpha = 0f;
        screen.gameObject.SetActive(true);
    }

    /// <summary>Called by the Try Again button.</summary>
    public void TryAgain() => GameManager.Instance.RestartGame();

    /// <summary>Called by the Title button.</summary>
    public void ToTitle()
    {
        // The title always shows the story's cave, never the endless run.
        if (run.enabled)
            ChapterData.Current = null;
        GameManager.Instance.GoToTitle();
    }
}
