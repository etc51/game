using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace SovereignVector.Difficulty
{
    // Единый неизменяемый источник GAME-параметров для кампании на 24 месяца.
    public static class DifficultyCatalog
    {
        private static readonly ReadOnlyCollection<DifficultyDefinition> Definitions =
            new ReadOnlyCollection<DifficultyDefinition>(Build());

        public static IReadOnlyList<DifficultyDefinition> All
        {
            get { return Definitions; }
        }

        public static DifficultyDefinition Default
        {
            get { return Get(DifficultyId.Normal); }
        }

        public static DifficultyDefinition Get(DifficultyId id)
        {
            for (int i = 0; i < Definitions.Count; i++)
            {
                if (Definitions[i].Id == id)
                    return Definitions[i];
            }
            throw new ArgumentOutOfRangeException("id");
        }

        public static bool TryGet(string id, out DifficultyDefinition definition)
        {
            if (string.Equals(id, "Easy", StringComparison.OrdinalIgnoreCase))
            {
                definition = Get(DifficultyId.Easy);
                return true;
            }
            if (string.Equals(id, "Normal", StringComparison.OrdinalIgnoreCase))
            {
                definition = Get(DifficultyId.Normal);
                return true;
            }
            if (string.Equals(id, "Hard", StringComparison.OrdinalIgnoreCase))
            {
                definition = Get(DifficultyId.Hard);
                return true;
            }

            definition = null;
            return false;
        }

        private static DifficultyDefinition[] Build()
        {
            return new[]
            {
                new DifficultyDefinition(
                    DifficultyId.Easy,
                    "Лёгкий",
                    "Больше подсказок и резервов, реже ходит ИИ; риск поражения сохраняется.",
                    24,
                    new DifficultyModifiers(
                        startingTreasuryDelta: 8,
                        monthlyIncomeDelta: 1,
                        emergencyReserveAmount: 24,
                        minimumLunarReadiness: 35,
                        minimumLunarIndustry: 40,
                        minimumLunarResearch: 40,
                        lunarReliabilityDelta: 8,
                        aiActionIntervalMonths: 2,
                        aiDecisionQualityPercent: 70,
                        aiBonusActionEveryMonths: 0,
                        crisisPenaltyPercent: 75,
                        hintCountPerDecision: 3)),
                new DifficultyDefinition(
                    DifficultyId.Normal,
                    "Средний",
                    "Базовые правила и прозрачный баланс кампании на 24 месяца.",
                    24,
                    new DifficultyModifiers(
                        startingTreasuryDelta: 0,
                        monthlyIncomeDelta: 0,
                        emergencyReserveAmount: 18,
                        minimumLunarReadiness: 40,
                        minimumLunarIndustry: 45,
                        minimumLunarResearch: 45,
                        lunarReliabilityDelta: 0,
                        aiActionIntervalMonths: 1,
                        aiDecisionQualityPercent: 85,
                        aiBonusActionEveryMonths: 0,
                        crisisPenaltyPercent: 100,
                        hintCountPerDecision: 2)),
                new DifficultyDefinition(
                    DifficultyId.Hard,
                    "Сложный",
                    "Меньше стартовый запас, точнее ИИ и сильнее кризисы; обязательные расходы и юридические исходы не меняются.",
                    24,
                    new DifficultyModifiers(
                        startingTreasuryDelta: -4,
                        monthlyIncomeDelta: -1,
                        emergencyReserveAmount: 15,
                        minimumLunarReadiness: 45,
                        minimumLunarIndustry: 45,
                        minimumLunarResearch: 45,
                        lunarReliabilityDelta: -6,
                        aiActionIntervalMonths: 1,
                        aiDecisionQualityPercent: 100,
                        aiBonusActionEveryMonths: 6,
                        crisisPenaltyPercent: 125,
                        hintCountPerDecision: 1))
            };
        }
    }
}
