using System.Linq;
using IndianOceanAssets.ShooterSurvival.Account;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class AccountLobbyUI
{
    TMP_Text lobbyReferenceXp;
    bool lobbyReferenceWasActive;
    readonly System.Collections.Generic.List<System.Action> lobbyReferenceRestore=new();
    readonly System.Collections.Generic.HashSet<UnityEngine.Object> lobbyReferenceSaved=new();
    void LRHide(Transform t){if(t==null)return;var obj=t.gameObject;if(lobbyReferenceSaved.Add(obj)){bool active=obj.activeSelf;lobbyReferenceRestore.Add(()=>{if(obj!=null)obj.SetActive(active);});}obj.SetActive(false);}
    void CaptureLobbyReferenceVisuals()
    {
        if(conceptMenu!=null && lobbyReferenceSaved.Add(conceptMenu))
            lobbyReferenceRestore.Add(WorkshopControls.Preserve(conceptMenu));
        var roots=new[]{transform.Find("UI/Top/Resource"),transform.Find("UI/Top/Setting/Image"),transform.Find("UI/Main/Bottom"),transform.Find("UI/Main/Center/StartHint"),chrome.Find("Profile")};
        foreach(var root in roots)if(root!=null)
        {
            foreach(var b in root.GetComponentsInChildren<Button>(true))if(lobbyReferenceSaved.Add(b))lobbyReferenceRestore.Add(WorkshopControls.Preserve(b));
            foreach(var image in root.GetComponentsInChildren<Image>(true))if(lobbyReferenceSaved.Add(image)){var sprite=image.sprite;var color=image.color;bool enabled=image.enabled;var type=image.type;bool aspect=image.preserveAspect;lobbyReferenceRestore.Add(()=>{if(image!=null){image.sprite=sprite;image.color=color;image.enabled=enabled;image.type=type;image.preserveAspect=aspect;}});}
            foreach(var text in root.GetComponentsInChildren<TMP_Text>(true))if(lobbyReferenceSaved.Add(text)){bool enabled=text.enabled;lobbyReferenceRestore.Add(()=>{if(text!=null)text.enabled=enabled;});}
        }
        var hint=transform.Find("UI/Main/Center/StartHint");foreach(string n in new[]{"Left","Right","Finger"}){var t=hint?.Find(n) as RectTransform;if(t==null||!lobbyReferenceSaved.Add(t))continue;var min=t.anchorMin;var max=t.anchorMax;var pivot=t.pivot;var position=t.anchoredPosition;var size=t.sizeDelta;lobbyReferenceRestore.Add(()=>{if(t!=null){t.anchorMin=min;t.anchorMax=max;t.pivot=pivot;t.anchoredPosition=position;t.sizeDelta=size;}});}
    }
    void RestoreLobbyReferenceVisuals(){for(int i=lobbyReferenceRestore.Count-1;i>=0;i--)lobbyReferenceRestore[i]();lobbyReferenceRestore.Clear();lobbyReferenceSaved.Clear();}
    static Sprite LRArt(string key)=>Resources.Load<Sprite>("UI/LobbyReferenceV7/"+key);
    static bool LobbyReferenceActive=>KoreanConceptStyle.Active&&LRArt("l-header")!=null;
    static void LRSurface(Image image,string key){PRSurface(image,null);if(image!=null){image.sprite=LRArt(key);image.color=Color.white;}}
    float LobbyReferenceScale=>Mathf.Min(chrome.rect.width/916f,chrome.rect.height/1100f);
    void LRPixels(Transform t,float x,float y,float w,float h,bool bottom=false)
    {if(t==null)return;float s=LobbyReferenceScale,hh=chrome.rect.height;float top=bottom?(y+h)*s:hh-y*s;float offset=(chrome.rect.width-916*s)*.5f;FitCanvasBounds(t as RectTransform,(offset+x*s)/chrome.rect.width,(top-h*s)/hh,(offset+(x+w)*s)/chrome.rect.width,top/hh);}
    void RefreshLobbyReferenceXp()
    {
        if(lobbyReferenceXp==null)return;var ledger=AccountLocalStore.Ledger;if(ledger==null)return;
        int shown=ledger.LevelAtExperience(PresentedHeaderXp(ledger));long start=ledger.Catalog.levels[shown-1].xp,end=shown<50?ledger.Catalog.levels[shown].xp:start;
        string value="경험치 "+LobbyHeaderFormatting.ExperiencePercent(PresentedHeaderXp(ledger)-start,end-start);
        if(lobbyReferenceXp.text!=value)User(lobbyReferenceXp,value);
    }
    void TickLobbyReferenceVisibility(bool hudMode)
    {bool active=LobbyReferenceActive&&!hudMode;if(lobbyReferenceWasActive!=active){lobbyReferenceWasActive=active;lastLayoutSize=Vector2.zero;}if(lobbyReferenceXp!=null)lobbyReferenceXp.gameObject.SetActive(active);TickFinalLobbyHeader(active);}
    void StyleLobbyReference(bool hudMode)
    {
        if(!LobbyReferenceActive||hudMode){var oldTitle=transform.Find("UI/Main/Center/ChapterTitle");var oldPlate=transform.Find("UI/Main/Center/ArtCraftChapterPlate")??oldTitle?.Find("Sports chapter plate");var oldDestination=oldPlate?.Find("Concept chapter destination");if(oldDestination!=null)oldDestination.gameObject.SetActive(false);return;}CaptureLobbyReferenceVisuals();float s=LobbyReferenceScale;
        StyleFinalLobbyHeader(s);
        // Move the native title first: the paper can be its child in older scenes.
        var title=transform.Find("UI/Main/Center/ChapterTitle");LRPixels(title,235,352,292,109);
        var plate=transform.Find("UI/Main/Center/ArtCraftChapterPlate")??title?.Find("Sports chapter plate");
        WorkshopSurface(plate.GetComponent<Image>(),"chapter-paper",s);LRPixels(plate,16,332,533,220);
        var chapter=FindFirstObjectByType<ChapterProgression>();
        var destination=plate.Find("Concept chapter destination").GetComponent<Image>();destination.gameObject.SetActive(true);
        if(chapter!=null&&chapter.chapter==1){PRSurface(destination,null);destination.sprite=Resources.Load<Sprite>("UI/LobbyWorkshopB/market");destination.color=Color.white;}
        else if(chapter!=null&&chapter.chapter==5)LRSurface(destination,"l-tower");
        LRPixels(destination.transform,46,353,161,170);destination.preserveAspect=true;
        DailyPixels(sportsChapterNumber.transform,0,0,280,42,s);PRType(sportsChapterNumber,32,s);
        DailyPixels(sportsChapterTitle.transform,0,49,292,59,s);PRType(sportsChapterTitle,36,s,true);
        sportsChapterTitle.textWrappingMode=TextWrappingModes.NoWrap;sportsChapterTitle.enableAutoSizing=true;
        sportsChapterTitle.fontSizeMax=36*s;sportsChapterTitle.fontSizeMin=24*s;
        sportsChapterTitle.margin=new Vector4(6*s,0,6*s,0);sportsChapterTitle.overflowMode=TextOverflowModes.Ellipsis;
        LRPixels(runMode,239,465,277,49);HeaderSurface(runMode.GetComponent<Image>(),HC(227,198,148),Color.clear,0,24*s);
        HarborSettingsStyle.Place(runModeLabel.transform,.025f,0,.975f,1);PRType(runModeLabel,31,s,true);
        StyleFinalLobbyMenu(s);
        // Seven native entries retain all previous actions; the mission and settings rows
        // cannot use the old five-entry screenshot surface.
        PRSurface(conceptDrawer.GetComponent<Image>(),null);
        KoreanConceptStyle.Skin(conceptDrawer.GetComponent<Image>(),"passport");
        conceptDrawer.GetComponent<Image>().type=Image.Type.Sliced;
        LRPixels(conceptDrawer,591,538,315,749);LRHide(conceptDrawer.Find("Concept menu paper"));
        var close=conceptDrawer.Find("Close drawer").GetComponent<Button>();PRButton(close,null);
        close.GetComponent<Image>().sprite=ARArt("a-close");close.GetComponent<Image>().color=Color.white;
        DailyPixels(close.transform,122,17,76,72,s);foreach(Transform child in close.transform)LRHide(child);
        for(int i=0;i<7;i++)
        {
            var b=conceptDrawer.Find("Entry "+i).GetComponent<Button>();PRButton(b,null);
            KoreanConceptStyle.Skin(b.GetComponent<Image>(),"paper-rounded");b.GetComponent<Image>().type=Image.Type.Sliced;
            bool compact=i==3||i==4;int row=i==6?4:i==5?3:i;
            DailyPixels(b.transform,compact?(i==3?28:162):28,compact?593:88+row*101,compact?126:264,compact?139:89,s);
            var text=b.GetComponentInChildren<TMP_Text>();DailyPixels(text.transform,compact?5:96,compact?67:12,compact?116:158,compact?40:65,s);PRType(text,compact?30:32,s,true);
            var menuArt=b.transform.Find("Concept menu icon");menuArt.gameObject.SetActive(true);
            DailyPixels(menuArt,compact?28:12,compact?8:10,compact?70:72,compact?58:69,s);
            var pending=b.transform.Find("Service unavailable");if(pending!=null)
            {
                DailyPixels(menuArt,28,6,70,53,s);
                DailyPixels(text.transform,5,61,116,39,s);
                DailyPixels(pending,5,102,116,29,s);
                PRType(pending.GetComponent<TMP_Text>(),22,s,true);
            }
        }
        var dock=transform.Find("UI/Main/Bottom/HarborDock");LRSurface(dock.GetComponent<Image>(),"l-dock");LRPixels(dock,7,10,902,364,true);foreach(Transform child in dock)LRHide(child);
        string[] buttons={"Upgrade_Button","Skin_Button","Story_Button"},keys={"dock-upgrade-clean","dock-skin-clean","dock-specs-clean"};float[] x={63,332,601},width={252,252,252},height={280.8f,282.6f,297};
        for(int i=0;i<buttons.Length;i++)
        {
            var item=transform.Find("UI/Main/Bottom/"+buttons[i]);var b=item.GetComponent<Button>();
            PRButton(b,null);LRPixels(item,x[i],37,width[i],height[i],true);
            var glyph=item.Find("Icon").GetComponent<Image>();PRSurface(glyph,null);glyph.sprite=Resources.Load<Sprite>("LobbyDockNov22/"+keys[i]);glyph.color=Color.white;glyph.preserveAspect=true;
            // The approved cutouts contain only the icon. Do not crop the artwork a second time.
            HarborSettingsStyle.Place(glyph.transform,0,1-(i==2?.635f:.62f),1,1);
            glyph.type=Image.Type.Simple;
            LRHide(item.Find("Concept dock caption"));
            var face=SportsDashboardStyle.Part(item,"Workshop dock action");face.gameObject.SetActive(true);face.raycastTarget=false;
            if(lobbyReferenceSaved.Add(face.gameObject))lobbyReferenceRestore.Add(()=>{if(face)face.gameObject.SetActive(false);});
            DailyPixels(face.transform,8,height[i]-102,width[i]-16,80,s);
            var label=item.Find("Label").GetComponent<TMP_Text>();DailyPixels(label.transform,15,height[i]-98,width[i]-30,68,s);
            label.enabled=true;User(label,i==0?"업그레이드":i==1?"스킨":"스펙");
            label.transform.SetAsLastSibling();PRType(label,42,s,true,true);WorkshopControls.Apply(b,label,face);
        }
        if(StatsAvailable)
        {
            var spec=transform.Find("UI/Main/Bottom/Story_Button");
            // Reuse the established clipboard, cream caption plate and native dock layout.
            // The horizontal D-page ticket belongs inside the stats page, not this lobby dock.
            var label=spec.Find("Label").GetComponent<TMP_Text>();User(label,"스펙");
        }
        var hint=transform.Find("UI/Main/Center/StartHint");LRPixels(hint,203,430,510,207,true);var prompt=hint.Find("Title")?.GetComponent<TMP_Text>();if(prompt!=null){prompt.fontSizeMax=60*s;prompt.fontSizeMin=42*s;}
        foreach(string n in new[]{"Left","Right","Finger"}){var t=hint.Find(n);if(t==null)continue;foreach(var text in t.GetComponentsInChildren<TMP_Text>(true))text.enabled=false;var image=t.GetComponent<Image>();if(image==null){image=t.gameObject.AddComponent<Image>();var added=image;lobbyReferenceRestore.Add(()=>{if(added!=null)added.enabled=false;});}LRSurface(image,n=="Left"?"l-left":n=="Right"?"l-right":"l-hand-clean");image.raycastTarget=false;image.preserveAspect=true;if(n=="Left")DailyPixels(t,5,43,59,55,s);else if(n=="Right")DailyPixels(t,447,43,59,55,s);else {var rect=(RectTransform)t;rect.sizeDelta=new Vector2(78,90)*s;}}
        // Keep the reference drawer reachable on short/landscape safe areas.
        // Scale its artwork, labels and native hit targets together.
        float pad=10*s,drawerScale=Mathf.Min(1,(chrome.rect.height-2*pad)/(749*s));
        conceptDrawer.anchorMin=conceptDrawer.anchorMax=conceptDrawer.pivot=new Vector2(1,1);
        conceptDrawer.sizeDelta=new Vector2(315,749)*s;
        conceptDrawer.localScale=new Vector3(drawerScale,drawerScale,1);
        float drawerTop=Mathf.Clamp(538*s,pad,Mathf.Max(pad,chrome.rect.height-749*s*drawerScale-pad));
        conceptDrawer.anchoredPosition=new Vector2(-(chrome.rect.width-916*s)*.5f-pad,-drawerTop);
        conceptDismiss.transform.SetAsLastSibling();conceptMenu.transform.SetAsLastSibling();conceptDrawer.SetAsLastSibling();
    }
    public void StyleLobbyReferenceAd(GameObject root,Image status,Button watch,TMP_Text caption,TMP_Text amount,bool ready,long remaining,bool error,int gems)
    {
        if(!LobbyReferenceActive||root==null||status==null||caption==null||amount==null)return;float s=LobbyReferenceScale;
        LRPixels(root.transform,566,332,336,170);WorkshopSurface(root.GetComponent<Image>(),"ad-paper",s);
        LRHide(root.transform.Find("HybridGem"));status.enabled=false;
        var face=SportsDashboardStyle.Part(root.transform,"Workshop ad action");face.gameObject.SetActive(true);face.raycastTarget=false;
        DailyPixels(face.transform,17,85,302,71,s);
        var art=SportsDashboardStyle.Part(root.transform,"Workshop ad clapper");PRSurface(art,null);
        art.sprite=Resources.Load<Sprite>("UI/LobbyWorkshopB/ad-clapper");art.color=Color.white;art.preserveAspect=true;art.raycastTarget=false;
        DailyPixels(art.transform,33,99,43,40,s);art.transform.SetAsLastSibling();
        bool cooldown=remaining>0;
        DailyPixels(caption.transform,78,88,230,58,s);PRType(caption,34,s,true,true);
        DailyPixels(amount.transform,17,12,302,65,s);PRType(amount,38,s,true);
        caption.textWrappingMode=TextWrappingModes.NoWrap;caption.maxVisibleLines=1;
        amount.textWrappingMode=TextWrappingModes.NoWrap;amount.maxVisibleLines=1;
        if(cooldown){long seconds=(remaining+999)/1000;User(caption,"다음 광고 보상");User(amount,$"{seconds/60:00}:{seconds%60:00}");}
        else User(amount,gems>0?"보석 +"+gems:"");
        WorkshopControls.Apply(watch,caption,face);
        amount.transform.SetAsLastSibling();caption.transform.SetAsLastSibling();
    }
}
