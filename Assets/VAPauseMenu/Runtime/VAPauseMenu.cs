using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VALockedCabin;
using VAMainMenu;
using VARadioSignal;
using VAHealth;
using VAHotbar;
using VAInventoryDragDrop;

namespace VAPause
{
    [DefaultExecutionOrder(1000), DisallowMultipleComponent]
    public sealed class VAPauseMenu : MonoBehaviour
    {
        public mvmt movement;
        public PlayerHealth health;
        public HotbarController hotbar;
        public BackpackDragDrop backpack;
        public RadioPuzzleState rescue;
        public Font font;
        public AudioClip clickSound;
        [Header("Pixel-art menu skin")]
        public Sprite frameSkin, buttonSkin, trackSkin, fillSkin, handleSkin;
        [NonSerialized] public bool keepWorldRunning;
        [NonSerialized] public string onlineExitMessage;
        public string mainMenuScene = "Assets/VAMainMenu/Scenes/MainMenu.unity";
        public bool IsOpen { get; private set; }
        public string Page { get; private set; } = "Closed";
        public bool IsLeaving { get; private set; }
        public Slider VolumeSlider { get; private set; }
        public Slider SensitivitySlider { get; private set; }
        private GameObject overlay, mainPage, settingsPage, confirmPage;
        private Text heading, footer, volumeValue, sensitivityValue, fullscreenValue, confirmText;
        private Button resumeButton, settingsButton, backButton, stayButton, fullscreenButton, leaveButton;
        private AudioSource clicks;
        private bool ownsPause, previousAudioPause, previousHotbarInput, previousCursorVisible, quitting;
        private float previousTimeScale;
        private CursorLockMode previousCursor;
        private Coroutine release;
        private readonly List<InputAction> savedActions = new List<InputAction>();
        private InputSystem_Actions savedControls;
        private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo Controls = typeof(mvmt).GetField("controls",Private);
        private static readonly FieldInfo Move = typeof(mvmt).GetField("moveInput",Private);
        private static readonly FieldInfo Jump = typeof(mvmt).GetField("jumpRequested",Private);
        private static readonly Color White = new Color32(229,231,232,255);
        private static readonly Color Gold = new Color32(255,207,49,255);
        private static readonly Color Muted = new Color32(153,163,177,255);

        private void Start()
        {
            BuildUI();
            clicks=gameObject.AddComponent<AudioSource>();clicks.playOnAwake=false;clicks.spatialBlend=0;clicks.volume=.55f;clicks.ignoreListenerPause=true;
        }
        private void Update()
        {
            if(IsLeaving)return;
            bool esc=Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame;
            if(!esc)return;
            if(!IsOpen)TryOpen();
            else if(Page=="Settings" || Page=="Confirm")Back();
            else Resume();
        }
        private void LateUpdate()
        {
            if(!ownsPause)return;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }
        public bool CanOpen
        {
            get
            {
                if(!isActiveAndEnabled || overlay==null || IsOpen || ownsPause || IsLeaving || release!=null || Time.timeScale<=0 || movement==null)return false;
                if(backpack!=null&&backpack.IsOpen)return false;
                bool complete=rescue!=null&&rescue.Snapshot.phase==RadioPhase.Complete;
                // The completed rescue intentionally retains its cinematic camera/input lock.
                // Other active modals still consume Escape before the pause menu.
                if(!complete&&FindObjectsByType<VAGameplayBridge>().Any(b=>b.IsHeld))return false;
                bool terminal=(health!=null&&health.IsUnconscious)||complete;
                if(!terminal && (!movement.isActiveAndEnabled || hotbar==null || !hotbar.inputEnabled))return false;
                if(rescue!=null && rescue.Snapshot.phase>=RadioPhase.Rescue && rescue.Snapshot.phase<RadioPhase.Complete)return false;
                return true;
            }
        }
        public bool TryOpen()
        {
            if(!CanOpen)return false;
            previousTimeScale=Time.timeScale;previousAudioPause=AudioListener.pause;
            previousCursor=Cursor.lockState;previousCursorVisible=Cursor.visible;
            previousHotbarInput=hotbar!=null&&hotbar.inputEnabled;
            savedControls=Controls?.GetValue(movement) as InputSystem_Actions;
            savedActions.Clear();
            if(savedControls!=null)
            {
                foreach(var action in savedControls.Pbody.Get().actions)if(action.enabled)savedActions.Add(action);
                savedControls.Pbody.Disable();
                Move?.SetValue(movement,Vector2.zero);Jump?.SetValue(movement,false);
            }
            if(hotbar!=null)hotbar.inputEnabled=false;
            ownsPause=true;IsOpen=true;if(!keepWorldRunning){Time.timeScale=0;AudioListener.pause=true;}
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            overlay.SetActive(true);ShowMain();Click();return true;
        }
        public void Resume()
        {
            if(!IsOpen || IsLeaving)return;
            Click();VAMenuSettings.Save();IsOpen=false;Page="Closed";overlay.SetActive(false);
            if(EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(null);
            release=StartCoroutine(ResumeAfterRelease());
        }
        private IEnumerator ResumeAfterRelease()
        {
            yield return null;
            while(ClosingInputHeld())yield return null;
            Restore();release=null;
        }
        private static bool ClosingInputHeld()
        {
            var k=Keyboard.current;var m=Mouse.current;
            return (k!=null&&(k.escapeKey.isPressed||k.enterKey.isPressed||k.numpadEnterKey.isPressed||k.spaceKey.isPressed||k.tabKey.isPressed||k.mKey.isPressed||k.eKey.isPressed||k.fKey.isPressed)) ||
                (m!=null&&(m.leftButton.isPressed||m.rightButton.isPressed));
        }
        private void Restore()
        {
            if(!ownsPause)return;ownsPause=false;
            Time.timeScale=previousTimeScale;AudioListener.pause=previousAudioPause;
            bool alive=health==null||!health.IsUnconscious;
            if(alive && movement!=null && movement.isActiveAndEnabled && ReferenceEquals(Controls?.GetValue(movement),savedControls))
                foreach(var action in savedActions)action.Enable();
            savedActions.Clear();savedControls=null;
            if(hotbar!=null && alive)hotbar.inputEnabled=previousHotbarInput;
            Cursor.lockState=alive?previousCursor:CursorLockMode.None;Cursor.visible=!alive||previousCursorVisible;
        }
        private void OnDisable()
        {
            if(release!=null)StopCoroutine(release);release=null;
            Restore();IsOpen=false;Page="Closed";if(overlay!=null)overlay.SetActive(false);
        }
        private void Click(){if(clicks!=null&&clickSound!=null)clicks.PlayOneShot(clickSound);}
        private void Select(Selectable item){if(EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(item.gameObject);}
        private void ShowMain()
        {
            Page="Main";heading.text=keepWorldRunning?"GAME MENU":"PAUSED";footer.text=keepWorldRunning?"ONLINE - WORLD CONTINUES":"[ESC] RESUME";
            mainPage.SetActive(true);settingsPage.SetActive(false);confirmPage.SetActive(false);Select(resumeButton);
        }
        public void OpenSettings()
        {
            if(!IsOpen||IsLeaving)return;Click();Page="Settings";heading.text="SETTINGS";footer.text="[ESC] BACK";
            mainPage.SetActive(false);confirmPage.SetActive(false);settingsPage.SetActive(true);RefreshSettings();Select(VolumeSlider);
        }
        public void Back()
        {
            if(!IsOpen||IsLeaving)return;Click();VAMenuSettings.Save();ShowMain();Select(settingsButton);
        }
        private void RefreshSettings()
        {
            VolumeSlider.SetValueWithoutNotify(VAMenuSettings.Volume);SensitivitySlider.SetValueWithoutNotify(VAMenuSettings.Sensitivity);
            volumeValue.text=Mathf.RoundToInt(VAMenuSettings.Volume*100)+"%";
            sensitivityValue.text=VAMenuSettings.Sensitivity.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture);
            fullscreenValue.text=VAMenuSettings.Fullscreen?"FULLSCREEN: ON":"FULLSCREEN: OFF";
        }
        public void ToggleFullscreen(){if(!IsOpen||Page!="Settings")return;Click();VAMenuSettings.SetFullscreen(!VAMenuSettings.Fullscreen);RefreshSettings();}
        public void RequestReturnToMenu()=>RequestExit(false);
        public void RequestQuit()=>RequestExit(true);
        private void RequestExit(bool quit)
        {
            if(!IsOpen||IsLeaving)return;Click();quitting=quit;Page="Confirm";heading.text=quit?"QUIT GAME?":"RETURN TO MENU?";footer.text="[ESC] STAY IN GAME";
            mainPage.SetActive(false);settingsPage.SetActive(false);confirmPage.SetActive(true);
            confirmText.text=keepWorldRunning&&!string.IsNullOrEmpty(onlineExitMessage)?onlineExitMessage:"Your current run will end.\nProgress is not saved.";
            leaveButton.GetComponentInChildren<Text>().text=quit?"QUIT GAME":"RETURN TO MENU";Select(stayButton);
        }
        public void ConfirmExit()
        {
            if(!IsOpen||Page!="Confirm"||IsLeaving)return;
            if(!quitting&&!Application.CanStreamedLevelBeLoaded(mainMenuScene))
            {confirmText.text="The main menu could not be opened.\nChoose Stay in Game to continue.";return;}
            IsLeaving=true;Click();VAMenuSettings.Save();StartCoroutine(Leave());
        }
        private IEnumerator Leave()
        {
            yield return new WaitForSecondsRealtime(.16f);
            Restore();
            if(quitting)
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying=false;
#else
                Application.Quit();
#endif
            }
            else
            {
                var load=SceneManager.LoadSceneAsync(mainMenuScene);
                if(load!=null)while(!load.isDone)yield return null;
            }
        }

        private RectTransform Rect(string name,Transform parent,Vector2 pos,Vector2 size)
        {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=r.anchorMax=new Vector2(.5f,.5f);r.sizeDelta=size;r.anchoredPosition=pos;return r;}
        private Image Box(string name,Transform parent,Vector2 pos,Vector2 size,Color color)
        {var r=Rect(name,parent,pos,size);var image=r.gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;return image;}
        private Image Skin(string name,Transform parent,Vector2 pos,Vector2 size,Sprite sprite)
        {var image=Box(name,parent,pos,size,Color.white);image.sprite=sprite;image.type=Image.Type.Simple;return image;}
        private Text Label(string name,string words,Transform parent,Vector2 pos,Vector2 size,int fontSize,Color color,TextAnchor align=TextAnchor.MiddleCenter)
        {var r=Rect(name,parent,pos,size);var t=r.gameObject.AddComponent<Text>();t.font=font!=null?font:Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.fontSize=fontSize;t.text=words;t.color=color;t.alignment=align;t.raycastTarget=false;return t;}
        private Button Button(string name,string words,Transform parent,float y,UnityEngine.Events.UnityAction callback)
        {
            var image=Skin(name,parent,new Vector2(6,y),new Vector2(424,54),buttonSkin);image.raycastTarget=true;
            var b=image.gameObject.AddComponent<Button>();b.targetGraphic=image;
            var c=b.colors;c.normalColor=new Color(.86f,.86f,.86f);c.highlightedColor=Color.white;c.selectedColor=Color.white;c.pressedColor=new Color(.65f,.65f,.7f);c.colorMultiplier=1.16f;c.fadeDuration=.04f;b.colors=c;
            Label("Label",words,b.transform,new Vector2(0,1),new Vector2(408,46),30,White);b.onClick.AddListener(callback);
            b.gameObject.AddComponent<PauseHoverSelection>();return b;
        }
        private Slider Slider(string name,Transform parent,float y,float min,float max)
        {
            var root=Rect(name,parent,new Vector2(-24,y),new Vector2(376,36));root.gameObject.AddComponent<Image>().color=Color.clear;var s=root.gameObject.AddComponent<Slider>();s.minValue=min;s.maxValue=max;
            var track=Skin("Track",root,Vector2.zero,new Vector2(376,12),trackSkin);track.raycastTarget=true;
            var fillArea=Rect("Fill area",root,Vector2.zero,new Vector2(376,12));
            var fill=Skin("Fill",fillArea,Vector2.zero,Vector2.zero,fillSkin);fill.rectTransform.anchorMin=Vector2.zero;fill.rectTransform.anchorMax=Vector2.one;fill.rectTransform.offsetMin=fill.rectTransform.offsetMax=Vector2.zero;s.fillRect=fill.rectTransform;
            var area=Rect("Handle area",root,Vector2.zero,new Vector2(376,0));
            var handle=Skin("Handle",area,Vector2.zero,new Vector2(20,32),handleSkin);handle.raycastTarget=true;s.handleRect=handle.rectTransform;s.targetGraphic=handle;
            var shadow=handle.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color(0,0,0,.65f);shadow.effectDistance=new Vector2(2,-2);
            s.direction=UnityEngine.UI.Slider.Direction.LeftToRight;return s;
        }
        private void BuildUI()
        {
            var canvasGO=new GameObject("Pause Menu Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));canvasGO.transform.SetParent(transform,false);
            var canvas=canvasGO.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32750;canvas.pixelPerfect=true;
            var scale=canvasGO.GetComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scale.referenceResolution=new Vector2(1280,720);scale.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            var shade=Box("Pause Overlay",canvasGO.transform,Vector2.zero,Vector2.zero,Color.black);shade.rectTransform.anchorMin=Vector2.zero;shade.rectTransform.anchorMax=Vector2.one;shade.raycastTarget=true;overlay=shade.gameObject;
            Box("Panel shadow",shade.transform,new Vector2(4,-5),new Vector2(600,486),new Color(0,0,0,.7f));
            var frame=Skin("Pause Frame",shade.transform,Vector2.zero,new Vector2(600,486),frameSkin).transform;
            Label("VA","VA / MOUNTAIN VALLEY",frame,new Vector2(7,203),new Vector2(550,36),28,Gold);
            heading=Label("Heading","PAUSED",frame,new Vector2(10,154),new Vector2(520,62),48,White);heading.rectTransform.localScale=new Vector3(1.1f,1,1);
            mainPage=Rect("Pause Actions",frame,Vector2.zero,new Vector2(550,400)).gameObject;
            settingsPage=Rect("Pause Settings",frame,Vector2.zero,new Vector2(550,400)).gameObject;
            confirmPage=Rect("Pause Exit Confirmation",frame,Vector2.zero,new Vector2(550,400)).gameObject;
            resumeButton=Button("Resume","RESUME",mainPage.transform,83,Resume);
            settingsButton=Button("Settings","SETTINGS",mainPage.transform,15,OpenSettings);
            Button("Return to Menu","RETURN TO MENU",mainPage.transform,-53,RequestReturnToMenu);
            Button("Quit","QUIT",mainPage.transform,-121,RequestQuit);
            Label("Volume heading","VOLUME",settingsPage.transform,new Vector2(-120,101),new Vector2(220,38),30,White,TextAnchor.MiddleLeft);
            VolumeSlider=Slider("Master volume",settingsPage.transform,65,0,1);volumeValue=Label("Volume value","",settingsPage.transform,new Vector2(221,68),new Vector2(90,38),31,Gold);
            Label("Sensitivity heading","MOUSE SENSITIVITY",settingsPage.transform,new Vector2(-30,17),new Vector2(400,38),30,White,TextAnchor.MiddleLeft);
            SensitivitySlider=Slider("Mouse sensitivity",settingsPage.transform,-19,.5f,10);sensitivityValue=Label("Sensitivity value","",settingsPage.transform,new Vector2(221,-16),new Vector2(90,38),31,Gold);
            fullscreenButton=Button("Fullscreen","",settingsPage.transform,-83,ToggleFullscreen);fullscreenValue=fullscreenButton.GetComponentInChildren<Text>();
            backButton=Button("Settings Back","BACK",settingsPage.transform,-151,Back);
            VolumeSlider.onValueChanged.AddListener(v=>{VAMenuSettings.SetVolume(v);RefreshSettings();});
            SensitivitySlider.onValueChanged.AddListener(v=>{VAMenuSettings.SetSensitivity(v);RefreshSettings();});
            VolumeSlider.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=backButton,selectOnDown=SensitivitySlider};
            SensitivitySlider.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=VolumeSlider,selectOnDown=fullscreenButton};
            fullscreenButton.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=SensitivitySlider,selectOnDown=backButton};
            backButton.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=fullscreenButton,selectOnDown=VolumeSlider};
            confirmText=Label("Exit explanation","",confirmPage.transform,new Vector2(6,48),new Vector2(520,110),26,Muted);
            stayButton=Button("Stay in Game","STAY IN GAME",confirmPage.transform,-63,Back);
            leaveButton=Button("Confirm exit","",confirmPage.transform,-131,ConfirmExit);
            footer=Label("Footer","[ESC] RESUME",frame,new Vector2(6,-206),new Vector2(550,38),28,Muted);
            settingsPage.SetActive(false);confirmPage.SetActive(false);overlay.SetActive(false);
        }
    }

    public sealed class PauseHoverSelection : MonoBehaviour, IPointerEnterHandler
    {
        public void OnPointerEnter(PointerEventData data)
        {if(data.delta.sqrMagnitude>.01f&&EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(gameObject);}
    }
}
