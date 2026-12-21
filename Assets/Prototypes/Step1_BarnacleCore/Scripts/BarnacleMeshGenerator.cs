using System.Collections.Generic;
using UnityEngine;

namespace Barnacle.Prototypes.Step1
{
    /// <summary>
    /// Generates a flat-shaded stylized low-poly acorn barnacle mesh (~54 triangles).
    /// Local +Y points outward along the attachment surface normal.
    /// Vertex colors darken the inner crater for crisp silhouette readability.
    /// </summary>
    public static class BarnacleMeshGenerator
    {
        public static Mesh CreateLowPolyBarnacleMesh()
        {
            const int sides = 6;
            const float baseRadius = 0.50f;
            const float topRadius = 0.25f;
            const float innerRadius = 0.14f;
            const float height = 0.44f;
            const float craterDepth = 0.26f;

            var verts = new List<Vector3>(sides * 18);
            var norms = new List<Vector3>(sides * 18);
            var colors = new List<Color>(sides * 18);
            var tris = new List<int>(sides * 18);

            Vector3[] baseRing = new Vector3[sides];
            Vector3[] topRing = new Vector3[sides];
            Vector3[] innerRing = new Vector3[sides];

            for (int i = 0; i < sides; i++)
            {
                float angle = (i / (float)sides) * Mathf.PI * 2f;
                // Slight organic irregularity on alternating ribs
                float ribScale = (i % 2 == 0) ? 1.07f : 0.94f;
                float c = Mathf.Cos(angle);
                float s = Mathf.Sin(angle);

                baseRing[i] = new Vector3(c * baseRadius * ribScale, 0f, s * baseRadius * ribScale);
                topRing[i] = new Vector3(c * topRadius * ribScale, height * ((i % 2 == 0) ? 1.04f : 0.96f), s * topRadius * ribScale);
                innerRing[i] = new Vector3(c * innerRadius, craterDepth, s * innerRadius);
            }

            Vector3 craterCenter = new Vector3(0f, craterDepth * 0.72f, 0f);

            Color outerBaseColor = new Color(0.82f, 0.82f, 0.80f, 1f);
            Color outerTopColor = new Color(1.00f, 1.00f, 0.98f, 1f);
            Color rimColor = new Color(0.65f, 0.63f, 0.62f, 1f);
            Color craterDarkColor = new Color(0.22f, 0.18f, 0.20f, 1f);

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;

                // Outer sloped wall quad (2 flat-shaded triangles)
                AddQuad(verts, norms, colors, tris,
                    baseRing[i], baseRing[next], topRing[next], topRing[i],
                    outerBaseColor, outerBaseColor, outerTopColor, outerTopColor);

                // Inner crater rim quad
                AddQuad(verts, norms, colors, tris,
                    topRing[i], topRing[next], innerRing[next], innerRing[i],
                    rimColor, rimColor, craterDarkColor, craterDarkColor);

                // Inner crater bottom triangle
                AddTri(verts, norms, colors, tris,
                    innerRing[i], innerRing[next], craterCenter,
                    craterDarkColor, craterDarkColor, craterDarkColor);
            }

            var mesh = new Mesh
            {
                name = "BarnacleLowPolyMesh"
            };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddQuad(
            List<Vector3> verts, List<Vector3> norms, List<Color> colors, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d,
            Color ca, Color cb, Color cc, Color cd)
        {
            AddTri(verts, norms, colors, tris, a, c, b, ca, cc, cb);
            AddTri(verts, norms, colors, tris, a, d, c, ca, cd, cc);
        }

        private static void AddTri(
            List<Vector3> verts, List<Vector3> norms, List<Color> colors, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c,
            Color ca, Color cb, Color cc)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            int idx = verts.Count;

            verts.Add(a);
            verts.Add(b);
            verts.Add(c);

            norms.Add(normal);
            norms.Add(normal);
            norms.Add(normal);

            colors.Add(ca);
            colors.Add(cb);
            colors.Add(cc);

            tris.Add(idx);
            tris.Add(idx + 1);
            tris.Add(idx + 2);
        }
    }
}
