using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using SovereignVector.Orbital;

namespace SovereignVector.OrbitalTests
{
    // Автономные тесты pure-C#: Unity Test Framework не требуется; RunAll можно вызвать и из Editor QA.
    public static class OrbitalSelfTests
    {
        public static int RunAll()
        {
            Action[] tests =
            {
                StartLayoutAndCatalog,
                DirectiveLimitsAndSafeFallback,
                TwentyFourMonthPass,
                KeyedRollDeterminism,
                PeacefulReferencePathAndLastWindow,
                SlotsAndDisposal,
                CleanupCoordinationAndBoundedClosure,
                ObservatoryQueueAndBufferedScience,
                RoverBufferAndSafeRecharge,
                AsteroidWorkflowAndSafeDecline,
                CounterspaceMandateAndProtectedAssets,
                ServiceFloors,
                JsonRoundTripWithoutReplay,
                SeededBoundarySoak1000
            };
            for (int i = 0; i < tests.Length; i++) tests[i]();
            return tests.Length;
        }

        public static void StartLayoutAndCatalog()
        {
            OrbitalEngine engine = new OrbitalEngine();
            OrbitalState state = engine.StartNew("rus", 42);
            Assert(state.PlayerIso3 == "RUS" && state.Factions.Count == 2, "Старт: нормализация ISO3 и две стороны.");
            Assert(state.Layers.Count == 9 && state.Assets.Count == 24, "Старт: девять слоёв и GAME-наборы 2×11 плюс Hubble/JWST.");
            Assert(state.GetLayer("leo").CapacityPerFaction == 6 && state.GetLayer("meo").CapacityPerFaction == 4, "Старт: ёмкости LEO/MEO.");
            Assert(state.GetLayer("heo").CapacityPerFaction == 2 && state.GetLayer("geo").CapacityPerFaction == 3, "Старт: ёмкости HEO/GEO.");
            Assert(state.GetLayer("cislunar").CapacityPerFaction == 2 && state.GetLayer("deep_space").Id == "deep_space", "Старт: cislunar/deep.");
            Assert(state.GetAsset("hubble").LayerId == "leo" && state.GetAsset("hubble").ProtectedScienceAsset, "Hubble: защищённый нейтральный актив LEO.");
            Assert(state.GetAsset("jwst").LayerId == "sel2" && !state.GetLayer("sel2").DebrisModel, "JWST: SEL2 вне земного мусорного контура.");
            Assert(!state.GetAsset("hubble").UsesNationalSlot && !state.GetAsset("jwst").UsesNationalSlot, "Нейтральная наука не занимает национальные слоты.");
            Assert(!state.GetLayer("atmosphere").UsesOrbitalSlot && state.GetAsset("rus_uav_wing_1").ClassId == "uav_wing", "БПЛА не расходуют орбитальный слот.");
            Assert(state.GetAsteroid("SV-26A").IsFictional && state.GetAsteroid("SV-26A").Status == "detection", "SV-26A вымышлен и начинается с detection.");
            Assert(engine.GetActions().Count >= 25 && FindAction(engine, "pass").IsAvailable, "Каталог: pass всегда доступен.");
            Assert(FindAction(engine, "weaponize_asteroid") == null && FindAction(engine, "redirect_asteroid") == null, "Запрещённых команд weaponize/redirect нет.");
            Assert(engine.LaunchPreview().BlockingReasons.Count > 0 && engine.State.RngJournal.Count == 0, "Preview не делает скрытых роллов.");
        }

        public static void DirectiveLimitsAndSafeFallback()
        {
            OrbitalEngine engine = new OrbitalEngine();
            engine.StartNew("USA", 7);
            OrbitalActionResult first = engine.ExecuteAction(new OrbitalActionRequest
            {
                CommandId = "once", ActionId = "develop_program", ExpectedRevision = engine.State.Revision
            });
            Assert(first.Accepted, "Команда: первая директива принята.");
            int revision = engine.State.Revision;
            int pending = engine.State.PendingCommands.Count;
            OrbitalActionResult duplicate = engine.ExecuteAction(new OrbitalActionRequest
            {
                CommandId = "once", ActionId = "develop_program", ExpectedRevision = engine.State.Revision
            });
            Assert(duplicate.Accepted && duplicate.Duplicate && engine.State.Revision == revision && engine.State.PendingCommands.Count == pending,
                "Команда: повтор command_id идемпотентен без изменения state.");
            Assert(engine.ExecuteAction("develop_program").Accepted && engine.ExecuteAction("develop_program").Accepted, "Команда: три директивы доступны.");
            Assert(!engine.ExecuteAction("develop_program").Accepted, "Команда: четвёртая директива отклонена.");
            Assert(engine.ExecuteAction("open_catalog").Accepted && engine.ExecuteAction("pass").Accepted, "Команда: нулевые open_catalog/pass не требуют директивы.");
            Assert(!engine.ExecuteAction(new OrbitalActionRequest { ActionId = "pass", ExpectedRevision = engine.State.Revision - 1 }).Accepted,
                "Команда: stale expected_revision отклонён.");
            string cancelReason;
            Assert(engine.CancelAction("once", out cancelReason), "Команда: неподтверждённую директиву можно отменить.");

            OrbitalEngine empty = new OrbitalEngine();
            empty.StartNew("BRA", 8);
            empty.State.GetPlayerForTest().TreasuryCu = 0;
            Assert(!empty.ExecuteAction("develop_program").Accepted, "Экономика: неоплаченная команда отклонена.");
            Assert(empty.ExecuteAction("open_catalog").Accepted && empty.ExecuteAction("emergency_funding").Accepted && empty.ExecuteAction("pass").Accepted,
                "Anti-softlock: при нулевой казне доступны бесплатные решения и pass.");
        }

        public static void TwentyFourMonthPass()
        {
            OrbitalEngine engine = new OrbitalEngine();
            engine.StartNew("JPN", 91);
            int guard = 0;
            while (!engine.State.IsFinished && guard++ < 25) engine.AdvanceMonth();
            Assert(guard == 24 && engine.State.Month == 24 && engine.State.IsFinished, "24 месяца: пустые планы всегда завершают срок ровно за 24 перехода.");
            Assert(!engine.State.IsVictory && engine.State.Reports.Count == 24, "24 месяца: отсутствие лунной науки — честное поражение по времени.");
            Assert(engine.State.GetPlayerForTest().TreasuryCu >= 0, "24 месяца: доход/содержание не создают долговой soft-lock.");
        }

        public static void KeyedRollDeterminism()
        {
            double a = OrbitalKeyedRoll.Roll(OrbitalRules.RulesetVersion, 123, 6, "resolution", "RUS", "mission", "moon_launch", 0);
            double b = OrbitalKeyedRoll.Roll(OrbitalRules.RulesetVersion, 123, 6, "resolution", "RUS", "mission", "moon_launch", 0);
            double c = OrbitalKeyedRoll.Roll(OrbitalRules.RulesetVersion, 123, 6, "resolution", "RUS", "mission", "moon_transit", 0);
            Assert(a == b && a >= 0 && a < 1 && a != c, "RNG: один ключ повторяется, другой roll_kind независим.");

            OrbitalEngine left = new OrbitalEngine();
            OrbitalEngine right = new OrbitalEngine();
            left.StartNew("CHN", 123);
            right.StartNew("CHN", 123);
            left.ExecuteAction("survey_layer", "leo");
            left.ExecuteAction("open_catalog");
            right.ExecuteAction("open_catalog");
            right.ExecuteAction("survey_layer", "leo");
            for (int i = 0; i < 12; i++) { left.AdvanceMonth(); right.AdvanceMonth(); }
            Assert(left.State.RngJournal.Count == right.State.RngJournal.Count, "RNG: порядок UI не меняет число роллов.");
            for (int i = 0; i < left.State.RngJournal.Count; i++)
                Assert(left.State.RngJournal[i].Key == right.State.RngJournal[i].Key && left.State.RngJournal[i].Value == right.State.RngJournal[i].Value,
                    "RNG: журналы совпадают при разном порядке планирования.");
        }

        public static void PeacefulReferencePathAndLastWindow()
        {
            OrbitalEngine successful = null;
            for (int seed = 1; seed <= 256 && successful == null; seed++)
            {
                OrbitalEngine candidate = new OrbitalEngine();
                candidate.StartNew("RUS", seed);
                RunReferencePathThroughArrival(candidate);
                if (candidate.State.GetPlayerForTest().Moon.ScienceComplete) successful = candidate;
            }
            Assert(successful != null, "Мирная линия: существует seed с успехом эталонной последовательности.");
            OrbitalFactionState player = successful.State.GetPlayerForTest();
            Assert(player.Moon.Tests == 2 && OrbitalRules.ResearchLevel(player, "reliability") == 2 && OrbitalRules.ResearchLevel(player, "autonomy") == 1,
                "Мирная линия: эталонные входы r2/a1/x2.");
            Assert(player.Rovers[0].Status == "active", "Мирная линия: ровер развёрнут при arrival.");
            double charged = 0;
            for (int i = 0; i < successful.State.CommandHistory.Count; i++) charged += successful.State.CommandHistory[i].CuCharged;
            Near(charged, 58, 0.0001, "Мирная линия: эталонная стоимость ровно 58 CU.");
            Assert(!HasAction(successful, "destructive_counterspace") && !HasAction(successful, "build_space_asset") && !HasAction(successful, "asteroid_resource_mission"),
                "Мирная линия: нет ASAT, новых спутников или добычи.");
            while (!successful.State.IsFinished) successful.AdvanceMonth();
            Assert(successful.State.IsVictory && successful.State.Month == 24, "Мирная линия: базовая победа без дополнительных орбитальных условий.");

            OrbitalEngine last = null;
            for (int seed = 1; seed <= 512 && last == null; seed++)
            {
                OrbitalEngine candidate = PreparedLastWindow(seed);
                OrbitalLaunchPreview preview = candidate.LaunchPreview();
                Near(preview.LaunchProbability, 0.915, 0.0001, "Preview: P_launch.");
                Near(preview.TransitProbability, 0.910, 0.0001, "Preview: P_transit.");
                Near(preview.ArrivalProbability, 0.805, 0.0001, "Preview: P_arrival.");
                Near(preview.MissionProbability, 0.6703, 0.001, "Preview: P_mission.");
                Assert(preview.CanLaunch && preview.ProtectedLastWindow, "Окно 22: готовая миссия легальна несмотря на закрытия.");
                Assert(candidate.ExecuteAction("launch_mission").Accepted, "Окно 22: команда принята.");
                candidate.AdvanceMonth(); // Разрешение запуска в месяце 22.
                candidate.AdvanceMonth(); // Перелёт в месяце 23.
                candidate.AdvanceMonth(); // Arrival и итоговая проверка в месяце 24.
                if (candidate.State.GetPlayerForTest().Moon.ScienceComplete) last = candidate;
            }
            Assert(last != null && last.State.IsFinished && last.State.Month == 24 && last.State.Reports.Count == 3,
                "Окно 22: запуск, перелёт и arrival/science_complete разрешены до victory evaluation месяца 24.");
        }

        public static void SlotsAndDisposal()
        {
            OrbitalEngine engine = new OrbitalEngine();
            engine.StartNew("RUS", 22);
            OrbitalFactionState player = engine.State.GetPlayerForTest();
            player.TreasuryCu = 100;
            player.Moon.LaunchVehicleInventory = 1;
            engine.AdvanceMonth();
            for (int i = 0; i < 4; i++)
                engine.State.Assets.Add(new OrbitalAssetState
                {
                    Id = "test_fill_" + i, OwnerId = "RUS", ClassId = "communications", LayerId = "leo",
                    SlotId = "test:leo:" + i, Status = "active", Readiness = 1, Integrity = 1
                });
            engine.State.Assets.Add(new OrbitalAssetState
            {
                Id = "test_ready", OwnerId = "RUS", ClassId = "communications", LayerId = "leo",
                Status = "ready", AvailableTick = 2, Readiness = 0.8, Integrity = 1, ServiceOutput = 0.25
            });
            Assert(!engine.ExecuteAction("launch_space_asset", "test_ready").Accepted, "Слоты: запуск в полный LEO отклонён.");
            Assert(engine.ExecuteAction("dispose_asset", "rus_leo_observation_1").Accepted, "Слоты: утилизация запланирована.");
            engine.AdvanceMonth();
            Assert(engine.State.GetAsset("rus_leo_observation_1").Status == "retired", "Слоты: утилизация выполнена.");
            Assert(!engine.ExecuteAction("launch_space_asset", "test_ready").Accepted, "Слоты: нечётный месяц отклонён.");
            engine.AdvanceMonth();
            Assert(engine.ExecuteAction("launch_space_asset", "test_ready").Accepted, "Слоты: после утилизации запуск доступен.");
            engine.AdvanceMonth();
            Assert(engine.State.GetAsset("test_ready").Status == "active" && !string.IsNullOrEmpty(engine.State.GetAsset("test_ready").SlotId),
                "Слоты: актив занимает ровно один слот.");
        }

        public static void CleanupCoordinationAndBoundedClosure()
        {
            OrbitalEngine engine = new OrbitalEngine();
            engine.StartNew("DEU", 55);
            OrbitalLayerState leo = engine.State.GetLayer("leo");
            leo.DebrisLoad = 80;
            double coordination = leo.Coordination;
            Assert(engine.ExecuteAction("debris_remediation", "leo").Accepted, "Очистка: не требует отдельного servicer.");
            Assert(engine.ExecuteAction("coordinate_catalog").Accepted && engine.ExecuteAction("open_catalog").Accepted, "Координация: действия доступны.");
            engine.AdvanceMonth();
            Assert(leo.DebrisLoad < 80 && leo.Coordination > coordination, "Среда: очистка снижает мусор, координация не стирает его напрямую.");

            OrbitalEngine closed = new OrbitalEngine();
            closed.StartNew("FRA", 56);
            OrbitalLayerState high = closed.State.GetLayer("leo");
            high.DebrisLoad = 100;
            high.Congestion = 100;
            high.Tracking = 0.15;
            high.Coordination = 0;
            closed.AdvanceMonth();
            Assert(high.IsClosed && high.ClosureTicksRemaining == 2, "Закрытие: начинается при risk >=0,85.");
            closed.AdvanceMonth();
            Assert(high.IsClosed && high.ClosureTicksRemaining == 1, "Закрытие: первый закрытый тик.");
            closed.AdvanceMonth();
            Assert(!high.IsClosed && high.EmergencyCorridorUntilTick == closed.State.Month && high.DebrisLoad > 90,
                "Закрытие: не более двух тиков; коридор открыт без удаления мусора.");
            Assert(high.Access >= 0.15 && closed.State.GetAsset("jwst").Status == "active", "Закрытие: доступ >=15%, JWST не затронут LEO.");
        }

        public static void ObservatoryQueueAndBufferedScience()
        {
            OrbitalEngine engine = new OrbitalEngine();
            engine.StartNew("IND", 71);
            OrbitalFactionState player = engine.State.GetPlayerForTest();
            player.CommunicationQuality = 0;
            Assert(engine.ExecuteAction("request_observatory_time", "hubble").Accepted, "Hubble: запрос принят.");
            Assert(!engine.ExecuteAction("request_observatory_time", "jwst").Accepted, "Очередь: не более одного нейтрального запроса за тик.");
            engine.AdvanceMonth();
            Assert(engine.State.PendingDownlinks.Count == 1 && player.Science == 0, "Буфер: при потере связи награда не сгорела и не начислена дважды.");
            Assert(!engine.ExecuteAction("request_observatory_time", "hubble").Accepted, "Hubble: повтор в том же акте запрещён.");
            engine.AdvanceMonth();
            Assert(engine.State.PendingDownlinks.Count == 0 && engine.State.DeliveredPackets.Count == 1 && player.Science == 4,
                "Буфер: восстановление связи передаёт ровно один пакет.");
            double science = player.Science;
            engine.AdvanceMonth();
            Assert(player.Science == science && engine.State.DeliveredPackets.Count == 1, "Буфер: повторный тик не награждает повторно.");
        }

        public static void RoverBufferAndSafeRecharge()
        {
            OrbitalEngine engine = CreateRoverEngine();
            OrbitalFactionState player = engine.State.GetPlayerForTest();
            OrbitalRoverState rover = player.Rovers[0];
            Assert(engine.ExecuteAction("plan_rover_task", rover.Id, "geological_profile").Accepted, "Ровер: задача запланирована.");
            engine.AdvanceMonth();
            Assert(rover.TaskTicksRemaining == 1 && rover.DataBuffer.Count == 0, "Ровер: задача занимает два тика.");
            player.CommunicationQuality = 0;
            engine.AdvanceMonth();
            Assert(rover.DataBuffer.Count == 1 && rover.CompletedTaskIds.Count == 1, "Ровер: результат сохранён локально при нулевой связи.");
            engine.AdvanceMonth();
            Assert(rover.DataBuffer.Count == 0 && engine.State.DeliveredPackets.Count == 1, "Ровер: один пакет передан после восстановления связи.");
            double science = player.Science;
            engine.AdvanceMonth();
            Assert(player.Science == science, "Ровер: наука не начисляется дважды.");

            rover.Energy = 0.19;
            rover.CurrentTask = "polar_environment";
            rover.TaskTicksRemaining = 1;
            rover.Status = "active";
            engine.AdvanceMonth();
            Assert(rover.Status == "safe_recharge" && rover.TaskTicksRemaining == 1 && rover.Energy > 0.19,
                "Ровер: низкая энергия вызывает безопасный отдых без потери задачи/буфера.");
            engine.AdvanceMonth();
            Assert(rover.Status == "active" && rover.Energy >= 0.35, "Ровер: отдых восстанавливает работу без гибели.");
        }

        public static void AsteroidWorkflowAndSafeDecline()
        {
            OrbitalEngine engine = new OrbitalEngine();
            engine.StartNew("JPN", 81);
            OrbitalAsteroidState asteroid = engine.State.GetAsteroid("SV-26A");
            engine.ExecuteAction("survey_asteroids");
            engine.AdvanceMonth();
            engine.ExecuteAction("survey_asteroids");
            engine.AdvanceMonth();
            Assert(asteroid.Status == "tracking", "SV-26A: detection → tracking.");
            engine.ExecuteAction("characterize_asteroid");
            engine.AdvanceMonth();
            engine.ExecuteAction("characterize_asteroid");
            engine.AdvanceMonth();
            Assert(asteroid.Status == "decision" && asteroid.HazardRevealed, "SV-26A: tracking → decision с раскрытием абстрактного риска.");
            Assert(engine.ExecuteAction("develop_program").Accepted && engine.ExecuteAction("develop_program").Accepted && engine.ExecuteAction("develop_program").Accepted,
                "SV-26A: три директивы уже заняты перед безопасным отказом.");
            Assert(engine.ExecuteAction("decide_asteroid", "SV-26A", "decline").Accepted, "SV-26A: decline безопасен и не требует CU/директивы.");
            engine.AdvanceMonth();
            Assert(asteroid.Status == "resolved" && asteroid.Resolution == "safely_declined" && !engine.State.IsFinished,
                "SV-26A: decision → resolved без столкновения и скрытого поражения.");
            Assert(FindAction(engine, "asteroid_resource_mission") == null, "SV-26A: добыча отсутствует в lunar slice.");
        }

        public static void CounterspaceMandateAndProtectedAssets()
        {
            OrbitalEngine engine = new OrbitalEngine();
            engine.StartNew("USA", 101);
            engine.State.Tension = 60;
            Assert(!engine.ExecuteAction("destructive_counterspace", "hubble").Accepted, "ASAT: Hubble не цель.");
            Assert(!engine.ExecuteAction("destructive_counterspace", "jwst").Accepted, "ASAT: JWST не цель.");
            Assert(!engine.ExecuteAction("destructive_counterspace", "ai_leo_observation_1").Accepted, "ASAT: конкретная платформа не является допустимым TargetId.");
            Assert(!engine.ExecuteAction("destructive_counterspace", "leo").Accepted, "ASAT: без мандата решение запрещено.");
            engine.State.GetPlayerForTest().HasCounterspaceMandate = true;
            Assert(engine.ExecuteAction("destructive_counterspace", "leo").Accepted, "ASAT: абстрактный слой доступен с мандатом при напряжении 60.");
            double debris = engine.State.GetLayer("leo").DebrisLoad;
            engine.AdvanceMonth();
            Assert(engine.State.Tension == 78 && engine.State.GetLayer("leo").DebrisLoad > debris,
                "ASAT: напряжение +18 и мусор при любом исходе.");
            Assert(engine.State.GetAsset("hubble").Integrity == 1 && engine.State.GetAsset("jwst").Integrity == 1,
                "ASAT: гражданская наука не повреждается.");
            Assert(!engine.ExecuteAction("destructive_counterspace", "leo").Accepted, "ASAT: cooldown четыре тика.");
            Assert(engine.State.RngJournal.Exists(r => r.RollKind == "abstract_counterspace"), "ASAT: один keyed success roll журналируется.");
        }

        public static void ServiceFloors()
        {
            OrbitalEngine engine = new OrbitalEngine();
            engine.StartNew("BRA", 201);
            OrbitalFactionState player = engine.State.GetPlayerForTest();
            for (int i = 0; i < engine.State.Assets.Count; i++)
                if (engine.State.Assets[i].OwnerId == player.Id) engine.State.Assets[i].Readiness = 0;
            engine.AdvanceMonth(); // Первый тик пересчитывает деградированные сервисы для следующего дохода.
            double treasury = player.TreasuryCu;
            engine.AdvanceMonth();
            Near(treasury + 1.5, player.TreasuryCu, 0.0001, "Экономика: минимальный доход 8,5 минус содержание 7.");
            Assert(player.EffectiveLogisticsCapacity >= 8 && player.EffectiveIntelligence >= 0.20,
                "Деградация: логистика >=80%, effective intelligence >=0,20.");
            Assert(player.CommunicationQuality >= 0.35 && player.NavigationQuality >= 0.20 && player.ObservationQuality >= 0.15,
                "Деградация: наземные fallback-значения сохранены.");
        }

        public static void JsonRoundTripWithoutReplay()
        {
            OrbitalEngine original = new OrbitalEngine();
            original.StartNew("CHN", 912);
            original.ExecuteAction("survey_layer", "leo");
            original.ExecuteAction("open_catalog");
            string json = Serialize(original.State);
            OrbitalState copy = Deserialize(json);
            OrbitalEngine loaded = new OrbitalEngine();
            string reason;
            Assert(loaded.Load(copy, out reason), "Load: planning snapshot должен быть принят: " + reason);
            Assert(loaded.State.Revision == original.State.Revision && loaded.State.RngJournal.Count == original.State.RngJournal.Count,
                "Load: не меняет revision и не создаёт роллы.");
            original.AdvanceMonth();
            loaded.AdvanceMonth();
            Assert(original.State.RngJournal.Count == loaded.State.RngJournal.Count && original.State.Reports.Count == loaded.State.Reports.Count,
                "Load: resolution не переигрывается и не дублируется.");
            for (int i = 0; i < original.State.RngJournal.Count; i++)
                Assert(original.State.RngJournal[i].Value == loaded.State.RngJournal[i].Value, "Load: сохранённый seed и ключи дают тот же результат.");

            loaded.ExecuteAction(new OrbitalActionRequest { CommandId = "persistent", ActionId = "request_observatory_time", TargetId = "hubble" });
            loaded.AdvanceMonth();
            int history = loaded.State.CommandHistory.Count;
            int revision = loaded.State.Revision;
            string savedReason = loaded.State.CommandHistory[history - 1].Reason;
            OrbitalActionResult duplicate = loaded.ExecuteAction(new OrbitalActionRequest { CommandId = "persistent", ActionId = "request_observatory_time", TargetId = "hubble" });
            Assert(duplicate.Duplicate && loaded.State.CommandHistory.Count == history && loaded.State.Revision == revision &&
                loaded.State.CommandHistory[history - 1].Reason == savedReason, "Load: повтор resolved command_id не мутирует историю.");

            OrbitalState incompatible = Deserialize(Serialize(loaded.State));
            incompatible.SaveVersion++;
            OrbitalState current = loaded.State;
            Assert(!loaded.Load(incompatible, out reason) && object.ReferenceEquals(current, loaded.State),
                "Load: несовместимый snapshot не заменяет текущую партию.");

            OrbitalState nullAsset = Deserialize(Serialize(current));
            nullAsset.Assets[0] = null;
            Assert(!loaded.Load(nullAsset, out reason) && object.ReferenceEquals(current, loaded.State),
                "Load: null asset отклонён без исключения и замены текущей партии.");

            OrbitalState nullRover = Deserialize(Serialize(current));
            nullRover.GetPlayerForTest().Rovers[0] = null;
            Assert(!loaded.Load(nullRover, out reason) && object.ReferenceEquals(current, loaded.State),
                "Load: null rover отклонён без исключения и замены текущей партии.");

            OrbitalState nullAsteroid = Deserialize(Serialize(current));
            nullAsteroid.Asteroids[0] = null;
            Assert(!loaded.Load(nullAsteroid, out reason) && object.ReferenceEquals(current, loaded.State),
                "Load: null asteroid отклонён без исключения и замены текущей партии.");

            OrbitalState nullFaction = Deserialize(Serialize(current));
            nullFaction.Factions[0] = null;
            Assert(!loaded.Load(nullFaction, out reason) && object.ReferenceEquals(current, loaded.State),
                "Load: null faction отклонён без исключения и замены текущей партии.");

            OrbitalState nullCommand = Deserialize(Serialize(current));
            nullCommand.PendingCommands.Add(null);
            Assert(!loaded.Load(nullCommand, out reason) && object.ReferenceEquals(current, loaded.State),
                "Load: null command отклонён без исключения и замены текущей партии.");
        }

        public static void SeededBoundarySoak1000()
        {
            for (int seed = 0; seed < 1000; seed++)
            {
                OrbitalEngine engine = new OrbitalEngine();
                engine.StartNew("RUS", seed);
                OrbitalLayerState leo = engine.State.GetLayer("leo");
                leo.DebrisLoad = 100;
                leo.Congestion = 100;
                leo.Tracking = 0.15;
                leo.Coordination = 0;
                int guard = 0;
                while (!engine.State.IsFinished && guard++ < 24)
                {
                    OrbitalMonthReport report = engine.AdvanceMonth();
                    Assert(report.DebrisEventCount <= 1, "Soak: более одного debris event за тик при seed " + seed + ".");
                    for (int i = 0; i < engine.State.Layers.Count; i++)
                    {
                        OrbitalLayerState layer = engine.State.Layers[i];
                        Assert(Finite(layer.DebrisLoad) && layer.DebrisLoad >= 0 && layer.DebrisLoad <= 100, "Soak: debris вне 0..100.");
                        Assert(Finite(layer.KesslerRisk) && layer.KesslerRisk >= 0 && layer.KesslerRisk <= 0.95, "Soak: risk вне диапазона.");
                        Assert(Finite(layer.Access) && layer.Access >= 0.15 && layer.Access <= 1, "Soak: access вне диапазона.");
                        Assert(layer.ClosureTicksRemaining >= 0 && layer.ClosureTicksRemaining <= 2, "Soak: бесконечное закрытие.");
                    }
                }
                Assert(guard == 24 && engine.State.IsFinished, "Soak: 24 тика не завершились для seed " + seed + ".");
            }
        }

        private static void RunReferencePathThroughArrival(OrbitalEngine engine)
        {
            engine.ExecuteAction("develop_program"); engine.ExecuteAction("develop_program"); engine.ExecuteAction("develop_program"); engine.AdvanceMonth();
            engine.ExecuteAction("develop_program"); engine.ExecuteAction("research_track", "reliability"); engine.ExecuteAction("research_track", "reliability"); engine.AdvanceMonth();
            engine.ExecuteAction("independent_test"); engine.ExecuteAction("independent_test"); engine.ExecuteAction("produce_launch_vehicle"); engine.AdvanceMonth();
            engine.ExecuteAction("produce_launch_vehicle"); engine.ExecuteAction("research_track", "reliability"); engine.ExecuteAction("research_track", "reliability"); engine.AdvanceMonth();
            engine.AdvanceMonth();
            Assert(engine.State.Month == 6 && engine.LaunchPreview().CanLaunch, "Мирная линия: окно 6 недоступно после эталонной подготовки.");
            engine.ExecuteAction("launch_mission"); engine.AdvanceMonth();
            engine.AdvanceMonth();
            engine.AdvanceMonth();
            Assert(engine.State.Month == 9, "Мирная линия: arrival окна 6 должен разрешиться на месяце 8.");
        }

        private static OrbitalEngine PreparedLastWindow(int seed)
        {
            OrbitalEngine engine = new OrbitalEngine();
            engine.StartNew("RUS", seed);
            engine.State.Month = 22;
            engine.State.Act = 4;
            OrbitalFactionState player = engine.State.GetPlayerForTest();
            player.TreasuryCu = 100;
            player.Moon.DevelopmentRp = 48;
            player.Moon.Phase = "vehicle_ready";
            player.Moon.Tests = 2;
            player.Moon.LaunchVehicleInventory = 1;
            player.GetResearch("reliability").Rp = 45;
            player.GetResearch("autonomy").Rp = 20;
            OrbitalLayerState leo = engine.State.GetLayer("leo");
            OrbitalLayerState cislunar = engine.State.GetLayer("cislunar");
            SetClosed(leo);
            SetClosed(cislunar);
            return engine;
        }

        private static void SetClosed(OrbitalLayerState layer)
        {
            layer.IsClosed = true;
            layer.KesslerRisk = 0.95;
            layer.Access = 0.15;
            layer.Status = "closed";
            layer.ClosureStartedTick = 20;
            layer.ClosureMaximumEndTick = 24;
            layer.ClosureTicksRemaining = 2;
        }

        private static OrbitalEngine CreateRoverEngine()
        {
            for (int seed = 1; seed <= 256; seed++)
            {
                OrbitalEngine engine = new OrbitalEngine();
                engine.StartNew("RUS", seed);
                RunReferencePathThroughArrival(engine);
                if (engine.State.GetPlayerForTest().Moon.ScienceComplete) return engine;
            }
            throw new InvalidOperationException("Не найден seed успешного ровера.");
        }

        private static bool HasAction(OrbitalEngine engine, string actionId)
        {
            for (int i = 0; i < engine.State.CommandHistory.Count; i++)
                if (engine.State.CommandHistory[i].ActionId == actionId && engine.State.CommandHistory[i].Accepted) return true;
            return false;
        }

        private static OrbitalActionDefinition FindAction(OrbitalEngine engine, string id)
        {
            IReadOnlyList<OrbitalActionDefinition> actions = engine.GetActions();
            for (int i = 0; i < actions.Count; i++) if (actions[i].ActionId == id) return actions[i];
            return null;
        }

        private static string Serialize(OrbitalState state)
        {
            DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(OrbitalState));
            using (MemoryStream stream = new MemoryStream())
            {
                serializer.WriteObject(stream, state);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }

        private static OrbitalState Deserialize(string json)
        {
            DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(OrbitalState));
            using (MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                return (OrbitalState)serializer.ReadObject(stream);
        }

        private static OrbitalFactionState GetPlayerForTest(this OrbitalState state)
        {
            return state.GetFaction(state.PlayerIso3);
        }

        private static void Near(double actual, double expected, double tolerance, string message)
        {
            Assert(Math.Abs(actual - expected) <= tolerance, message + " Ожидалось " + expected + ", получено " + actual + ".");
        }

        private static bool Finite(double value) { return !double.IsNaN(value) && !double.IsInfinity(value); }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
