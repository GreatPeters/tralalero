using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Selected Classic board: native scalable frame and live Korean text, never a screenshot mask.
[DefaultExecutionOrder(2100)]
public sealed class ClassicNoticePresentation : MonoBehaviour
{
    public TMP_Text message, heading;
    public bool timer;
    private ClassicNoticeGraphic face;
    private ClassicNoticeGraphic badge;
    private TMP_Text symbol;
    internal bool CacheMessageLayout { get; set; }
    private (Vector2 size,TMP_Text label,TMP_FontAsset font,string text,bool timer) lastLayout;
    private static readonly string[] oldArt={"Market announcement icon","Native timer stopwatch","Separated notice illustration","Separated notice response"};
    public static ClassicNoticePresentation Bind(GameObject panel, TMP_Text message, TMP_Text heading = null, bool timer = false)
    {
        var view = panel.GetComponent<ClassicNoticePresentation>() ?? panel.AddComponent<ClassicNoticePresentation>();
        if(panel.GetComponent<ClassicNoticeSlot>()==null)panel.AddComponent<ClassicNoticeSlot>();
        view.message = message; view.heading = heading; view.timer = timer;
        return view;
    }
    void LateUpdate()
    {
        if (message == null) return;
        var rect = transform as RectTransform;
        var canvas = GetComponentInParent<Canvas>();
        if (rect == null || canvas == null) return;
        if(CacheMessageLayout && lastLayout.Equals((rect.rect.size,message,message.font,message.text,timer)))return;
        var old = GetComponent<Image>(); if (old != null) old.enabled = false;
        if (face == null)
        {
            face = new GameObject("Classic cream frame", typeof(RectTransform), typeof(CanvasRenderer), typeof(ClassicNoticeGraphic)).GetComponent<ClassicNoticeGraphic>();
            face.transform.SetParent(transform, false); face.transform.SetAsFirstSibling(); face.raycastTarget = false;
            badge = new GameObject("Classic gold badge", typeof(RectTransform), typeof(CanvasRenderer), typeof(ClassicNoticeGraphic)).GetComponent<ClassicNoticeGraphic>();
            badge.transform.SetParent(transform, false); badge.badge = true;
            badge.color = new Color32(239,185,67,255); badge.raycastTarget = false;
            symbol = new GameObject("Classic live symbol", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            symbol.transform.SetParent(badge.transform, false); symbol.font = message.font; symbol.raycastTarget = false;
        }
        face.gameObject.SetActive(true); badge.gameObject.SetActive(true);
        foreach (var name in oldArt)
        { var child=transform.Find(name); if(child!=null) child.gameObject.SetActive(false); }
        if (heading != null) heading.gameObject.SetActive(false);
        float width = rect.rect.width;
        if (width < 1) return;
        float font = width * .056f;
        message.gameObject.SetActive(true);
        message.enableAutoSizing = false; message.fontSize = font; message.fontStyle = FontStyles.Bold;
        message.color = new Color32(20,59,70,255); message.outlineWidth = 0;
        message.alignment = TextAlignmentOptions.Center; message.textWrappingMode = TextWrappingModes.Normal;
        message.margin = Vector4.zero;
        float needed = message.GetPreferredValues(message.text, width * .78f, float.PositiveInfinity).y;
        float height = Mathf.Clamp(needed + width * .072f + (timer ? width*.035f : 0), width * .15f, width * .27f);
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        Box(face.rectTransform, 0, 0, 1, 1);
        float side = width * .091f;
        badge.rectTransform.anchorMin=badge.rectTransform.anchorMax=new Vector2(0,.5f);
        badge.rectTransform.pivot=Vector2.one*.5f;badge.rectTransform.anchoredPosition=new Vector2(width*.077f,timer?height*.06f:0);
        badge.rectTransform.sizeDelta=Vector2.one*side;
        Box(symbol.rectTransform,0,0,1,1);symbol.text=timer?"":"!";symbol.fontSize=side*.72f;
        if(badge.clock!=timer){badge.clock=timer;badge.SetVerticesDirty();}
        symbol.color=new Color32(24,60,66,255);symbol.alignment=TextAlignmentOptions.Center;symbol.fontStyle=FontStyles.Bold;
        Box(message.rectTransform,.145f,timer?.27f:.12f,.96f,.88f);
        var track=transform.Find("Native timer track") as RectTransform;
        if(track!=null) Box(track,.15f,.12f,.96f,.20f);
        if(CacheMessageLayout)lastLayout=(rect.rect.size,message,message.font,message.text,timer);
    }
    void OnDisable()
    {
        lastLayout=default;
        var old=GetComponent<Image>();if(old!=null)old.enabled=true;
        if(face!=null)face.gameObject.SetActive(false);if(badge!=null)badge.gameObject.SetActive(false);
        if(heading!=null)heading.gameObject.SetActive(true);
    }
    static void Box(RectTransform rect,float x0,float y0,float x1,float y1)
    {rect.anchorMin=new Vector2(x0,y0);rect.anchorMax=new Vector2(x1,y1);rect.offsetMin=rect.offsetMax=Vector2.zero;rect.localScale=Vector3.one;}
}
[RequireComponent(typeof(CanvasRenderer))]
public sealed class ClassicNoticeGraphic : MaskableGraphic
{
    public bool badge, clock;
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();var r=rectTransform.rect;float unit=r.width/728f;
        if(badge)
        {
            Disc(vh,r.center,Mathf.Min(r.width,r.height)*.5f,new Color32(239,185,67,255));
            if(clock)
            {
                float radius=r.width*.30f;var ink=new Color32(24,60,66,255);
                for(int i=0;i<32;i++){float a=i*Mathf.PI/16,b=(i+1)*Mathf.PI/16;Line(vh,r.center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,r.center+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*radius,r.width*.065f,ink);}
                Line(vh,r.center,r.center+Vector2.up*radius*.65f,r.width*.065f,ink);
                Line(vh,r.center,r.center+Vector2.right*radius*.48f,r.width*.065f,ink);
            }
            return;
        }
        Panel(vh,r,0,10*unit,new Color32(16,59,69,255),new Color32(16,59,69,255));
        Panel(vh,r,2*unit,10*unit,new Color32(203,173,101,255),new Color32(203,173,101,255));
        Panel(vh,r,4*unit,10*unit,new Color32(241,223,170,255),new Color32(255,246,216,255));
    }
    static void Disc(VertexHelper vh,Vector2 p,float radius,Color32 ink)
    {int v=vh.currentVertCount;vh.AddVert(p,ink,Vector2.zero);for(int i=0;i<=32;i++){float a=i*Mathf.PI/16;vh.AddVert(p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,ink,Vector2.zero);if(i>0)vh.AddTriangle(v,v+i,v+i+1);}}
    static void Line(VertexHelper vh,Vector2 a,Vector2 b,float width,Color32 ink)
    {var n=new Vector2(-(b-a).y,(b-a).x).normalized*width*.5f;int v=vh.currentVertCount;foreach(var p in new[]{a+n,b+n,b-n,a-n})vh.AddVert(p,ink,Vector2.zero);vh.AddTriangle(v,v+1,v+2);vh.AddTriangle(v,v+2,v+3);}
    static void Panel(VertexHelper vh,Rect r,float inset,float radius,Color32 bottom,Color32 top)
    {
        r=new Rect(r.x+inset,r.y+inset,r.width-2*inset,r.height-2*inset);
        if(r.width<=0||r.height<=0)return;
        radius=Mathf.Clamp(radius-inset,0,Mathf.Min(r.width,r.height)*.5f);
        int first=vh.currentVertCount;vh.AddVert(r.center,Color32.Lerp(bottom,top,.5f),Vector2.zero);
        for(int corner=0;corner<4;corner++)for(int j=0;j<=8;j++)
        {
            float angle=(corner*90+j*90f/8)*Mathf.Deg2Rad;
            Vector2 center=new Vector2(corner==0||corner==3?r.xMax-radius:r.xMin+radius,corner<2?r.yMax-radius:r.yMin+radius);
            Vector2 p=center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
            vh.AddVert(p,Color32.Lerp(bottom,top,Mathf.InverseLerp(r.yMin,r.yMax,p.y)),Vector2.zero);
        }
        for(int i=0;i<36;i++)vh.AddTriangle(first,first+1+i,first+1+(i+1)%36);
    }
}
