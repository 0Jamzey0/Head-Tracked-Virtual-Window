using System.Collections.Generic;
using UnityEngine;

namespace VirtualWindow
{
    /// <summary>Builds shapes that Unity does not offer, by listing corner points and triangles.</summary>
    public static class MeshFactory
    {
        /// <summary>A ring (doughnut). R = ring radius, r = tube radius.</summary>
        public static Mesh Torus(float R, float r, int around = 40, int tube = 16)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var tri = new List<int>();
            for (int i = 0; i <= around; i++)
                for (int j = 0; j <= tube; j++)
                {
                    float a = i * 2 * Mathf.PI / around, b = j * 2 * Mathf.PI / tube;
                    Vector3 outward = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                    Vector3 normal = outward * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                    v.Add(outward * R + normal * r);
                    n.Add(normal);
                    if (i == around || j == tube) continue;
                    int k = i * (tube + 1) + j;
                    tri.AddRange(new[] { k, k + tube + 1, k + 1, k + 1, k + tube + 1, k + tube + 2 });
                }
            return Finish(v, n, tri);
        }

        /// <summary>A cone standing on y = 0. With 4 sides it becomes a pyramid (used for roofs).</summary>
        public static Mesh Cone(float radius, float height, int sides = 20)
        {
            var v = new List<Vector3>();
            var tri = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float a = (i + 0.5f) * 2 * Mathf.PI / sides, b = (i + 1.5f) * 2 * Mathf.PI / sides;
                Vector3 p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius;
                Vector3 q = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * radius;
                int k = v.Count;
                v.AddRange(new[] { p, new Vector3(0, height, 0), q });       // one slanted side
                tri.AddRange(new[] { k, k + 1, k + 2 });
            }
            return Finish(v, null, tri);
        }

        static Mesh Finish(List<Vector3> v, List<Vector3> n, List<int> tri)
        {
            var m = new Mesh();
            m.SetVertices(v);
            m.SetTriangles(tri, 0);
            if (n != null) m.SetNormals(n); else m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
