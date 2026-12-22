using System.Collections.Generic;
using UnityEngine;

namespace Barnacle.Barnacles
{
    /// <summary>
    /// Builds a tactile, hyper-dense low-poly 4-volcano fused barnacle micro-cluster mesh!
    /// Each single GPU-instanced unit renders 1 chunky main barnacle volcano + 3 tightly nestled
    /// baby/medium barnacles on a shared calcified crust pad, creating authentic "자글자글한"
    /// edge-to-edge cobblestone barnacle carpets at 60+ FPS.
    /// </summary>
    public static class BarnacleMeshGenerator
    {
        public static Mesh CreateLowPolyBarnacleMesh(bool distant = false)
        {
            var verts = new List<Vector3>(380);
            var norms = new List<Vector3>(380);
            var cols = new List<Color>(380);
            var tris = new List<int>(480);

            // 1. Main central chunky acorn barnacle volcano
            AppendVolcano(verts, norms, cols, tris,
                offset: Vector3.zero,
                tiltEuler: new Vector3(4f, 0f, -3f),
                baseRadius: distant ? .76f : .56f,
                topRadius: 0.28f,
                height: 0.54f,
                sides: 7,
                shadeMul: 1.0f);

            if (!distant)
            {
                // 2. Three tightly fused satellite barnacles hugging the base (shoulder-to-shoulder cobblestone cluster!)
                AppendVolcano(verts, norms, cols, tris,
                    offset: new Vector3(0.46f, -0.02f, 0.22f),
                    tiltEuler: new Vector3(8f, 25f, -14f),
                    baseRadius: 0.36f,
                    topRadius: 0.17f,
                    height: 0.37f,
                    sides: 6,
                    shadeMul: 0.94f);

                AppendVolcano(verts, norms, cols, tris,
                    offset: new Vector3(-0.42f, -0.02f, 0.30f),
                    tiltEuler: new Vector3(-10f, 110f, 12f),
                    baseRadius: 0.33f,
                    topRadius: 0.15f,
                    height: 0.32f,
                    sides: 6,
                    shadeMul: 0.90f);

                AppendVolcano(verts, norms, cols, tris,
                    offset: new Vector3(-0.10f, -0.02f, -0.46f),
                    tiltEuler: new Vector3(-12f, -45f, -6f),
                    baseRadius: 0.38f,
                    topRadius: 0.19f,
                    height: 0.40f,
                    sides: 6,
                    shadeMul: 0.96f);
            }
            // 3. Thin pale calcified base crust skirt underneath so neighboring clusters fuse seamlessly
            AppendCrustPad(verts, norms, cols, tris, radius: 0.88f, height: 0.08f, sides: 8);

            var mesh = new Mesh { name = "LowPolyBarnacleClusterMesh" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AppendVolcano(
            List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<int> tris,
            Vector3 offset, Vector3 tiltEuler, float baseRadius, float topRadius, float height, int sides, float shadeMul)
        {
            Quaternion rot = Quaternion.Euler(tiltEuler);
            Vector3[] baseRing = new Vector3[sides];
            Vector3[] midRing = new Vector3[sides];
            Vector3[] topRing = new Vector3[sides];
            Vector3[] innerRing = new Vector3[sides];

            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                float cos = Mathf.Cos(a);
                float sin = Mathf.Sin(a);
                float rib = (i % 2 == 0) ? 1.07f : 0.93f;

                baseRing[i] = offset + rot * new Vector3(cos * baseRadius * rib, 0f, sin * baseRadius * rib);
                midRing[i] = offset + rot * new Vector3(cos * Mathf.Lerp(baseRadius, topRadius, 0.48f) * rib, height * 0.50f, sin * Mathf.Lerp(baseRadius, topRadius, 0.48f) * rib);
                topRing[i] = offset + rot * new Vector3(cos * topRadius * rib, height, sin * topRadius * rib);
                innerRing[i] = offset + rot * new Vector3(cos * topRadius * 0.56f, height * 0.88f, sin * topRadius * 0.56f);
            }

            Vector3 cavityCenter = offset + rot * new Vector3(0f, height * 0.42f, 0f);
            Color baseCol = new Color(0.84f, 0.82f, 0.76f, 1f) * shadeMul;
            Color midCol = new Color(0.95f, 0.94f, 0.90f, 1f) * shadeMul;
            Color rimCol = new Color(1.00f, 0.99f, 0.95f, 1f) * shadeMul;
            Color cavityCol = new Color(0.22f, 0.24f, 0.27f, 1f);

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                AddFlatQuad(verts, norms, cols, tris, baseRing[i], baseRing[next], midRing[next], midRing[i], baseCol, midCol);
                AddFlatQuad(verts, norms, cols, tris, midRing[i], midRing[next], topRing[next], topRing[i], midCol, rimCol);
                AddFlatQuad(verts, norms, cols, tris, topRing[i], topRing[next], innerRing[next], innerRing[i], rimCol, cavityCol);
                AddFlatTri(verts, norms, cols, tris, innerRing[i], innerRing[next], cavityCenter, cavityCol, cavityCol, cavityCol);
            }
        }

        private static void AppendCrustPad(List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<int> tris, float radius, float height, int sides)
        {
            Vector3 centerTop = new Vector3(0f, height, 0f);
            Color padCol = new Color(0.82f, 0.80f, 0.73f, 1f);
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = (next / (float)sides) * Mathf.PI * 2f;
                float r0 = radius * ((i % 2 == 0) ? 1.04f : 0.90f);
                float r1 = radius * ((next % 2 == 0) ? 1.04f : 0.90f);
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * r0, 0.01f, Mathf.Sin(a0) * r0);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * r1, 0.01f, Mathf.Sin(a1) * r1);
                AddFlatTri(verts, norms, cols, tris, centerTop, p1, p0, padCol, padCol, padCol);
            }
        }

        private static void AddFlatQuad(
            List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color colBot, Color colTop)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
            cols.Add(colBot); cols.Add(colBot); cols.Add(colTop); cols.Add(colTop);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 1);
            tris.Add(idx); tris.Add(idx + 3); tris.Add(idx + 2);
        }

        private static void AddFlatTri(
            List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            norms.Add(n); norms.Add(n); norms.Add(n);
            cols.Add(ca); cols.Add(cb); cols.Add(cc);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        }
    }
}
