using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace IndianOceanAssets.ShooterSurvival
{
    // Deliberately excludes accounts, money, inventory, ads, consent, analytics
    // transport, device authorization and practice/test-session state.
    internal static class RunStateProfile
    {
        static readonly HashSet<string> Participants = new(StringComparer.Ordinal)
        {
            "PlayerScript", "WeaponScript", "ExtraHelpBuffScript", "NoryangjinHelperRouteFollower",
            "BossCombatant", "EnemyScript_space", "EnemyEventController", "EnemyEventActivationSpot", "NoryangjinTurnSpot",
            "StableGameplayCamera", "ChapterProgression", "CanvasScript",
            "NoryangjinRevampDirector", "NoryangjinBreakable", "NoryangjinMarketBranch",
            "NoryangjinRollerShutterVisual", "NoryangjinMerchant", "NoryangjinWetPatch", "NoryangjinWetSteering",
            "NoryangjinAuctionScatter", "NoryangjinAuctionActivity",
            "CosmeticHitSpin", "HighwayChapter2Revision", "HighwayRevisionMover", "HighwayChapter2Controller", "HighwayRoute", "HighwayVehicleEnemy", "HighwayEncounterRow",
            "HighwayHazard", "HighwayOncomingTraffic", "OncomingLaneTraffic", "LogTruckSpill",
            "HighwayUniquePickup", "WaterDeerCrossing", "RoadPotholeHazard",
            "RestStopHoldout", "RestStopCivilian", "RestStopRouteGimmick",
            "Chapter45Director", "Chapter45Choice", "Chapter45Encounter", "Chapter45Target",
            "Chapter45Hazard", "Chapter45Lift", "Chapter45Goal", "Chapter45RoleAction",
            "Chapter45Pressure", "Chapter45ResponseRewards", "Chapter45CinemaSeating",
            "WallScript", "BonusWallScript", "AuthoredBonusWall", "BonusWallChoicePair",
            "ReplayRunRecords", "HelperSupportRoles", "FatManCratePose", "CoinPickup",
            "NoryangjinRoadHeightFollower", "RuntimeBonusWall", "ObstacleStats", "RestStopEnemyBehavior", "HighwayEnemyAnimation", "RestStopConeContact"
        };
        static readonly HashSet<string> PlainStates = new(StringComparer.Ordinal)
        {
            "PlayerWeaponMode", "WeaponFireCooldown", "RunCombatGrowth", "HighwayProjectilePath"
        };
        static readonly HashSet<string> CanvasFields = new(StringComparer.Ordinal)
        {
            "activeRunSeconds", "runStartingCoins", "rewardRoundId", "progressRewardGranted", "progressRewardCoins", "previousScore"
        };
        static readonly HashSet<string> HeightFields = new(StringComparer.Ordinal)
        { "blendingPitch", "startPitch", "targetPitch", "pitchElapsed", "pitchDuration" };
        static readonly HashSet<string> Skip = new(StringComparer.Ordinal)
        {
            "pointerCapture", "startGestureTriggered", "startGestureArmed", "startGestureOrigin",
            "lastHealthTextValue", "lastHealthBarValue", "lastReportedCurrentHealth", "lastReportedMaxHealth",
            "lastReportedCurrentDamage", "dragging", "dragFinger", "dragOrigin", "interruptedWhileAway",
            "launchedProjectiles", "practiceEncounter", "notices", "Timeline",
            "mysteryCoinGrantInFlight", "bonusEffectInFlight", "choiceRewardInFlight",
            "activeVehicles", "authoredOrder", "shotTargets", "trafficSections", "trafficCells", "usedSections",
            "oppositeLanes", "largestFootprint", "longestHalfLength",
            "backgroundCasters", "joinedWalls", "wallChunks", "projectileCollider", "displayedNumber"
        };

        internal static bool IsParticipant(Type type)
        {
            if (type.Assembly != typeof(PlayerScript).Assembly || !typeof(MonoBehaviour).IsAssignableFrom(type)) return false;
            return Participants.Contains(type.Name) || typeof(NoryangjinRevampEvent).IsAssignableFrom(type) ||
                type.DeclaringType != null && IsParticipant(type.DeclaringType);
        }
        internal static Type ResolveParticipant(string fullName)
        {
            var type = typeof(PlayerScript).Assembly.GetType(fullName, false);
            return type != null && !type.IsAbstract && IsParticipant(type) ? type : null;
        }
        internal static IEnumerable<FieldInfo> Fields(Type type)
        {
            bool nested = type.DeclaringType != null && (IsParticipant(type.DeclaringType) || PlainStates.Contains(type.DeclaringType.Name));
            bool tuple = type.IsGenericType && type.FullName.StartsWith("System.ValueTuple`", StringComparison.Ordinal);
            if (!IsParticipant(type) && !PlainStates.Contains(type.Name) && !nested && !tuple) return null;
            return RunStateCodec.DeclaredFields(type).Where(field =>
                !Skip.Contains(field.Name) && !field.Name.StartsWith("<Editor", StringComparison.Ordinal) &&
                (!field.IsInitOnly || !field.FieldType.IsValueType && field.FieldType != typeof(string)) &&
                // Contact choice is scene/Prefab authoring; the consumed-contact latch remains run state.
                (type != typeof(NoryangjinBreakable) || (field.Name != nameof(NoryangjinBreakable.destructible) && field.Name != nameof(NoryangjinBreakable.contactDamage))) &&
                (type != typeof(CanvasScript) || CanvasFields.Contains(field.Name)) &&
                (type != typeof(NoryangjinRoadHeightFollower) || HeightFields.Contains(field.Name)));
        }

        internal static bool CaptureChildren(Component participant)
        {
            // Directors reference their actors explicitly. Do not snapshot the
            // whole decorative market or the UI canvas just because it is a parent.
            return participant is PlayerScript || participant is EnemyScript_space || participant is ExtraHelpBuffScript ||
                participant is NoryangjinBreakable || participant is Chapter45Target || participant is WallScript;
        }
    }
}
