using System.Collections.Generic;
using UnityEngine;

/*
 * Pool of cave segments, same idea as BuildingPool but the segments are built
 * from primitives at start up instead of coming from a prefab.
 *
 * The pool is deliberately warmed in one go: the cave never instantiates while
 * the player is flying, so there is no hitch when a new stretch streams in.
 */
public class CaveSegmentPool : MonoBehaviour
{
    private readonly Queue<CaveSegment> pool = new();

    private CaveStyle style;
    private CaveGenerator cave;

    public void Initialize(CaveStyle caveStyle, CaveGenerator generator, int poolSize)
    {
        style = caveStyle;
        cave = generator;

        for (int i = 0; i < poolSize; i++)
        {
            CaveSegment segment = CreateSegment(i);
            segment.gameObject.SetActive(false);
            pool.Enqueue(segment);
        }
    }

    public CaveSegment GetSegment()
    {
        // Growing beyond the warm up size should not happen, but a stall beats
        // a hole in the cave.
        CaveSegment segment = pool.Count > 0
            ? pool.Dequeue()
            : CreateSegment(-1);

        segment.gameObject.SetActive(true);

        return segment;
    }

    public void ReturnSegment(CaveSegment segment)
    {
        segment.gameObject.SetActive(false);
        pool.Enqueue(segment);
    }

    private CaveSegment CreateSegment(int index)
    {
        GameObject holder = new GameObject(index >= 0 ? "Cave Segment " + index : "Cave Segment (overflow)");
        holder.transform.SetParent(transform, false);

        CaveSegment segment = holder.AddComponent<CaveSegment>();
        segment.Build(style, cave);

        return segment;
    }
}
