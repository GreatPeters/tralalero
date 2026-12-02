using System.Collections;
using IndianOceanAssets.ShooterSurvival;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Scene loads show the destination, a sneaker motif and a tip, hide the world and
// block input until the new scene has rendered. No percentage is shown because Unity's
// single-scene progress jumps from 0.9 to done and would be a fake number.
public sealed class LoadingOverlay : MonoBehaviour
{
    internal static bool ReleasingSceneAssets { get; private set; }
    // Authoring source: MasterText.xlsx / 로딩팁. No loading-time delay is added for tips.
    public static string[] Tips => System.Array.ConvertAll(MaterText.LoadingTips,x=>MaterText.Get(x.textKey));
    static string previousTip;
    LoadingTipDefinition[] tipPool;
    Image tipImage;
    float nextTipAt;
    private static LoadingOverlay instance;
    private RectTransform shoe;
    private Image[] steps;
    private TMP_Text tip;
    private TMP_Text destination;
    private CanvasGroup group;
    private bool loading;

    public static bool IsLoading => instance != null && instance.loading;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { instance = null; previousTip = null; }

    public static string NextTip()
    {
        var selected=LoadingTipSelector.Select(MaterText.LoadingTips,previousTip,Random.Range(0,int.MaxValue));
        if(selected==null)return "";previousTip=selected.id;return MaterText.Get(selected.textKey);
    }
    void ChooseTip()
    {
        var selected=LoadingTipSelector.Select(tipPool,previousTip,Random.Range(0,int.MaxValue));
        MaterText.Set(tip,selected==null?"":MaterText.Get(selected.textKey));
        if(selected!=null)previousTip=selected.id;
        var sprite=selected==null||string.IsNullOrEmpty(selected.imageKey)?null:Resources.Load<Sprite>(selected.imageKey);
        tipImage.sprite=sprite;tipImage.enabled=sprite!=null;nextTipAt=Time.unscaledTime+6;
        FullUIFlowPresentation.LoadingTip(tip,tipImage);
    }

    // Shows the overlay first, waits one rendered frame, then loads. Falls back to a plain load
    // when called outside Play Mode.
    public static void LoadScene(string sceneName)
    {
        if (!Application.isPlaying) { SceneManager.LoadScene(sceneName); return; }
        Begin(sceneName, null);
    }

    // For callers that already own a coroutine (chapter transition). The load itself runs on the
    // persistent overlay, so it finishes even though the caller is destroyed with its scene.
    public static IEnumerator LoadSceneRoutine(string sceneName, System.Action beforeLoad = null)
    {
        var routine = Begin(sceneName, beforeLoad);
        if (routine != null) yield return routine;
    }

    private static Coroutine Begin(string sceneName, System.Action beforeLoad)
    {
        var overlay = Ensure();
        if (overlay.loading) return null;
        overlay.loading = true;
        overlay.gameObject.SetActive(true);
        return overlay.StartCoroutine(overlay.Load(sceneName, beforeLoad));
    }

    private static LoadingOverlay Ensure()
    {
        if (instance != null) return instance;
        var root = new GameObject("Loading Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        DontDestroyOnLoad(root);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 1000;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1080, 1920); scaler.matchWidthOrHeight = 0; scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
        instance = root.AddComponent<LoadingOverlay>();
        instance.group = root.GetComponent<CanvasGroup>();
        instance.Build(root.transform);
        root.SetActive(false);
        return instance;
    }

    private void Build(Transform root)
    {
        var shade = Child(root, "Shade", 0, 0, 1, 1).gameObject.AddComponent<Image>();
        shade.color = new Color(.025f, .075f, .19f, 1f); shade.raycastTarget = true;
        var sea = Resources.Load<Sprite>("UI/ArtCraft20261015/LoadingSea");
        if (sea != null)
        {
            shade.sprite = sea; shade.color = Color.white;
            var cover=shade.gameObject.AddComponent<AspectRatioFitter>();
            cover.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;
            cover.aspectRatio=sea.rect.width/sea.rect.height;
        }
        var font = Resources.Load<TMP_FontAsset>("UI/CoastalRoundedJua SDF");
        destination = Text(root,"Destination",font,"",52,.1f,.67f,.9f,.735f);
        destination.color=HarborSettingsStyle.Cream;
        shoe = Child(root,"Sneaker",.5f,.53f,.5f,.53f);
        shoe.sizeDelta=new Vector2(260,260);
        var icon=shoe.gameObject.AddComponent<Image>();
        icon.sprite=Resources.Load<Sprite>("UI/LoadingSneaker");icon.preserveAspect=true;icon.raycastTarget=false;
        var title = Text(root, "Title", font, "불러오는 중", 36, .1f, .405f, .9f, .445f);
        title.color = new Color(.71f,.83f,.91f);
        steps=new Image[3];
        for(int i=0;i<steps.Length;i++)
        {
            var rect=Child(root,"Step"+i,.5f,.375f,.5f,.375f);rect.sizeDelta=new Vector2(13,13);rect.anchoredPosition=new Vector2((i-1)*31,0);
            steps[i]=rect.gameObject.AddComponent<Image>();steps[i].sprite=HarborSettingsStyle.Disc;steps[i].raycastTarget=false;
        }
        var rule=Child(root,"TipRule",.39f,.225f,.61f,.226f).gameObject.AddComponent<Image>();
        rule.color=new Color(.8f,.71f,.43f,.55f);rule.raycastTarget=false;
        tipImage=Child(root,"TipIllustration",.35f,.245f,.65f,.355f).gameObject.AddComponent<Image>();
        tipImage.preserveAspect=true;tipImage.raycastTarget=false;
        tip = Text(root, "Tip", font, "", 33, .14f, .12f, .86f, .205f);
        tip.color = new Color(.78f, .85f, .89f);
        tip.textWrappingMode = TextWrappingModes.Normal;
        FullUIFlowPresentation.Loading(root,destination,title,tip,tipImage);
        LoadingReferencePresentation.Watch(root);
    }

    private static RectTransform Child(Transform parent, string name, float x0, float y0, float x1, float y1)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(x0, y0); rect.anchorMax = new Vector2(x1, y1); rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static TMP_Text Text(Transform parent, string name, TMP_FontAsset font, string value, float size, float x0, float y0, float x1, float y1)
    {
        var text = Child(parent, name, x0, y0, x1, y1).gameObject.AddComponent<KoreanReadableText>();
        if (font != null) text.font = font;
        MaterText.Set(text, value); text.fontSize = size; text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false;
        return text;
    }

    public static string DestinationName(string sceneName)
    {
        switch(sceneName)
        {
            case "HighWay": return "고속도로";
            case "RestStop": return "휴게소";
            case "Jamsil": return "도심";
            case "ShoeTower": return "신발 타워";
            default: return "노량진 수산시장";
        }
    }

    private IEnumerator Load(string sceneName, System.Action beforeLoad)
    {
        loading = true;
        try
        {
        MaterText.Set(destination,DestinationName(sceneName));
        FullUIFlowPresentation.LoadingDestination(transform,destination,sceneName);
        int chapter=sceneName=="HighWay"?2:sceneName=="RestStop"?3:sceneName=="Jamsil"?4:sceneName=="ShoeTower"?5:1;
        bool first=(AccountLocalStore.Ledger?.Current.progress.runs??0)==0&&PlayerPrefs.GetInt("chapter_unlocked",1)<=1;
        tipPool=LoadingTipSelector.Eligible(MaterText.LoadingTips,chapter,first,EndlessRun.Active);ChooseTip();
        gameObject.SetActive(true);
        group.alpha = 1; group.blocksRaycasts = true;
        yield return null; // let the overlay render before the synchronous part of the load
        yield return new WaitForEndOfFrame();
        beforeLoad?.Invoke();
        // The blocking overlay owns this scene transition. Await cleanup here so
        // its work has finished before the destination can start a run.
        if (Application.platform == RuntimePlatform.Android && !TimeManager.isGameRunning)
        {
            ReleasingSceneAssets=true;
            yield return Resources.UnloadUnusedAssets();
            ReleasingSceneAssets=false;
        }
        var op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
        if (op != null) while (!op.isDone) yield return null;
        // Keep the world covered until the new scene has started and drawn a frame.
        yield return null;
        yield return new WaitForEndOfFrame();
        yield return null;
        }
        finally
        {
            // A failed load must release the overlay so its caller can retry.
            // Callers retain their own progression/persistence barrier until success.
            loading = false;
            ReleasingSceneAssets=false;
            if (this != null) gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if(loading&&Time.unscaledTime>=nextTipAt)ChooseTip();
        if (shoe != null) shoe.anchoredPosition=new Vector2(0,Mathf.Sin(Time.unscaledTime*3.2f)*7);
        if (steps != null)
            for(int i=0;i<steps.Length;i++)
                steps[i].color=FullUIFlowPresentation.LoadingStepColor(.25f+.75f*Mathf.Pow((Mathf.Sin(Time.unscaledTime*4-i*.85f)+1)*.5f,2));
    }
}
