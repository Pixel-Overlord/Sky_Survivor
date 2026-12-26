using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gestures anywhere on the screen: the first finger drags to steer, a second finger holds to boost
/// or flicks sideways to dodge.
/// </summary>
public class GestureLayout : TouchLayout
{
    [Tooltip("How long the second finger rests before it boosts. Leaves time to flick first.")]
    [SerializeField] private float holdTime = 0.12f;
    [Tooltip("How far a quick flick must move, in canvas units.")]
    [SerializeField] private float flickDistance = 60f;
    [Tooltip("How quickly a slow movement is forgotten. Higher needs a faster flick.")]
    [SerializeField] private float flickForget = 9f;

    [Header("Marks under the fingers")]
    [SerializeField] private RectTransform stick;
    [SerializeField] private RectTransform knob;
    [SerializeField] private RectTransform boostMark;

    private int steerFinger = None;
    private int actionFinger = None;
    private Vector2 steerCenter;
    private Vector2 flickFrom;
    private float held;

    public override void Read(List<Finger> fingers)
    {
        Dodge = 0;

        if (!Find(fingers, steerFinger, out Vector2 steerAt))
            steerFinger = None;
        if (!Find(fingers, actionFinger, out Vector2 actionAt))
            actionFinger = None;

        foreach (Finger finger in fingers)
        {
            if (finger.Id == steerFinger || finger.Id == actionFinger)
                continue;

            if (steerFinger == None)
            {
                steerFinger = finger.Id;
                steerCenter = steerAt = finger.Position;
            }
            else if (actionFinger == None)
            {
                actionFinger = finger.Id;
                flickFrom = actionAt = finger.Position;
                held = 0f;
            }
        }

        Steer = steerFinger != None ? ReadStick(ref steerCenter, steerAt) : Vector2.zero;
        ReadAction(actionAt);

        Mark(stick, steerFinger != None, steerCenter);
        Mark(knob, steerFinger != None, steerAt);
        Mark(boostMark, actionFinger != None, actionAt);
    }

    private void ReadAction(Vector2 position)
    {
        if (actionFinger == None)
        {
            BoostHeld = false;
            return;
        }

        held += Time.deltaTime;

        // The start point drifts after the finger, so only a fast movement gets far enough from it.
        Vector2 move = position - flickFrom;
        if (Mathf.Abs(move.x) > flickDistance * Scale && Mathf.Abs(move.x) > Mathf.Abs(move.y))
        {
            Dodge = move.x > 0f ? 1 : -1;
            flickFrom = position;
            held = 0f;
        }
        else
        {
            flickFrom = Vector2.Lerp(flickFrom, position, 1f - Mathf.Exp(-flickForget * Time.deltaTime));
        }

        // A flick during a boost dodges without ending the boost.
        BoostHeld |= held >= holdTime;
    }

    private static void Mark(RectTransform mark, bool visible, Vector2 position)
    {
        mark.gameObject.SetActive(visible);
        if (visible)
            mark.position = position;
    }
}
