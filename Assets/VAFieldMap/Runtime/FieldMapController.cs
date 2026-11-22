using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using VALockedCabin;
using VARadioSignal;

namespace VAFieldMap
{
    [DefaultExecutionOrder(-350), DisallowMultipleComponent]
    public sealed class FieldMapController : MonoBehaviour
    {
        [Serializable] public sealed class Landmark { public string title; public Transform target; }
        public Texture2D terrainMap;
        public Rect worldBounds;
        public Font font;
        public VAGameplayBridge gameplay;
        public RadioPuzzleState rescueState;
        public Landmark[] landmarks = Array.Empty<Landmark>();
        public bool IsOpen { get; private set; }
        public Vector2 PlayerMapPosition { get; private set; }
        public float PlayerHeading { get; private set; }
        private GameObject overlay, hint;
        private RectTransform mapRect, playerArrow;
        private RectTransform[] pins;
        private Text[] distances;
        private Text positionLabel;
        private Coroutine releasing;
        private float nextMarkerRefresh;
        private const float MapSize = 530;
        private static readonly Color Ink = new Color32(218, 229, 230, 255);
        private static readonly Color Muted = new Color32(140, 162, 172, 255);
        private static readonly Color Gold = new Color32(224, 182, 104, 255);
        private static readonly Color Cyan = new Color32(100, 235, 218, 255);
        private bool RescueStarted => rescueState != null && rescueState.Snapshot.phase >= RadioPhase.Rescue;
        public bool CanOpen => isActiveAndEnabled && overlay != null && terrainMap != null &&
            releasing == null && gameplay != null && gameplay.CanInteract && !RescueStarted;

        private void Start() => BuildUI();
        private void Update()
        {
            var keyboard = Keyboard.current;
            bool toggle = keyboard != null && keyboard.mKey.wasPressedThisFrame;
            bool close = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
            if (IsOpen)
            {
                if (!gameplay.CanContinue || RescueStarted) Close();
                else if (toggle || close) Close();
                else if (Time.unscaledTime >= nextMarkerRefresh) RefreshMarkers();
            }
            else if (toggle) TryOpen();
            if (hint != null) hint.SetActive(!IsOpen && CanOpen);
        }

        public bool TryOpen()
        {
            if (!CanOpen || !gameplay.TryAcquire()) return false;
            IsOpen = true; overlay.SetActive(true); RefreshMarkers();
            return true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false; overlay.SetActive(false);
            releasing = StartCoroutine(ReleaseAfterKeys());
        }

        private IEnumerator ReleaseAfterKeys()
        {
            yield return null;
            // A close click must not become a climb/grab, and held modal keys must not reopen another UI.
            while (KeysHeld() && gameplay != null && gameplay.CanContinue) yield return null;
            if (gameplay != null) gameplay.Release();
            releasing = null;
        }
        private static bool KeysHeld()
        {
            var k=Keyboard.current; var m=Mouse.current;
            return (k!=null && (k.mKey.isPressed || k.escapeKey.isPressed || k.tabKey.isPressed || k.fKey.isPressed || k.eKey.isPressed)) ||
                (m!=null && (m.leftButton.isPressed || m.rightButton.isPressed));
        }
        private void OnDisable()
        {
            if (releasing != null) StopCoroutine(releasing);
            releasing=null; IsOpen=false;
            if(overlay!=null)overlay.SetActive(false);
            if(hint!=null)hint.SetActive(false);
            if(gameplay!=null)gameplay.Release();
        }

        public Vector2 WorldToMap(Vector3 world)
        {
            return new Vector2((world.x-worldBounds.xMin)/worldBounds.width-.5f,
                (world.z-worldBounds.yMin)/worldBounds.height-.5f)*MapSize;
        }
        private void RefreshMarkers()
        {
            nextMarkerRefresh = Time.unscaledTime + .1f;
            if(gameplay==null || gameplay.movement==null)return;
            var player=gameplay.movement.transform;
            PlayerMapPosition=WorldToMap(player.position); PlayerHeading=player.eulerAngles.y;
            playerArrow.anchoredPosition=ClampMarker(PlayerMapPosition);
            playerArrow.localRotation=Quaternion.Euler(0,0,-PlayerHeading);
            bool inside=worldBounds.Contains(new Vector2(player.position.x,player.position.z));
            positionLabel.text=inside ? "YOU  /  "+Grid(player.position) : "YOU  /  BEYOND MAP EDGE";
            for(int i=0;i<landmarks.Length;i++)
            {
                var target=landmarks[i].target;
                pins[i].gameObject.SetActive(target!=null);
                if(target==null){distances[i].text="Unavailable";continue;}
                pins[i].anchoredPosition=ClampMarker(WorldToMap(target.position));
                var delta=target.position-player.position;delta.y=0;
                distances[i].text=Grid(target.position)+"  /  "+Mathf.RoundToInt(delta.magnitude)+" m";
            }
        }
        private Vector2 ClampMarker(Vector2 p)=>new Vector2(Mathf.Clamp(p.x,-MapSize/2+10,MapSize/2-10),Mathf.Clamp(p.y,-MapSize/2+10,MapSize/2-10));
        private string Grid(Vector3 p)
        {
            int x=Mathf.Clamp(Mathf.FloorToInt((p.x-worldBounds.xMin)/worldBounds.width*6),0,5);
            int y=Mathf.Clamp(Mathf.FloorToInt((worldBounds.yMax-p.z)/worldBounds.height*6),0,5);
            return ((char)('A'+x)).ToString()+(y+1);
        }

        private RectTransform Rect(string name,Transform parent,Vector2 position,Vector2 size)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=new Vector2(.5f,.5f);r.sizeDelta=size;r.anchoredPosition=position;return r;
        }
        private Image Box(string name,Transform parent,Vector2 position,Vector2 size,Color color)
        {var r=Rect(name,parent,position,size);var image=r.gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;return image;}
        private Text Label(string name,string words,Transform parent,Vector2 position,Vector2 size,int fontSize,Color color,TextAnchor align=TextAnchor.MiddleLeft)
        {
            var r=Rect(name,parent,position,size);var text=r.gameObject.AddComponent<Text>();text.font=font!=null?font:Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text=words;text.fontSize=fontSize;text.color=color;text.alignment=align;text.raycastTarget=false;return text;
        }
        private void BuildUI()
        {
            var canvasObject=new GameObject("Field Map UI",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));canvasObject.transform.SetParent(transform,false);
            var canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=31000;
            var scaler=canvasObject.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            var hintText=Label("Map key hint","[M] MAP",canvasObject.transform,Vector2.zero,new Vector2(148,38),22,Gold,TextAnchor.MiddleCenter);
            hint=hintText.gameObject;var hintRect=hintText.rectTransform;hintRect.anchorMin=hintRect.anchorMax=new Vector2(1,0);hintRect.pivot=new Vector2(1,0);hintRect.anchoredPosition=new Vector2(-24,24);
            var shade=Box("Map Overlay",canvasObject.transform,Vector2.zero,Vector2.zero,new Color(0.018f,.032f,.052f,.95f));
            shade.rectTransform.anchorMin=Vector2.zero;shade.rectTransform.anchorMax=Vector2.one;shade.raycastTarget=true;overlay=shade.gameObject;
            var frame=Box("Field Map Frame",shade.transform,Vector2.zero,new Vector2(1120,660),new Color32(16,27,37,255)).transform;
            Box("Top gold rule",frame,new Vector2(0,329),new Vector2(1120,2),Gold);
            Label("Title","VA / FIELD MAP",frame,new Vector2(-190,289),new Vector2(660,42),35,Ink);
            Label("Subtitle","MOUNTAIN VALLEY  /  TRAIL SURVEY",frame,new Vector2(-190,260),new Vector2(660,24),17,Muted);
            var closeBox=Box("Close map",frame,new Vector2(442,283),new Vector2(154,40),new Color32(33,49,62,255));closeBox.raycastTarget=true;
            var button=closeBox.gameObject.AddComponent<Button>();button.targetGraphic=closeBox;button.onClick.AddListener(Close);
            Label("Close label","CLOSE [M]",closeBox.transform,Vector2.zero,new Vector2(148,36),19,Ink,TextAnchor.MiddleCenter);
            mapRect=Rect("Survey Map",frame,new Vector2(-255,-19),new Vector2(MapSize,MapSize));
            var image=mapRect.gameObject.AddComponent<RawImage>();image.texture=terrainMap;image.raycastTarget=false;
            for(int i=0;i<=6;i++)
            {
                float p=-MapSize/2+i*MapSize/6;
                var grid=new Color(.68f,.79f,.84f,i==0||i==6?.45f:.12f);
                Box("Grid east "+i,mapRect,new Vector2(p,0),new Vector2(1,MapSize),grid);
                Box("Grid north "+i,mapRect,new Vector2(0,p),new Vector2(MapSize,1),grid);
                if(i==6)continue;
                Label("Grid column "+i,((char)('A'+i)).ToString(),mapRect,new Vector2(p+MapSize/12,MapSize/2-13),new Vector2(24,22),16,Ink,TextAnchor.MiddleCenter);
                Label("Grid row "+i,(6-i).ToString(),mapRect,new Vector2(-MapSize/2+13,p+MapSize/12),new Vector2(24,22),16,Ink,TextAnchor.MiddleCenter);
            }
            Label("North","N ^",mapRect,new Vector2(MapSize/2-30,MapSize/2-35),new Vector2(55,28),19,Gold,TextAnchor.MiddleCenter);
            Box("Scale",mapRect,new Vector2(-MapSize/2+65,-MapSize/2+21),new Vector2(MapSize*500/worldBounds.width,3),Ink);
            Label("Scale distance","500 m",mapRect,new Vector2(-MapSize/2+65,-MapSize/2+39),new Vector2(100,24),15,Ink,TextAnchor.MiddleCenter);
            positionLabel=Label("Player position","YOU",frame,new Vector2(290,209),new Vector2(460,30),23,Cyan);
            Label("Locations heading","LANDMARKS",frame,new Vector2(290,167),new Vector2(460,26),18,Muted);
            pins=new RectTransform[landmarks.Length];distances=new Text[landmarks.Length];
            for(int i=0;i<landmarks.Length;i++)
            {
                float y=117-i*64;
                var marker=Box("Marker "+landmarks[i].title,mapRect,Vector2.zero,new Vector2(22,22),new Color32(11,21,28,255));
                pins[i]=marker.rectTransform;
                Label("Number",(i+1).ToString(),marker.transform,Vector2.zero,new Vector2(22,22),18,Gold,TextAnchor.MiddleCenter);
                Label("Legend number "+i,(i+1).ToString(),frame,new Vector2(77,y),new Vector2(30,32),24,Gold,TextAnchor.MiddleCenter);
                Label("Landmark "+i,landmarks[i].title.ToUpperInvariant(),frame,new Vector2(320,y+9),new Vector2(410,28),23,Ink);
                distances[i]=Label("Distance "+i,"",frame,new Vector2(320,y-17),new Vector2(410,23),17,Muted);
            }
            playerArrow=Rect("Your position and heading",mapRect,Vector2.zero,new Vector2(23,27));var arrow=playerArrow.gameObject.AddComponent<FieldMapArrow>();arrow.color=Cyan;arrow.raycastTarget=false;
            Box("Legend divider",frame,new Vector2(290,-193),new Vector2(460,1),new Color32(54,73,84,255));
            Box("Trail swatch",frame,new Vector2(80,-225),new Vector2(34,3),Gold);
            Label("Trail key","WALKING TRAILS",frame,new Vector2(320,-225),new Vector2(410,25),18,Muted);
            Label("Map note","North stays up.\nDistances are straight-line.",frame,new Vector2(290,-271),new Vector2(460,48),17,Muted);
            Label("Footer","[M] MAP   /   [ESC] BACK TO GAME",frame,new Vector2(-255,-310),new Vector2(530,26),18,Ink);
            Label("Region size","3 KM / SURVEY AREA",frame,new Vector2(290,-310),new Vector2(460,26),17,Muted);
            overlay.SetActive(false);hint.SetActive(false);
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FieldMapArrow : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;
            var points=new[]{new Vector2(0,r.yMax),new Vector2(r.xMin,r.yMin),new Vector2(0,r.yMin*.48f),new Vector2(r.xMax,r.yMin)};
            for(int i=0;i<4;i++)vh.AddVert(points[i],color,Vector2.zero);
            vh.AddTriangle(0,1,2);vh.AddTriangle(0,2,3);
        }
    }
}

