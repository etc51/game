using System;
using System.Collections.Generic;

namespace SovereignVector.Core
{
    // Все числовые показатели являются игровыми параметрами альтернативной истории,
    // а не реальной статистикой. JsonUtility сериализует публичные поля этих DTO.
    [Serializable]
    public sealed class GoalDefinition
    {
        public string Id;
        public string Title;
        public string Description;
        public int DueAct;
    }

    [Serializable]
    public sealed class CountryDefinition
    {
        public string Iso3;
        public string DisplayName;
        public string Introduction;
        public int Treasury;
        public int Legitimacy;
        public int Cohesion;
        public int Industry;
        public int Energy;
        public int Research;
        public int Defense;
        public int Influence;
        public List<GoalDefinition> Goals = new List<GoalDefinition>();
        public int FinalIndustry;
        public int FinalResearch;
        public int FinalEnergy;
        public int FinalCohesion;
        public int FinalInfluence;
        public int FinalDefense;
        public int FinalTreasury;
        public int FinalLunarReadiness;
        public int MaximumFinalTension = 100;
        public string RequiredFinalFlag;
    }

    [Serializable]
    public sealed class RelationState
    {
        public string OtherIso3;
        public int Value;
    }

    [Serializable]
    public sealed class CountryState
    {
        public string Iso3;
        public string DisplayName;
        public int Treasury;
        public int Legitimacy;
        public int Cohesion;
        public int Industry;
        public int Energy;
        public int Research;
        public int Defense;
        public int Influence;
        public int LunarProgram;
        public int LunarMissionAttempts;
        public bool LunarMissionSucceeded;
        public int LastAiActionMonth;
        public List<RelationState> Relations = new List<RelationState>();
        public List<string> TradeRestrictions = new List<string>();

        public int GetRelation(string otherIso3)
        {
            for (int i = 0; i < Relations.Count; i++)
            {
                if (Relations[i].OtherIso3 == otherIso3)
                    return Relations[i].Value;
            }
            return 0;
        }

        public void SetRelation(string otherIso3, int value)
        {
            int clamped = Clamp(value, -100, 100);
            for (int i = 0; i < Relations.Count; i++)
            {
                if (Relations[i].OtherIso3 != otherIso3)
                    continue;
                Relations[i].Value = clamped;
                return;
            }
            Relations.Add(new RelationState { OtherIso3 = otherIso3, Value = clamped });
        }

        public bool HasTradeRestriction(string otherIso3)
        {
            return TradeRestrictions.Contains(otherIso3);
        }

        public void SetTradeRestriction(string otherIso3, bool restricted)
        {
            if (restricted && !TradeRestrictions.Contains(otherIso3))
                TradeRestrictions.Add(otherIso3);
            if (!restricted)
                TradeRestrictions.Remove(otherIso3);
        }

        public void ClampIndices()
        {
            Treasury = Clamp(Treasury, 0, 100);
            Legitimacy = Clamp(Legitimacy, 0, 100);
            Cohesion = Clamp(Cohesion, 0, 100);
            Industry = Clamp(Industry, 0, 100);
            Energy = Clamp(Energy, 0, 100);
            Research = Clamp(Research, 0, 100);
            Defense = Clamp(Defense, 0, 100);
            Influence = Clamp(Influence, 0, 100);
            LunarProgram = Clamp(LunarProgram, 0, 100);
            for (int i = 0; i < Relations.Count; i++)
                Relations[i].Value = Clamp(Relations[i].Value, -100, 100);
        }

        private static int Clamp(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }
    }

    [Serializable]
    public sealed class ConditionDefinition
    {
        public string Path;
        public string Operator;
        public int Value;
        public string Text;
    }

    [Serializable]
    public sealed class Effect
    {
        // Пути: country.<показатель>, run.<показатель>, relations.<ISO3>,
        // flags.<имя>, event.<ID>, coalition.<ID>.
        public string Target;
        public string Operation;
        public int Min;
        public int Max;
        public string Distribution;
        public int DelayMonths;
        public string Text;
    }

    [Serializable]
    public sealed class ChoiceDefinition
    {
        public string Id;
        public string Text;
        public string Preview;
        public string ResultText;
        public List<ConditionDefinition> Requirements = new List<ConditionDefinition>();
        public List<Effect> Effects = new List<Effect>();
    }

    [Serializable]
    public sealed class CoalitionDefinition
    {
        public string Id;
        public string Title;
        public string Description;
        public List<string> EligibleCountries = new List<string>();
        public List<string> Members = new List<string>();
    }

    [Serializable]
    public sealed class EventDefinition
    {
        public string Id;
        public int Act;
        public string CountryIso3;
        public string Title;
        public string Body;
        public int Weight;
        public bool Once = true;
        public bool AlternateHistory = true;
        public List<ChoiceDefinition> Choices = new List<ChoiceDefinition>();
    }

    [Serializable]
    public sealed class ActionDefinition
    {
        public string Id;
        public string Title;
        public string Description;
        public int TreasuryCost;
        public List<Effect> Effects = new List<Effect>();
    }

    [Serializable]
    public sealed class ChoiceRecord
    {
        public int Month;
        public int Act;
        public string EventId;
        public string ChoiceId;
        public string ResultText;
    }

    [Serializable]
    public sealed class ScheduledEffect
    {
        public string Id;
        public int DueMonth;
        public string TargetIso3;
        public string SourceId;
        public Effect Effect;
    }

    [Serializable]
    public sealed class ScheduledEvent
    {
        public string EventId;
        public int DueMonth;
        public string SourceId;
    }

    [Serializable]
    public sealed class LogEntry
    {
        public int Month;
        public int Act;
        public string Category;
        public string CountryIso3;
        public string Text;
    }

    [Serializable]
    public sealed class OperationState
    {
        public string Id;
        public string Kind;
        public string Title;
        public string CountryIso3;
        public string TargetIso3;
        public int StartMonth;
        public int DurationMonths;
        public string Summary;
    }

    [Serializable]
    public sealed class MissionResult
    {
        public bool Attempted;
        public bool Success;
        public int Reliability;
        public int Roll;
        public string Architecture;
        public string Title;
        public string Description;
        public int Month;
    }

    [Serializable]
    public sealed class GoalResult
    {
        public string Id;
        public bool Completed;
        public bool Evaluated;
        public string Description;
    }

    [Serializable]
    public sealed class CampaignState
    {
        public const int CurrentSaveVersion = 1;
        public const int TotalMonths = 24;
        public const int TotalActs = 8;

        public int SaveVersion = CurrentSaveVersion;
        public string PlayerIso3;
        public int Seed;
        // Канонические значения: Easy, Normal, Hard. Отсутствие поля означает legacy save v1.
        public string DifficultyId;
        public int EmergencyReserveRemaining;
        public int RngState;
        public int Month = 1;
        public int Act = 1;
        public int GlobalTension = 20;
        public int AiRace = 10;
        public int LunarReadiness = 10;
        public int EconomicActionsUsed;
        public int DebtCrisisMonths;
        public List<CountryState> Countries = new List<CountryState>();
        public List<string> Flags = new List<string>();
        public List<string> PendingEventIds = new List<string>();
        public List<string> PresentedEventIds = new List<string>();
        public List<string> CompletedEventIds = new List<string>();
        public List<ChoiceRecord> ChoiceHistory = new List<ChoiceRecord>();
        public List<ScheduledEffect> ScheduledEffects = new List<ScheduledEffect>();
        public List<ScheduledEvent> ScheduledEvents = new List<ScheduledEvent>();
        public List<LogEntry> Log = new List<LogEntry>();
        public List<OperationState> Operations = new List<OperationState>();
        public List<GoalResult> GoalResults = new List<GoalResult>();
        public string CoalitionId;
        public List<string> CoalitionMembers = new List<string>();
        public MissionResult Mission = new MissionResult();
        public bool IsFinished;
        public bool IsVictory;
        public string EndingId;
        public string EndingTitle;
        public string EndingReason;

        public CountryState GetCountry(string iso3)
        {
            if (string.IsNullOrEmpty(iso3))
                return null;
            for (int i = 0; i < Countries.Count; i++)
            {
                if (Countries[i].Iso3 == iso3)
                    return Countries[i];
            }
            return null;
        }

        public CountryState GetPlayer()
        {
            return GetCountry(PlayerIso3);
        }

        public bool HasFlag(string flag)
        {
            return !string.IsNullOrEmpty(flag) && Flags.Contains(flag);
        }

        public void SetFlag(string flag, bool enabled)
        {
            if (string.IsNullOrEmpty(flag))
                return;
            if (enabled && !Flags.Contains(flag))
                Flags.Add(flag);
            if (!enabled)
                Flags.Remove(flag);
        }

        public int CompletedGoalCount()
        {
            int count = 0;
            for (int i = 0; i < GoalResults.Count; i++)
            {
                if (GoalResults[i].Evaluated && GoalResults[i].Completed)
                    count++;
            }
            return count;
        }

        public void ClampIndices()
        {
            GlobalTension = Clamp(GlobalTension, 0, 100);
            AiRace = Clamp(AiRace, 0, 100);
            LunarReadiness = Clamp(LunarReadiness, 0, 100);
            Month = Clamp(Month, 1, TotalMonths);
            Act = Clamp(Act, 1, TotalActs);
            EconomicActionsUsed = Clamp(EconomicActionsUsed, 0, 1);
            for (int i = 0; i < Countries.Count; i++)
                Countries[i].ClampIndices();
        }

        private static int Clamp(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }
    }
}
