using System.Collections.Generic;
using UnityEngine;

namespace RUSH.Enemies.Threats
{
    public static class MonsterMeshes
    {
        public static Mesh Sphere()
        {
            const int bands = 8;
            var profile = new Vector2[bands + 1];
            for (int i = 0; i <= bands; i++)
            {
                float angle = Mathf.PI * (i / (float)bands - 0.5f);
                profile[i] = new Vector2(i == 0 || i == bands ? 0f : Mathf.Cos(angle), Mathf.Sin(angle));
            }

            return Revolve("Threat sphere", profile, 12);
        }

        public static Mesh Limb(float tipRadius)
        {
            tipRadius = Mathf.Clamp(tipRadius, 0.01f, 1f);
            return Revolve("Threat tapered segment", new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0.86f, 0f),
                new Vector2(1f, 0.09f),
                new Vector2(Mathf.Lerp(1f, tipRadius, 0.42f), 0.52f),
                new Vector2(tipRadius, 0.95f),
                new Vector2(tipRadius * 0.75f, 1f),
                new Vector2(0f, 1f)
            }, 8);
        }

        public static Mesh CurvedBone(Vector3 start, Vector3 control, Vector3 tip, float radius, bool ridged)
        {
            const int sides = 9;
            int rings = ridged ? 24 : 8;
            var vertices = new List<Vector3>(rings * sides + 2);
            var triangles = new List<int>(rings * sides * 6);
            Vector3 tangent = (control - start).normalized;
            Vector3 normal = Vector3.Cross(tangent, tip - start).normalized;
            if (normal.sqrMagnitude < 0.5f)
                normal = Vector3.Cross(tangent, Mathf.Abs(tangent.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            for (int i = 0; i < rings; i++)
            {
                float t = (float)i / rings;
                Vector3 a = Vector3.Lerp(start, control, t);
                Vector3 b = Vector3.Lerp(control, tip, t);
                Vector3 center = Vector3.Lerp(a, b, t);
                Vector3 next = (b - a).normalized;
                normal = Quaternion.FromToRotation(tangent, next) * normal;
                tangent = next;
                Vector3 lateral = Vector3.Cross(tangent, normal);
                float width = radius * Mathf.Pow(1 - t, 0.74f);
                if (ridged && i % 3 == 1)
                    width *= 1.13f;
                for (int j = 0; j < sides; j++)
                {
                    float angle = j * (Mathf.PI * 2 / sides);
                    vertices.Add(center + width * (Mathf.Cos(angle) * normal + Mathf.Sin(angle) * lateral));
                    if (i == 0)
                        continue;

                    int u = (i - 1) * sides + j;
                    int v = (i - 1) * sides + (j + 1) % sides;
                    Triangle(triangles, u, v, v + sides);
                    Triangle(triangles, u, v + sides, u + sides);
                }
            }

            int cap = vertices.Count;
            vertices.Add(start);
            vertices.Add(tip);
            int last = cap - sides;
            for (int j = 0; j < sides; j++)
            {
                int k = (j + 1) % sides;
                Triangle(triangles, cap, k, j);
                Triangle(triangles, last + j, last + k, cap + 1);
            }

            return Finish("Threat curved bone", vertices, triangles);
        }

        private static Mesh Revolve(string label, Vector2[] profile, int sides)
        {
            var vertices = new List<Vector3>(profile.Length * sides);
            var triangles = new List<int>(profile.Length * sides * 6);
            int previous = -1;
            bool previousPole = false;
            for (int row = 0; row < profile.Length; row++)
            {
                Vector2 point = profile[row];
                int current = vertices.Count;
                bool pole = point.x <= 0.00001f;
                int count = pole ? 1 : sides;
                for (int i = 0; i < count; i++)
                {
                    float angle = Mathf.PI * 2f * i / sides;
                    vertices.Add(new Vector3(point.x * Mathf.Cos(angle), point.y, point.x * Mathf.Sin(angle)));
                }

                if (previous >= 0)
                {
                    for (int i = 0; i < sides; i++)
                    {
                        int next = (i + 1) % sides;
                        int a = previousPole ? previous : previous + i;
                        int b = previousPole ? previous : previous + next;
                        int c = pole ? current : current + i;
                        int d = pole ? current : current + next;
                        if (!previousPole)
                            Triangle(triangles, a, c, b);
                        if (!pole)
                            Triangle(triangles, b, c, d);
                    }
                }

                previous = current;
                previousPole = pole;
            }

            return Finish(label, vertices, triangles);
        }

        public static Mesh Plate()
        {
            Vector2[] edge =
            {
                new(0f, 1f), new(-0.69f, 0.88f), new(-1f, 0.44f), new(-0.92f, -0.12f),
                new(-0.55f, -0.62f), new(0f, -1f), new(0.55f, -0.62f), new(0.92f, -0.12f),
                new(1f, 0.44f), new(0.69f, 0.88f)
            };
            var vertices = new List<Vector3>(edge.Length * 12);
            var triangles = new List<int>(edge.Length * 12);
            Vector3 crown = new(0f, 0.12f, 1f);
            Vector3 back = new(0f, 0f, -0.65f);
            for (int i = 0; i < edge.Length; i++)
            {
                Vector2 a = edge[i];
                Vector2 b = edge[(i + 1) % edge.Length];
                Vector3 frontA = new(a.x, a.y, 0.14f);
                Vector3 frontB = new(b.x, b.y, 0.14f);
                Vector3 backA = new(a.x * 0.91f, a.y * 0.91f, -0.48f);
                Vector3 backB = new(b.x * 0.91f, b.y * 0.91f, -0.48f);
                Facet(vertices, triangles, crown, frontA, frontB);
                Facet(vertices, triangles, back, backB, backA);
                Facet(vertices, triangles, backA, backB, frontB);
                Facet(vertices, triangles, backA, frontB, frontA);
            }

            return Finish("Threat keeled plate", vertices, triangles);
        }

        private static void Facet(List<Vector3> vertices, List<int> indices, Vector3 a, Vector3 b, Vector3 c)
        {
            int start = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            Triangle(indices, start, start + 1, start + 2);
        }

        private static void Triangle(List<int> indices, int a, int b, int c)
        {
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        private static Mesh Finish(string label, List<Vector3> vertices, List<int> indices)
        {
            var mesh = new Mesh { name = label, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
