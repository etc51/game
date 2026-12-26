using System.Collections.Generic;

namespace SovereignVector.International
{
    public sealed partial class InternationalEngine
    {
        private ActionResult AdvanceMonthInternal()
        {
            int closingMonth = State.month;
            ActionResult result = Accept("MONTH_ADVANCED", "Месяц закрыт", "Применены голосования, безопасные ответы и сроки.", State.gameId);
            ApplySafeTimeouts(result);
            ResolveVotes(result);
            ProcessInvitations(result);
            ProcessVisits(result);
            ProcessLegalDeadlines(result);
            ProcessAssistance(result);
            CompleteCrises(result);

            if (closingMonth >= 24)
            {
                State.isCompleted = true;
                State.actionPointsRemaining = 0;
                ComputeFinalScore();
                result.code = "GAME_COMPLETED";
                result.title = "Сценарий завершён";
                result.description = "Итог: " + State.completedObjectives + " из 5 задач; " + (State.victory ? "правительство удержало курс." : "порог победы не достигнут, сценарий завершён без soft-lock.");
                AddEvent(result, "FINAL_SCORE", State.selectedCountry, State.completedObjectives + "/5", State.victory ? "VICTORY" : "SCENARIO_COMPLETE");
                result.nextRevision = State.revision;
                return result;
            }

            State.month++;
            State.actionPointsRemaining = 3;
            State.monthlyDeltas.Clear();
            result.description = "Открыт месяц " + State.month + "; восстановлено 3 AP. Обязательные ответы остаются бесплатными.";
            ActivateCrises(result);
            ApplyPendingConsequences(result);
            result.nextRevision = State.revision;
            return result;
        }

        private void ApplySafeTimeouts(ActionResult monthResult)
        {
            var pending = new List<MandatoryResponseState>();
            for (int i = 0; i < State.mandatoryResponses.Count; i++)
            {
                MandatoryResponseState response = State.mandatoryResponses[i];
                if (response != null && !response.resolved && response.dueMonth <= State.month) pending.Add(response);
            }
            for (int i = 0; i < pending.Count; i++)
            {
                MandatoryResponseState response = pending[i];
                ActionResult child = null;
                if (response.kind == "SUMMIT") child = RespondInvitation(response.targetId, "POSTPONED");
                else if (response.kind == "VISIT") child = RespondVisit(response.targetId, "POSTPONED");
                else if (response.kind == "LEGAL") child = DecideSurrender(response.targetId, InternationalActions.DeferSurrender);
                else if (response.kind == "ICJ") child = RespondIcj(response.targetId, "CLARIFICATION");
                if (child != null)
                {
                    Merge(monthResult, child);
                    AddEvent(monthResult, "MANDATORY_SAFE_TIMEOUT", State.selectedCountry, response.targetId, response.timeoutActionId ?? "SAFE_DEFER");
                }
            }
        }

        private void ResolveVotes(ActionResult result)
        {
            for (int i = 0; i < State.resolutions.Count; i++)
            {
                ResolutionState resolution = State.resolutions[i];
                if (resolution == null || resolution.status != "VOTING" || resolution.votingMonth > State.month) continue;
                OrgState org = InternationalCatalog.FindOrg(State, resolution.organizationId);
                if (org == null || !OrgAvailable(org))
                {
                    resolution.votingMonth = System.Math.Min(24, State.month + 1);
                    AddEvent(result, "VOTING_DEFERRED_ORG_UNAVAILABLE", State.selectedCountry, resolution.resolutionId, "NO_PENALTY");
                    continue;
                }
                if (org.eligibleVoterIds.Count == 0)
                {
                    resolution.status = "EXPIRED_NO_QUORUM";
                    State.actionPointsRemaining = InternationalCatalog.Clamp(State.actionPointsRemaining + resolution.apPaid, 0, 3);
                    resolution.apPaid = 0;
                    AddEvent(result, "RESOLUTION_EXPIRED_NO_QUORUM", State.selectedCountry, resolution.resolutionId, "NO_QUORUM", "AP_REFUNDED");
                    continue;
                }
                int yes = 0;
                int no = 0;
                for (int j = 0; j < org.eligibleVoterIds.Count; j++)
                {
                    string code = org.eligibleVoterIds[j];
                    VotePositionState position = null;
                    for (int k = 0; k < resolution.positions.Count; k++) if (resolution.positions[k].countryCode == code) position = resolution.positions[k];
                    if (position == null)
                    {
                        position = new VotePositionState { countryCode = code, position = "ABSTAIN", locked = true };
                        resolution.positions.Add(position);
                    }
                    if (!position.locked || position.position == "UNSET")
                    {
                        position.position = "ABSTAIN";
                        position.locked = true;
                    }
                    if (position.position == "YES") yes++;
                    else if (position.position == "NO") no++;
                    else if (position.position == "VETO" && resolution.organizationId == "UNSC" && InternationalCatalog.Access(InternationalCatalog.FindCountry(State, code), "UNSC") == "PERMANENT_VETO_GAME" && !resolution.vetoedBy.Contains(code))
                        resolution.vetoedBy.Add(code);
                }
                bool adopted;
                if (resolution.organizationId == "UNSC") adopted = yes >= 3 && resolution.vetoedBy.Count == 0;
                else if (resolution.organizationId == "UNGA") adopted = yes > org.eligibleVoterIds.Count / 2;
                else adopted = no == 0 && yes > 0;
                resolution.status = resolution.vetoedBy.Count > 0 ? "VETOED" : adopted ? "ADOPTED" : "REJECTED";
                AddEvent(result, "RESOLUTION_" + resolution.status, State.selectedCountry, resolution.resolutionId, "LOCKED_POSITIONS_ONLY");
                if (resolution.status == "ADOPTED")
                {
                    if (resolution.organizationId == "UNGA")
                        ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = "UNGA", DeltaLegitimacyInternational = 3, DeltaLegitimacyDomestic = 1, description = "Принятая рекомендация ГА меняет легитимность, но не создаёт обязательных мер." }, "UNGA_RECOMMENDATION_ONLY");
                    else
                        ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = resolution.organizationId, DeltaLegitimacyInternational = 2, description = "Детерминированное принятие многосторонней резолюции." }, "RESOLUTION_ADOPTED");
                    if (HasClause(resolution, "ICC_REFERRAL"))
                    {
                        LegalCaseState kera = FindCaseBySituation("KERA_MINISTER_CASE");
                        if (kera != null) kera.jurisdictionFacts.adoptedUnscReferralResolutionId = resolution.resolutionId;
                        AddEvent(result, "ICC_REFERRAL_LINK_RECORDED", State.selectedCountry, resolution.resolutionId, "ADOPTED_REFERRAL_ONLY", "NO_AUTOMATIC_WARRANT");
                    }
                }
                else if (resolution.status == "VETOED")
                    ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = "UNSC", DeltaLegitimacyInternational = -2, description = "Политическая цена вето без автоматического торгового ущерба." }, "UNSC_VETO_COST");
            }
        }

        private void ProcessInvitations(ActionResult result)
        {
            for (int i = 0; i < State.invitations.Count; i++)
            {
                SummitInvitationState invitation = State.invitations[i];
                if (invitation == null || invitation.summitMonth > State.month) continue;
                if (invitation.status == "POSTPONED" && invitation.inviteeId == State.selectedCountry)
                {
                    invitation.status = "ISSUED";
                    CreateMandatory("SUMMIT", invitation.invitationId, InternationalActions.PostponeInvitation);
                    continue;
                }
                if (invitation.status == "ISSUED" && invitation.inviteeId != State.selectedCountry)
                {
                    int relation = EnsureMetric(Player.relations, invitation.inviteeId, 0).value;
                    invitation.status = relation >= -20 ? "ACCEPTED" : "POSTPONED";
                    invitation.postponementsUsed += invitation.status == "POSTPONED" ? 1 : 0;
                    invitation.summitMonth = invitation.status == "POSTPONED" ? System.Math.Min(24, State.month + 1) : invitation.summitMonth;
                    AddEvent(result, "PARTNER_INVITATION_RESPONSE", State.selectedCountry, invitation.invitationId, invitation.status);
                }
                if (invitation.status == "ACCEPTED" && !invitation.outcomeRecorded)
                {
                    invitation.outcomeRecorded = true;
                    string partner = invitation.hostId == State.selectedCountry ? invitation.inviteeId : invitation.hostId;
                    AddEvent(result, "SUMMIT_OUTCOME", State.selectedCountry, invitation.invitationId, "COMMUNIQUE_GAME", invitation.role);
                    ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = partner, DeltaRelations = 3, DeltaLegitimacyInternational = 1, description = "Коммюнике и двусторонняя уступка после саммита." }, "SUMMIT_COMMUNIQUE");
                }
            }
        }

        private void ProcessVisits(ActionResult result)
        {
            for (int i = 0; i < State.visits.Count; i++)
            {
                VisitPlanState visit = State.visits[i];
                if (visit == null || visit.scheduledMonth > State.month || VisitTerminal(visit)) continue;
                RouteLegState entry = FindRoute(visit, visit.currentRouteLegId);
                if (visit.status == "POSTPONED")
                {
                    visit.status = "AWAITING_RESPONSE";
                    if (entry != null && entry.legalReviewStatus != "PENDING") entry.outcome = "POLITICAL_REVIEW";
                    CreateMandatory("VISIT", visit.visitId, InternationalActions.PostponeVisit);
                    continue;
                }
                if ((visit.status == "ACCEPTED" || visit.status == "IN_PROGRESS") && entry != null && entry.entryConsent == "GRANTED" && entry.legalReviewStatus != "PENDING")
                {
                    visit.status = "COMPLETED";
                    entry.outcome = "CLEAR";
                    AddEvent(result, "VISIT_COMPLETED", State.selectedCountry, visit.visitId, "RETURN_HOME_PRESERVED");
                    ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = visit.travelerId.StartsWith("leader:") ? visit.hostState : "KERA", DeltaRelations = 5, DeltaLegitimacyInternational = 2, DeltaDiplomaticRisk = -3, description = "Завершённый визит укрепляет отношения; правовые проверки уже записаны." }, "VISIT_COMPLETED");
                }
            }
        }

        private void ProcessLegalDeadlines(ActionResult result)
        {
            for (int i = 0; i < State.legalCases.Count; i++)
            {
                LegalCaseState legalCase = State.legalCases[i];
                if (legalCase == null) continue;
                if (legalCase.court == "ICC" && legalCase.status == "COMPLEMENTARITY_REVIEW" && legalCase.admissibilityFacts.complementarityObjectionPending)
                {
                    legalCase.admissibilityFacts.complementarityObjectionPending = false;
                    bool inadmissible = legalCase.admissibilityFacts.genuineNationalProceedings && legalCase.admissibilityFacts.nationalProceedingsSamePersonSameConduct;
                    legalCase.status = inadmissible ? "INADMISSIBLE" : "REQUESTED";
                    legalCase.reasonCodes.Clear();
                    legalCase.reasonCodes.Add(inadmissible ? "COMPLEMENTARITY_BAR_SAME_PERSON_CONDUCT" : "COMPLEMENTARITY_REVIEW_COMPLETED");
                    AddEvent(result, "ICC_ADMISSIBILITY_DECIDED", State.selectedCountry, legalCase.caseId, legalCase.reasonCodes[0]);
                }
                if (legalCase.court == "ICJ" && legalCase.status == "PENDING" && legalCase.nextDeadlineMonth <= State.month)
                {
                    legalCase.status = "JUDGMENT_ISSUED";
                    legalCase.reasonCodes.Add("GAME_JUDGMENT_FROM_SAVED_FACTS");
                    CreateMandatory("ICJ", legalCase.caseId, InternationalActions.ClarifyIcj);
                    AddEvent(result, "ICJ_JUDGMENT_ISSUED", State.selectedCountry, legalCase.caseId, "NO_ARREST_WARRANT");
                }
            }
            for (int i = 0; i < State.arrestSurrenderRequests.Count; i++)
            {
                ArrestSurrenderRequestState request = State.arrestSurrenderRequests[i];
                if (request == null || request.status != "DEFERRED") continue;
                VisitPlanState visit = FindVisitByRoute(request.routeLegId);
                if (visit != null && !VisitTerminal(visit)) CreateMandatory("LEGAL", request.requestId, InternationalActions.DeferSurrender);
            }
        }

        private void ProcessAssistance(ActionResult result)
        {
            for (int i = 0; i < State.assistance.Count; i++)
            {
                AssistanceState assistance = State.assistance[i];
                if (assistance == null) continue;
                if (assistance.status == "REQUESTED")
                {
                    assistance.status = "NEGOTIATION";
                    AddEvent(result, "ASSISTANCE_ELIGIBILITY_REVIEWED", State.selectedCountry, assistance.assistanceId, "NEGOTIATION_OPEN");
                }
                else if (assistance.status == "APPROVED" && assistance.nextTrancheMonth <= State.month)
                {
                    assistance.paidTranches++;
                    assistance.status = "CONDITION_CHECK";
                    assistance.nextTrancheMonth = System.Math.Min(24, State.month + 1);
                    AddEvent(result, "ASSISTANCE_TRANCHE_PAID", State.selectedCountry, assistance.assistanceId, "TRANCHE_" + assistance.paidTranches);
                    ApplyEffect(result, new GameplayEffect { recipientId = State.selectedCountry, targetId = assistance.providerType, DeltaTreasury = 20, DeltaReserveStress = -8, DeltaLegitimacyDomestic = 1, description = "Выданный транш не отзывается задним числом." }, "ASSISTANCE_DISBURSEMENT");
                }
                else if (assistance.status == "CONDITION_CHECK" && assistance.nextTrancheMonth <= State.month)
                {
                    if (assistance.paidTranches >= assistance.totalTranches)
                    {
                        assistance.status = "COMPLETED";
                        AddEvent(result, "ASSISTANCE_COMPLETED", State.selectedCountry, assistance.assistanceId, "ALL_CONDITIONS_RECORDED");
                    }
                    else if (Player.reserveStress > 95)
                    {
                        assistance.status = "SUSPENDED";
                        AddEvent(result, "ASSISTANCE_SUSPENDED", State.selectedCountry, assistance.assistanceId, "NEXT_TRANCHE_ONLY", "PAID_TRANCHES_PRESERVED");
                    }
                    else
                    {
                        assistance.status = "APPROVED";
                        assistance.nextTrancheMonth = System.Math.Min(24, State.month + 1);
                        AddEvent(result, "ASSISTANCE_CONDITION_MET", State.selectedCountry, assistance.assistanceId, "NEXT_TRANCHE_APPROVED");
                    }
                }
            }
        }

        private void ActivateCrises(ActionResult result)
        {
            int active = 0;
            for (int i = 0; i < State.crises.Count; i++) if (State.crises[i].status == "ACTIVE") active++;
            for (int i = 0; i < State.crises.Count; i++)
            {
                CrisisState crisis = State.crises[i];
                if (crisis.status == "SCHEDULED" && crisis.startMonth <= State.month && active < 2)
                {
                    crisis.status = "ACTIVE";
                    active++;
                    AddEvent(result, "CRISIS_STARTED", State.selectedCountry, crisis.crisisId, "MAX_ACTIVE_CRISES_2", "FICTIONAL_GAME");
                    if (crisis.crisisId == "KERA_MINISTER_CASE" && FindCaseBySituation("KERA_MINISTER_CASE") == null)
                    {
                        LegalCaseState legalCase = CreateKeraCase();
                        AddEvent(result, "ICC_CASE_OPENED", State.selectedCountry, legalCase.caseId, "FICTIONAL_PERSON_ONLY", "TERRITORIAL_PARTY_LINK");
                    }
                    if (crisis.crisisId == "TWO_CALENDARS_SUMMIT") CreateScenarioInvitation();
                }
            }
            if (CrisisActive("KERA_MINISTER_CASE") && !HasActiveVisit() && !HasScenarioVisit("person:tomas-ren"))
                CreateVisit("person:tomas-ren", "KERA", State.selectedCountry, "KERA_MEDIATION_FICTIONAL");
        }

        private void CompleteCrises(ActionResult result)
        {
            for (int i = 0; i < State.crises.Count; i++)
            {
                CrisisState crisis = State.crises[i];
                if (crisis.status == "ACTIVE" && crisis.endMonth <= State.month)
                {
                    crisis.status = "COMPLETED";
                    AddEvent(result, "CRISIS_ARC_CLOSED", State.selectedCountry, crisis.crisisId, "CONSEQUENCES_REMAIN");
                }
            }
        }

        private void ApplyPendingConsequences(ActionResult result)
        {
            var due = new List<Consequence>();
            var remaining = new List<Consequence>();
            for (int i = 0; i < State.pendingConsequences.Count; i++)
            {
                Consequence pending = State.pendingConsequences[i];
                if (pending == null) continue;
                if (pending.startMonth > State.month) remaining.Add(pending);
                else due.Add(pending);
            }
            State.pendingConsequences = remaining;
            for (int i = 0; i < due.Count; i++)
            {
                Consequence pending = due[i];
                var effect = new GameplayEffect { recipientId = State.selectedCountry, targetId = pending.targetId, description = pending.explanation };
                if (pending.metric == "TREASURY") effect.DeltaTreasury = pending.delta;
                else if (pending.metric == "LEGITIMACY_DOMESTIC") effect.DeltaLegitimacyDomestic = pending.delta;
                else if (pending.metric == "LEGITIMACY_INTERNATIONAL") effect.DeltaLegitimacyInternational = pending.delta;
                else if (pending.metric == "RELATIONS") effect.DeltaRelations = pending.delta;
                else if (pending.metric == "TRADE") effect.DeltaTrade = pending.delta;
                else if (pending.metric == "RISK") effect.DeltaDiplomaticRisk = pending.delta;
                else if (pending.metric == "CAPITAL") effect.DeltaPoliticalCapital = pending.delta;
                else if (pending.metric == "RESERVE_STRESS") effect.DeltaReserveStress = pending.delta;
                else if (pending.metric == "LEGAL_EXPOSURE") effect.DeltaLegalExposure = pending.delta;
                ApplyEffect(result, effect, pending.reasonCode);
            }
        }

        private void ComputeFinalScore()
        {
            CountryState player = Player;
            SetObjective("LEGITIMACY_AT_LEAST_45", (player.legitimacyDomestic + player.legitimacyInternational) / 2 >= 45);
            SetObjective("NO_MORE_THAN_ONE_SIMULTANEOUS_TRADE_SEVERANCE", !State.hadMultipleTradeSeverances);
            bool adopted = false;
            for (int i = 0; i < State.resolutions.Count; i++) if (State.resolutions[i].status == "ADOPTED") adopted = true;
            SetObjective("ADOPT_ONE_MULTILATERAL_RESOLUTION", adopted);
            bool agreement = false;
            for (int i = 0; i < State.assistance.Count; i++) if (State.assistance[i].status == "COMPLETED") agreement = true;
            for (int i = 0; i < State.tradeDisputes.Count; i++) if (State.tradeDisputes[i].status == "COMPLIANCE" || State.tradeDisputes[i].status == "COMPENSATION") agreement = true;
            SetObjective("COMPLETE_ONE_ASSISTANCE_OR_TRADE_AGREEMENT", agreement);
            bool legal = false;
            for (int i = 0; i < State.legalCases.Count; i++)
            {
                LegalCaseState c = State.legalCases[i];
                if (!c.dueProcessViolated && (c.status == "SURRENDERED" || c.status == "REFUSED" || c.status == "COMPLIANCE" || c.status == "CLARIFICATION" || c.status == "DISMISSED_NO_JURISDICTION")) legal = true;
            }
            SetObjective("COMPLETE_ONE_LEGAL_PROCESS_WITHOUT_DUE_PROCESS_VIOLATION", legal);
            int count = 0;
            for (int i = 0; i < State.objectives.Count; i++) if (State.objectives[i].completed) count++;
            State.completedObjectives = count;
            State.victory = count >= 3 && (player.legitimacyDomestic + player.legitimacyInternational) / 2 >= 45;
        }

        private void SetObjective(string id, bool complete)
        {
            for (int i = 0; i < State.objectives.Count; i++) if (State.objectives[i].objectiveId == id) State.objectives[i].completed = complete;
        }

        private bool HasScenarioVisit(string travelerId)
        {
            for (int i = 0; i < State.visits.Count; i++) if (State.visits[i].travelerId == travelerId) return true;
            return false;
        }

        private LegalCaseState FindCaseBySituation(string situationId)
        {
            for (int i = 0; i < State.legalCases.Count; i++) if (State.legalCases[i].court == "ICC" && State.legalCases[i].situationId == situationId) return State.legalCases[i];
            return null;
        }

        private void Merge(ActionResult parent, ActionResult child)
        {
            parent.events.AddRange(child.events);
            parent.consequences.AddRange(child.consequences);
            parent.effects.AddRange(child.effects);
        }
    }
}
