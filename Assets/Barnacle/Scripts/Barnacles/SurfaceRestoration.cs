using UnityEngine;
using UnityEngine.Rendering;

namespace Barnacle.Barnacles
{
    // One six-face coverage texture per vessel. Cells track actual remaining shells.
    internal sealed class SurfaceRestoration
    {
        private readonly Transform _host;
        private readonly GameObject _overlay;
        private readonly MeshRenderer _renderer;
        private readonly Material _material;
        private readonly Texture2D _mask;
        private readonly int[] _total, _alive;
        private readonly Color32[] _pixels;
        private readonly Vector3 _minimum, _inverse;
        private readonly int _resolution;
        private bool _dirty = true;
        private bool _bulkDirty = true;

        public SurfaceRestoration(MeshFilter host, Transform parent, int shells, Shader shader)
        {
            _host = host.transform;
            var bounds = host.sharedMesh.bounds;
            _minimum = bounds.min;
            _inverse = new Vector3(1 / Mathf.Max(.001f,bounds.size.x), 1 / Mathf.Max(.001f,bounds.size.y), 1 / Mathf.Max(.001f,bounds.size.z));
            _resolution = Mathf.Clamp(Mathf.RoundToInt(Mathf.Sqrt(shells / 12f)), 12, 56);
            int size = _resolution * _resolution * 6;
            _total = new int[size];
            _alive = new int[size];
            _pixels = new Color32[size];
            _mask = new Texture2D(_resolution * 3, _resolution * 2, TextureFormat.RGBA32, false, true)
            { name = "Vessel dirt coverage", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _material = new Material(shader) { name = "Weathered hull surface" };
            _material.SetTexture("_DirtMask",_mask);
            _material.SetVector("_BoundsMin",_minimum);
            _material.SetVector("_BoundsInv",_inverse);
            _material.SetFloat("_MaskResolution",_resolution);
            _overlay = new GameObject("Restoration surface");
            _overlay.transform.SetParent(parent,false);
            _overlay.AddComponent<MeshFilter>().sharedMesh = host.sharedMesh;
            _renderer = _overlay.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            Synchronize();
        }

        private int Cell(Vector3 position, Vector3 normal)
        {
            Vector3 p = Vector3.Scale(position-_minimum,_inverse);
            Vector3 a = new(Mathf.Abs(normal.x),Mathf.Abs(normal.y),Mathf.Abs(normal.z));
            int face;
            Vector2 uv;
            if (a.x >= a.y && a.x >= a.z) { face = normal.x >= 0 ? 0:1; uv = new(p.z,p.y); }
            else if (a.y >= a.z) { face = normal.y >= 0 ? 2:3; uv = new(p.x,p.z); }
            else { face = normal.z >= 0 ? 4:5; uv = new(p.x,p.y); }
            int x = face%3*_resolution + Mathf.Clamp(Mathf.RoundToInt(uv.x*(_resolution-1)),0,_resolution-1);
            int y = face/3*_resolution + Mathf.Clamp(Mathf.RoundToInt(uv.y*(_resolution-1)),0,_resolution-1);
            return y*_resolution*3+x;
        }

        public void Register(Vector3 position, Vector3 normal, int total, int remaining)
        {
            int cell = Cell(position,normal);
            _total[cell] += total;
            _alive[cell] += remaining;
            _bulkDirty = true;
            _dirty = true;
        }

        public void Remove(Vector3 position, Vector3 normal, int count)
        {
            int cell = Cell(position,normal);
            _alive[cell] = Mathf.Max(0,_alive[cell]-count);
            Refresh(cell);
        }

        private void Refresh(int cell)
        {
            byte coverage = (byte)(_total[cell] == 0 ? 0 : Mathf.RoundToInt(255f*_alive[cell]/_total[cell]));
            if (_pixels[cell].r == coverage) return;
            _pixels[cell] = new Color32(coverage,0,0,255);
            _dirty = true;
        }

        public void Synchronize()
        {
            if (_host == null) { _renderer.enabled = false; return; }
            _renderer.enabled = _host.gameObject.activeInHierarchy;
            if (!_renderer.enabled) return;
            _overlay.transform.SetPositionAndRotation(_host.position,_host.rotation);
            _overlay.transform.localScale = _host.lossyScale;
            if (!_dirty) return;
            if (_bulkDirty)
            {
                for (int c = 0; c < _pixels.Length; c++)
                {
                    byte coverage = (byte)(_total[c] == 0 ? 0 : Mathf.RoundToInt(255f * _alive[c] / _total[c]));
                    _pixels[c] = new Color32(coverage, 0, 0, 255);
                }
                _bulkDirty = false;
            }
            _mask.SetPixels32(_pixels);
            _mask.Apply(false,false);
            _dirty = false;
        }

        public void Dispose()
        {
            Object.Destroy(_overlay);
            Object.Destroy(_material);
            Object.Destroy(_mask);
        }
    }
}
