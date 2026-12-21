using System.Collections.Generic;
using UnityEngine;

namespace Barnacle.Player
{
    /// <summary>
    /// Procedural stylized low-poly 1st-person barnacle scraper tools:
    /// - Rounded Putty-Knife Scraper ("껌칼"): ergonomic wooden handle, brass collar,
    ///   flared flat steel blade with a rounded leading scraping arc!
    /// - Wide Steel Hull Scraper (Tier 1)
    /// - Rotary Wire Brush (Tier 2)
    /// - High-Pressure Hydro-Jet Nozzle (Tier 3)
    /// </summary>
    public static class ScraperMeshGenerator
    {
        public static GameObject CreateRoundedPuttyScraper(Transform parent, Material woodMat, Material metalMat, Material accentMat, float bladeWidth = 0.22f, string name = "RoundedPuttyScraper")
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);

            // 1. Chunky ergonomic low-poly wooden grip handle (along -Z to 0)
            var handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            handle.name = "WoodenHandle";
            handle.transform.SetParent(root.transform, false);
            handle.transform.localPosition = new Vector3(0f, 0f, -0.14f);
            handle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            handle.transform.localScale = new Vector3(0.052f, 0.135f, 0.044f);
            Object.DestroyImmediate(handle.GetComponent<Collider>());
            handle.GetComponent<MeshRenderer>().sharedMaterial = woodMat;

            // 2. Brass/orange ferrule collar gripping the blade
            var collar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            collar.name = "FerruleCollar";
            collar.transform.SetParent(root.transform, false);
            collar.transform.localPosition = new Vector3(0f, 0f, 0.005f);
            collar.transform.localScale = new Vector3(0.068f, 0.024f, 0.045f);
            Object.DestroyImmediate(collar.GetComponent<Collider>());
            collar.GetComponent<MeshRenderer>().sharedMaterial = accentMat;

            // 3. Flared flat metal blade with a ROUNDED leading edge ("껌칼" silhouette!)
            var bladeGo = new GameObject("RoundedMetalBlade");
            bladeGo.transform.SetParent(root.transform, false);
            bladeGo.transform.localPosition = new Vector3(0f, 0f, 0.02f);
            var mf = bladeGo.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildRoundedSpatulaBladeMesh(bladeWidth, bladeLength: 0.24f, thickness: 0.011f);
            var mr = bladeGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = metalMat;

            return root;
        }

        public static GameObject CreateRotaryBrushTool(Transform parent, Material woodMat, Material metalMat, Material bristleMat)
        {
            var root = new GameObject("RotaryWireBrush");
            root.transform.SetParent(parent, false);

            var handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            handle.transform.SetParent(root.transform, false);
            handle.transform.localPosition = new Vector3(0f, 0f, -0.12f);
            handle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            handle.transform.localScale = new Vector3(0.058f, 0.16f, 0.058f);
            Object.DestroyImmediate(handle.GetComponent<Collider>());
            handle.GetComponent<MeshRenderer>().sharedMaterial = woodMat;

            var guard = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            guard.transform.SetParent(root.transform, false);
            guard.transform.localPosition = new Vector3(0f, 0.02f, 0.12f);
            guard.transform.localScale = new Vector3(0.24f, 0.025f, 0.24f);
            Object.DestroyImmediate(guard.GetComponent<Collider>());
            guard.GetComponent<MeshRenderer>().sharedMaterial = metalMat;

            var brushHead = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            brushHead.name = "SpinningBrushDisc";
            brushHead.transform.SetParent(root.transform, false);
            brushHead.transform.localPosition = new Vector3(0f, -0.01f, 0.12f);
            brushHead.transform.localScale = new Vector3(0.22f, 0.032f, 0.22f);
            Object.DestroyImmediate(brushHead.GetComponent<Collider>());
            brushHead.GetComponent<MeshRenderer>().sharedMaterial = bristleMat;

            return root;
        }

        public static GameObject CreateVacuumTool(Transform parent, Material bodyMat, Material metalMat, Material glowMat)
        {
            var root = new GameObject("IndustrialBarnacleVacuum");
            root.transform.SetParent(parent, false);

            var tank = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tank.transform.SetParent(root.transform, false);
            tank.transform.localPosition = new Vector3(0f, -0.02f, -0.04f);
            tank.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            tank.transform.localScale = new Vector3(0.14f, 0.16f, 0.14f);
            Object.DestroyImmediate(tank.GetComponent<Collider>());
            tank.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

            var tube = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tube.transform.SetParent(root.transform, false);
            tube.transform.localPosition = new Vector3(0f, 0.0f, 0.22f);
            tube.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            tube.transform.localScale = new Vector3(0.068f, 0.17f, 0.068f);
            Object.DestroyImmediate(tube.GetComponent<Collider>());
            tube.GetComponent<MeshRenderer>().sharedMaterial = metalMat;

            var funnel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            funnel.transform.SetParent(root.transform, false);
            funnel.transform.localPosition = new Vector3(0f, 0.0f, 0.41f);
            funnel.transform.localScale = new Vector3(0.22f, 0.08f, 0.09f);
            Object.DestroyImmediate(funnel.GetComponent<Collider>());
            funnel.GetComponent<MeshRenderer>().sharedMaterial = glowMat;

            return root;
        }

        public static GameObject CreateBlastCannonTool(Transform parent, Material bodyMat, Material metalMat, Material glowMat)
        {
            var root = new GameObject("CompressedAirBlastCannon");
            root.transform.SetParent(parent, false);

            var housing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            housing.transform.SetParent(root.transform, false);
            housing.transform.localPosition = new Vector3(0f, 0.0f, -0.02f);
            housing.transform.localScale = new Vector3(0.15f, 0.16f, 0.34f);
            Object.DestroyImmediate(housing.GetComponent<Collider>());
            housing.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

            var drum = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            drum.transform.SetParent(root.transform, false);
            drum.transform.localPosition = new Vector3(0f, -0.08f, 0.04f);
            drum.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            drum.transform.localScale = new Vector3(0.14f, 0.09f, 0.14f);
            Object.DestroyImmediate(drum.GetComponent<Collider>());
            drum.GetComponent<MeshRenderer>().sharedMaterial = metalMat;

            var barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrel.transform.SetParent(root.transform, false);
            barrel.transform.localPosition = new Vector3(0f, 0.02f, 0.28f);
            barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            barrel.transform.localScale = new Vector3(0.11f, 0.18f, 0.11f);
            Object.DestroyImmediate(barrel.GetComponent<Collider>());
            barrel.GetComponent<MeshRenderer>().sharedMaterial = metalMat;

            var muzzle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.02f, 0.46f);
            muzzle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            muzzle.transform.localScale = new Vector3(0.135f, 0.035f, 0.135f);
            Object.DestroyImmediate(muzzle.GetComponent<Collider>());
            muzzle.GetComponent<MeshRenderer>().sharedMaterial = glowMat;

            return root;
        }

        public static GameObject CreateWaterJetTool(Transform parent, Material bodyMat, Material metalMat, Material glowMat)
        {
            var root = new GameObject("HydroJetCannon");
            root.transform.SetParent(parent, false);

            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0f, -0.04f);
            body.transform.localScale = new Vector3(0.11f, 0.12f, 0.30f);
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

            var barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrel.transform.SetParent(root.transform, false);
            barrel.transform.localPosition = new Vector3(0f, 0.01f, 0.22f);
            barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            barrel.transform.localScale = new Vector3(0.052f, 0.18f, 0.052f);
            Object.DestroyImmediate(barrel.GetComponent<Collider>());
            barrel.GetComponent<MeshRenderer>().sharedMaterial = metalMat;

            var nozzleTip = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            nozzleTip.transform.SetParent(root.transform, false);
            nozzleTip.transform.localPosition = new Vector3(0f, 0.01f, 0.41f);
            nozzleTip.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            nozzleTip.transform.localScale = new Vector3(0.072f, 0.03f, 0.072f);
            Object.DestroyImmediate(nozzleTip.GetComponent<Collider>());
            nozzleTip.GetComponent<MeshRenderer>().sharedMaterial = glowMat;

            return root;
        }

        /// <summary>
        /// Builds a flat-shaded flared spatula / putty-knife blade with a smooth rounded front arc
        /// and beveled leading scraping edge (classic "껌칼" shape).
        /// </summary>
        private static Mesh BuildRoundedSpatulaBladeMesh(float width, float bladeLength, float thickness)
        {
            const int arcSegs = 8;
            float halfNeck = width * 0.18f;
            float halfW = width * 0.50f;
            float straightZ = bladeLength * 0.62f;
            float arcRadiusZ = bladeLength * 0.38f;
            float halfT = thickness * 0.5f;

            // Outline polygon in XZ plane (CCW when viewed from +Y)
            var outline = new List<Vector2>(arcSegs + 4)
            {
                new(-halfNeck, 0f),
                new( halfNeck, 0f),
                new( halfW, straightZ)
            };

            // Rounded leading arc from right (+halfW) through tip (0, bladeLength) to left (-halfW)
            for (int i = 1; i < arcSegs; i++)
            {
                float ang = (i / (float)arcSegs) * Mathf.PI; // 0 -> PI
                float x = Mathf.Cos(ang) * halfW;
                float z = straightZ + Mathf.Sin(ang) * arcRadiusZ;
                outline.Add(new Vector2(x, z));
            }
            outline.Add(new Vector2(-halfW, straightZ));

            int count = outline.Count;
            var verts = new List<Vector3>(count * 12);
            var norms = new List<Vector3>(count * 12);
            var tris = new List<int>(count * 12);

            Vector3 topCenter = new Vector3(0f, halfT, bladeLength * 0.5f);
            Vector3 botCenter = new Vector3(0f, -halfT, bladeLength * 0.5f);

            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                Vector2 p0 = outline[i];
                Vector2 p1 = outline[next];

                // Taper thickness at the sharp front arc edge!
                float t0 = p0.y > straightZ * 0.9f ? halfT * 0.28f : halfT;
                float t1 = p1.y > straightZ * 0.9f ? halfT * 0.28f : halfT;

                Vector3 top0 = new Vector3(p0.x, t0, p0.y);
                Vector3 top1 = new Vector3(p1.x, t1, p1.y);
                Vector3 bot0 = new Vector3(p0.x, -t0, p0.y);
                Vector3 bot1 = new Vector3(p1.x, -t1, p1.y);

                // Top face
                AddTri(verts, norms, tris, topCenter, top1, top0, Vector3.up);
                // Bottom face
                AddTri(verts, norms, tris, botCenter, bot0, bot1, Vector3.down);
                // Side edge bevel
                Vector3 edgeOut = new Vector3(p0.x + p1.x, 0f, (p0.y + p1.y) - bladeLength).normalized;
                AddTri(verts, norms, tris, top0, top1, bot1, edgeOut);
                AddTri(verts, norms, tris, top0, bot1, bot0, edgeOut);
            }

            var mesh = new Mesh { name = "RoundedScraperBlade" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddTri(List<Vector3> verts, List<Vector3> norms, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, Vector3 desired)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-8f) return;
            n.Normalize();
            if (Vector3.Dot(n, desired) < 0f)
            {
                (b, c) = (c, b);
                n = -n;
            }
            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            norms.Add(n); norms.Add(n); norms.Add(n);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        }
    }
}
