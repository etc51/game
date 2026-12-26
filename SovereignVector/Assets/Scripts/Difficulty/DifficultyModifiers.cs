using System;

namespace SovereignVector.Difficulty
{
    // Все величины — GAME. Класс не содержит RNG и не зависит от Unity или Core.
    // Изменяются только явно перечисленные параметры; страновые архетипы,
    // обязательные расходы, юридические исходы и аресты здесь не переопределяются.
    public sealed class DifficultyModifiers
    {
        public const int MinimumLunarReliability = 5;
        public const int MaximumLunarReliability = 95;

        internal DifficultyModifiers(
            int startingTreasuryDelta,
            int monthlyIncomeDelta,
            int emergencyReserveAmount,
            int minimumLunarReadiness,
            int minimumLunarIndustry,
            int minimumLunarResearch,
            int lunarReliabilityDelta,
            int aiActionIntervalMonths,
            int aiDecisionQualityPercent,
            int aiBonusActionEveryMonths,
            int crisisPenaltyPercent,
            int hintCountPerDecision)
        {
            ValidateRange(startingTreasuryDelta, -25, 25, "startingTreasuryDelta");
            ValidateRange(monthlyIncomeDelta, -2, 2, "monthlyIncomeDelta");
            ValidateRange(emergencyReserveAmount, 0, 50, "emergencyReserveAmount");
            ValidateRange(minimumLunarReadiness, 0, 100, "minimumLunarReadiness");
            ValidateRange(minimumLunarIndustry, 0, 100, "minimumLunarIndustry");
            ValidateRange(minimumLunarResearch, 0, 100, "minimumLunarResearch");
            ValidateRange(lunarReliabilityDelta, -20, 20, "lunarReliabilityDelta");
            ValidateRange(aiActionIntervalMonths, 1, 24, "aiActionIntervalMonths");
            ValidateRange(aiDecisionQualityPercent, 0, 100, "aiDecisionQualityPercent");
            ValidateRange(aiBonusActionEveryMonths, 0, 24, "aiBonusActionEveryMonths");
            ValidateRange(crisisPenaltyPercent, 0, 200, "crisisPenaltyPercent");
            ValidateRange(hintCountPerDecision, 0, 8, "hintCountPerDecision");

            StartingTreasuryDelta = startingTreasuryDelta;
            MonthlyIncomeDelta = monthlyIncomeDelta;
            EmergencyReserveAmount = emergencyReserveAmount;
            MinimumLunarReadiness = minimumLunarReadiness;
            MinimumLunarIndustry = minimumLunarIndustry;
            MinimumLunarResearch = minimumLunarResearch;
            LunarReliabilityDelta = lunarReliabilityDelta;
            AiActionIntervalMonths = aiActionIntervalMonths;
            AiDecisionQualityPercent = aiDecisionQualityPercent;
            AiBonusActionEveryMonths = aiBonusActionEveryMonths;
            CrisisPenaltyPercent = crisisPenaltyPercent;
            HintCountPerDecision = hintCountPerDecision;
        }

        public int StartingTreasuryDelta { get; private set; }
        public int MonthlyIncomeDelta { get; private set; }
        public int EmergencyReserveAmount { get; private set; }
        public int MinimumLunarReadiness { get; private set; }
        public int MinimumLunarIndustry { get; private set; }
        public int MinimumLunarResearch { get; private set; }
        public int LunarReliabilityDelta { get; private set; }
        public int AiActionIntervalMonths { get; private set; }
        public int AiDecisionQualityPercent { get; private set; }
        public int AiBonusActionEveryMonths { get; private set; }
        public int CrisisPenaltyPercent { get; private set; }
        public int HintCountPerDecision { get; private set; }

        public int GetStartingTreasury(int countryBaseTreasury)
        {
            ValidateRange(countryBaseTreasury, 0, 100, "countryBaseTreasury");
            return Clamp(countryBaseTreasury + StartingTreasuryDelta, 0, 100);
        }

        public int GetMonthlyIncome(int baseIncome)
        {
            ValidateRange(baseIncome, 1, 100, "baseIncome");
            return Clamp(baseIncome + MonthlyIncomeDelta, 1, 100);
        }

        public int ApplyLunarReliability(int baseReliability)
        {
            ValidateRange(baseReliability, 0, 100, "baseReliability");
            return Clamp(baseReliability + LunarReliabilityDelta,
                MinimumLunarReliability, MaximumLunarReliability);
        }

        public int ScaleCrisisStatPenalty(int basePenalty)
        {
            ValidateRange(basePenalty, -100, 0, "basePenalty");
            if (basePenalty == 0)
                return 0;

            // Целочисленное округление до ближайшего, половины — от нуля.
            int magnitude = -basePenalty;
            int scaledMagnitude = (magnitude * CrisisPenaltyPercent + 50) / 100;
            return -Math.Min(100, scaledMagnitude);
        }

        public bool ShouldRunAiAction(int month)
        {
            ValidateMonth(month);
            return month % AiActionIntervalMonths == 0;
        }

        public bool ShouldRunAiBonusAction(int month)
        {
            ValidateMonth(month);
            return AiBonusActionEveryMonths > 0 && month % AiBonusActionEveryMonths == 0;
        }

        public bool UsePreferredAiAction(int percentRoll)
        {
            ValidateRange(percentRoll, 1, 100, "percentRoll");
            return percentRoll <= AiDecisionQualityPercent;
        }

        private static void ValidateMonth(int month)
        {
            ValidateRange(month, 1, 24, "month");
        }

        private static void ValidateRange(int value, int minimum, int maximum, string parameterName)
        {
            if (value < minimum || value > maximum)
                throw new ArgumentOutOfRangeException(parameterName);
        }

        private static int Clamp(int value, int minimum, int maximum)
        {
            return value < minimum ? minimum : (value > maximum ? maximum : value);
        }
    }
}
