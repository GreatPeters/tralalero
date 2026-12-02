using UnityEngine;
using UnityEngine.UI;

// Tapered manga rays around all four edges, leaving the aiming corridor open.
public sealed class HighwayRushLines : MaskableGraphic
{
    readonly RectTransform[] controls=new RectTransform[3];
    readonly Rect[] exclusions=new Rect[3];
    readonly Vector3[] corners=new Vector3[4];
    readonly Canvas[] controlCanvases=new Canvas[3];
    readonly (bool active, Rect rect, Matrix4x4 matrix, Matrix4x4 view, Matrix4x4 projection, Rect pixels)[] layout=new (bool,Rect,Matrix4x4,Matrix4x4,Matrix4x4,Rect)[3];
    bool layoutValid;
    (Rect safe,int width,int height,bool korean,Matrix4x4 matrix) lastViewport;
    int rayCount;
    public void Bind(RectTransform weapon,RectTransform speed,RectTransform rail)
    {
        controls[0]=weapon;controls[1]=speed;controls[2]=rail;
        for(int i=0;i<controls.Length;i++)controlCanvases[i]=controls[i]?controls[i].GetComponentInParent<Canvas>():null;
        layoutValid=false;
    }
    protected override void OnEnable()
    {
        base.OnEnable();
        layoutValid=false; rayCount=HighwayChapter2Data.Count("speedLineCount");
    }

    void ReadExclusions()
    {
        var viewport=(Screen.safeArea,Screen.width,Screen.height,SelectedHudLayout.Korean,rectTransform.localToWorldMatrix);
        bool changed=!layoutValid || !viewport.Equals(lastViewport);
        lastViewport=viewport;
        for(int i=0;i<3;i++)
        {
            var control=controls[i];
            bool active=control && control.gameObject.activeInHierarchy;
            var canvas=controlCanvases[i];
            var camera=canvas && canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
            var state=(active,active?control.rect:default,active?control.localToWorldMatrix:default,
                camera?camera.worldToCameraMatrix:default,camera?camera.projectionMatrix:default,camera?camera.pixelRect:default);
            if(!changed && state.Equals(layout[i]))continue;
            layout[i]=state;
            Rect screen;
            if(active)
            {
                control.GetWorldCorners(corners);
                Vector2 lo=Vector2.one*float.MaxValue,hi=Vector2.one*float.MinValue;
                foreach(var p in corners)
                {
                    var xy=RectTransformUtility.WorldToScreenPoint(camera,p);
                    lo=Vector2.Min(lo,xy);hi=Vector2.Max(hi,xy);
                }
                screen=Rect.MinMaxRect(lo.x,lo.y,hi.x,hi.y);
            }
            else screen=i==0?SelectedHudLayout.Weapon:i==1?SelectedHudLayout.Speed:SelectedHudLayout.Route;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,screen.min-Vector2.one*8,null,out var a);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,screen.max+Vector2.one*8,null,out var b);
            exclusions[i]=Rect.MinMaxRect(a.x,a.y,b.x,b.y);
        }
        layoutValid=true;
    }
    private void Update()
    {
        if (isActiveAndEnabled) SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if(!isActiveAndEnabled)return;
        ReadExclusions();
        var rect = rectTransform.rect;
        var focus = rect.center + Vector2.up * rect.height * .08f;
        int count = rayCount;
        float perimeter = 2 * (rect.width + rect.height);
        for (int i = 0; i < count; i++)
        {
            float seed = Mathf.Repeat(i * .618034f, 1);
            float along = perimeter * (i + seed * .65f) / count;
            Vector2 edge;
            if (along < rect.width) edge = new Vector2(rect.xMin + along, rect.yMax);
            else if ((along -= rect.width) < rect.height) edge = new Vector2(rect.xMax, rect.yMax - along);
            else if ((along -= rect.height) < rect.width) edge = new Vector2(rect.xMax - along, rect.yMin);
            else edge = new Vector2(rect.xMin, rect.yMin + along - rect.width);

            var direction = (edge - focus).normalized;
            var normal = new Vector2(-direction.y, direction.x);
            float pulse = .5f + .5f * Mathf.Sin(Time.time * 14 + seed * Mathf.PI * 2);
            var tip = Vector2.Lerp(focus, edge, .60f + seed * .22f + pulse * .05f);
            var outside = edge + direction * 12;
            float width = (i % 5 == 0 ? 6.5f : 1.6f) + seed * 2;
            // Include both tapered triangles and the offset light companion in the ink bounds.
            Vector2 pad=Vector2.one*(width+3f);
            var min=Vector2.Min(tip,outside)-pad;var max=Vector2.Max(tip,outside)+pad;
            var ink=Rect.MinMaxRect(min.x,min.y,max.x,max.y);
            if(ink.Overlaps(exclusions[0]) || ink.Overlaps(exclusions[1]) || ink.Overlaps(exclusions[2]))continue;
            bool fadeAtHud = edge.y >= rect.yMax - .1f;
            // Thin light companions keep the black ink visible over dark asphalt.
            Ray(mesh, tip + normal * 3, outside + normal * 3, normal, width * .6f,
                new Color(1, 1, 1, .40f + pulse * .12f), fadeAtHud);
            Ray(mesh, tip, outside, normal, width, new Color(.015f, .02f, .03f, .8f + pulse * .18f), fadeAtHud);
        }
    }

    private static void Ray(VertexHelper mesh, Vector2 tip, Vector2 edge, Vector2 normal, float width, Color color, bool fadeAtHud)
    {
        int start = mesh.currentVertCount;
        var faint = color; faint.a *= .45f;
        var outer = color; if (fadeAtHud) outer.a = 0;
        var middle = Vector2.Lerp(tip, edge, .78f);
        mesh.AddVert(tip, faint, Vector2.zero);
        mesh.AddVert(middle - normal * width * .78f, color, Vector2.zero);
        mesh.AddVert(middle + normal * width * .78f, color, Vector2.zero);
        mesh.AddVert(edge - normal * width, outer, Vector2.zero);
        mesh.AddVert(edge + normal * width, outer, Vector2.zero);
        mesh.AddTriangle(start, start + 1, start + 2);
        mesh.AddTriangle(start + 1, start + 3, start + 2);
        mesh.AddTriangle(start + 2, start + 3, start + 4);
    }
}
