using UnityEngine;
using UnityEngine.UI;

/// <summary>The How To Fly page: one tab for each control style. Opening a tab also chooses that style.</summary>
public class ControlsPage : MonoBehaviour
{
    [SerializeField] private FlightControls controls;
    [Tooltip("In the order of ControlStyle: keyboard, gestures, buttons.")]
    [SerializeField] private Image[] tabs;
    [SerializeField] private Text[] labels;
    [SerializeField] private GameObject[] guides;
    [SerializeField] private Color chosen = new Color(1f, 0.68f, 0.3f);
    [SerializeField] private Color other = new Color(0.05f, 0.11f, 0.17f, 0.9f);
    [SerializeField] private Color chosenText = new Color(0.05f, 0.08f, 0.12f);
    [SerializeField] private Color otherText = new Color(0.92f, 0.97f, 1f);

    private void OnEnable()
    {
        tabs[(int)ControlStyle.Keyboard].gameObject.SetActive(FlightControls.HasKeyboard);
        Show();
    }

    /// <summary>Called by the tabs with the number of their style.</summary>
    public void Choose(int style)
    {
        controls.Choose((ControlStyle)style);
        Show();
    }

    private void Show()
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            bool open = i == (int)controls.Style;
            tabs[i].color = open ? chosen : other;
            labels[i].color = open ? chosenText : otherText;
            guides[i].SetActive(open);
        }
    }
}
