using System;
using System.Collections.Generic;
using System.Globalization;

namespace SovereignVector.International
{
    public sealed partial class InternationalEngine
    {
        public InternationalState State { get; private set; }

        public InternationalEngine()
        {
            State = new InternationalState();
        }

        public InternationalEngine(InternationalState loadedState) : this()
        {
            string reason;
            TryLoad(loadedState, out reason);
        }

        public bool TryLoad(InternationalState loadedState, out string reason)
        {
            if (loadedState == null)
            {
                reason = "Состояние не задано; текущая игра не изменена.";
                return false;
            }
            if (loadedState.schemaVersion != 1)
            {
                reason = "Неподдерживаемая версия сохранения; текущая игра не изменена.";
                return false;
            }
            if (string.IsNullOrEmpty(loadedState.gameId) || Array.IndexOf(InternationalIds.Countries, loadedState.selectedCountry) < 0)
            {
                reason = "Сохранение не содержит корректной игры и выбранной страны; текущая игра не изменена.";
                return false;
            }
            InternationalCatalog.Normalize(loadedState);
            State = loadedState;
            reason = string.Empty;
            return true;
        }

        public ActionResult StartNew(string playerIso3, int seed)
        {
            if (Array.IndexOf(InternationalIds.Countries, playerIso3) < 0)
                return Reject("INVALID_COUNTRY", "Выберите RUS, USA, CHN, IND, DEU, FRA, BRA или JPN.", null);
            State = InternationalCatalog.Create(playerIso3, seed);
            var result = Accept("NEW_GAME", "Новый международный сценарий", "Создан 24-месячный GAME-сценарий. Все членства и значения сценарные.", State.gameId);
            AddEvent(result, "GAME_STARTED", playerIso3, "Все кризисы и персоны вымышлены; юридические результаты не случайны.", "GAME");
            ActivateCrises(result);
            return result;
        }

        public ActionResult AdvanceMonth()
        {
            string reason;
            return ExecuteAction(InternationalActions.AdvanceMonth, State == null ? null : State.gameId, out reason);
        }

        public List<OrganizationDto> GetOrganizations()
        {
            var rows = new List<OrganizationDto>();
            if (State == null) return rows;
            State.EnsureLists();
            CountryState player = Player;
            for (int i = 0; i < InternationalIds.Organizations.Length; i++)
            {
                string id = InternationalIds.Organizations[i];
                OrgState org = InternationalCatalog.FindOrg(State, id);
                if (org == null) continue;
                string access = InternationalCatalog.Access(player, id);
                rows.Add(new OrganizationDto
                {
                    organizationId = id,
                    Title = InternationalCatalog.OrgTitle(id),
                    Description = InternationalCatalog.OrgDescription(id),
                    valueStatus = InternationalIds.GameValueStatus,
                    status = OrgAvailable(org) ? "AVAILABLE" : "UNAVAILABLE",
                    accessRole = access,
                    isMember = InternationalCatalog.IsMember(player, id),
                    canVote = InternationalCatalog.CanVote(player, id) && org.eligibleVoterIds.Contains(State.selectedCountry),
                    eligibleVoterCount = org.eligibleVoterIds.Count
                });
            }
            return rows;
        }

        public List<AvailableActionDto> GetAvailableActions()
        {
            var actions = new List<AvailableActionDto>();
            if (!Initialized || State.isCompleted) return actions;
            CountryState player = Player;

            AddMandatoryActions(actions);
            for (int i = 0; i < State.resolutions.Count; i++)
            {
                ResolutionState r = State.resolutions[i];
                if (r == null || r.status != "VOTING" || r.votingMonth > State.month) continue;
                if (!Eligible(r.organizationId, State.selectedCountry)) continue;
                bool alreadyLocked = false;
                for (int j = 0; j < r.positions.Count; j++)
                    if (r.positions[j].countryCode == State.selectedCountry && r.positions[j].locked) alreadyLocked = true;
                if (alreadyLocked) continue;
                Add(actions, InternationalActions.VoteYes, r.resolutionId, "Поддержать резолюцию", "Зафиксировать голос ЗА; итог будет подсчитан без случайности.", 0, false);
                Add(actions, InternationalActions.VoteNo, r.resolutionId, "Голосовать против", "Зафиксировать голос ПРОТИВ.", 0, false);
                Add(actions, InternationalActions.VoteAbstain, r.resolutionId, "Воздержаться", "Зафиксировать воздержание без изменения юрисдикции.", 0, false);
                if (InternationalCatalog.Access(player, "UNSC") == "PERMANENT_VETO_GAME" && r.organizationId == "UNSC")
                    Add(actions, InternationalActions.VetoResolution, r.resolutionId, "Наложить вето", "Вето применяется только в GAME-Совете Безопасности.", 0, false);
            }

            AddResolutionActions(actions, player);
            AddSanctionsAndCoalitionActions(actions);
            AddEconomicActions(actions, player);
            AddDiplomacyActions(actions, player);
            AddLegalActions(actions, player);

            CrisisState crisis = ActiveCrisis();
            Add(actions, InternationalActions.DiplomaticNote, crisis == null ? State.selectedCountry : crisis.crisisId,
                "Направить дипломатическую ноту", "Бесплатный безопасный ход: сохраняет переговоры без юридических обязательств.", 0, false);
            Add(actions, InternationalActions.AdvanceMonth, State.gameId, "Завершить месяц",
                "Применить безопасные таймауты, голосования и сроки; доступно даже при 0 AP.", 0, false);
            return actions;
        }

        public ActionResult ExecuteAction(string actionId, string targetId, out string reason)
        {
            if (State == null)
            {
                ActionResult missing = Reject("STATE_NOT_INITIALIZED", "Сначала начните или загрузите игру.", null);
                reason = missing.description;
                return missing;
            }
            string commandId = "auto:" + State.nextCommandSerial.ToString(CultureInfo.InvariantCulture);
            State.nextCommandSerial++;
            var command = new CommandEnvelope
            {
                commandId = commandId,
                gameId = State.gameId,
                month = State.month,
                actorId = State.selectedCountry,
                type = actionId,
                payload = targetId,
                expectedRevision = State.revision
            };
            ActionResult result = ExecuteCommand(command);
            reason = result.description;
            return result;
        }

        public ActionResult ExecuteCommand(CommandEnvelope command)
        {
            if (command == null || string.IsNullOrEmpty(command.commandId))
                return Reject("INVALID_COMMAND", "Команда должна содержать commandId.", null);
            ActionResult previous = FindProcessed(command.commandId);
            if (previous != null) return previous;
            if (!Initialized)
                return Reject("STATE_NOT_INITIALIZED", "Сначала начните новую игру.", null);
            if (command.gameId != State.gameId || command.month != State.month || command.actorId != State.selectedCountry)
                return Reject("COMMAND_CONTEXT_MISMATCH", "Игра, месяц или актёр команды не совпадают с текущим состоянием.", null);
            if (command.expectedRevision != State.revision)
                return Reject("REVISION_CONFLICT", "Состояние изменилось; повторно получите доступные действия.", null);

            ActionResult result;
            if (!IsAvailable(command.type, command.payload))
            {
                string code = command.type == InternationalActions.ProposeResolution && InternationalCatalog.FindOrg(State, OrgFromTarget(command.payload)) == null
                    ? "ORG_UNAVAILABLE" : "ACTION_NOT_AVAILABLE";
                result = Reject(code, code == "ORG_UNAVAILABLE" ? "Организация недоступна; используйте дипломатическую ноту." : "Действие сейчас недоступно; AP не списаны.", command.payload);
                result.availableFallbacks.Add(InternationalActions.DiplomaticNote);
                result.availableFallbacks.Add(InternationalActions.AdvanceMonth);
            }
            else
            {
                result = Dispatch(command.type, command.payload);
            }
            result.nextRevision = State.revision;
            State.processedCommands.Add(new ProcessedCommandState { commandId = command.commandId, result = result });
            return result;
        }

        private CountryState Player { get { return InternationalCatalog.FindCountry(State, State.selectedCountry); } }
        private bool Initialized { get { return State != null && !string.IsNullOrEmpty(State.gameId) && Player != null; } }

        private ActionResult Dispatch(string actionId, string targetId)
        {
            switch (actionId)
            {
                case InternationalActions.ProposeResolution: return ProposeResolution(targetId);
                case InternationalActions.VoteYes: return CastVote(targetId, "YES");
                case InternationalActions.VoteNo: return CastVote(targetId, "NO");
                case InternationalActions.VoteAbstain: return CastVote(targetId, "ABSTAIN");
                case InternationalActions.VetoResolution: return CastVote(targetId, "VETO");
                case InternationalActions.EnactSanctions: return EnactSanctions(targetId);
                case InternationalActions.ReviewSanctions: return ReviewSanctions(targetId);
                case InternationalActions.FormCoalition: return FormCoalition(targetId);
                case InternationalActions.RequestAssistance: return RequestAssistance(targetId);
                case InternationalActions.NegotiateAssistance: return NegotiateAssistance(targetId);
                case InternationalActions.InitiateTradeDispute: return InitiateTradeDispute(targetId);
                case InternationalActions.AdvanceTradeDispute: return AdvanceTradeDispute(targetId);
                case InternationalActions.IssueSummitInvitation: return IssueInvitation(targetId);
                case InternationalActions.AcceptInvitation: return RespondInvitation(targetId, "ACCEPTED");
                case InternationalActions.RefuseInvitation: return RespondInvitation(targetId, "REFUSED");
                case InternationalActions.PostponeInvitation: return RespondInvitation(targetId, "POSTPONED");
                case InternationalActions.PlanVisit: return PlanVisit(targetId);
                case InternationalActions.AcceptVisit: return RespondVisit(targetId, "ACCEPTED");
                case InternationalActions.RefuseVisit: return RespondVisit(targetId, "REFUSED");
                case InternationalActions.PostponeVisit: return RespondVisit(targetId, "POSTPONED");
                case InternationalActions.CancelVisit: return CancelVisit(targetId);
                case InternationalActions.RerouteVisit: return RerouteVisit(targetId);
                case InternationalActions.RequestIccWarrant: return RequestIccWarrant(targetId);
                case InternationalActions.ChallengeIccAdmissibility: return ChallengeIcc(targetId);
                case InternationalActions.RequestArrestSurrender: return RequestArrestSurrender(targetId);
                case InternationalActions.AuthorizeSurrender: return DecideSurrender(targetId, actionId);
                case InternationalActions.RefuseSurrender: return DecideSurrender(targetId, actionId);
                case InternationalActions.DeferSurrender: return DecideSurrender(targetId, actionId);
                case InternationalActions.FileIcjCase: return FileIcjCase(targetId);
                case InternationalActions.RequestIcjProvisionalMeasures: return RequestIcjMeasures(targetId);
                case InternationalActions.ComplyIcj: return RespondIcj(targetId, "COMPLIANCE");
                case InternationalActions.ClarifyIcj: return RespondIcj(targetId, "CLARIFICATION");
                case InternationalActions.NoncomplyIcj: return RespondIcj(targetId, "NONCOMPLIANCE");
                case InternationalActions.ReferIcjUnsc: return RespondIcj(targetId, "UNSC_POLITICAL_REFERRAL");
                case InternationalActions.DiplomaticNote: return DiplomaticNote(targetId);
                case InternationalActions.AdvanceMonth: return AdvanceMonthInternal();
                default: return Reject("UNKNOWN_ACTION", "Неизвестное действие; состояние не изменено.", targetId);
            }
        }

        private bool IsAvailable(string actionId, string targetId)
        {
            List<AvailableActionDto> available = GetAvailableActions();
            for (int i = 0; i < available.Count; i++)
                if (available[i].actionId == actionId && available[i].targetId == targetId) return true;
            return false;
        }

        private ActionResult Accept(string code, string title, string description, string subjectId)
        {
            ActionResult result = new ActionResult { accepted = true, code = code, title = title, description = description, subjectId = subjectId };
            if (code != "NEW_GAME") State.revision++;
            result.nextRevision = State.revision;
            return result;
        }

        private ActionResult Reject(string code, string description, string subjectId)
        {
            return new ActionResult
            {
                accepted = false,
                code = code,
                title = "Действие не выполнено",
                description = description,
                subjectId = subjectId,
                nextRevision = State == null ? 0 : State.revision
            };
        }

        private bool SpendAp(ActionResult result, int amount)
        {
            if (State.actionPointsRemaining < amount) return false;
            State.actionPointsRemaining -= amount;
            return true;
        }

        private void Add(List<AvailableActionDto> actions, string id, string target, string title, string description, int cost, bool mandatory)
        {
            if (cost > State.actionPointsRemaining) return;
            for (int i = 0; i < actions.Count; i++)
                if (actions[i].actionId == id && actions[i].targetId == target) return;
            actions.Add(new AvailableActionDto { actionId = id, targetId = target, Title = title, Description = description, costAp = cost, mandatory = mandatory });
        }

        private ActionResult FindProcessed(string commandId)
        {
            for (int i = 0; i < State.processedCommands.Count; i++)
                if (State.processedCommands[i] != null && State.processedCommands[i].commandId == commandId)
                    return State.processedCommands[i].result;
            return null;
        }

        private EventRecord AddEvent(ActionResult result, string type, string actor, string payload, params string[] reasons)
        {
            var e = new EventRecord
            {
                eventId = "evt:" + State.nextEventSerial++.ToString("D6", CultureInfo.InvariantCulture),
                eventType = type,
                month = State.month,
                actorId = actor,
                payload = payload ?? string.Empty
            };
            if (reasons != null) e.reasonCodes.AddRange(reasons);
            State.eventLog.Add(e);
            if (result != null) result.events.Add(e);
            return e;
        }

        private string NextId(string prefix)
        {
            return prefix + ":" + State.nextEntitySerial++.ToString("D5", CultureInfo.InvariantCulture);
        }

        private void ApplyEffect(ActionResult result, GameplayEffect effect, string reasonCode)
        {
            if (effect == null) return;
            if (result != null) result.effects.Add(effect);
            if (effect.recipientId != null && effect.recipientId != State.selectedCountry) return;
            CountryState player = Player;
            string eventId = result != null && result.events.Count > 0 ? result.events[result.events.Count - 1].eventId : string.Empty;
            ApplyOne(result, effect.DeltaTreasury, "TREASURY", State.selectedCountry, 0, ref player.treasury, 0, 1000000, eventId, reasonCode, effect.description);
            ApplyOne(result, effect.DeltaLegitimacyDomestic, "LEGITIMACY_DOMESTIC", State.selectedCountry, 12, ref player.legitimacyDomestic, 0, 100, eventId, reasonCode, effect.description);
            ApplyOne(result, effect.DeltaLegitimacyInternational, "LEGITIMACY_INTERNATIONAL", State.selectedCountry, 12, ref player.legitimacyInternational, 0, 100, eventId, reasonCode, effect.description);
            ApplyOne(result, effect.DeltaDiplomaticRisk, "RISK", State.selectedCountry, 0, ref player.diplomaticRisk, 0, 100, eventId, reasonCode, effect.description);
            ApplyOne(result, effect.DeltaPoliticalCapital, "CAPITAL", State.selectedCountry, 0, ref player.politicalCapital, 0, 12, eventId, reasonCode, effect.description);
            ApplyOne(result, effect.DeltaReserveStress, "RESERVE_STRESS", State.selectedCountry, 0, ref player.reserveStress, 0, 100, eventId, reasonCode, effect.description);
            ApplyOne(result, effect.DeltaLegalExposure, "LEGAL_EXPOSURE", State.selectedCountry, 0, ref player.legalExposure, 0, 100, eventId, reasonCode, effect.description);
            if (effect.DeltaRelations != 0)
            {
                MetricState metric = EnsureMetric(player.relations, effect.targetId, 0);
                int value = metric.value;
                ApplyOne(result, effect.DeltaRelations, "RELATIONS", effect.targetId, 20, ref value, -100, 100, eventId, reasonCode, effect.description);
                metric.value = value;
            }
            if (effect.DeltaTrade != 0)
            {
                MetricState metric = EnsureMetric(player.trade, effect.targetId, 65);
                int value = metric.value;
                ApplyOne(result, effect.DeltaTrade, "TRADE", effect.targetId, 25, ref value, 0, 100, eventId, reasonCode, effect.description);
                metric.value = value;
                int severed = 0;
                for (int i = 0; i < player.trade.Count; i++) if (player.trade[i] != null && player.trade[i].value <= 0) severed++;
                if (severed > 1) State.hadMultipleTradeSeverances = true;
            }
        }

        private void ApplyOne(ActionResult result, int requested, string metric, string target, int cap, ref int field, int min, int max,
            string eventId, string reasonCode, string explanation)
        {
            if (requested == 0) return;
            int allowed = requested;
            if (cap > 0)
            {
                string key = metric + "|" + target;
                MonthlyDeltaState usage = null;
                for (int i = 0; i < State.monthlyDeltas.Count; i++) if (State.monthlyDeltas[i].key == key) usage = State.monthlyDeltas[i];
                if (usage == null)
                {
                    usage = new MonthlyDeltaState { key = key };
                    State.monthlyDeltas.Add(usage);
                }
                allowed = InternationalCatalog.Clamp(usage.applied + requested, -cap, cap) - usage.applied;
                usage.applied += allowed;
            }
            if (allowed != 0)
            {
                field = InternationalCatalog.Clamp(field + allowed, min, max);
                AddConsequence(result, eventId, target, metric, allowed, State.month, reasonCode, explanation);
            }
            int deferred = requested - allowed;
            if (deferred != 0)
            {
                Consequence pending = AddConsequence(result, eventId, target, metric, deferred, Math.Min(24, State.month + 1), reasonCode + "_QUEUED", explanation);
                State.pendingConsequences.Add(pending);
            }
        }

        private Consequence AddConsequence(ActionResult result, string eventId, string target, string metric, int delta, int startMonth, string reason, string explanation)
        {
            var consequence = new Consequence
            {
                consequenceId = NextId("consequence"),
                sourceEventId = eventId,
                targetId = target,
                metric = metric,
                delta = delta,
                startMonth = startMonth,
                durationMonths = 1,
                reasonCode = reason,
                explanation = explanation
            };
            if (result != null) result.consequences.Add(consequence);
            return consequence;
        }

        private MetricState EnsureMetric(List<MetricState> list, string target, int initial)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] != null && list[i].targetId == target) return list[i];
            var metric = new MetricState { targetId = target, value = initial };
            list.Add(metric);
            return metric;
        }

        private static string OrgFromTarget(string target)
        {
            if (string.IsNullOrEmpty(target)) return string.Empty;
            int colon = target.IndexOf(':');
            return colon < 0 ? target : target.Substring(0, colon);
        }
    }
}
