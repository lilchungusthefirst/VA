#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Unity.Pipeline.Commands;
using VAMainMenu;
using VAHotbar;
using VAHealth;
using VALockedCabin;
using VALanternSymbols;
using VAGeneratorWiring;
using VARadioSignal;
using VARouteDiscoveries;
using Newtonsoft.Json;

namespace VAMultiplayer
{
    // Available only in Editor/development builds, with a separate explicit test launch flag.
    // Uses normal menu actions, requests and authority checks; fixtures never save the scene.
    public static class VANetworkTestCommands
    {
        private static string lease = "";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void PrepareTestPlayer()
        {
            if (VANetworkSession.CommandLine("-va-network-test") == "1")
            { Application.runInBackground=true; Application.targetFrameRate=40; QualitySettings.vSyncCount=0; }
        }
        [CliCommand("va.coop", "test", "Exercise two running development players", Tags = new[] { "runtime" })]
        public static string Run([CliArg("action", "Test action")] string action = "status",
            [CliArg("value", "Action value")] string value = "")
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Run in Play Mode or a development player.");
            if (!Application.isEditor && VANetworkSession.CommandLine("-va-network-test") != "1")
                throw new InvalidOperationException("This player was not explicitly launched for network testing.");
            var s = VANetworkSession.Instance;
            if (action == "open") { UnityEngine.Object.FindAnyObjectByType<VAMainMenuController>().StartGame(); s=VANetworkSession.Instance; }
            if (s == null) s=VANetworkSession.Ensure();
            var w=s.World;
            switch(action)
            {
                case "host": _=s.HostAsync(value=="local"); break;
                case "join": _=s.JoinAsync(value,false,value=="LOCAL");break;
                case "ready": s.SetReady(value!="false");break;
                case "start": s.StartTogether();break;
                case "disconnect":s.SimulateDisconnectForTest();break;
                case "reconnect":_=s.ReconnectAsync();break;
                case "leave":s.LeaveSession(true);break;
                case "skip-intro":
                    var intro=UnityEngine.Object.FindAnyObjectByType<VAIntroSequence>();
                    if(intro!=null) UnityEngine.Object.Destroy(intro.gameObject);break;
                case "click":
                    var button=UnityEngine.Object.FindObjectsByType<Button>().First(b=>b.name==value&&b.IsActive()&&b.interactable);
                    button.onClick.Invoke();break;
                case "code": UnityEngine.Object.FindObjectsByType<InputField>().First(f=>f.name=="Join code").text=value;break;
                case "warp":
                    var xyz=value.Split(',').Select(float.Parse).ToArray();
                    w.Player.RestoreNetworkPose(new Vector3(xyz[0],xyz[1],xyz[2]),xyz.Length>3?xyz[3]:0,xyz.Length>4?xyz[4]:0);
                    w.Player.GetComponent<PlayerHealth>().ResetFallTracking();break;
                case "near":return JsonConvert.SerializeObject(Approach(w,value));
                case "collect":
                    var pickup=UnityEngine.Object.FindObjectsByType<HotbarPickup>().First(p=>p.name==value);
                    pickup.TryCollect(w.Hotbar);break;
                case "interact":return w.Interactor.Open(w.Interactor.FindTarget()).ToString();
                case "close-inspection":w.Interactor.Close();break;
                case "pause":w.Pause.GetType().GetMethod(value=="close"?"Resume":"TryOpen",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public)?.Invoke(w.Pause,null);break;
                case "lease":lease=value=="stop"?"":value;if(lease.Length>0)s.StartCoroutine(MaintainLease(s,lease));break;
                case "move-item":
                    var slots=value.Split(',').Select(int.Parse).ToArray();w.Backpack.Store.MoveOrSwap(slots[0],slots[1],w.Backpack.Store.Revision);break;
                case "select":w.Hotbar.SelectSlot(int.Parse(value));break;
                case "backpack": w.Backpack.SetOpen(value!="close");break;
                case "grant-salts": w.Hotbar.TryAdd(s.Config.smellingSalts); break;
                case "use-item": w.Player.GetComponent<HealthConsumables>().TryUseSelected(); break;
                case "revive-wall":
                    var existingWall=GameObject.Find("Revive Test Wall");
                    if(value=="remove") { if(existingWall!=null) UnityEngine.Object.Destroy(existingWall); break; }
                    var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.name="Revive Test Wall";
                    wall.transform.position=w.Player.transform.position+w.Player.transform.forward*.65f;
                    wall.transform.localScale=new Vector3(3,3,.15f);break;
                case "damage":w.Player.GetComponent<PlayerHealth>().TakeDamage(float.Parse(value));break;
                case "consume":
                    var healthUse=w.Player.GetComponent<HealthConsumables>();
                    healthUse.NetworkUse?.Invoke(w.Backpack.Store.Get(20+w.Hotbar.SelectedIndex));break;
                case "cabin":UnityEngine.Object.FindAnyObjectByType<CabinSharedState>().Submit(value);break;
                case "lantern":
                    var l=value.Split(',');return (l[0]=="switch"?w.LanternPuzzle.RequestSwitch(int.Parse(l[1])):w.LanternPuzzle.RequestReward(int.Parse(l[1]))).ToString();
                case "generator":
                    var g=value.Split(',');return w.Generator.Request(UnityEngine.Object.FindObjectsByType<GeneratorPlayer>().First(p=>p.localOwner),
                        (GeneratorCommandKind)Enum.Parse(typeof(GeneratorCommandKind),g[0]),g.Length>1?int.Parse(g[1]):-1,g.Length>2?int.Parse(g[2]):-1).ToString();
                case "radio":
                    var r=value.Split(',');return w.Radio.Request(UnityEngine.Object.FindObjectsByType<RadioPlayer>().First(p=>p.localOwner),
                        (RadioCommandKind)Enum.Parse(typeof(RadioCommandKind),r[0]),(RadioStation)Enum.Parse(typeof(RadioStation),r[1]),
                        r.Length>2?float.Parse(r[2]):0,r.Length>3?float.Parse(r[3]):0).ToString();
                case "moment":UnityEngine.Object.FindAnyObjectByType<TrailMomentDirector>().ApplySharedMoment(value,0,false);break;
                case "catalog":return JsonConvert.SerializeObject(new {
                    pickups=UnityEngine.Object.FindObjectsByType<HotbarPickup>().Select(p=>new {p.name,id=p.GetComponent<VANetworkPickupId>().id,item=p.item.name,pos=V(p.transform.position)}),
                    targets=UnityEngine.Object.FindObjectsByType<CabinInteractable>().Select(t=>new {t.name,kind=t.kind.ToString(),action=t.action?.GetType().Name,pos=V(t.transform.position)}),
                    moments=UnityEngine.Object.FindAnyObjectByType<TrailMomentDirector>().moments.Select(m=>new{m.name,m.momentId,pos=V(m.transform.position)})});
                case "screenshot":ScreenCapture.CaptureScreenshot(value);break;
            }
            return JsonConvert.SerializeObject(new {
                stage=s.State.ToString(),s.IsHost,s.JoinCode,s.PartnerConnected,s.GuestReady,s.MatchStarted,s.Status,s.Error,s.HasReconnect,
                scene=SceneManager.GetActiveScene().path,frame=Time.frameCount,scale=Time.timeScale,focused=Application.isFocused,
                world=w==null?null:new {
                    w.Initialized,w.HasBaseline,pos=V(w.Player.transform.position),eye=V(w.Hotbar.playerCamera.transform.position),
                    rotation=V(w.Hotbar.playerCamera.transform.eulerAngles),movement=w.Player.enabled,grounded=w.Player.IsGrounded,
                    health=w.Player.GetComponent<PlayerHealth>().CurrentHealth,
                    down=w.Player.GetComponent<PlayerHealth>().IsUnconscious,kinematic=w.Player.GetComponent<Rigidbody>().isKinematic,hotbarEnabled=w.Hotbar.enabled,input=w.Hotbar.inputEnabled,revivalHint=w.RevivalHint,useEnabled=w.Player.GetComponent<HealthConsumables>().enabled,backpackOpen=w.Backpack.IsOpen,
                    inventory=w.Backpack.Store==null?null:Enumerable.Range(0,24).Select(i=>w.Backpack.Store.Get(i)?.name).ToArray(),
                    target=w.Interactor.FindTarget()?.name,
                    cabin=UnityEngine.Object.FindAnyObjectByType<CabinSharedState>().Snapshot,
                    lantern=w.LanternPuzzle.Snapshot,generator=w.Generator.Snapshot,radio=w.Radio.Snapshot,
                    pickups=UnityEngine.Object.FindObjectsByType<HotbarPickup>().Count(p=>!p.IsCollected),
                    partner=GameObject.Find(s.IsHost?"Online Partner - PLAYER 2":"Online Partner - PLAYER 1")!=null,
                    cameras=UnityEngine.Object.FindObjectsByType<Camera>().Count(c=>c.enabled),
                    books=UnityEngine.Object.FindAnyObjectByType<CabinQuestProgress>().ReadMask,
                    guest=s.IsHost?s.GuestInventory:null,
                    guestPosition=s.GuestPose==null?null:V(s.GuestPose.position)
                },
                buttons=UnityEngine.Object.FindObjectsByType<Button>().Where(b=>b.IsActive()).Select(b=>new {b.name,b.interactable,text=b.GetComponentInChildren<Text>()?.text}),
                messages=UnityEngine.Object.FindObjectsByType<Text>().Where(t=>t.isActiveAndEnabled&&t.transform.IsChildOf(s.transform)).Select(t=>t.text)
            });
        }
        private static float[] V(Vector3 v)=>new[]{v.x,v.y,v.z};
        private static IEnumerator MaintainLease(VANetworkSession s,string value)
        {
            while(!string.IsNullOrEmpty(value)&&lease==value&&s.World!=null&&s.State==VANetworkSession.Stage.Playing)
            {
                if(value=="generator")s.World.Generator.Request(UnityEngine.Object.FindObjectsByType<GeneratorPlayer>().First(p=>p.localOwner),GeneratorCommandKind.Heartbeat);
                else s.World.Radio.Request(UnityEngine.Object.FindObjectsByType<RadioPlayer>().First(p=>p.localOwner),RadioCommandKind.Heartbeat,(RadioStation)Enum.Parse(typeof(RadioStation),value));
                yield return new WaitForSecondsRealtime(.18f);
            }
        }
        private static object Approach(VANetworkWorld w,string name)
        {
            var target=GameObject.Find(name);if(target==null)throw new Exception("Target not found: "+name);
            var collider=target.GetComponent<Collider>()??target.GetComponentInChildren<Collider>();
            Vector3 aim=collider!=null?collider.bounds.center:target.transform.position;
            var playerCollider=w.Player.GetComponent<CapsuleCollider>();float half=playerCollider.bounds.extents.y;
            Vector3 eyeOffset=w.Hotbar.playerCamera.transform.position-w.Player.transform.position;
            foreach(float radius in new[]{.65f,.9f,1.2f,1.6f}) for(int i=0;i<24;i++)
            {
                float a=i*Mathf.PI/12;Vector3 candidate=aim+new Vector3(Mathf.Sin(a)*radius,0,Mathf.Cos(a)*radius);
                if(!Physics.Raycast(candidate+Vector3.up*.25f,Vector3.down,out var ground,5,w.Player.groundMask,QueryTriggerInteraction.Ignore)||ground.normal.y<.65f)continue;
                Vector3 pos=ground.point+Vector3.up*(half+.025f);
                if(Mathf.Abs(pos.y-aim.y)>1.5f)continue;
                var look=Quaternion.LookRotation(aim-(pos+eyeOffset));
                w.Player.RestoreNetworkPose(pos,look.eulerAngles.y,Mathf.DeltaAngle(0,look.eulerAngles.x));Physics.SyncTransforms();
                look=Quaternion.LookRotation(aim-w.Hotbar.playerCamera.transform.position);
                w.Player.RestoreNetworkPose(pos,look.eulerAngles.y,Mathf.DeltaAngle(0,look.eulerAngles.x));Physics.SyncTransforms();
                bool seen=w.Interactor.FindTarget()?.gameObject==target;
                if(target.GetComponent<HotbarPickup>()!=null)
                    seen=Physics.Raycast(w.Hotbar.playerCamera.transform.position,w.Hotbar.playerCamera.transform.forward,out var hit,w.Hotbar.pickupDistance,w.Hotbar.raycastLayers,QueryTriggerInteraction.Ignore)&&hit.collider.GetComponentInParent<HotbarPickup>()==target.GetComponent<HotbarPickup>();
                if(seen){w.Player.GetComponent<PlayerHealth>().ResetFallTracking();return new{found=true,pos=V(pos),rotation=V(look.eulerAngles),name};}
            }
            return new{found=false,name};
        }
    }
}
#endif
