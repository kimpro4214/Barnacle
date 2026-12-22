using System.Collections.Generic;
using UnityEngine;

namespace Barnacle.Player
{
    // Cross-sections are in centimetres along the tool's forward axis.
    internal sealed class WorkToolView
    {
        private readonly Transform[] _models = new Transform[8];
        private readonly List<Object> _owned = new();
        private readonly List<Vector3> _points = new();
        private readonly List<int> _indices = new();
        private readonly List<Color> _colors = new();
        private readonly Color _rubber = new(.055f, .11f, .15f);
        private readonly Color _paint = new(1f, .46f, .055f);
        private readonly Color _steel = new(.62f, .79f, .81f);
        private readonly Color _blue = new(.04f, .47f, .55f);
        private readonly Material _material;
        private readonly Transform _brush;
        private readonly LineRenderer[] _spray = new LineRenderer[5];
        private readonly AudioSource _motor;
        private Vector3 _target;
        private int _shown;

        public WorkToolView(Transform pivot)
        {
            _material = new Material(Shader.Find("Universal Render Pipeline/Particles/Lit"));
            _owned.Add(_material);
            _motor = pivot.gameObject.AddComponent<AudioSource>();
            _motor.playOnAwake = false;
            _motor.loop = true;
            _motor.volume = .13f;
            var samples = new float[22050];
            var rng = new System.Random(112);
            float smooth = 0;
            for (int j = 0; j < samples.Length; j++)
            {
                smooth = .6f * smooth + .4f * ((float)rng.NextDouble() * 2 - 1);
                samples[j] = smooth + .15f * Mathf.Sin(j * Mathf.PI * 2 * 96 / samples.Length);
            }
            var loop = AudioClip.Create("Pump", samples.Length,1,22050,false);
            loop.SetData(samples,0);
            _motor.clip = loop;
            _owned.Add(loop);
            for (int j = 0; j < _spray.Length; j++)
            {
                var line = new GameObject("Pressure jet").AddComponent<LineRenderer>();
                line.transform.SetParent(pivot, false);
                line.sharedMaterial = _material;
                line.positionCount = 3;
                line.startWidth = .009f;
                line.endWidth = .033f;
                line.startColor = new Color(.22f,.74f,1);
                line.endColor = new Color(.8f,.96f,1);
                line.enabled = false;
                _spray[j] = line;
            }
            for (int i = 2; i < _models.Length; i++)
            {
                var root = new GameObject("Workshop_" + i).transform;
                root.SetParent(pivot, false);
                _models[i] = root;
                root.localScale = Vector3.one * .01f;
                root.gameObject.SetActive(false);
                if (i == 5)
                {
                    Tube(_blue, 0, 0, (-40,7,6), (-12,6,5), (-8,5,4));
                    Tube(_paint, 0, 0, (-10,6,5), (-7,6,5), (-6,5,4), (1,7,3.6f), (6,6,3));
                    for (int finger = 0; finger < 4; finger++)
                    {
                        float tip = 14 - Mathf.Abs(finger - 1) * 1.6f;
                        float x = (finger - 1.5f) * 3;
                        Tube(_paint, x, 0, (4,1.7f,2.5f), (tip-3,1.5f,2), (tip,1.3f,1.6f), (tip+1,.4f,.6f));
                        Tube(_rubber, x, -.7f, (tip-3,1.5f,1.5f), (tip,1.35f,1.2f), (tip+.8f,.6f,.5f));
                    }
                    Tube(_paint, -6,-2, (-4,1,2), (1,2.7f,3), (6,2,2), (7,.8f,1));
                }
                else if (i == 6)
                {
                    Tube(_rubber, 0,0, (-40,3,3), (0,3,3));
                    Tube(_paint, 0,0, (-5,3.5f,3.5f), (1,4,4), (6,11,5));
                    Tube(_blue, 0,-4, (4,10,1), (26,16,1), (29,16,.3f));
                    for (int side = -1; side <= 1; side += 2)
                        Tube(_blue, side*11, 0, (5,1,5), (15,1,4), (25,.7f,.4f));
                    Tube(_steel, 0,-4, (26,16,1), (30,16,.2f));
                }
                else
                {
                    float r = i == 7 ? 6 : 3;
                    Tube(_rubber, 0,0, (-42,r,r), (0,r,r));
                    for (int z = -30; z < 0; z += 3)
                        Tube(_blue, 0,0, (z,r+.45f,r+.45f), (z+1,r+.45f,r+.45f));
                    Tube(_paint, 0,0, (-5,r+1,r+1), (3,r+1,r+1), (6,r,r));
                    if (i == 7)
                    {
                        Tube(_steel, 0,0, (5,6,6), (18,6,6), (29,13,5));
                        Tube(_rubber, 0,0, (27,13,5), (32,14,5));
                    }
                    else
                    {
                        Tube(_steel, 0,0, (4,2,2), (32,2,2));
                        float width = i == 4 ? 17 : 4;
                        Tube(_blue, 0,0, (26,3,3), (32,width,4), (36,width,3));
                        Tube(_paint, 0,0, (35,width,3), (38,width,3));
                    }
                }
                Finish(root);
                if (i == 2)
                {
                    _brush = new GameObject("Wire wheel").transform;
                    _brush.SetParent(root, false);
                    _brush.localPosition = Vector3.forward * 38;
                    Tube(_steel, 0,0, (-2,10,10), (2,11,11));
                    for (int j = 0; j < 20; j++)
                        Tube(j % 2 == 0 ? _rubber : _paint, 9*Mathf.Cos(j*Mathf.PI/10), 9*Mathf.Sin(j*Mathf.PI/10),
                            (1,1.6f,1.6f), (7,1.8f,1.8f));
                    Finish(_brush);
                }
            }
        }

        private void Tube(Color color, float x, float y, params (float z, float w, float h)[] rings)
        {
            const int sides = 12;
            int start = _points.Count;
            for (int j = 0; j < rings.Length; j++)
            {
                var ring = rings[j];
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * Mathf.PI * 2 / sides;
                    _points.Add(new Vector3(x + Mathf.Cos(angle)*ring.w, y + Mathf.Sin(angle)*ring.h, ring.z));
                    _colors.Add(color);
                    int a = start + j*sides + i, b = start + j*sides + (i+1)%sides;
                    if (j > 0) _indices.AddRange(new[] { a-sides,b-sides,a, a,b-sides,b });
                    if (i > 0 && i < sides-1)
                    {
                        if (j == 0) _indices.AddRange(new[] { start,b,a });
                        if (j == rings.Length-1) _indices.AddRange(new[] { a-i,a,b });
                    }
                }
            }
        }

        private void Finish(Transform root)
        {
            var mesh = new Mesh { name = root.name };
            mesh.SetVertices(_points);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_indices, 0);
            mesh.RecalculateNormals();
            _owned.Add(mesh);
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            root.gameObject.AddComponent<MeshRenderer>().sharedMaterial = _material;
            _points.Clear();
            _indices.Clear();
            _colors.Clear();
        }

        public void Show(int index)
        {
            _shown = index;
            for (int i = 2; i < _models.Length; i++) _models[i].gameObject.SetActive(index == i);
        }

        public void Target(Vector3 point) => _target = point;

        public void Animate(bool working, float dt)
        {
            if (working && _shown == 2) _brush.Rotate(0, 0, 980 * dt);
            bool spray = working && (_shown == 3 || _shown == 4);
            bool powered = spray || working && _shown == 2 || _shown == 7;
            _motor.pitch = _shown switch { 2 => .64f, 3 => 1.55f, 4 => 1.16f, _ => .82f };
            if (powered && !_motor.isPlaying) _motor.Play();
            if (!powered && _motor.isPlaying) _motor.Stop();
            for (int j = 0; j < _spray.Length; j++)
            {
                var line = _spray[j];
                line.enabled = spray;
                if (!spray) continue;
                var nozzle = _models[_shown];
                float lane = (j - 2) * (_shown == 3 ? .12f : 1);
                Vector3 origin = nozzle.TransformPoint(lane * 7, 0, 38);
                Vector3 end = _target + nozzle.right * lane * .44f;
                line.SetPosition(0,origin);
                line.SetPosition(1,(origin+end)*.5f + Vector3.up * (.026f * Mathf.Sin(Time.time * 96 + j)));
                line.SetPosition(2,end);
            }
        }

        public void Dispose()
        {
            foreach (var resource in _owned) Object.Destroy(resource);
            foreach (var model in _models) if (model != null) Object.Destroy(model.gameObject);
        }
    }
}
