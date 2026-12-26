using System;
using SovereignVector.Difficulty;

namespace SovereignVector.Core
{
    public sealed partial class CampaignEngine
    {
        public int GetLunarMissionCost()
        {
            if (State == null)
                return 0;
            if (State.HasFlag("lunar_shared"))
                return 12;
            if (State.HasFlag("lunar_network"))
                return 15;
            return 18;
        }

        public int GetLunarReliability()
        {
            if (State == null || State.GetPlayer() == null)
                return 0;
            CountryState player = State.GetPlayer();
            double reliability = 20.0 + State.LunarReadiness * 0.45 + player.Research * 0.20 + player.Industry * 0.15;
            if (State.CoalitionMembers.Count >= 2 && (State.HasFlag("lunar_shared") || State.HasFlag("lunar_network")))
                reliability += 10;
            if (State.HasFlag("ai_safety_verified") || State.HasFlag("ai_governance") || State.HasFlag("ai_open_standard"))
                reliability += 8;
            if (State.HasFlag("own_lunar_module"))
                reliability += 5;
            if (State.HasFlag("ai_safety_debt"))
                reliability -= 18;
            if (State.HasFlag("critical_ai_debt"))
                reliability -= 12;
            if (State.GlobalTension > 60)
                reliability -= (State.GlobalTension - 60) * 0.5;
            reliability -= State.GetPlayer().TradeRestrictions.Count * 3;
            int baseReliability = Clamp((int)Math.Round(reliability), 5, 95);
            return GetCurrentDifficulty().Modifiers.ApplyLunarReliability(baseReliability);
        }

        public MissionResult GetLunarMissionPreview()
        {
            return new MissionResult
            {
                Reliability = GetLunarReliability(),
                Architecture = GetArchitectureName(),
                Title = "Прогноз лунной миссии",
                Description = "Надёжность рассчитана из игровых показателей. Бросок от 1 до 100 должен быть не выше надёжности."
            };
        }

        public bool CanLaunchLunarMission(out string reason)
        {
            reason = string.Empty;
            if (!EnsureActive(out reason))
                return false;
            if (State.Act != 8)
            {
                reason = "Лунный запуск доступен в акте 8, начиная с месяца 22.";
                return false;
            }
            if (State.Mission.Attempted)
            {
                reason = "Лунная миссия уже была запущена.";
                return false;
            }
            if (State.PendingEventIds.Count > 0)
            {
                reason = "Сначала завершите архитектуру миссии и последний вклад.";
                return false;
            }
            if (!State.HasFlag("lunar_shared") && !State.HasFlag("lunar_independent") && !State.HasFlag("lunar_network"))
            {
                reason = "Сначала выберите лунную архитектуру.";
                return false;
            }
            CountryState player = State.GetPlayer();
            DifficultyModifiers modifiers = GetCurrentDifficulty().Modifiers;
            if (State.LunarReadiness < modifiers.MinimumLunarReadiness)
            {
                reason = "Лунная готовность должна быть не ниже " + modifiers.MinimumLunarReadiness + ".";
                return false;
            }
            if (player.Industry < modifiers.MinimumLunarIndustry)
            {
                reason = "Производство для запуска должно быть не ниже " + modifiers.MinimumLunarIndustry + ".";
                return false;
            }
            if (player.Research < modifiers.MinimumLunarResearch)
            {
                reason = "Исследования для запуска должны быть не ниже " + modifiers.MinimumLunarResearch + ".";
                return false;
            }
            int cost = GetLunarMissionCost();
            if (player.Treasury < cost)
            {
                reason = "Для запуска нужно " + cost + " единиц бюджета, доступно " + player.Treasury + ".";
                return false;
            }
            return true;
        }

        public bool LaunchLunarMission()
        {
            string reason;
            return LaunchLunarMission(out reason);
        }

        public bool LaunchLunarMission(out string reason)
        {
            LastError = string.Empty;
            if (!CanLaunchLunarMission(out reason))
            {
                LastError = reason;
                return false;
            }

            CountryState player = State.GetPlayer();
            int cost = GetLunarMissionCost();
            int reliability = GetLunarReliability();
            string architecture = GetArchitectureName();
            player.Treasury -= cost;
            int roll = DeterministicRandom.PercentRoll(State.Seed,
                State.PlayerIso3 + ":" + State.Month + ":lunar:" + architecture + ":" + reliability);
            bool success = roll <= reliability;
            State.Mission = new MissionResult
            {
                Attempted = true,
                Success = success,
                Reliability = reliability,
                Roll = roll,
                Architecture = architecture,
                Month = State.Month,
                Title = success ? "Лунная миссия успешна" : "Лунная миссия не удалась",
                Description = "Надёжность " + reliability + "%, бросок " + roll + ", стоимость запуска " + cost + "."
            };
            player.LunarMissionAttempts = 1;
            player.LunarMissionSucceeded = success;
            StartOperation("lunar", "Запуск «Точки Рассвета»", player.Iso3, string.Empty, 1,
                State.Mission.Description + " Архитектура: " + architecture + ".");

            State.ClampIndices();
            CheckImmediateFailure();
            UpdateGoals(8);
            if (!State.IsFinished)
                ResolveLunarEnding();

            if (MissionResolved != null)
                MissionResolved(State.Mission);
            NotifyStateChanged();
            reason = State.Mission.Description;
            return true;
        }

        private void ResolveLunarEnding()
        {
            if (!State.Mission.Success)
            {
                Finish(false, "ending_failed_launch", "Упущенное окно",
                    "Бросок миссии оказался выше надёжности. Подготовку, долги ИИ и напряжение следует изменить в следующем прохождении.");
                return;
            }

            int goals = State.CompletedGoalCount();
            string countryReason;
            bool countryCheck = CheckCountryFinalRequirements(out countryReason);
            if (goals < 2 || !countryCheck)
            {
                Finish(false, "ending_survival_without_vector", "Курс без результата",
                    "Миссия технически успешна, но выполнено целей: " + goals + " из 3. " + countryReason);
                return;
            }

            CountryState player = State.GetPlayer();
            bool shared = State.CoalitionMembers.Count >= 2 &&
                (State.HasFlag("lunar_shared") || State.HasFlag("lunar_network")) && State.GlobalTension <= 55;
            if (shared)
            {
                Finish(true, "ending_shared_orbit", "Общая орбита",
                    "Миссия успешна, коалиция сохранена, минимум две цели и страновые условия выполнены.");
                return;
            }

            bool sovereign = State.HasFlag("lunar_independent") && !State.HasFlag("dependent_partner") &&
                player.Industry >= 70 && player.Research >= 70 && State.LunarReadiness >= 70 && State.GlobalTension < 75;
            if (sovereign)
            {
                Finish(true, "ending_sovereign_vector", "Суверенный вектор",
                    "Независимая миссия успешна; промышленный, научный и внутренний контуры сохранены.");
                return;
            }

            Finish(false, "ending_survival_without_vector", "Курс без результата",
                "Миссия успешна, но условия общей орбиты или суверенного финала не выполнены. Для суверенного финала нужны производство, исследования и готовность не ниже 70.");
        }

        private bool CheckCountryFinalRequirements(out string reason)
        {
            CountryDefinition definition = CountryCatalog.Get(State.PlayerIso3);
            CountryState player = State.GetPlayer();
            if (player.Industry < definition.FinalIndustry)
                return FinalFailure(out reason, "Нужно производство не ниже " + definition.FinalIndustry + ".");
            if (player.Research < definition.FinalResearch)
                return FinalFailure(out reason, "Нужны исследования не ниже " + definition.FinalResearch + ".");
            if (player.Energy < definition.FinalEnergy)
                return FinalFailure(out reason, "Нужно снабжение не ниже " + definition.FinalEnergy + ".");
            if (player.Cohesion < definition.FinalCohesion)
                return FinalFailure(out reason, "Нужно согласие не ниже " + definition.FinalCohesion + ".");
            if (player.Influence < definition.FinalInfluence)
                return FinalFailure(out reason, "Нужно влияние не ниже " + definition.FinalInfluence + ".");
            if (player.Defense < definition.FinalDefense)
                return FinalFailure(out reason, "Нужно сдерживание не ниже " + definition.FinalDefense + ".");
            if (player.Treasury < definition.FinalTreasury)
                return FinalFailure(out reason, "Нужен бюджет не ниже " + definition.FinalTreasury + " после запуска.");
            if (State.LunarReadiness < definition.FinalLunarReadiness)
                return FinalFailure(out reason, "Нужна лунная готовность не ниже " + definition.FinalLunarReadiness + ".");
            if (State.GlobalTension > definition.MaximumFinalTension)
                return FinalFailure(out reason, "Глобальная напряжение должна быть не выше " + definition.MaximumFinalTension + ".");
            if (!string.IsNullOrEmpty(definition.RequiredFinalFlag) && !State.HasFlag(definition.RequiredFinalFlag))
                return FinalFailure(out reason, "Не выполнено обязательное страновое условие: " + definition.RequiredFinalFlag + ".");

            switch (State.PlayerIso3)
            {
                case "USA":
                    if (State.CoalitionMembers.Count < 3)
                        return FinalFailure(out reason, "Для США нужна коалиция минимум из трёх стран.");
                    break;
                case "IND":
                    if (State.HasFlag("dependent_partner"))
                        return FinalFailure(out reason, "Статус зависимого участника блокирует победу Индии.");
                    break;
                case "DEU":
                    if (!State.HasFlag("trade_compact") && !State.HasFlag("ai_open_standard") && !State.HasFlag("ai_governance"))
                        return FinalFailure(out reason, "Для Германии нужен общий торговый или ИИ-стандарт.");
                    break;
                case "FRA":
                    if (!State.HasFlag("lunar_leader") && !State.HasFlag("lunar_equal_role"))
                        return FinalFailure(out reason, "Для Франции нужна руководящая или равноправная роль.");
                    break;
                case "JPN":
                    if (!State.HasFlag("ai_safety_verified") || State.HasFlag("ai_safety_debt") || State.HasFlag("critical_ai_debt"))
                        return FinalFailure(out reason, "Для Японии нужна проверенная безопасность без долга ИИ.");
                    break;
            }
            reason = string.Empty;
            return true;
        }

        private static bool FinalFailure(out string reason, string text)
        {
            reason = text;
            return false;
        }

        private string GetArchitectureName()
        {
            if (State == null)
                return string.Empty;
            if (State.HasFlag("lunar_shared"))
                return "Совместная миссия";
            if (State.HasFlag("lunar_network"))
                return "Открытая сеть сервисов";
            if (State.HasFlag("lunar_independent"))
                return "Независимый запуск";
            return "Не выбрана";
        }
    }
}
