using System;
using System.Collections.Generic;
using IndianOceanAssets.ShooterSurvival;
using UnityEngine;

public sealed class HighwayOncomingTraffic : MonoBehaviour
{
    [Serializable] public sealed class Beat
    {
        public float distance;
        public string title;
        public int[] lanes = { 0 };
        public float[] delays = { 0 };
    }
    public HighwayRoute route;
    public ChapterPatternHUD hud;
    public Transform[] cars;
    public LineRenderer[] warnings;
    public Beat[] beats;
    public float WarningSeconds { get; private set; } = 2.2f;
    public int Launched { get; private set; }
    public int Contacts { get; private set; }
    private PlayerScript player;
    private int beatIndex;
    private float clock = -1, speed = 16;
    private float launchDistance;
    private bool[] launched, hit;
    private float[] positions;
    private Vector3 previousPlayer;
    private HashSet<ExtraHelpBuffScript>[] helperHits = Array.Empty<HashSet<ExtraHelpBuffScript>>();
    private readonly Dictionary<ExtraHelpBuffScript,Vector3> previousHelpers = new();

    public void BeginRun()
    {
        player = FindFirstObjectByType<PlayerScript>();
        beatIndex = 0; clock = -1; Launched = Contacts = 0;
        WarningSeconds = HighwayRoute.Setting("highwayOncomingWarning", 2.2f, 1.5f, 5);
        speed = HighwayRoute.Setting("highwayOncomingSpeed", 16, 8, 24);
        helperHits = new HashSet<ExtraHelpBuffScript>[cars.Length];
        for(int i=0;i<helperHits.Length;i++)helperHits[i]=new HashSet<ExtraHelpBuffScript>();previousHelpers.Clear();
        launched = new bool[cars.Length]; hit = new bool[cars.Length]; positions = new float[cars.Length];
        Hide();
    }
    private void OnDisable() => Hide();
    private void Hide()
    {
        if (cars != null) foreach (var car in cars) if (car != null) car.gameObject.SetActive(false);
        if (warnings != null) foreach (var warning in warnings) if (warning != null) warning.gameObject.SetActive(false);
        hud?.Clear(this);
    }
    private void Update()
    {
        if (!TimeManager.isGameRunning || TimeManager.timeFactor <= 0 || player == null || player.currentHealth <= 0 || beatIndex >= beats.Length) return;
        // Older checkpoints predate helper latches. Their player arrays restore normally;
        // initialize only the newly introduced state before using the saved active beat.
        if(helperHits==null||helperHits.Length!=cars.Length)helperHits=new HashSet<ExtraHelpBuffScript>[cars.Length];
        for(int i=0;i<helperHits.Length;i++)helperHits[i]??=new HashSet<ExtraHelpBuffScript>();
        var beat = beats[beatIndex];
        if (clock < 0)
        {
            if (route.Distance < beat.distance) return;
            GameAudioService.Play(GameSound.Warning);
            clock = 0; launchDistance = route.Distance + 68; previousPlayer = player.transform.position;
            foreach(var hits in helperHits)hits.Clear();previousHelpers.Clear();
            Array.Clear(launched, 0, launched.Length); Array.Clear(hit, 0, hit.Length);
            for (int i = 0; i < beat.lanes.Length; i++) DrawWarning(i, beat.lanes[i]);
        }
        float delta = Time.deltaTime * TimeManager.timeFactor;
        var helpers=ExtraHelpBuffScript.ActiveHelpers;
        clock += delta;
        bool finished = true;
        for (int i = 0; i < beat.lanes.Length; i++)
        {
            float launchAt = WarningSeconds + beat.delays[i];
            if (!launched[i] && clock >= launchAt)
            {
                launched[i] = true; positions[i] = launchDistance; Launched++;
                Place(cars[i], positions[i], beat.lanes[i]); cars[i].gameObject.SetActive(true);
            }
            if (warnings[i] != null)
            {
                bool visible=!hit[i]&&(!launched[i]||cars[i].gameObject.activeSelf);
                if(warnings[i].gameObject.activeSelf!=visible)warnings[i].gameObject.SetActive(visible);
                var pulse=new Color(1,1,1,.75f+.2f*Mathf.Sin(clock*6));
                warnings[i].startColor=warnings[i].endColor=pulse;
            }
            if (!launched[i]) { finished = false; continue; }
            if (!cars[i].gameObject.activeSelf) continue;
            var previous = cars[i].position;
            positions[i] -= speed * delta;
            Place(cars[i], positions[i], beat.lanes[i]);
            for(int h=0;h<helpers.Count;h++)
            {
                var helper=helpers[h];
                if(!HelperHazardContact.Eligible(helper,player)||helperHits[i].Contains(helper))continue;
                Vector3 previousHelper=previousHelpers.TryGetValue(helper,out var old)?old:helper.transform.position;
                if(SweptContactSameDeck(previous-previousHelper,cars[i].position-helper.transform.position,1.65f) && helper.SpendContactHealth(helper.currentHealth))helperHits[i].Add(helper);
            }
            if (!hit[i] && SweptContact(previous - previousPlayer, cars[i].position - player.transform.position, 1.65f))
            {
                hit[i] = true; Contacts++;
                player.DieFromHazard(false,PlayerDamageCause.Traffic);
            }
            if (positions[i] < route.Distance - 22 || positions[i] <= 0) cars[i].gameObject.SetActive(false);
            else finished = false;
        }
        for(int h=0;h<helpers.Count;h++)
        {
            var helper=helpers[h];
            if(HelperHazardContact.Eligible(helper,player))previousHelpers[helper]=helper.transform.position;
        }
        previousPlayer = player.transform.position;
        hud?.Show(this, route.OnBypass?"안전 우회로":beat.title, route.OnBypass?"초록 경로를 따라가세요 · 본선 차량 주의":clock < WarningSeconds ? "줄무늬 차로에 차량 접근 중" : "줄무늬가 없는 차로로 피하세요", 2);
        if (finished) { Hide(); beatIndex++; clock = -1; }
    }
    private void Place(Transform car, float distance, int lane)
    {
        route.Sample(distance, false, out var point, out var forward);
        car.SetPositionAndRotation(point + Vector3.Cross(Vector3.up, forward) * Lane(lane) + Vector3.up * .05f, Quaternion.LookRotation(-forward));
    }
    private void DrawWarning(int index, int lane)
    {
        var line = warnings[index]; line.gameObject.SetActive(true); line.positionCount = 17;
        for (int i = 0; i < 17; i++)
        {
            route.Sample(route.Distance + 8 + i * 4, false, out var p, out var f);
            line.SetPosition(i, p + Vector3.Cross(Vector3.up, f) * Lane(lane) + Vector3.up * .065f);
        }
    }
    public static float Lane(int lane) => (Mathf.Clamp(lane, 0, 2) - 1) * 3.3f;
    public static bool SweptContactSameDeck(Vector3 from,Vector3 to,float radius)
    {
        float y0=from.y,y1=to.y;from.y=to.y=0;var delta=to-from;
        float t=Mathf.Clamp01(-Vector3.Dot(from,delta)/Mathf.Max(.00001f,delta.sqrMagnitude));
        return Mathf.Abs(Mathf.Lerp(y0,y1,t))<=2f && SweptContact(from,to,radius);
    }
    public static bool SweptContact(Vector3 from, Vector3 to, float radius)
    {
        from.y = to.y = 0;
        var delta = to - from;
        float t = Mathf.Clamp01(-Vector3.Dot(from, delta) / Mathf.Max(.00001f, delta.sqrMagnitude));
        return (from + delta * t).sqrMagnitude <= radius * radius;
    }
}
