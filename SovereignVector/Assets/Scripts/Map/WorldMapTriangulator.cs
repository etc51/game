using System;
using System.Collections.Generic;
using UnityEngine;

namespace SovereignVector.Map
{
    /// <summary>
    /// Small ear-clipping triangulator with hole bridging. Input and output use
    /// longitude/latitude (x/y); the controller reverses triangles for XZ/up.
    /// If a hole cannot be bridged safely, only its exterior is triangulated.
    /// </summary>
    internal static class WorldMapTriangulator
    {
        private const float Epsilon = 0.0000001f;

        internal static bool TryTriangulate(
            IList<Vector2> outerInput,
            IList<List<Vector2>> holesInput,
            out List<Vector2> vertices,
            out List<int> triangles,
            out bool holesApplied)
        {
            vertices = new List<Vector2>();
            triangles = new List<int>();
            holesApplied = false;

            List<Vector2> outer = CopyOriented(outerInput, true);
            if (outer.Count < 3)
                return false;

            var holes = new List<List<Vector2>>();
            if (holesInput != null)
            {
                foreach (List<Vector2> holeInput in holesInput)
                {
                    List<Vector2> hole = CopyOriented(holeInput, false);
                    if (hole.Count >= 3)
                        holes.Add(hole);
                }
            }

            vertices.AddRange(outer);
            var ring = new List<int>();
            for (int i = 0; i < outer.Count; i++)
                ring.Add(i);

            holes.Sort((left, right) =>
                right[Rightmost(right)].x.CompareTo(left[Rightmost(left)].x));
            bool bridgesValid = true;
            foreach (List<Vector2> hole in holes)
            {
                int holeOffset = vertices.Count;
                vertices.AddRange(hole);
                int holeRightmost = Rightmost(hole);
                int outerVertex = FindBridge(vertices, outer, holes, hole, holeRightmost, holeOffset);
                if (outerVertex < 0)
                {
                    bridgesValid = false;
                    break;
                }

                int outerPosition = ring.IndexOf(outerVertex);
                if (outerPosition < 0)
                {
                    bridgesValid = false;
                    break;
                }

                var insertion = new List<int>(hole.Count + 2);
                for (int step = 0; step < hole.Count; step++)
                    insertion.Add(holeOffset + (holeRightmost + step) % hole.Count);

                int duplicateHole = vertices.Count;
                vertices.Add(vertices[holeOffset + holeRightmost]);
                int duplicateOuter = vertices.Count;
                vertices.Add(vertices[outerVertex]);
                insertion.Add(duplicateHole);
                insertion.Add(duplicateOuter);
                ring.InsertRange(outerPosition + 1, insertion);
            }

            if (bridgesValid && EarClip(ring, vertices, triangles))
            {
                holesApplied = true;
                return triangles.Count > 0;
            }

            // Conservative fallback: retain the real exterior and do not invent
            // a hole bridge. The caller still draws and hit-tests every hole.
            vertices = new List<Vector2>(outer);
            triangles = new List<int>();
            ring.Clear();
            for (int i = 0; i < outer.Count; i++)
                ring.Add(i);
            holesApplied = false;
            return EarClip(ring, vertices, triangles) && triangles.Count > 0;
        }

        private static List<Vector2> CopyOriented(IList<Vector2> source, bool counterClockwise)
        {
            var result = new List<Vector2>(source.Count);
            var seen = new HashSet<Vector2>();
            foreach (Vector2 point in source)
            {
                if (float.IsNaN(point.x) || float.IsInfinity(point.x) ||
                    float.IsNaN(point.y) || float.IsInfinity(point.y) || !seen.Add(point))
                    continue;
                result.Add(point);
            }
            if (result.Count > 1 && result[0] == result[result.Count - 1])
                result.RemoveAt(result.Count - 1);
            if (result.Count >= 3 && (SignedArea(result) > 0f) != counterClockwise)
                result.Reverse();
            return result;
        }

        private static int Rightmost(IList<Vector2> ring)
        {
            int result = 0;
            for (int i = 1; i < ring.Count; i++)
            {
                if (ring[i].x > ring[result].x ||
                    (Mathf.Approximately(ring[i].x, ring[result].x) && ring[i].y > ring[result].y))
                    result = i;
            }
            return result;
        }

        private static int FindBridge(
            IList<Vector2> vertices,
            IList<Vector2> outer,
            IList<List<Vector2>> holes,
            IList<Vector2> targetHole,
            int targetHoleRightmost,
            int holeOffset)
        {
            Vector2 holePoint = vertices[holeOffset + targetHoleRightmost];
            var candidates = new List<int>(outer.Count);
            for (int i = 0; i < outer.Count; i++)
                candidates.Add(i);
            candidates.Sort((left, right) =>
                (vertices[left] - holePoint).sqrMagnitude.CompareTo((vertices[right] - holePoint).sqrMagnitude));

            foreach (int candidate in candidates)
            {
                Vector2 outerPoint = vertices[candidate];
                Vector2 midpoint = (outerPoint + holePoint) * 0.5f;
                if (!Contains(outer, midpoint))
                    continue;
                bool insideAnotherHole = false;
                foreach (List<Vector2> hole in holes)
                {
                    if (!ReferenceEquals(hole, targetHole) && Contains(hole, midpoint))
                    {
                        insideAnotherHole = true;
                        break;
                    }
                }
                if (insideAnotherHole || !SegmentVisible(outerPoint, holePoint, outer, holes, candidate, targetHole, targetHoleRightmost))
                    continue;
                return candidate;
            }
            return -1;
        }

        private static bool SegmentVisible(
            Vector2 start,
            Vector2 end,
            IList<Vector2> outer,
            IList<List<Vector2>> holes,
            int outerIndex,
            IList<Vector2> targetHole,
            int targetHoleIndex)
        {
            for (int i = 0; i < outer.Count; i++)
            {
                int next = (i + 1) % outer.Count;
                if (i == outerIndex || next == outerIndex)
                    continue;
                if (SegmentsIntersect(start, end, outer[i], outer[next]))
                    return false;
            }

            foreach (List<Vector2> hole in holes)
            {
                bool isTarget = ReferenceEquals(hole, targetHole);
                for (int i = 0; i < hole.Count; i++)
                {
                    int next = (i + 1) % hole.Count;
                    if (isTarget && (i == targetHoleIndex || next == targetHoleIndex))
                        continue;
                    if (SegmentsIntersect(start, end, hole[i], hole[next]))
                        return false;
                }
            }
            return true;
        }

        private static bool EarClip(IList<int> sourceRing, IList<Vector2> vertices, List<int> triangles)
        {
            var ring = new List<int>(sourceRing);
            if (SignedArea(ring, vertices) < 0f)
                ring.Reverse();

            int guard = ring.Count * ring.Count + 16;
            while (ring.Count > 3 && guard-- > 0)
            {
                bool clipped = false;
                for (int current = 0; current < ring.Count; current++)
                {
                    int previousIndex = (current + ring.Count - 1) % ring.Count;
                    int nextIndex = (current + 1) % ring.Count;
                    int previous = ring[previousIndex];
                    int ear = ring[current];
                    int next = ring[nextIndex];
                    Vector2 a = vertices[previous];
                    Vector2 b = vertices[ear];
                    Vector2 c = vertices[next];
                    if (Cross(b - a, c - b) <= Epsilon)
                        continue;

                    bool containsPoint = false;
                    for (int other = 0; other < ring.Count; other++)
                    {
                        int index = ring[other];
                        if (index == previous || index == ear || index == next)
                            continue;
                        if (StrictlyInsideTriangle(vertices[index], a, b, c))
                        {
                            containsPoint = true;
                            break;
                        }
                    }
                    if (containsPoint)
                        continue;

                    triangles.Add(previous);
                    triangles.Add(ear);
                    triangles.Add(next);
                    ring.RemoveAt(current);
                    clipped = true;
                    break;
                }
                if (!clipped)
                {
                    triangles.Clear();
                    return false;
                }
            }

            if (ring.Count == 3 && Mathf.Abs(Cross(
                    vertices[ring[1]] - vertices[ring[0]],
                    vertices[ring[2]] - vertices[ring[0]])) > Epsilon)
            {
                triangles.Add(ring[0]);
                triangles.Add(ring[1]);
                triangles.Add(ring[2]);
            }
            return triangles.Count > 0;
        }

        private static bool StrictlyInsideTriangle(Vector2 point, Vector2 a, Vector2 b, Vector2 c)
        {
            float ab = Cross(b - a, point - a);
            float bc = Cross(c - b, point - b);
            float ca = Cross(a - c, point - c);
            return ab > Epsilon && bc > Epsilon && ca > Epsilon;
        }

        private static bool SegmentsIntersect(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            if (a == c || a == d || b == c || b == d)
                return false;
            float abC = Cross(b - a, c - a);
            float abD = Cross(b - a, d - a);
            float cdA = Cross(d - c, a - c);
            float cdB = Cross(d - c, b - c);
            const float epsilon = Epsilon;
            if (((abC > epsilon && abD < -epsilon) || (abC < -epsilon && abD > epsilon)) &&
                ((cdA > epsilon && cdB < -epsilon) || (cdA < -epsilon && cdB > epsilon)))
                return true;
            return Mathf.Abs(abC) <= epsilon && OnSegment(a, b, c) ||
                   Mathf.Abs(abD) <= epsilon && OnSegment(a, b, d) ||
                   Mathf.Abs(cdA) <= epsilon && OnSegment(c, d, a) ||
                   Mathf.Abs(cdB) <= epsilon && OnSegment(c, d, b);
        }

        private static bool OnSegment(Vector2 a, Vector2 b, Vector2 point)
        {
            return point.x >= Mathf.Min(a.x, b.x) - Epsilon && point.x <= Mathf.Max(a.x, b.x) + Epsilon &&
                   point.y >= Mathf.Min(a.y, b.y) - Epsilon && point.y <= Mathf.Max(a.y, b.y) + Epsilon;
        }

        internal static bool Contains(IList<Vector2> ring, Vector2 point)
        {
            bool inside = false;
            for (int i = 0, previous = ring.Count - 1; i < ring.Count; previous = i++)
            {
                Vector2 a = ring[i];
                Vector2 b = ring[previous];
                if ((a.y > point.y) != (b.y > point.y) &&
                    point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        private static float SignedArea(IList<Vector2> ring)
        {
            float area = 0f;
            for (int i = 0, previous = ring.Count - 1; i < ring.Count; previous = i++)
                area += ring[previous].x * ring[i].y - ring[i].x * ring[previous].y;
            return area * 0.5f;
        }

        private static float SignedArea(IList<int> ring, IList<Vector2> vertices)
        {
            float area = 0f;
            for (int i = 0, previous = ring.Count - 1; i < ring.Count; previous = i++)
                area += vertices[ring[previous]].x * vertices[ring[i]].y -
                        vertices[ring[i]].x * vertices[ring[previous]].y;
            return area * 0.5f;
        }

        private static float Cross(Vector2 left, Vector2 right)
        {
            return left.x * right.y - left.y * right.x;
        }
    }
}
