using System;
using System.Collections.Generic;

namespace SovereignVector.Core
{
    public sealed partial class CampaignEngine
    {
        public IReadOnlyList<ActionDefinition> GetEconomicActions()
        {
            return ActionCatalog.Economic;
        }

        public IReadOnlyList<CountryDefinition> GetCountryDefinitions()
        {
            return CountryCatalog.All;
        }

        public IReadOnlyList<CoalitionDefinition> GetCoalitions()
        {
            return ActionCatalog.AvailableCoalitions;
        }

        public string GetChoiceUnavailableReason(string choiceId)
        {
            EventDefinition current;
            if (!TryGetCurrentEvent(out current))
                return "Сейчас нет доступного события.";
            for (int i = 0; i < current.Choices.Count; i++)
            {
                if (current.Choices[i].Id != choiceId)
                    continue;
                string reason;
                return CanAfford(current.Choices[i], out reason) ? string.Empty : reason;
            }
            return "Этот вариант не принадлежит текущему событию.";
        }

        public bool CanAfford(string economicActionId, out string reason)
        {
            reason = string.Empty;
            if (!EnsureActive(out reason))
                return false;
            ActionDefinition action = ActionCatalog.GetEconomic(economicActionId);
            if (action == null)
            {
                reason = "Неизвестное экономическое действие. Доступны industry, energy, welfare, research и space.";
                return false;
            }
            if (State.EconomicActionsUsed >= 1)
            {
                reason = "В этом месяце уже выполнено одно экономическое действие.";
                return false;
            }
            if (State.GetPlayer().Treasury < action.TreasuryCost)
            {
                reason = "Недостаточно бюджета: нужно " + action.TreasuryCost + ", доступно " + State.GetPlayer().Treasury + ".";
                return false;
            }
            return true;
        }

        public bool PerformEconomicAction(string economicActionId)
        {
            string reason;
            return PerformEconomicAction(economicActionId, out reason);
        }

        public bool PerformEconomicAction(string economicActionId, out string reason)
        {
            LastError = string.Empty;
            if (!CanAfford(economicActionId, out reason))
            {
                LastError = reason;
                return false;
            }

            ActionDefinition action = ActionCatalog.GetEconomic(economicActionId);
            CountryState player = State.GetPlayer();
            player.Treasury -= action.TreasuryCost;
            for (int i = 0; i < action.Effects.Count; i++)
                ApplyEffectNow(action.Effects[i], player.Iso3);
            State.EconomicActionsUsed = 1;
            State.ClampIndices();
            StartOperation("economy", action.Title, player.Iso3, string.Empty, 1, action.Description);
            AddLog("Экономика", player.Iso3, action.Title + ": бюджет −" + action.TreasuryCost + ".");
            CheckImmediateFailure();
            NotifyStateChanged();
            return true;
        }

        public bool UseEmergencyReserve(out string reason)
        {
            LastError = string.Empty;
            if (!EnsureActive(out reason))
            {
                LastError = reason;
                return false;
            }

            CountryState player = State.GetPlayer();
            int amount = State.EmergencyReserveRemaining;
            if (player == null || amount <= 0)
                return Fail(out reason, "Одноразовый аварийный резерв недоступен или уже израсходован.");
            if (player.Treasury >= 100)
                return Fail(out reason, "Казна уже заполнена; аварийный резерв не израсходован.");

            int credited = Math.Min(amount, 100 - player.Treasury);
            player.Treasury += credited;
            State.EmergencyReserveRemaining = 0;
            State.ClampIndices();
            reason = "Аварийный резерв использован: зачислено " + credited + ", остаток 0.";
            AddLog("Резерв", player.Iso3, reason + " Резерв не восстанавливается между актами.");
            NotifyStateChanged();
            return true;
        }

        public bool Negotiate(string targetIso3)
        {
            string reason;
            return Negotiate(targetIso3, out reason);
        }

        public bool Negotiate(string targetIso3, out string reason)
        {
            LastError = string.Empty;
            if (!EnsureActive(out reason))
            {
                LastError = reason;
                return false;
            }
            CountryState player = State.GetPlayer();
            CountryState target = State.GetCountry(targetIso3 == null ? null : targetIso3.ToUpperInvariant());
            if (target == null || target.Iso3 == player.Iso3)
            {
                reason = "Выберите одну из семи других игровых стран.";
                LastError = reason;
                return false;
            }
            string flag = "tech_agreement_" + target.Iso3;
            if (State.HasFlag(flag))
            {
                reason = "Технологический договор с этой страной уже действует.";
                LastError = reason;
                return false;
            }
            if (player.HasTradeRestriction(target.Iso3) || target.HasTradeRestriction(player.Iso3))
            {
                reason = "Сначала снимите взаимные торговые ограничения.";
                LastError = reason;
                return false;
            }
            if (player.Treasury < 4)
            {
                reason = "Для переговоров нужно 4 единицы бюджета.";
                LastError = reason;
                return false;
            }

            player.Treasury -= 4;
            player.Influence += 3;
            player.Research += 2;
            target.Research += 1;
            int relation = player.GetRelation(target.Iso3) + 12;
            player.SetRelation(target.Iso3, relation);
            target.SetRelation(player.Iso3, relation);
            State.SetFlag(flag, true);
            State.ClampIndices();
            StartOperation("diplomacy", "Технологические переговоры: " + target.DisplayName, player.Iso3, target.Iso3, 1,
                "Бюджет −4, отношения +12, влияние +3, исследования +2.");
            CheckImmediateFailure();
            NotifyStateChanged();
            return true;
        }

        public bool SetTradeRestriction(string targetIso3, bool restricted)
        {
            string reason;
            return SetTradeRestriction(targetIso3, restricted, out reason);
        }

        public bool SetTradeRestriction(string targetIso3, bool restricted, out string reason)
        {
            LastError = string.Empty;
            if (!EnsureActive(out reason))
            {
                LastError = reason;
                return false;
            }
            CountryState player = State.GetPlayer();
            CountryState target = State.GetCountry(targetIso3 == null ? null : targetIso3.ToUpperInvariant());
            if (target == null || target.Iso3 == player.Iso3)
            {
                reason = "Выберите одну из семи других игровых стран.";
                LastError = reason;
                return false;
            }
            if (player.HasTradeRestriction(target.Iso3) == restricted)
            {
                reason = restricted ? "Такое ограничение уже действует." : "Торговое ограничение с этой страной не действует.";
                LastError = reason;
                return false;
            }
            if (restricted && player.Treasury < 3)
            {
                reason = "Для введения ограничения нужно 3 единицы бюджета.";
                LastError = reason;
                return false;
            }

            player.SetTradeRestriction(target.Iso3, restricted);
            target.SetTradeRestriction(player.Iso3, restricted);
            if (restricted)
            {
                player.Treasury -= 3;
                player.Industry += 2;
                State.GlobalTension += 6;
                int relation = player.GetRelation(target.Iso3) - 18;
                player.SetRelation(target.Iso3, relation);
                target.SetRelation(player.Iso3, relation);
                Effect delayed = new Effect
                {
                    Target = "country.treasury", Operation = "add", Min = -3, Max = -3,
                    Distribution = "uniform", DelayMonths = 1
                };
                ResolveEffect(delayed, "trade/" + target.Iso3, player.Iso3);
                StartOperation("trade", "Торговое ограничение: " + target.DisplayName, player.Iso3, target.Iso3, 1,
                    "Бюджет −3 сейчас и −3 в следующем месяце, отношения −18, напряжение +6.");
            }
            else
            {
                State.GlobalTension -= 3;
                int relation = player.GetRelation(target.Iso3) + 6;
                player.SetRelation(target.Iso3, relation);
                target.SetRelation(player.Iso3, relation);
                StartOperation("trade", "Снятие ограничения: " + target.DisplayName, player.Iso3, target.Iso3, 1,
                    "Отношения +6, напряжение −3.");
            }
            State.ClampIndices();
            CheckImmediateFailure();
            NotifyStateChanged();
            return true;
        }

        public bool ResolveMilitaryIncident(string choiceId)
        {
            string reason;
            return ResolveMilitaryIncident(choiceId, out reason);
        }

        public bool ResolveMilitaryIncident(string choiceId, out string reason)
        {
            reason = string.Empty;
            EventDefinition current;
            if (!TryGetCurrentEvent(out current) || (current.Id != "evt_act06_incident" && current.Id != "evt_act06_resolution"))
            {
                reason = "Военное решение доступно только во время двухшагового события акта 6.";
                LastError = reason;
                return false;
            }
            return ApplyChoice(choiceId, out reason);
        }
    }
}
