using System;
using UnityEngine;
using VALanternSymbols;
using VARouteDiscoveries;

namespace VAMultiplayer
{
    public sealed class VANetworkAvatar : IDisposable
    {
        public GameObject Root { get; }
        public Camera Eye { get; }
        private readonly Transform visual, leftArm, rightArm, leftLeg, rightLeg, head;
        private readonly Transform label;
        private readonly GameObject lamp;
        private readonly LanternBeam beam;
        private readonly TrailParticipant participant;
        private readonly float height;
        private NetPose target;
        private Vector3 lastPosition;
        private float pace;
        private bool placed;
        private Material jacket;
        private TextMesh nameLabel;
        private string playerName;
        public VANetworkAvatar(VAMultiplayerConfig config,float playerHeight,string name,bool blue)
        {
            height=playerHeight; playerName=name;
            Root=new GameObject("Online Partner - "+name);
            var eye=new GameObject("Partner Eye");eye.transform.SetParent(Root.transform,false);
            Eye=eye.AddComponent<Camera>();Eye.enabled=false;Eye.nearClipPlane=.03f;
            var light=eye.AddComponent<Light>();light.type=LightType.Spot;light.range=12;light.spotAngle=58;light.innerSpotAngle=35;
            light.intensity=3.8f;light.color=new Color(1,.83f,.59f);light.shadows=LightShadows.Soft;light.enabled=false;
            beam=eye.AddComponent<LanternBeam>();beam.spot=light;beam.ownerRoot=Root.transform;
            participant=Root.AddComponent<TrailParticipant>();
            var model=UnityEngine.Object.Instantiate(config.partnerPrefab,Root.transform);
            model.name="Partner Visual";visual=model.transform;visual.localScale=Vector3.one*(height/2f);
            leftArm=visual.Find("Left Arm");rightArm=visual.Find("Right Arm");leftLeg=visual.Find("Left Leg");rightLeg=visual.Find("Right Leg");head=visual.Find("Head");
            lamp=visual.Find("Right Arm/Lantern").gameObject;
            if(blue)
            {
                foreach(var renderer in model.GetComponentsInChildren<Renderer>())
                {
                    if(renderer.sharedMaterial==null||!renderer.sharedMaterial.name.Contains("Jacket"))continue;
                    if(jacket==null){jacket=new Material(renderer.sharedMaterial);jacket.SetColor("_BaseColor",new Color(.055f,.15f,.3f));}
                    renderer.sharedMaterial=jacket;
                }
            }
            var textObject=new GameObject("Partner Name");textObject.transform.SetParent(visual,false);label=textObject.transform;
            label.localPosition=new Vector3(0,2.16f,0);
            var text=textObject.AddComponent<TextMesh>(); nameLabel=text;text.text=name;text.font=config.font;text.fontSize=38;text.characterSize=.048f;
            text.anchor=TextAnchor.MiddleCenter;text.color=new Color(1,.83f,.3f);
            if(config.font!=null)text.GetComponent<MeshRenderer>().sharedMaterial=config.font.material;
        }
        public void SetPose(NetPose pose,bool snap=false)
        {
            target=pose;
            Vector3 oldPosition=visual.position;Quaternion oldRotation=visual.rotation;
            Root.transform.SetPositionAndRotation(pose.position,pose.rotation);
            Eye.transform.SetPositionAndRotation(pose.eye,pose.view);
            beam.SetEmission(pose.lantern&&pose.health>0);
            participant.enabled=pose.health>0;participant.remoteBusy=pose.busy;
            if(!placed||snap)
            {visual.position=pose.position-Vector3.up*(height*.5f);visual.rotation=pose.rotation;lastPosition=pose.position;placed=true;}
            else{visual.position=oldPosition;visual.rotation=oldRotation;}
            lamp.SetActive(pose.lantern && pose.health > 0);
            nameLabel.text=pose.health<=0 ? playerName+" - DOWN" : playerName;
        }
        public void Tick(float delta,Camera localCamera)
        {
            if(target==null||!placed)return;
            float blend=1-Mathf.Exp(-16*delta);
            Vector3 destination=target.position-Vector3.up*(height*(target.health<=0?.4f:.5f));
            float speed=delta>0?Mathf.Min(8,Vector3.Distance(visual.position,destination)/Mathf.Max(.01f,delta)):0;
            visual.position=Vector3.Lerp(visual.position,destination,blend);
            var desiredRotation=target.health<=0?target.rotation*Quaternion.Euler(0,0,85):target.rotation;
            visual.rotation=Quaternion.Slerp(visual.rotation,desiredRotation,blend);
            bool moving=target.health>0&&(visual.position-lastPosition).sqrMagnitude>.000001f;
            if(moving)pace+=delta*8;
            float swing=moving?Mathf.Sin(pace)*24:0;
            leftLeg.localRotation=Quaternion.Euler(swing,0,0);rightLeg.localRotation=Quaternion.Euler(-swing,0,0);
            leftArm.localRotation=Quaternion.Euler(-swing*.7f,0,-6);rightArm.localRotation=Quaternion.Euler(target.lantern?-30:swing*.7f,0,6);
            head.localRotation=Quaternion.Euler(Mathf.Clamp(Mathf.DeltaAngle(0,target.view.eulerAngles.x),-45,45),0,0);
            if(localCamera!=null)label.rotation=Quaternion.LookRotation(label.position-localCamera.transform.position,Vector3.up);
            lastPosition=visual.position;
        }
        public void Dispose()
        {
            if(jacket!=null)UnityEngine.Object.Destroy(jacket);
            if(Root!=null)UnityEngine.Object.Destroy(Root);
        }
    }
}
