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
        private readonly AudioClip[] _motorLoops = new AudioClip[8];
        private float _workRadius = 1f, _workRate = 1f;
        private Vector3 _target;
        private int _shown;

        public WorkToolView(Transform pivot)
        {
            var shader = Resources.Load<Shader>("MaritimeVertexLit") ??
                         Shader.Find("Barnacle/MaritimeVertexLit") ??
                         Shader.Find("Universal Render Pipeline/Lit");
            _material = new Material(shader);
            _owned.Add(_material);
            _motor = pivot.gameObject.AddComponent<AudioSource>();
            _motor.playOnAwake = false;
            _motor.loop = true;
            _motor.volume = .13f;
            foreach (int tier in new[] {2,3,4,7})
            {
                _motorLoops[tier] = CreateMotorLoop(tier);
                _owned.Add(_motorLoops[tier]);
            }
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

        public Transform Model(int index) => _models[index];

        private static AudioClip CreateMotorLoop(int tier)
        {
            const int rate = 22050;
            var samples = new float[rate];
            var rng = new System.Random(112+tier*17);
            float low=0, previous=0;
            for(int i=0;i<samples.Length;i++)
            {
                float t=i/(float)rate;
                float noise=(float)rng.NextDouble()*2-1;
                low=.93f*low+.07f*noise;
                float hiss=noise-previous;
                previous=noise;
                float frequency=tier==2 ? 180 : tier==3 ? 72 : tier==4 ? 48 : 110;
                float motor=Mathf.Sin(t*Mathf.PI*2*frequency)+.28f*Mathf.Sin(t*Mathf.PI*4*frequency);
                samples[i] = tier switch
                {
                    2 => .26f*motor+.26f*low+.12f*hiss*Mathf.Abs(Mathf.Sin(t*Mathf.PI*160)),
                    3 => .14f*motor+.32f*hiss+.15f*low,
                    4 => .36f*motor+.24f*low+.13f*hiss,
                    _ => .25f*motor+.34f*low+.15f*hiss
                };
                samples[i]*=Mathf.Clamp01(Mathf.Min(i,rate-1-i)/80f);
            }
            var clip=AudioClip.Create("Workshop motor "+tier,rate,1,rate,false);
            clip.SetData(samples,0);
            return clip;
        }

        public void SetPerformance(float radius,float rate)
        {
            _workRadius=radius;
            _workRate=rate;
        }

        public void Show(int index)
        {
            if (_shown != index && _motor.isPlaying) _motor.Stop();
            _shown = index;
            _motor.clip = _motorLoops[index];
            for (int i = 2; i < _models.Length; i++) _models[i].gameObject.SetActive(index == i);
        }

        public void Target(Vector3 point) => _target = point;

        public void Animate(bool working, float dt)
        {
            if (working && _shown == 2) _brush.Rotate(0,0,Mathf.Clamp(_workRate*140,720,2200)*dt);
            bool spray = working && (_shown == 3 || _shown == 4);
            bool powered = spray || working && _shown == 2 || _shown == 7;
            _motor.pitch = Mathf.Clamp(.85f + _workRate*.035f,.90f,1.4f);
            if (powered && !_motor.isPlaying && _motor.clip != null) _motor.Play();
            if (!powered && _motor.isPlaying) _motor.Stop();
            for (int j = 0; j < _spray.Length; j++)
            {
                var line = _spray[j];
                line.enabled = spray;
                if (!spray) continue;
                var nozzle = _models[_shown];
                float lane = (j - 2) * (_shown == 3 ? .18f : .55f);
                Vector3 origin = nozzle.TransformPoint(lane * 7, 0, 38);
                Vector3 end = _target + nozzle.right * (j-2)*Mathf.Clamp(_workRadius*.30f,.15f,4f);
                line.startWidth = _shown == 4 ? .035f : .012f;
                line.endWidth = _shown == 4 ? .12f : .055f;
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
