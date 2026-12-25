using UnityEngine;
using UnityEngine.UI;

/// <summary>Fades in after a crash with the score and the way back into the game. Space or Enter tries again.</summary>
public class GameOverScreen : MonoBehaviour
{
    [SerializeField] private CanvasGroup screen;
    [SerializeField] private Text scoreText;
    [SerializeField] private Text progressText;
    [SerializeField] private ScoreController score;
    [Tooltip("Time to watch the crash before the screen appears.")]
    [SerializeField] private float delay = 1.1f;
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
        if (time < delay)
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
            item.SetActive(false);

        scoreText.text = "SCORE  " + score.Score;
        CaveDirector cave = CaveDirector.Instance;
        progressText.text = cave.IsChapter
            ? cave.Chapter.title + "  -  " + Mathf.FloorToInt(cave.Progress * 100f) + "% OF THE WAY"
            : "";
        screen.alpha = 0f;
        screen.gameObject.SetActive(true);
    }

    /// <summary>Called by the Try Again button.</summary>
    public void TryAgain() => GameManager.Instance.RestartGame();

    /// <summary>Called by the Title button.</summary>
    public void ToTitle() => GameManager.Instance.GoToTitle();
}
