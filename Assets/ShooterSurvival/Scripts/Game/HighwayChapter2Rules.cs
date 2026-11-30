using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public enum HighwayVehicleKind { Sedan, Taxi, OneTon, Box, Tanker, Bus, Police, Tow, Accident }
public enum HighwayVehicleRoute { Common, Jam, Open }
public enum HighwayUniqueBonus { ChainMissile, GoldenShield, Shatter, CoinMagnet, LargerMissile, Lifesteal }
public enum HighwayPrimaryHazard { None, Accident, Swarm, Log, Deer, Hole, Work }

// Required workbook values: no hidden runtime balance fallback for chapter2.
public static class HighwayChapter2Data
{
    private static readonly Dictionary<string, string> Names = new(StringComparer.Ordinal);
    public static float Value(string key)
    {
        if (!Names.TryGetValue(key, out string name)) Names.Add(key, name = "hwy2_" + key);
        if (!EnvironmentVariableTables.TryGetFloat(name, out float value) || float.IsNaN(value) || float.IsInfinity(value))
            throw new InvalidDataException("MasterBalance.xlsx 환경 변수 missing/invalid: " + name);
        return value;
    }
    public static int Count(string key) => Mathf.RoundToInt(Value(key));
    public static float Lane(float index) => (index - 1) * Value("laneWidth");
    public static float HealthMultiplier(HighwayVehicleKind kind) => Value("hp" + kind);
}

public static class HighwayChapter2Rules
{
    public const float RollingLogPitchWobble = 4f;
    public const float RollingLogDamageFraction = .40f;
    public const float LogSizeBoost = 1.2f, LogSpeedBoost = 1.2f, RushPlayerBoost = 1.15f;
    public const float TankerEscortHealthBoost = 2f;
    public static bool IsTankerEscortSlot(float tankerStation,float tankerLane,float slotStation,float slotLane)
        => Mathf.Abs(tankerStation-slotStation)<.5f && Mathf.Abs(Mathf.Abs(tankerLane-slotLane)-1f)<.01f;
    public const float LeftmostApproachBoost = 1.2f;
    public static bool IsLeftmostApproaching(float laneIndex, float authoredSpeed)
        => authoredSpeed > 0f && Mathf.Abs(laneIndex) < .001f; // Lane indices 0/1/2 are left/centre/right of the player.
    public static float ApproachSpeed(float laneIndex, float authoredSpeed)
        => IsLeftmostApproaching(laneIndex,authoredSpeed) ? authoredSpeed * LeftmostApproachBoost : authoredSpeed;
    public static bool HasFuelExplosion(HighwayVehicleKind kind) => kind == HighwayVehicleKind.Tanker;
    // Pose of the single rolling log. The model pivot sits on the log's bottom edge, so the
    // log is placed by its cylinder centre and rolled about that axis toward the player
    // (travelling -forward) at the rolling-without-slipping rate. Only a small pitch is
    // allowed and the rest height includes the end drop it causes, so no part of the log
    // goes below the asphalt (roadCentre is the route centre, .12 under the surface).
    public static void RollingLogPose(Vector3 roadCentre, Vector3 forward, float lane, float t, float bounce, float speed,
        float radius, float halfLength, Vector3 pivotToCentre, out Vector3 pivot, out Quaternion rotation, out Vector3 centre)
    {
        var axis = Vector3.Cross(Vector3.up, forward);
        float pitch = Mathf.Sin(t * 2.7f) * RollingLogPitchWobble;
        float roll = -speed / Mathf.Max(.1f, radius) * Mathf.Rad2Deg * t;
        rotation = Quaternion.LookRotation(axis) * Quaternion.Euler(pitch, Mathf.Sin(t * 1.3f) * 12, roll);
        float rest = .12f + radius + halfLength * Mathf.Sin(Mathf.Abs(pitch) * Mathf.Deg2Rad) + .03f;
        centre = roadCentre + axis * lane + Vector3.up * (rest + Mathf.Max(0, bounce));
        pivot = centre - rotation * pivotToCentre;
    }

    public static bool IsRushSegment(bool running,int roadChoice,float distance,float start,float end)
        =>running&&roadChoice==1&&distance>=start&&distance<end;
    public static bool ShowForkPaint(bool branch, float lateralOnMain, float branchOffset, float roadEdge, bool outerEdge)
    {
        if (branch) return lateralOnMain > roadEdge + .25f;
        return !outerEdge || branchOffset <= .05f || branchOffset >= roadEdge * 2 + .5f;
    }

    public static float ContactDamage(float remainingHealth, float maximumHealth, bool fastRoad, float fastFraction)
        => Mathf.Max(0, fastRoad ? maximumHealth * fastFraction : remainingHealth);

    public static float FollowingDistance(float desiredDistance, float currentDistance, float leaderDistance,
        float ownHalfLength, float leaderHalfLength, float gap)
        => Mathf.Min(currentDistance, Mathf.Max(desiredDistance, leaderDistance + ownHalfLength + leaderHalfLength + gap));

    public static bool Overlaps(float distanceA, float laneA, float halfLengthA, float halfWidthA,
        float distanceB, float laneB, float halfLengthB, float halfWidthB, float padding, float sidePadding = 0)
        => Mathf.Abs(distanceA - distanceB) < halfLengthA + halfLengthB + padding
        && Mathf.Abs(laneA - laneB) < halfWidthA + halfWidthB + sidePadding;

    public static bool LeavesPassage(float candidateLane, float candidateHalfWidth,
        IReadOnlyList<Vector2> occupied, float laneWidth, float playerRadius)
    {
        for (int i = -1; i <= 1; i++)
        {
            float lane = i * laneWidth;
            bool blocked = Mathf.Abs(lane - candidateLane) < candidateHalfWidth + playerRadius;
            for (int j = 0; !blocked && j < occupied.Count; j++)
                blocked = Mathf.Abs(lane - occupied[j].x) < occupied[j].y + playerRadius;
            if (!blocked) return true;
        }
        return false;
    }

    public static int BonusOutcome(float roll, float large, float normal, float coins, float miss)
    {
        float total = large + normal + coins + miss;
        if (total <= 0) throw new ArgumentOutOfRangeException(nameof(large));
        float value = Mathf.Clamp01(roll) * total;
        if (value < large) return 0;
        if (value < large + normal) return 1;
        return value < large + normal + coins ? 2 : 3;
    }

    public static bool ConflictsWithWindow(float station, float from, float to, float separation)
        => station >= from - separation && station <= to + separation;
}
