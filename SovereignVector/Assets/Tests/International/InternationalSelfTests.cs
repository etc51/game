using System;
using System.Collections.Generic;
using SovereignVector.International;

namespace SovereignVector.International.Tests
{
    [Serializable]
    public sealed class InternationalSelfTestResult
    {
        public string id;
        public bool passed;
        public string message;
    }

    // Не требует Unity, NUnit или Core. Вызов RunAll() остаётся на усмотрение внешнего runner.
    public static class InternationalSelfTests
    {
        public static List<InternationalSelfTestResult> RunAll()
        {
            var results = new List<InternationalSelfTestResult>();
            Run(results, "T01_ICC_NO_LINK_NON_PARTY", T01);
            Run(results, "T02_ICC_TERRITORIAL_LINK_NON_PARTY_NATIONAL", T02);
            Run(results, "T03_ICC_AD_HOC_SCOPE", T03);
            Run(results, "T04_UNSC_REFERRAL_ADOPTED_AND_VETOED", T04);
            Run(results, "T05_UNGA_NOT_UNSC_OR_COURT", T05);
            Run(results, "T06_ICC_ICJ_SEPARATION", T06);
            Run(results, "T07_ICJ_NO_CONSENT", T07);
            Run(results, "T08_DETERMINISTIC_SURRENDER_AFTER_LOAD", T08);
            Run(results, "T09_EMPTY_ORGAN_NO_QUORUM", T09);
            Run(results, "T10_EMPTY_COALITION_SANCTIONS", T10);
            Run(results, "T11_SAVE_ROUND_TRIP_ALL_PHASES", T11);
            Run(results, "T12_NO_SOFT_LOCK_24_MONTHS", T12);
            Run(results, "T13_ZERO_AP_MANDATORY_RESPONSE", T13);
            Run(results, "T14_ROUTE_REQUESTED_STATE_ONLY", T14);
            Run(results, "T15_POSTPONEMENT_NEITHER_SURRENDER_NOR_FINAL_REFUSAL", T15);
            Run(results, "A01_IDEMPOTENCY_AND_REVISION", A01);
            Run(results, "A02_NULL_SAFE_LOAD_AND_CATALOG", A02);
            return results;
        }

        private static void T01()
        {
            LegalCaseState legalCase = IccCase(false, false, false);
            LegalDecision result = InternationalLegalRules.EvaluateIccJurisdiction(NewEngine("RUS").State, legalCase);
            Assert(!result.jurisdiction, "Связь с МУС не должна создаваться.");
            Assert(Contains(result.reasonCodes, "NO_TERRITORIAL_NATIONALITY_AD_HOC_OR_REFERRAL_LINK"), "Нужен точный reasonCode.");
        }

        private static void T02()
        {
            LegalCaseState legalCase = IccCase(true, false, false);
            LegalDecision result = InternationalLegalRules.EvaluateIccJurisdiction(NewEngine("USA").State, legalCase);
            Assert(result.jurisdiction && Contains(result.reasonCodes, "TERRITORIAL_PARTY_LINK"), "Территориальная связь должна быть найдена.");
            Assert(InternationalLegalRules.EvaluateIccAdmissibility(legalCase).admissible, "Приёмлемость проверяется отдельно.");
        }

        private static void T03()
        {
            LegalCaseState legalCase = IccCase(false, false, true);
            LegalDecision inside = InternationalLegalRules.EvaluateIccJurisdiction(NewEngine("RUS").State, legalCase);
            Assert(inside.jurisdiction && Contains(inside.reasonCodes, "AD_HOC_ACCEPTANCE_WITHIN_SCOPE"), "Ad hoc действует в заданной ситуации.");
            legalCase.situationId = "UNRELATED_SITUATION";
            Assert(!InternationalLegalRules.EvaluateIccJurisdiction(NewEngine("RUS").State, legalCase).jurisdiction, "Ad hoc не должен покрывать другую ситуацию.");
        }

        private static void T04()
        {
            InternationalEngine engine = NewEngine("USA");
            LegalCaseState legalCase = IccCase(false, false, false);
            legalCase.jurisdictionFacts.adoptedUnscReferralResolutionId = "resolution:referral";
            ResolutionState resolution = ReferralResolution("resolution:referral", "UNSC", "ADOPTED");
            engine.State.resolutions.Add(resolution);
            Assert(InternationalLegalRules.EvaluateIccJurisdiction(engine.State, legalCase).jurisdiction, "Принятая передача СБ создаёт связь.");
            resolution.status = "VETOED";
            Assert(!InternationalLegalRules.EvaluateIccJurisdiction(engine.State, legalCase).jurisdiction, "Ветированная передача не создаёт связь.");
            resolution.status = "ADOPTED";
            resolution.organizationId = "UNGA";
            Assert(!InternationalLegalRules.EvaluateIccJurisdiction(engine.State, legalCase).jurisdiction, "ГА не создаёт передачу в МУС.");
        }

        private static void T05()
        {
            InternationalEngine engine = NewEngine("RUS");
            string reason;
            ActionResult proposed = engine.ExecuteAction(InternationalActions.ProposeResolution, "UNGA", out reason);
            Assert(proposed.accepted, "Предложение ГА должно быть доступно.");
            Assert(engine.ExecuteAction(InternationalActions.VoteYes, proposed.subjectId, out reason).accepted, "Голос должен фиксироваться.");
            engine.AdvanceMonth();
            ResolutionState resolution = engine.State.resolutions[0];
            Assert(resolution.status == "ADOPTED", "Детерминированное большинство ГА должно принять рекомендацию.");
            Assert(resolution.operativeClauses[0].legalEffect == "RECOMMENDATORY", "ГА имеет только рекомендательный эффект.");
            Assert(engine.State.legalCases.Count == 0 && engine.State.sanctions.Count == 0, "ГА не создаёт дела МУС или санкции.");
        }

        private static void T06()
        {
            LegalCaseState icc = IccCase(true, false, false);
            icc.accusedPersonId = "STATE:VELORIA";
            Assert(Contains(InternationalLegalRules.EvaluateIccJurisdiction(NewEngine("RUS").State, icc).reasonCodes, "ICC_NATURAL_PERSON_ONLY"), "Государство не может быть обвиняемым МУС.");
            var icj = new LegalCaseState { court = "ICJ", jurisdictionFacts = new JurisdictionFactsState { icjBasis = "SPECIAL_AGREEMENT" } };
            icj.partyIds.Add("STATE:VELORIA");
            icj.partyIds.Add("PERSON:TOMAS_REN");
            Assert(!InternationalLegalRules.HasIcjJurisdiction(icj), "Физическое лицо не может быть стороной МС.");
        }

        private static void T07()
        {
            InternationalEngine engine = NewEngine("RUS");
            string reason;
            ActionResult result = engine.ExecuteAction(InternationalActions.FileIcjCase, "VELORIA:TARSIA:NONE", out reason);
            Assert(result.accepted && result.code == "DISMISSED_NO_JURISDICTION", "Спор без согласия должен быть отклонён.");
            Assert(HasAction(engine, InternationalActions.DiplomaticNote, "SILVER_STRAIT"), "Дипломатическая нота должна остаться доступной.");
            Assert(engine.State.arrestSurrenderRequests.Count == 0, "МС не создаёт запросы на арест.");
        }

        private static void T08()
        {
            InternationalEngine engine = PrepareSurrender("DEU");
            ArrestSurrenderRequestState request = engine.State.arrestSurrenderRequests[0];
            LegalCaseState legalCase = FindCase(engine.State, request.caseId);
            string baselineHash = engine.GetStateHash();
            string firstOutcome = null;
            for (int i = 0; i < 100; i++)
            {
                var loaded = new InternationalEngine(engine.State);
                Assert(loaded.GetStateHash() == baselineHash, "Загрузка не должна менять хеш состояния.");
                LegalDecision decision = InternationalLegalRules.DecideArrestSurrender(loaded.State, legalCase, request, InternationalActions.AuthorizeSurrender);
                if (firstOutcome == null) firstOutcome = decision.outcome;
                Assert(decision.outcome == "SURRENDER_AUTHORIZED" && decision.outcome == firstOutcome, "Сдача должна быть детерминированной.");
                Assert(Contains(decision.reasonCodes, "LEGAL_DUTY_AND_DOMESTIC_REVIEW_SATISFIED"), "Причины должны сохраняться.");
            }
        }

        private static void T09()
        {
            InternationalEngine engine = NewEngine("RUS");
            OrgState g20 = null;
            for (int i = 0; i < engine.State.organizations.Count; i++) if (engine.State.organizations[i].organizationId == "G20") g20 = engine.State.organizations[i];
            g20.eligibleVoterIds.Clear();
            int ap = engine.State.actionPointsRemaining;
            string reason;
            ActionResult result = engine.ExecuteAction(InternationalActions.ProposeResolution, "G20", out reason);
            Assert(!result.accepted && result.code == "EXPIRED_NO_QUORUM", "Пустой орган должен безопасно истечь.");
            Assert(engine.State.actionPointsRemaining == ap, "AP должны быть сохранены.");
            Assert(result.availableFallbacks.Contains(InternationalActions.DiplomaticNote) && result.availableFallbacks.Contains(InternationalActions.AdvanceMonth), "Нужны безопасные альтернативы.");
            engine.AdvanceMonth();
        }

        private static void T10()
        {
            InternationalEngine engine = NewEngine("RUS");
            var coalition = new CoalitionState { coalitionId = "coalition:empty", purpose = "SANCTIONS", expiresMonth = 3 };
            engine.State.coalitions.Add(coalition);
            int ap = engine.State.actionPointsRemaining;
            int treasury = engine.State.countries[0].treasury;
            string reason;
            ActionResult result = engine.ExecuteAction(InternationalActions.EnactSanctions, coalition.coalitionId, out reason);
            Assert(!result.accepted && result.code == "EMPTY_COALITION", "Пустая коалиция не создаёт санкции.");
            Assert(engine.State.actionPointsRemaining == ap && engine.State.countries[0].treasury == treasury && engine.State.sanctions.Count == 0, "Ресурсы не должны расходоваться.");
        }

        private static void T11()
        {
            InternationalEngine engine = NewEngine("FRA");
            var command = new CommandEnvelope
            {
                commandId = "test-command-001",
                gameId = engine.State.gameId,
                month = 1,
                actorId = "FRA",
                type = InternationalActions.ProposeResolution,
                payload = "UNGA",
                expectedRevision = engine.State.revision
            };
            ActionResult first = engine.ExecuteCommand(command);
            Assert(first.accepted, "Команда должна быть принята.");
            string reason;
            engine.ExecuteAction(InternationalActions.PlanVisit, "USA", out reason);
            string visitId = engine.State.visits[0].visitId;
            string routeId = engine.State.visits[0].currentRouteLegId;
            string hash = engine.GetStateHash();
            var loaded = new InternationalEngine(engine.State);
            Assert(loaded.GetStateHash() == hash, "Hash должен сохраняться при загрузке во время визита.");
            Assert(loaded.State.visits[0].visitId == visitId && loaded.State.visits[0].currentRouteLegId == routeId, "Текущий сегмент маршрута должен сохраняться.");
            ActionResult replay = loaded.ExecuteCommand(command);
            Assert(object.ReferenceEquals(first, replay) && loaded.State.resolutions.Count == 1, "Повтор commandId не должен применять эффекты дважды.");
            Assert(loaded.State.mandatoryResponses.Count > 0 && HasAction(loaded, InternationalActions.PostponeVisit, visitId), "Варианты обязательного ответа должны сохраняться.");
        }

        private static void T12()
        {
            InternationalEngine engine = NewEngine("BRA");
            for (int i = 0; i < 24; i++)
            {
                Assert(HasAnyAction(engine, InternationalActions.AdvanceMonth), "ADVANCE_MONTH должен быть доступен каждый месяц.");
                Assert(CountActiveCrises(engine.State) <= 2, "Одновременно не более двух кризисов.");
                Assert(CountActiveVisits(engine.State) <= 1, "Одновременно не более одного активного визита.");
                ActionResult month = engine.AdvanceMonth();
                Assert(month.accepted, "Месяц должен закрываться без обязательных действий.");
            }
            Assert(engine.State.month == 24 && engine.State.isCompleted, "24 месяца должны завершаться итогом.");
            Assert(engine.State.completedObjectives >= 0 && engine.State.completedObjectives <= 5, "Итоговые задачи должны быть рассчитаны.");
        }

        private static void T13()
        {
            InternationalEngine engine = NewEngine("DEU");
            string reason;
            engine.ExecuteAction(InternationalActions.PlanVisit, "FRA", out reason);
            string visitId = engine.State.visits[0].visitId;
            engine.State.actionPointsRemaining = 0;
            engine.State.arrestSurrenderRequests.Add(new ArrestSurrenderRequestState { requestId = "request:test", status = "DOMESTIC_REVIEW", immunityReviewStatus = "NO_BAR" });
            engine.State.mandatoryResponses.Add(new MandatoryResponseState { responseId = "response:test", kind = "LEGAL", targetId = "request:test", dueMonth = 1, timeoutActionId = InternationalActions.DeferSurrender });
            Assert(HasAction(engine, InternationalActions.AcceptVisit, visitId) && HasAction(engine, InternationalActions.RefuseVisit, visitId) && HasAction(engine, InternationalActions.PostponeVisit, visitId), "Все три ответа на визит доступны при 0 AP.");
            Assert(HasAction(engine, InternationalActions.DeferSurrender, "request:test"), "Правовой ответ доступен при 0 AP.");
            Assert(HasAnyAction(engine, InternationalActions.AdvanceMonth), "Закрытие месяца доступно при 0 AP.");
            ActionResult result = engine.ExecuteAction(InternationalActions.PostponeVisit, visitId, out reason);
            Assert(result.accepted && engine.State.actionPointsRemaining == 0, "Обязательный ответ не тратит AP.");
        }

        private static void T14()
        {
            InternationalEngine engine = PrepareSurrender("DEU");
            ArrestSurrenderRequestState request = engine.State.arrestSurrenderRequests[0];
            Assert(request.requestedState == "DEU", "Запрос адресован только ответственному государству текущего сегмента.");
            Assert(engine.State.arrestSurrenderRequests.Count == 1, "Запрос не должен рассылаться всем государствам.");
            Assert(HasAction(engine, InternationalActions.RerouteVisit, engine.State.visits[0].visitId), "Должен быть доступен пересмотр маршрута.");
        }

        private static void T15()
        {
            InternationalEngine engine = NewEngine("JPN");
            string reason;
            engine.ExecuteAction(InternationalActions.PlanVisit, "USA", out reason);
            string visitId = engine.State.visits[0].visitId;
            engine.State.actionPointsRemaining = 0;
            engine.ExecuteAction(InternationalActions.PostponeVisit, visitId, out reason);
            VisitPlanState visit = engine.State.visits[0];
            Assert(visit.status == "POSTPONED" && visit.postponementsUsed == 1, "Отсрочка должна сохраняться.");
            Assert(engine.State.actionPointsRemaining == 0 && engine.State.arrestSurrenderRequests.Count == 0, "Отсрочка не тратит AP и не означает сдачу.");
            Assert(visit.routeLegs[visit.routeLegs.Count - 1].kind == "RETURN" && visit.routeLegs[visit.routeLegs.Count - 1].outcome == "CLEAR", "Возвращение домой сохраняется.");
            Assert(HasAnyAction(engine, InternationalActions.DiplomaticNote) && HasAnyAction(engine, InternationalActions.AdvanceMonth), "Должны оставаться бесплатные выходы.");
        }

        private static void A01()
        {
            InternationalEngine engine = NewEngine("USA");
            var command = new CommandEnvelope { commandId = "same-id", gameId = engine.State.gameId, month = 1, actorId = "USA", type = InternationalActions.ProposeResolution, payload = "UNGA", expectedRevision = 0 };
            ActionResult first = engine.ExecuteCommand(command);
            ActionResult second = engine.ExecuteCommand(command);
            Assert(first.accepted && object.ReferenceEquals(first, second), "Повтор команды должен вернуть прежний результат.");
            var stale = new CommandEnvelope { commandId = "stale", gameId = engine.State.gameId, month = 1, actorId = "USA", type = InternationalActions.DiplomaticNote, payload = "SILVER_STRAIT", expectedRevision = 0 };
            Assert(engine.ExecuteCommand(stale).code == "REVISION_CONFLICT", "expectedRevision должен блокировать устаревшее решение.");
        }

        private static void A02()
        {
            InternationalEngine engine = NewEngine("IND");
            Assert(engine.GetOrganizations().Count == 15 && engine.State.countries.Count == 8, "Каталог должен содержать 15 организаций и 8 стран.");
            engine.State.crises = null;
            engine.State.visits = null;
            engine.State.mandatoryResponses = null;
            string reason;
            Assert(engine.TryLoad(engine.State, out reason), "Нулевые списки должны нормализоваться.");
            Assert(engine.State.crises.Count == 5 && engine.State.visits.Count == 0 && engine.State.mandatoryResponses.Count == 0, "Нормализация должна восстанавливать списки.");
            string before = engine.GetStateHash();
            var unsupported = new InternationalState { schemaVersion = 2 };
            Assert(!engine.TryLoad(unsupported, out reason) && engine.GetStateHash() == before, "Старая версия не должна менять текущую игру.");
        }

        private static InternationalEngine PrepareSurrender(string country)
        {
            InternationalEngine engine = NewEngine(country);
            while (engine.State.month < 5) engine.AdvanceMonth();
            LegalCaseState legalCase = null;
            for (int i = 0; i < engine.State.legalCases.Count; i++) if (engine.State.legalCases[i].court == "ICC") legalCase = engine.State.legalCases[i];
            Assert(legalCase != null, "Сценарный кейс Керы должен открыться в месяце 5.");
            string reason;
            ActionResult warrant = engine.ExecuteAction(InternationalActions.RequestIccWarrant, legalCase.caseId, out reason);
            Assert(warrant.accepted && warrant.code == "ICC_WARRANT_ISSUED", "Территориальная GAME-связь должна позволить ордер.");
            VisitPlanState visit = null;
            for (int i = 0; i < engine.State.visits.Count; i++) if (engine.State.visits[i].travelerId == "person:tomas-ren") visit = engine.State.visits[i];
            Assert(visit != null, "Сценарный визит вымышленного посредника должен существовать.");
            Assert(engine.ExecuteAction(InternationalActions.AcceptVisit, visit.visitId, out reason).accepted, "Политическое согласие должно быть доступно.");
            ActionResult request = engine.ExecuteAction(InternationalActions.RequestArrestSurrender, visit.visitId, out reason);
            Assert(request.accepted && engine.State.arrestSurrenderRequests.Count == 1, "Должен быть создан один запрос внутреннего контроля.");
            return engine;
        }

        private static LegalCaseState IccCase(bool territorial, bool nationality, bool adHoc)
        {
            var legalCase = new LegalCaseState { court = "ICC", accusedPersonId = "person:fictional", situationId = "KERA_MINISTER_CASE", status = "REQUESTED" };
            legalCase.jurisdictionFacts = new JurisdictionFactsState
            {
                subjectMatterEligible = true,
                eventMonth = 6,
                temporalStartMonth = 1,
                territorialState = "FICTIONAL_TERRITORY",
                territorialStatePartyGame = territorial,
                suspectNationalityState = "FICTIONAL_NATIONALITY",
                nationalityStatePartyGame = nationality,
                adHocAccepted = adHoc,
                adoptedUnscReferralResolutionId = null
            };
            if (adHoc) legalCase.jurisdictionFacts.adHocScopeSituationIds.Add("KERA_MINISTER_CASE");
            legalCase.admissibilityFacts = new AdmissibilityFactsState { gravityThresholdMetGame = true };
            return legalCase;
        }

        private static ResolutionState ReferralResolution(string id, string organizationId, string status)
        {
            var resolution = new ResolutionState { resolutionId = id, organizationId = organizationId, status = status };
            var clause = new OperativeClauseState { clauseId = id + ":1", kind = "ICC_REFERRAL", legalEffect = "JURISDICTION_REFERRAL", chapterVII = true, durationMonths = 12 };
            clause.addressees.Add("KERA_MINISTER_CASE");
            clause.territorialScope.Add("KERA");
            resolution.operativeClauses.Add(clause);
            return resolution;
        }

        private static InternationalEngine NewEngine(string country)
        {
            var engine = new InternationalEngine();
            ActionResult result = engine.StartNew(country, 12345);
            Assert(result.accepted, "Новая игра должна создаваться.");
            return engine;
        }

        private static LegalCaseState FindCase(InternationalState state, string id)
        {
            for (int i = 0; i < state.legalCases.Count; i++) if (state.legalCases[i].caseId == id) return state.legalCases[i];
            return null;
        }

        private static bool HasAction(InternationalEngine engine, string actionId, string targetId)
        {
            List<AvailableActionDto> actions = engine.GetAvailableActions();
            for (int i = 0; i < actions.Count; i++) if (actions[i].actionId == actionId && actions[i].targetId == targetId) return true;
            return false;
        }

        private static bool HasAnyAction(InternationalEngine engine, string actionId)
        {
            List<AvailableActionDto> actions = engine.GetAvailableActions();
            for (int i = 0; i < actions.Count; i++) if (actions[i].actionId == actionId) return true;
            return false;
        }

        private static int CountActiveCrises(InternationalState state)
        {
            int count = 0;
            for (int i = 0; i < state.crises.Count; i++) if (state.crises[i].status == "ACTIVE") count++;
            return count;
        }

        private static int CountActiveVisits(InternationalState state)
        {
            int count = 0;
            for (int i = 0; i < state.visits.Count; i++)
            {
                string status = state.visits[i].status;
                if (status != "POSTPONED" && status != "COMPLETED" && status != "CANCELLED" && status != "REFUSED") count++;
            }
            return count;
        }

        private static bool Contains(List<string> values, string value) { return values != null && values.Contains(value); }

        private static void Run(List<InternationalSelfTestResult> results, string id, Action test)
        {
            try
            {
                test();
                results.Add(new InternationalSelfTestResult { id = id, passed = true, message = "OK" });
            }
            catch (Exception exception)
            {
                results.Add(new InternationalSelfTestResult { id = id, passed = false, message = exception.Message });
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
