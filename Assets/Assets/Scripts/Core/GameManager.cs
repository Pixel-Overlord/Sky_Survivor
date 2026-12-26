using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    private bool isGameOver;
    private bool isPaused;
    private Coroutine freeze;

    [SerializeField] private Animator playPauseAnimaion;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);

        HasStarted = skipTitle;
        skipTitle = false;
    }

    public bool IsGameOver => isGameOver;
    public bool IsPaused => isPaused;

    // Survives scene reloads, so a restart goes straight back into the flight instead of the title screen.
    private static bool skipTitle;

    /// <summary>False while the title, story or controls screens are open. The ship hovers until it is true.</summary>
    public bool HasStarted { get; private set; }

    public void StartFlight()
    {
        HasStarted = true;
    }

    /// <summary>Reloads the scene and shows the title screen again.</summary>
    public void GoToTitle()
    {
        reload(false);
    }

    /// <summary>True once the chapter's goal is reached. The ship flies itself from then on and cannot crash.</summary>
    public bool IsChapterComplete { get; private set; }

    public void CompleteChapter()
    {
        if (!isGameOver)
            IsChapterComplete = true;
    }

    private void Update()
    {
        // Escape is also the back button on Android.
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
        {
            TogglePause();
        }
    }

    // A call or a switch to another app must not fly the ship into a wall.
    private void OnApplicationPause(bool leavingApp)
    {
        if (leavingApp && Application.isMobilePlatform && !isPaused)
            TogglePause();
    }

    public void GameOver()
    {
        if (isGameOver || IsChapterComplete)
            return;

        isGameOver = true;
        Debug.Log("GAME OVER");
    }

    public void TogglePause()
    {
        if (isGameOver || IsChapterComplete || !HasStarted)
            return;

        isPaused = !isPaused;

        //Time.timeScale = isPaused ? 0f : 1f;

        if (isPaused == true)
        {
            playPauseAnimaion.Play("Pause");
            freeze = StartCoroutine(GameOverAction());
        }
        else
        {
            // Resuming before the freeze has happened must cancel it, or the game would stop while unpaused.
            if (freeze != null)
                StopCoroutine(freeze);
            playPauseAnimaion.Play("Play");
            Time.timeScale = 1f;
        }        
    }

    private IEnumerator GameOverAction()
    {
        yield return new WaitForSeconds(0.25f); // animation length
        Time.timeScale = 0f;
    }

    public void RestartGame()
    {
        reload(true);
    }

    private static void reload(bool straightToFlight)
    {
        skipTitle = straightToFlight;
        Time.timeScale = 1f;

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}