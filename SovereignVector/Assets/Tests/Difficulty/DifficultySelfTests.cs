using System;
using System.Collections.Generic;
using System.Reflection;
using SovereignVector.Difficulty;

namespace SovereignVector.DifficultyTests
{
    // Автономные проверки без UnityEngine, Unity Test Framework, NUnit и Core.
    // Файл сам ничего не запускает: на подходящем ПК вызовите RunAll() из чистого C# runner.
    public static class DifficultySelfTests
    {
        private static readonly int[] BaseTreasuries = { 55, 65, 68, 52, 60, 58, 48, 62 };
        private static readonly int[] BaseIndustry = { 58, 70, 78, 55, 70, 64, 50, 72 };
        private static readonly int[] BaseResearch = { 52, 72, 68, 58, 64, 64, 46, 74 };

        public static void RunAll()
        {
            CatalogContainsThreeImmutableDefinitions();
            NormalMatchesBaseline();
            CountryStartingProfilesKeepTheirDistances();
            TwentyFourMonthEconomyIsOrdered();
            EasyDoesNotGuaranteeLunarSuccess();
            HardRetainsFeasibleLunarAccess();
            AiPaceAndQualityAreOrdered();
            CrisisScalingIsOrderedAndBounded();
            HintsRemainSupplemental();
            InvalidArgumentsAreRejected();
        }

        public static void CatalogContainsThreeImmutableDefinitions()
        {
            Assert(DifficultyCatalog.All.Count == 3, "Каталог: должно быть три уровня.");
            Assert(DifficultyCatalog.Default.Id == DifficultyId.Normal, "Каталог: Normal должен быть умолчанием.");
            Assert(DifficultyCatalog.Get(DifficultyId.Easy).Id == DifficultyId.Easy, "Каталог: Easy не найден.");
            Assert(DifficultyCatalog.Get(DifficultyId.Normal).Id == DifficultyId.Normal, "Каталог: Normal не найден.");
            Assert(DifficultyCatalog.Get(DifficultyId.Hard).Id == DifficultyId.Hard, "Каталог: Hard не найден.");

            DifficultyDefinition parsed;
            Assert(DifficultyCatalog.TryGet("easy", out parsed) && parsed.Id == DifficultyId.Easy,
                "Каталог: строковый ID должен читаться без учёта регистра.");
            Assert(!DifficultyCatalog.TryGet("unknown", out parsed) && parsed == null,
                "Каталог: неизвестный ID должен отклоняться.");
            Assert(!DifficultyCatalog.TryGet(null, out parsed) && parsed == null,
                "Каталог: null ID должен отклоняться.");

            IList<DifficultyDefinition> list = DifficultyCatalog.All as IList<DifficultyDefinition>;
            Assert(list != null && list.IsReadOnly, "Каталог: внешний список должен быть read-only.");
            AssertThrows<NotSupportedException>(delegate { list[0] = DifficultyCatalog.Default; },
                "Каталог: запись в All должна быть запрещена.");
            AssertNoPublicSetters(typeof(DifficultyDefinition));
            AssertNoPublicSetters(typeof(DifficultyModifiers));
        }

        public static void NormalMatchesBaseline()
        {
            DifficultyModifiers normal = DifficultyCatalog.Default.Modifiers;
            Assert(normal.StartingTreasuryDelta == 0 && normal.MonthlyIncomeDelta == 0,
                "Normal: стартовая экономика должна совпадать с базовой.");
            Assert(normal.GetStartingTreasury(48) == 48 && normal.GetMonthlyIncome(2) == 2,
                "Normal: базовые бюджет и доход не должны меняться.");
            Assert(normal.MinimumLunarReadiness == 40 && normal.MinimumLunarIndustry == 45 &&
                normal.MinimumLunarResearch == 45, "Normal: требования запуска должны совпадать с Core.");
            Assert(normal.ApplyLunarReliability(5) == 5 && normal.ApplyLunarReliability(95) == 95,
                "Normal: границы надёжности должны совпадать с Core.");
            Assert(normal.AiActionIntervalMonths == 1 && normal.AiBonusActionEveryMonths == 0,
                "Normal: базовый ежемесячный темп ИИ не должен меняться.");
            Assert(normal.CrisisPenaltyPercent == 100 && normal.ScaleCrisisStatPenalty(-8) == -8,
                "Normal: кризисный штраф должен оставаться базовым.");
        }

        public static void CountryStartingProfilesKeepTheirDistances()
        {
            for (int level = 0; level < DifficultyCatalog.All.Count; level++)
            {
                DifficultyModifiers modifiers = DifficultyCatalog.All[level].Modifiers;
                for (int i = 0; i < BaseTreasuries.Length; i++)
                {
                    int adjusted = modifiers.GetStartingTreasury(BaseTreasuries[i]);
                    Assert(adjusted - BaseTreasuries[i] == modifiers.StartingTreasuryDelta,
                        "Архетипы: аддитивный бюджет не должен стирать различия стран.");
                }
            }
        }

        public static void TwentyFourMonthEconomyIsOrdered()
        {
            int easy = AvailableBeforeSpending(DifficultyId.Easy);
            int normal = AvailableBeforeSpending(DifficultyId.Normal);
            int hard = AvailableBeforeSpending(DifficultyId.Hard);
            Assert(easy == 149 && normal == 112 && hard == 82,
                "Экономика 24 месяцев: неожиданный итог до расходов.");
            Assert(easy > normal && normal > hard,
                "Экономика 24 месяцев: ресурсный запас должен убывать по сложности.");
            for (int i = 0; i < DifficultyCatalog.All.Count; i++)
            {
                DifficultyDefinition definition = DifficultyCatalog.All[i];
                Assert(definition.CampaignMonths == 24, "Экономика: кампания должна длиться 24 месяца.");
                Assert(definition.Modifiers.GetMonthlyIncome(2) >= 1,
                    "Экономика: базовый месячный доход не должен исчезать.");
            }
        }

        public static void EasyDoesNotGuaranteeLunarSuccess()
        {
            DifficultyModifiers easy = DifficultyCatalog.Get(DifficultyId.Easy).Modifiers;
            Assert(easy.ApplyLunarReliability(100) == 95,
                "Easy: надёжность не должна достигать гарантированных 100%.");
            Assert(easy.ApplyLunarReliability(92) == 95 && easy.ApplyLunarReliability(0) == 8,
                "Easy: сначала применяется +8, затем итог ограничивается диапазоном 5…95%.");

            DifficultyModifiers hard = DifficultyCatalog.Get(DifficultyId.Hard).Modifiers;
            Assert(hard.ApplyLunarReliability(100) == 94 && hard.ApplyLunarReliability(0) == 5,
                "Hard: надёжность должна быть ниже, но запуск не должен становиться невозможным.");
        }

        public static void HardRetainsFeasibleLunarAccess()
        {
            DifficultyModifiers hard = DifficultyCatalog.Get(DifficultyId.Hard).Modifiers;
            for (int i = 0; i < BaseIndustry.Length; i++)
            {
                Assert(BaseIndustry[i] >= hard.MinimumLunarIndustry &&
                    BaseResearch[i] >= hard.MinimumLunarResearch,
                    "Hard: стартовые страновые профили должны удовлетворять базовым порогам производства и науки.");
            }

            // Минимальный стартовый профиль BRA: 48 бюджета и базовый доход 2.
            // Доступ, а не гарантия победы: коалиция 6 + пять space 50 + архитектура 10
            // + равноправный вклад 4 + совместный запуск 12 = 82 GAME-единицы.
            int available = AvailableBeforeSpending(DifficultyId.Hard);
            const int lunarAccessCost = 6 + 5 * 10 + 10 + 4 + 12;
            Assert(available >= lunarAccessCost,
                "Hard: минимальный стартовый профиль должен сохранять финансируемый путь к запуску.");
            int readiness = 10 + 5 * 9 + 8 + 8;
            Assert(readiness >= hard.MinimumLunarReadiness,
                "Hard: тот же путь должен удовлетворять требованию готовности.");
            Assert(hard.EmergencyReserveAmount > 0 && hard.GetMonthlyIncome(1) >= 1,
                "Hard: должны оставаться ненулевые резерв и доход для восстановления.");
        }

        public static void AiPaceAndQualityAreOrdered()
        {
            DifficultyModifiers easy = DifficultyCatalog.Get(DifficultyId.Easy).Modifiers;
            DifficultyModifiers normal = DifficultyCatalog.Get(DifficultyId.Normal).Modifiers;
            DifficultyModifiers hard = DifficultyCatalog.Get(DifficultyId.Hard).Modifiers;
            Assert(CountAiActions(easy) == 12 && CountAiActions(normal) == 24 && CountAiActions(hard) == 24,
                "ИИ: за 24 месяца ожидаются 12/24/24 основных окна решений.");
            Assert(CountAiBonusActions(easy) == 0 && CountAiBonusActions(normal) == 0 && CountAiBonusActions(hard) == 4,
                "ИИ: дополнительные решения Hard должны быть только в месяцы 6/12/18/24.");
            Assert(easy.AiDecisionQualityPercent < normal.AiDecisionQualityPercent &&
                normal.AiDecisionQualityPercent < hard.AiDecisionQualityPercent,
                "ИИ: качество решений должно возрастать по сложности.");
            Assert(!easy.UsePreferredAiAction(71) && easy.UsePreferredAiAction(70),
                "ИИ Easy: граница качества 70% неверна.");
            Assert(hard.UsePreferredAiAction(1) && hard.UsePreferredAiAction(100),
                "ИИ Hard: все допустимые броски должны выбирать предпочтительное легальное решение.");
        }

        public static void CrisisScalingIsOrderedAndBounded()
        {
            DifficultyModifiers easy = DifficultyCatalog.Get(DifficultyId.Easy).Modifiers;
            DifficultyModifiers normal = DifficultyCatalog.Get(DifficultyId.Normal).Modifiers;
            DifficultyModifiers hard = DifficultyCatalog.Get(DifficultyId.Hard).Modifiers;
            Assert(easy.ScaleCrisisStatPenalty(-8) == -6 && normal.ScaleCrisisStatPenalty(-8) == -8 &&
                hard.ScaleCrisisStatPenalty(-8) == -10, "Кризисы: неверное масштабирование 75/100/125%.");
            for (int penalty = -100; penalty <= 0; penalty++)
            {
                int easyValue = easy.ScaleCrisisStatPenalty(penalty);
                int normalValue = normal.ScaleCrisisStatPenalty(penalty);
                int hardValue = hard.ScaleCrisisStatPenalty(penalty);
                Assert(easyValue >= normalValue && normalValue >= hardValue,
                    "Кризисы: нарушен порядок тяжести Easy/Normal/Hard.");
                Assert(easyValue <= 0 && normalValue <= 0 && hardValue <= 0 && hardValue >= -100,
                    "Кризисы: штраф должен оставаться в диапазоне −100…0.");
            }
        }

        public static void HintsRemainSupplemental()
        {
            Assert(DifficultyCatalog.Get(DifficultyId.Easy).Modifiers.HintCountPerDecision == 3 &&
                DifficultyCatalog.Get(DifficultyId.Normal).Modifiers.HintCountPerDecision == 2 &&
                DifficultyCatalog.Get(DifficultyId.Hard).Modifiers.HintCountPerDecision == 1,
                "Подсказки: ожидается объём 3/2/1 на решение.");
        }

        public static void InvalidArgumentsAreRejected()
        {
            DifficultyModifiers modifiers = DifficultyCatalog.Default.Modifiers;
            AssertThrows<ArgumentOutOfRangeException>(delegate { modifiers.GetStartingTreasury(-1); },
                "Аргументы: стартовый бюджет вне 0…100 должен отклоняться.");
            AssertThrows<ArgumentOutOfRangeException>(delegate { modifiers.GetMonthlyIncome(0); },
                "Аргументы: нулевой базовый доход должен отклоняться.");
            AssertThrows<ArgumentOutOfRangeException>(delegate { modifiers.ApplyLunarReliability(101); },
                "Аргументы: надёжность вне 0…100 должна отклоняться.");
            AssertThrows<ArgumentOutOfRangeException>(delegate { modifiers.ScaleCrisisStatPenalty(1); },
                "Аргументы: положительный эффект нельзя передавать как штраф.");
            AssertThrows<ArgumentOutOfRangeException>(delegate { modifiers.ShouldRunAiAction(0); },
                "Аргументы: месяц вне 1…24 должен отклоняться.");
            AssertThrows<ArgumentOutOfRangeException>(delegate { modifiers.ShouldRunAiBonusAction(25); },
                "Аргументы: месяц бонусного хода вне 1…24 должен отклоняться.");
            AssertThrows<ArgumentOutOfRangeException>(delegate { modifiers.UsePreferredAiAction(0); },
                "Аргументы: процентный бросок вне 1…100 должен отклоняться.");
            AssertThrows<ArgumentOutOfRangeException>(delegate { DifficultyCatalog.Get((DifficultyId)99); },
                "Аргументы: неизвестный enum должен отклоняться.");
        }

        private static int AvailableBeforeSpending(DifficultyId id)
        {
            DifficultyModifiers modifiers = DifficultyCatalog.Get(id).Modifiers;
            int starting = modifiers.GetStartingTreasury(48);
            int incomeTicks = DifficultyCatalog.Get(id).CampaignMonths - 1;
            return starting + incomeTicks * modifiers.GetMonthlyIncome(2) + modifiers.EmergencyReserveAmount;
        }

        private static int CountAiActions(DifficultyModifiers modifiers)
        {
            int count = 0;
            for (int month = 1; month <= 24; month++)
            {
                if (modifiers.ShouldRunAiAction(month))
                    count++;
            }
            return count;
        }

        private static int CountAiBonusActions(DifficultyModifiers modifiers)
        {
            int count = 0;
            for (int month = 1; month <= 24; month++)
            {
                if (modifiers.ShouldRunAiBonusAction(month))
                    count++;
            }
            return count;
        }

        private static void AssertNoPublicSetters(Type type)
        {
            PropertyInfo[] properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < properties.Length; i++)
                Assert(properties[i].GetSetMethod(false) == null,
                    "Неизменяемость: у " + type.Name + "." + properties[i].Name + " есть публичный setter.");
        }

        private static void AssertThrows<T>(Action action, string message) where T : Exception
        {
            try
            {
                action();
            }
            catch (T)
            {
                return;
            }
            catch (Exception error)
            {
                throw new InvalidOperationException(message + " Получено: " + error.GetType().Name + ".", error);
            }
            throw new InvalidOperationException(message + " Исключение не выброшено.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
