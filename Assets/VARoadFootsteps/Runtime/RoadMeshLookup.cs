using System;
using System.Collections.Generic;
using UnityEngine;

namespace VARoadFootsteps
{
    // Look up the visual road directly. No new colliders or physics layers are needed.
    public sealed class RoadMeshLookup
    {
        private readonly Vector3[] vertices;
        private readonly int[] triangles;
        private readonly Dictionary<int, List<int>> cells = new Dictionary<int, List<int>>();
        private readonly float minX, minZ, maxX, maxZ, cellSize;
        private const int Resolution = 128;

        public RoadMeshLookup(Vector3[] points, int[] indices)
        {
            if (points == null || points.Length == 0 || indices == null || indices.Length % 3 != 0)
                throw new ArgumentException("The dirt-road mesh has no valid triangles.");
            vertices = points;
            triangles = indices;
            minX = maxX = points[0].x;
            minZ = maxZ = points[0].z;
            foreach (Vector3 point in points)
            {
                minX = Mathf.Min(minX, point.x); maxX = Mathf.Max(maxX, point.x);
                minZ = Mathf.Min(minZ, point.z); maxZ = Mathf.Max(maxZ, point.z);
            }
            cellSize = Mathf.Max(0.01f, Mathf.Max(maxX - minX, maxZ - minZ) / Resolution);
            for (int i = 0; i < indices.Length; i += 3)
            {
                for (int j = 0; j < 3; j++)
                    if (indices[i + j] < 0 || indices[i + j] >= points.Length)
                        throw new ArgumentException("The dirt-road mesh contains an invalid vertex index.");
                Vector3 a = points[indices[i]], b = points[indices[i + 1]], c = points[indices[i + 2]];
                int left = Cell(Mathf.Min(a.x, Mathf.Min(b.x, c.x)), minX);
                int right = Cell(Mathf.Max(a.x, Mathf.Max(b.x, c.x)), minX);
                int bottom = Cell(Mathf.Min(a.z, Mathf.Min(b.z, c.z)), minZ);
                int top = Cell(Mathf.Max(a.z, Mathf.Max(b.z, c.z)), minZ);
                for (int z = bottom; z <= top; z++)
                    for (int x = left; x <= right; x++)
                    {
                        int key = x + z * (Resolution + 1);
                        if (!cells.TryGetValue(key, out List<int> list))
                        {
                            list = new List<int>();
                            cells.Add(key, list);
                        }
                        list.Add(i);
                    }
            }
        }

        private int Cell(float value, float minimum)
        {
            return Mathf.Clamp(Mathf.FloorToInt((value - minimum) / cellSize), 0, Resolution);
        }

        public bool TryGetHeight(Vector3 point, out float height)
        {
            height = 0f;
            if (point.x < minX || point.x > maxX || point.z < minZ || point.z > maxZ) return false;
            int key = Cell(point.x, minX) + Cell(point.z, minZ) * (Resolution + 1);
            if (!cells.TryGetValue(key, out List<int> list)) return false;
            float closest = float.PositiveInfinity;
            bool found = false;
            foreach (int i in list)
            {
                Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                if (!TriangleHeight(point, a, b, c, out float candidate)) continue;
                float distance = Mathf.Abs(point.y - candidate);
                if (distance >= closest) continue;
                closest = distance;
                height = candidate;
                found = true;
            }
            return found;
        }

        public static bool TriangleHeight(Vector3 point, Vector3 a, Vector3 b, Vector3 c, out float height)
        {
            height = 0f;
            float bx = b.x - a.x, bz = b.z - a.z, cx = c.x - a.x, cz = c.z - a.z;
            float determinant = bx * cz - cx * bz;
            if (Mathf.Abs(determinant) < 0.000001f) return false;
            float px = point.x - a.x, pz = point.z - a.z;
            float u = (px * cz - cx * pz) / determinant;
            float v = (bx * pz - px * bz) / determinant;
            if (u < -0.00001f || v < -0.00001f || u + v > 1.00001f) return false;
            height = a.y + u * (b.y - a.y) + v * (c.y - a.y);
            return true;
        }
    }
}
