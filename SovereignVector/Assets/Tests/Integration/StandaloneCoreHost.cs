#if INTEGRATION_SELF_TEST_MAIN
using System;

namespace SovereignVector.Core
{
    /// <summary>
    /// Минимальный standalone host для тестирования Integration. Настоящий CoreDTO, CountryCatalog и
    /// CampaignEngine.Modules.cs компилируются без изменений; события, RNG, save и остальной Core не подменяют production.
    /// </summary>
    public sealed partial class CampaignEngine
    {
        public CampaignState State { get; private set; }

        public CampaignState StartNew(string iso3, int seed)
        {
            CountryDefinition player = CountryCatalog.Get(iso3);
            if (player == null) throw new ArgumentException("UNKNOWN_PLAYER_ISO3", "iso3");
            var state = new CampaignState
            {
                PlayerIso3 = player.Iso3,
                Seed = seed,
                DifficultyId = "Normal",
                Month = 1,
                Act = 1,
                GlobalTension = 20,
                AiRace = 10,
                LunarReadiness = 10
            };
            for (int i = 0; i < CountryCatalog.All.Count; i++)
            {
                CountryDefinition definition = CountryCatalog.All[i];
                var country = new CountryState
                {
                    Iso3 = definition.Iso3,
                    DisplayName = definition.DisplayName,
                    Treasury = definition.Treasury,
                    Legitimacy = definition.Legitimacy,
                    Cohesion = definition.Cohesion,
                    Industry = definition.Industry,
                    Energy = definition.Energy,
                    Research = definition.Research,
                    Defense = definition.Defense,
                    Influence = definition.Influence,
                    LunarProgram = 10
                };
                for (int j = 0; j < CountryCatalog.All.Count; j++)
                {
                    string other = CountryCatalog.All[j].Iso3;
                    if (other != country.Iso3) country.Relations.Add(new RelationState { OtherIso3 = other, Value = 0 });
                }
                state.Countries.Add(country);
            }
            State = state;
            return State;
        }

        private bool EnsureActive(out string reason)
        {
            reason = string.Empty;
            if (State == null)
            {
                reason = "CORE_NOT_INITIALIZED";
                return false;
            }
            if (State.IsFinished)
            {
                reason = "CORE_FINISHED";
                return false;
            }
            return true;
        }

        private static int GetStat(CountryState country, string stat)
        {
            if (country == null) return 0;
            switch (stat)
            {
                case "treasury": return country.Treasury;
                case "legitimacy": return country.Legitimacy;
                case "cohesion": return country.Cohesion;
                case "industry": return country.Industry;
                case "energy": return country.Energy;
                case "research": return country.Research;
                case "defense": return country.Defense;
                case "influence": return country.Influence;
                default: return 0;
            }
        }

        private static void SetStat(CountryState country, string stat, int value)
        {
            if (country == null) return;
            value = Clamp(value, 0, 100);
            switch (stat)
            {
                case "treasury": country.Treasury = value; break;
                case "legitimacy": country.Legitimacy = value; break;
                case "cohesion": country.Cohesion = value; break;
                case "industry": country.Industry = value; break;
                case "energy": country.Energy = value; break;
                case "research": country.Research = value; break;
                case "defense": country.Defense = value; break;
                case "influence": country.Influence = value; break;
            }
        }

        private int GetRunStat(string stat)
        {
            switch (stat)
            {
                case "global_tension": return State.GlobalTension;
                case "ai_race": return State.AiRace;
                case "lunar_readiness": return State.LunarReadiness;
                default: return 0;
            }
        }

        private void SetRunStat(string stat, int value)
        {
            value = Clamp(value, 0, 100);
            switch (stat)
            {
                case "global_tension": State.GlobalTension = value; break;
                case "ai_race": State.AiRace = value; break;
                case "lunar_readiness": State.LunarReadiness = value; break;
            }
        }

        private void AddLog(string category, string countryIso3, string text)
        {
            State.Log.Add(new LogEntry { Month = State.Month, Act = State.Act, Category = category, CountryIso3 = countryIso3, Text = text });
        }

        private void CheckImmediateFailure()
        {
            // Внешние завершения Core не входят в standalone adapter contract tests.
        }

        private void NotifyStateChanged()
        {
        }

        internal static string GetTargetLabel(string target) { return target; }
        internal static string FormatSigned(int value) { return value > 0 ? "+" + value : value.ToString(); }
        private static int Clamp(int value, int min, int max) { return value < min ? min : value > max ? max : value; }
    }
}
#endif
