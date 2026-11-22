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
        private GameObject canvasObject,overlay,choice,join,room,disconnected,waiting;
        private Text heading,status,error,code,roster,primaryLabel,waitText,toast;
        private Button primary;
        private InputField codeInput;
        private VAMainMenuController owner;
        private AudioSource clicks;
        private float toastUntil;
        private string page="";
        private readonly Color gold=new Color32(255,207,49,255);
        public bool IsOpen=>overlay!=null&&overlay.activeSelf;
        private void Awake()
        {
            session=GetComponent<VANetworkSession>();session.Changed+=Refresh;
            Build();clicks=gameObject.AddComponent<AudioSource>();clicks.playOnAwake=false;clicks.ignoreListenerPause=true;clicks.volume=.55f;
        }
        private void OnDestroy(){if(session!=null)session.Changed-=Refresh;}
        public void Open(VAMainMenuController menu)
        {
            owner=menu;if(owner!=null)owner.enabled=false;
            overlay.SetActive(true);ShowPage(session.State==VANetworkSession.Stage.Lobby?"room":"choice");
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;Refresh();
        }
        private void Click(){if(session.Config.click!=null)clicks.PlayOneShot(session.Config.click);}
        private void ShowPage(string value)
        {
            page=value;choice.SetActive(value=="choice");join.SetActive(value=="join");room.SetActive(value=="room");disconnected.SetActive(value=="disconnected");
            heading.text=value=="join"?"JOIN A FRIEND":value=="room"?"YOUR SESSION":value=="disconnected"?"CONNECTION LOST":"PLAY TOGETHER";
            if(EventSystem.current!=null)
            {
                var first=(value=="choice"?choice:value=="join"?join:value=="room"?room:disconnected).GetComponentInChildren<Selectable>();
                if(first!=null)EventSystem.current.SetSelectedGameObject(first.gameObject);
            }
        }
        private async void Host(){Click();await session.HostAsync();Refresh();}
        private async void Join(){Click();await session.JoinAsync(codeInput.text);Refresh();}
        private async void Reconnect(){Click();await session.ReconnectAsync();Refresh();}
        private void Back()
        {
            Click();
            if(session.State==VANetworkSession.Stage.Connecting||session.State==VANetworkSession.Stage.Lobby)session.LeaveSession(false);
            if(page=="join"||page=="room"){ShowPage("choice");return;}
            overlay.SetActive(false);page="";
            if(owner!=null){owner.enabled=true;owner.SelectMain(0);}
        }
        private void Refresh()
        {
            if(status==null)return;
            status.text=session.Status;error.text=session.Error;
            bool busy=session.State==VANetworkSession.Stage.Connecting;
            foreach(var b in overlay.GetComponentsInChildren<Button>(true))b.interactable=!busy||b.gameObject.name=="Back";
            codeInput.interactable=!busy;
            if(IsOpen&&session.State==VANetworkSession.Stage.Lobby&&page!="room")ShowPage("room");
            code.text=string.IsNullOrEmpty(session.JoinCode)?"------":session.JoinCode;
            roster.text=session.IsHost?(session.PartnerConnected?"PLAYER 1: HOST\nPLAYER 2: "+(session.GuestReady?"READY":"CONNECTED") :"PLAYER 1: HOST\nPLAYER 2: WAITING..."):
                "PLAYER 1: HOST\nPLAYER 2: "+(session.GuestReady?"READY":"YOU");
            primaryLabel.text=session.IsHost?"START TOGETHER":session.GuestReady?"NOT READY":"READY";
            primary.interactable=!busy&&(!session.IsHost||(session.PartnerConnected&&session.GuestReady));
            var reconnect=choice.transform.Find("Reconnect").GetComponent<Button>();reconnect.gameObject.SetActive(session.HasReconnect);
            disconnected.transform.Find("Reconnect").gameObject.SetActive(!session.IsHost&&session.HasReconnect);
        }
        private void Primary()
        {Click();if(session.IsHost)session.StartTogether();else session.SetReady(!session.GuestReady);}
        public void HideForGame(){overlay.SetActive(false);page="";owner=null;}
        public void ShowWaiting(string text){waiting.SetActive(true);waitText.text=text;}
        public void HideWaiting(){waiting.SetActive(false);}
        public void ShowDisconnected()
        {
            waiting.SetActive(false);overlay.SetActive(true);ShowPage("disconnected");Refresh();
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }
        public void Toast(string words){toast.text=words??"";toastUntil=Time.unscaledTime+3;}
        private void Update()
        {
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
            t.alignment=TextAnchor.MiddleCenter;t.color=color;t.text=words;t.raycastTarget=false;return t;
        }
        private Button Button(string name,string words,Transform parent,float y,UnityEngine.Events.UnityAction action)
        {
            var r=Rect(name,parent,new Vector2(0,y),new Vector2(424,52));var image=r.gameObject.AddComponent<Image>();image.sprite=session.Config.button;
            var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;
            var colors=b.colors;colors.normalColor=new Color(.8f,.8f,.85f);colors.highlightedColor=Color.white;colors.selectedColor=Color.white;b.colors=colors;
            Text("Label",words,r,Vector2.zero,new Vector2(408,44),27,Color.white);b.onClick.AddListener(action);return b;
        }
        private void Build()
        {
            canvasObject=new GameObject("VA Online Menu",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));canvasObject.transform.SetParent(transform,false);
            var canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32755;canvas.pixelPerfect=true;
            var scale=canvasObject.GetComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scale.referenceResolution=new Vector2(1280,720);scale.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            var shade=Rect("Online Menu Overlay",canvasObject.transform,Vector2.zero,Vector2.zero);shade.anchorMin=Vector2.zero;shade.anchorMax=Vector2.one;
            var shadeImage=shade.gameObject.AddComponent<Image>();shadeImage.color=new Color(0,0,0,.86f);overlay=shade.gameObject;
            var frame=Rect("Online Menu Panel",shade,Vector2.zero,new Vector2(640,570));frame.gameObject.AddComponent<Image>().sprite=session.Config.panel;
            Text("Brand","VA / MOUNTAIN VALLEY",frame,new Vector2(0,242),new Vector2(590,32),26,gold);
            heading=Text("Heading","PLAY TOGETHER",frame,new Vector2(0,190),new Vector2(600,54),40,Color.white);
            Text("Capacity","PRIVATE TWO-PLAYER CO-OP",frame,new Vector2(0,145),new Vector2(580,30),20,new Color(.7f,.75f,.82f));
            choice=Rect("Choose connection",frame,Vector2.zero,new Vector2(580,280)).gameObject;
            Button("Host","HOST GAME",choice.transform,80,Host);
            Button("Join","JOIN GAME",choice.transform,15,()=>{Click();session.SetError("");ShowPage("join");codeInput.ActivateInputField();});
            Button("Reconnect","RECONNECT",choice.transform,-50,Reconnect);
            Button("Back","BACK",choice.transform,-115,Back);
            join=Rect("Enter join code",frame,Vector2.zero,new Vector2(580,280)).gameObject;
            Text("Code instruction","ENTER YOUR FRIEND'S CODE",join.transform,new Vector2(0,95),new Vector2(560,36),23,gold);
            var inputRect=Rect("Join code",join.transform,new Vector2(0,35),new Vector2(424,56));var inputImage=inputRect.gameObject.AddComponent<Image>();inputImage.color=new Color(.03f,.045f,.075f);
            codeInput=inputRect.gameObject.AddComponent<InputField>();codeInput.targetGraphic=inputImage;codeInput.characterLimit=12;codeInput.contentType=InputField.ContentType.Alphanumeric;
            var inputText=Text("Text","",inputRect,Vector2.zero,new Vector2(390,50),32,Color.white);codeInput.textComponent=inputText;
            var placeholder=Text("Placeholder","JOIN CODE",inputRect,Vector2.zero,new Vector2(390,50),26,new Color(.4f,.45f,.55f));codeInput.placeholder=placeholder;
            Button("Connect","JOIN SESSION",join.transform,-45,Join);Button("Back","BACK",join.transform,-115,Back);
            room=Rect("Waiting room",frame,Vector2.zero,new Vector2(580,280)).gameObject;
            code=Text("Private code","------",room.transform,new Vector2(-50,94),new Vector2(350,55),40,gold);
            var copy=Button("Copy","COPY",room.transform,94,()=>{Click();GUIUtility.systemCopyBuffer=session.JoinCode;Toast("Join code copied.");});
            var cr=copy.GetComponent<RectTransform>();cr.sizeDelta=new Vector2(104,40);cr.anchoredPosition=new Vector2(198,94);copy.GetComponentInChildren<Text>().fontSize=20;
            roster=Text("Players","",room.transform,new Vector2(0,22),new Vector2(560,70),24,Color.white);
            primary=Button("Ready","READY",room.transform,-58,Primary);primaryLabel=primary.GetComponentInChildren<Text>();Button("Back","LEAVE SESSION",room.transform,-123,Back);
            disconnected=Rect("Disconnected",frame,Vector2.zero,new Vector2(580,280)).gameObject;
            Text("Reconnect explanation","Your partner must keep\nthe host session open.",disconnected.transform,new Vector2(0,65),new Vector2(550,85),24,Color.white);
            Button("Reconnect","RECONNECT",disconnected.transform,-15,Reconnect);
            Button("Return","RETURN TO MENU",disconnected.transform,-90,()=>{Click();session.LeaveSession(true);});
            status=Text("Status","",frame,new Vector2(0,-185),new Vector2(570,44),19,new Color(.75f,.8f,.85f));
            error=Text("Error","",frame,new Vector2(0,-238),new Vector2(570,58),17,new Color(1,.56f,.43f));
            var wait=Rect("Waiting overlay",canvasObject.transform,Vector2.zero,new Vector2(640,220));wait.gameObject.AddComponent<Image>().sprite=session.Config.panel;waiting=wait.gameObject;
            waitText=Text("Waiting text","",wait,new Vector2(0,38),new Vector2(580,100),27,Color.white);
            Button("Return while waiting","RETURN TO MENU",wait,-55,()=>{Click();session.LeaveSession(true);});
            toast=Text("Connection notice","",canvasObject.transform,new Vector2(0,-300),new Vector2(1100,60),21,gold);
            ShowPage("choice");Refresh();overlay.SetActive(false);waiting.SetActive(false);toast.gameObject.SetActive(false);
        }
    }
}
