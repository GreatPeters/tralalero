using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using IndianOceanAssets.ShooterSurvival;
using IndianOceanAssets.ShooterSurvival.Account;
using Tralalero.Notices;

// Plain-text, opt-in lobby reading. No rewards, account writes, HTML, web views or push registration.
public sealed partial class LobbyNoticeUI:MonoBehaviour
{
    const string Art="UI/Account20261018/",NoticeArt="UI/Notice20261019/";
    static LobbyNoticeUI instance;
    public static LobbyNoticeUI Current=>instance;
    public static bool Blocking=>instance!=null&&instance.modal!=null&&instance.modal.gameObject.activeInHierarchy;
    CanvasScript owner;NoticeClient client;TMP_FontAsset font,noticeGlyphSupplement;RectTransform chrome,modal,body,badge;
    TMP_Text caption,badgeCount,stateLabel;Button refresh;ScrollRect listScroll;NoticeEntry selected;
    bool wasLobby;float nextTick,listPosition=1;int readDetailFrame;
    int shownUnread=-1;
    NoticeEntry[] shownEntries;
    NoticeState shownState;
    static string T(string id,params object[] args)=>MaterText.Get(id,id,args);
    public static void Create(CanvasScript canvas)
    {
        if(canvas.GetComponent<LobbyNoticeUI>()!=null)return;
        var ui=canvas.gameObject.AddComponent<LobbyNoticeUI>();ui.Initialize(canvas);
    }
    void Initialize(CanvasScript canvas)
    {
        owner=canvas;instance=this;
        // Remote glyphs warm an owned font/atlas, never the project's persistent source font.
        var original=Resources.Load<TMP_FontAsset>("UI/CoastalRoundedJua SDF");
        font=Instantiate(original);font.name="Notice runtime font";
        font.atlasTextures=original.atlasTextures.Select(t=>t!=null?Instantiate(t):null).ToArray();
        font.material=new Material(original.material);font.material.mainTexture=font.atlasTextures[0];
        AddNoticeGlyphSupplement();
        chrome=Rect(transform,"NoticeLobby",0,0,1,1);
        var button=Button(chrome,"Notices","",.81f,.495f,.965f,.607f,Open);
        button.GetComponent<Image>().color=Color.clear;
        var picture=Icon(button.transform,"News",NoticeArt+"NoticeIcon",.12f,.27f,.88f,.98f);button.targetGraphic=picture;
        var plate=Panel(button.transform,"CaptionPlate","NavyButton",.015f,.005f,.985f,.29f);plate.GetComponent<Image>().sprite=HarborSettingsArt.Current.navyButton;plate.GetComponent<Image>().pixelsPerUnitMultiplier=1;plate.SetAsFirstSibling();
        caption=Label(button.transform,"Label",T("notice.title"),27,.025f,.035f,.975f,.28f);
        caption.color=HarborSettingsStyle.Cream;
        badge=Rect(button.transform,"UnreadBadge",.69f,.78f,1.06f,1.04f);
        var dot=badge.gameObject.AddComponent<Image>();dot.sprite=Resources.Load<Sprite>(NoticeArt+"UnreadBadge");dot.preserveAspect=true;dot.raycastTarget=false;
        badgeCount=Label(badge,"Count","",24,.05f,.06f,.95f,.94f);
        Bind(NoticeService.Ensure().Client);MaterText.Changed+=LanguageChanged;
    }
    void AddNoticeGlyphSupplement()
    {
        // Only missing Notice-native JA glyphs U+65E2/U+72B6 are supplied; retain existing fonts and atlases.
        var source=Resources.Load<Font>("GameData/NoticeJapaneseSupplement20261029");
        if(source==null)return;
        var supplement=TMP_FontAsset.CreateFontAsset(source);
        if(supplement==null)return;
        supplement.name="Notice Japanese U+65E2 U+72B6 runtime";
        if(!supplement.TryAddCharacters("\u65E2\u72B6")){Destroy(supplement);return;}
        noticeGlyphSupplement=supplement;
        font.fallbackFontAssetTable=new System.Collections.Generic.List<TMP_FontAsset>(font.fallbackFontAssetTable??new System.Collections.Generic.List<TMP_FontAsset>());
        font.fallbackFontAssetTable.Add(noticeGlyphSupplement);
    }
    void Bind(NoticeClient value){if(client!=null)client.Changed-=Changed;client=value;client.Changed+=Changed;Changed();}
    void OnDestroy(){if(client!=null)client.Changed-=Changed;MaterText.Changed-=LanguageChanged;if(instance==this)instance=null;if(font!=null)Destroy(font);if(noticeGlyphSupplement!=null)Destroy(noticeGlyphSupplement);}
    bool InLobby()=>AccountLobbyUI.LobbyVisible(owner)&&PlayAccountService.Instance?.BlocksGameplay!=true&&!CampaignRunContinuation.HasPending;
    void Update()
    {
        if(chrome==null)return;
        bool lobby=InLobby();
        if(lobby&&!wasLobby)client.Refresh();wasLobby=lobby;
        if(!lobby&&modal!=null)Close();
        if(Time.unscaledTime>=nextTick){nextTick=Time.unscaledTime+30;RefreshNotices(false);}
        if(Blocking&&Time.frameCount!=readDetailFrame&&ControllerMenuNavigation.FallbackCancelPressed)Back();
    }
    void LateUpdate()
    {
        if(!chrome)return;
        bool show=InLobby()&&!AccountLobbyUI.Blocking;
        if(chrome.gameObject.activeSelf!=show)chrome.gameObject.SetActive(show);
    }
    void LanguageChanged(){Plain(caption,T("notice.title"));if(modal!=null)Build();Changed();}
    void Changed()=>RefreshNotices(true);
    void RefreshNotices(bool fromClient)
    {
        if(badge==null)return;
        var entries=client.Visible;
        int unread=0;
        foreach(var entry in entries)if(!client.IsRead(entry))unread++;
        bool changed=unread!=shownUnread || shownState!=client.State || shownEntries==null || !entries.SequenceEqual(shownEntries);
        if(unread!=shownUnread)
        {
            shownUnread=unread;
            if(badge.gameObject.activeSelf!=(unread>0))badge.gameObject.SetActive(unread>0);
            Plain(badgeCount,unread.ToString());
        }
        shownState=client.State;shownEntries=entries;
        if(modal!=null && (changed||fromClient)){Status();if(selected==null&&changed)RenderList();}
    }
    public void Open()
    {
        if(!InLobby()||AccountLobbyUI.Blocking)return;
        selected=null;listPosition=1;Build();client.Refresh();
    }
    public void Close()
    {
        if(modal!=null){modal.gameObject.SetActive(false);Destroy(modal.gameObject);modal=null;}selected=null;listScroll=null;
    }
    public void Back(){if(selected==null){Close();return;}selected=null;Build();}
    public void ShowDetail(string id)
    {
        var entry=client.Visible.FirstOrDefault(x=>x.id==id);if(entry==null)return;
        if(listScroll!=null)listPosition=listScroll.verticalNormalizedPosition;
        // Freeze the exact validated revision shown. A newer background revision remains unread.
        selected=entry;client.MarkRead(entry);readDetailFrame=Time.frameCount;Build();
    }
    void Build()
    {
        if(modal!=null){modal.gameObject.SetActive(false);Destroy(modal.gameObject);}
        modal=Rect(transform,"NoticeModal",0,0,1,1);modal.SetAsLastSibling();
        modal.gameObject.AddComponent<MobileSafeArea>();
        var shade=modal.gameObject.AddComponent<Image>();shade.color=new Color(0,0,0,.72f);shade.raycastTarget=true;
        var frame=Panel(modal,"Frame","PanelFrame",.035f,.12f,.965f,.88f);
        var header=Panel(frame,"Header","CardFrame",.018f,.875f,.982f,.985f);
        bool hybrid=FullUIHybridArt.Apply(frame.GetComponent<Image>(),"modal-body") && FullUIHybridArt.Header(header);
        float headingSize=hybrid?54:48;
        var heading=Label(frame,"Heading",T("notice.title"),headingSize,hybrid?.22f:selected==null?.055f:.18f,hybrid?.895f:.90f,.81f,hybrid?.979f:.975f,hybrid?TextAlignmentOptions.Center:TextAlignmentOptions.MidlineLeft);
        if(hybrid)
        {
            // Keep the owned runtime atlas used for remote notice text.
            heading.color=Color.white;
            // The original 0.8*max minimum could not fit the runtime CJK line metrics,
            // causing TMP Ellipsis to emit zero characters. Preserve its native atlas.
            heading.fontSizeMin=Mathf.Max(24,headingSize*.5f);
            heading.textWrappingMode=TextWrappingModes.NoWrap;
            if(selected==null)Icon(frame,"NoticeIllustration",NoticeArt+"NoticeIcon",.04f,.89f,.155f,.975f);
        }
        var close=Button(frame,"Close","×",.86f,.911f,.965f,.977f,Close);close.GetComponent<Image>().sprite=HarborSettingsArt.Current.closeButton;close.GetComponent<Image>().pixelsPerUnitMultiplier=1;close.GetComponentInChildren<TMP_Text>().color=HarborSettingsStyle.Cream;
        FullUIOriginalClose.Apply(close);
        if(selected!=null)
        {
            var back=Button(frame,"Back","‹",.025f,.903f,.16f,.983f,Back);
            var arrow=back.GetComponentInChildren<TMP_Text>();arrow.enableAutoSizing=false;arrow.fontSize=96;arrow.overflowMode=TextOverflowModes.Overflow;arrow.textWrappingMode=TextWrappingModes.NoWrap;
        }
        body=Rect(frame,"Body",.045f,.105f,.955f,hybrid?.86f:.89f);
        stateLabel=Label(frame,"State","",23,.035f,.018f,.73f,.088f,TextAlignmentOptions.MidlineLeft);
        refresh=Button(frame,"Refresh",T("notice.refresh"),.75f,.02f,.97f,.085f,()=>client.Refresh());
        PrepareReferenceFrame();
        Status();if(selected==null)RenderList();else RenderDetail();
    }
    void Status()
    {
        if(stateLabel==null)return;
        string key=client.State==NoticeState.Loading?"notice.loading":client.State==NoticeState.Cached?"notice.cached":client.State==NoticeState.Unavailable?"notice.error":"notice.updated";
        if(client.State==NoticeState.Unconfigured||client.LastFetched==DateTime.MinValue)key=client.State==NoticeState.Loading?"notice.loading":client.State==NoticeState.Unavailable?"notice.error":"notice.empty";
        string value=T(key,client.LastFetched.ToLocalTime().ToString("yyyy.MM.dd HH:mm"));
        if(client.SavingFailed)value=T("notice.save_error");
        if(stateLabel.text!=value)Plain(stateLabel,value);
        if(refresh.interactable==client.Fetching)refresh.interactable=!client.Fetching;
    }
    void ClearBody(){foreach(Transform c in body){c.gameObject.SetActive(false);Destroy(c.gameObject);}listScroll=null;}
    void RenderList()
    {
        float pos=listScroll==null?listPosition:listScroll.verticalNormalizedPosition;ClearBody();var notices=client.Visible;
        if(notices.Length==0)
        {
            Icon(body,"EmptyIcon",NoticeArt+"NoticeIcon",.33f,.53f,.67f,.78f);
            string key=client.State==NoticeState.Loading?"notice.loading":client.State==NoticeState.Unavailable?"notice.retry_hint":"notice.empty";
            ReferenceEmpty(Label(body,"Empty",T(key),35,.08f,.34f,.92f,.50f));return;
        }
        var content=Scroll(body,"NoticeList",out listScroll);
        Canvas.ForceUpdateCanvases();float rowWidth=Mathf.Max(1,listScroll.viewport.rect.width),offset=0;
        const float topInset=22,bottomInset=22,metaHeight=44,textGap=8,rowGap=14;
        for(int i=0;i<notices.Length;i++)
        {
            var entry=notices[i];var row=Rect(content,"Notice_"+entry.id,0,1,1,1);row.pivot=new Vector2(.5f,1);
            var surface=row.gameObject.AddComponent<Image>();surface.sprite=Resources.Load<Sprite>("UI/ArtCraft20261015/Card");surface.type=Image.Type.Sliced;
            FullUIHybridArt.Apply(surface,"mission-row");
            var click=row.gameObject.AddComponent<Button>();click.targetGraphic=surface;click.onClick.AddListener(()=>ShowDetail(entry.id));
            float titleLeft=entry.pinned?.28f:.045f;
            var title=Label(row,"Title",entry.Text(MaterText.Language).title,35,titleLeft,0,.90f,1,TextAlignmentOptions.TopLeft);
            // Measure the actual localized native title; long remote titles keep their needed rows.
            float titleHeight=Mathf.Max(48,title.GetPreferredValues(title.text,rowWidth*(.90f-titleLeft),0).y+8);
            float rowHeight=topInset+titleHeight+textGap+metaHeight+bottomInset;
            row.sizeDelta=new Vector2(0,rowHeight);row.anchoredPosition=new Vector2(0,-offset);
            title.rectTransform.anchorMin=new Vector2(titleLeft,(bottomInset+metaHeight+textGap)/rowHeight);
            title.rectTransform.anchorMax=new Vector2(.90f,1-topInset/rowHeight);
            if(entry.pinned)
            {
                var pin=Panel(row,"Pinned","CardFrame",.04f,1-(topInset+48)/rowHeight,.255f,1-topInset/rowHeight);
                FullUIHybridArt.Apply(pin.GetComponent<Image>(),"button-primary");
                var pinText=Label(pin,"Caption",T("notice.pinned"),25,.05f,.08f,.95f,.92f);
                pinText.fontSizeMin=16;pinText.textWrappingMode=TextWrappingModes.NoWrap;
            }
            string meta=Date(entry);
            float metaBottom=bottomInset/rowHeight,metaTop=(bottomInset+metaHeight)/rowHeight;
            Label(row,"Date",meta,24,.045f,metaBottom,.66f,metaTop,TextAlignmentOptions.MidlineLeft);
            var readLabel=Label(row,"Read",T(client.IsRead(entry)?"notice.read":"notice.unread"),25,.67f,metaBottom,.95f,metaTop,TextAlignmentOptions.MidlineRight);
            readLabel.color=client.IsRead(entry)?new Color(.38f,.48f,.48f):new Color(.02f,.43f,.43f);
            float arrowCenter=1-(topInset+titleHeight*.5f)/rowHeight;
            var openArrow=Label(row,"Open","›",32,.91f,arrowCenter-30/rowHeight,.98f,arrowCenter+30/rowHeight);
            openArrow.enableAutoSizing=false;openArrow.fontSize=64;openArrow.overflowMode=TextOverflowModes.Overflow;openArrow.textWrappingMode=TextWrappingModes.NoWrap;
            offset+=rowHeight+rowGap;
        }
        content.sizeDelta=new Vector2(0,Mathf.Max(0,offset-rowGap));
        Canvas.ForceUpdateCanvases();listScroll.verticalNormalizedPosition=pos;
        ReferenceRows();
    }
    void RenderDetail()
    {
        ClearBody();var content=Scroll(body,"NoticeDetail",out var scroll);var text=selected.Text(MaterText.Language);
        Canvas.ForceUpdateCanvases();float width=Mathf.Max(300,scroll.viewport.rect.width);
        var title=PixelLabel(content,"Title",text.title,42,0,150,width,true);
        float titleHeight=Mathf.Max(70,title.GetPreferredValues(text.title,width-36,0).y+20);SetPixel(title.rectTransform,0,titleHeight,width);
        var date=PixelLabel(content,"Date",Date(selected)+(selected.pinned?"  ·  "+T("notice.pinned"):""),25,titleHeight+12,48,width,false);
        var copy=PixelLabel(content,"BodyText",text.body,32,titleHeight+86,200,width,false);
        float copyHeight=copy.GetPreferredValues(text.body,width-36,0).y+28;SetPixel(copy.rectTransform,titleHeight+86,copyHeight,width);
        float total=titleHeight+86+copyHeight+28;
        if(!string.IsNullOrEmpty(selected.linkUrl)&&client.LinkAllowed(selected.linkUrl))
        {
            var link=Button(content,"ExternalLink",T("notice.link"),0,1,1,1,()=>{if(client.LinkAllowed(selected.linkUrl))Application.OpenURL(selected.linkUrl);});
            SetPixel((RectTransform)link.transform,total,90,width);total+=110;
        }
        content.sizeDelta=new Vector2(0,Mathf.Max(total,scroll.viewport.rect.height));scroll.verticalNormalizedPosition=1;
        ReferenceDetail();
    }
    static string Date(NoticeEntry entry)=>NoticeValidation.Date(entry.publishedUtc).ToLocalTime().ToString("yyyy.MM.dd");
    TMP_Text PixelLabel(Transform p,string name,string text,float size,float top,float height,float width,bool bold)
    {
        var label=Label(p,name,text,size,0,1,1,1,TextAlignmentOptions.TopLeft);label.enableAutoSizing=false;label.overflowMode=TextOverflowModes.Overflow;
        SetPixel(label.rectTransform,top,height,width);return label;
    }
    static void SetPixel(RectTransform r,float top,float height,float width)
    {r.anchorMin=r.anchorMax=new Vector2(.5f,1);r.pivot=new Vector2(.5f,1);r.sizeDelta=new Vector2(width-36,height);r.anchoredPosition=new Vector2(0,-top);}
    RectTransform Scroll(Transform parent,string name,out ScrollRect scroll)
    {
        var root=Rect(parent,name,0,0,1,1);scroll=root.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=55;
        var view=Rect(root,"Viewport",0,0,1,1);view.gameObject.AddComponent<RectMask2D>();var hit=view.gameObject.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
        var content=Rect(view,"Content",0,1,1,1);content.pivot=new Vector2(.5f,1);scroll.viewport=view;scroll.content=content;return content;
    }
    static RectTransform Rect(Transform p,string name,float x0,float y0,float x1,float y1)
    {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(p,false);r.anchorMin=new Vector2(x0,y0);r.anchorMax=new Vector2(x1,y1);r.offsetMin=r.offsetMax=Vector2.zero;return r;}
    RectTransform Panel(Transform p,string name,string sprite,float x0,float y0,float x1,float y1)
    {var r=Rect(p,name,x0,y0,x1,y1);var i=r.gameObject.AddComponent<Image>();i.sprite=sprite=="PanelFrame"||sprite=="CardFrame"?Resources.Load<Sprite>("UI/ArtCraft20261015/Card"):Resources.Load<Sprite>(Art+sprite);i.type=Image.Type.Sliced;i.pixelsPerUnitMultiplier=i.sprite!=null&&i.sprite.rect.width>128?4:1;i.raycastTarget=false;return r;}
    Image Icon(Transform p,string name,string sprite,float x0,float y0,float x1,float y1)
    {var r=Rect(p,name,x0,y0,x1,y1);var i=r.gameObject.AddComponent<Image>();i.sprite=Resources.Load<Sprite>(sprite);i.preserveAspect=true;i.raycastTarget=false;return i;}
    TMP_Text Label(Transform p,string name,string text,float size,float x0,float y0,float x1,float y1,TextAlignmentOptions align=TextAlignmentOptions.Center)
    {var t=Rect(p,name,x0,y0,x1,y1).gameObject.AddComponent<KoreanReadableText>();t.font=font;t.fontSize=size;t.fontSizeMin=Mathf.Max(22,size*.8f);t.fontSizeMax=size;t.enableAutoSizing=true;t.color=new Color(.09f,.24f,.31f);t.alignment=align;t.textWrappingMode=TextWrappingModes.Normal;t.overflowMode=TextOverflowModes.Ellipsis;t.raycastTarget=false;t.richText=false;Plain(t,text);return t;}
    static void Plain(TMP_Text label,string text){if(label==null)return;label.richText=false;MaterText.SetUserText(label,text);}
    Button Button(Transform p,string name,string text,float x0,float y0,float x1,float y1,Action action)
    {var r=Panel(p,name,"CardFrame",x0,y0,x1,y1);var image=r.GetComponent<Image>();image.raycastTarget=true;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;b.onClick.AddListener(()=>action());Label(r,"Caption",text,28,.04f,.04f,.96f,.96f);
        if(name!="Close"&&name!="Notices")FullUIHybridArt.Bind(b);return b;}
#if UNITY_EDITOR
    public void SetValidationClient(NoticeClient value)
    {if(!CampaignRunContinuation.ValidationIsolation)throw new InvalidOperationException("Isolated Play only");Close();Bind(value);}
#endif
}
