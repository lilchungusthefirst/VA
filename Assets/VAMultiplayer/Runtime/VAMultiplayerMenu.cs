using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VAMainMenu;

namespace VAMultiplayer
{
    public sealed class VAMultiplayerMenu : MonoBehaviour
    {
        private VANetworkSession session;
        private GameObject canvasObject,overlay,modes,choice,join,room,disconnected,waiting;
        private Text heading,status,error,code,roster,primaryLabel,waitText,toast;
        private Button primary;
        private InputField codeInput;
        private VAMainMenuController owner;
        private AudioSource clicks;
        private float toastUntil;
        private string page="";
        private readonly Color ink=new Color32(210,198,214,255);
        private readonly Color accent=new Color32(207,49,31,255);
        private Image shadeImage, frameImage;
        private RectTransform frame;
        private Button choiceBack, soloButton;
        public bool IsOpen=>overlay!=null&&overlay.activeSelf;
        private void Awake()
        {
            session=GetComponent<VANetworkSession>();session.Changed+=Refresh;
            Build();clicks=gameObject.AddComponent<AudioSource>();clicks.playOnAwake=false;clicks.ignoreListenerPause=true;clicks.volume=.55f;
        }
        private void OnDestroy(){if(session!=null)session.Changed-=Refresh;}
        public void Open(VAMainMenuController menu)
        {
            owner=menu;if(owner!=null)owner.SetOnlineMenuVisible(true);
            shadeImage.color=new Color(0,0,0,.12f);
            frame.anchoredPosition=new Vector2(0,-140);
            frameImage.color=Color.clear;
            FitLayout();overlay.SetActive(true);ShowPage(session.State==VANetworkSession.Stage.Lobby?"room":"mode");
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;Refresh();
        }
        private void Click(){if(session.Config.click!=null)clicks.PlayOneShot(session.Config.click);}
        private void ShowPage(string value)
        {
            page=value;modes.SetActive(value=="mode");choice.SetActive(value=="choice");join.SetActive(value=="join");room.SetActive(value=="room");disconnected.SetActive(value=="disconnected");
            if(status!=null)status.text=session.State==VANetworkSession.Stage.Idle?"":session.Status;
            heading.text=value=="mode"?"Choose Your Game":value=="join"?"Join a Game":value=="room"?(session.IsHost?"Host a Game":"Your Session"):value=="disconnected"?"Connection Lost":"Play Together";
            if(EventSystem.current!=null)
            {
                var first=(value=="mode"?modes:value=="choice"?choice:value=="join"?join:value=="room"?room:disconnected).GetComponentInChildren<Selectable>();
                if(first!=null)EventSystem.current.SetSelectedGameObject(first.gameObject);
            }
        }
        private async void Host(){Click();await session.HostAsync();Refresh();}
        private async void Join(){Click();await session.JoinAsync(codeInput.text);Refresh();}
        private async void Reconnect(){Click();await session.ReconnectAsync();Refresh();}
        private void Back()
        {
            Click();
            session.SetError("");
            if(session.State==VANetworkSession.Stage.Connecting||session.State==VANetworkSession.Stage.Lobby)session.LeaveSession(false);
            if(page=="join"||page=="room"){ShowPage("choice");return;}
            if(page=="choice"){ShowPage("mode");return;}
            overlay.SetActive(false);page="";
            if(owner!=null)owner.SetOnlineMenuVisible(false);
        }
        private void Refresh()
        {
            if(status==null)return;
            status.text=session.State==VANetworkSession.Stage.Idle ? "" : session.Status;error.text=session.Error;
            bool busy=session.State==VANetworkSession.Stage.Connecting;
            foreach(var b in overlay.GetComponentsInChildren<Button>(true))b.interactable=!busy||b.gameObject.name=="Back";
            codeInput.interactable=!busy;
            soloButton.interactable=session.CanStartSinglePlayer;
            if(IsOpen&&session.State==VANetworkSession.Stage.Lobby&&page!="room")ShowPage("room");
            code.text=string.IsNullOrEmpty(session.JoinCode)?"------":session.JoinCode;
            roster.text=session.IsHost?(session.PartnerConnected?"PLAYER 1: HOST\nPLAYER 2: "+(session.GuestReady?"READY":"CONNECTED") :"PLAYER 1: HOST\nPLAYER 2: WAITING..."):
                "PLAYER 1: HOST\nPLAYER 2: "+(session.GuestReady?"READY":"YOU");
            primaryLabel.text=session.IsHost?"Start Together":session.GuestReady?"Not Ready":"Ready";
            primary.interactable=!busy&&(!session.IsHost||(session.PartnerConnected&&session.GuestReady));
            var reconnect=choice.transform.Find("Reconnect").GetComponent<Button>();reconnect.gameObject.SetActive(session.HasReconnect);
            choiceBack.GetComponent<RectTransform>().anchoredPosition=new Vector2(0,session.HasReconnect?-175:-85);
            disconnected.transform.Find("Reconnect").gameObject.SetActive(!session.IsHost&&session.HasReconnect);
        }
        private void Primary()
        {Click();if(session.IsHost)session.StartTogether();else session.SetReady(!session.GuestReady);}
        public void HideForGame(){overlay.SetActive(false);page="";owner=null;}
        public void ShowWaiting(string text){waiting.SetActive(true);waitText.text=text;}
        public void HideWaiting(){waiting.SetActive(false);}
        public void ShowDisconnected()
        {
            waiting.SetActive(false);overlay.SetActive(true);
            shadeImage.color=new Color(0,0,0,.85f);frame.anchoredPosition=Vector2.zero;
            frameImage.color=new Color(.035f,.02f,.045f,.96f);
            ShowPage("disconnected");Refresh();
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }
        public void Toast(string words){toast.text=words??"";toastUntil=Time.unscaledTime+3;}
        private void FitLayout()
        {
            var rect=((RectTransform)canvasObject.transform).rect;
            float fit=Mathf.Max(.001f,Mathf.Min(rect.width/1672f,rect.height/941f));
            frame.localScale=Vector3.one*fit;
            frame.anchoredPosition=page=="disconnected"?Vector2.zero:new Vector2(0,-140*fit);
            if(waiting!=null)waiting.transform.localScale=Vector3.one*fit;
            if(toast!=null){toast.rectTransform.localScale=Vector3.one*fit;toast.rectTransform.anchoredPosition=new Vector2(0,-375*fit);}
        }
        private void Update()
        {
            FitLayout();
            toast.gameObject.SetActive(Time.unscaledTime<toastUntil);
            if(!IsOpen)return;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            if(Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame&&page!="disconnected")Back();
        }
        private RectTransform Rect(string name,Transform parent,Vector2 at,Vector2 size)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=new Vector2(.5f,.5f);r.anchoredPosition=at;r.sizeDelta=size;return r;
        }
        private Text Text(string name,string words,Transform parent,Vector2 at,Vector2 size,int font,Color color)
        {
            var r=Rect(name,parent,at,size);var t=r.gameObject.AddComponent<Text>();t.font=session.Config.font;t.fontSize=font;
            t.alignment=TextAnchor.MiddleCenter;t.color=color;t.text=words;t.raycastTarget=false;
            var shadow=r.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color32(10,6,15,240);shadow.effectDistance=new Vector2(2,-2);
            return t;
        }
        private Image Block(string name,Transform parent,Vector2 at,Vector2 size,Color color)
        {
            var image=Rect(name,parent,at,size).gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;return image;
        }
        private void Rule(Transform parent,float y,float width)
        {
            Block("Red rule shadow",parent,new Vector2(2,y-3),new Vector2(width,5),new Color32(48,8,13,230));
            Block("Red rule",parent,new Vector2(0,y),new Vector2(width,3),accent);
            Block("Red rule highlight",parent,new Vector2(-width*.2f,y+2),new Vector2(width*.45f,1),new Color32(241,85,48,255));
        }
        private Button Button(string name,string words,Transform parent,float y,UnityEngine.Events.UnityAction action)
        {
            var r=Rect(name,parent,new Vector2(0,y),new Vector2(600,66));
            var image=r.gameObject.AddComponent<Image>();image.color=Color.clear;
            var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;b.transition=Selectable.Transition.None;
            var label=Text("Label",words,r,Vector2.zero,new Vector2(580,62),52,ink);
            label.alignment=TextAnchor.MiddleCenter;
            var lr=label.rectTransform;lr.anchorMin=Vector2.zero;lr.anchorMax=Vector2.one;lr.offsetMin=new Vector2(8,0);lr.offsetMax=new Vector2(-8,0);
            var arrow=Rect("Red selection arrow",r,new Vector2(-30,0),new Vector2(36,38));arrow.anchorMin=arrow.anchorMax=new Vector2(.5f,.5f);
            int[] widths={1,3,5,7,9,7,5,3,1};
            for(int i=0;i<widths.Length;i++)
            {
                float w=widths[i]*3;
                Block("Arrow shadow "+i,arrow,new Vector2(w*.5f-12,16-i*4-3),new Vector2(w,4),new Color32(44,6,12,255));
                Block("Arrow row "+i,arrow,new Vector2(w*.5f-15,16-i*4),new Vector2(w,4),Color.Lerp(new Color32(255,100,65,255),new Color32(179,26,17,255),i/8f));
            }
            var selection=r.gameObject.AddComponent<VAOnlineMenuSelection>();selection.button=b;selection.label=label;selection.arrow=arrow.gameObject;
            arrow.gameObject.SetActive(false);b.onClick.AddListener(action);return b;
        }
        private void Build()
        {
            canvasObject=new GameObject("VA Online Menu",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));canvasObject.transform.SetParent(transform,false);
            var canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32755;canvas.pixelPerfect=true;
            var scale=canvasObject.GetComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;scale.scaleFactor=1f;
            var shade=Rect("Online Menu Overlay",canvasObject.transform,Vector2.zero,Vector2.zero);shade.anchorMin=Vector2.zero;shade.anchorMax=Vector2.one;
            shadeImage=shade.gameObject.AddComponent<Image>();shadeImage.color=new Color(0,0,0,.12f);overlay=shade.gameObject;
            frame=Rect("Online Menu Panel",shade,new Vector2(0,-140),new Vector2(720,470));
            frameImage=frame.gameObject.AddComponent<Image>();frameImage.color=Color.clear;frameImage.raycastTarget=false;
            heading=Text("Heading","Play Together",frame,new Vector2(0,205),new Vector2(650,48),32,ink);
            modes=Rect("Choose players",frame,Vector2.zero,new Vector2(580,280)).gameObject;
            soloButton=Button("Single Player","Single Player",modes.transform,95,()=>{if(owner!=null)owner.StartOfflineGame();});
            Button("Play Together","Play Together",modes.transform,5,()=>{Click();session.SetError("");ShowPage("choice");});
            Button("Back","Back",modes.transform,-85,Back);
            choice=Rect("Choose connection",frame,Vector2.zero,new Vector2(580,280)).gameObject;
            Button("Host","Host Game",choice.transform,95,Host);
            Button("Join","Join Game",choice.transform,5,()=>{Click();session.SetError("");ShowPage("join");codeInput.ActivateInputField();});
            Button("Reconnect","Reconnect",choice.transform,-85,Reconnect);
            choiceBack=Button("Back","Back",choice.transform,-175,Back);
            join=Rect("Enter join code",frame,Vector2.zero,new Vector2(580,280)).gameObject;
            Text("Code instruction","ENTER YOUR FRIEND'S CODE",join.transform,new Vector2(0,125),new Vector2(560,36),24,ink);
            var inputRect=Rect("Join code",join.transform,new Vector2(0,55),new Vector2(500,64));var inputImage=inputRect.gameObject.AddComponent<Image>();inputImage.color=new Color(.035f,.02f,.055f,.85f);
            Rule(inputRect,-33,500);
            codeInput=inputRect.gameObject.AddComponent<InputField>();codeInput.targetGraphic=inputImage;codeInput.characterLimit=12;codeInput.contentType=InputField.ContentType.Alphanumeric;
            codeInput.customCaretColor=true;codeInput.caretColor=accent;codeInput.selectionColor=new Color(.65f,.12f,.11f,.5f);
            var inputText=Text("Text","",inputRect,Vector2.zero,new Vector2(460,56),42,new Color32(255,242,226,255));codeInput.textComponent=inputText;
            var placeholder=Text("Placeholder","JOIN CODE",inputRect,Vector2.zero,new Vector2(460,56),28,new Color32(128,111,137,255));codeInput.placeholder=placeholder;
            Button("Connect","Join Session",join.transform,-45,Join);Button("Back","Back",join.transform,-135,Back);
            room=Rect("Waiting room",frame,Vector2.zero,new Vector2(580,280)).gameObject;
            code=Text("Private code","------",room.transform,new Vector2(-65,110),new Vector2(390,60),48,new Color32(255,242,226,255));
            var copy=Button("Copy","Copy",room.transform,110,()=>{Click();GUIUtility.systemCopyBuffer=session.JoinCode;Toast("Join code copied.");});
            var cr=copy.GetComponent<RectTransform>();cr.sizeDelta=new Vector2(110,42);cr.anchoredPosition=new Vector2(225,110);
            var copyLabel=copy.GetComponentInChildren<Text>();copyLabel.fontSize=25;copyLabel.alignment=TextAnchor.MiddleCenter;
            copy.GetComponent<VAOnlineMenuSelection>().arrow.SetActive(false);copy.GetComponent<VAOnlineMenuSelection>().showArrow=false;
            Rule(cr,-22,80);
            roster=Text("Players","",room.transform,new Vector2(0,30),new Vector2(580,80),28,ink);
            primary=Button("Ready","Ready",room.transform,-60,Primary);primaryLabel=primary.GetComponentInChildren<Text>();primaryLabel.fontSize=46;
            var leave=Button("Back","Leave Session",room.transform,-145,Back);leave.GetComponentInChildren<Text>().fontSize=42;
            disconnected=Rect("Disconnected",frame,Vector2.zero,new Vector2(580,280)).gameObject;
            Text("Reconnect explanation","Your partner must keep\nthe host session open.",disconnected.transform,new Vector2(0,65),new Vector2(550,85),25,ink);
            Button("Reconnect","Reconnect",disconnected.transform,-15,Reconnect);
            var returnButton=Button("Return","Return to Menu",disconnected.transform,-90,()=>{Click();session.LeaveSession(true);});returnButton.GetComponentInChildren<Text>().fontSize=36;
            status=Text("Status","",frame,new Vector2(0,-209),new Vector2(670,30),20,new Color32(182,166,190,255));
            error=Text("Error","",frame,new Vector2(0,-246),new Vector2(670,40),19,new Color32(255,143,117,255));
            var wait=Rect("Waiting overlay",canvasObject.transform,Vector2.zero,new Vector2(660,240));wait.gameObject.AddComponent<Image>().color=new Color(.035f,.02f,.045f,.97f);waiting=wait.gameObject;
            Rule(wait,118,640);waitText=Text("Waiting text","",wait,new Vector2(0,38),new Vector2(600,100),28,ink);
            var waitBack=Button("Return while waiting","Return to Menu",wait,-55,()=>{Click();session.LeaveSession(true);});waitBack.GetComponentInChildren<Text>().fontSize=36;
            toast=Text("Connection notice","",canvasObject.transform,new Vector2(0,-360),new Vector2(1100,60),23,new Color32(255,226,208,255));
            ShowPage("mode");Refresh();overlay.SetActive(false);waiting.SetActive(false);toast.gameObject.SetActive(false);
        }
    }

    public sealed class VAOnlineMenuSelection : MonoBehaviour, IPointerEnterHandler, ISelectHandler, IDeselectHandler
    {
        public Button button;
        public Text label;
        public GameObject arrow;
        public bool showArrow=true;
        public void OnPointerEnter(PointerEventData data)
        {
            if(data.delta.sqrMagnitude>.01f&&button.IsInteractable()&&EventSystem.current!=null)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }
        public void OnSelect(BaseEventData data){Refresh();}
        public void OnDeselect(BaseEventData data){Refresh();}
        private void OnEnable(){Refresh();}
        private void Update(){Refresh();}
        private void Refresh()
        {
            if(button==null||label==null||arrow==null)return;
            bool selected=button.IsInteractable()&&EventSystem.current!=null&&EventSystem.current.currentSelectedGameObject==gameObject;
            arrow.SetActive(showArrow&&selected);
            var arrowRect=(RectTransform)arrow.transform;
            float width=Mathf.Min(label.preferredWidth,label.rectTransform.rect.width);
            arrowRect.anchoredPosition=new Vector2(-width*.5f-35,0);
            label.color=!button.IsInteractable()?new Color32(107,93,112,255):selected?new Color32(255,242,226,255):new Color32(210,198,214,255);
        }
    }
}
