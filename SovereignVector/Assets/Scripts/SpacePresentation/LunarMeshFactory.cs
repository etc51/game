using System;
using System.Collections.Generic;
using UnityEngine;

namespace SovereignVector.SpacePresentation
{
    /// <summary>
    /// Bounded CPU meshes built once during Initialize. No runtime primitives, sprites,
    /// physics, geometry shaders or random number generator are used.
    /// </summary>
    internal static class LunarMeshFactory
    {
        internal static Mesh CreateQuadXY(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f)
            };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        internal static Mesh CreateQuadXZ(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f),
                new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f)
            };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        internal static Mesh CreateVehicle()
        {
            var builder = new MeshBuilder("SpaceVehicle_AuthorGraphic");
            Color hull = new Color(0.56f, 0.65f, 0.70f, 1f);
            Color lightHull = new Color(0.80f, 0.86f, 0.88f, 1f);
            Color dark = new Color(0.10f, 0.17f, 0.22f, 1f);
            Color panel = new Color(0.10f, 0.38f, 0.48f, 1f);
            Color panelLight = new Color(0.30f, 0.72f, 0.79f, 1f);
            Color ember = new Color(0.94f, 0.64f, 0.29f, 1f);

            builder.AddPolygon(new[]
            {
                new Vector2(-0.11f, -0.20f), new Vector2(0.11f, -0.20f),
                new Vector2(0.15f, 0.08f), new Vector2(0f, 0.30f),
                new Vector2(-0.15f, 0.08f)
            }, hull);
            builder.AddPolygon(new[]
            {
                new Vector2(-0.07f, -0.13f), new Vector2(0.07f, -0.13f),
                new Vector2(0.09f, 0.08f), new Vector2(0f, 0.22f),
                new Vector2(-0.09f, 0.08f)
            }, lightHull);
            builder.AddRect(new Vector2(0f, 0.025f), new Vector2(0.13f, 0.10f), dark);
            builder.AddRect(new Vector2(0f, 0.025f), new Vector2(0.075f, 0.055f), panelLight);

            builder.AddRect(new Vector2(-0.27f, -0.01f), new Vector2(0.26f, 0.22f), dark);
            builder.AddRect(new Vector2(0.27f, -0.01f), new Vector2(0.26f, 0.22f), dark);
            builder.AddRect(new Vector2(-0.27f, -0.01f), new Vector2(0.23f, 0.185f), panel);
            builder.AddRect(new Vector2(0.27f, -0.01f), new Vector2(0.23f, 0.185f), panel);
            for (int i = 0; i < 3; i++)
            {
                float offset = -0.06f + i * 0.06f;
                builder.AddRect(new Vector2(-0.27f, offset), new Vector2(0.23f, 0.009f), panelLight);
                builder.AddRect(new Vector2(0.27f, offset), new Vector2(0.23f, 0.009f), panelLight);
            }
            builder.AddRect(new Vector2(-0.27f, -0.01f), new Vector2(0.009f, 0.185f), panelLight);
            builder.AddRect(new Vector2(0.27f, -0.01f), new Vector2(0.009f, 0.185f), panelLight);

            builder.AddSegment(new Vector2(-0.08f, -0.14f), new Vector2(-0.22f, -0.32f), 0.025f, hull);
            builder.AddSegment(new Vector2(0.08f, -0.14f), new Vector2(0.22f, -0.32f), 0.025f, hull);
            builder.AddSegment(new Vector2(-0.29f, -0.32f), new Vector2(-0.15f, -0.32f), 0.025f, dark);
            builder.AddSegment(new Vector2(0.15f, -0.32f), new Vector2(0.29f, -0.32f), 0.025f, dark);
            builder.AddPolygon(new[]
            {
                new Vector2(-0.06f, -0.19f), new Vector2(0.06f, -0.19f),
                new Vector2(0.025f, -0.38f), new Vector2(0f, -0.43f),
                new Vector2(-0.025f, -0.38f)
            }, ember);
            builder.AddSegment(new Vector2(0f, 0.25f), new Vector2(0f, 0.39f), 0.018f, hull);
            builder.AddRect(new Vector2(0f, 0.39f), new Vector2(0.09f, 0.025f), panelLight);
            return builder.Build();
        }

        internal static Mesh CreateStarfield(int layer, int count)
        {
            var builder = new MeshBuilder("SpaceStarfield_Layer" + layer);
            float extentX = 14f;
            float extentY = 6.4f;
            for (int i = 0; i < count; i++)
            {
                float x = Mathf.Lerp(-extentX, extentX, Hash01(layer, i, 0));
                float y = Mathf.Lerp(-extentY, extentY, Hash01(layer, i, 1));
                float brightness = Mathf.Lerp(0.24f, 0.88f, Hash01(layer, i, 2));
                float rare = Hash01(layer, i, 3);
                float size = Mathf.Lerp(0.018f, 0.052f, Hash01(layer, i, 4));
                if (rare > 0.965f)
                    size *= 1.65f;
                float warmth = Hash01(layer, i, 5);
                Color color = Color.Lerp(
                    new Color(0.58f, 0.76f, 0.88f, brightness),
                    new Color(0.90f, 0.86f, 0.72f, brightness), warmth * 0.32f);
                builder.AddTexturedQuad(new Vector2(x, y), Vector2.one * size, color);
            }
            return builder.Build();
        }

        internal static Mesh CreateRidge(int layer)
        {
            const int segments = 56;
            var vertices = new List<Vector3>((segments + 1) * 2);
            var uv = new List<Vector2>((segments + 1) * 2);
            var triangles = new List<int>(segments * 6);
            float frequency = 1.3f + layer * 0.37f;
            float phase = layer * 1.71f;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float x = Mathf.Lerp(-8.5f, 8.5f, t);
                float ridge = 0.52f + 0.22f * Mathf.Sin(t * Mathf.PI * 2f * frequency + phase)
                    + 0.11f * Mathf.Sin(t * Mathf.PI * 6.2f + phase * 0.7f);
                vertices.Add(new Vector3(x, 0f, -1.5f));
                vertices.Add(new Vector3(x, 0.035f * layer, ridge));
                uv.Add(new Vector2(t * 2f, 0.12f + layer * 0.17f));
                uv.Add(new Vector2(t * 2f, 0.30f + layer * 0.17f));
                if (i == 0)
                    continue;
                int start = i * 2;
                triangles.Add(start - 2); triangles.Add(start - 1); triangles.Add(start);
                triangles.Add(start - 1); triangles.Add(start + 1); triangles.Add(start);
            }
            var mesh = new Mesh { name = "LunarLanding_Ridge" + layer };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        internal static Mesh CreateSoftDiscXZ()
        {
            const int segments = 48;
            var vertices = new List<Vector3>(segments * 2 + 1) { Vector3.zero };
            var uv = new List<Vector2>(segments * 2 + 1) { new Vector2(0.5f, 0.5f) };
            var colors = new List<Color>(segments * 2 + 1) { new Color(1f, 1f, 1f, 0.48f) };
            var triangles = new List<int>(segments * 6);
            for (int ring = 1; ring <= 2; ring++)
            {
                float radius = ring == 1 ? 0.48f : 1f;
                float alpha = ring == 1 ? 0.24f : 0f;
                for (int i = 0; i < segments; i++)
                {
                    float angle = i / (float)segments * Mathf.PI * 2f;
                    vertices.Add(new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
                    uv.Add(new Vector2(0.5f, 0.5f));
                    colors.Add(new Color(1f, 1f, 1f, alpha));
                }
            }
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                triangles.Add(0); triangles.Add(1 + next); triangles.Add(1 + i);
                int inner = 1 + i;
                int innerNext = 1 + next;
                int outer = 1 + segments + i;
                int outerNext = 1 + segments + next;
                triangles.Add(inner); triangles.Add(outerNext); triangles.Add(outer);
                triangles.Add(inner); triangles.Add(innerNext); triangles.Add(outerNext);
            }
            var mesh = new Mesh { name = "LunarLanding_SoftBlob" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float Hash01(int layer, int index, int salt)
        {
            unchecked
            {
                uint value = (uint)(index + 1) * 0x9E3779B1u;
                value ^= (uint)(layer + 11) * 0x85EBCA6Bu;
                value ^= (uint)(salt + 23) * 0xC2B2AE35u;
                value ^= value >> 16;
                value *= 0x7FEB352Du;
                value ^= value >> 15;
                value *= 0x846CA68Bu;
                value ^= value >> 16;
                return (value & 0x00FFFFFFu) / 16777215f;
            }
        }

        private sealed class MeshBuilder
        {
            private readonly string name;
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector2> uv = new List<Vector2>();
            private readonly List<Color> colors = new List<Color>();
            private readonly List<int> triangles = new List<int>();

            internal MeshBuilder(string meshName)
            {
                name = meshName;
            }

            internal void AddRect(Vector2 center, Vector2 size, Color color)
            {
                Vector2 half = size * 0.5f;
                AddPolygon(new[]
                {
                    center + new Vector2(-half.x, -half.y), center + new Vector2(half.x, -half.y),
                    center + new Vector2(half.x, half.y), center + new Vector2(-half.x, half.y)
                }, color);
            }

            internal void AddSegment(Vector2 from, Vector2 to, float width, Color color)
            {
                Vector2 direction = (to - from).normalized;
                Vector2 normal = new Vector2(-direction.y, direction.x) * width * 0.5f;
                AddPolygon(new[] { from - normal, to - normal, to + normal, from + normal }, color);
            }

            internal void AddPolygon(IReadOnlyList<Vector2> points, Color color)
            {
                int start = vertices.Count;
                for (int i = 0; i < points.Count; i++)
                {
                    vertices.Add(new Vector3(points[i].x, points[i].y, 0f));
                    uv.Add(new Vector2(0.5f, 0.5f));
                    colors.Add(color);
                }
                for (int i = 1; i < points.Count - 1; i++)
                {
                    triangles.Add(start); triangles.Add(start + i); triangles.Add(start + i + 1);
                }
            }

            internal void AddTexturedQuad(Vector2 center, Vector2 size, Color color)
            {
                Vector2 half = size * 0.5f;
                int start = vertices.Count;
                vertices.Add(new Vector3(center.x - half.x, center.y - half.y, 0f));
                vertices.Add(new Vector3(center.x + half.x, center.y - half.y, 0f));
                vertices.Add(new Vector3(center.x + half.x, center.y + half.y, 0f));
                vertices.Add(new Vector3(center.x - half.x, center.y + half.y, 0f));
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(1f, 0f));
                uv.Add(new Vector2(1f, 1f)); uv.Add(new Vector2(0f, 1f));
                for (int i = 0; i < 4; i++) colors.Add(color);
                triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
            }

            internal Mesh Build()
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0, true);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
