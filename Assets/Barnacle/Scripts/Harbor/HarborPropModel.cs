using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Barnacle.Harbor
{
    // Small, faceted meshes with a shared maritime palette. Each prop is a single renderer.
    [NoAutoStaticsCleanup]
    internal sealed class HarborPropModel
    {
        private readonly List<Vector3> _vertices = new();
        private readonly List<int> _triangles = new();
        private readonly List<Color> _colors = new();
        private static readonly Color Navy = new(.055f, .19f, .24f);
        private static readonly Color Teal = new(.08f, .47f, .48f);
        private static readonly Color Steel = new(.58f, .69f, .70f);
        private static readonly Color Ivory = new(.88f, .91f, .85f);
        private static readonly Color Gold = new(.96f, .58f, .075f);
        private static readonly Color Amber = new(.64f, .31f, .035f);
        private static readonly Color Coral = new(.76f, .24f, .12f);
        private static Material _sharedMaterial;

        internal static Shader LoadVertexLitShader() =>
            Resources.Load<Shader>("MaritimeVertexLit") ??
            Shader.Find("Barnacle/MaritimeVertexLit") ??
            Shader.Find("Universal Render Pipeline/Lit");

        private static Material SharedMaterial => _sharedMaterial != null
            ? _sharedMaterial
            : (_sharedMaterial = new Material(LoadVertexLitShader()) { name = "Shared Maritime Prop Material" });

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSharedMaterial()
        {
            if (_sharedMaterial != null)
            {
                Object.DestroyImmediate(_sharedMaterial);
                _sharedMaterial = null;
            }
        }

        internal enum Kind { Water, Vending, Trophy, Crab, Rail }

        public static GameObject Replace(Transform root, Kind kind)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++) root.GetChild(i).gameObject.SetActive(false);
            foreach (var renderer in root.GetComponents<Renderer>()) renderer.enabled = false;
            foreach (var collider in root.GetComponents<Collider>()) collider.enabled = false;
            var model = new HarborPropModel();
            bool station = kind == Kind.Water || kind == Kind.Vending;
            if (station) model.Station(kind == Kind.Water);
            else if (kind == Kind.Crab) model.Crab();
            else if (kind == Kind.Rail) model.Rail();
            else model.Trophy();

            var go = new GameObject(kind switch
            {
                Kind.Water or Kind.Vending => "Maritime refill equipment",
                Kind.Crab => "Golden hermit",
                Kind.Rail => "Quay safety railing",
                _ => "Golden barnacle trophy"
            });
            go.transform.SetParent(root, false);
            var mesh = new Mesh { name = go.name };
            mesh.SetVertices(model._vertices);
            mesh.SetTriangles(model._triangles, 0);
            mesh.SetColors(model._colors);
            mesh.RecalculateNormals();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = SharedMaterial;
            if (station)
            {
                var box = go.AddComponent<BoxCollider>();
                box.center = new Vector3(0, .94f, 0);
                box.size = new Vector3(.85f, 1.88f, .65f);
            }
            if (kind == Kind.Rail)
            {
                var box = go.AddComponent<BoxCollider>();
                box.center = new Vector3(0,.50f,0);
                box.size = new Vector3(3.45f,1f,.22f);
            }
            return go;
        }

        public static GameObject CreateCacheCabin(Transform parent)
        {
            var model=new HarborPropModel();
            // Working shipyard service shed, a real doorway with walkable floor and roof.
            model.Box(Navy,new(0,.07f,0),new(3.05f,.14f,3.05f));
            model.Box(Teal,new(-1.43f,1.35f,0),new(.15f,2.65f,2.95f));
            model.Box(Teal,new(1.43f,1.35f,0),new(.15f,2.65f,2.95f));
            model.Box(Teal,new(0,1.35f,-1.43f),new(2.95f,2.65f,.15f));
            model.Box(Teal,new(-1.05f,1.35f,1.43f),new(.82f,2.65f,.15f));
            model.Box(Teal,new(1.05f,1.35f,1.43f),new(.82f,2.65f,.15f));
            model.Box(Navy,new(0,2.56f,1.43f),new(2.95f,.27f,.17f));
            model.Box(Steel,new(0,2.74f,0),new(3.20f,.19f,3.20f));
            for(int side=-1;side<=1;side+=2)
                for(int panel=0;panel<5;panel++)
                    model.Box(Navy,new(side*1.52f,1.35f,-1.19f+panel*.59f),new(.035f,2.55f,.045f));
            model.Box(Ivory,new(0,2.56f,1.54f),new(1.22f,.22f,.05f));
            model.Box(Navy,new(-1.13f,.78f,-.55f),new(.40f,.08f,1.3f));
            model.Box(Navy,new(-1.13f,1.43f,-.55f),new(.40f,.08f,1.3f));
            model.Box(Steel,new(-.99f,1.05f,-1.15f),new(.06f,1.45f,.06f));
            model.Box(Gold,new(-.9f,1.58f,-.63f),new(.22f,.20f,.28f));
            model.Box(Steel,new(1.31f,1.98f,-.80f),new(.10f,.45f,.72f));
            for(int i=0;i<5;i++) model.Box(Navy,new(1.24f,1.80f+i*.085f,-.8f),new(.035f,.035f,.64f));
            for(int i=0;i<5;i++) model.Box(i%2==0?Gold:Navy,new(-.5f+i*.25f,.145f,1.30f),new(.25f,.025f,.18f));
            var result=CreateModel(parent,model,"Maintenance service cabin");
            result.AddComponent<MeshCollider>().sharedMesh=result.GetComponent<MeshFilter>().sharedMesh;
            return result;
        }

        public static GameObject CreateCacheDoor(Transform parent)
        {
            var model=new HarborPropModel();
            model.Box(Navy,new(.62f,1.23f,0),new(1.24f,2.40f,.12f));
            model.Box(Teal,new(.62f,1.22f,.085f),new(1.08f,2.22f,.08f));
            model.Box(Steel,new(1.06f,1.12f,.15f),new(.17f,.08f,.09f));
            model.Box(Gold,new(1.06f,1.01f,.15f),new(.11f,.13f,.06f));
            var result=CreateModel(parent,model,"Hinged cache door");
            var collider=result.AddComponent<BoxCollider>();
            collider.center=new Vector3(.62f,1.23f,0);
            collider.size=new Vector3(1.24f,2.4f,.12f);
            return result;
        }

        private static GameObject CreateModel(Transform parent,HarborPropModel model,string name)
        {
            var visual=new GameObject(name);
            visual.transform.SetParent(parent,false);
            var mesh=new Mesh{name=name};
            mesh.SetVertices(model._vertices);
            mesh.SetColors(model._colors);
            mesh.SetTriangles(model._triangles,0);
            mesh.RecalculateNormals();
            visual.AddComponent<MeshFilter>().sharedMesh=mesh;
            visual.AddComponent<MeshRenderer>().sharedMaterial=SharedMaterial;
            return visual;
        }

        public static GameObject CreateSecretVisual(Transform parent, bool key, bool open=false)
        {
            var model=new HarborPropModel();
            if(key)
            {
                const int sides=12;
                for(int i=0;i<sides;i++)
                {
                    float a=i*Mathf.PI*2/sides,b=(i+1)*Mathf.PI*2/sides;
                    model.Tube(Gold,new Vector3(Mathf.Cos(a)*.105f,Mathf.Sin(a)*.105f,.0f),
                        new Vector3(Mathf.Cos(b)*.105f,Mathf.Sin(b)*.105f,0),.036f,.036f);
                }
                model.Box(Gold,new(.22f,0,0),new(.29f,.055f,.055f));
                model.Box(Amber,new(.33f,-.055f,0),new(.055f,.11f,.06f));
                model.Box(Gold,new(.24f,-.043f,0),new(.05f,.08f,.06f));
            }
            else
            {
                model.Box(Navy,new(0,.08f,0),new(.86f,.16f,.63f));
                model.Box(Teal,new(0,.48f,0),new(.82f,.72f,.61f));
                model.Box(Steel,new(0,.85f,0),new(.87f,.08f,.65f));
                model.Box(Navy,new(0,.52f,.31f),new(.73f,.60f,.045f));
                if(open)
                {
                    model.Box(Teal,new(-.47f,.52f,.57f),new(.065f,.60f,.48f));
                    model.Box(Gold,new(0,.48f,.37f),new(.23f,.14f,.09f));
                    model.Box(Ivory,new(0,.48f,.425f),new(.14f,.085f,.02f));
                }
                else
                {
                    model.Box(Teal,new(0,.52f,.35f),new(.68f,.55f,.08f));
                    model.Box(Gold,new(.22f,.54f,.405f),new(.13f,.14f,.045f));
                    model.Box(Navy,new(.22f,.54f,.435f),new(.025f,.06f,.015f));
                }
            }
            var visual=new GameObject(key?"Brass maintenance key":open?"Open maintenance cache":"Locked maintenance cache");
            visual.transform.SetParent(parent,false);
            var mesh=new Mesh{name=visual.name};
            mesh.SetVertices(model._vertices);
            mesh.SetColors(model._colors);
            mesh.SetTriangles(model._triangles,0);
            mesh.RecalculateNormals();
            visual.AddComponent<MeshFilter>().sharedMesh=mesh;
            visual.AddComponent<MeshRenderer>().sharedMaterial=SharedMaterial;
            return visual;
        }

        public static GameObject CreateBoardingLadder(Transform parent, Vector3 bottom, Vector3 top)
        {
            var model = new HarborPropModel();
            Vector3 span = top - bottom;
            Vector3 horizontal = new(span.x, 0, span.z);
            Vector3 side = Vector3.Cross(Vector3.up, horizontal).normalized * .62f;
            Vector3 landing = new(bottom.x, top.y, bottom.z);
            // The ladder climbs outside the scaffold. Only the landing gangway crosses above it.
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 offset = side * sign;
                model.Tube(Navy, bottom + offset, landing + offset + Vector3.up*.75f, .055f, .055f);
                model.Tube(Gold, landing + offset + Vector3.up*.85f, top + offset + Vector3.up*.85f, .035f, .035f);
                for (int post = 0; post <= 4; post++)
                {
                    Vector3 foot = Vector3.Lerp(landing,top,post/4f) + offset;
                    model.Tube(Navy, foot, foot+Vector3.up*.85f,.035f,.035f);
                }
            }
            int steps = Mathf.Max(2, Mathf.CeilToInt((landing.y-bottom.y) / .32f));
            for (int step = 0; step <= steps; step++)
            {
                Vector3 center = Vector3.Lerp(bottom, landing, step / (float)steps);
                model.Tube(Steel, center-side, center+side, .065f, .065f);
            }
            Vector3 bridgeCenter = (landing + top)*.5f;
            model.Box(Navy, bridgeCenter-Vector3.up*.09f, new Vector3(Mathf.Abs(horizontal.x)+.35f,.16f,1.40f));
            int planks = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(horizontal.x)/.42f));
            for (int i = 0; i < planks; i++)
            {
                Vector3 center = Vector3.Lerp(landing,top,(i+.5f)/planks);
                model.Box(Steel, center, new Vector3(Mathf.Abs(horizontal.x)/planks-.018f,.035f,1.25f));
            }
            var visual = new GameObject("Steel boarding gangway");
            visual.transform.SetParent(parent, false);
            var mesh = new Mesh { name = visual.name };
            mesh.SetVertices(model._vertices);
            mesh.SetTriangles(model._triangles,0);
            mesh.SetColors(model._colors);
            mesh.RecalculateNormals();
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            visual.AddComponent<MeshRenderer>().sharedMaterial = SharedMaterial;
            var bridgeCollider = visual.AddComponent<BoxCollider>();
            bridgeCollider.center = bridgeCenter-Vector3.up*.07f;
            bridgeCollider.size = new Vector3(Mathf.Abs(horizontal.x)+.35f,.16f,1.4f);
            return visual;
        }

        public static GameObject CreateBell(Transform parent)
        {
            var model = new HarborPropModel();
            // A brass ship bell suspended from its mounted yoke, with a dark open mouth.
            model.Box(Navy, new(0,1.14f,0), new(.52f,.08f,.43f));
            model.Tube(Steel, new(-.23f,1.15f,0), new(-.23f,1.78f,0), .035f,.035f);
            model.Tube(Steel, new(.23f,1.15f,0), new(.23f,1.78f,0), .035f,.035f);
            model.Tube(Steel, new(-.23f,1.78f,0), new(.23f,1.78f,0), .045f,.045f);
            model.Profile(Gold, Vector3.zero, 12, (1.27f,.18f),(1.31f,.22f),(1.38f,.15f),(1.60f,.10f),(1.68f,.06f));
            model.Profile(Amber, Vector3.zero, 12, (1.255f,.15f),(1.28f,.15f),(1.31f,.07f));
            model.Tube(Amber, new(0,1.20f,0), new(0,1.34f,0), .035f,.025f);
            var visual = new GameObject("Mounted brass bell");
            visual.transform.SetParent(parent, false);
            var mesh = new Mesh { name = visual.name };
            mesh.SetVertices(model._vertices);
            mesh.SetTriangles(model._triangles, 0);
            mesh.SetColors(model._colors);
            mesh.RecalculateNormals();
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            visual.AddComponent<MeshRenderer>().sharedMaterial = SharedMaterial;
            return visual;
        }

        public static void Release(GameObject visual)
        {
            if (visual == null) return;
            var mf = visual.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) Object.Destroy(mf.sharedMesh);
        }

        private void Rail()
        {
            for (int i = -1; i <= 1; i++)
            {
                float x = i*1.65f;
                Box(Navy, new(x,.05f,0), new(.28f,.10f,.28f));
                Box(Teal, new(x,.55f,0), new(.115f,1.1f,.115f));
                Box(Steel, new(x,1.10f,0), new(.135f,.08f,.135f));
                Box(Gold, new(x,.85f,0), new(.122f,.18f,.122f));
            }
            Box(Teal, new(0,.98f,0), new(3.45f,.10f,.10f));
            Box(Steel, new(0,.46f,0), new(3.45f,.075f,.075f));
            Box(Navy, new(0,.12f,0), new(3.45f,.18f,.075f));
        }

        private void Station(bool water)
        {
            // Powder coated cabinet, recessed kickplate, top and front trim.
            Box(Navy, new(0,.11f,0), new(.74f,.22f,.61f));
            Box(water ? Teal : Ivory, new(0,.94f,0), new(.85f,1.64f,.65f));
            Box(Steel, new(0,1.83f,0), new(.9f,.12f,.69f));
            Box(Navy, new(0,1.35f,.335f), new(.67f,.65f,.04f));
            Box(water ? Ivory : Teal, new(0,1.73f,.35f), new(.65f,.13f,.05f));
            if (water)
            {
                Box(Steel, new(0,1.02f,.44f), new(.65f,.09f,.29f));
                Box(Navy, new(0,1.077f,.46f), new(.48f,.025f,.20f));
                Tube(Steel, new(0,1.59f,.38f), new(0,1.43f,.53f), .055f, .045f);
                Tube(Steel, new(0,1.43f,.53f), new(0,1.38f,.53f), .045f, .038f);
                Box(Coral, new(.16f,1.55f,.41f), new(.13f,.12f,.07f));
            }
            else
            {
                for (int row = 0; row < 2; row++)
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 point = new(-.24f+i*.12f, 1.11f+row*.26f,.37f);
                        Tube(i % 2 == 0 ? Coral : Teal, point, point+Vector3.up*.16f, .042f, .04f);
                        Tube(Steel, point+Vector3.up*.16f, point+Vector3.up*.18f, .029f, .029f);
                    }
                Box(Steel, new(0,1.08f,.38f), new(.61f,.035f,.12f));
                Box(Steel, new(0,1.34f,.38f), new(.61f,.035f,.12f));
                Box(Navy, new(0,.51f,.35f), new(.6f,.28f,.07f));
                Box(Steel, new(0,.41f,.42f), new(.63f,.07f,.20f));
                Box(Coral, new(.32f,.88f,.37f), new(.10f,.14f,.07f));
            }
            Box(Ivory, new(-.24f,.62f,.34f), new(.13f,.20f,.025f));
        }

        private void Trophy()
        {
            Profile(Navy, Vector3.zero, 8, (-.10f,.42f),(-.055f,.45f),(.02f,.38f));
            Profile(Amber, Vector3.zero, 8, (.02f,.32f),(.08f,.38f),(.14f,.33f));
            Shell(new(0,.12f,0), .32f, .51f);
            Shell(new(-.23f,.10f,.15f), .16f, .25f);
            Shell(new(.24f,.10f,.13f), .17f, .29f);
        }

        private void Shell(Vector3 center, float radius, float height)
        {
            Profile(Gold, center, 10, (0,radius), (height*.35f,radius*.88f), (height,radius*.49f),
                (height+.025f,radius*.44f), (height-.04f,radius*.25f));
            Profile(Amber, center, 10, (height-.04f,radius*.25f),(height*.55f,.01f));
        }

        private void Crab()
        {
            Profile(Coral, new(0,.10f,.18f), 10, (0,.20f),(.08f,.31f),(.22f,.28f),(.28f,.13f));
            // Stepped spiral shell, with the pointed spire toward the rear.
            Profile(Gold, new(0,.15f,-.12f), 12, (0,.30f),(.11f,.44f),(.35f,.37f),(.58f,.25f),(.73f,.10f),(.80f,.025f));
            Profile(Amber, new(0,.15f,-.12f), 12, (.31f,.38f),(.37f,.36f));
            Profile(Amber, new(0,.15f,-.12f), 12, (.56f,.26f),(.62f,.22f));
            for (int side = -1; side <= 1; side += 2)
            {
                for (int leg = 0; leg < 3; leg++)
                {
                    float z = -.23f + leg*.19f;
                    Vector3 knee = new(side*.40f,.19f,z);
                    Tube(Coral, new(side*.20f,.24f,z), knee, .055f, .045f);
                    Tube(Amber, knee, new(side*.55f,.04f,z+.08f), .044f,.02f);
                }
                Tube(Coral, new(side*.16f,.22f,.26f),new(side*.30f,.21f,.48f),.065f,.085f);
                Tube(Coral, new(side*.30f,.21f,.48f),new(side*.43f,.22f,.65f),.10f,.06f);
                Tube(Coral, new(side*.30f,.21f,.48f),new(side*.24f,.24f,.65f),.08f,.02f);
                Tube(Amber, new(side*.10f,.31f,.32f),new(side*.13f,.45f,.42f),.024f,.03f);
                Tube(Navy, new(side*.13f,.45f,.42f),new(side*.13f,.48f,.46f),.046f,.036f);
            }
        }

        private void Box(Color color, Vector3 center, Vector3 size)
        {
            float x = size.x/2, y = size.y/2, z = size.z/2;
            Vector3[] corners = { new(-x,-y,-z), new(x,-y,-z), new(x,-y,z), new(-x,-y,z),
                new(-x,y,-z), new(x,y,-z), new(x,y,z), new(-x,y,z) };
            int[,] faces = { {0,1,2,3},{4,7,6,5},{0,4,5,1},{1,5,6,2},{2,6,7,3},{3,7,4,0} };
            for (int i=0;i<6;i++) Quad(color, center+corners[faces[i,0]],center+corners[faces[i,1]],center+corners[faces[i,2]],center+corners[faces[i,3]]);
        }

        private void Profile(Color color, Vector3 center, int sides, params (float y,float radius)[] rings)
        {
            for (int i = 0; i < rings.Length-1; i++)
                for (int j = 0; j < sides; j++)
                {
                    float a = j * Mathf.PI*2 / sides, b = (j+1)*Mathf.PI*2/sides;
                    var low = rings[i]; var high = rings[i+1];
                    Vector3 A(float angle, (float y,float radius) ring) => center + new Vector3(Mathf.Cos(angle)*ring.radius,ring.y,Mathf.Sin(angle)*ring.radius);
                    Quad(color, A(b,low), A(a,low), A(a,high), A(b,high));
                    if (i == 0) Quad(color,center+Vector3.up*low.y,A(a,low),A(b,low),center+Vector3.up*low.y);
                    if (i == rings.Length-2) Quad(color,center+Vector3.up*high.y,A(b,high),A(a,high),center+Vector3.up*high.y);
                }
        }

        private void Tube(Color color, Vector3 start, Vector3 end, float r0, float r1)
        {
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up,(end-start).normalized);
            for (int j=0;j<6;j++)
            {
                float a=j*Mathf.PI/3, b=(j+1)*Mathf.PI/3;
                Vector3 u=rotation*new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)), v=rotation*new Vector3(Mathf.Cos(b),0,Mathf.Sin(b));
                Quad(color,start+v*r0,start+u*r0,end+u*r1,end+v*r1);
                Quad(color,start,start+u*r0,start+v*r0,start);
                Quad(color,end,end+v*r1,end+u*r1,end);
            }
        }

        private void Quad(Color color, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int n = _vertices.Count;
            _vertices.Add(a); _vertices.Add(b); _vertices.Add(c); _vertices.Add(d);
            for (int i=0;i<4;i++) _colors.Add(color);
            _triangles.Add(n); _triangles.Add(n+1); _triangles.Add(n+2);
            _triangles.Add(n); _triangles.Add(n+2); _triangles.Add(n+3);
        }
    }
}
