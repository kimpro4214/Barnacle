using System.Collections.Generic;
using UnityEngine;

namespace Barnacle.Harbor
{
    // One shared, vertex-painted mesh per dock layout. Dimensions in metres relative to deck height.
    internal sealed class QuayMesh
    {
        private readonly List<Vector3> _vertices = new();
        private readonly List<Color> _colors = new();
        private readonly List<int> _triangles = new();

        private void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            int i = _vertices.Count;
            _vertices.Add(a); _vertices.Add(b); _vertices.Add(c); _vertices.Add(d);
            for (int n = 0; n < 4; n++) _colors.Add(color);
            _triangles.Add(i); _triangles.Add(i + 1); _triangles.Add(i + 2);
            _triangles.Add(i); _triangles.Add(i + 2); _triangles.Add(i + 3);
        }

        private void Beam(float x, float y, float z, float width, float height, float length, Color color)
        {
            Vector3 a = new(x - width/2, y, z - length/2);
            Vector3 b = a + Vector3.forward * length;
            Vector3 c = b + Vector3.right * width;
            Vector3 d = a + Vector3.right * width;
            Vector3 h = Vector3.up * height;
            Face(a+h, b+h, c+h, d+h, color);
            Face(b, b+h, a+h, a, color);
            Face(d, d+h, c+h, c, color);
            Face(c, c+h, b+h, b, color);
            Face(a, a+h, d+h, d, color);
        }

        private void Bollard(float x, float z, Color steel, Color cap)
        {
            // Faceted mooring post with a mounting flange and overhanging cap.
            (float y, float radius)[] rings =
            {
                (-1.4f,.25f), (.03f,.25f), (.03f,.39f), (.12f,.39f),
                (.16f,.24f), (.47f,.20f), (.52f,.32f), (.64f,.32f), (.68f,.29f)
            };
            const int sides = 10;
            for (int ring = 0; ring < rings.Length - 1; ring++)
            {
                var bottom = rings[ring];
                var top = rings[ring + 1];
                Color paint = ring >= 5 ? cap : steel;
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2 / sides;
                    float b = (i + 1) * Mathf.PI * 2 / sides;
                    Vector3 Point(float angle, (float y, float radius) section) =>
                        new(x + Mathf.Cos(angle)*section.radius, section.y, z + Mathf.Sin(angle)*section.radius);
                    Face(Point(b,bottom),Point(a,bottom),Point(a,top),Point(b,top),paint);
                    if (ring == rings.Length - 2)
                        Face(new Vector3(x,top.y,z),Point(b,top),Point(a,top),new Vector3(x,top.y,z),cap);
                }
            }
        }

        public Mesh Build(int zone, float edge, float hullLength, float keel)
        {
            Color navy = new(.035f,.115f,.17f);
            Color yellow = new(1f,.58f,.06f);
            Color white = new(.88f,.93f,.9f);
            Color lane = zone switch
            {
                2 => new(.03f,.38f,.42f), 3 => new(.67f,.21f,.05f),
                4 => new(.025f,.32f,.55f), _ => new(.16f,.18f,.37f)
            };
            float start = -edge + 1;
            for (float z = start; z < edge + 4; z += 2)
            {
                Color timber = new(.48f + .045f*Mathf.Sin(z),.35f + .04f*Mathf.Sin(z),.24f);
                Beam(0,.004f,z+1,38.95f,.012f,1.977f,timber);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Beam(13*side,.018f,2,3.1f,.005f,2*edge,lane);
                Beam(11.35f*side,.018f,2,.12f,.006f,2*edge,white);
                Beam(18.8f*side,.018f,2,.28f,.01f,2*edge,yellow);
                for (float z = start; z < edge+2; z += 4)
                {
                    Beam(13*side,.024f,z,.14f,.008f,1.65f,white);
                    Beam(18.8f*side,.03f,z,.31f,.01f,1.6f,navy);
                    Bollard(19*side,z,navy,yellow);
                }
            }

            // Keel blocks and rubber pads support the hull without sealing the crawl space.
            for (int i = -2; i <= 2; i++)
            {
                float z = hullLength * i * .23f;
                Beam(0,0,z,5.6f,.25f,1.4f,navy);
                Beam(0,.25f,z,3.6f,keel-.25f,.9f,yellow);
                Beam(0,keel,z,3.9f,.28f,1.15f,navy);
                for (int stripe = -2; stripe <= 2; stripe++)
                    Beam(stripe*.7f,.26f,z,.3f,keel-.25f,.92f,navy);
            }

            var mesh = new Mesh { name = "Dry dock fittings" };
            mesh.SetVertices(_vertices);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_triangles,0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
