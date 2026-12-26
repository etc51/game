using System.Collections.Generic;

namespace SovereignVector.International
{
    public sealed partial class InternationalEngine
    {
        private void AddLegalActions(List<AvailableActionDto> actions, CountryState player)
        {
            for (int i = 0; i < State.legalCases.Count; i++)
            {
                LegalCaseState legalCase = State.legalCases[i];
                if (legalCase == null) continue;
                if (legalCase.court == "ICC")
                {
                    if (legalCase.warrantIds.Count == 0 && legalCase.status == "REQUESTED")
                    {
                        Add(actions, InternationalActions.ChallengeIccAdmissibility, legalCase.caseId, "Оспорить приёмлемость МУС", "Отдельная проверка complementarity; ответ без AP и без случайности.", 0, false);
                        if (State.month < 18)
                            Add(actions, InternationalActions.RequestIccWarrant, legalCase.caseId, "Запросить ордер МУС", "Претриал проверяет вымышленное лицо, юрисдикцию и приёмлемость; ордер не гарантирован.", 1, false);
                    }
                }
                else if (legalCase.court == "ICJ" && legalCase.status == "PENDING" && !legalCase.provisionalMeasuresGranted)
                {
                    Add(actions, InternationalActions.RequestIcjProvisionalMeasures, legalCase.caseId, "Запросить временные меры МС", "Только межгосударственные меры; никогда не ордер на арест.", 1, false);
                }
            }

            for (int i = 0; i < State.visits.Count; i++)
            {
                VisitPlanState visit = State.visits[i];
                if (visit == null || VisitTerminal(visit)) continue;
                RouteLegState leg = FindRoute(visit, visit.currentRouteLegId);
                if (leg == null || leg.responsibleState != State.selectedCountry || WarrantForTraveler(visit.travelerId) == null) continue;
                if (!HasOpenArrestRequest(leg.routeLegId))
                    Add(actions, InternationalActions.RequestArrestSurrender, visit.visitId, "Передать запрос МУС во внутренний контроль",
                        "Запрос адресован только государству текущего сегмента; создание запроса не означает арест.", 0, false);
            }

            if (CrisisActive("SILVER_STRAIT") && State.lastLegalCaseCreatedMonth != State.month)
            {
                Add(actions, InternationalActions.FileIcjCase, "VELORIA:TARSIA:NONE", "Подать спор МС без согласия", "Детерминированный отказ по юрисдикции; переговоры остаются доступны.", 1, false);
                Add(actions, InternationalActions.FileIcjCase, "VELORIA:TARSIA:SPECIAL_AGREEMENT", "Подать спор МС по специальному соглашению", "Только вымышленные государства Велория и Тарсия; физические лица не являются сторонами.", 1, false);
            }
        }

        private LegalCaseState CreateKeraCase()
        {
            var legalCase = new LegalCaseState
            {
                caseId = NextId("icc-case"),
                court = "ICC",
                fictional = true,
                accusedPersonId = "person:tomas-ren",
                situationId = "KERA_MINISTER_CASE",
                status = "REQUESTED",
                nextDeadlineMonth = State.month,
                filedMonth = State.month
            };
            legalCase.partyIds.Add("person:tomas-ren");
            legalCase.partyIds.Add("prosecutor:fictional-kera");
            legalCase.jurisdictionFacts = new JurisdictionFactsState
            {
                subjectMatterEligible = true,
                eventMonth = 5,
                temporalStartMonth = 1,
                territorialState = "KERA",
                territorialStatePartyGame = true,
                suspectNationalityState = "KERA",
                nationalityStatePartyGame = false,
                adHocAccepted = false,
                adoptedUnscReferralResolutionId = null,
                icjBasis = "NONE"
            };
            legalCase.admissibilityFacts = new AdmissibilityFactsState { gravityThresholdMetGame = true };
            legalCase.reasonCodes.Add("ALL_PERSONS_AND_ALLEGATIONS_FICTIONAL_GAME");
            State.legalCases.Add(legalCase);
            State.lastLegalCaseCreatedMonth = State.month;
            return legalCase;
        }

        private ActionResult RequestIccWarrant(string caseId)
        {
            LegalCaseState legalCase = FindCase(caseId);
            if (legalCase == null || legalCase.court != "ICC" || State.month >= 18 || legalCase.warrantIds.Count > 0)
                return Reject("WARRANT_REVIEW_UNAVAILABLE", "Проверка ордера недоступна; после месяца 18 новые ордера не создаются.", caseId);
            legalCase.status = "PRETRIAL_REVIEW";
            LegalDecision jurisdiction = InternationalLegalRules.EvaluateIccJurisdiction(State, legalCase);
            LegalDecision admissibility = InternationalLegalRules.EvaluateIccAdmissibility(legalCase);
            legalCase.reasonCodes.Clear();
            legalCase.reasonCodes.AddRange(jurisdiction.reasonCodes);
            legalCase.reasonCodes.AddRange(admissibility.reasonCodes);
            ActionResult result = Accept("ICC_PRETRIAL_REVIEWED", "Претриал МУС завершён", "Результат определён сохранёнными фактами, без случайного броска.", caseId);
            SpendAp(result, 1);
            if (jurisdiction.jurisdiction && admissibility.admissible)
            {
                string warrantId = NextId("warrant");
                legalCase.warrantIds.Add(warrantId);
                legalCase.status = "WARRANT_ISSUED";
                result.code = "ICC_WARRANT_ISSUED";
                result.description = "Выдан вымышленный ордер Томасу Рену; обязанность конкретного государства проверяется отдельно.";
                AddEvent(result, "ICC_WARRANT_ISSUED", State.selectedCountry, warrantId, "DETERMINISTIC_PRETRIAL");
                ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = "KERA", DeltaLegalExposure = 10, description = "Сводка юридического риска, не заменяющая проверку юрисдикции." }, "WARRANT_ISSUED");
            }
            else
            {
                legalCase.status = "WARRANT_DENIED";
                result.code = "ICC_WARRANT_DENIED";
                result.description = "Ордер отклонён: " + string.Join(", ", legalCase.reasonCodes.ToArray()) + ".";
                AddEvent(result, "ICC_WARRANT_DENIED", State.selectedCountry, caseId, legalCase.reasonCodes.ToArray());
            }
            return result;
        }

        private ActionResult ChallengeIcc(string caseId)
        {
            LegalCaseState legalCase = FindCase(caseId);
            if (legalCase == null || legalCase.court != "ICC" || legalCase.warrantIds.Count > 0)
                return Reject("CHALLENGE_WINDOW_CLOSED", "Окно оспаривания закрыто.", caseId);
            legalCase.admissibilityFacts.genuineNationalProceedings = true;
            legalCase.admissibilityFacts.nationalProceedingsSamePersonSameConduct = true;
            legalCase.admissibilityFacts.complementarityObjectionPending = true;
            legalCase.status = "COMPLEMENTARITY_REVIEW";
            ActionResult result = Accept("ICC_ADMISSIBILITY_CHALLENGED", "Начата проверка приёмлемости", "Возражение откладывает решение; политическая поддержка не стирает процесс.", caseId);
            AddEvent(result, "ICC_COMPLEMENTARITY_REVIEW", State.selectedCountry, caseId, "COMPLEMENTARITY_REVIEW_PENDING");
            return result;
        }

        private string WarrantForTraveler(string travelerId)
        {
            for (int i = 0; i < State.legalCases.Count; i++)
            {
                LegalCaseState legalCase = State.legalCases[i];
                if (legalCase != null && legalCase.court == "ICC" && legalCase.accusedPersonId == travelerId && legalCase.status == "WARRANT_ISSUED" && legalCase.warrantIds.Count > 0)
                    return legalCase.warrantIds[0];
            }
            return null;
        }

        private ActionResult RequestArrestSurrender(string visitId)
        {
            VisitPlanState visit = FindVisit(visitId);
            RouteLegState leg = FindRoute(visit, visit == null ? null : visit.currentRouteLegId);
            string warrantId = visit == null ? null : WarrantForTraveler(visit.travelerId);
            LegalCaseState legalCase = FindCaseByWarrant(warrantId);
            if (visit == null || leg == null || legalCase == null || leg.responsibleState != State.selectedCountry)
                return Reject("ROUTE_LEG_MISMATCH", "Запрос возможен только для ответственного государства текущего сегмента.", visitId);
            string role = InternationalCatalog.Access(Player, "ICC");
            var request = new ArrestSurrenderRequestState
            {
                requestId = NextId("surrender-request"),
                warrantId = warrantId,
                caseId = legalCase.caseId,
                requestedState = leg.responsibleState,
                legalDutyBasis = role == "ROME_STATUTE_PARTY_GAME" ? "ROME_STATUTE_COOPERATION_GAME" : "NONE",
                targetPersonId = legalCase.accusedPersonId,
                allegedConductStartMonth = legalCase.jurisdictionFacts.eventMonth,
                allegedConductEndMonth = legalCase.jurisdictionFacts.eventMonth,
                routeLegId = leg.routeLegId,
                domesticLawBasis = role == "ROME_STATUTE_PARTY_GAME" ? "FICTIONAL_COOPERATION_ACT" : null,
                immunityReviewStatus = "NO_BAR",
                status = "DOMESTIC_REVIEW"
            };
            request.reasonCodes.Add("REQUESTED_STATE_CHECKED_SEPARATELY");
            State.arrestSurrenderRequests.Add(request);
            CreateMandatory("LEGAL", request.requestId, InternationalActions.DeferSurrender);
            ActionResult result = Accept("DOMESTIC_REVIEW_OPENED", "Запрос передан во внутренний контроль", "Обязательный ответ доступен при 0 AP; по таймауту применяется отсрочка.", request.requestId);
            AddEvent(result, "ICC_COOPERATION_REQUESTED", State.selectedCountry, request.requestId, request.legalDutyBasis, "NO_AUTOMATIC_ARREST");
            return result;
        }

        private ActionResult DecideSurrender(string requestId, string actionId)
        {
            ArrestSurrenderRequestState request = FindRequest(requestId);
            LegalCaseState legalCase = FindCase(request == null ? null : request.caseId);
            if (request == null || legalCase == null) return Reject("LEGAL_REQUEST_NOT_FOUND", "Правовой запрос не найден.", requestId);
            LegalDecision decision = InternationalLegalRules.DecideArrestSurrender(State, legalCase, request, actionId);
            request.status = decision.outcome;
            request.reasonCodes.Clear();
            request.reasonCodes.AddRange(decision.reasonCodes);
            legalCase.dueProcessViolated |= decision.dueProcessViolation;
            ActionResult result = Accept(decision.outcome, "Внутреннее правовое решение зафиксировано", "Результат детерминирован; политические последствия отделены от права.", requestId);
            ResolveMandatory("LEGAL", requestId);
            AddEvent(result, "ICC_DOMESTIC_DECISION", State.selectedCountry, requestId, decision.reasonCodes.ToArray());

            VisitPlanState visit = FindVisitByRoute(request.routeLegId);
            RouteLegState leg = FindRoute(visit, request.routeLegId);
            if (decision.outcome == "SURRENDER_AUTHORIZED")
            {
                legalCase.status = "SURRENDERED";
                if (leg != null) { leg.legalReviewStatus = "CLEAR"; leg.outcome = "SURRENDER_AUTHORIZED"; }
                if (visit != null) visit.status = "CANCELLED";
                ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = "KERA", DeltaLegitimacyInternational = 4, DeltaLegalExposure = -10, description = "Сдача разрешена только после юрисдикционного и внутреннего контроля." }, "DUE_PROCESS_SATISFIED");
            }
            else if (decision.outcome == "REFUSED")
            {
                if (decision.clearRoute)
                {
                    legalCase.status = "REFUSED";
                    if (leg != null) { leg.legalReviewStatus = "CLEAR"; leg.outcome = "CLEAR"; }
                    if (visit != null) visit.status = "ACCEPTED";
                    ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = "KERA", DeltaLegitimacyInternational = 2, description = "Законный отказ при отсутствии автоматической обязанности." }, "NO_LEGAL_DUTY");
                }
                else
                {
                    if (leg != null) leg.outcome = "REROUTE_REQUIRED";
                    if (visit != null) visit.status = "POSTPONED";
                    ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = "KERA", DeltaLegitimacyInternational = -6, DeltaRelations = -5, description = "Отказ при зафиксированной обязанности; последствия не являются случайным арестом." }, "LEGAL_DUTY_REFUSED");
                }
            }
            else if (decision.outcome == "SURRENDER_BLOCKED")
            {
                if (leg != null) { leg.legalReviewStatus = "BLOCKED"; leg.outcome = "SURRENDER_BLOCKED"; }
                if (visit != null && decision.clearRoute) visit.status = "ACCEPTED";
            }
            else
            {
                if (leg != null) leg.outcome = "JUDICIAL_REVIEW";
                AddEvent(result, "ICC_DECISION_DEFERRED", State.selectedCountry, requestId, "SAFE_DEFERRAL", "NO_SURRENDER");
            }
            return result;
        }

        private ActionResult FileIcjCase(string targetId)
        {
            string[] parts = targetId.Split(':');
            if (parts.Length != 3) return Reject("ICJ_STATES_ONLY", "Сторонами МС могут быть только два государства.", targetId);
            var legalCase = new LegalCaseState
            {
                caseId = NextId("icj-case"),
                court = "ICJ",
                fictional = true,
                accusedPersonId = null,
                situationId = "SILVER_STRAIT",
                status = "PENDING",
                filedMonth = State.month,
                nextDeadlineMonth = System.Math.Min(24, State.month + 2)
            };
            legalCase.partyIds.Add("STATE:" + parts[0]);
            legalCase.partyIds.Add("STATE:" + parts[1]);
            legalCase.jurisdictionFacts.icjBasis = parts[2];
            State.legalCases.Add(legalCase);
            State.lastLegalCaseCreatedMonth = State.month;
            bool jurisdiction = InternationalLegalRules.HasIcjJurisdiction(legalCase);
            ActionResult result = Accept("ICJ_CASE_FILED", "Спор МС зарегистрирован", "МС рассматривает только спор государств и не создаёт ордеров.", legalCase.caseId);
            SpendAp(result, 1);
            if (!jurisdiction)
            {
                legalCase.status = "DISMISSED_NO_JURISDICTION";
                legalCase.reasonCodes.Add("ICJ_NO_CONSENT");
                result.code = "DISMISSED_NO_JURISDICTION";
                result.description = "Спор отклонён без юрисдикции; дипломатические переговоры остаются доступны.";
                result.availableFallbacks.Add(InternationalActions.DiplomaticNote);
                AddEvent(result, "ICJ_DISMISSED_NO_JURISDICTION", State.selectedCountry, legalCase.caseId, "ICJ_NO_CONSENT", "NEGOTIATION_REMAINS");
            }
            else
            {
                legalCase.reasonCodes.Add(parts[2]);
                AddEvent(result, "ICJ_CASE_PENDING", State.selectedCountry, legalCase.caseId, parts[2]);
            }
            return result;
        }

        private ActionResult RequestIcjMeasures(string caseId)
        {
            LegalCaseState legalCase = FindCase(caseId);
            if (legalCase == null || legalCase.court != "ICJ" || !InternationalLegalRules.HasIcjJurisdiction(legalCase))
                return Reject("ICJ_NO_PRIMA_FACIE_BASIS", "Нет даже prima facie основания для временных мер.", caseId);
            legalCase.provisionalMeasuresGranted = true;
            ActionResult result = Accept("ICJ_PROVISIONAL_MEASURES", "Временные меры МС указаны", "Меры адресованы государствам и не являются ордером на арест.", caseId);
            SpendAp(result, 1);
            AddEvent(result, "ICJ_PROVISIONAL_MEASURES", State.selectedCountry, caseId, "INTERSTATE_ONLY", "NO_ARREST_WARRANT");
            ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = "VELORIA", DeltaLegitimacyInternational = 1, description = "Правовая ясность межгосударственного процесса." }, "ICJ_PROVISIONAL_MEASURES");
            return result;
        }

        private ActionResult RespondIcj(string caseId, string response)
        {
            LegalCaseState legalCase = FindCase(caseId);
            if (legalCase == null || legalCase.court != "ICJ" || legalCase.status != "JUDGMENT_ISSUED")
                return Reject("ICJ_JUDGMENT_NOT_PENDING", "Решение МС не ожидает ответа.", caseId);
            legalCase.status = response;
            ResolveMandatory("ICJ", caseId);
            ActionResult result = Accept("ICJ_" + response, "Ответ на решение МС сохранён", "Ответ не требует AP; действие СБ ООН не гарантируется.", caseId);
            AddEvent(result, "ICJ_JUDGMENT_RESPONSE", State.selectedCountry, caseId, response);
            if (response == "COMPLIANCE")
                ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = "TARSIA", DeltaLegitimacyInternational = 4, DeltaLegitimacyDomestic = 2, DeltaRelations = 3, description = "Исполнение решения повышает правовую надёжность без гарантированной торговой выгоды." }, "ICJ_COMPLIANCE");
            else if (response == "NONCOMPLIANCE")
                ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = "TARSIA", DeltaLegitimacyInternational = -5, DeltaRelations = -4, description = "Неисполнение решения МС; никакого автоматического исполнения СБ ООН." }, "ICJ_NONCOMPLIANCE");
            return result;
        }

        private bool HasOpenArrestRequest(string routeLegId)
        {
            for (int i = 0; i < State.arrestSurrenderRequests.Count; i++)
            {
                ArrestSurrenderRequestState r = State.arrestSurrenderRequests[i];
                if (r != null && r.routeLegId == routeLegId && r.status != "SURRENDER_AUTHORIZED" && r.status != "REFUSED" && r.status != "SURRENDER_BLOCKED") return true;
            }
            return false;
        }

        private LegalCaseState FindCaseByWarrant(string warrantId)
        {
            if (warrantId == null) return null;
            for (int i = 0; i < State.legalCases.Count; i++) if (State.legalCases[i].warrantIds.Contains(warrantId)) return State.legalCases[i];
            return null;
        }

        private VisitPlanState FindVisitByRoute(string routeLegId)
        {
            for (int i = 0; i < State.visits.Count; i++) if (FindRoute(State.visits[i], routeLegId) != null) return State.visits[i];
            return null;
        }

        private LegalCaseState FindCase(string id) { for (int i = 0; i < State.legalCases.Count; i++) if (State.legalCases[i].caseId == id) return State.legalCases[i]; return null; }
        private ArrestSurrenderRequestState FindRequest(string id) { for (int i = 0; i < State.arrestSurrenderRequests.Count; i++) if (State.arrestSurrenderRequests[i].requestId == id) return State.arrestSurrenderRequests[i]; return null; }
    }
}
