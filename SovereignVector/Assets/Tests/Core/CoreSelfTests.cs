using System;
using SovereignVector.Core;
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
            DeterministicChoices();
            AiAndDelayedEffects();
            JsonRoundTrip();
            DeterministicMission();
            DeadlineFailure();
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

        private static CampaignEngine PreparedMissionEngine(int seed)
        {
            CampaignEngine engine = new CampaignEngine();
            engine.StartNew("RUS", seed);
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
