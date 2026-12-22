using System.Collections.Generic;
using Barnacle.Barnacles;
using Barnacle.Core;
using Barnacle.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Barnacle.Harbor
{
    // A maintenance key is uncovered through the player's own hull work. Keys open walk-in service cabins.
    public sealed class HarborSecrets : MonoBehaviour
    {
        private enum Stage { Hidden, RevealPending, KeyVisible, KeyOwned, DoorOpen, Recovered }
        private sealed class Secret
        {
            public Stage State;
            public int Peeled;
            public Vector3 Discovery, Normal, DropTarget;
            public float DropTime;
            public Transform Root;
            public GameObject Key, Cabin, Door, Module;
        }

        private static readonly int[] RevealAt = {45,180,500,750,1000,1500};
        private readonly Secret[] _secrets = new Secret[HarborEconomyManager.MaxZones];
        private readonly List<GameObject> _models = new();
        private BarnacleClusterField _field;
        private HarborEconomyManager _economy;
        private HarborPlayerController _player;
        private HarborVitalsAndBag _vitals;
        private HarborBayDirector _director;
        public string Prompt { get; private set; }
        private int _selected=-1, _lastUseFrame=-1;
        private bool _wasUseHeld;

        public static bool ClaimsUse()
        {
            var instance=FindAnyObjectByType<HarborSecrets>();
            return instance!=null && (instance.Prompt!=null || instance._lastUseFrame==Time.frameCount);
        }

        public void Initialize(BarnacleClusterField field,HarborEconomyManager economy,HarborPlayerController player,
            HarborVitalsAndBag vitals,HarborBayDirector director)
        {
            _field=field; _economy=economy; _player=player; _vitals=vitals; _director=director;
            for(int i=0;i<_secrets.Length;i++) _secrets[i]=new Secret();
            _field.OnShellPeeled+=ShellPeeled;
        }

        private void ShellPeeled(int zone,Vector3 point,Vector3 normal)
        {
            var secret=_secrets[zone];
            if(secret.State!=Stage.Hidden || ++secret.Peeled<RevealAt[zone]) return;
            secret.Discovery=point;
            secret.Normal=normal;
            secret.State=Stage.RevealPending;
        }

        private void Reveal(int zone, Secret secret)
        {
            var root=new GameObject("Zone "+(zone+1)+" service cache").transform;
            root.SetParent(transform,false);
            secret.Root=root;
            Vector3 receiver=_director.GetLocalSellReceiver(zone,secret.Discovery);
            Vector3 cabinPosition=FindCabinGround(receiver);
            Vector3 facing=receiver-cabinPosition;
            facing.y=0;
            root.SetPositionAndRotation(cabinPosition,Quaternion.LookRotation(facing.sqrMagnitude>.01f?facing:Vector3.forward));
            secret.Cabin=HarborPropModel.CreateCacheCabin(root);
            secret.Door=HarborPropModel.CreateCacheDoor(root);
            secret.Door.transform.localPosition=new Vector3(-.62f,.05f,1.54f);
            secret.Module=HarborPropModel.CreateSecretVisual(root,false,true);
            secret.Module.transform.localPosition=new Vector3(0,.13f,-.62f);
            secret.Module.SetActive(false);
            _models.Add(secret.Cabin); _models.Add(secret.Door); _models.Add(secret.Module);
            var sign=new GameObject("Maintenance label").AddComponent<TextMesh>();
            sign.transform.SetParent(root,false);
            sign.transform.localPosition=new Vector3(0,2.56f,1.58f);
            sign.transform.localRotation=Quaternion.Euler(0,180,0);
            sign.text="LOCKED CACHE";
            sign.fontSize=44; sign.characterSize=.024f; sign.anchor=TextAnchor.MiddleCenter;
            sign.fontStyle=FontStyle.Bold; sign.color=new Color(.05f,.17f,.21f);
            WorldSignDepth.Apply(sign);
            secret.Key=HarborPropModel.CreateSecretVisual(transform,true);
            _models.Add(secret.Key);
            Vector3 start=secret.Discovery+secret.Normal*.30f;
            secret.Key.transform.position=start;
            if(Physics.Raycast(start+Vector3.up*.35f,Vector3.down,out var hit,40,~0,QueryTriggerInteraction.Ignore)
                && Mathf.Abs(hit.point.y-_player.transform.position.y)<3f)
                secret.DropTarget=hit.point+Vector3.up*.25f;
            else
            {
                Vector3 near=_player.transform.position+_player.transform.forward*1.3f;
                secret.DropTarget=Physics.Raycast(near,Vector3.down,out hit,4,~0,QueryTriggerInteraction.Ignore)
                    ? hit.point+Vector3.up*.25f : near-Vector3.up*.45f;
            }
            secret.Discovery=start;
            secret.DropTime=Time.time;
            secret.State=Stage.KeyVisible;
            _vitals?.ShowBanner("A brass maintenance key fell from the hull! Find the locked service cache.",4.2f);
        }

        private Vector3 FindCabinGround(Vector3 receiver)
        {
            Vector3[] offsets={new(-5,0,3),new(5,0,3),new(-6,0,-4),new(6,0,-4),new(0,0,-7),new(0,0,8),new(-10,0,3),new(10,0,3),new(-7,0,8),new(7,0,8)};
            foreach(var offset in offsets)
            {
                Vector3 candidate=receiver+offset;
                if(!Physics.Raycast(candidate+Vector3.up*3,Vector3.down,out var floor,7,~0,QueryTriggerInteraction.Ignore)) continue;
                Vector3 ground=floor.point;
                if(floor.normal.y<.9f || Mathf.Abs(ground.y-1.05f)>1f) continue;
                if(!Physics.CheckBox(ground+Vector3.up*1.5f,new Vector3(1.65f,1.35f,1.65f),
                    Quaternion.identity,~0,QueryTriggerInteraction.Ignore)) return ground;
            }
            Vector3 fallback=receiver+new Vector3(-5,0,3);
            fallback.y=1.05f;
            return fallback;
        }

        private void Update()
        {
            Prompt=null;
            _selected=-1;
            bool held=Keyboard.current?.eKey.isPressed==true || Gamepad.current?.buttonNorth.isPressed==true;
            bool pressed=held&&!_wasUseHeld;
            _wasUseHeld=held;
            if(_field==null || _player==null || _economy==null) return;
            Vector3 player=_player.transform.position;
            int selected=-1;
            float nearest=float.PositiveInfinity;
            for(int zone=0;zone<_secrets.Length;zone++)
            {
                var secret=_secrets[zone];
                if(secret.State==Stage.RevealPending) Reveal(zone,secret);
                if(secret.State==Stage.KeyVisible)
                {
                    float t=Mathf.Clamp01((Time.time-secret.DropTime)/.55f);
                    secret.Key.transform.position=Vector3.Lerp(secret.Discovery,secret.DropTarget,t*t)+Vector3.up*(t>=1?.08f*Mathf.Sin(Time.time*3f):.30f*Mathf.Sin(Mathf.PI*t));
                    secret.Key.transform.Rotate(Vector3.up,75*Time.deltaTime,Space.World);
                    if(t<1 || _economy.IsShopOpen || _economy.IsCutscenePlaying) continue;
                    Select(zone,"Recover maintenance key",secret.Key.transform.position,2.6f);
                }
                else if(secret.State==Stage.KeyOwned)
                    Select(zone,"Unlock service cabin",secret.Root.TransformPoint(new Vector3(0,1,1.7f)),2.7f);
                else if(secret.State==Stage.DoorOpen)
                {
                    Vector3 local=secret.Root.InverseTransformPoint(player);
                    if(Mathf.Abs(local.x)<1.3f && local.z<1.2f && local.z>-1.35f)
                        Select(zone,"Recover collection module (+8% reach)",secret.Module.transform.position+Vector3.up*.65f,1.8f);
                }
            }

            if(selected<0 || _economy.IsShopOpen || _economy.IsCutscenePlaying) { Prompt=null; return; }
            _selected=selected;
            if(pressed) TryInteract();

            void Select(int zone,string prompt,Vector3 position,float radius)
            {
                float sq=(player-position).sqrMagnitude;
                if(sq>=nearest||sq>radius*radius) return;
                selected=zone; nearest=sq; Prompt=prompt;
            }
        }

        public bool TryInteract()
        {
            if(_selected<0 || Prompt==null || _economy.IsShopOpen || _economy.IsCutscenePlaying) return false;
            int selected=_selected;
            var target=_secrets[selected];
            _lastUseFrame=Time.frameCount;
            switch(target.State)
            {
                case Stage.KeyVisible:
                    target.Key.SetActive(false);
                    target.State=Stage.KeyOwned;
                    _vitals?.ShowBanner("Maintenance key found — open the nearby service cabin.",3);
                    break;
                case Stage.KeyOwned:
                    target.Door.transform.localRotation=Quaternion.Euler(0,-105,0);
                    target.Module.SetActive(true);
                    target.State=Stage.DoorOpen;
                    _vitals?.ShowBanner("Service cabin unlocked. The collection module is inside.",3);
                    break;
                case Stage.DoorOpen:
                    if(!_economy.RecoverSecretModule(selected)) return false;
                    target.State=Stage.Recovered;
                    target.Module.SetActive(false);
                    _vitals?.ShowBanner("Recovered module — collection reach +8% permanently!",4);
                    break;
                default: return false;
            }
            Prompt=null;
            _selected=-1;
            return true;
        }

        private void OnDestroy()
        {
            if(_field!=null) _field.OnShellPeeled-=ShellPeeled;
            foreach(var model in _models) HarborPropModel.Release(model);
            _models.Clear();
        }
    }
}
