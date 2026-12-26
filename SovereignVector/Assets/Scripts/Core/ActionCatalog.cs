using System.Collections.Generic;
using static SovereignVector.Core.ContentUtility;

namespace SovereignVector.Core
{
    public static class ActionCatalog
    {
        private static readonly List<ActionDefinition> EconomicActions = BuildActions();
        private static readonly List<CoalitionDefinition> Coalitions = BuildCoalitions();

        public static IReadOnlyList<ActionDefinition> Economic
        {
            get { return EconomicActions; }
        }

        public static IReadOnlyList<CoalitionDefinition> AvailableCoalitions
        {
            get { return Coalitions; }
        }

        public static ActionDefinition GetEconomic(string id)
        {
            for (int i = 0; i < EconomicActions.Count; i++)
            {
                if (EconomicActions[i].Id == id)
                    return EconomicActions[i];
            }
            return null;
        }

        public static CoalitionDefinition GetCoalition(string id)
        {
            for (int i = 0; i < Coalitions.Count; i++)
            {
                if (Coalitions[i].Id == id)
                    return Coalitions[i];
            }
            return null;
        }

        private static List<ActionDefinition> BuildActions()
        {
            return new List<ActionDefinition>
            {
                new ActionDefinition
                {
                    Id = "industry", Title = "Инвестировать в производство",
                    Description = "Игровая инвестиция: производство +7, снабжение −1, бюджет −8.",
                    TreasuryCost = 8, Effects = new List<Effect> { Fixed("country.industry", 7), Fixed("country.energy", -1) }
                },
                new ActionDefinition
                {
                    Id = "energy", Title = "Укрепить снабжение",
                    Description = "Игровая инвестиция: снабжение +8, бюджет −7.",
                    TreasuryCost = 7, Effects = new List<Effect> { Fixed("country.energy", 8) }
                },
                new ActionDefinition
                {
                    Id = "welfare", Title = "Поддержать согласие",
                    Description = "Игровая инвестиция: согласие +6, мандат +3, бюджет −6.",
                    TreasuryCost = 6, Effects = new List<Effect> { Fixed("country.cohesion", 6), Fixed("country.legitimacy", 3) }
                },
                new ActionDefinition
                {
                    Id = "research", Title = "Финансировать исследования",
                    Description = "Игровая инвестиция: исследования +8, гонка ИИ +3, бюджет −8.",
                    TreasuryCost = 8, Effects = new List<Effect> { Fixed("country.research", 8), Fixed("run.ai_race", 3) }
                },
                new ActionDefinition
                {
                    Id = "space", Title = "Развивать лунную программу",
                    Description = "Игровая инвестиция: готовность +9, исследования +2, бюджет −10.",
                    TreasuryCost = 10, Effects = new List<Effect>
                    {
                        Fixed("run.lunar_readiness", 9), Fixed("country.lunar_program", 9), Fixed("country.research", 2)
                    }
                }
            };
        }

        private static List<CoalitionDefinition> BuildCoalitions()
        {
            return new List<CoalitionDefinition>
            {
                Coalition("coal_open_standards", "Сеть открытых стандартов",
                    "Общий аудит и совместимость; участники обязуются избегать одностороннего контроля.",
                    new[] { "USA", "DEU", "FRA", "JPN" }, new[] { "USA", "DEU", "FRA", "JPN" }),
                Coalition("coal_continental", "Континентальная ответственность",
                    "Производственный и сдерживающий пакт с общей позицией по инциденту.",
                    new[] { "DEU", "FRA" }, new[] { "DEU", "FRA" }),
                Coalition("coal_resource_bridge", "Ресурсный мост",
                    "Снабжение и равноправный научный вклад в обмен на бюджетные обязательства.",
                    new[] { "RUS", "IND", "BRA" }, new[] { "RUS", "IND", "BRA" }),
                Coalition("coal_production_bridge", "Производственный мост",
                    "Совместимые компоненты и общая лунная готовность.",
                    new[] { "CHN", "IND", "BRA", "RUS" }, new[] { "CHN", "IND", "BRA", "RUS" }),
                Coalition("coal_pacific_tech", "Тихоокеанская технологическая рамка",
                    "Исследования, общий аудит и открытый стандарт.",
                    new[] { "USA", "IND", "JPN" }, new[] { "USA", "IND", "JPN" }),
                Coalition("coal_autonomy_pact", "Пакт автономии",
                    "Равноправные автономные решения без статуса зависимого участника.",
                    new[] { "FRA", "IND" }, new[] { "FRA", "IND" })
            };
        }
    }
}
