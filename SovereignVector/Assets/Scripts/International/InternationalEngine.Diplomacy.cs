using System.Collections.Generic;

namespace SovereignVector.International
{
    public sealed partial class InternationalEngine
    {
        private void AddDiplomacyActions(List<AvailableActionDto> actions, CountryState player)
        {
            string summitOrg = InternationalCatalog.IsMember(player, "G7") ? "G7" : InternationalCatalog.IsMember(player, "BRICS") ? "BRICS" : "G20";
            for (int i = 0; i < InternationalIds.Countries.Length; i++)
            {
                string other = InternationalIds.Countries[i];
                if (other == State.selectedCountry) continue;
                if (OrgAvailable(InternationalCatalog.FindOrg(State, summitOrg)))
                    Add(actions, InternationalActions.IssueSummitInvitation, summitOrg + ":" + other,
                        "Пригласить на саммит: " + other, "Хозяин фиксирует организацию, повестку и роль гостя.", 1, false);
                if (!HasActiveVisit())
                    Add(actions, InternationalActions.PlanVisit, other, "Спланировать поездку лидера: " + other,
                        "Маршрут HOME → HOST → HOME; согласие и правовой контроль проверяются отдельно.", 1, false);
            }
            for (int i = 0; i < State.visits.Count; i++)
            {
                VisitPlanState visit = State.visits[i];
                if (visit == null || VisitTerminal(visit)) continue;
                Add(actions, InternationalActions.CancelVisit, visit.visitId, "Отменить визит и вернуться", "Бесплатный выход; возвращение домой не зависит от приглашения.", 0, false);
                Add(actions, InternationalActions.RerouteVisit, visit.visitId, "Пересмотреть маршрут", "Сохраняет возвращение домой и не отменяет юридические обязанности.", 1, false);
            }
        }

        private ActionResult IssueInvitation(string targetId)
        {
            string[] parts = targetId.Split(':');
            if (parts.Length != 2) return Reject("INVALID_INVITATION", "Некорректная цель приглашения.", targetId);
            var invitation = new SummitInvitationState
            {
                invitationId = NextId("invitation"),
                organizationId = parts[0],
                hostId = State.selectedCountry,
                inviteeId = parts[1],
                role = InternationalCatalog.IsMember(InternationalCatalog.FindCountry(State, parts[1]), parts[0]) ? "MEMBER" : "GUEST",
                summitMonth = State.month,
                status = "ISSUED"
            };
            invitation.agendaIds.Add("TWO_CALENDARS_SUMMIT");
            State.invitations.Add(invitation);
            ActionResult result = Accept("INVITATION_ISSUED", "Приглашение направлено", "Ответ партнёра будет детерминирован при закрытии месяца.", invitation.invitationId);
            SpendAp(result, 1);
            AddEvent(result, "SUMMIT_INVITATION_ISSUED", State.selectedCountry, invitation.invitationId, invitation.role);
            return result;
        }

        private ActionResult RespondInvitation(string invitationId, string response)
        {
            SummitInvitationState invitation = FindInvitation(invitationId);
            if (invitation == null) return Reject("INVITATION_NOT_FOUND", "Приглашение не найдено.", invitationId);
            ActionResult result = Accept("INVITATION_" + response, "Ответ на приглашение сохранён", "Обязательный ответ выполнен без AP.", invitationId);
            invitation.status = response;
            ResolveMandatory("SUMMIT", invitationId);
            if (response == "POSTPONED")
            {
                if (invitation.postponementsUsed >= 2)
                {
                    invitation.status = "EXPIRED";
                    result.code = "INVITATION_EXPIRED_AFTER_POSTPONEMENTS";
                    AddEvent(result, "SUMMIT_INVITATION_EXPIRED", State.selectedCountry, invitationId, "SAFE_TIMEOUT");
                    return result;
                }
                invitation.postponementsUsed++;
                invitation.summitMonth = System.Math.Min(24, State.month + 1);
                AddEvent(result, "SUMMIT_INVITATION_POSTPONED", State.selectedCountry, invitationId, "POSTPONE");
                return result;
            }
            if (response == "REFUSED")
            {
                bool legalReason = HasPendingLegal();
                AddEvent(result, "SUMMIT_INVITATION_REFUSED", State.selectedCountry, invitationId, legalReason ? "LEGAL_REVIEW_REASON" : "RECORDED_EXPECTATION");
                if (!legalReason)
                    ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = invitation.hostId, DeltaRelations = -2, description = "Небольшой штраф зафиксированного дипломатического ожидания." }, "INVITATION_REFUSED");
                return result;
            }
            AddEvent(result, "SUMMIT_INVITATION_ACCEPTED", State.selectedCountry, invitationId, invitation.role);
            return result;
        }

        private ActionResult PlanVisit(string hostState)
        {
            if (HasActiveVisit()) return Reject("VISIT_SLOT_OCCUPIED", "Одновременно допускается один активный визит; отложенный визит не блокирует новый.", hostState);
            VisitPlanState visit = CreateVisit("leader:" + State.selectedCountry, State.selectedCountry, hostState, "BILATERAL_DIPLOMACY");
            ActionResult result = Accept("VISIT_PLANNED", "Маршрут подготовлен", "Запрошен въезд у государства текущего сегмента; ответ не требует AP.", visit.visitId);
            SpendAp(result, 1);
            AddEvent(result, "VISIT_PLANNED", State.selectedCountry, visit.visitId, "HOME_HOST_HOME", "RISK_IS_NOT_ARREST_ROLL");
            return result;
        }

        private VisitPlanState CreateVisit(string travelerId, string homeState, string hostState, string agendaId)
        {
            var visit = new VisitPlanState
            {
                visitId = NextId("visit"),
                travelerId = travelerId,
                homeState = homeState,
                hostState = hostState,
                status = "AWAITING_RESPONSE",
                scheduledMonth = State.month
            };
            visit.purposeAgendaIds.Add(agendaId);
            visit.routeLegs.Add(new RouteLegState { routeLegId = visit.visitId + ":departure", sequence = 0, kind = "DEPARTURE", fromState = homeState, toState = hostState, responsibleState = homeState, entryConsent = "GRANTED", legalReviewStatus = "NOT_REQUIRED", outcome = "CLEAR" });
            RouteLegState entry = new RouteLegState { routeLegId = visit.visitId + ":entry", sequence = 1, kind = "ENTRY", fromState = homeState, toState = hostState, responsibleState = hostState, entryConsent = "PENDING", legalReviewStatus = "NOT_REQUIRED", outcome = "POLITICAL_REVIEW" };
            visit.routeLegs.Add(entry);
            visit.routeLegs.Add(new RouteLegState { routeLegId = visit.visitId + ":return", sequence = 2, kind = "RETURN", fromState = hostState, toState = homeState, responsibleState = homeState, entryConsent = "GRANTED", legalReviewStatus = "NOT_REQUIRED", outcome = "CLEAR" });
            entry.alternativeRouteLegIds.Add(visit.visitId + ":return");
            visit.currentRouteLegId = entry.routeLegId;
            int hostile = 0;
            MetricState relation = EnsureMetric(Player.relations, hostState, 0);
            if (relation.value < 0) hostile = -relation.value / 2;
            int summitProtest = CrisisActive("TWO_CALENDARS_SUMMIT") ? 5 : 0;
            visit.diplomaticRisk = InternationalCatalog.Clamp(Player.diplomaticRisk + hostile + summitProtest - 10 - 10, 0, 100);
            State.visits.Add(visit);
            CreateMandatory("VISIT", visit.visitId, InternationalActions.PostponeVisit);
            return visit;
        }

        private ActionResult RespondVisit(string visitId, string response)
        {
            VisitPlanState visit = FindVisit(visitId);
            if (visit == null) return Reject("VISIT_NOT_FOUND", "Визит не найден.", visitId);
            RouteLegState entry = FindRoute(visit, visit.currentRouteLegId);
            ActionResult result = Accept("VISIT_" + response, "Ответ на визит сохранён", "Ответ выполнен без AP; случайный арест не проводится.", visitId);
            ResolveMandatory("VISIT", visitId);
            if (response == "POSTPONED")
            {
                if (visit.postponementsUsed >= 2)
                {
                    visit.status = "CANCELLED";
                    if (entry != null) entry.outcome = "VISIT_CANCELLED";
                    result.code = "VISIT_CANCELLED_AFTER_POSTPONEMENTS";
                    AddEvent(result, "VISIT_RETURN_HOME", State.selectedCountry, visitId, "POSTPONEMENT_LIMIT", "RETURN_HOME_AVAILABLE");
                    return result;
                }
                visit.postponementsUsed++;
                visit.status = "POSTPONED";
                visit.scheduledMonth = System.Math.Min(24, State.month + 1);
                if (entry != null) entry.outcome = "POLITICAL_REVIEW";
                AddEvent(result, "VISIT_POSTPONED", State.selectedCountry, visitId, "POSTPONE_VISIT", "NO_SURRENDER", "RETURN_HOME_AVAILABLE");
                return result;
            }
            if (response == "REFUSED")
            {
                visit.status = "REFUSED";
                if (entry != null) { entry.entryConsent = "REFUSED"; entry.outcome = "VISIT_CANCELLED"; }
                bool legalReason = WarrantForTraveler(visit.travelerId) != null;
                AddEvent(result, "VISIT_REFUSED", State.selectedCountry, visitId, legalReason ? "LEGAL_REVIEW_REASON" : "RECORDED_EXPECTATION", "RETURN_HOME_AVAILABLE");
                ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = visit.travelerId.StartsWith("leader:") ? visit.homeState : "KERA", DeltaRelations = legalReason ? -1 : -4, description = legalReason ? "Юридически мотивированный отказ смягчает репутационный штраф." : "Отказ при зафиксированном дипломатическом ожидании." }, "VISIT_REFUSED");
                return result;
            }
            if (entry != null)
            {
                entry.entryConsent = "GRANTED";
                string warrant = WarrantForTraveler(visit.travelerId);
                if (warrant == null)
                {
                    entry.legalReviewStatus = "NOT_REQUIRED";
                    entry.outcome = "CLEAR";
                    visit.status = "ACCEPTED";
                }
                else
                {
                    entry.legalReviewStatus = "PENDING";
                    entry.outcome = "JUDICIAL_REVIEW";
                    visit.status = "IN_PROGRESS";
                }
            }
            AddEvent(result, "VISIT_ACCEPTED", State.selectedCountry, visitId, entry != null && entry.outcome == "JUDICIAL_REVIEW" ? "JUDICIAL_REVIEW" : "POLITICAL_CONSENT_ONLY");
            return result;
        }

        private ActionResult CancelVisit(string visitId)
        {
            VisitPlanState visit = FindVisit(visitId);
            if (visit == null || VisitTerminal(visit)) return Reject("VISIT_NOT_ACTIVE", "Визит уже завершён.", visitId);
            visit.status = "CANCELLED";
            RouteLegState entry = FindRoute(visit, visit.currentRouteLegId);
            if (entry != null) entry.outcome = "VISIT_CANCELLED";
            ResolveMandatory("VISIT", visitId);
            ActionResult result = Accept("VISIT_CANCELLED", "Визит отменён", "Обратный маршрут сохранён; AP не списаны.", visitId);
            AddEvent(result, "VISIT_RETURN_HOME", State.selectedCountry, visitId, "CANCELLED", "RETURN_HOME_AVAILABLE");
            return result;
        }

        private ActionResult RerouteVisit(string visitId)
        {
            VisitPlanState visit = FindVisit(visitId);
            if (visit == null || VisitTerminal(visit)) return Reject("VISIT_NOT_ACTIVE", "Маршрут нельзя изменить после завершения визита.", visitId);
            visit.status = "POSTPONED";
            visit.scheduledMonth = System.Math.Min(24, State.month + 1);
            RouteLegState entry = FindRoute(visit, visit.currentRouteLegId);
            if (entry != null) entry.outcome = "REROUTE_REQUIRED";
            ResolveMandatory("VISIT", visitId);
            ActionResult result = Accept("VISIT_REROUTE_REVIEW", "Предложен безопасный обход", "Поездка отложена; правовые основания и обязанности не изменены.", visitId);
            SpendAp(result, 1);
            AddEvent(result, "VISIT_REROUTE_REQUIRED", State.selectedCountry, visitId, "RETURN_HOME_PRESERVED", "NO_RANDOM_LEGAL_CHANGE");
            return result;
        }

        private void CreateScenarioInvitation()
        {
            CountryState player = Player;
            string org = InternationalCatalog.IsMember(player, "G7") || InternationalCatalog.Access(player, "G7") == "GUEST_ELIGIBLE_GAME" ? "G7" : InternationalCatalog.IsMember(player, "BRICS") ? "BRICS" : "G20";
            string host = org == "G7" ? "USA" : org == "BRICS" ? "CHN" : "IND";
            if (host == State.selectedCountry) host = State.selectedCountry == "USA" ? "DEU" : "USA";
            var invitation = new SummitInvitationState
            {
                invitationId = NextId("invitation"),
                organizationId = org,
                hostId = host,
                inviteeId = State.selectedCountry,
                role = InternationalCatalog.IsMember(player, org) ? "MEMBER" : "GUEST",
                summitMonth = State.month,
                status = "ISSUED"
            };
            invitation.agendaIds.Add("TWO_CALENDARS_SUMMIT");
            State.invitations.Add(invitation);
            CreateMandatory("SUMMIT", invitation.invitationId, InternationalActions.PostponeInvitation);
        }

        private bool HasActiveVisit()
        {
            for (int i = 0; i < State.visits.Count; i++)
            {
                VisitPlanState v = State.visits[i];
                if (v == null || v.status == "POSTPONED" || VisitTerminal(v)) continue;
                return true;
            }
            return false;
        }

        private bool VisitTerminal(VisitPlanState visit)
        {
            return visit.status == "COMPLETED" || visit.status == "CANCELLED" || visit.status == "REFUSED";
        }

        private RouteLegState FindRoute(VisitPlanState visit, string routeLegId)
        {
            if (visit == null) return null;
            for (int i = 0; i < visit.routeLegs.Count; i++) if (visit.routeLegs[i].routeLegId == routeLegId) return visit.routeLegs[i];
            return null;
        }

        private VisitPlanState FindVisit(string id) { for (int i = 0; i < State.visits.Count; i++) if (State.visits[i].visitId == id) return State.visits[i]; return null; }
        private SummitInvitationState FindInvitation(string id) { for (int i = 0; i < State.invitations.Count; i++) if (State.invitations[i].invitationId == id) return State.invitations[i]; return null; }

        private void CreateMandatory(string kind, string targetId, string timeoutAction)
        {
            for (int i = 0; i < State.mandatoryResponses.Count; i++)
            {
                MandatoryResponseState old = State.mandatoryResponses[i];
                if (old != null && !old.resolved && old.kind == kind && old.targetId == targetId) return;
            }
            State.mandatoryResponses.Add(new MandatoryResponseState
            {
                responseId = NextId("response"),
                kind = kind,
                targetId = targetId,
                dueMonth = State.month,
                timeoutActionId = timeoutAction
            });
        }

        private void ResolveMandatory(string kind, string targetId)
        {
            for (int i = 0; i < State.mandatoryResponses.Count; i++)
            {
                MandatoryResponseState response = State.mandatoryResponses[i];
                if (response != null && !response.resolved && response.kind == kind && response.targetId == targetId) response.resolved = true;
            }
        }

        private bool HasPendingLegal()
        {
            for (int i = 0; i < State.mandatoryResponses.Count; i++)
                if (State.mandatoryResponses[i] != null && !State.mandatoryResponses[i].resolved && State.mandatoryResponses[i].kind == "LEGAL") return true;
            return false;
        }
    }
}
