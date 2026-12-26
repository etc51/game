using System;
using System.Collections.Generic;

namespace SovereignVector.Orbital
{
    // Только публичные поля и стандартные типы: состояние пригодно для JsonUtility,
    // System.Text.Json (IncludeFields) и других полевых сериализаторов без Unity-зависимости.
    [Serializable]
    public sealed class OrbitalState
    {
        public const int CurrentSaveVersion = 1;
        public const int TotalMonths = 24;

        public int SaveVersion = CurrentSaveVersion;
        public string SchemaVersion = "1.0.0";
        public string RulesetVersion = OrbitalRules.RulesetVersion;
        public string RulesetHash = string.Empty;
        public string PlayerIso3 = string.Empty;
        public string OpponentId = "AI";
        public int Seed;
        public int Month = 1;
        public int Act = 1;
        public string Phase = "planning";
        public int Revision;
        public int Tension = 25;
        public int CriticalEscalationStreak;
        public bool IsFinished;
        public bool IsVictory;
        public string EndingReason = string.Empty;
        public int NextAssetSequence;
        public int NextCommandSequence;
        public int NextPacketSequence;
        public List<OrbitalLayerState> Layers = new List<OrbitalLayerState>();
        public List<OrbitalAssetState> Assets = new List<OrbitalAssetState>();
        public List<OrbitalFactionState> Factions = new List<OrbitalFactionState>();
        public List<OrbitalAsteroidState> Asteroids = new List<OrbitalAsteroidState>();
        public List<OrbitalCommand> PendingCommands = new List<OrbitalCommand>();
        public List<OrbitalCommand> LockedCommands = new List<OrbitalCommand>();
        public List<OrbitalActionResult> CommandHistory = new List<OrbitalActionResult>();
        public List<OrbitalRngRecord> RngJournal = new List<OrbitalRngRecord>();
        public List<OrbitalLogEntry> Log = new List<OrbitalLogEntry>();
        public List<OrbitalMonthReport> Reports = new List<OrbitalMonthReport>();
        public List<OrbitalDataPacket> PendingDownlinks = new List<OrbitalDataPacket>();
        public List<OrbitalDataPacket> DeliveredPackets = new List<OrbitalDataPacket>();

        public OrbitalFactionState GetFaction(string id)
        {
            if (string.IsNullOrEmpty(id) || Factions == null) return null;
            for (int i = 0; i < Factions.Count; i++)
                if (string.Equals(Factions[i].Id, id, StringComparison.OrdinalIgnoreCase)) return Factions[i];
            return null;
        }

        public OrbitalLayerState GetLayer(string id)
        {
            if (string.IsNullOrEmpty(id) || Layers == null) return null;
            for (int i = 0; i < Layers.Count; i++)
                if (string.Equals(Layers[i].Id, id, StringComparison.OrdinalIgnoreCase)) return Layers[i];
            return null;
        }

        public OrbitalAssetState GetAsset(string id)
        {
            if (string.IsNullOrEmpty(id) || Assets == null) return null;
            for (int i = 0; i < Assets.Count; i++)
                if (string.Equals(Assets[i].Id, id, StringComparison.Ordinal)) return Assets[i];
            return null;
        }

        public OrbitalAsteroidState GetAsteroid(string id)
        {
            if (string.IsNullOrEmpty(id) || Asteroids == null) return null;
            for (int i = 0; i < Asteroids.Count; i++)
                if (string.Equals(Asteroids[i].Id, id, StringComparison.OrdinalIgnoreCase)) return Asteroids[i];
            return null;
        }
    }

    [Serializable]
    public sealed class OrbitalFactionState
    {
        public string Id = string.Empty;
        public double TreasuryCu = 60;
        public int DirectivesRemaining = 3;
        public double Stability = 0.70;
        public double Legitimacy = 0.65;
        public double Sovereignty = 0.70;
        public double Intelligence = 0.35;
        public double Science;
        public double Prestige;
        public double LegacyScore;
        public int NegativeTreasuryStreak;
        public double CommunicationQuality;
        public double NavigationQuality;
        public double ObservationQuality;
        public double EffectiveIntelligence;
        public double BaseLogisticsCapacity = 10;
        public double EffectiveLogisticsCapacity = 10;
        public int PlanetaryHeritage;
        public bool HasCounterspaceMandate;
        public bool HasSelfDefenseAuthorization;
        public OrbitalMoonProgramState Moon = new OrbitalMoonProgramState();
        public OrbitalAgencyState Agency = new OrbitalAgencyState();
        public List<OrbitalResearchState> ResearchTracks = new List<OrbitalResearchState>();
        public List<OrbitalRoverState> Rovers = new List<OrbitalRoverState>();
        public List<OrbitalUavBonusState> UavBonuses = new List<OrbitalUavBonusState>();
        public List<OrbitalCooldownState> Cooldowns = new List<OrbitalCooldownState>();
        public List<OrbitalObservatoryUseState> ObservatoryUses = new List<OrbitalObservatoryUseState>();
        public List<int> EmergencyFundingActsUsed = new List<int>();

        public OrbitalResearchState GetResearch(string id)
        {
            if (string.IsNullOrEmpty(id) || ResearchTracks == null) return null;
            for (int i = 0; i < ResearchTracks.Count; i++)
                if (string.Equals(ResearchTracks[i].Id, id, StringComparison.OrdinalIgnoreCase)) return ResearchTracks[i];
            return null;
        }

        public OrbitalRoverState GetRover(string id)
        {
            if (Rovers == null) return null;
            if (string.IsNullOrEmpty(id)) return Rovers.Count > 0 ? Rovers[0] : null;
            for (int i = 0; i < Rovers.Count; i++)
                if (string.Equals(Rovers[i].Id, id, StringComparison.Ordinal)) return Rovers[i];
            return null;
        }
    }

    [Serializable]
    public sealed class OrbitalResearchState
    {
        public string Id = string.Empty;
        public double Rp;
    }

    [Serializable]
    public sealed class OrbitalAgencyState
    {
        public int Level = 1;
        public double Reputation = 0.5;
        public string ActiveMandate = string.Empty;
        public int MandateTicksRemaining;
        public List<int> OpenCatalogActsUsed = new List<int>();
    }

    [Serializable]
    public sealed class OrbitalMoonProgramState
    {
        public string Destination = "moon";
        public string Phase = "concept";
        public double DevelopmentRp;
        public double DevelopmentRequiredRp = 48;
        public int Tests;
        public int Heritage;
        public int Rush;
        public double VehicleBuildFraction;
        public int LaunchVehicleInventory;
        public int Attempts;
        public int LaunchTick;
        public int ArrivalTick;
        public string ActiveMissionId = string.Empty;
        public string FailedPhase = string.Empty;
        public double ScienceAwarded;
        public bool ScienceComplete;
    }

    [Serializable]
    public sealed class OrbitalLayerState
    {
        public string Id = string.Empty;
        public int CapacityPerFaction;
        public int NeutralCapacity;
        public bool UsesOrbitalSlot;
        public bool DebrisModel;
        public double DebrisLoad;
        public double Congestion;
        public double Tracking = 0.15;
        public double Coordination;
        public double KesslerRisk;
        public double Access = 1;
        public string Status = "calm";
        public bool IsClosed;
        public int ClosureTicksRemaining;
        public int ClosureStartedTick;
        public int ClosureMaximumEndTick;
        public int EmergencyCorridorUntilTick;
        public bool InternationalCorridorUsed;
        public double NaturalDebrisDecay;
        public double SurveyBonusPending;
        public List<string> OccupantAssetIds = new List<string>();
        public List<string> TransitReservationIds = new List<string>();
    }

    [Serializable]
    public sealed class OrbitalAssetState
    {
        public string Id = string.Empty;
        public string OwnerId = string.Empty;
        public string ClassId = string.Empty;
        public string LayerId = string.Empty;
        public string SlotId = string.Empty;
        public double Readiness = 1;
        public double Integrity = 1;
        public double Autonomy;
        public double ServiceOutput;
        public string Status = "stored";
        public string CurrentTask = string.Empty;
        public int TaskTicksRemaining;
        public int AvailableTick = 1;
        public int CooldownUntilTick;
        public int NextMaintenanceTick;
        public bool UsesNationalSlot = true;
        public bool ProtectedScienceAsset;
        public bool IsMilitarySupport;
        public double TrackingCoverageGain;
        public double AsteroidProgressMultiplier = 1;
    }

    [Serializable]
    public sealed class OrbitalRoverState
    {
        public string Id = string.Empty;
        public string OwnerId = string.Empty;
        public string ProgramId = string.Empty;
        public string Destination = "moon";
        public string Status = "not_deployed";
        public double Energy = 1;
        public double InstrumentIntegrity = 1;
        public int AutonomyLevel = 1;
        public int TestsInherited;
        public string CurrentTask = string.Empty;
        public int TaskTicksRemaining;
        public int ProfileHeritage;
        public List<string> CompletedTaskIds = new List<string>();
        public List<OrbitalDataPacket> DataBuffer = new List<OrbitalDataPacket>();
    }

    [Serializable]
    public sealed class OrbitalAsteroidState
    {
        public string Id = "SV-26A";
        public bool IsFictional = true;
        public string Status = "detection";
        public double DetectionProgress;
        public double TrackingProgress;
        public double HazardScore;
        public double ResourceScore;
        public double ScienceValue = 5;
        public bool HazardRevealed;
        public string Resolution = string.Empty;
        public int ResolvedTick;
    }

    [Serializable]
    public sealed class OrbitalDataPacket
    {
        public string Id = string.Empty;
        public string OwnerId = string.Empty;
        public string SourceId = string.Empty;
        public double Science;
        public double ResearchRp;
        public int CreatedTick;
        public bool Awarded;
        public int AwardedTick;
    }

    [Serializable]
    public sealed class OrbitalUavBonusState
    {
        public string Theater = string.Empty;
        public double ObservationBonus;
        public double IntelligenceBonus;
        public int TicksRemaining;
    }

    [Serializable]
    public sealed class OrbitalCooldownState
    {
        public string Key = string.Empty;
        public int ReadyTick;
    }

    [Serializable]
    public sealed class OrbitalObservatoryUseState
    {
        public string AssetId = string.Empty;
        public int Act;
    }

    [Serializable]
    public sealed class OrbitalActionRequest
    {
        public string CommandId = string.Empty;
        public int Month;
        public string FactionId = string.Empty;
        public string ActionId = string.Empty;
        public string TargetId = string.Empty;
        public string Option = string.Empty;
        public int ExpectedRevision = -1;
    }

    [Serializable]
    public sealed class OrbitalCommand
    {
        public string CommandId = string.Empty;
        public int Month;
        public string FactionId = string.Empty;
        public string ActionId = string.Empty;
        public string TargetId = string.Empty;
        public string Option = string.Empty;
        public int ExpectedRevision;
    }

    [Serializable]
    public sealed class OrbitalActionResult
    {
        public bool Accepted;
        public bool Duplicate;
        public string CommandId = string.Empty;
        public string ActionId = string.Empty;
        public string Reason = string.Empty;
        public double CuCharged;
        public int Revision;
    }

    [Serializable]
    public sealed class OrbitalActionDefinition
    {
        public string ActionId = string.Empty;
        public string Category = string.Empty;
        public string Description = string.Empty;
        public int DirectiveCost = 1;
        public double CuCost;
        public bool RequiresTarget;
        public bool IsAvailable;
        public string BlockingReason = string.Empty;
    }

    [Serializable]
    public sealed class OrbitalLayerForecast
    {
        public string LayerId = string.Empty;
        public double Risk;
        public double Access;
        public string Status = string.Empty;
        public bool LaunchBlocked;
    }

    [Serializable]
    public sealed class OrbitalLaunchPreview
    {
        public string FactionId = string.Empty;
        public int Month;
        public bool CanLaunch;
        public double CuCost = 12;
        public int NextAlternativeWindow;
        public bool ProtectedLastWindow;
        public double LaunchProbability;
        public double TransitProbability;
        public double ArrivalProbability;
        public double MissionProbability;
        public List<string> BlockingReasons = new List<string>();
        public List<OrbitalLayerForecast> LayerRisks = new List<OrbitalLayerForecast>();
        public List<string> PrimaryRisks = new List<string>();
    }

    [Serializable]
    public sealed class OrbitalNamedValue
    {
        public string Key = string.Empty;
        public string Value = string.Empty;
    }

    [Serializable]
    public sealed class OrbitalRngRecord
    {
        public string Key = string.Empty;
        public int Month;
        public string Phase = string.Empty;
        public string FactionId = string.Empty;
        public string EntityId = string.Empty;
        public string RollKind = string.Empty;
        public int RollIndex;
        public double Value;
        public double Threshold;
        public bool Succeeded;
        public List<OrbitalNamedValue> FormulaInputs = new List<OrbitalNamedValue>();
    }

    [Serializable]
    public sealed class OrbitalLogEntry
    {
        public int Month;
        public string Category = string.Empty;
        public string FactionId = string.Empty;
        public string Text = string.Empty;
    }

    [Serializable]
    public sealed class OrbitalMonthReport
    {
        public int Month;
        public List<OrbitalActionResult> ActionResults = new List<OrbitalActionResult>();
        public List<string> Warnings = new List<string>();
        public int DebrisEventCount;
        public bool IsFinished;
        public bool IsVictory;
        public string EndingReason = string.Empty;
        public List<string> OptionalBadges = new List<string>();
    }
}
