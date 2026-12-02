using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Feedback only: disabled purchase buttons stay disabled and native owners retain all writes.
[DisallowMultipleComponent, DefaultExecutionOrder(5100)]
public sealed class InsufficientCurrencyFeedback : MonoBehaviour, IPointerClickHandler
{
    Button button;
    TMP_Text label;
    UpgradeUI permanent;
    ChapterUpgradeCardUI chapter;
    GameObject toast;
    double expires;
    bool tinted;
    Color previousColor;
    static InsufficientCurrencyFeedback active;
    public const float Duration = 3f;
    public bool ToastVisible => toast != null && toast.activeSelf;
    public bool IsInsufficient => KoreanConceptStyle.Active && button != null && !button.interactable &&
        (permanent != null ? permanent.InsufficientFunds : chapter != null && chapter.InsufficientFunds);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetActiveFeedback() => active = null;
    public static void Attach(Button button,TMP_Text label,UpgradeUI permanent,ChapterUpgradeCardUI chapter)
    {
        if(button==null||label==null)return;
        var feedback=button.GetComponent<InsufficientCurrencyFeedback>()??button.gameObject.AddComponent<InsufficientCurrencyFeedback>();
        feedback.button=button;feedback.label=label;feedback.permanent=permanent;feedback.chapter=chapter;
        feedback.Paint();
    }
    void Paint()
    {
        if(label==null)return;
        if(IsInsufficient)
        {
            if(!tinted){previousColor=label.color;tinted=true;}
            if(label.text!="재화 부족")MaterText.SetUserText(label,"재화 부족");
            label.color=new Color32(181,24,26,255);
            label.textWrappingMode=TextWrappingModes.NoWrap;
        }
        else if(tinted){label.color=previousColor;tinted=false;}
    }
    void LateUpdate()
    {
        Paint();
        if(toast!=null&&Time.realtimeSinceStartupAsDouble>=expires)HideToast();
    }
    public void OnPointerClick(PointerEventData e)
    {
        if(e.button!=PointerEventData.InputButton.Left||!isActiveAndEnabled||!IsInsufficient)return;
        if(active!=null&&active!=this)active.HideToast();
        if(toast==null)
        {
            var canvas=GetComponentInParent<Canvas>().rootCanvas;
            toast=new GameObject("Insufficient currency toast",typeof(RectTransform),typeof(CanvasGroup),typeof(Image),typeof(Canvas));
            toast.layer=canvas.gameObject.layer;toast.transform.SetParent(canvas.transform,false);
            var overlay=toast.GetComponent<Canvas>();overlay.overrideSorting=true;overlay.sortingLayerID=canvas.sortingLayerID;overlay.sortingOrder=32760;
            var group=toast.GetComponent<CanvasGroup>();group.blocksRaycasts=false;group.interactable=false;
            var image=toast.GetComponent<Image>();image.sprite=HarborSettingsStyle.Rounded;image.type=Image.Type.Sliced;image.color=new Color(.06f,.10f,.15f,.96f);image.raycastTarget=false;
            var text=new GameObject("Message",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.gameObject.layer=toast.layer;text.transform.SetParent(toast.transform,false);
            text.font=label.font;if(text.font!=null)text.fontSharedMaterial=text.font.material;
            text.text="재화가 부족합니다.";text.color=Color.white;text.alignment=TextAlignmentOptions.Center;
            text.enableAutoSizing=true;text.fontSizeMin=20;text.fontSizeMax=38;text.textWrappingMode=TextWrappingModes.NoWrap;text.raycastTarget=false;
            var tr=text.rectTransform;tr.anchorMin=Vector2.zero;tr.anchorMax=Vector2.one;tr.offsetMin=new Vector2(20,10);tr.offsetMax=new Vector2(-20,-10);
        }
        var root=toast.GetComponentInParent<Canvas>().rootCanvas;
        var rect=(RectTransform)toast.transform;var safe=Screen.safeArea;
        float scale=Mathf.Max(.01f,root.scaleFactor),width=Mathf.Min(safe.width*.82f,740*scale),height=Mathf.Min(safe.height*.12f,106*scale);
        var camera=root.renderMode==RenderMode.ScreenSpaceOverlay?null:root.worldCamera;
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)root.transform,new Vector2(safe.center.x,safe.yMin+safe.height*.17f),camera,out var position);
        rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;rect.anchoredPosition=position;rect.sizeDelta=new Vector2(width,height)/scale;
        toast.transform.SetAsLastSibling();toast.SetActive(true);active=this;expires=Time.realtimeSinceStartupAsDouble+Duration;
    }
    void HideToast(){if(toast!=null)Destroy(toast);toast=null;if(active==this)active=null;}
    void OnDisable(){HideToast();if(tinted&&label!=null)label.color=previousColor;tinted=false;}
    void OnDestroy()=>HideToast();
}
