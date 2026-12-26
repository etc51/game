using System;
using System.Collections.Generic;
using SovereignVector.Difficulty;

namespace SovereignVector.Core
{
    public sealed partial class CampaignEngine
    {
        private readonly SaveService _saveService;

        public CampaignEngine() : this(new SaveService())
        {
        }

        public CampaignEngine(SaveService saveService)
        {
            _saveService = saveService ?? throw new ArgumentNullException("saveService");
        }

        public CampaignState State { get; private set; }
        public string LastError { get; private set; }
        public string AutoSaveSlot { get; set; }

        public event Action<CampaignState> StateChanged;
        public event Action<LogEntry> LogAdded;
        public event Action<OperationState> OperationStarted;
        public event Action<MissionResult> MissionResolved;

        public CampaignState StartNew(string iso3, int seed)
        {
            return StartNew(iso3, seed, DifficultyId.Normal);
        }

        public CampaignState StartNew(string iso3, int seed, DifficultyId difficultyId)
        {
            CountryDefinition playerDefinition = CountryCatalog.Get(iso3);
            DifficultyDefinition difficulty = DifficultyCatalog.Get(difficultyId);
            if (playerDefinition == null)
                throw new ArgumentException("Поддерживаются только RUS, USA, CHN, IND, DEU, FRA, BRA и JPN.", "iso3");

            string playerIso3 = playerDefinition.Iso3;
            CampaignState state = new CampaignState
            {
                PlayerIso3 = playerIso3,
                Seed = seed,
                DifficultyId = difficulty.Id.ToString(),
                EmergencyReserveRemaining = difficulty.Modifiers.EmergencyReserveAmount,
                RngState = seed == 0 ? unchecked((int)0x6D2B79F5) : seed,
                Month = 1,
                Act = 1,
                GlobalTension = 20,
                AiRace = 10,
                LunarReadiness = 10
            };

            for (int i = 0; i < CountryCatalog.All.Count; i++)
            {
                CountryDefinition definition = CountryCatalog.All[i];
                CountryState country = new CountryState
                {
                    Iso3 = definition.Iso3,
                    DisplayName = definition.DisplayName,
                    Treasury = definition.Iso3 == playerIso3
                        ? difficulty.Modifiers.GetStartingTreasury(definition.Treasury)
                        : definition.Treasury,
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
                    if (other != country.Iso3)
                        country.Relations.Add(new RelationState { OtherIso3 = other, Value = 0 });
                }
                state.Countries.Add(country);
            }

            for (int i = 0; i < playerDefinition.Goals.Count; i++)
            {
                GoalDefinition goal = playerDefinition.Goals[i];
                state.GoalResults.Add(new GoalResult { Id = goal.Id, Description = goal.Description });
            }

            State = state;
            LastError = string.Empty;
            AddLog("Система", playerIso3, "Все показатели — игровые параметры альтернативной истории, а не реальная статистика.");
            AddLog("Сложность", playerIso3, "Выбран уровень «" + difficulty.DisplayName + "». Он фиксируется для этой кампании.");
            AddLog("Вступление", playerIso3, playerDefinition.Introduction);
            QueueActEvents(1);
            NotifyStateChanged();
            return State;
        }

        public EventDefinition TryGetCurrentEvent()
        {
            EventDefinition definition;
            return TryGetCurrentEvent(out definition) ? definition : null;
        }

        public bool TryGetCurrentEvent(out EventDefinition definition)
        {
            definition = null;
            if (State == null || State.IsFinished || State.PendingEventIds.Count == 0)
                return false;
            definition = EventCatalog.Find(State.PendingEventIds[0], State.PlayerIso3);
            return definition != null;
        }

        public bool ApplyChoice(string choiceId)
        {
            string reason;
            return ApplyChoice(choiceId, out reason);
        }

        public bool ApplyChoice(string choiceId, out string reason)
        {
            reason = string.Empty;
            LastError = string.Empty;
            EventDefinition current;
            if (!TryGetCurrentEvent(out current))
            {
                return Fail(out reason, "Сейчас нет доступного события.");
            }

            ChoiceDefinition choice = null;
            for (int i = 0; i < current.Choices.Count; i++)
            {
                if (current.Choices[i].Id == choiceId)
                    choice = current.Choices[i];
            }
            if (choice == null)
                return Fail(out reason, "Этот вариант не принадлежит текущему событию.");
            if (!CanAfford(choice, out reason))
            {
                LastError = reason;
                return false;
            }

            State.PendingEventIds.RemoveAt(0);
            if (!State.CompletedEventIds.Contains(current.Id))
                State.CompletedEventIds.Add(current.Id);

            for (int i = 0; i < choice.Effects.Count; i++)
            {
                Effect original = choice.Effects[i];
                Effect scaled = ScaleCrisisEffect(original);
                string key = State.PlayerIso3 + ":" + State.Month + ":" + current.Id + ":" + choice.Id + ":outcome:" + i;
                Effect rolled = RollEffect(scaled, key);
                ResolveEffect(rolled, current.Id + "/" + choice.Id, State.PlayerIso3);
                if (scaled.Min != scaled.Max)
                {
                    AddLog("Бросок", State.PlayerIso3, GetTargetLabel(scaled.Target) + ": результат " + FormatSigned(rolled.Min) +
                        " (диапазон " + FormatSigned(scaled.Min) + "…" + FormatSigned(scaled.Max) + ").");
                }
            }

            State.ChoiceHistory.Add(new ChoiceRecord
            {
                Month = State.Month,
                Act = State.Act,
                EventId = current.Id,
                ChoiceId = choice.Id,
                ResultText = choice.ResultText
            });
            AddLog("Решение", State.PlayerIso3, choice.ResultText);
            if (current.Id == "evt_act06_incident" || current.Id == "evt_act06_resolution")
            {
                StartOperation("military", "Серый пролив: " + choice.Text, State.PlayerIso3, string.Empty, 1,
                    "Ограниченный инцидент автономных аппаратов; тактический бой не моделируется.");
            }
            State.ClampIndices();
            CheckImmediateFailure();
            NotifyStateChanged();
            return true;
        }

        public bool CanAfford(ChoiceDefinition choice, out string reason)
        {
            reason = string.Empty;
            if (State == null || State.IsFinished || State.GetPlayer() == null)
            {
                reason = "Кампания не активна.";
                return false;
            }
            if (choice == null)
            {
                reason = "Вариант решения не задан.";
                return false;
            }

            for (int i = 0; i < choice.Requirements.Count; i++)
            {
                if (!EvaluateCondition(choice.Requirements[i]))
                {
                    reason = string.IsNullOrEmpty(choice.Requirements[i].Text) ? "Условия варианта не выполнены." : choice.Requirements[i].Text;
                    return false;
                }
            }

            int requiredTreasury = 0;
            for (int i = 0; i < choice.Effects.Count; i++)
            {
                Effect effect = choice.Effects[i];
                if (effect.DelayMonths == 0 && effect.Target == "country.treasury" && effect.Operation == "add" && effect.Min < 0)
                    requiredTreasury -= effect.Min;
            }
            if (State.GetPlayer().Treasury < requiredTreasury)
            {
                reason = "Недостаточно бюджета: нужно " + requiredTreasury + ", доступно " + State.GetPlayer().Treasury + ".";
                return false;
            }
            return true;
        }

        public bool AdvanceMonth()
        {
            string reason;
            return AdvanceMonth(out reason);
        }

        public bool AdvanceMonth(out string reason)
        {
            reason = string.Empty;
            LastError = string.Empty;
            if (!EnsureActive(out reason))
            {
                LastError = reason;
                return false;
            }
            if (State.PendingEventIds.Count > 0)
            {
                reason = "Сначала разрешите текущее событие: переход месяца заблокирован.";
                LastError = reason;
                return false;
            }

            if (State.Month >= CampaignState.TotalMonths)
            {
                UpdateGoals(8);
                Finish(false, "ending_failed_launch", "Упущенное окно", "К концу 24 месяца лунная миссия не завершилась успехом.");
                NotifyStateChanged();
                return true;
            }

            int previousAct = State.Act;
            State.Month++;
            State.Act = ((State.Month - 1) / 3) + 1;
            State.EconomicActionsUsed = 0;

            ApplyMonthlyEconomy();
            RunAiCountries();
            ProcessScheduledEffects();
            ProcessScheduledEvents();
            if (State.GlobalTension > 0)
                State.GlobalTension--;
            if (State.Act >= 7)
                State.AiRace = Math.Min(100, State.AiRace + 1);

            UpdateDebtCrisis();
            State.ClampIndices();
            CheckImmediateFailure();
            UpdateGoals(previousAct);
            if (!State.IsFinished && State.Act != previousAct)
                QueueActEvents(State.Act);

            if (!State.IsFinished && State.Act != previousAct && !string.IsNullOrEmpty(AutoSaveSlot))
            {
                string saveReason;
                if (!Save(AutoSaveSlot, out saveReason))
                    AddLog("Сохранение", State.PlayerIso3, saveReason);
            }

            AddLog("Месяц", State.PlayerIso3, "Наступил месяц " + State.Month + ", акт " + State.Act + " из 8.");
            NotifyStateChanged();
            return true;
        }

        public bool Save(string slot, out string reason)
        {
            if (State == null)
            {
                reason = "Нет кампании для сохранения.";
                return false;
            }
            return _saveService.Save(State, slot, out reason);
        }

        public bool Load(string slot, out string reason)
        {
            CampaignState loaded;
            if (!_saveService.TryLoad(slot, out loaded, out reason))
                return false;
            return Load(loaded, out reason);
        }

        public bool Load(CampaignState loaded, out string reason)
        {
            if (!ValidateLoadedState(loaded, out reason))
                return false;
            NormalizeLoadedDifficulty(loaded);
            State = loaded;
            State.ClampIndices();
            LastError = string.Empty;
            AddLog("Загрузка", State.PlayerIso3, "Состояние кампании восстановлено из JSON.");
            NotifyStateChanged();
            return true;
        }

        private void QueueActEvents(int act)
        {
            List<EventDefinition> events = EventCatalog.GetActEvents(act, State.PlayerIso3);
            for (int i = 0; i < events.Count; i++)
                QueueEvent(events[i].Id);
        }

        private void QueueEvent(string eventId)
        {
            EventDefinition definition = EventCatalog.Find(eventId, State.PlayerIso3);
            if (definition == null)
            {
                AddLog("Ошибка контента", State.PlayerIso3, "Не найдено событие " + eventId + ".");
                return;
            }
            if (State.PendingEventIds.Contains(eventId))
                return;
            if (definition.Once && (State.PresentedEventIds.Contains(eventId) || State.CompletedEventIds.Contains(eventId)))
                return;
            State.PresentedEventIds.Add(eventId);
            State.PendingEventIds.Add(eventId);
            AddLog("Событие", State.PlayerIso3, definition.Title);
        }

        /// <summary>
        /// Показывает исходное описание и фактически масштабированные сложностью штрафы.
        /// Не выполняет броски и не изменяет состояние кампании.
        /// </summary>
        public string GetChoicePreview(ChoiceDefinition choice)
        {
            if (choice == null) return string.Empty;
            string preview = choice.Preview ?? string.Empty;
            for (int i = 0; i < choice.Effects.Count; i++)
            {
                Effect original = choice.Effects[i];
                Effect scaled = ScaleCrisisEffect(original);
                if (object.ReferenceEquals(original, scaled) ||
                    (original.Min == scaled.Min && original.Max == scaled.Max)) continue;
                string range = scaled.Min == scaled.Max
                    ? FormatSigned(scaled.Min)
                    : FormatSigned(scaled.Min) + "…" + FormatSigned(scaled.Max);
                preview += "\nС учётом сложности: " + GetTargetLabel(scaled.Target) + " " + range + ".";
            }
            return preview;
        }

        private Effect ScaleCrisisEffect(Effect source)
        {
            if (source == null || source.Operation != "add" || !IsCrisisStatTarget(source.Target) ||
                (source.Min >= 0 && source.Max >= 0))
                return source;

            DifficultyModifiers modifiers = GetCurrentDifficulty().Modifiers;
            return new Effect
            {
                Target = source.Target,
                Operation = source.Operation,
                Min = source.Min < 0 ? modifiers.ScaleCrisisStatPenalty(source.Min) : source.Min,
                Max = source.Max < 0 ? modifiers.ScaleCrisisStatPenalty(source.Max) : source.Max,
                Distribution = source.Distribution,
                DelayMonths = source.DelayMonths,
                Text = source.Text
            };
        }

        private static bool IsCrisisStatTarget(string target)
        {
            if (string.IsNullOrEmpty(target))
                return false;
            if (target.StartsWith("country.", StringComparison.Ordinal))
                return target != "country.treasury";
            return target == "run.global_tension" || target == "run.ai_race" || target == "run.lunar_readiness";
        }

        private Effect RollEffect(Effect source, string key)
        {
            int value = DeterministicRandom.RollForKey(State.Seed, key, source.Min, source.Max, source.Distribution);
            return new Effect
            {
                Target = source.Target,
                Operation = source.Operation,
                Min = value,
                Max = value,
                Distribution = source.Distribution,
                DelayMonths = source.DelayMonths,
                Text = source.Text
            };
        }

        private void ResolveEffect(Effect effect, string sourceId, string targetIso3)
        {
            if (effect.Target.StartsWith("event.", StringComparison.Ordinal))
            {
                string eventId = effect.Target.Substring(6);
                if (effect.DelayMonths <= 0)
                {
                    QueueEvent(eventId);
                }
                else
                {
                    State.ScheduledEvents.Add(new ScheduledEvent
                    {
                        EventId = eventId,
                        DueMonth = State.Month + effect.DelayMonths,
                        SourceId = sourceId
                    });
                    AddLog("Отложено", targetIso3, "Последствие решения запланировано на месяц " + (State.Month + effect.DelayMonths) + ".");
                }
                return;
            }

            if (effect.DelayMonths > 0)
            {
                State.ScheduledEffects.Add(new ScheduledEffect
                {
                    Id = "delay_" + (State.ScheduledEffects.Count + State.ChoiceHistory.Count + 1),
                    DueMonth = State.Month + effect.DelayMonths,
                    TargetIso3 = targetIso3,
                    SourceId = sourceId,
                    Effect = effect
                });
                AddLog("Отложено", targetIso3, GetTargetLabel(effect.Target) + " изменится в месяце " + (State.Month + effect.DelayMonths) + ".");
                return;
            }
            ApplyEffectNow(effect, targetIso3);
        }

        private void ApplyEffectNow(Effect effect, string targetIso3)
        {
            if (effect.Target.StartsWith("country.", StringComparison.Ordinal))
            {
                CountryState country = State.GetCountry(targetIso3);
                string stat = effect.Target.Substring(8);
                int current = GetStat(country, stat);
                SetStat(country, stat, effect.Operation == "set" ? effect.Max : current + effect.Min);
                return;
            }
            if (effect.Target.StartsWith("run.", StringComparison.Ordinal))
            {
                string stat = effect.Target.Substring(4);
                int current = GetRunStat(stat);
                SetRunStat(stat, effect.Operation == "set" ? effect.Max : current + effect.Min);
                return;
            }
            if (effect.Target.StartsWith("relations.", StringComparison.Ordinal))
            {
                string otherIso3 = effect.Target.Substring(10);
                CountryState player = State.GetPlayer();
                CountryState other = State.GetCountry(otherIso3);
                if (other == null || other.Iso3 == player.Iso3)
                    return;
                int value = player.GetRelation(otherIso3) + effect.Min;
                player.SetRelation(otherIso3, value);
                other.SetRelation(player.Iso3, value);
                return;
            }
            if (effect.Target.StartsWith("flags.", StringComparison.Ordinal))
            {
                State.SetFlag(effect.Target.Substring(6), effect.Operation != "remove");
                return;
            }
            if (effect.Target.StartsWith("coalition.", StringComparison.Ordinal))
            {
                if (effect.Operation == "remove")
                {
                    State.CoalitionId = string.Empty;
                    State.CoalitionMembers.Clear();
                    AddLog("Дипломатия", State.PlayerIso3, "Основная коалиция распущена.");
                    return;
                }
                string coalitionId = effect.Target.Substring(10);
                CoalitionDefinition coalition = ActionCatalog.GetCoalition(coalitionId);
                if (coalition == null)
                    return;
                State.CoalitionId = coalition.Id;
                State.CoalitionMembers.Clear();
                State.CoalitionMembers.AddRange(coalition.Members);
                AddLog("Дипломатия", State.PlayerIso3, "Сформирована коалиция «" + coalition.Title + "».");
            }
        }

        private void ApplyMonthlyEconomy()
        {
            for (int i = 0; i < State.Countries.Count; i++)
            {
                CountryState country = State.Countries[i];
                int baseIncome = 1 + country.Industry / 50;
                int income = country.Iso3 == State.PlayerIso3
                    ? GetCurrentDifficulty().Modifiers.GetMonthlyIncome(baseIncome)
                    : baseIncome;
                country.Treasury += income;
                if (country.Energy < 30)
                {
                    country.Industry -= 2;
                    country.Cohesion -= 2;
                    if (country.Iso3 == State.PlayerIso3)
                        AddLog("Экономика", country.Iso3, "Низкое снабжение снизило производство и согласие.");
                }
                if (State.GlobalTension >= 75)
                    country.Cohesion -= 1;
                country.ClampIndices();
            }
        }

        private void RunAiCountries()
        {
            DifficultyModifiers modifiers = GetCurrentDifficulty().Modifiers;
            bool runMain = modifiers.ShouldRunAiAction(State.Month);
            bool runBonus = modifiers.ShouldRunAiBonusAction(State.Month);
            if (!runMain && !runBonus)
                return;

            DeterministicRandom random = new DeterministicRandom(State.RngState);
            for (int i = 0; i < State.Countries.Count; i++)
            {
                CountryState country = State.Countries[i];
                if (country.Iso3 == State.PlayerIso3)
                    continue;
                if (runMain)
                    RunAiCountry(country, random);
                if (runBonus)
                {
                    int bonusRoll;
                    RunAiEconomicDecision(country, random, 1, out bonusRoll);
                    country.ClampIndices();
                }
                country.LastAiActionMonth = State.Month;
            }
            State.RngState = random.State;
        }

        private void RunAiCountry(CountryState country, DeterministicRandom random)
        {
            int choiceRoll;
            RunAiEconomicDecision(country, random, 0, out choiceRoll);

            int partnerIndex = random.Next(0, State.Countries.Count - 1);
            CountryState partner = null;
            for (int i = 0; i < State.Countries.Count; i++)
            {
                if (State.Countries[i].Iso3 == country.Iso3)
                    continue;
                if (partnerIndex == 0)
                {
                    partner = State.Countries[i];
                    break;
                }
                partnerIndex--;
            }
            if (partner != null && choiceRoll >= 88)
            {
                int relation = country.GetRelation(partner.Iso3) + 3;
                country.SetRelation(partner.Iso3, relation);
                partner.SetRelation(country.Iso3, relation);
                AddLog("Дипломатия", country.Iso3, country.DisplayName + " улучшает отношения: " + partner.DisplayName + ".");
            }
            else if (partner != null && choiceRoll <= 4 && State.GlobalTension >= 40)
            {
                country.SetTradeRestriction(partner.Iso3, true);
                int relation = country.GetRelation(partner.Iso3) - 5;
                country.SetRelation(partner.Iso3, relation);
                partner.SetRelation(country.Iso3, relation);
                State.GlobalTension += 2;
                AddLog("Торговля", country.Iso3, country.DisplayName + " вводит игровое торговое ограничение: " + partner.DisplayName + ".");
            }

            TryAiLunarMission(country);
            country.ClampIndices();
        }

        private void RunAiEconomicDecision(CountryState country, DeterministicRandom random, int decisionIndex, out int choiceRoll)
        {
            choiceRoll = random.Next(0, 100);
            string action = ChooseAiAction(country, choiceRoll, decisionIndex);
            if (!IsAiActionLegal(country, action))
                action = FindAffordableAiAction(country, action);

            int cost;
            string text;
            if (!TryApplyAiAction(country, action, out cost, out text))
            {
                action = "reserve";
                TryApplyAiAction(country, action, out cost, out text);
            }
            if (action == "research")
                State.AiRace = Math.Min(100, State.AiRace + 1);
            AddLog("Ход страны", country.Iso3, country.DisplayName + ": " +
                (decisionIndex == 0 ? string.Empty : "бонусное решение: ") + text);
        }

        private string ChooseAiAction(CountryState country, int choiceRoll, int decisionIndex)
        {
            // Аварийные приоритеты не зависят от броска качества.
            if (country.Treasury < 12)
                return "reserve";
            if (country.Cohesion < 35 || country.Legitimacy < 30)
                return "welfare";
            if (country.Energy < 40)
                return "energy";

            string preferred = GetPreferredAiAction(country, choiceRoll);
            int qualityRoll = DeterministicRandom.PercentRoll(State.Seed,
                "ai_quality:" + country.Iso3 + ":" + State.Month + ":" + decisionIndex);
            if (GetCurrentDifficulty().Modifiers.UsePreferredAiAction(qualityRoll))
                return preferred;

            string alternative = GetWeightedAiAction(choiceRoll);
            if (alternative != preferred && IsAiActionLegal(country, alternative))
                return alternative;
            return FindAffordableAiAction(country, preferred);
        }

        private string GetPreferredAiAction(CountryState country, int choiceRoll)
        {
            if (State.Act >= 7 && country.Research < 72)
                return "research";
            if (State.Act >= 6)
                return "space";
            return GetWeightedAiAction(choiceRoll);
        }

        private static string GetWeightedAiAction(int choiceRoll)
        {
            if (choiceRoll < 20)
                return "industry";
            if (choiceRoll < 35)
                return "energy";
            if (choiceRoll < 45)
                return "welfare";
            if (choiceRoll < 65)
                return "research";
            return "space";
        }

        private static string FindAffordableAiAction(CountryState country, string excludedAction)
        {
            string[] alternatives = { "industry", "energy", "welfare", "research", "space" };
            for (int i = 0; i < alternatives.Length; i++)
            {
                if (alternatives[i] != excludedAction && IsAiActionLegal(country, alternatives[i]))
                    return alternatives[i];
            }
            return IsAiActionLegal(country, excludedAction) ? excludedAction : "reserve";
        }

        private static bool IsAiActionLegal(CountryState country, string action)
        {
            switch (action)
            {
                case "reserve": return true;
                case "industry": return country.Treasury >= 8;
                case "energy": return country.Treasury >= 7;
                case "welfare": return country.Treasury >= 6;
                case "research": return country.Treasury >= 8;
                case "space": return country.Treasury >= 10;
                default: return false;
            }
        }

        private static bool TryApplyAiAction(CountryState country, string action, out int cost, out string text)
        {
            cost = 0;
            text = "консолидирует бюджет";
            if (!IsAiActionLegal(country, action))
                return false;

            switch (action)
            {
                case "reserve":
                    country.Treasury += 6; country.Cohesion -= 1; text = "консолидирует резерв"; return true;
                case "industry":
                    cost = 8; country.Treasury -= cost; country.Industry += 7; country.Energy -= 1;
                    text = "инвестирует в производство"; return true;
                case "energy":
                    cost = 7; country.Treasury -= cost; country.Energy += 8;
                    text = "укрепляет снабжение"; return true;
                case "welfare":
                    cost = 6; country.Treasury -= cost; country.Cohesion += 6; country.Legitimacy += 3;
                    text = "поддерживает внутреннее согласие"; return true;
                case "research":
                    cost = 8; country.Treasury -= cost; country.Research += 8;
                    text = "финансирует исследования"; return true;
                case "space":
                    cost = 10; country.Treasury -= cost; country.LunarProgram += 9; country.Research += 2;
                    text = "развивает лунную программу"; return true;
                default:
                    return false;
            }
        }

        private void TryAiLunarMission(CountryState country)
        {
            if (State.Act < 8 || country.LunarMissionAttempts > 0 || country.LunarProgram < 55 ||
                country.Research < 55 || country.Industry < 55 || country.Treasury < 15)
                return;

            country.Treasury -= 15;
            country.LunarMissionAttempts = 1;
            int reliability = 20 + (int)(country.LunarProgram * 0.45 + country.Research * 0.20 + country.Industry * 0.15);
            reliability = Clamp(reliability, 5, 95);
            int roll = DeterministicRandom.PercentRoll(State.Seed, "ai:" + country.Iso3 + ":" + State.Month + ":lunar");
            country.LunarMissionSucceeded = roll <= reliability;
            string result = country.LunarMissionSucceeded ? "успешно завершает" : "не завершает";
            AddLog("Луна", country.Iso3, country.DisplayName + " " + result + " игровую лунную миссию: надёжность " + reliability + "%, бросок " + roll + ".");
            OperationState operation = StartOperation("ai_lunar", "Лунная миссия: " + country.DisplayName, country.Iso3, string.Empty, 1,
                "Автономная миссия страны; результат отражён в журнале.");
            if (operation != null && country.LunarMissionSucceeded)
                State.GlobalTension = Math.Max(0, State.GlobalTension - 2);
        }

        private void ProcessScheduledEffects()
        {
            for (int i = State.ScheduledEffects.Count - 1; i >= 0; i--)
            {
                ScheduledEffect scheduled = State.ScheduledEffects[i];
                if (scheduled.DueMonth > State.Month)
                    continue;
                State.ScheduledEffects.RemoveAt(i);
                ApplyEffectNow(scheduled.Effect, scheduled.TargetIso3);
                AddLog("Последствие", scheduled.TargetIso3, "Отложенный эффект: " + GetTargetLabel(scheduled.Effect.Target) + " " + FormatSigned(scheduled.Effect.Min) + ".");
            }
        }

        private void ProcessScheduledEvents()
        {
            for (int i = State.ScheduledEvents.Count - 1; i >= 0; i--)
            {
                ScheduledEvent scheduled = State.ScheduledEvents[i];
                if (scheduled.DueMonth > State.Month)
                    continue;
                State.ScheduledEvents.RemoveAt(i);
                QueueEvent(scheduled.EventId);
            }
        }

        private void UpdateDebtCrisis()
        {
            CountryState player = State.GetPlayer();
            if (player.Treasury <= 5)
            {
                State.DebtCrisisMonths++;
                if (State.DebtCrisisMonths == 1)
                    AddLog("Предупреждение", player.Iso3, "Долговой кризис: если бюджет останется не выше 5 ещё один месяц, кампания завершится поражением.");
                if (State.DebtCrisisMonths >= 2)
                    Finish(false, "ending_debt_crisis", "Долговой разрыв", "Бюджет два месяца подряд оставался в критической зоне.");
            }
            else
            {
                State.DebtCrisisMonths = 0;
            }
        }

        private void CheckImmediateFailure()
        {
            if (State.IsFinished)
                return;
            CountryState player = State.GetPlayer();
            if (player.Legitimacy <= 0 || player.Cohesion <= 0)
            {
                Finish(false, "ending_internal_fracture", "Разрыв вектора", "Мандат или согласие страны достигли нуля.");
                return;
            }
            if (State.GlobalTension >= 100)
                Finish(false, "ending_global_escalation", "Неуправляемая эскалация", "Глобальная напряжение достигла 100.");
        }

        private void UpdateGoals(int throughAct)
        {
            CountryDefinition definition = CountryCatalog.Get(State.PlayerIso3);
            for (int i = 0; i < definition.Goals.Count; i++)
            {
                GoalDefinition goal = definition.Goals[i];
                if (goal.DueAct > throughAct)
                    continue;
                GoalResult result = null;
                for (int j = 0; j < State.GoalResults.Count; j++)
                {
                    if (State.GoalResults[j].Id == goal.Id)
                        result = State.GoalResults[j];
                }
                if (result == null)
                {
                    result = new GoalResult { Id = goal.Id, Description = goal.Description };
                    State.GoalResults.Add(result);
                }
                if (result.Evaluated)
                    continue;
                result.Completed = EvaluateGoal(goal.Id);
                result.Evaluated = true;
                AddLog("Цель", State.PlayerIso3, goal.Title + ": " + (result.Completed ? "выполнено." : "не выполнено к контрольному акту."));
            }
        }

        private bool EvaluateGoal(string id)
        {
            CountryState player = State.GetPlayer();
            switch (id)
            {
                case "obj_rus_energy": return player.Energy >= 70;
                case "obj_rus_cohesion": return player.Cohesion >= 60;
                case "obj_rus_module": return State.HasFlag("own_lunar_module");
                case "obj_usa_network": return State.CoalitionMembers.Count >= 3;
                case "obj_usa_ai_rule": return State.HasFlag("ai_governance") || State.HasFlag("ai_open_standard");
                case "obj_usa_mandate": return player.Legitimacy >= 50;
                case "obj_chn_industry": return player.Industry >= 75;
                case "obj_chn_research": return player.Research >= 70;
                case "obj_chn_moon": return State.LunarReadiness >= 75 && State.HasFlag("own_lunar_architecture");
                case "obj_ind_balance": return CountTechnologyAgreements() >= 2;
                case "obj_ind_mandate": return player.Legitimacy >= 60 && player.Cohesion >= 55;
                case "obj_ind_moon": return State.Mission.Attempted && !State.HasFlag("dependent_partner");
                case "obj_deu_industry": return player.Industry >= 65;
                case "obj_deu_rules": return State.HasFlag("trade_compact") || State.HasFlag("ai_open_standard") || State.HasFlag("ai_governance");
                case "obj_deu_tension": return State.GlobalTension <= 45;
                case "obj_fra_autonomy": return State.HasFlag("strategic_autonomy");
                case "obj_fra_influence": return player.Influence >= 60 && player.Defense >= 60;
                case "obj_fra_moon": return State.HasFlag("lunar_leader") || State.HasFlag("lunar_equal_role");
                case "obj_bra_budget": return player.Treasury >= 50;
                case "obj_bra_bridge": return State.CoalitionId == "coal_resource_bridge" || CountTechnologyAgreements() >= 2;
                case "obj_bra_share": return State.HasFlag("scientific_credit");
                case "obj_jpn_research": return player.Research >= 75;
                case "obj_jpn_safety": return State.HasFlag("ai_safety_verified") && !State.HasFlag("ai_safety_debt") && !State.HasFlag("critical_ai_debt");
                case "obj_jpn_moon": return State.LunarReadiness >= 70 && State.HasFlag("own_lunar_module");
                default: return false;
            }
        }

        private int CountTechnologyAgreements()
        {
            int count = 0;
            const string prefix = "tech_agreement_";
            for (int i = 0; i < State.Flags.Count; i++)
            {
                if (State.Flags[i].StartsWith(prefix, StringComparison.Ordinal))
                    count++;
            }
            return count;
        }

        private bool EvaluateCondition(ConditionDefinition condition)
        {
            if (condition.Path.StartsWith("flags_not.", StringComparison.Ordinal))
                return !State.HasFlag(condition.Path.Substring(10));
            if (condition.Path.StartsWith("flags.", StringComparison.Ordinal))
                return State.HasFlag(condition.Path.Substring(6));

            int actual = ReadConditionValue(condition.Path);
            switch (condition.Operator)
            {
                case ">=": return actual >= condition.Value;
                case "<=": return actual <= condition.Value;
                case ">": return actual > condition.Value;
                case "<": return actual < condition.Value;
                case "!=": return actual != condition.Value;
                default: return actual == condition.Value;
            }
        }

        private int ReadConditionValue(string path)
        {
            if (path.StartsWith("country.", StringComparison.Ordinal))
                return GetStat(State.GetPlayer(), path.Substring(8));
            if (path.StartsWith("run.", StringComparison.Ordinal))
                return GetRunStat(path.Substring(4));
            if (path.StartsWith("relations.", StringComparison.Ordinal))
                return State.GetPlayer().GetRelation(path.Substring(10));
            if (path == "coalition.count")
                return State.CoalitionMembers.Count;
            if (path == "mission.attempted")
                return State.Mission.Attempted ? 1 : 0;
            return 0;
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
                case "lunar_program": return country.LunarProgram;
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
                case "lunar_program": country.LunarProgram = value; break;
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

        private bool ValidateLoadedState(CampaignState loaded, out string reason)
        {
            reason = string.Empty;
            if (loaded == null)
            {
                reason = "Состояние кампании пусто.";
                return false;
            }
            if (loaded.SaveVersion != CampaignState.CurrentSaveVersion || !CountryCatalog.IsSupported(loaded.PlayerIso3))
            {
                reason = "Сохранение имеет неподдерживаемую версию или страну.";
                return false;
            }
            if (loaded.Countries == null || loaded.Countries.Count != 8 || loaded.GetPlayer() == null ||
                loaded.PendingEventIds == null || loaded.Flags == null || loaded.ScheduledEffects == null || loaded.ScheduledEvents == null)
            {
                reason = "Сохранение не содержит полное состояние восьми стран.";
                return false;
            }
            for (int i = 0; i < loaded.Countries.Count; i++)
            {
                CountryState country = loaded.Countries[i];
                if (country == null || !CountryCatalog.IsSupported(country.Iso3))
                {
                    reason = "Сохранение содержит неизвестную игровую страну.";
                    return false;
                }
                if (country.Relations == null) country.Relations = new List<RelationState>();
                if (country.TradeRestrictions == null) country.TradeRestrictions = new List<string>();
            }
            if (loaded.PresentedEventIds == null) loaded.PresentedEventIds = new List<string>();
            if (loaded.CompletedEventIds == null) loaded.CompletedEventIds = new List<string>();
            if (loaded.ChoiceHistory == null) loaded.ChoiceHistory = new List<ChoiceRecord>();
            if (loaded.Log == null) loaded.Log = new List<LogEntry>();
            if (loaded.Operations == null) loaded.Operations = new List<OperationState>();
            if (loaded.GoalResults == null) loaded.GoalResults = new List<GoalResult>();
            if (loaded.CoalitionMembers == null) loaded.CoalitionMembers = new List<string>();
            for (int i = 0; i < loaded.PendingEventIds.Count; i++)
            {
                if (EventCatalog.Find(loaded.PendingEventIds[i], loaded.PlayerIso3) == null)
                {
                    reason = "Сохранение ссылается на неизвестное событие.";
                    return false;
                }
            }
            if (loaded.Month < 1 || loaded.Month > 24 || loaded.Act != ((loaded.Month - 1) / 3) + 1)
            {
                reason = "В сохранении нарушена последовательность месяца и акта.";
                return false;
            }
            if (loaded.RngState == 0)
                loaded.RngState = loaded.Seed == 0 ? unchecked((int)0x6D2B79F5) : loaded.Seed;
            if (loaded.Mission == null)
                loaded.Mission = new MissionResult();
            return true;
        }

        private DifficultyDefinition GetCurrentDifficulty()
        {
            DifficultyDefinition definition;
            if (State != null && DifficultyCatalog.TryGet(State.DifficultyId, out definition))
                return definition;
            return DifficultyCatalog.Default;
        }

        private static void NormalizeLoadedDifficulty(CampaignState loaded)
        {
            DifficultyDefinition definition;
            if (!DifficultyCatalog.TryGet(loaded.DifficultyId, out definition))
            {
                // В save v1 поля отсутствовали: только такие записи получают новый полный резерв.
                definition = DifficultyCatalog.Default;
                loaded.DifficultyId = definition.Id.ToString();
                loaded.EmergencyReserveRemaining = definition.Modifiers.EmergencyReserveAmount;
                return;
            }

            loaded.DifficultyId = definition.Id.ToString();
            loaded.EmergencyReserveRemaining = Clamp(loaded.EmergencyReserveRemaining,
                0, definition.Modifiers.EmergencyReserveAmount);
        }

        private bool EnsureActive(out string reason)
        {
            reason = string.Empty;
            if (State == null)
            {
                reason = "Сначала начните новую кампанию или загрузите сохранение.";
                return false;
            }
            if (State.IsFinished)
            {
                reason = "Кампания уже завершена: " + State.EndingTitle + ".";
                return false;
            }
            return true;
        }

        private bool Fail(out string reason, string text)
        {
            reason = text;
            LastError = text;
            return false;
        }

        internal OperationState StartOperation(string kind, string title, string countryIso3, string targetIso3, int durationMonths, string summary)
        {
            OperationState operation = new OperationState
            {
                Id = "operation_" + (State.Operations.Count + 1),
                Kind = kind,
                Title = title,
                CountryIso3 = countryIso3,
                TargetIso3 = targetIso3,
                StartMonth = State.Month,
                DurationMonths = durationMonths,
                Summary = summary
            };
            State.Operations.Add(operation);
            AddLog("Операция", countryIso3, title + ". " + summary);
            if (OperationStarted != null)
                OperationStarted(operation);
            return operation;
        }

        internal void AddLog(string category, string countryIso3, string text)
        {
            LogEntry entry = new LogEntry
            {
                Month = State.Month,
                Act = State.Act,
                Category = category,
                CountryIso3 = countryIso3,
                Text = text
            };
            State.Log.Add(entry);
            if (LogAdded != null)
                LogAdded(entry);
        }

        private void Finish(bool victory, string endingId, string title, string reason)
        {
            if (State.IsFinished)
                return;
            State.IsFinished = true;
            State.IsVictory = victory;
            State.EndingId = endingId;
            State.EndingTitle = title;
            State.EndingReason = reason;
            State.PendingEventIds.Clear();
            AddLog("Финал", State.PlayerIso3, title + ". " + reason);
        }

        private void NotifyStateChanged()
        {
            if (StateChanged != null)
                StateChanged(State);
        }

        internal static string GetTargetLabel(string target)
        {
            switch (target)
            {
                case "country.treasury": return "Бюджет";
                case "country.legitimacy": return "Мандат";
                case "country.cohesion": return "Согласие";
                case "country.industry": return "Производство";
                case "country.energy": return "Снабжение";
                case "country.research": return "Исследования";
                case "country.defense": return "Сдерживание";
                case "country.influence": return "Влияние";
                case "country.lunar_program": return "Лунная программа";
                case "run.global_tension": return "Глобальная напряжение";
                case "run.ai_race": return "Гонка ИИ";
                case "run.lunar_readiness": return "Лунная готовность";
                default: return target;
            }
        }

        internal static string FormatSigned(int value)
        {
            return value > 0 ? "+" + value : value.ToString();
        }

        internal static int Clamp(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }
    }
}
