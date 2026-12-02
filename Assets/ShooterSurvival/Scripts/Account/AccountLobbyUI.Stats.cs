using System;
using System.Globalization;
using IndianOceanAssets.ShooterSurvival;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Read-only presentation. Uses the equipped weapon and player's applied stats;
// never synchronizes purchases, changes mode, or writes progression/settings.
public sealed partial class AccountLobbyUI
{
    RectTransform statsPage;
    TMP_Text[] statsValues,statsDetailValues;
    TMP_Text statsContext;
    PlayerScript statsPlayer;
    float nextStatsRefresh;
    static Sprite StatsArt(string key) => Resources.Load<Sprite>("UI/StatsReferenceD/"+key);
    static bool StatsAvailable => KoreanConceptStyle.Active && StatsArt("d-major-0") != null;

    void ShowLobbyStatsOrMissions() { if(StatsAvailable) ShowStats(); else ShowMissions(); }
    void RefreshStatsDockLabel()
    {
        User(transform.Find("UI/Main/Bottom/Story_Button/Label")?.GetComponent<TMP_Text>(),
            StatsAvailable ? "스펙" : T("mission.title"));
    }
    Image StatsPart(string name,string key,float x,float y,float w,float h)
    {
        var image=PRPart(statsPage,"Stats "+name,null,x,y,w,h,1);
        image.sprite=StatsArt(key);image.type=Image.Type.Simple;image.color=Color.white;
        image.raycastTarget=false;image.transform.SetAsLastSibling();return image;
    }
    void StatsClippedPart(string name,string key,float y,float height,float sourceHeight,float sourceTop=0,
        float x=0,float width=941,float sourceWidth=941,float sourceLeft=0)
    {
        var clip=Rect(statsPage,"Stats "+name+" clip",0,0,1,1);
        DailyPixels(clip,x,y,width,height,1);clip.gameObject.AddComponent<RectMask2D>();
        var image=StatsPart(name,key,0,0,sourceWidth,sourceHeight);
        image.transform.SetParent(clip,false);DailyPixels(image.transform,-sourceLeft,-sourceTop,sourceWidth,sourceHeight,1);
    }
    TMP_Text StatsText(string name,string text,float x,float y,float w,float h,float size,
        TextAlignmentOptions align=TextAlignmentOptions.MidlineLeft)
    {
        var label=Label(statsPage,name,text,size,0,0,1,1,align);
        DailyPixels(label.transform,x,y,w,h,1);
        label.font=Resources.Load<TMP_FontAsset>("UI/KoreanTypography20261108/Ssurround SDF")??font;
        PRType(label,size,1,false);
        label.fontSizeMin=size*.72f;label.enableAutoSizing=true;
        label.textWrappingMode=TextWrappingModes.NoWrap;label.alignment=align;
        label.raycastTarget=false;return label;
    }
    Button StatsButton(string name,string art,string text,float x,float y,float w,float h,Action action)
    {
        var b=Button(statsPage,name,text,0,0,1,1,()=>action());PRButton(b,null);
        b.GetComponent<Image>().sprite=StatsArt(art);b.GetComponent<Image>().color=Color.white;
        DailyPixels(b.transform,x,y,w,h,1);
        var label=b.GetComponentInChildren<TMP_Text>();DailyPixels(label.transform,w*.46f,18,w*.48f,h-33,1);
        PRType(label,50,1,true);return b;
    }
    static readonly string[] DetailNames={"보스 피해 보너스","코인 획득량 보너스","초당 체력 회복",
        "연사 모드 공속 보너스","장거리 모드 사거리 보너스","적 최대 체력 비례 피해","동료 체력","동료 공격력",
        "전환 대기시간","전환 강화 시간","전환 추가 공격력",
        "순수 공격력","공격력% 증가","최종 공격력","순수 체력","체력% 증가","최종 체력"};
    static readonly string[] DetailIcons={"UI/ArtCraft20261015/Attack","UI/Account20261018/CoinShopIcon",
        "UI/ArtCraft20261015/Heart","UI/HudReferenceV7/h-rapid","UI/HudReferenceV7/h-ranged",
        "UI/ArtCraft20261015/Attack","UI/ArtCraft20261015/Heart","UI/ArtCraft20261015/Attack",
        ModeUpgradeCards.SwitchCooldownIcon,ModeUpgradeCards.SwitchDurationIcon,ModeUpgradeCards.SwitchPowerIcon,
        "UI/ArtCraft20261015/Attack","UI/ArtCraft20261015/Attack","UI/ArtCraft20261015/Attack",
        "UI/ArtCraft20261015/Heart","UI/ArtCraft20261015/Heart","UI/ArtCraft20261015/Heart"};

    RectTransform CreateStatsScroll()
    {
        const float top=432,height=1214;
        float contentHeight=1493+131*DetailNames.Length;
        var viewport=Rect(statsPage,"Stats scroll viewport",0,0,1,1);
        DailyPixels(viewport,0,top,941,height);
        viewport.gameObject.AddComponent<RectMask2D>();
        var input=viewport.gameObject.AddComponent<Image>();input.color=Color.clear;input.raycastTarget=true;
        var content=Rect(viewport,"Stats scrolling tickets",0,0,1,1);
        DailyPixels(content,0,0,941,contentHeight);
        var scroll=viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.vertical=true;
        scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=74;
        return content;
    }

    void AddStatsDetails()
    {
        StatsPart("Detail heading backing","d-header",221,1047,500,125);
        StatsText("Detail heading","세부 스펙",264,1078,413,58,57,TextAlignmentOptions.Center);
        statsDetailValues=new TMP_Text[DetailNames.Length];
        for(int i=0;i<DetailNames.Length;i++)
        {
            float y=1177+131*i;
            var paper=StatsPart("Detail ticket "+i,null,94,y,763,113);
            paper.sprite=Resources.Load<Sprite>("UI/ProfileMission20261117/paper-row");
            if(paper.sprite==null){paper.sprite=HarborSettingsStyle.Rounded;paper.type=Image.Type.Sliced;paper.color=new Color32(255,234,190,255);}
            var icon=StatsPart("Detail illustration "+i,null,119,y+21,68,68);
            icon.sprite=Resources.Load<Sprite>(DetailIcons[i]);
            if(icon.sprite==null)icon.sprite=Resources.Load<Sprite>("UI/ArtCraft20261015/RewardAccent");
            icon.preserveAspect=true;
            var divider=StatsPart("Detail divider "+i,null,560,y+22,2,68);
            divider.color=new Color32(126,85,41,130);
            string shortId = i switch
            {
                8 => UpgradeTables.SwitchCooldownText + ".short",
                9 => UpgradeTables.SwitchDurationText + ".short",
                10 => UpgradeTables.SwitchPowerText + ".short",
                _ => null
            };
            var label = StatsText("Detail label "+i,shortId == null ? DetailNames[i] : "",209,y+12,340,87,44);
            if (shortId != null) MaterText.SetId(label, shortId, DetailNames[i]);
            statsDetailValues[i]=StatsText("Detail value "+i,"—",576,y+12,256,87,49,TextAlignmentOptions.MidlineRight);
        }
        StatsText("Detail rule","동료 소환 시점의 현재 체력·공격력 기준",112,1331+131*DetailNames.Length,716,68,29,TextAlignmentOptions.Center).color=new Color32(255,240,204,255);
    }

    public void ShowStats()
    {
        if(!StatsAvailable || TimeManager.isGameRunning || EndlessRun.Active || LoadingOverlay.IsLoading) return;
        if(requiredName){ShowNickname();return;}
        Open("stats","나의 스펙");modal.Find("Frame").gameObject.SetActive(false);
        // Match the cosmetics page's full-screen backing and contained portrait proportions.
        modal.Find("Shade").GetComponent<Image>().color=new Color(.015f,.12f,.14f,1);
        statsPage=ServiceInfoPage(modal,"Stats D page",941,1764);
        // The old background/leather contain baked cards and navigation. Reuse only
        // their clean workshop/footer regions, with the approved plain fabric inside.
        StatsClippedPart("Workshop","d-background",0,360,1672);
        // The reference backdrop itself contains the old hamburger. Reuse its adjacent wall strip.
        var wall = new GameObject("Workshop wall behind close",typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage)).GetComponent<RawImage>();
        wall.transform.SetParent(statsPage,false);wall.texture=StatsArt("d-background").texture;wall.raycastTarget=false;
        DailyPixels(wall.transform,833,128,101,89);
        wall.uvRect=new Rect(934f/941,1f-217f/1672,6f/941,89f/1672);
        var bench = new GameObject("Workshop shelf behind old menu",typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage)).GetComponent<RawImage>();
        bench.transform.SetParent(statsPage,false);bench.texture=wall.texture;bench.raycastTarget=false;
        DailyPixels(bench.transform,728,197,213,163);
        bench.uvRect=new Rect(711f/941,1f-360f/1672,17f/941,163f/1672);
        StatsClippedPart("Footer","d-background",1700,64,1672,1608);
        var fabric=StatsPart("Leather",null,70,360,825,1340);
        fabric.sprite=Resources.Load<Sprite>("UI/LobbyReferenceV7/l-fabric");
        fabric.color=new Color(.72f,.60f,.65f,1);
        StatsPart("Top binding","d-board-top",0,360,941,110);
        StatsPart("Left binding","d-board-left",0,470,94,1230);
        StatsPart("Right binding","d-board-right",856,360,85,1340);
        StatsClippedPart("Bottom binding","d-board-bottom",1640,60,72);
        StatsPart("Shark workshop illustration","d-hero",0,170,730,300);
        StatsPart("Hanging sign","d-header",145,0,658,171);
        StatsText("Stats title","나의 스펙",301,44,350,103,83);
        var page=statsPage;
        statsPage=CreateStatsScroll();
        string[] names={"공격력","체력","공격속도","치명타 확률","치명타 피해"};
        float[] ys={38,288,538,808,940},heights={190,184,189,112,101};
        statsValues=new TMP_Text[names.Length];
        for(int i=0;i<names.Length;i++)
        {
            bool major=i<3;StatsPart("Ticket "+i,(major?"d-major-":"d-minor-")+(major?i:i-3),94,ys[i],763,heights[i]);
            if(major)
            {
                // These original ticket crops include the next row's clip at their
                // lower edge. Cover it with the same ticket's clean edge segment.
                StatsClippedPart("Ticket edge "+i,"d-major-"+i,ys[i]+heights[i]-22,22,heights[i],heights[i]-22,
                    x:452,width:50,sourceWidth:763,sourceLeft:500);
                StatsPart("Brass clip "+i,"d-clip",438,ys[i]-32,63,58);
            }
            StatsText("Stat label "+i,names[i],major?348:305,ys[i]+(major?52:17),major?221:310,major?85:70,major?65:44);
            statsValues[i]=StatsText("Stat value "+i,"—",major?580:624,ys[i]+(major?45:16),major?244:197,major?101:72,major?80:49,TextAlignmentOptions.MidlineRight);
        }
        AddStatsDetails();
        statsPage=page;
        statsContext=StatsText("Stats context","현재 장착 기준 · 배속 제외",70,1710,800,43,25,TextAlignmentOptions.Center);
        statsContext.color=new Color32(255,240,204,255);
        var close=StatsButton("Close stats","d-close","",836,41,89,89,Close);
        close.GetComponentInChildren<TMP_Text>().enabled=false;
        nextStatsRefresh=0;TickStats();
    }
    void TickStats()
    {
        if(screen!="stats"||modal==null||statsPage==null)return;
        if(!KoreanConceptStyle.Active||TimeManager.isGameRunning||EndlessRun.Active){Close();return;}
        FitServiceInfoPage(statsPage);
        if(Time.unscaledTime<nextStatsRefresh)return;nextStatsRefresh=Time.unscaledTime+.25f;
        if(statsPlayer==null)statsPlayer=FindFirstObjectByType<PlayerScript>();
        var manager=statsPlayer!=null?statsPlayer.GetComponent<WeaponManager>():null;
        var weapon=manager!=null&&manager.currentWeapon!=null?manager.currentWeapon.GetComponentInChildren<WeaponScript>():null;
        bool ready=statsPlayer!=null&&weapon!=null&&weapon.GetComponentInParent<PlayerScript>()==statsPlayer;
        User(statsValues[0],ready?StatsAttackNumber(weapon.ResolvedPlayerAttack(false)):"—");
        User(statsValues[1],statsPlayer!=null?StatsAttackNumber(statsPlayer.MaxHealth):"—");
        User(statsValues[2],ready?StatsNumber(weapon.EffectiveFireRate)+"회/초":"—");
        User(statsValues[3],StatsNumber(CriticalStrike.ChancePercent(UpgradeStatManager.S))+"%");
        User(statsValues[4],"+"+StatsNumber(CriticalStrike.BonusDamagePercent(UpgradeStatManager.S))+"%");
        var stats=UpgradeStatManager.S;
        float pureHealth=statsPlayer!=null?statsPlayer.PureMaxHealth:0f;
        for(int i=0;i<statsDetailValues.Length;i++)
        {
            string value=i switch
            {
                11 => ready ? StatsAttackNumber(weapon.PureAttack) : "—",
                12 => ready ? SignedStatsNumber(weapon.PermanentAttackPercent)+"%" : "—",
                13 => ready ? StatsAttackNumber(weapon.ResolvedPlayerAttack(false)) : "—",
                14 => pureHealth>0 ? StatsAttackNumber(pureHealth) : "—",
                15 => pureHealth>0 ? SignedStatsNumber(((statsPlayer.MaxHealth-pureHealth)/pureHealth)*100f)+"%" : "—",
                16 => pureHealth>0 ? StatsAttackNumber(statsPlayer.MaxHealth) : "—",
                _ => StatsDetail(i,stats,statsPlayer!=null?statsPlayer.MaxHealth:0)
            };
            User(statsDetailValues[i],value);
        }
        User(statsContext,ready?"현재 장착 기준 · 배속 제외":"능력치 불러오는 중");
    }
    internal static string StatsDetail(int index,UpgradeStatManager manager,float playerMaxHealth)
    {
        if(manager==null)return "—";
        float Percent(UpgradeStatManager.UpgradeType type)=>manager.GetPercentStat(type);
        string Bonus(float percent)=>SignedStatsNumber(percent)+"%";
        switch(index)
        {
            case 0:
                var t=UpgradeStatManager.UpgradeType.BOSS_DAMAGE;
                float p=Percent(t),flat=manager.GetFlatStat(t);
                return flat==0?Bonus(p):p==0?SignedStatsNumber(flat):Bonus(p)+" / "+SignedStatsNumber(flat);
            case 1:return Bonus(Percent(UpgradeStatManager.UpgradeType.COIN_BONUS));
            case 2:return playerMaxHealth>0?SignedStatsNumber(Mathf.Max(0,manager.GetAppliedValue(UpgradeStatManager.UpgradeType.HP_REGEN,playerMaxHealth)))+" /초":"—";
            case 3:return Bonus(Mathf.Clamp(Percent(UpgradeStatManager.UpgradeType.RAPID_FIRE_RATE),0,UpgradeTables.WeaponModeUpgradeBonusCap));
            case 4:return Bonus(Mathf.Clamp(Percent(UpgradeStatManager.UpgradeType.LONG_RANGE),0,UpgradeTables.WeaponModeUpgradeBonusCap));
            case 5:return Bonus(Mathf.Clamp(Percent(UpgradeStatManager.UpgradeType.MAX_HEALTH_DAMAGE),0,UpgradeTables.MaxShatterPercent));
            case 6:return StatsHelper(manager,UpgradeStatManager.UpgradeType.TUNGTUNGTUNG);
            case 7:return StatsHelper(manager,UpgradeStatManager.UpgradeType.BOOMBAR);
            case 8:return MaterText.Format("{0}초",StatsNumber(PlayerWeaponMode.CooldownSeconds(PlayerWeaponMode.CooldownReduction(manager))));
            case 9:return MaterText.Format("{0}초",StatsNumber(PlayerWeaponMode.BoostDuration(manager)));
            case 10:return Bonus(PlayerWeaponMode.BoostPower(manager));
            default:return "—";
        }
    }
    static string StatsHelper(UpgradeStatManager manager,UpgradeStatManager.UpgradeType type)
    {
        float amount=manager.GetStat(type);
        if(NoryangjinUpgradeExtraHelpSpawner.ResolvePermanentCount(amount)==0)return "미해금";
        return manager.GetValueType(type)==ValueType.Percent ? StatsNumber(amount)+"%" : SignedStatsNumber(amount);
    }
    static string SignedStatsNumber(float value)
    {
        string magnitude=StatsNumber(Mathf.Abs(value));
        return magnitude=="—"?magnitude:(value<0?"−":"+")+magnitude;
    }
    internal static string StatsAttackNumber(float value)
        => StatsNumber((float)System.Math.Round(value,System.MidpointRounding.AwayFromZero));
    internal static string StatsNumber(float value)
    {
        if(float.IsNaN(value)||float.IsInfinity(value)||value<0)return "—";
        return value.ToString("#,0.##",CultureInfo.InvariantCulture);
    }
}
