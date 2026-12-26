using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SovereignVector.International
{
    public sealed partial class InternationalEngine
    {
        public string GetStateHash()
        {
            return State == null ? string.Empty : InternationalStateHash.Compute(State);
        }
    }

    internal static class InternationalStateHash
    {
        internal static string Compute(InternationalState state)
        {
            var text = new StringBuilder();
            Add(text, state.schemaVersion); Add(text, state.valueStatus); Add(text, state.gameId); Add(text, state.seed);
            Add(text, state.month); Add(text, state.revision); Add(text, state.selectedCountry); Add(text, state.actionPointsRemaining);
            Add(text, state.isCompleted); Add(text, state.completedObjectives); Add(text, state.victory); Add(text, state.hadMultipleTradeSeverances);
            Add(text, state.nextEventSerial); Add(text, state.nextEntitySerial); Add(text, state.nextCommandSerial); Add(text, state.lastLegalCaseCreatedMonth);
            for (int i = 0; i < state.countries.Count; i++)
            {
                CountryState c = state.countries[i];
                Add(text, c.countryCode); Add(text, c.leaderId); Add(text, c.legitimacyDomestic); Add(text, c.legitimacyInternational);
                Add(text, c.diplomaticRisk); Add(text, c.politicalCapital); Add(text, c.reserveStress); Add(text, c.legalExposure); Add(text, c.treasury);
                for (int j = 0; j < c.orgAccess.Count; j++) { Add(text, c.orgAccess[j].organizationId); Add(text, c.orgAccess[j].role); }
                AddMetrics(text, c.relations); AddMetrics(text, c.trade);
            }
            for (int i = 0; i < state.organizations.Count; i++)
            {
                OrgState o = state.organizations[i];
                Add(text, o.organizationId); Add(text, o.status); Add(text, o.chairId); Add(text, o.secretariatAvailable); AddStrings(text, o.eligibleVoterIds); AddStrings(text, o.activeAgendaIds);
            }
            for (int i = 0; i < state.crises.Count; i++)
            {
                CrisisState c = state.crises[i];
                Add(text, c.crisisId); Add(text, c.status); Add(text, c.startMonth); Add(text, c.endMonth); Add(text, c.title); Add(text, c.description);
            }
            for (int i = 0; i < state.resolutions.Count; i++)
            {
                ResolutionState r = state.resolutions[i];
                Add(text, r.resolutionId); Add(text, r.organizationId); Add(text, r.title); Add(text, r.status); Add(text, r.votingMonth); Add(text, r.apPaid);
                AddStrings(text, r.sponsorIds); AddStrings(text, r.vetoedBy); AddStrings(text, r.implementationActionIds);
                for (int j = 0; j < r.operativeClauses.Count; j++)
                {
                    OperativeClauseState c = r.operativeClauses[j];
                    Add(text, c.clauseId); Add(text, c.kind); Add(text, c.legalEffect); Add(text, c.chapterVII); Add(text, c.durationMonths); Add(text, c.textKey);
                    AddStrings(text, c.addressees); AddStrings(text, c.territorialScope);
                }
                for (int j = 0; j < r.positions.Count; j++) { Add(text, r.positions[j].countryCode); Add(text, r.positions[j].position); Add(text, r.positions[j].support); Add(text, r.positions[j].locked); }
            }
            for (int i = 0; i < state.coalitions.Count; i++)
            {
                CoalitionState c = state.coalitions[i];
                Add(text, c.coalitionId); Add(text, c.purpose); Add(text, c.minimumSize); Add(text, c.expiresMonth); AddStrings(text, c.memberIds); AddStrings(text, c.commitments); AddStrings(text, c.contradictionFlags);
            }
            for (int i = 0; i < state.sanctions.Count; i++)
            {
                SanctionsState s = state.sanctions[i];
                Add(text, s.sanctionsId); Add(text, s.legalBasis); Add(text, s.sourceResolutionId); Add(text, s.scope); Add(text, s.reviewMonth); Add(text, s.status);
                AddStrings(text, s.confirmedParticipants); AddStrings(text, s.targetIds); AddStrings(text, s.measures); AddStrings(text, s.exemptions);
            }
            for (int i = 0; i < state.assistance.Count; i++)
            {
                AssistanceState a = state.assistance[i];
                Add(text, a.assistanceId); Add(text, a.providerType); Add(text, a.recipientId); Add(text, a.status); Add(text, a.paidTranches); Add(text, a.totalTranches); Add(text, a.nextTrancheMonth);
                AddStrings(text, a.providerIds); AddStrings(text, a.conditions); AddStrings(text, a.explicitConcessions);
            }
            for (int i = 0; i < state.tradeDisputes.Count; i++)
            {
                TradeDisputeState d = state.tradeDisputes[i];
                Add(text, d.disputeId); Add(text, d.complainantId); Add(text, d.respondentId); Add(text, d.status); Add(text, d.consultationDeadlineMonth);
                AddStrings(text, d.measureIds); AddStrings(text, d.reportReasonCodes); AddStrings(text, d.complianceActionIds);
            }
            for (int i = 0; i < state.invitations.Count; i++)
            {
                SummitInvitationState invitation = state.invitations[i];
                Add(text, invitation.invitationId); Add(text, invitation.organizationId); Add(text, invitation.hostId); Add(text, invitation.inviteeId); Add(text, invitation.role);
                Add(text, invitation.summitMonth); Add(text, invitation.status); Add(text, invitation.postponementsUsed); Add(text, invitation.outcomeRecorded); AddStrings(text, invitation.agendaIds);
            }
            for (int i = 0; i < state.visits.Count; i++)
            {
                VisitPlanState v = state.visits[i];
                Add(text, v.visitId); Add(text, v.travelerId); Add(text, v.homeState); Add(text, v.hostState); Add(text, v.status); Add(text, v.scheduledMonth);
                Add(text, v.postponementsUsed); Add(text, v.diplomaticRisk); Add(text, v.currentRouteLegId); AddStrings(text, v.purposeAgendaIds);
                for (int j = 0; j < v.routeLegs.Count; j++)
                {
                    RouteLegState leg = v.routeLegs[j];
                    Add(text, leg.routeLegId); Add(text, leg.sequence); Add(text, leg.kind); Add(text, leg.fromState); Add(text, leg.toState); Add(text, leg.responsibleState);
                    Add(text, leg.entryConsent); Add(text, leg.legalReviewStatus); Add(text, leg.outcome); AddStrings(text, leg.alternativeRouteLegIds);
                }
            }
            for (int i = 0; i < state.legalCases.Count; i++) AddCase(text, state.legalCases[i]);
            for (int i = 0; i < state.arrestSurrenderRequests.Count; i++)
            {
                ArrestSurrenderRequestState r = state.arrestSurrenderRequests[i];
                Add(text, r.requestId); Add(text, r.warrantId); Add(text, r.caseId); Add(text, r.requestedState); Add(text, r.legalDutyBasis); Add(text, r.targetPersonId);
                Add(text, r.allegedConductStartMonth); Add(text, r.allegedConductEndMonth); Add(text, r.routeLegId); Add(text, r.domesticLawBasis); Add(text, r.immunityReviewStatus); Add(text, r.status); AddStrings(text, r.reasonCodes);
            }
            for (int i = 0; i < state.mandatoryResponses.Count; i++)
            {
                MandatoryResponseState r = state.mandatoryResponses[i];
                Add(text, r.responseId); Add(text, r.kind); Add(text, r.targetId); Add(text, r.dueMonth); Add(text, r.timeoutActionId); Add(text, r.resolved);
            }
            for (int i = 0; i < state.pendingConsequences.Count; i++) AddConsequence(text, state.pendingConsequences[i]);
            for (int i = 0; i < state.eventLog.Count; i++)
            {
                EventRecord e = state.eventLog[i];
                Add(text, e.eventId); Add(text, e.eventType); Add(text, e.month); Add(text, e.actorId); Add(text, e.payload); AddStrings(text, e.causeEventIds); AddStrings(text, e.reasonCodes);
            }
            for (int i = 0; i < state.processedCommands.Count; i++)
            {
                ProcessedCommandState p = state.processedCommands[i];
                Add(text, p.commandId); Add(text, p.result.accepted); Add(text, p.result.code); Add(text, p.result.nextRevision); Add(text, p.result.subjectId);
            }
            for (int i = 0; i < state.monthlyDeltas.Count; i++) { Add(text, state.monthlyDeltas[i].key); Add(text, state.monthlyDeltas[i].applied); }
            for (int i = 0; i < state.objectives.Count; i++) { Add(text, state.objectives[i].objectiveId); Add(text, state.objectives[i].completed); }

            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()));
                var hex = new StringBuilder(bytes.Length * 2);
                for (int i = 0; i < bytes.Length; i++) hex.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            }
        }

        private static void AddCase(StringBuilder text, LegalCaseState c)
        {
            Add(text, c.caseId); Add(text, c.court); Add(text, c.fictional); AddStrings(text, c.partyIds); Add(text, c.accusedPersonId); Add(text, c.situationId);
            Add(text, c.status); AddStrings(text, c.warrantIds); AddStrings(text, c.reasonCodes); Add(text, c.nextDeadlineMonth); Add(text, c.filedMonth);
            Add(text, c.provisionalMeasuresGranted); Add(text, c.dueProcessViolated);
            JurisdictionFactsState j = c.jurisdictionFacts;
            Add(text, j.subjectMatterEligible); Add(text, j.eventMonth); Add(text, j.temporalStartMonth); Add(text, j.territorialState); Add(text, j.territorialStatePartyGame);
            Add(text, j.suspectNationalityState); Add(text, j.nationalityStatePartyGame); Add(text, j.adHocAccepted); AddStrings(text, j.adHocScopeSituationIds);
            Add(text, j.adoptedUnscReferralResolutionId); Add(text, j.icjBasis);
            AdmissibilityFactsState a = c.admissibilityFacts;
            Add(text, a.genuineNationalProceedings); Add(text, a.nationalProceedingsSamePersonSameConduct); Add(text, a.complementarityObjectionPending); Add(text, a.gravityThresholdMetGame); AddStrings(text, a.proceduralFlags);
        }

        private static void AddConsequence(StringBuilder text, Consequence c)
        {
            Add(text, c.consequenceId); Add(text, c.sourceEventId); Add(text, c.targetId); Add(text, c.metric); Add(text, c.delta); Add(text, c.startMonth); Add(text, c.durationMonths); Add(text, c.reasonCode); Add(text, c.explanation);
        }

        private static void AddMetrics(StringBuilder text, List<MetricState> values)
        {
            for (int i = 0; i < values.Count; i++) { Add(text, values[i].targetId); Add(text, values[i].value); }
        }

        private static void AddStrings(StringBuilder text, List<string> values)
        {
            Add(text, values.Count);
            for (int i = 0; i < values.Count; i++) Add(text, values[i]);
        }

        private static void Add(StringBuilder text, string value)
        {
            if (value == null) { text.Append("-1:"); return; }
            text.Append(value.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(value).Append(';');
        }

        private static void Add(StringBuilder text, int value) { Add(text, value.ToString(CultureInfo.InvariantCulture)); }
        private static void Add(StringBuilder text, bool value) { Add(text, value ? "1" : "0"); }
    }
}
