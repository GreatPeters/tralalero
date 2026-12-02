using System;
using System.Collections.Generic;


// Chapter-local display arbitration. Gameplay effects happen before these notices;
// delaying a notice must never delay danger, rewards, movement or damage.
public sealed class Chapter45NoticeQueue
{
    public enum Kind { Information, Reward, Warning }
    public readonly struct Notice
    {
        public readonly string Title, Detail;
        public readonly float Seconds;
        public readonly Kind Type;
        public Notice(string title, string detail, float seconds, Kind type)
        { Title = title; Detail = detail; Seconds = Math.Max(0, seconds); Type = type; }
    }
    private readonly List<Notice> rewards = new();
    private readonly List<(Notice notice, float until)> warnings = new();
    private Notice current, heldHazard;
    private bool hazardActive;
    public void HoldHazard(string message,float now)
    {
        Advance(now); PreserveReward();
        if (visible && current.Type==Kind.Reward) visible=false;
        heldHazard=new Notice("",message,0,Kind.Warning); hazardActive=true;
    }
    public void ReleaseHazard() => hazardActive=false;
    private float until;
    private bool visible, suspended;
    private Notice response;
    private float responseUntil;
    private float warningSwitchAt;
    private int warningIndex;

    public void Information(string title, string detail, float seconds, float now)
    {
        Advance(now);
        if (suspended || visible && current.Type != Kind.Information) return;
        Show(new Notice(title, detail, seconds, Kind.Information), now);
    }
    public void Reward(string title, string detail, float seconds, float now)
    {
        Advance(now);
        var reward = new Notice(title, detail, seconds, Kind.Reward);
        if (hazardActive || suspended || visible && current.Type != Kind.Information) rewards.Add(reward);
        else Show(reward, now);
    }
    public void Warning(string title, string detail, float seconds, float now)
    {
        Advance(now);
        if (suspended) return;
        PreserveReward();
        float previousWarningUntil = visible && current.Type == Kind.Warning ? until : now;
        if (!visible || current.Type != Kind.Warning) warnings.Clear();
        // Retain each concurrent danger until its own wind-up ends. A
        // nearby order call must not erase an already announced plate throw.
        warnings.RemoveAll(w => w.notice.Title == title && w.notice.Detail == detail);
        warnings.Add((new Notice(title, detail, seconds, Kind.Warning), now + Math.Max(0, seconds)));
        Show(new Notice(title, detail, seconds, Kind.Warning), now);
        until = Math.Max(until, previousWarningUntil);
        warningIndex = warnings.Count - 1; warningSwitchAt = now + .65f;
        RefreshWarningDetails(now);
    }
    // Short-lived combat feedback is eligible only during the buff itself, while
    // a critical warning has priority and the normal reward queue is retained.
    public void Response(string title, string detail, float seconds, float now)
    {
        if (suspended) return;
        response = new Notice(title, detail, seconds, Kind.Reward);
        responseUntil = now + Math.Max(0, seconds);
    }
    public bool TryRead(float now, out Notice notice)
    {
        Advance(now); notice = current;
        if (suspended) return false;
        if (hazardActive) { notice=heldHazard; return true; }
        if (now < responseUntil)
        {
            notice = visible ? current : response;
            return true;
        }
        return visible;
    }
    // Presentation metadata reads the same single arbitration result. It never
    // changes a timer, queue priority or reward. Only one message is returned.
    public bool TryReadPresentation(float now, out Notice notice, out bool responseOnly, out bool includesResponse)
    {
        bool shown = TryRead(now, out notice);
        includesResponse = shown && !hazardActive && !visible && now < responseUntil;
        responseOnly = includesResponse && !visible;
        return shown;
    }
    public void Suspend()
    {
        if (suspended) return;
        PreserveReward(); warnings.Clear(); responseUntil = 0; visible = false; suspended = true;
    }
    public void Resume(float now)
    {
        if (!suspended) return;
        suspended = false; Advance(now);
    }
    public void Clear()
    { hazardActive=false; rewards.Clear(); warnings.Clear(); current = response = default; until = responseUntil = 0; visible = suspended = false; }
    private void PreserveReward()
    {
        // A preempted message gets its complete reading duration on redisplay.
        if (visible && current.Type == Kind.Reward) rewards.Insert(0, current);
    }
    private void Show(Notice notice, float now)
    { current = notice; until = now + notice.Seconds; visible = true; }
    private void RefreshWarningDetails(float now)
    {
        warnings.RemoveAll(w => now >= w.until);
        if (!visible || current.Type != Kind.Warning || warnings.Count == 0) return;
        // One danger at a time; rotate only still-live warnings. Expiry remains
        // the original attack deadline, never the delayed presentation time.
        if (now >= warningSwitchAt) { warningIndex++; warningSwitchAt = now + .65f; }
        warningIndex = Math.Max(0, warningIndex) % warnings.Count;
        var selected = warnings[warningIndex];
        current = new Notice(selected.notice.Title, selected.notice.Detail,
            Math.Max(0, selected.until - now), Kind.Warning);
    }
    private void Advance(float now)
    {
        if (suspended) return;
        if (visible && now >= until) { visible = false; warnings.Clear(); }
        RefreshWarningDetails(now);
        if (!hazardActive && !visible && rewards.Count > 0)
        {
            var next = rewards[0]; rewards.RemoveAt(0); Show(next, now);
        }
    }
}
