using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public enum ControlStyle { Keyboard, Gestures, Buttons }

/// <summary>
/// The one place the ship gets its input from. The keyboard always works; the chosen touch style is added to it.
/// The choice is remembered. On a computer the mouse acts as a finger, with the right button as the second one.
/// </summary>
public class FlightControls : MonoBehaviour
{
    private const string StyleKey = "ControlStyle";

    [SerializeField] private GestureLayout gestures;
    [SerializeField] private ButtonLayout buttons;
    [SerializeField] private RectTransform pauseButton;
    [Tooltip("Shown on the pause button while flying.")]
    [SerializeField] private GameObject pauseIcon;
    [Tooltip("Shown on the pause button while paused.")]
    [SerializeField] private GameObject resumeIcon;

    [Header("Boost and lamp meters")]
    [SerializeField] private RectTransform meters;
    [SerializeField] private Text hint;
    [Tooltip("Where the meters go in a touch style, measured from the bottom centre, to clear the left thumb.")]
    [SerializeField] private Vector2 touchMeterPosition = new Vector2(-170f, 32f);

    /// <summary>Fingers to use instead of the real ones, so a test can fly the ship.</summary>
    public List<Finger> TestFingers { get; set; }

    public ControlStyle Style { get; private set; }

    /// <summary>Phones only offer the touch styles.</summary>
    public static bool HasKeyboard => !Application.isMobilePlatform;

    public Vector2 Steer { get; private set; }
    public bool BoostHeld { get; private set; }
    public bool BoostPressed { get; private set; }

    /// <summary>-1 or 1 in the frame a dodge is asked for, otherwise 0.</summary>
    public int Dodge { get; private set; }

    private readonly List<Finger> fingers = new();
    private readonly HashSet<int> pausing = new();
    private readonly HashSet<int> seen = new();
    private Vector2 meterHome;

    private void Awake()
    {
        meterHome = meters.anchoredPosition;

        // Phones run at 30 frames a second unless asked, which makes steering feel late.
        if (Application.isMobilePlatform)
        {
            Application.targetFrameRate = 60;
            // The screen must not dim while a thumb rests still on it.
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        ControlStyle usual = HasKeyboard ? ControlStyle.Keyboard : ControlStyle.Gestures;
        ControlStyle saved = (ControlStyle)PlayerPrefs.GetInt(StyleKey, (int)usual);
        Apply(saved == ControlStyle.Keyboard ? usual : saved);
    }

    private void Update()
    {
        bool paused = GameManager.Instance.IsPaused;
        pauseIcon.SetActive(!paused);
        resumeIcon.SetActive(paused);
    }

    /// <summary>Changes the style and remembers it.</summary>
    public void Choose(ControlStyle style)
    {
        PlayerPrefs.SetInt(StyleKey, (int)style);
        PlayerPrefs.Save();
        Apply(style);
    }

    private void Apply(ControlStyle style)
    {
        Style = style;
        bool touch = style != ControlStyle.Keyboard;
        gestures.gameObject.SetActive(style == ControlStyle.Gestures);
        buttons.gameObject.SetActive(style == ControlStyle.Buttons);
        pauseButton.gameObject.SetActive(touch);

        meters.anchorMin = meters.anchorMax = new Vector2(touch ? 0.5f : 0f, 0f);
        meters.anchoredPosition = touch ? touchMeterPosition : meterHome;
        hint.text = style switch
        {
            ControlStyle.Gestures => "2ND FINGER :  HOLD  BOOST   FLICK  DODGE",
            ControlStyle.Buttons => "BOOST",
            _ => "SHIFT  BOOST     Q / E  DODGE"
        };
    }

    /// <summary>Called by the ship once a frame while the player is flying.</summary>
    public void Read()
    {
        bool wasHeld = BoostHeld;

        Steer = new Vector2(Input.GetAxis("Horizontal"), Input.GetAxis("Vertical"));
        BoostHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        Dodge = Input.GetKeyDown(KeyCode.Q) ? -1 : Input.GetKeyDown(KeyCode.E) ? 1 : 0;

        TouchLayout layout = Style switch
        {
            ControlStyle.Gestures => gestures,
            ControlStyle.Buttons => buttons,
            _ => null
        };
        if (layout != null)
        {
            GatherFingers();
            layout.Read(fingers);
            if (Steer == Vector2.zero)
                Steer = layout.Steer;
            BoostHeld |= layout.BoostHeld;
            if (Dodge == 0)
                Dodge = layout.Dodge;
        }

        BoostPressed = BoostHeld && !wasHeld;
    }

    private void GatherFingers()
    {
        fingers.Clear();
        if (TestFingers != null)
        {
            fingers.AddRange(TestFingers);
        }
        else if (Input.touchCount > 0)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.phase != TouchPhase.Ended && touch.phase != TouchPhase.Canceled)
                    fingers.Add(new Finger(touch.fingerId, touch.position));
            }
        }
        else if (HasKeyboard)
        {
            for (int button = 0; button < 2; button++)
                if (Input.GetMouseButton(button))
                    fingers.Add(new Finger(button, Input.mousePosition));
        }

        // A finger that lands on the pause button must not steer as well.
        seen.RemoveWhere(id => !fingers.Exists(finger => finger.Id == id));
        pausing.IntersectWith(seen);
        foreach (Finger finger in fingers)
            if (seen.Add(finger.Id) && RectTransformUtility.RectangleContainsScreenPoint(pauseButton, finger.Position))
                pausing.Add(finger.Id);
        fingers.RemoveAll(finger => pausing.Contains(finger.Id));
    }

    /// <summary>Called by the pause button.</summary>
    public void Pause()
    {
        // A clicked button stays selected, and Space would press it a second time.
        EventSystem.current.SetSelectedGameObject(null);
        GameManager.Instance.TogglePause();
    }
}
