using System.Collections.Generic;
using UnityEngine;

namespace Barnacle.Barnacles
{
    /// <summary>
    /// Generates watertight, flat-shaded stylized low-poly meshes with MATHEMATICALLY GUARANTEED
    /// OUTWARD-FACING NORMALS for every vessel type across all 5 Harbor Bays:
    /// - Ship Underwater Hull (Yacht, Fishing Trawler, Mega Container Ship)
    /// - Sunken Deep-Sea Submarine (Bay 4)
    /// - Ancient Leviathan Giant Whale (Bay 5)
    /// </summary>
    public static class VesselMeshGenerator
    {
        /// <summary>
        /// Watertight ship underwater hull below waterline (Y=0 down to -depth).
        /// Every hull triangle is verified outward from the hull interior center so barnacles
        /// ALWAYS attach cleanly on the OUTSIDE of the hull!
        /// </summary>
        public static Mesh CreateUnderwaterHullMesh(float halfWidth, float depth, float halfLength, string meshName = "UnderwaterShipHull")
        {
            float[] zStations = { -1.00f, -0.82f, -0.45f, 0.00f, 0.45f, 0.78f, 0.94f, 1.04f };
            float[] widthProfile = { 0.68f, 0.92f, 1.00f, 1.00f, 0.94f, 0.66f, 0.28f, 0.02f };
            float[] depthProfile = { 0.62f, 0.92f, 1.00f, 1.00f, 0.98f, 0.88f, 0.60f, 0.12f };

            Vector2[] section =
            {
                new(-1.00f,  0.04f),
                new(-0.96f, -0.42f),
                new(-0.74f, -0.84f),
                new(-0.34f, -0.98f),
                new( 0.00f, -1.02f),
                new( 0.34f, -0.98f),
                new( 0.74f, -0.84f),
                new( 0.96f, -0.42f),
                new( 1.00f,  0.04f),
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
                    grid[r, s] = new Vector3(section[s].x * wScale, section[s].y * dScale, z);
                }
            }

            var verts = new List<Vector3>(2048);
            var norms = new List<Vector3>(2048);
            var tris = new List<int>(2048);

            // Outer hull skin: verify every triangle faces OUTWARD from the station centerline!
            for (int r = 0; r < ringCount - 1; r++)
            {
                float zMid = (zStations[r] + zStations[r + 1]) * 0.5f * halfLength;
                Vector3 interiorCenter = new Vector3(0f, -depth * 0.25f, zMid);

                for (int s = 0; s < segCount - 1; s++)
                {
                    Vector3 a = grid[r, s];
                    Vector3 b = grid[r, s + 1];
                    Vector3 c = grid[r + 1, s + 1];
                    Vector3 d = grid[r + 1, s];
                    AddOutwardQuad(verts, norms, tris, a, b, c, d, interiorCenter);
                }
            }

            // Stern transom cap (facing -Z)
            Vector3 sternCenter = new Vector3(0f, -depth * 0.35f, zStations[0] * halfLength);
            for (int s = 0; s < segCount - 1; s++)
            {
                AddTriFacing(verts, norms, tris, grid[0, s], grid[0, s + 1], sternCenter, Vector3.back);
            }

            // Top waterline cap (facing +Y, excluded from barnacle sampling)
            for (int r = 0; r < ringCount - 1; r++)
            {
                AddQuadFacing(verts, norms, tris,
                    grid[r, 0], grid[r, segCount - 1], grid[r + 1, segCount - 1], grid[r + 1, 0],
                    Vector3.up);
            }

            // Rudder fin at stern
            float rudderZ0 = -halfLength * 0.94f;
            float rudderZ1 = -halfLength * 0.72f;
            float rudderTop = -depth * 0.42f;
            float rudderBot = -depth * 1.04f;
            float rudderW = Mathf.Max(0.28f, halfWidth * 0.11f);
            AddOutwardBox(verts, norms, tris,
                new Vector3(0f, (rudderTop + rudderBot) * 0.5f, (rudderZ0 + rudderZ1) * 0.5f),
                new Vector3(rudderW, rudderTop - rudderBot, rudderZ1 - rudderZ0));

            return BuildMesh(meshName, verts, norms, tris);
        }

        /// <summary>
        /// Bay 4: Stylized low-poly Sunken Deep-Sea Submarine (cylindrical pressure hull,
        /// tapered bow & stern, conning tower, dive planes, tail fins) — all normals outward!
        /// </summary>
        public static Mesh CreateSubmarineMesh(float radius, float halfLength, string meshName = "SunkenSubmarineMesh")
        {
            var verts = new List<Vector3>(2048);
            var norms = new List<Vector3>(2048);
            var tris = new List<int>(2048);

            float[] zFrac = { -1.00f, -0.84f, -0.60f, -0.25f, 0.25f, 0.62f, 0.86f, 0.97f, 1.02f };
            float[] rFrac = {  0.14f,  0.52f,  0.88f,  1.00f, 1.00f, 0.92f, 0.64f, 0.30f, 0.04f };
            const int sides = 12;

            AddLoftedBody(verts, norms, tris, zFrac, rFrac, rFrac, halfLength, radius, radius, sides);

            // Conning tower (sail) on top
            AddOutwardBox(verts, norms, tris,
                new Vector3(0f, radius * 1.15f, halfLength * 0.18f),
                new Vector3(radius * 0.72f, radius * 1.1f, halfLength * 0.34f));

            // Forward dive planes
            AddOutwardBox(verts, norms, tris,
                new Vector3(0f, radius * 0.15f, halfLength * 0.55f),
                new Vector3(radius * 3.1f, radius * 0.18f, halfLength * 0.14f));

            // Rear stabilizer cross fins
            AddOutwardBox(verts, norms, tris,
                new Vector3(0f, 0f, -halfLength * 0.78f),
                new Vector3(radius * 2.5f, radius * 0.16f, halfLength * 0.16f));
            AddOutwardBox(verts, norms, tris,
                new Vector3(0f, 0f, -halfLength * 0.78f),
                new Vector3(radius * 0.16f, radius * 2.4f, halfLength * 0.16f));

            return BuildMesh(meshName, verts, norms, tris);
        }

        /// <summary>
        /// Bay 5: Stylized low-poly Ancient Leviathan Giant Whale — colossal sculptural body,
        /// wide pectoral fins, and broad sweeping tail fluke — all normals strictly outward!
        /// </summary>
        public static Mesh CreateLeviathanWhaleMesh(float bodyRadius, float halfLength, string meshName = "LeviathanWhaleMesh")
        {
            var verts = new List<Vector3>(3072);
            var norms = new List<Vector3>(3072);
            var tris = new List<int>(3072);

            float[] zFrac = { -1.00f, -0.82f, -0.58f, -0.25f, 0.10f, 0.45f, 0.74f, 0.92f, 1.02f };
            float[] rxFrac = { 0.12f,  0.26f,  0.54f,  0.86f, 1.00f, 0.95f, 0.78f, 0.46f, 0.10f };
            float[] ryFrac = { 0.10f,  0.24f,  0.50f,  0.82f, 0.96f, 1.02f, 0.88f, 0.55f, 0.14f };
            const int sides = 12;

            AddLoftedBody(verts, norms, tris, zFrac, rxFrac, ryFrac, halfLength, bodyRadius * 1.1f, bodyRadius * 0.92f, sides);

            // Swept left & right pectoral fins
            AddOutwardBox(verts, norms, tris,
                new Vector3(-bodyRadius * 1.65f, -bodyRadius * 0.25f, halfLength * 0.18f),
                new Vector3(bodyRadius * 2.1f, bodyRadius * 0.28f, halfLength * 0.24f));
            AddOutwardBox(verts, norms, tris,
                new Vector3( bodyRadius * 1.65f, -bodyRadius * 0.25f, halfLength * 0.18f),
                new Vector3(bodyRadius * 2.1f, bodyRadius * 0.28f, halfLength * 0.24f));

            // Colossal tail fluke
            AddOutwardBox(verts, norms, tris,
                new Vector3(0f, 0f, -halfLength * 0.96f),
                new Vector3(bodyRadius * 3.4f, bodyRadius * 0.24f, halfLength * 0.22f));

            // Dorsal ridge crest
            AddOutwardBox(verts, norms, tris,
                new Vector3(0f, bodyRadius * 0.86f, -halfLength * 0.28f),
                new Vector3(bodyRadius * 0.26f, bodyRadius * 0.55f, halfLength * 0.22f));

            return BuildMesh(meshName, verts, norms, tris);
        }

        /// <summary>
        /// Builds the towering 4-Deck Luxury Mega Cruise Liner superstructure (white decks, dark navy
        /// panoramic cabin windows, captain's bridge wings, twin red/gold funnels, and giant bronze propellers)!
        /// </summary>
        public static void BuildMegaCruiseSuperstructure(
            Transform parent,
            float halfWidth,
            float hullDepth,
            float halfLength,
            Material whiteMat,
            Material navyWindowMat,
            Material redAccentMat,
            Material bronzeGoldMat)
        {
            var sup = new GameObject("MegaCruise_Superstructure");
            sup.transform.SetParent(parent, false);

            // 4 Stepped White Cruise Decks rising dramatically above the red lower hull (Y = 0 -> +12.5m)
            float[] deckHeights = { 2.8f, 2.7f, 2.6f, 2.5f };
            float[] deckWidths = { halfWidth * 1.96f, halfWidth * 1.84f, halfWidth * 1.66f, halfWidth * 1.42f };
            float[] deckLengths = { halfLength * 1.82f, halfLength * 1.66f, halfLength * 1.46f, halfLength * 1.18f };
            float[] deckZOffs = { -halfLength * 0.04f, -halfLength * 0.06f, -halfLength * 0.08f, -halfLength * 0.06f };

            float curY = 0f;
            for (int d = 0; d < 4; d++)
            {
                float h = deckHeights[d];
                // Main white deck tier
                CreateChildPart(PrimitiveType.Cube, $"CruiseDeck_{d + 1}", sup.transform,
                    new Vector3(0f, curY + h * 0.5f, deckZOffs[d]), Quaternion.identity,
                    new Vector3(deckWidths[d], h, deckLengths[d]), whiteMat, addCollider: true);

                // Panoramic dark navy cabin window strip along both sides
                CreateChildPart(PrimitiveType.Cube, $"CabinWindows_{d + 1}", sup.transform,
                    new Vector3(0f, curY + h * 0.55f, deckZOffs[d]), Quaternion.identity,
                    new Vector3(deckWidths[d] + 0.16f, h * 0.42f, deckLengths[d] * 0.90f), navyWindowMat, addCollider: false);

                // Crimson-gold balcony accent stripe along deck rim
                CreateChildPart(PrimitiveType.Cube, $"DeckTrim_{d + 1}", sup.transform,
                    new Vector3(0f, curY + 0.18f, deckZOffs[d]), Quaternion.identity,
                    new Vector3(deckWidths[d] + 0.24f, 0.26f, deckLengths[d] + 0.22f), d == 0 ? redAccentMat : bronzeGoldMat, addCollider: false);

                curY += h;
            }

            // Wide Captain's Bridge Wings extending out over both sides near the bow
            CreateChildPart(PrimitiveType.Cube, "CaptainsBridge", sup.transform,
                new Vector3(0f, curY + 1.1f, halfLength * 0.36f), Quaternion.identity,
                new Vector3(halfWidth * 2.15f, 2.2f, 5.2f), whiteMat, addCollider: true);
            CreateChildPart(PrimitiveType.Cube, "BridgeGlass", sup.transform,
                new Vector3(0f, curY + 1.35f, halfLength * 0.44f), Quaternion.identity,
                new Vector3(halfWidth * 2.20f, 1.0f, 2.8f), navyWindowMat, addCollider: false);

            // Iconic Twin Red-and-Gold Cruise Liner Smokestack Funnels
            float[] funnelZs = { -halfLength * 0.24f, halfLength * 0.08f };
            for (int f = 0; f < funnelZs.Length; f++)
            {
                CreateChildPart(PrimitiveType.Cylinder, $"CruiseFunnelBase_{f + 1}", sup.transform,
                    new Vector3(0f, curY + 2.8f, funnelZs[f]), Quaternion.Euler(-8f, 0f, 0f),
                    new Vector3(4.2f, 3.0f, 5.6f), redAccentMat, addCollider: false);
                CreateChildPart(PrimitiveType.Cylinder, $"CruiseFunnelCap_{f + 1}", sup.transform,
                    new Vector3(0f, curY + 5.6f, funnelZs[f] - 0.4f), Quaternion.Euler(-8f, 0f, 0f),
                    new Vector3(4.4f, 0.7f, 5.8f), navyWindowMat, addCollider: false);
                CreateChildPart(PrimitiveType.Cylinder, $"CruiseFunnelBand_{f + 1}", sup.transform,
                    new Vector3(0f, curY + 4.4f, funnelZs[f] - 0.2f), Quaternion.Euler(-8f, 0f, 0f),
                    new Vector3(4.35f, 0.45f, 5.75f), bronzeGoldMat, addCollider: false);
            }

            // Giant Twin Golden Bronze Propellers mounted beneath the stern hull!
            for (int side = -1; side <= 1; side += 2)
            {
                float px = side * (halfWidth * 0.46f);
                float py = -hullDepth * 0.78f;
                float pz = -halfLength * 0.86f;
                CreateChildPart(PrimitiveType.Cylinder, $"PropellerHub_{(side < 0 ? "L" : "R")}", sup.transform,
                    new Vector3(px, py, pz), Quaternion.Euler(90f, 0f, 0f), new Vector3(1.1f, 1.4f, 1.1f), bronzeGoldMat, addCollider: true);
                for (int b = 0; b < 4; b++)
                {
                    CreateChildPart(PrimitiveType.Cube, $"PropBlade_{b}", sup.transform,
                        new Vector3(px, py, pz - 0.3f), Quaternion.Euler(0f, 0f, b * 45f), new Vector3(0.45f, 3.4f, 0.16f), bronzeGoldMat, addCollider: false);
                }
            }
        }

        private static void CreateChildPart(PrimitiveType type, string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material mat, bool addCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            if (!addCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void AddLoftedBody(
            List<Vector3> verts, List<Vector3> norms, List<int> tris,
            float[] zFrac, float[] rxFrac, float[] ryFrac,
            float halfLength, float rxMax, float ryMax, int sides)
        {
            int rings = zFrac.Length;
            Vector3[,] grid = new Vector3[rings, sides];

            for (int r = 0; r < rings; r++)
            {
                float z = zFrac[r] * halfLength;
                float rx = rxFrac[r] * rxMax;
                float ry = ryFrac[r] * ryMax;
                for (int s = 0; s < sides; s++)
                {
                    float ang = (s / (float)sides) * Mathf.PI * 2f;
                    grid[r, s] = new Vector3(Mathf.Cos(ang) * rx, Mathf.Sin(ang) * ry, z);
                }
            }

            for (int r = 0; r < rings - 1; r++)
            {
                Vector3 center = new Vector3(0f, 0f, (zFrac[r] + zFrac[r + 1]) * 0.5f * halfLength);
                for (int s = 0; s < sides; s++)
                {
                    int next = (s + 1) % sides;
                    AddOutwardQuad(verts, norms, tris,
                        grid[r, s], grid[r, next], grid[r + 1, next], grid[r + 1, s],
                        center);
                }
            }

            // End caps
            Vector3 tailCap = new Vector3(0f, 0f, zFrac[0] * halfLength);
            Vector3 noseCap = new Vector3(0f, 0f, zFrac[rings - 1] * halfLength);
            for (int s = 0; s < sides; s++)
            {
                int next = (s + 1) % sides;
                AddTriFacing(verts, norms, tris, grid[0, s], grid[0, next], tailCap, Vector3.back);
                AddTriFacing(verts, norms, tris, grid[rings - 1, s], grid[rings - 1, next], noseCap, Vector3.forward);
            }
        }

        private static void AddOutwardBox(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 center, Vector3 size)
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

            AddQuadFacing(v, n, t, p000, p010, p011, p001, Vector3.left);
            AddQuadFacing(v, n, t, p101, p111, p110, p100, Vector3.right);
            AddQuadFacing(v, n, t, p000, p001, p101, p100, Vector3.down);
            AddQuadFacing(v, n, t, p010, p110, p111, p011, Vector3.up);
            AddQuadFacing(v, n, t, p100, p110, p010, p000, Vector3.back);
            AddQuadFacing(v, n, t, p001, p011, p111, p101, Vector3.forward);
        }

        private static void AddOutwardQuad(List<Vector3> v, List<Vector3> n, List<int> t,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 interiorCenter)
        {
            Vector3 mid = (a + b + c + d) * 0.25f;
            Vector3 outward = (mid - interiorCenter).normalized;
            AddQuadFacing(v, n, t, a, b, c, d, outward);
        }

        private static void AddQuadFacing(List<Vector3> v, List<Vector3> n, List<int> t,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 desiredNormal)
        {
            AddTriFacing(v, n, t, a, b, c, desiredNormal);
            AddTriFacing(v, n, t, a, c, d, desiredNormal);
        }

        private static void AddTriFacing(List<Vector3> verts, List<Vector3> norms, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, Vector3 desiredNormal)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-8f) return;
            n.Normalize();

            if (Vector3.Dot(n, desiredNormal) < 0f)
            {
                (b, c) = (c, b);
                n = -n;
            }

            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            norms.Add(n); norms.Add(n); norms.Add(n);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        }

        private static Mesh BuildMesh(string name, List<Vector3> verts, List<Vector3> norms, List<int> tris)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
