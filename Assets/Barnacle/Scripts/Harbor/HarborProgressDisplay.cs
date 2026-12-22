using System;
using System.Collections.Generic;
using Barnacle.Barnacles;
using Barnacle.Core;
using UnityEngine;

namespace Barnacle.Harbor
{
    // The main dock records the player's real deliveries as a physical stack of processed shell cargo.
    public sealed class HarborProgressDisplay : MonoBehaviour
    {
        private HarborEconomyManager _economy;
        private Transform _yard, _heap;
        private Mesh _heapMesh;
        private Material _heapMaterial;
        private readonly List<GameObject> _containers=new();
        private GameObject _crane,_warehouse,_terminal;
        private TextMesh _sign;
        private double _seenSold=-1;
        private int _seenLevel=-1;
        private float _nextUpdate;

        public void Initialize(HarborEconomyManager economy)
        {
            _economy=economy;
            _yard=new GameObject("Main market recovery yard").transform;
            _yard.SetParent(transform,false);
            _yard.position=new Vector3(-25,1.05f,11);
            var catalog=HarborWorkload.Current;
            // Prebuilt cargo rows are revealed when real sales and harbor milestones are reached.
            for(int i=0;i<18;i++)
            {
                float height=0;
                if(i>=9 && _containers.Count>=9)
                {
                    var bottomRenderers=_containers[i-9].GetComponentsInChildren<Renderer>(true);
                    if(bottomRenderers.Length>0)
                    {
                        Bounds bottom=bottomRenderers[0].bounds;
                        foreach(var renderer in bottomRenderers) bottom.Encapsulate(renderer.bounds);
                        height=bottom.max.y-_yard.position.y;
                    }
                }
                Vector3 position=new((i%3)*4.7f-4.7f,height,(i/3%3)*4.7f-4.7f);
                var container=Place(catalog.container,position,4.6f,i%2*90f);
                if(container!=null) _containers.Add(container);
            }
            _crane=Place(catalog.crane,new Vector3(-5,0,11),17,20);
            _warehouse=Place(GameObject.Find("Z3Warehouse"),new Vector3(-6,0,23),13,90);
            _terminal=Place(GameObject.Find("Z6GrandPortTerminal"),new Vector3(7,0,23),15,90);
            BuildShellHeap();
            _sign=new GameObject("Recovered cargo inventory").AddComponent<TextMesh>();
            _sign.transform.SetParent(_yard,false);
            _sign.transform.localPosition=new Vector3(0,3.2f,-6);
            _sign.text="RECOVERY YARD";
            _sign.fontSize=56; _sign.characterSize=.052f; _sign.anchor=TextAnchor.MiddleCenter;
            _sign.fontStyle=FontStyle.Bold; _sign.color=new Color(.98f,.84f,.44f);
            WorldSignDepth.Apply(_sign);
            Refresh();
        }

        private GameObject Place(GameObject prefab,Vector3 local,float size,float yaw)
        {
            if(prefab==null) return null;
            var prop=Instantiate(prefab,_yard);
            prop.transform.localPosition=local;
            prop.transform.localRotation=Quaternion.Euler(0,yaw,0);
            var renderers=prop.GetComponentsInChildren<Renderer>();
            if(renderers.Length==0) return prop;
            Bounds bounds=renderers[0].bounds;
            foreach(var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            float factor=size/Mathf.Max(.01f,bounds.size.x,bounds.size.y,bounds.size.z);
            prop.transform.localScale*=factor;
            prop.transform.position+=Vector3.up*((_yard.position.y+local.y-bounds.min.y)*factor);
            prop.SetActive(false);
            return prop;
        }

        private void BuildShellHeap()
        {
            Mesh shell=BarnacleMeshGenerator.CreateLowPolyBarnacleMesh(true);
            var parts=new CombineInstance[85];
            var rng=new System.Random(21);
            for(int i=0;i<parts.Length;i++)
            {
                float radius=Mathf.Sqrt((float)rng.NextDouble());
                float angle=(float)rng.NextDouble()*Mathf.PI*2;
                Vector3 point=new(Mathf.Cos(angle)*radius,Mathf.Pow(1-radius,1.2f)*.85f,Mathf.Sin(angle)*radius);
                parts[i]=new CombineInstance{mesh=shell,transform=Matrix4x4.TRS(point,Quaternion.Euler(0,i*43%360,i*19%20),Vector3.one*.22f)};
            }
            _heapMesh=new Mesh{name="Processed shell heap"};
            _heapMesh.CombineMeshes(parts,true,true);
            Destroy(shell);
            _heap=new GameObject("Recovered shell stockpile").transform;
            _heap.SetParent(_yard,false);
            _heap.localPosition=new Vector3(0,0,-5);
            _heap.gameObject.AddComponent<MeshFilter>().sharedMesh=_heapMesh;
            _heapMaterial=new Material(HarborPropModel.LoadVertexLitShader());
            _heap.gameObject.AddComponent<MeshRenderer>().sharedMaterial=_heapMaterial;
        }

        private void Update()
        {
            if(_economy==null || Time.unscaledTime<_nextUpdate) return;
            _nextUpdate=Time.unscaledTime+.5f;
            if(_seenSold!=_economy.LifetimeBarnaclesSold || _seenLevel!=_economy.DockHqLevel) Refresh();
            if(Camera.main!=null)
            {
                Vector3 away=_sign.transform.position-Camera.main.transform.position;
                away.y=0;
                _sign.GetComponent<MeshRenderer>().enabled=away.sqrMagnitude<80*80;
                if(away.sqrMagnitude>.01f) _sign.transform.rotation=Quaternion.LookRotation(away);
            }
        }

        private void Refresh()
        {
            _seenSold=_economy.LifetimeBarnaclesSold;
            _seenLevel=_economy.DockHqLevel;
            int show=Mathf.Clamp((int)Math.Log10(1+_seenSold)+(_seenLevel-1)*2,0,_containers.Count);
            for(int i=0;i<_containers.Count;i++) _containers[i].SetActive(i<show);
            if(_crane!=null) _crane.SetActive(_seenLevel>=3);
            if(_warehouse!=null) _warehouse.SetActive(_seenLevel>=4);
            if(_terminal!=null) _terminal.SetActive(_seenLevel>=5);
            _heap.gameObject.SetActive(_seenSold>0);
            float scale=Mathf.Clamp(.5f+(float)Math.Log10(1+_seenSold)*.45f,.5f,3.2f);
            _heap.localScale=new Vector3(scale,scale*.75f,scale);
            _sign.text=$"SHIPYARD  { _seenLevel }/6\n{BigNumberFormatter.Format(_seenSold)} shells recovered";
        }

        private void OnDestroy()
        {
            if(_heapMesh!=null) Destroy(_heapMesh);
            if(_heapMaterial!=null) Destroy(_heapMaterial);
        }
    }
}
