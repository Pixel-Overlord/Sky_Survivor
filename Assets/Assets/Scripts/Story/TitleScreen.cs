using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The opening: title, illustrated story and controls page. The story and controls show by themselves
/// before the first flight; after that Play goes straight into the game.
/// </summary>
public class TitleScreen : MonoBehaviour
{
    private const string SeenKey = "SeenPrologue";
    private const string SeenControlsKey = "SeenControls";

    private enum Page { Title, Story, Controls, Flight }

    [Tooltip("Holds the opening story, whichever chapter is being played.")]
    [SerializeField] private ChapterData chapter;
    [SerializeField] private Camera view;
    [Tooltip("Everything only needed in flight: score, boost, signal and radio.")]
    [SerializeField] private GameObject[] flightUI;

    [Header("Endless run")]
    [SerializeField] private ChapterData endless;
    [SerializeField] private Text bestText;

    [Header("Pages")]
    [SerializeField] private CanvasGroup titlePage;
    [SerializeField] private CanvasGroup storyPage;
    [SerializeField] private CanvasGroup controlsPage;

    [Header("Chapter choice, shown once a second chapter is open")]
    [SerializeField] private GameObject chapterButton;
    [SerializeField] private Text chapterLabel;

    [Header("Story page")]
    [SerializeField] private RawImage picture;
    [SerializeField] private RawImage nextPicture;
    [SerializeField] private Text caption;
    [SerializeField] private Text pageNumber;
    [SerializeField] private float fadeTime = 0.6f;
    [SerializeField] private float lettersPerSecond = 45f;

    [Header("Camera behind the title, relative to the ship")]
    [SerializeField] private Vector3 titlePosition = new Vector3(-1.75f, 0.8f, -2.9f);
    [SerializeField] private Vector3 titleLookAt = new Vector3(-1.2f, 0.62f, 4f);
    [SerializeField] private float swingTime = 1.6f;

    private Page page;
    private bool flyAfterPages;
    private bool endlessAfterPages;
    private int pictureIndex;
    private float pictureTime;
    private float captionShown;
    private string captionText = "";
    private Vector3 flightPosition;
    private Quaternion flightRotation;
    private float swing;

    private void Start()
    {
        flightPosition = view.transform.localPosition;
        flightRotation = view.transform.localRotation;

        titlePage.alpha = storyPage.alpha = controlsPage.alpha = 0f;

        ChapterData playing = CaveDirector.Instance.Chapter;
        chapterButton.SetActive(CaveDirector.Instance.FirstChapter.FurthestUnlocked().number > 1);
        chapterLabel.text = "CHAPTER " + playing.number + " :  " + playing.title;

        bestText.text = EndlessRun.Best > 0 ? "BEST  " + EndlessRun.Best : "HOW FAR CAN YOU GET?";

        // After a restart the flight begins at once.
        bool started = GameManager.Instance.HasStarted;
        swing = started ? 1f : 0f;
        Open(started ? Page.Flight : Page.Title);
    }

    /// <summary>Endless button. A new player only sees the controls first, not the whole story.</summary>
    public void PlayEndless()
    {
        if (PlayerPrefs.GetInt(SeenKey, 0) == 0 && PlayerPrefs.GetInt(SeenControlsKey, 0) == 0)
        {
            endlessAfterPages = true;
            Open(Page.Controls);
            return;
        }

        ChapterData.Current = endless;
        GameManager.Instance.RestartGame();
    }

    /// <summary>Story mode button. The first time it leads through the story and controls.</summary>
    public void Play()
    {
        flyAfterPages = true;
        if (PlayerPrefs.GetInt(SeenKey, 0) == 0)
            OpenStory();
        else
            Fly();
    }

    /// <summary>Chapter button: changes to the next open chapter, or back to the first.</summary>
    public void ChangeChapter()
    {
        ChapterData next = CaveDirector.Instance.Chapter.next;
        ChapterData.Current = next != null && next.IsUnlocked ? next : CaveDirector.Instance.FirstChapter;
        GameManager.Instance.GoToTitle();
    }

    /// <summary>Story button on the title page.</summary>
    public void ShowStory()
    {
        flyAfterPages = false;
        OpenStory();
    }

    /// <summary>Controls button on the title page.</summary>
    public void ShowControls()
    {
        flyAfterPages = false;
        Open(Page.Controls);
    }

    /// <summary>Next button: finishes the caption first, then turns the page.</summary>
    public void NextPicture()
    {
        if (captionShown < captionText.Length)
            captionShown = captionText.Length;
        else if (pictureIndex + 1 < chapter.prologue.Length)
            ShowPicture(pictureIndex + 1);
        else
            LeaveStory();
    }

    /// <summary>Skip button on the story page.</summary>
    public void LeaveStory() => Open(flyAfterPages ? Page.Controls : Page.Title);

    /// <summary>Button on the controls page.</summary>
    public void LeaveControls()
    {
        PlayerPrefs.SetInt(SeenControlsKey, 1);
        if (endlessAfterPages)
            PlayEndless();
        else if (flyAfterPages)
            Fly();
        else
            Open(Page.Title);
    }

    private void Fly()
    {
        PlayerPrefs.SetInt(SeenKey, 1);
        PlayerPrefs.Save();
        Open(Page.Flight);
    }

    private void OpenStory()
    {
        if (chapter.prologue.Length == 0)
        {
            LeaveStory();
            return;
        }

        picture.texture = chapter.prologue[0].image;
        ShowPicture(0);
        Open(Page.Story);
    }

    private void ShowPicture(int index)
    {
        pictureIndex = index;
        pictureTime = 0f;
        nextPicture.texture = chapter.prologue[index].image;
        captionText = chapter.Fill(chapter.prologue[index].caption);
        captionShown = 0f;
        pageNumber.text = (index + 1) + " / " + chapter.prologue.Length;
    }

    private void Open(Page target)
    {
        page = target;
        foreach (GameObject item in flightUI)
            if (item != null)
                item.SetActive(target == Page.Flight && GameManager.Instance.HasStarted);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        Fade(titlePage, page == Page.Title, dt);
        Fade(storyPage, page == Page.Story, dt);
        Fade(controlsPage, page == Page.Controls, dt);

        if (page == Page.Story)
            UpdateStory(dt);

        // A clicked button stays selected, and Space would press it a second time.
        EventSystem.current.SetSelectedGameObject(null);

        bool confirm = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
        if (confirm && page == Page.Title)
            PlayEndless();
        else if (confirm && page == Page.Story)
            NextPicture();
        else if (confirm && page == Page.Controls)
            LeaveControls();
        else if (Input.GetKeyDown(KeyCode.Escape) && page == Page.Story)
            LeaveStory();
        // Android's back button leaves the game from the title.
        else if (Input.GetKeyDown(KeyCode.Escape) && page == Page.Title && Application.isMobilePlatform)
            Application.Quit();
    }

    private void UpdateStory(float dt)
    {
        // Each new picture fades in over the last one and drifts slowly closer.
        pictureTime += dt;
        float fade = Mathf.Clamp01(pictureTime / fadeTime);
        nextPicture.color = new Color(1f, 1f, 1f, fade);
        nextPicture.rectTransform.localScale = Vector3.one * (1f + 0.05f * Mathf.SmoothStep(0f, 1f, pictureTime / 14f));
        if (fade >= 1f)
            picture.texture = nextPicture.texture;

        captionShown = Mathf.Min(captionShown + lettersPerSecond * dt, captionText.Length);
        caption.text = captionText.Substring(0, (int)captionShown);
    }

    private static void Fade(CanvasGroup group, bool visible, float dt)
    {
        group.alpha = Mathf.MoveTowards(group.alpha, visible ? 1f : 0f, dt * 3.5f);
        group.interactable = group.blocksRaycasts = visible;
        if (group.gameObject.activeSelf != group.alpha > 0f || visible)
            group.gameObject.SetActive(visible || group.alpha > 0f);
    }

    private void LateUpdate()
    {
        if (page == Page.Flight && swing < 1f)
        {
            swing = Mathf.Min(1f, swing + Time.deltaTime / swingTime);
            if (swing >= 1f)
                BeginFlight();
        }
        else if (swing >= 1f)
        {
            if (!GameManager.Instance.HasStarted)
                BeginFlight();
            enabled = titlePage.gameObject.activeSelf || controlsPage.gameObject.activeSelf || storyPage.gameObject.activeSelf;
            return;
        }

        // Drift gently around the ship on the title, then swing in behind it.
        float t = Mathf.SmoothStep(0f, 1f, swing);
        Vector3 sway = new Vector3(0.22f * Mathf.Sin(Time.time * 0.35f), 0.10f * Mathf.Sin(Time.time * 0.5f), 0f);
        Vector3 from = titlePosition + sway;
        view.transform.localPosition = Vector3.Lerp(from, flightPosition, t);
        view.transform.localRotation = Quaternion.Slerp(Quaternion.LookRotation(titleLookAt - from), flightRotation, t);
    }

    private void BeginFlight()
    {
        view.transform.localPosition = flightPosition;
        view.transform.localRotation = flightRotation;
        GameManager.Instance.StartFlight();
        Open(Page.Flight);
    }
}
