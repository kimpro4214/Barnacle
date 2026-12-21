using System.Collections.Generic;
using UnityEngine;

namespace Barnacle.Prototypes.Step1
{
    /// <summary>
    /// Generates a watertight stylized low-poly underwater ship hull mesh (tapered bow,
    /// curved hull sides, deep keel belly, transom stern, and rudder) so any ship prefab
    /// has a massive, solid, vibrant red anti-fouling underside to swim beneath and scrape.
    /// Local +Z = bow (forward), Local +Y = up (waterline at Y = 0, keel extends down to -depth).
    /// </summary>
    public static class ShipHullMeshGenerator
    {
        public static Mesh CreateUnderwaterHullMesh(float halfWidth, float depth, float halfLength, string meshName = "UnderwaterShipHull")
        {
            // Longitudinal stations from stern (-1) to bow (+1)
            float[] zStations = { -1.00f, -0.82f, -0.45f, 0.00f, 0.45f, 0.78f, 0.94f, 1.04f };
            float[] widthProfile = { 0.68f, 0.92f, 1.00f, 1.00f, 0.94f, 0.66f, 0.28f, 0.02f };
            float[] depthProfile = { 0.62f, 0.92f, 1.00f, 1.00f, 0.98f, 0.88f, 0.60f, 0.12f };

            // Cross-section profile from port waterline -> port chine -> keel -> starboard chine -> starboard waterline
            // (xFactor, yFactor) where yFactor 0 = waterline, -1 = deepest keel
            Vector2[] section =
            {
                new(-1.00f,  0.04f), // Port waterline rim
                new(-0.96f, -0.42f), // Port upper side
                new(-0.74f, -0.84f), // Port lower chine
                new(-0.34f, -0.98f), // Port keel flat
                new( 0.00f, -1.02f), // Center keel spine
                new( 0.34f, -0.98f), // Starboard keel flat
                new( 0.74f, -0.84f), // Starboard lower chine
                new( 0.96f, -0.42f), // Starboard upper side
                new( 1.00f,  0.04f), // Starboard waterline rim
            };

            int ringCount = zStations.Length;
            int segCount = section.Length;

            Vector3[,] grid = new Vector3[ringCount, segCount];
            for (int r = 0; r < ringCount; r++)
            {
                float z = zStations[r] * halfLength;
                float wScale = widthProfile[r] * halfWidth;
                float dScale = depthProfile[r] * depth;

                for (int s = 0; s < segCount; s++)
                {
                    grid[r, s] = new Vector3(
                        section[s].x * wScale,
                        section[s].y * dScale,
                        z);
                }
            }

            var verts = new List<Vector3>(2048);
            var norms = new List<Vector3>(2048);
            var tris = new List<int>(2048);

            // Hull skin quads (flat-shaded for crisp stylized low-poly look)
            for (int r = 0; r < ringCount - 1; r++)
            {
                for (int s = 0; s < segCount - 1; s++)
                {
                    Vector3 a = grid[r, s];
                    Vector3 b = grid[r, s + 1];
                    Vector3 c = grid[r + 1, s + 1];
                    Vector3 d = grid[r + 1, s];
                    // Winding chosen so normals point OUTWARD / DOWNWARD from the hull belly
                    AddQuad(verts, norms, tris, a, d, c, b);
                }
            }

            // Stern transom cap (r = 0, facing -Z)
            Vector3 sternCenter = new Vector3(0f, -depth * 0.35f, zStations[0] * halfLength);
            for (int s = 0; s < segCount - 1; s++)
            {
                AddTri(verts, norms, tris, grid[0, s], grid[0, s + 1], sternCenter);
            }

            // Top waterline cap (closes hull cleanly under the prefab deck)
            for (int r = 0; r < ringCount - 1; r++)
            {
                Vector3 a = grid[r, 0];
                Vector3 b = grid[r, segCount - 1];
                Vector3 c = grid[r + 1, segCount - 1];
                Vector3 d = grid[r + 1, 0];
                AddQuad(verts, norms, tris, a, b, c, d);
            }

            // Stylized rudder fin at stern
            float rudderZ0 = -halfLength * 0.94f;
            float rudderZ1 = -halfLength * 0.72f;
            float rudderTop = -depth * 0.45f;
            float rudderBot = -depth * 1.05f;
            float rudderHalfT = Mathf.Max(0.14f, halfWidth * 0.055f);
            AddBox(verts, norms, tris,
                new Vector3(0f, (rudderTop + rudderBot) * 0.5f, (rudderZ0 + rudderZ1) * 0.5f),
                new Vector3(rudderHalfT * 2f, rudderTop - rudderBot, rudderZ1 - rudderZ0));

            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddBox(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 center, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3 p000 = center + new Vector3(-h.x, -h.y, -h.z);
            Vector3 p001 = center + new Vector3(-h.x, -h.y,  h.z);
            Vector3 p010 = center + new Vector3(-h.x,  h.y, -h.z);
            Vector3 p011 = center + new Vector3(-h.x,  h.y,  h.z);
            Vector3 p100 = center + new Vector3( h.x, -h.y, -h.z);
            Vector3 p101 = center + new Vector3( h.x, -h.y,  h.z);
            Vector3 p110 = center + new Vector3( h.x,  h.y, -h.z);
            Vector3 p111 = center + new Vector3( h.x,  h.y,  h.z);

            AddQuad(v, n, t, p000, p010, p011, p001); // -X
            AddQuad(v, n, t, p101, p111, p110, p100); // +X
            AddQuad(v, n, t, p000, p001, p101, p100); // -Y
            AddQuad(v, n, t, p010, p110, p111, p011); // +Y
            AddQuad(v, n, t, p100, p110, p010, p000); // -Z
            AddQuad(v, n, t, p001, p011, p111, p101); // +Z
        }

        private static void AddQuad(List<Vector3> verts, List<Vector3> norms, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            AddTri(verts, norms, tris, a, b, c);
            AddTri(verts, norms, tris, a, c, d);
        }

        private static void AddTri(List<Vector3> verts, List<Vector3> norms, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            if (normal.sqrMagnitude < 0.0001f) return;

            int idx = verts.Count;
            verts.Add(a);
            verts.Add(b);
            verts.Add(c);
            norms.Add(normal);
            norms.Add(normal);
            norms.Add(normal);
            tris.Add(idx);
            tris.Add(idx + 1);
            tris.Add(idx + 2);
        }
    }
}
