using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A thumb stick on the left half of the screen, with boost and dodge buttons on the right.</summary>
public class ButtonLayout : TouchLayout
{
    [SerializeField] private PlaneController plane;
    [SerializeField] private RectTransform stick;
    [SerializeField] private RectTransform knob;
    [SerializeField] private Image boost;
    [Tooltip("Ring around the boost button that shows the boost left.")]
    [SerializeField] private Image boostRing;
    [SerializeField] private Image dodgeLeft;
    [SerializeField] private Image dodgeRight;
    [Tooltip("Buttons react a little outside their edge, so thumbs do not have to be exact.")]
    [SerializeField] private float reach = 1.2f;
    [SerializeField] private Color idle = new Color(1f, 1f, 1f, 0.35f);
    [SerializeField] private Color pressed = new Color(1f, 0.68f, 0.3f, 0.85f);

    private readonly HashSet<int> known = new();
    private int stickFinger = None;
    private int boostFinger = None;
    private Vector2 stickCenter;
    private Vector2 stickHome;
    private float leftGlow;
    private float rightGlow;

    private void Awake()
    {
        stickHome = stick.anchoredPosition;
    }

    public override void Read(List<Finger> fingers)
    {
        Dodge = 0;

        if (!Find(fingers, stickFinger, out Vector2 stickAt))
            stickFinger = None;
        if (!Find(fingers, boostFinger, out _))
            boostFinger = None;
        known.RemoveWhere(id => !Find(fingers, id, out _));

        foreach (Finger finger in fingers)
        {
            // A finger belongs to what it first touched, until it lifts.
            if (!known.Add(finger.Id))
                continue;

            if (Touches(boost, finger.Position))
                boostFinger = finger.Id;
            else if (Touches(dodgeLeft, finger.Position))
                Dodge = -1;
            else if (Touches(dodgeRight, finger.Position))
                Dodge = 1;
            else if (stickFinger == None && finger.Position.x < Screen.width * 0.5f)
            {
                stickFinger = finger.Id;
                stickCenter = stickAt = finger.Position;
            }
        }

        Steer = stickFinger != None ? ReadStick(ref stickCenter, stickAt) : Vector2.zero;
        BoostHeld = boostFinger != None;
        Draw(stickAt);
    }

    private bool Touches(Image button, Vector2 position)
    {
        float radius = button.rectTransform.rect.width * 0.5f * Scale * reach;
        return Vector2.Distance(button.rectTransform.position, position) <= radius;
    }

    private void Draw(Vector2 thumb)
    {
        // The stick waits in its corner and moves under the thumb when touched.
        if (stickFinger != None)
        {
            stick.position = stickCenter;
            knob.position = thumb;
        }
        else
        {
            stick.anchoredPosition = stickHome;
            knob.position = stick.position;
        }

        leftGlow = Dodge < 0 ? 1f : Mathf.MoveTowards(leftGlow, 0f, Time.deltaTime * 4f);
        rightGlow = Dodge > 0 ? 1f : Mathf.MoveTowards(rightGlow, 0f, Time.deltaTime * 4f);
        dodgeLeft.color = Color.Lerp(idle, pressed, leftGlow);
        dodgeRight.color = Color.Lerp(idle, pressed, rightGlow);
        boost.color = BoostHeld ? pressed : idle;
        boostRing.fillAmount = plane.BoostEnergy;
    }
}
