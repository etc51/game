using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using SovereignVector.Core;
using SovereignVector.Difficulty;
using UnityEngine;

namespace SovereignVector.CoreTests
{
    // Не требует NUnit или Unity Test Framework. На другом ПК можно вызвать RunAll()
    // из собственного Editor-скрипта; этот файл сам ничего не запускает.
    public static class CoreSelfTests
    {
        public static void RunAll()
        {
            AllCountriesStart();
            MandatoryEventsHaveSafeFallback();
            AllCountriesReachMonth24WithoutSoftLock();
            DeterministicChoices();
            AiAndDelayedEffects();
            JsonRoundTrip();
            DeterministicMission();
            MissionGates();
            MissionVictoryForEveryCountry();
            SharedMissionVictory();
            FailedMissionEndsCampaign();
            SuccessfulMissionCanFailRequirements();
            ImmediateFailuresAndDebtRecovery();
            DeadlineFailure();
            DifficultyStartAndMonthlyIncome();
            EmergencyReserveIsExplicitAndSingleUse();
            DifficultyLunarModifiers();
            DifficultyAiPaceAndDeterminism();
            CrisisPenaltiesAreScaledBeforeRollAndScheduling();
            DifficultyPreviewUsesScaledEffects();
            ModuleDeltaRejectsMissingTarget();
            LegacyAndDifficultyJsonRoundTrip();
        }

        public static void AllCountriesStart()
        {
            string[] countries = { "RUS", "USA", "CHN", "IND", "DEU", "FRA", "BRA", "JPN" };
            for (int i = 0; i < countries.Length; i++)
            {
                CampaignEngine engine = new CampaignEngine();
                CampaignState state = engine.StartNew(countries[i], 100 + i);
                Assert(state.Countries.Count == 8, "Старт: должно быть восемь стран.");
                Assert(state.GoalResults.Count == 3, "Старт: должно быть три цели.");
                Assert(engine.TryGetCurrentEvent() != null, "Старт: должно быть доступно первое событие.");
                Assert(state.GetPlayer().Treasury == CountryCatalog.Get(countries[i]).Treasury, "Старт: неверный игровой профиль.");
            }
        }

        public static void MandatoryEventsHaveSafeFallback()
        {
            string[] countries = { "RUS", "USA", "CHN", "IND", "DEU", "FRA", "BRA", "JPN" };
            int checkedEvents = 0;
            for (int countryIndex = 0; countryIndex < countries.Length; countryIndex++)
            {
                string iso3 = countries[countryIndex];
                int countryEvents = 0;
                for (int act = 0; act <= CampaignState.TotalActs; act++)
                {
                    List<EventDefinition> events = EventCatalog.GetActEvents(act, iso3);
                    for (int eventIndex = 0; eventIndex < events.Count; eventIndex++)
                    {
                        EventDefinition definition = events[eventIndex];
                        CampaignEngine engine = new CampaignEngine();
                        engine.StartNew(iso3, 7000 + countryIndex);
                        PrepareAdverseState(engine.State);
                        engine.State.PendingEventIds.Clear();
                        engine.State.PendingEventIds.Add(definition.Id);

                        ChoiceDefinition safe = FindSafeFreeChoice(engine);
                        Assert(safe != null, "Soft-lock: " + iso3 + "/" + definition.Id + " не имеет безопасного выбора без бюджета и предусловий.");
                        Assert(engine.ApplyChoice(safe.Id), "Soft-lock: безопасный выбор отклонён: " + iso3 + "/" + definition.Id + "/" + safe.Id + ".");
                        Assert(!engine.State.IsFinished, "Soft-lock: безопасный выбор вызвал немедленное поражение: " + iso3 + "/" + definition.Id + "/" + safe.Id + ".");
                        Assert(engine.State.CompletedEventIds.Contains(definition.Id), "Soft-lock: событие не завершено: " + iso3 + "/" + definition.Id + ".");
                        checkedEvents++;
                        countryEvents++;
                    }
                }
                Assert(countryEvents == 20, "Покрытие: для " + iso3 + " ожидалось 20 обязательных и возвращающихся событий, найдено " + countryEvents + ".");
            }
            Assert(checkedEvents == 160, "Покрытие: должны быть проверены 160 сочетаний страны и события.");
        }

        public static void AllCountriesReachMonth24WithoutSoftLock()
        {
            string[] countries = { "RUS", "USA", "CHN", "IND", "DEU", "FRA", "BRA", "JPN" };
            for (int countryIndex = 0; countryIndex < countries.Length; countryIndex++)
            {
                string iso3 = countries[countryIndex];
                CampaignEngine engine = new CampaignEngine();
                engine.StartNew(iso3, 3100 + countryIndex);
                bool[] visitedMonths = new bool[CampaignState.TotalMonths + 1];
                int guard = 0;
                while (!engine.State.IsFinished && guard++ < 512)
                {
                    visitedMonths[engine.State.Month] = true;
                    EventDefinition current;
                    if (engine.TryGetCurrentEvent(out current))
                    {
                        ChoiceDefinition safe = FindSafeFreeChoice(engine);
                        Assert(safe != null, "24 месяца: нет безопасного бесплатного выбора: " + iso3 + "/" + current.Id + ".");
                        Assert(engine.ApplyChoice(safe.Id), "24 месяца: выбор отклонён: " + iso3 + "/" + current.Id + "/" + safe.Id + ".");
                        continue;
                    }

                    Assert(engine.State.PendingEventIds.Count == 0, "24 месяца: очередь содержит неизвестное событие у " + iso3 + ".");
                    string reason;
                    Assert(engine.AdvanceMonth(out reason), "24 месяца: переход заблокирован у " + iso3 + ": " + reason);
                }

                Assert(guard < 512, "24 месяца: превышен защитный лимит переходов у " + iso3 + ".");
                Assert(engine.State.IsFinished && engine.State.Month == CampaignState.TotalMonths,
                    "24 месяца: кампания " + iso3 + " завершилась досрочно или не завершилась.");
                Assert(!engine.State.IsVictory && engine.State.EndingId == "ending_failed_launch",
                    "24 месяца: отсутствие запуска должно давать финал по сроку у " + iso3 + ".");
                for (int month = 1; month <= CampaignState.TotalMonths; month++)
                    Assert(visitedMonths[month], "24 месяца: " + iso3 + " пропустила месяц " + month + ".");

                string[] requiredEvents =
                {
                    "evt_act01_advisor", "evt_act01_priority", "evt_" + iso3.ToLowerInvariant() + "_internal",
                    "evt_act03_budget", "evt_act03_mandate", "evt_act04_trade", "evt_act05_diplomacy",
                    "evt_act06_incident", "evt_act06_resolution", "evt_act07_ai",
                    "evt_act08_architecture", "evt_act08_contribution"
                };
                for (int i = 0; i < requiredEvents.Length; i++)
                    Assert(engine.State.CompletedEventIds.Contains(requiredEvents[i]),
                        "24 месяца: " + iso3 + " не завершила обязательное событие " + requiredEvents[i] + ".");
            }
        }

        public static void DeterministicChoices()
        {
            CampaignEngine left = new CampaignEngine();
            CampaignEngine right = new CampaignEngine();
            left.StartNew("RUS", 42);
            right.StartNew("RUS", 42);
            ResolveActOne(left, "priority_research");
            ResolveActOne(right, "priority_research");
            AdvanceToAct(left, 2);
            AdvanceToAct(right, 2);
            Assert(left.ApplyChoice("rus_release_reserve"), "Детерминизм: вариант резерва должен быть доступен.");
            Assert(right.ApplyChoice("rus_release_reserve"), "Детерминизм: вариант резерва должен быть доступен повторно.");
            Assert(left.State.GetPlayer().Energy == right.State.GetPlayer().Energy, "Детерминизм: различие диапазонового эффекта.");
            Assert(JsonUtility.ToJson(left.State) == JsonUtility.ToJson(right.State), "Детерминизм: различие полного состояния.");
        }

        public static void AiAndDelayedEffects()
        {
            CampaignEngine engine = new CampaignEngine();
            engine.StartNew("USA", 77);
            ResolveActOne(engine, "priority_stability");
            int operationEvents = 0;
            engine.OperationStarted += delegate { operationEvents++; };
            Assert(engine.SetTradeRestriction("DEU", true), "Торговля: ограничение должно быть доступно.");
            int before = engine.State.GetPlayer().Treasury;
            Assert(engine.AdvanceMonth(), "Тик: второй месяц должен начаться.");
            Assert(engine.State.GetPlayer().Treasury == before + 2 - 3, "Тик: неверный доход или отложенный торговый эффект.");
            for (int i = 0; i < engine.State.Countries.Count; i++)
            {
                CountryState country = engine.State.Countries[i];
                if (country.Iso3 != engine.State.PlayerIso3)
                    Assert(country.LastAiActionMonth == 2, "ИИ: страна не совершила самостоятельный месячный ход.");
            }
            Assert(operationEvents > 0, "События: OperationStarted не вызван.");
        }

        public static void JsonRoundTrip()
        {
            CampaignEngine engine = new CampaignEngine();
            engine.StartNew("JPN", 912);
            ResolveActOne(engine, "priority_research");
            string json = JsonUtility.ToJson(engine.State, true);
            CampaignState copy = JsonUtility.FromJson<CampaignState>(json);
            CampaignEngine loaded = new CampaignEngine();
            string reason;
            Assert(loaded.Load(copy, out reason), "JSON: загрузка отклонена: " + reason);
            Assert(loaded.State.Seed == 912 && loaded.State.Month == 1, "JSON: потерян seed или месяц.");
            Assert(loaded.State.PendingEventIds.Count == 0, "JSON: потеряна очередь событий.");
            Assert(loaded.State.Flags.Contains("priority_research"), "JSON: потерян флаг решения.");
        }

        public static void DeterministicMission()
        {
            CampaignEngine left = PreparedMissionEngine(1234);
            CampaignEngine right = PreparedMissionEngine(1234);
            int resolved = 0;
            left.MissionResolved += delegate { resolved++; };
            string reason;
            Assert(left.CanLaunchLunarMission(out reason), "Луна: подготовленный запуск недоступен: " + reason);
            Assert(left.LaunchLunarMission(out reason), "Луна: запуск не выполнен: " + reason);
            Assert(right.LaunchLunarMission(out reason), "Луна: повторный запуск не выполнен: " + reason);
            Assert(left.State.Mission.Roll == right.State.Mission.Roll, "Луна: бросок не воспроизводится.");
            Assert(left.State.Mission.Success == right.State.Mission.Success, "Луна: исход не воспроизводится.");
            Assert(resolved == 1 && left.State.IsFinished, "Луна: событие результата или финал не вызваны.");
        }

        public static void MissionGates()
        {
            CampaignEngine engine = PreparedMissionEngine(44);
            string reason;
            engine.State.Act = 7;
            Assert(!engine.CanLaunchLunarMission(out reason), "Луна: запуск не должен быть доступен до акта 8.");

            engine.State.Act = 8;
            engine.State.PendingEventIds.Add("evt_act08_contribution");
            Assert(!engine.CanLaunchLunarMission(out reason), "Луна: запуск не должен обходить обязательное событие.");
            engine.State.PendingEventIds.Clear();

            engine.State.SetFlag("lunar_independent", false);
            Assert(!engine.CanLaunchLunarMission(out reason), "Луна: запуск без архитектуры должен быть запрещён.");
            engine.State.SetFlag("lunar_independent", true);

            engine.State.LunarReadiness = 39;
            Assert(!engine.CanLaunchLunarMission(out reason), "Луна: порог готовности не применён.");
            engine.State.LunarReadiness = 85;
            CountryState player = engine.State.GetPlayer();
            player.Industry = 44;
            Assert(!engine.CanLaunchLunarMission(out reason), "Луна: порог производства не применён.");
            player.Industry = 85;
            player.Research = 44;
            Assert(!engine.CanLaunchLunarMission(out reason), "Луна: порог исследований не применён.");
            player.Research = 85;
            player.Treasury = engine.GetLunarMissionCost() - 1;
            Assert(!engine.CanLaunchLunarMission(out reason), "Луна: стоимость запуска не применена.");
            player.Treasury = 100;
            Assert(engine.CanLaunchLunarMission(out reason), "Луна: восстановленный запуск должен быть доступен: " + reason);
        }

        public static void MissionVictoryForEveryCountry()
        {
            string[] countries = { "RUS", "USA", "CHN", "IND", "DEU", "FRA", "BRA", "JPN" };
            for (int countryIndex = 0; countryIndex < countries.Length; countryIndex++)
            {
                string iso3 = countries[countryIndex];
                bool verified = false;
                for (int seed = 1; seed <= 256 && !verified; seed++)
                {
                    CampaignEngine engine = PreparedVictoryEngine(iso3, seed);
                    string reason;
                    Assert(engine.CanLaunchLunarMission(out reason), "Луна: подготовленная победа недоступна у " + iso3 + ": " + reason);
                    Assert(engine.LaunchLunarMission(out reason), "Луна: запуск победного сценария отклонён у " + iso3 + ": " + reason);
                    if (!engine.State.Mission.Success)
                        continue;
                    Assert(engine.State.CompletedGoalCount() == 3, "Луна: подготовленные цели не рассчитаны у " + iso3 + ".");
                    Assert(engine.State.IsFinished && engine.State.IsVictory && engine.State.EndingId == "ending_sovereign_vector",
                        "Луна: неверный суверенный финал у " + iso3 + ": " + engine.State.EndingId + ".");
                    verified = true;
                }
                Assert(verified, "Луна: не найден детерминированный успешный бросок для " + iso3 + ".");
            }
        }

        public static void SharedMissionVictory()
        {
            bool verified = false;
            for (int seed = 1; seed <= 256 && !verified; seed++)
            {
                CampaignEngine engine = PreparedVictoryEngine("RUS", seed);
                engine.State.SetFlag("lunar_independent", false);
                engine.State.SetFlag("lunar_shared", true);
                engine.State.SetFlag("lunar_equal_role", true);
                engine.State.CoalitionMembers.Clear();
                engine.State.CoalitionMembers.Add("RUS");
                engine.State.CoalitionMembers.Add("IND");
                string reason;
                Assert(engine.LaunchLunarMission(out reason), "Луна: совместный запуск отклонён: " + reason);
                if (!engine.State.Mission.Success)
                    continue;
                Assert(engine.State.IsVictory && engine.State.EndingId == "ending_shared_orbit",
                    "Луна: неверный совместный финал: " + engine.State.EndingId + ".");
                verified = true;
            }
            Assert(verified, "Луна: не найден детерминированный успешный совместный запуск.");
        }

        public static void FailedMissionEndsCampaign()
        {
            bool verified = false;
            for (int seed = 1; seed <= 512 && !verified; seed++)
            {
                CampaignEngine engine = PreparedMissionEngine(seed);
                string reason;
                Assert(engine.LaunchLunarMission(out reason), "Луна: запуск сценария неудачи отклонён: " + reason);
                if (engine.State.Mission.Success)
                    continue;
                Assert(engine.State.Mission.Attempted && !engine.State.IsVictory && engine.State.EndingId == "ending_failed_launch",
                    "Луна: неудачный бросок должен завершать кампанию поражением.");
                Assert(!engine.CanLaunchLunarMission(out reason), "Луна: повторный запуск после результата должен быть запрещён.");
                verified = true;
            }
            Assert(verified, "Луна: не найден детерминированный неуспешный бросок.");
        }

        public static void SuccessfulMissionCanFailRequirements()
        {
            bool verified = false;
            for (int seed = 1; seed <= 256 && !verified; seed++)
            {
                CampaignEngine engine = PreparedMissionEngine(seed);
                engine.State.GetPlayer().Energy = 0;
                string reason;
                Assert(engine.LaunchLunarMission(out reason), "Луна: запуск проверки страновых требований отклонён: " + reason);
                if (!engine.State.Mission.Success)
                    continue;
                Assert(engine.State.IsFinished && !engine.State.IsVictory && engine.State.EndingId == "ending_survival_without_vector",
                    "Луна: технический успех без страновых условий не должен давать победу.");
                verified = true;
            }
            Assert(verified, "Луна: не найден успешный бросок для проверки страновых требований.");
        }

        public static void ImmediateFailuresAndDebtRecovery()
        {
            CampaignEngine internalFailure = new CampaignEngine();
            internalFailure.StartNew("RUS", 81);
            internalFailure.State.PendingEventIds.Clear();
            internalFailure.State.GetPlayer().Legitimacy = 0;
            Assert(internalFailure.PerformEconomicAction("industry"), "Поражение: проверка внутреннего разрыва не выполнена.");
            Assert(internalFailure.State.IsFinished && internalFailure.State.EndingId == "ending_internal_fracture",
                "Поражение: нулевой мандат должен давать внутренний финал.");

            CampaignEngine escalationFailure = new CampaignEngine();
            escalationFailure.StartNew("USA", 82);
            escalationFailure.State.PendingEventIds.Clear();
            escalationFailure.State.GlobalTension = 100;
            Assert(escalationFailure.PerformEconomicAction("industry"), "Поражение: проверка эскалации не выполнена.");
            Assert(escalationFailure.State.IsFinished && escalationFailure.State.EndingId == "ending_global_escalation",
                "Поражение: напряжение 100 должно давать финал эскалации.");

            CampaignEngine debtFailure = new CampaignEngine();
            debtFailure.StartNew("BRA", 83);
            debtFailure.State.PendingEventIds.Clear();
            debtFailure.State.GetPlayer().Treasury = 0;
            debtFailure.State.GetPlayer().Industry = 0;
            Assert(debtFailure.AdvanceMonth(), "Долг: первый критический месяц не обработан.");
            Assert(!debtFailure.State.IsFinished && debtFailure.State.DebtCrisisMonths == 1,
                "Долг: первый критический месяц не должен завершать кампанию.");
            Assert(debtFailure.AdvanceMonth(), "Долг: второй критический месяц не обработан.");
            Assert(debtFailure.State.IsFinished && debtFailure.State.EndingId == "ending_debt_crisis",
                "Долг: второй критический месяц должен завершать кампанию.");

            CampaignEngine recovery = new CampaignEngine();
            recovery.StartNew("BRA", 84);
            recovery.State.PendingEventIds.Clear();
            recovery.State.GetPlayer().Treasury = 5;
            recovery.State.GetPlayer().Industry = 100;
            recovery.State.DebtCrisisMonths = 1;
            Assert(recovery.AdvanceMonth(), "Долг: месяц восстановления не обработан.");
            Assert(!recovery.State.IsFinished && recovery.State.GetPlayer().Treasury == 8 && recovery.State.DebtCrisisMonths == 0,
                "Долг: доход должен выводить бюджет из критической зоны и сбрасывать счётчик.");
        }

        public static void DeadlineFailure()
        {
            CampaignEngine engine = new CampaignEngine();
            engine.StartNew("BRA", 8);
            engine.State.Month = 24;
            engine.State.Act = 8;
            engine.State.PendingEventIds.Clear();
            Assert(engine.AdvanceMonth(), "Срок: переход к итогу не выполнен.");
            Assert(engine.State.IsFinished && !engine.State.IsVictory, "Срок: отсутствие лунного успеха должно завершаться поражением.");
        }

        public static void DifficultyStartAndMonthlyIncome()
        {
            CampaignEngine compatibility = new CampaignEngine();
            CampaignState compatibilityState = compatibility.StartNew("RUS", 500);
            Assert(compatibilityState.DifficultyId == "Normal" && compatibilityState.EmergencyReserveRemaining == 18,
                "Сложность: StartNew(iso3, seed) должен сохранять Normal.");

            for (int i = 0; i < DifficultyCatalog.All.Count; i++)
            {
                DifficultyDefinition difficulty = DifficultyCatalog.All[i];
                CampaignEngine engine = new CampaignEngine();
                CampaignState state = engine.StartNew("RUS", 501 + i, difficulty.Id);
                CountryDefinition baseline = CountryCatalog.Get("RUS");
                Assert(state.DifficultyId == difficulty.Id.ToString(), "Сложность: ID не сохранён при старте.");
                Assert(state.EmergencyReserveRemaining == difficulty.Modifiers.EmergencyReserveAmount,
                    "Сложность: неверный стартовый остаток резерва.");
                Assert(state.GetPlayer().Treasury == difficulty.Modifiers.GetStartingTreasury(baseline.Treasury),
                    "Сложность: неверная стартовая казна игрока.");
                Assert(state.GetPlayer().Legitimacy == baseline.Legitimacy && state.GetPlayer().Industry == baseline.Industry &&
                    state.GetPlayer().Research == baseline.Research, "Сложность: изменён не только бюджет стартового архетипа.");
                for (int countryIndex = 0; countryIndex < state.Countries.Count; countryIndex++)
                {
                    CountryState country = state.Countries[countryIndex];
                    if (country.Iso3 != state.PlayerIso3)
                        Assert(country.Treasury == CountryCatalog.Get(country.Iso3).Treasury,
                            "Сложность: стартовая казна ИИ должна оставаться базовой.");
                }

                ResolveActOne(engine, "priority_stability");
                int before = state.GetPlayer().Treasury;
                int baseIncome = 1 + state.GetPlayer().Industry / 50;
                Assert(engine.AdvanceMonth(), "Сложность: доходный переход не выполнен.");
                Assert(state.GetPlayer().Treasury == before + difficulty.Modifiers.GetMonthlyIncome(baseIncome),
                    "Сложность: доход игрока не рассчитан через GetMonthlyIncome.");
            }
        }

        public static void EmergencyReserveIsExplicitAndSingleUse()
        {
            CampaignEngine engine = new CampaignEngine();
            engine.StartNew("RUS", 610, DifficultyId.Easy);
            engine.State.GetPlayer().Treasury = 10;
            int notifications = 0;
            int reserveLogs = 0;
            engine.StateChanged += delegate { notifications++; };
            engine.LogAdded += delegate(LogEntry entry) { if (entry.Category == "Резерв") reserveLogs++; };

            string reason;
            Assert(engine.UseEmergencyReserve(out reason), "Резерв: первое явное использование отклонено: " + reason);
            Assert(engine.State.GetPlayer().Treasury == 34 && engine.State.EmergencyReserveRemaining == 0,
                "Резерв: остаток должен быть переведён один раз и обнулён.");
            Assert(notifications == 1 && reserveLogs == 1, "Резерв: нужны StateChanged и запись журнала.");

            int treasury = engine.State.GetPlayer().Treasury;
            Assert(!engine.UseEmergencyReserve(out reason) && !string.IsNullOrEmpty(reason),
                "Резерв: повторное использование нулевого остатка должно быть запрещено.");
            Assert(engine.State.GetPlayer().Treasury == treasury && notifications == 1,
                "Резерв: отклонённая команда не должна менять состояние.");
            engine.State.EmergencyReserveRemaining = -1;
            Assert(!engine.UseEmergencyReserve(out reason), "Резерв: отрицательный остаток должен быть запрещён.");

            engine.State.EmergencyReserveRemaining = 5;
            engine.State.GetPlayer().Treasury = 100;
            Assert(!engine.UseEmergencyReserve(out reason) && engine.State.EmergencyReserveRemaining == 5,
                "Резерв: заполненная казна не должна молча уничтожать остаток.");
        }

        public static void DifficultyLunarModifiers()
        {
            CampaignEngine normal = PreparedMissionEngine(700, DifficultyId.Normal);
            CampaignEngine easy = PreparedMissionEngine(700, DifficultyId.Easy);
            CampaignEngine hard = PreparedMissionEngine(700, DifficultyId.Hard);
            CampaignEngine[] engines = { normal, easy, hard };
            for (int i = 0; i < engines.Length; i++)
            {
                engines[i].State.LunarReadiness = 40;
                engines[i].State.GetPlayer().Industry = 45;
                engines[i].State.GetPlayer().Research = 45;
            }
            int baseline = normal.GetLunarReliability();
            Assert(easy.GetLunarReliability() == DifficultyCatalog.Get(DifficultyId.Easy).Modifiers.ApplyLunarReliability(baseline),
                "Луна: Easy должен применять модификатор надёжности после базовой формулы.");
            Assert(hard.GetLunarReliability() == DifficultyCatalog.Get(DifficultyId.Hard).Modifiers.ApplyLunarReliability(baseline),
                "Луна: Hard должен применять модификатор надёжности после базовой формулы.");

            string reason;
            easy.State.LunarReadiness = 34;
            Assert(!easy.CanLaunchLunarMission(out reason), "Луна: Easy должен соблюдать порог готовности 35.");
            easy.State.LunarReadiness = 35;
            easy.State.GetPlayer().Industry = 39;
            Assert(!easy.CanLaunchLunarMission(out reason), "Луна: Easy должен соблюдать порог производства 40.");
            easy.State.GetPlayer().Industry = 40;
            easy.State.GetPlayer().Research = 39;
            Assert(!easy.CanLaunchLunarMission(out reason), "Луна: Easy должен соблюдать порог исследований 40.");
            easy.State.GetPlayer().Research = 40;
            Assert(easy.CanLaunchLunarMission(out reason), "Луна: пороги Easy должны допускать подготовленный запуск: " + reason);

            hard.State.LunarReadiness = 44;
            Assert(!hard.CanLaunchLunarMission(out reason), "Луна: Hard должен повышать порог готовности до 45.");
            hard.State.LunarReadiness = 45;
            hard.State.GetPlayer().Industry = 44;
            Assert(!hard.CanLaunchLunarMission(out reason), "Луна: Hard должен сохранять порог производства 45.");
            hard.State.GetPlayer().Industry = 45;
            hard.State.GetPlayer().Research = 44;
            Assert(!hard.CanLaunchLunarMission(out reason), "Луна: Hard должен сохранять порог исследований 45.");
            hard.State.GetPlayer().Research = 45;
            Assert(hard.CanLaunchLunarMission(out reason), "Луна: Hard должен сохранять доступ к запуску: " + reason);
        }

        public static void DifficultyAiPaceAndDeterminism()
        {
            CampaignEngine easy = new CampaignEngine();
            easy.StartNew("RUS", 810, DifficultyId.Easy);
            ResolveActOne(easy, "priority_stability");
            int easyActions = 0;
            easy.LogAdded += delegate(LogEntry entry) { if (entry.Category == "Ход страны") easyActions++; };
            Assert(easy.AdvanceMonth() && easyActions == 7, "ИИ Easy: в чётный месяц должны быть семь основных ходов.");
            Assert(easy.AdvanceMonth() && easyActions == 7, "ИИ Easy: в нечётный месяц основной ход должен пропускаться.");
            for (int i = 0; i < easy.State.Countries.Count; i++)
            {
                CountryState country = easy.State.Countries[i];
                if (country.Iso3 != easy.State.PlayerIso3)
                    Assert(country.LastAiActionMonth == 2, "ИИ Easy: LastAiActionMonth не должен меняться без хода.");
            }

            CampaignEngine normal = new CampaignEngine();
            normal.StartNew("RUS", 811, DifficultyId.Normal);
            ResolveActOne(normal, "priority_stability");
            int normalActions = 0;
            normal.LogAdded += delegate(LogEntry entry) { if (entry.Category == "Ход страны") normalActions++; };
            Assert(normal.AdvanceMonth() && normalActions == 7, "ИИ Normal: месяц 2 должен сохранять основные ходы.");
            Assert(normal.AdvanceMonth() && normalActions == 14, "ИИ Normal: месяц 3 должен сохранять основные ходы.");

            CampaignEngine hard = new CampaignEngine();
            hard.StartNew("RUS", 812, DifficultyId.Hard);
            ResolveActOne(hard, "priority_stability");
            while (hard.State.Month < 5)
            {
                ResolvePendingSafely(hard);
                Assert(hard.AdvanceMonth(), "ИИ Hard: подготовка месяца 6 не выполнена.");
            }
            ResolvePendingSafely(hard);
            for (int i = 0; i < hard.State.Countries.Count; i++)
            {
                CountryState country = hard.State.Countries[i];
                if (country.Iso3 != hard.State.PlayerIso3)
                {
                    country.Treasury = 0;
                    country.Cohesion = 20;
                    country.Legitimacy = 20;
                    country.Energy = 20;
                }
            }
            int hardActions = 0;
            int hardReserveActions = 0;
            hard.LogAdded += delegate(LogEntry entry)
            {
                if (entry.Category == "Ход страны")
                {
                    hardActions++;
                    if (entry.Text.Contains("консолидирует резерв"))
                        hardReserveActions++;
                }
            };
            Assert(hard.AdvanceMonth() && hard.State.Month == 6 && hardActions == 14,
                "ИИ Hard: в месяц 6 должно быть основное и бонусное экономическое решение для каждой страны.");
            Assert(hardReserveActions == 14, "ИИ Hard: аварийный приоритет резерва не должен ослабляться бонусом или качеством.");

            CampaignEngine left = new CampaignEngine();
            CampaignEngine right = new CampaignEngine();
            left.StartNew("RUS", 813, DifficultyId.Normal);
            right.StartNew("RUS", 813, DifficultyId.Normal);
            ResolveActOne(left, "priority_stability");
            ResolveActOne(right, "priority_stability");
            Assert(left.AdvanceMonth() && right.AdvanceMonth(), "ИИ: детерминированный переход не выполнен.");
            Assert(JsonUtility.ToJson(left.State) == JsonUtility.ToJson(right.State),
                "ИИ: stable-key качество должно воспроизводить полное состояние.");
        }

        public static void CrisisPenaltiesAreScaledBeforeRollAndScheduling()
        {
            for (int i = 0; i < DifficultyCatalog.All.Count; i++)
            {
                DifficultyDefinition difficulty = DifficultyCatalog.All[i];
                CampaignEngine immediate = new CampaignEngine();
                immediate.StartNew("RUS", 900 + i, difficulty.Id);
                ResolveActOne(immediate, "priority_stability");
                AdvanceToAct(immediate, 2);
                immediate.State.GetPlayer().Legitimacy = 50;
                immediate.State.GetPlayer().Industry = 50;
                int treasury = immediate.State.GetPlayer().Treasury;
                Assert(immediate.ApplyChoice("rus_temporary_priority"), "Кризис: immediate решение отклонено.");
                Assert(immediate.State.GetPlayer().Legitimacy == 50 + difficulty.Modifiers.ScaleCrisisStatPenalty(-8),
                    "Кризис: immediate штраф мандата масштабирован неверно.");
                Assert(immediate.State.GetPlayer().Industry == 60 && immediate.State.GetPlayer().Treasury == treasury,
                    "Кризис: положительные эффекты и казна не должны масштабироваться.");

                CampaignEngine delayed = new CampaignEngine();
                delayed.StartNew("RUS", 920 + i, difficulty.Id);
                delayed.State.PendingEventIds.Clear();
                delayed.State.PendingEventIds.Add("evt_act03_budget");
                delayed.State.GetPlayer().Treasury = 100;
                delayed.State.GetPlayer().Cohesion = 50;
                EventDefinition delayedEvent = delayed.TryGetCurrentEvent();
                ChoiceDefinition delayedChoice = null;
                for (int choiceIndex = 0; choiceIndex < delayedEvent.Choices.Count; choiceIndex++)
                    if (delayedEvent.Choices[choiceIndex].Id == "budget_external") delayedChoice = delayedEvent.Choices[choiceIndex];
                Assert(delayedChoice != null, "Кризис: delayed тестовый вариант не найден.");
                // В каталоге здесь фиксированные −3 с задержкой; для проверки порядка
                // масштабирования и броска подставляем отдельный отложенный диапазон.
                Effect catalogEffect = delayedChoice.Effects[2];
                delayedChoice.Effects[2] = ContentUtility.Range("country.cohesion", -3, 3, "uniform", 3);
                bool delayedApplied = delayed.ApplyChoice("budget_external");
                delayedChoice.Effects[2] = catalogEffect;
                Assert(delayedApplied, "Кризис: delayed решение отклонено.");
                Assert(delayed.State.ScheduledEffects.Count == 1, "Кризис: delayed эффект не поставлен в расписание.");
                ScheduledEffect scheduled = delayed.State.ScheduledEffects[0];
                int scaledMinimum = difficulty.Modifiers.ScaleCrisisStatPenalty(-3);
                Assert(scheduled.Effect.Min >= scaledMinimum && scheduled.Effect.Min <= 3,
                    "Кризис: диапазон должен масштабироваться до RollEffect.");
                bool scaledRangeLogged = false;
                for (int logIndex = 0; logIndex < delayed.State.Log.Count; logIndex++)
                {
                    LogEntry entry = delayed.State.Log[logIndex];
                    if (entry.Category == "Бросок" && entry.Text.Contains("диапазон " + scaledMinimum + "…+3"))
                        scaledRangeLogged = true;
                }
                Assert(scaledRangeLogged, "Кризис: журнал должен показывать пересчитанный диапазон до броска.");

                ChoiceDefinition originalChoice = null;
                EventDefinition originalEvent = EventCatalog.Find("evt_act03_budget", "RUS");
                for (int choiceIndex = 0; choiceIndex < originalEvent.Choices.Count; choiceIndex++)
                    if (originalEvent.Choices[choiceIndex].Id == "budget_external")
                        originalChoice = originalEvent.Choices[choiceIndex];
                Assert(originalChoice.Effects[2].Min == -3 && originalChoice.Effects[2].Max == -3 &&
                    originalChoice.Effects[2].DelayMonths == 3,
                    "Кризис: тестовый диапазон не должен изменять исходный фиксированный эффект каталога.");

                int rolled = scheduled.Effect.Min;
                int dueMonth = scheduled.DueMonth;
                while (delayed.State.Month < dueMonth)
                {
                    delayed.State.PendingEventIds.Clear();
                    int before = delayed.State.GetPlayer().Cohesion;
                    Assert(delayed.AdvanceMonth(), "Кризис: delayed переход не выполнен.");
                    if (delayed.State.Month == dueMonth)
                        Assert(delayed.State.GetPlayer().Cohesion == before + rolled,
                            "Кризис: в расписании должен храниться уже масштабированный бросок.");
                }
            }

            CampaignEngine money = new CampaignEngine();
            money.StartNew("RUS", 940, DifficultyId.Hard);
            int startingTreasury = money.State.GetPlayer().Treasury;
            Assert(money.ApplyChoice("advisor_internal") && money.ApplyChoice("priority_influence"),
                "Кризис: проверка денежного исключения не выполнена.");
            Assert(money.State.GetPlayer().Treasury == startingTreasury - 3,
                "Кризис: country.treasury не должен масштабироваться.");
        }

        public static void DifficultyPreviewUsesScaledEffects()
        {
            for (int i = 0; i < DifficultyCatalog.All.Count; i++)
            {
                DifficultyDefinition difficulty = DifficultyCatalog.All[i];
                CampaignEngine engine = new CampaignEngine();
                engine.StartNew("RUS", 960 + i, difficulty.Id);
                engine.State.PendingEventIds.Clear();
                engine.State.PendingEventIds.Add("evt_act03_budget");
                EventDefinition current = engine.TryGetCurrentEvent();
                ChoiceDefinition choice = null;
                for (int choiceIndex = 0; choiceIndex < current.Choices.Count; choiceIndex++)
                    if (current.Choices[choiceIndex].Id == "budget_external") choice = current.Choices[choiceIndex];
                Assert(choice != null, "Preview: тестовый вариант не найден.");
                Effect catalogEffect = choice.Effects[2];
                choice.Effects[2] = ContentUtility.Range("country.cohesion", -3, 3, "uniform", 3);
                int rngStateBeforePreview = engine.State.RngState;
                string preview = engine.GetChoicePreview(choice);
                choice.Effects[2] = catalogEffect;
                int scaled = difficulty.Modifiers.ScaleCrisisStatPenalty(-3);
                Assert(preview.Contains(choice.Preview), "Preview: исходное описание потеряно.");
                if (scaled == -3)
                    Assert(preview == choice.Preview,
                        "Preview: Normal без изменения эффекта не должен дублировать диапазон.");
                else
                    Assert(preview.Contains("С учётом сложности") && preview.Contains(scaled + "…+3"),
                        "Preview: не показан фактически изменённый диапазон сложности.");
                Assert(current.Choices.Count > 0 && engine.State.RngState == rngStateBeforePreview,
                    "Preview: не должен менять решения или состояние RNG скрытыми бросками.");
            }
        }

        public static void ModuleDeltaRejectsMissingTarget()
        {
            CampaignEngine engine = new CampaignEngine();
            engine.StartNew("RUS", 980);
            string reason;
            Assert(!engine.ApplyModuleDelta("test", "missing-target", null, 1, out reason) &&
                !string.IsNullOrEmpty(reason), "Modules: null target должен безопасно отклоняться.");
            Assert(!engine.ApplyModuleDelta("test", "missing-target", string.Empty, 1, out reason) &&
                !string.IsNullOrEmpty(reason), "Modules: пустой target должен безопасно отклоняться.");
        }

        public static void LegacyAndDifficultyJsonRoundTrip()
        {
            CampaignEngine current = new CampaignEngine();
            current.StartNew("JPN", 1001, DifficultyId.Hard);
            string reserveReason;
            Assert(current.UseEmergencyReserve(out reserveReason), "JSON: подготовка израсходованного резерва не выполнена.");
            string currentJson = JsonUtility.ToJson(current.State, true);
            CampaignState currentCopy = JsonUtility.FromJson<CampaignState>(currentJson);
            CampaignEngine currentLoaded = new CampaignEngine();
            string reason;
            Assert(currentLoaded.Load(currentCopy, out reason), "JSON: новый save отклонён: " + reason);
            Assert(currentLoaded.State.DifficultyId == "Hard" && currentLoaded.State.EmergencyReserveRemaining == 0,
                "JSON: round-trip не должен восполнять израсходованный резерв.");

            CampaignEngine legacySource = new CampaignEngine();
            legacySource.StartNew("BRA", 1002);
            string legacyJson = JsonUtility.ToJson(legacySource.State, true);
            legacyJson = Regex.Replace(legacyJson,
                "^[ \\t]*\"(?:DifficultyId|EmergencyReserveRemaining)\"[^\\r\\n]*\\r?\\n",
                string.Empty, RegexOptions.Multiline);
            Assert(!legacyJson.Contains("\"DifficultyId\"") && !legacyJson.Contains("\"EmergencyReserveRemaining\""),
                "JSON: не удалось подготовить legacy save v1.");
            CampaignState legacyCopy = JsonUtility.FromJson<CampaignState>(legacyJson);
            CampaignEngine legacyLoaded = new CampaignEngine();
            Assert(legacyLoaded.Load(legacyCopy, out reason), "JSON: legacy save v1 отклонён: " + reason);
            Assert(legacyLoaded.State.SaveVersion == 1 && legacyLoaded.State.DifficultyId == "Normal" &&
                legacyLoaded.State.EmergencyReserveRemaining == 18,
                "JSON: legacy save v1 должен получить Normal и полный Normal-резерв.");

            CampaignState normalizedCopy = JsonUtility.FromJson<CampaignState>(currentJson);
            normalizedCopy.DifficultyId = "hArD";
            normalizedCopy.EmergencyReserveRemaining = 999;
            CampaignEngine normalized = new CampaignEngine();
            Assert(normalized.Load(normalizedCopy, out reason), "JSON: нормализуемый save отклонён: " + reason);
            Assert(normalized.State.DifficultyId == "Hard" && normalized.State.EmergencyReserveRemaining == 15,
                "JSON: строка сложности и верхняя граница резерва должны нормализоваться.");
        }

        private static void ResolvePendingSafely(CampaignEngine engine)
        {
            int guard = 0;
            EventDefinition current;
            while (engine.TryGetCurrentEvent(out current) && guard++ < 16)
            {
                ChoiceDefinition safe = FindSafeFreeChoice(engine);
                Assert(safe != null, "Событие: нет безопасного варианта " + current.Id + ".");
                Assert(engine.ApplyChoice(safe.Id), "Событие: безопасный вариант отклонён " + current.Id + ".");
            }
            Assert(!engine.TryGetCurrentEvent(out current), "Событие: очередь не разрешена.");
        }

        private static void PrepareAdverseState(CampaignState state)
        {
            state.GlobalTension = 99;
            state.AiRace = 100;
            state.LunarReadiness = 0;
            state.DebtCrisisMonths = 0;
            state.Flags.Clear();
            state.CoalitionId = string.Empty;
            state.CoalitionMembers.Clear();
            state.Mission = new MissionResult();
            CountryState player = state.GetPlayer();
            player.Treasury = 0;
            player.Legitimacy = 1;
            player.Cohesion = 1;
            player.Industry = 0;
            player.Energy = 0;
            player.Research = 0;
            player.Defense = 0;
            player.Influence = 0;
            player.LunarProgram = 0;
        }

        private static ChoiceDefinition FindSafeFreeChoice(CampaignEngine engine)
        {
            EventDefinition current;
            if (!engine.TryGetCurrentEvent(out current))
                return null;
            for (int i = 0; i < current.Choices.Count; i++)
            {
                ChoiceDefinition choice = current.Choices[i];
                if (choice.Requirements.Count != 0 || ImmediateTreasuryCost(choice) != 0)
                    continue;
                if (IsImmediatelySafe(engine, choice))
                    return choice;
            }
            return null;
        }

        private static bool IsImmediatelySafe(CampaignEngine engine, ChoiceDefinition choice)
        {
            string reason;
            if (!engine.CanAfford(choice, out reason))
                return false;
            CountryState player = engine.State.GetPlayer();
            int legitimacy = player.Legitimacy;
            int cohesion = player.Cohesion;
            int tension = engine.State.GlobalTension;
            for (int i = 0; i < choice.Effects.Count; i++)
            {
                Effect effect = choice.Effects[i];
                if (effect.DelayMonths != 0)
                    continue;
                if (effect.Target == "country.legitimacy")
                    legitimacy = effect.Operation == "set" ? effect.Min : legitimacy + effect.Min;
                else if (effect.Target == "country.cohesion")
                    cohesion = effect.Operation == "set" ? effect.Min : cohesion + effect.Min;
                else if (effect.Target == "run.global_tension")
                    tension = effect.Operation == "set" ? effect.Min : tension + effect.Min;
            }
            return legitimacy > 0 && cohesion > 0 && tension < 100;
        }

        private static int ImmediateTreasuryCost(ChoiceDefinition choice)
        {
            int cost = 0;
            for (int i = 0; i < choice.Effects.Count; i++)
            {
                Effect effect = choice.Effects[i];
                if (effect.DelayMonths == 0 && effect.Target == "country.treasury" && effect.Operation == "add" && effect.Min < 0)
                    cost -= effect.Min;
            }
            return cost;
        }

        private static CampaignEngine PreparedVictoryEngine(string iso3, int seed)
        {
            CampaignEngine engine = new CampaignEngine();
            engine.StartNew(iso3, seed);
            engine.State.Month = 22;
            engine.State.Act = 8;
            engine.State.PendingEventIds.Clear();
            engine.State.GlobalTension = 0;
            engine.State.LunarReadiness = 100;
            CountryState player = engine.State.GetPlayer();
            player.Treasury = 100;
            player.Legitimacy = 100;
            player.Cohesion = 100;
            player.Industry = 100;
            player.Energy = 100;
            player.Research = 100;
            player.Defense = 100;
            player.Influence = 100;
            player.LunarProgram = 100;
            engine.State.SetFlag("lunar_independent", true);
            engine.State.SetFlag("own_lunar_module", true);
            engine.State.SetFlag("own_lunar_architecture", true);
            engine.State.SetFlag("lunar_leader", true);
            engine.State.SetFlag("strategic_autonomy", true);
            engine.State.SetFlag("scientific_credit", true);
            engine.State.SetFlag("ai_safety_verified", true);
            engine.State.SetFlag("ai_governance", true);
            engine.State.SetFlag("trade_compact", true);
            if (iso3 == "IND" || iso3 == "BRA")
            {
                engine.State.SetFlag("tech_agreement_USA", true);
                engine.State.SetFlag("tech_agreement_CHN", true);
            }
            engine.State.CoalitionMembers.Clear();
            engine.State.CoalitionMembers.Add("RUS");
            engine.State.CoalitionMembers.Add("USA");
            engine.State.CoalitionMembers.Add("CHN");
            return engine;
        }

        private static CampaignEngine PreparedMissionEngine(int seed)
        {
            return PreparedMissionEngine(seed, DifficultyId.Normal);
        }

        private static CampaignEngine PreparedMissionEngine(int seed, DifficultyId difficultyId)
        {
            CampaignEngine engine = new CampaignEngine();
            engine.StartNew("RUS", seed, difficultyId);
            engine.State.Month = 22;
            engine.State.Act = 8;
            engine.State.PendingEventIds.Clear();
            engine.State.LunarReadiness = 85;
            CountryState player = engine.State.GetPlayer();
            player.Treasury = 100;
            player.Industry = 85;
            player.Research = 85;
            player.Energy = 85;
            player.Cohesion = 85;
            player.Legitimacy = 85;
            engine.State.SetFlag("lunar_independent", true);
            engine.State.SetFlag("own_lunar_module", true);
            engine.State.SetFlag("ai_safety_verified", true);
            return engine;
        }

        private static void ResolveActOne(CampaignEngine engine, string priority)
        {
            Assert(engine.ApplyChoice("advisor_internal"), "Акт 1: советник не выбран.");
            Assert(engine.ApplyChoice(priority), "Акт 1: приоритет не выбран.");
        }

        private static void AdvanceToAct(CampaignEngine engine, int act)
        {
            int guard = 0;
            while (engine.State.Act < act && guard++ < 24)
            {
                if (engine.State.PendingEventIds.Count > 0)
                    Assert(false, "Тик: неожиданное неразрешённое событие.");
                Assert(engine.AdvanceMonth(), "Тик: переход к нужному акту не выполнен.");
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
