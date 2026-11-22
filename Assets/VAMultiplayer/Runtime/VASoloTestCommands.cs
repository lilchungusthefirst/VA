#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Unity.Pipeline.Commands;
using Newtonsoft.Json;
using VAMainMenu;
using VAMultiplayer;
using VAHotbar;
using VAHealth;
using VALockedCabin;
using VALanternSymbols;
using VAGeneratorWiring;
using VARadioSignal;

// Development-only interaction fixtures. Never present in the distributable release.
public static class VASoloTestCommands
{
    private static bool radioLease;
    private static T Find<T>() where T:UnityEngine.Object => UnityEngine.Object.FindAnyObjectByType<T>();
    [CliCommand("va.solo", "test", "Verify one-player gameplay through normal interaction requests", Tags=new[]{"runtime"})]
    public static string Run([CliArg("action", "Test action")] string action="status", [CliArg("value", "Action value")] string value="")
    {
        if(!Application.isPlaying || (!Application.isEditor && VANetworkSession.CommandLine("-va-network-test")!="1"))
            throw new InvalidOperationException("Use an explicitly launched development test player.");
        var player=Find<mvmt>();var interactor=Find<CabinInteractor>();var hotbar=Find<HotbarController>();
        var generator=Find<GeneratorPuzzleState>();var radio=Find<RadioPuzzleState>();
        switch(action)
        {
            case "click": UnityEngine.Object.FindObjectsByType<Button>().First(b=>b.name==value&&b.IsActive()&&b.interactable).onClick.Invoke(); break;
            case "near": return JsonConvert.SerializeObject(Approach(player,hotbar,interactor,value));
            case "interact": return interactor.Open(interactor.FindTarget()).ToString();
            case "close": interactor.Close(); Find<GeneratorPlayer>().ClosePanel(); Find<RadioPlayer>().Close(); break;
            case "cabin": return Find<CabinSharedState>().Submit(value).ToString();
            case "collect": var pickup=GameObject.Find(value).GetComponent<HotbarPickup>();return pickup.TryCollect(hotbar).ToString();
            case "select": hotbar.SelectSlot(int.Parse(value)); break;
            case "use": return Find<HealthConsumables>().TryUseSelected().ToString();
            case "lantern": var l=value.Split(',');return (l[0]=="switch"?Find<LanternPuzzleState>().RequestSwitch(int.Parse(l[1])):Find<LanternPuzzleState>().RequestReward(int.Parse(l[1]))).ToString();
            case "generator": var g=value.Split(',');return generator.Request(Find<GeneratorPlayer>(),(GeneratorCommandKind)Enum.Parse(typeof(GeneratorCommandKind),g[0]),g.Length>1?int.Parse(g[1]):-1,g.Length>2?int.Parse(g[2]):-1).ToString();
            case "radio": var r=value.Split(',');return radio.Request(Find<RadioPlayer>(),(RadioCommandKind)Enum.Parse(typeof(RadioCommandKind),r[0]),(RadioStation)Enum.Parse(typeof(RadioStation),r[1]),r.Length>2?float.Parse(r[2]):0,r.Length>3?float.Parse(r[3]):0).ToString();
            case "lease": radioLease=value!="stop";if(radioLease)radio.StartCoroutine(MaintainLease(radio,Find<RadioPlayer>()));break;
            case "pause": if(value=="close")Find<VAPause.VAPauseMenu>().Resume();else return Find<VAPause.VAPauseMenu>().TryOpen().ToString();break;
            case "return": var pause=Find<VAPause.VAPauseMenu>();if(!pause.IsOpen)pause.TryOpen();pause.RequestReturnToMenu();pause.ConfirmExit();break;
            case "damage": Find<PlayerHealth>().TakeDamage(float.Parse(value));break;
            case "catalog":return JsonConvert.SerializeObject(new {
                targets=UnityEngine.Object.FindObjectsByType<CabinInteractable>().Select(t=>new {t.name,action=t.action?.GetType().Name,pos=V(t.transform.position)}),
                pickups=UnityEngine.Object.FindObjectsByType<HotbarPickup>().Select(p=>new {p.name,item=p.item.name,pos=V(p.transform.position)})});
        }
        var session=VANetworkSession.Instance;var health=Find<PlayerHealth>();var intro=Find<VAIntroSequence>();
        return JsonConvert.SerializeObject(new {mode=VAGameMode.Current.ToString(),isEditor=Application.isEditor,scene=SceneManager.GetActiveScene().path,frame=Time.frameCount,scale=Time.timeScale,focused=Application.isFocused,
            intro=intro!=null,networkCreated=session!=null&&session.Network!=null,online=session!=null&&session.IsOnline,worldBound=session!=null&&session.World!=null,
            generator=generator==null?null:generator.Snapshot,generatorSolo=generator!=null&&generator.SoloMode,
            radio=radio==null?null:radio.Snapshot,radioSolo=radio!=null&&radio.SoloMode,
            cabin=Find<CabinSharedState>()?.Snapshot,lantern=Find<LanternPuzzleState>()?.Snapshot,
            health=health==null?0:health.CurrentHealth,down=health!=null&&health.IsUnconscious,
            position=player==null?null:V(player.transform.position),movement=player!=null&&player.enabled,grounded=player!=null&&player.IsGrounded,
            target=interactor?.FindTarget()?.name,selected=hotbar?.SelectedItem?.name,
            buttons=UnityEngine.Object.FindObjectsByType<Button>().Where(b=>b.IsActive()).Select(b=>new {b.name,b.interactable})});
    }
    private static IEnumerator MaintainLease(RadioPuzzleState puzzle,RadioPlayer actor)
    {
        while(radioLease&&puzzle!=null&&puzzle.Snapshot.phase<RadioPhase.Rescue)
        {puzzle.Request(actor,RadioCommandKind.Heartbeat,RadioStation.Radio);yield return new WaitForSecondsRealtime(.18f);}
    }
    private static float[] V(Vector3 v)=>new[]{v.x,v.y,v.z};
    private static object Approach(mvmt player,HotbarController hotbar,CabinInteractor interactor,string name)
    {
        var target=GameObject.Find(name);if(target==null)throw new Exception("Target not found: "+name);
        var collider=target.GetComponent<Collider>()??target.GetComponentInChildren<Collider>();
        Vector3 aim=collider!=null?collider.bounds.center:target.transform.position;
        float half=player.GetComponent<CapsuleCollider>().bounds.extents.y;
        Vector3 eyeOffset=hotbar.playerCamera.transform.position-player.transform.position;
        foreach(float radius in new[]{.65f,.9f,1.2f,1.6f})for(int i=0;i<24;i++)
        {
            float a=i*Mathf.PI/12;Vector3 candidate=aim+new Vector3(Mathf.Sin(a)*radius,0,Mathf.Cos(a)*radius);
            if(!Physics.Raycast(candidate+Vector3.up*.25f,Vector3.down,out var ground,5,player.groundMask,QueryTriggerInteraction.Ignore)||ground.normal.y<.65f)continue;
            Vector3 pos=ground.point+Vector3.up*(half+.025f);if(Mathf.Abs(pos.y-aim.y)>1.5f)continue;
            var look=Quaternion.LookRotation(aim-(pos+eyeOffset));
            player.RestoreNetworkPose(pos,look.eulerAngles.y,Mathf.DeltaAngle(0,look.eulerAngles.x));Physics.SyncTransforms();
            look=Quaternion.LookRotation(aim-hotbar.playerCamera.transform.position);
            player.RestoreNetworkPose(pos,look.eulerAngles.y,Mathf.DeltaAngle(0,look.eulerAngles.x));Physics.SyncTransforms();
            bool seen=interactor.FindTarget()?.gameObject==target;
            var pickup=target.GetComponent<HotbarPickup>();
            if(pickup!=null)seen=Physics.Raycast(hotbar.playerCamera.transform.position,hotbar.playerCamera.transform.forward,out var hit,hotbar.pickupDistance,hotbar.raycastLayers,QueryTriggerInteraction.Ignore)&&hit.collider.GetComponentInParent<HotbarPickup>()==pickup;
            if(seen){player.GetComponent<PlayerHealth>().ResetFallTracking();return new {found=true,pos=V(pos),name};}
        }
        return new {found=false,name};
    }
}
#endif
