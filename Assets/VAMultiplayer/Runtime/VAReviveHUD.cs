using UnityEngine;
using UnityEngine.UI;
namespace VAMultiplayer
{
    public sealed class VAReviveHUD : MonoBehaviour
    {
        private VANetworkWorld world;
        private GameObject canvasRoot;
        private Text message;
        public void Bind(VANetworkWorld owner, VANetworkSession session)
        {
            world=owner;
            canvasRoot=new GameObject("Partner revival hint",typeof(Canvas),typeof(CanvasScaler));
            var canvas=canvasRoot.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=31000;
            var scaler=canvasRoot.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);
            var panel=new GameObject("Revival message",typeof(RectTransform),typeof(Image));panel.transform.SetParent(canvasRoot.transform,false);
            var rect=(RectTransform)panel.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,1);rect.pivot=new Vector2(.5f,1);rect.anchoredPosition=new Vector2(0,-16);rect.sizeDelta=new Vector2(640,68);
            panel.GetComponent<Image>().color=new Color(.025f,.035f,.06f,.94f);panel.GetComponent<Image>().raycastTarget=false;
            var text=new GameObject("Instruction",typeof(RectTransform),typeof(Text));text.transform.SetParent(panel.transform,false);
            var tr=(RectTransform)text.transform;tr.anchorMin=Vector2.zero;tr.anchorMax=Vector2.one;tr.offsetMin=new Vector2(12,6);tr.offsetMax=new Vector2(-12,-6);
            message=text.GetComponent<Text>();message.font=session.Config.font;message.fontSize=18;message.alignment=TextAnchor.MiddleCenter;message.color=new Color(1,.83f,.25f);message.raycastTarget=false;
        }
        private void LateUpdate(){if(world==null||canvasRoot==null)return;string words=world.RevivalHint;message.text=words;canvasRoot.SetActive(!string.IsNullOrEmpty(words));}
        private void OnDestroy(){if(canvasRoot!=null)Destroy(canvasRoot);}
    }
}
