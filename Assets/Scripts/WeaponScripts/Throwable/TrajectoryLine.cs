using System.Collections.Generic;
using UnityEngine;

// Draws the flight arc of a thrown object (grenade, knife) into a LineRenderer, up to the first thing it hits.
public static class TrajectoryLine
{
    static readonly List<Vector3> points = new List<Vector3>();
    static readonly RaycastHit[] hits = new RaycastHit[16];

    public static void Draw(LineRenderer line, Vector3 start, Vector3 velocity, int mask, Transform owner,
                            int maxPoints = 60, float timeStep = 0.05f)
    {
        points.Clear();
        Vector3 pos = start;
        Vector3 vel = velocity;
        Vector3 g = Physics.gravity;
        points.Add(pos);

        for (int i = 0; i < maxPoints; i++)
        {
            Vector3 next = pos + vel * timeStep + 0.5f * g * timeStep * timeStep;
            vel += g * timeStep;

            if (FindHit(pos, next, mask, owner, out Vector3 hitPoint))
            {
                points.Add(hitPoint);
                break;
            }
            points.Add(next);
            pos = next;
        }

        line.positionCount = points.Count;
        for (int i = 0; i < points.Count; i++) line.SetPosition(i, points[i]);
    }

    // Like a Linecast, but the thrower's own colliders do not stop the line
    static bool FindHit(Vector3 from, Vector3 to, int mask, Transform owner, out Vector3 point)
    {
        point = to;
        Vector3 step = to - from;
        float length = step.magnitude;
        if (length < 0.0001f) return false;

        int count = Physics.RaycastNonAlloc(from, step / length, hits, length, mask, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            if (owner != null && hits[i].transform.IsChildOf(owner)) continue;
            if (hits[i].distance < best)
            {
                best = hits[i].distance;
                point = hits[i].point;
            }
        }
        return best < float.MaxValue;
    }
}
