using System;
using System.Collections.Generic;
using UnityEngine;

namespace SovereignVector.Environment
{
    /// <summary>Small CPU-built XZ meshes; no runtime spline or geometry shaders.</summary>
    internal static class LivingWorldMeshFactory
    {
        private const float RibbonHalfWidth = 0.033f;
        private const float ArrowLength = 0.24f;
        private const float ArrowHalfWidth = 0.105f;
        private const float ArrowSpacingWorldUnits = 1.10f;

        internal static Mesh CreateQuad(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3(-0.5f, 0f,  0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3( 0.5f, 0f, -0.5f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(1f, 1f), new Vector2(1f, 0f)
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        internal static Mesh CreateCurrentMesh(
            LivingCurrentState current,
            Func<LivingGeoPoint, float, Vector3> project,
            float height)
        {
            var vertices = new List<Vector3>(256);
            var uv = new List<Vector2>(256);
            var colors = new List<Color>(256);
            var triangles = new List<int>(512);
            Color ribbonColor = new Color(0.25f, 0.65f, 0.63f, 0.46f);
            Color arrowColor = new Color(0.45f, 0.84f, 0.80f, 0.94f);

            List<List<LivingGeoPoint>> paths = SplitAtAntimeridian(current.Polyline);
            foreach (List<LivingGeoPoint> sourcePath in paths)
            {
                if (sourcePath.Count < 2)
                    continue;
                var points = new List<Vector3>(sourcePath.Count);
                for (int i = 0; i < sourcePath.Count; i++)
                {
                    int index = current.Direction == LivingCurrentDirection.Reverse
                        ? sourcePath.Count - 1 - i
                        : i;
                    Vector3 point = project(sourcePath[index], height);
                    if (points.Count == 0 || (point - points[points.Count - 1]).sqrMagnitude > 0.0000001f)
                        points.Add(point);
                }
                if (points.Count < 2)
                    continue;

                AddRibbon(points, vertices, uv, colors, triangles, ribbonColor);
                AddArrows(points, vertices, uv, colors, triangles, arrowColor);
            }

            var mesh = new Mesh { name = "LivingWorld_" + current.Id };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddRibbon(
            IList<Vector3> points,
            List<Vector3> vertices,
            List<Vector2> uv,
            List<Color> colors,
            List<int> triangles,
            Color color)
        {
            int vertexStart = vertices.Count;
            float distance = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                if (i > 0)
                    distance += Vector3.Distance(points[i - 1], points[i]);
                Vector3 tangent;
                if (i == 0)
                    tangent = points[1] - points[0];
                else if (i == points.Count - 1)
                    tangent = points[i] - points[i - 1];
                else
                    tangent = points[i + 1] - points[i - 1];
                tangent.y = 0f;
                tangent = tangent.sqrMagnitude > 0.0000001f ? tangent.normalized : Vector3.right;
                Vector3 normal = new Vector3(-tangent.z, 0f, tangent.x) * RibbonHalfWidth;

                vertices.Add(points[i] + normal);
                vertices.Add(points[i] - normal);
                uv.Add(new Vector2(distance * 0.90f, 0f));
                uv.Add(new Vector2(distance * 0.90f, 1f));
                colors.Add(color);
                colors.Add(color);

                if (i == 0)
                    continue;
                int leftPrevious = vertexStart + (i - 1) * 2;
                int rightPrevious = leftPrevious + 1;
                int leftCurrent = leftPrevious + 2;
                int rightCurrent = leftPrevious + 3;
                triangles.Add(rightPrevious);
                triangles.Add(leftPrevious);
                triangles.Add(leftCurrent);
                triangles.Add(rightPrevious);
                triangles.Add(leftCurrent);
                triangles.Add(rightCurrent);
            }
        }

        private static void AddArrows(
            IList<Vector3> points,
            List<Vector3> vertices,
            List<Vector2> uv,
            List<Color> colors,
            List<int> triangles,
            Color color)
        {
            float totalLength = 0f;
            for (int i = 1; i < points.Count; i++)
                totalLength += Vector3.Distance(points[i - 1], points[i]);

            for (float distance = ArrowSpacingWorldUnits * 0.55f;
                 distance < totalLength - ArrowLength * 0.25f;
                 distance += ArrowSpacingWorldUnits)
            {
                SamplePath(points, distance, out Vector3 center, out Vector3 direction);
                Vector3 normal = new Vector3(-direction.z, 0f, direction.x) * ArrowHalfWidth;
                Vector3 tip = center + direction * (ArrowLength * 0.55f);
                Vector3 back = center - direction * (ArrowLength * 0.45f);
                int start = vertices.Count;
                vertices.Add(tip);
                vertices.Add(back - normal);
                vertices.Add(back + normal);
                for (int i = 0; i < 3; i++)
                {
                    uv.Add(new Vector2(0f, -1f)); // Sentinel: static arrow, never animated by the shader.
                    colors.Add(color);
                }
                triangles.Add(start);
                triangles.Add(start + 1);
                triangles.Add(start + 2);
            }
        }

        private static void SamplePath(
            IList<Vector3> points,
            float distance,
            out Vector3 position,
            out Vector3 direction)
        {
            float traversed = 0f;
            for (int i = 1; i < points.Count; i++)
            {
                Vector3 segment = points[i] - points[i - 1];
                float length = segment.magnitude;
                if (length <= 0.00001f)
                    continue;
                if (traversed + length >= distance)
                {
                    float t = (distance - traversed) / length;
                    position = Vector3.LerpUnclamped(points[i - 1], points[i], t);
                    segment.y = 0f;
                    direction = segment.normalized;
                    return;
                }
                traversed += length;
            }
            position = points[points.Count - 1];
            direction = points[points.Count - 1] - points[points.Count - 2];
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.0000001f ? direction.normalized : Vector3.right;
        }

        private static List<List<LivingGeoPoint>> SplitAtAntimeridian(
            IReadOnlyList<LivingGeoPoint> source)
        {
            var paths = new List<List<LivingGeoPoint>>();
            if (source == null || source.Count == 0)
                return paths;

            var path = new List<LivingGeoPoint> { source[0] };
            paths.Add(path);
            LivingGeoPoint previous = source[0];
            for (int i = 1; i < source.Count; i++)
            {
                LivingGeoPoint next = source[i];
                if (Mathf.Abs(next.Longitude - previous.Longitude) > 180f)
                {
                    float unwrappedNext = next.Longitude < previous.Longitude
                        ? next.Longitude + 360f
                        : next.Longitude - 360f;
                    float seam = unwrappedNext > previous.Longitude ? 180f : -180f;
                    float t = Mathf.InverseLerp(previous.Longitude, unwrappedNext, seam);
                    float latitude = Mathf.Lerp(previous.Latitude, next.Latitude, t);
                    path.Add(new LivingGeoPoint(seam, latitude));
                    path = new List<LivingGeoPoint>
                    {
                        new LivingGeoPoint(-seam, latitude),
                        next
                    };
                    paths.Add(path);
                }
                else
                {
                    path.Add(next);
                }
                previous = next;
            }
            return paths;
        }
    }
}
