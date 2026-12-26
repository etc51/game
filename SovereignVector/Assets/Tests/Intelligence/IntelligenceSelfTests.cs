using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Text;
using SovereignVector.Intelligence;

namespace SovereignVector.IntelligenceTests
{
    // Standalone: no UnityEngine, NUnit, renderer or Unity Test Framework.
    // RunAll() is inert until explicitly called. Define INTELLIGENCE_SELF_TEST_MAIN for a console Main.
    public static class IntelligenceSelfTests
    {
        public static void RunAll()
        {
            CountryIndicesAndDossierProjection();
            ZeroBudgetSafeChoices();
            SharedBudgetAndIdempotency();
            LiaisonRefusalRefundsOnlyTreasury();
            CancellationRefunds();
            QueueLimitAndContainmentBypass();
            DeterministicJsonRoundTrip();
            CompromiseAndFreeContainment();
            DisclosureThresholdAndSingleEffect();
            VisitAssessmentCoordinationAndLegalSeparation();
            ActEightAuditAtZeroResources();
            Month24AlwaysTerminates();
            NullSafeLoadAndMonthlyReconciliation();
            RejectsPersonTargetsWithoutCost();
        }

        public static void CountryIndicesAndDossierProjection()
        {
            var engine = new IntelligenceEngine();
            engine.StartNew("RUS", 42);
            List<CountrySecurityState> countries = engine.GetCountryCapabilities();
            Assert(countries.Count == 8, "T01: exactly eight countries");
            int[,] expected =
            {
                { 66, 60, 70, 72, 58, 50, 48 }, { 78, 76, 72, 78, 70, 78, 82 },
                { 72, 68, 74, 68, 70, 48, 58 }, { 52, 58, 58, 66, 54, 62, 52 },
                { 62, 68, 64, 68, 72, 82, 76 }, { 68, 68, 66, 72, 66, 74, 70 },
                { 48, 56, 54, 62, 58, 72, 56 }, { 58, 70, 56, 68, 74, 76, 70 }
            };
            for (int i = 0; i < countries.Count; i++)
            {
                CountrySecurityState c = countries[i];
                Assert(c.valueStatus == "GAME", "T01: GAME classification");
                int[] actual = { c.foreignCollection, c.analysis, c.counterintelligence, c.protectiveSecurity, c.interagencyCoordination, c.legalOversight, c.internationalLiaison };
                for (int j = 0; j < actual.Length; j++) Assert(actual[j] == expected[i, j], "T01: exact initial GAME index " + c.iso3 + "/" + j);
            }
            List<Dossier> dossiers = engine.GetDossiers();
            Assert(dossiers.Count == 40, "T02: eight targets times five domains");
            Dossier own = Dossier(dossiers, "actor:RUS", "actor:RUS", "ECONOMY");
            Dossier foreign = Dossier(dossiers, "actor:RUS", "actor:USA", "ECONOMY");
            Assert(own.estimateLow == 55 && own.estimateHigh == 55 && own.confidence == 95, "T02: own exact value");
            Assert(foreign.estimateLow == 45 && foreign.estimateHigh == 85 && foreign.confidence == 30 && foreign.coverage == 35, "T02: public month-one brief");
            for (int i = 0; i < dossiers.Count; i++)
                Assert(dossiers[i].uncertainty == 100 - dossiers[i].confidence && dossiers[i].estimateLow <= dossiers[i].estimateHigh, "T02: interval invariant");
            Assert(typeof(Dossier).GetField("trueValue") == null && typeof(Dossier).GetField("runSeed") == null, "T03: no hidden DTO fields");
            PlannerProjection planner = engine.GetPlannerProjection();
            Assert(planner.ownCountry.iso3 == "RUS" && planner.ownDossiers.Count == 40, "T03: own planner whitelist");
            string plannerJson = Json(planner);
            Assert(!plannerJson.Contains("runSeed") && !plannerJson.Contains("trueValue") && !plannerJson.Contains("resolverRolls"), "T03: no hidden planner values");
        }

        public static void ZeroBudgetSafeChoices()
        {
            var engine = new IntelligenceEngine();
            engine.StartNew("BRA", 7);
            var budget = new IntelligenceBudget { availableAP = 0, treasury = 0 };
            List<AvailableIntelligenceAction> actions = engine.GetAvailableActions(budget);
            Assert(Available(actions, IntelligenceActions.ContinuePublicChannel).available, "T07: free public channel");
            Assert(Available(actions, IntelligenceActions.AdvanceMonth).available, "T07: free month advance");
            Assert(!Available(actions, IntelligenceActions.OsintReview).available, "T07: paid action refused");
            ActionResult result = engine.AdvanceMonth(Advance(engine, "zero-advance"), budget, null);
            Assert(result.accepted && budget.availableAP == 3 && budget.treasury == 0 && engine.State.month == 2, "T07: no debt or soft-lock");
        }

        public static void SharedBudgetAndIdempotency()
        {
            var engine = new IntelligenceEngine();
            engine.StartNew("RUS", 42);
            var budget = new IntelligenceBudget { availableAP = 3, treasury = 55 };
            IntelligenceCommand command = Command(engine, "shared-osint", IntelligenceActions.OsintReview, "actor:USA", "ECONOMY");
            ActionResult first = engine.ExecuteAction(command, budget);
            Assert(first.accepted && budget.availableAP == 2 && budget.treasury == 54, "Budget: shared AP/Treasury reservation");
            int revision = engine.State.revision;
            int dossierRevision = Dossier(engine.GetDossiers(), "actor:RUS", "actor:USA", "ECONOMY").revision;
            ActionResult replay = engine.ExecuteAction(command, budget);
            Assert(replay.accepted && replay.revision == first.revision && budget.availableAP == 2 && budget.treasury == 54 &&
                engine.State.revision == revision && engine.State.operations.Count == 1, "T04: repeated command has no duplicate cost");
            command.expectedRevision = 0;
            command.commandId = "stale-command";
            ActionResult stale = engine.ExecuteAction(command, budget);
            Assert(!stale.accepted && stale.reasonCodes.Contains("REVISION_MISMATCH") && budget.availableAP == 2 && budget.treasury == 54 &&
                Dossier(engine.GetDossiers(), "actor:RUS", "actor:USA", "ECONOMY").revision == dossierRevision, "Validation: stale command is free and inert");
        }

        public static void LiaisonRefusalRefundsOnlyTreasury()
        {
            var engine = new IntelligenceEngine();
            engine.StartNew("RUS", 19);
            var snapshot = new ResolverSnapshot { globalTension = 20 };
            snapshot.relations.Add(new RelationTruth { actorId = "actor:RUS", targetId = "actor:USA", value = -30 });
            engine.SynchronizeResolver(snapshot);
            var budget = new IntelligenceBudget { availableAP = 3, treasury = 55 };
            ActionResult queued = engine.ExecuteAction(Command(engine, "liaison-refusal", IntelligenceActions.LiaisonRequest, "actor:USA", "ECONOMY"), budget);
            Assert(queued.accepted && budget.availableAP == 2 && budget.treasury == 53, "Liaison: reservation");
            ActionResult resolved = engine.AdvanceMonth(Advance(engine, "liaison-refusal-advance"), budget, snapshot);
            Assert(resolved.accepted && resolved.resolvedOperations[0].outcome == OperationStates.NoResult &&
                resolved.resolvedOperations[0].reasonCodes.Contains("PARTNER_REFUSED_NO_RNG"), "Liaison: deterministic refusal");
            Assert(budget.availableAP == 3 && budget.treasury == 55 && resolved.coreEffects.Count == 0, "Liaison: AP spent, Treasury refunded, no Relations change");
        }

        public static void CancellationRefunds()
        {
            var engine = new IntelligenceEngine();
            engine.StartNew("RUS", 91);
            var budget = new IntelligenceBudget { availableAP = 3, treasury = 55 };
            engine.ExecuteAction(Command(engine, "cancel-osint", IntelligenceActions.OsintReview, "actor:USA", "ECONOMY"), budget);
            ActionResult protect = engine.ExecuteAction(Command(engine, "cancel-protect", IntelligenceActions.ProtectProgram, "actor:RUS", "AI"), budget);
            ActionResult queued = engine.ExecuteAction(Command(engine, "cancel-queued", IntelligenceActions.LiaisonRequest, "actor:DEU", "ECONOMY"), budget);
            Assert(queued.operation.state == OperationStates.Queued && budget.availableAP == 0 && budget.treasury == 49, "T05: queued setup");
            ActionResult refunded = engine.ExecuteAction(Cancel(engine, "cancel-queued-command", queued.operationId), budget);
            Assert(refunded.accepted && budget.availableAP == 1 && budget.treasury == 51 && queued.operation.state == OperationStates.Queued, "T05: returned result is a snapshot");
            Assert(engine.State.operations[2].state == OperationStates.Cancelled, "T05: queued operation cancelled");
            ActionResult active = engine.ExecuteAction(Cancel(engine, "cancel-active-command", protect.operationId), budget);
            Assert(active.accepted && budget.availableAP == 1 && budget.treasury == 51 && engine.State.operations[1].state == OperationStates.Cancelled,
                "Cancellation: ACTIVE has no refund");
        }

        public static void QueueLimitAndContainmentBypass()
        {
            var engine = new IntelligenceEngine();
            engine.StartNew("RUS", 77);
            var budget = new IntelligenceBudget { availableAP = 3, treasury = 55 };
            engine.ExecuteAction(Command(engine, "limit-auth", IntelligenceActions.AuthorizedCollection, "actor:USA", "AI"), budget);
            engine.ExecuteAction(Command(engine, "limit-protect", IntelligenceActions.ProtectProgram, "actor:RUS", "SPACE"), budget);
            engine.AdvanceMonth(Advance(engine, "limit-month-2"), budget, null);
            Assert(engine.State.month == 2 && budget.availableAP == 3, "T09: two long operations remain active");
            engine.ExecuteAction(Command(engine, "limit-queued-1", IntelligenceActions.OsintReview, "actor:DEU", "ECONOMY"), budget);
            engine.ExecuteAction(Command(engine, "limit-queued-2", IntelligenceActions.LiaisonRequest, "actor:FRA", "MILITARY"), budget);
            int ap = budget.availableAP;
            int treasury = budget.treasury;
            ActionResult rejected = engine.ExecuteAction(Command(engine, "limit-rejected", IntelligenceActions.VerifySource, "actor:JPN", "SPACE"), budget);
            Assert(!rejected.accepted && rejected.reasonCodes.Contains("QUEUE_LIMIT") && budget.availableAP == ap && budget.treasury == treasury, "T09: free rejection at queue limit");
            engine.State.incidents.Add(new Incident { incidentId = "incident-queue-test", operationId = "limit-auth", ownerId = "actor:RUS", domain = "AI", containmentAvailable = true });
            ActionResult containment = engine.ExecuteAction(IncidentCommand(engine, "limit-contain", IntelligenceActions.ContainCompromise, "incident-queue-test"), budget);
            Assert(containment.accepted && containment.operation.state == OperationStates.Active && budget.availableAP == ap && budget.treasury == treasury,
                "T09: mandatory containment bypasses full queue and active slots");
        }

        public static void DeterministicJsonRoundTrip()
        {
            var left = new IntelligenceEngine();
            left.StartNew("JPN", 912);
            var leftBudget = new IntelligenceBudget { availableAP = 3, treasury = 62 };
            IntelligenceCommand command = Command(left, "replay-auth", IntelligenceActions.AuthorizedCollection, "actor:CHN", "AI");
            left.ExecuteAction(command, leftBudget);
            IntelligenceState saved = FromJson((IntelligenceState)null, Json(left.State));
            var right = new IntelligenceEngine();
            string reason;
            Assert(right.Load(saved, 912, null, out reason), "Load: " + reason);
            var rightBudget = new IntelligenceBudget { availableAP = leftBudget.availableAP, treasury = leftBudget.treasury };
            ActionResult leftResult = left.AdvanceMonth(Advance(left, "replay-advance"), leftBudget, null);
            ActionResult rightResult = right.AdvanceMonth(Advance(right, "replay-advance"), rightBudget, null);
            Assert(leftResult.resolvedOperations.Count == 0 && rightResult.resolvedOperations.Count == 0, "Replay: two-month operation is still active");
            leftResult = left.AdvanceMonth(Advance(left, "replay-advance-2"), leftBudget, null);
            rightResult = right.AdvanceMonth(Advance(right, "replay-advance-2"), rightBudget, null);
            Assert(leftResult.resolvedOperations[0].quality == rightResult.resolvedOperations[0].quality &&
                leftResult.resolvedOperations[0].outcome == rightResult.resolvedOperations[0].outcome &&
                leftBudget.availableAP == rightBudget.availableAP && leftBudget.treasury == rightBudget.treasury, "T04: deterministic after JSON load");
            Assert(Json(left.State) == Json(right.State), "T04: complete persisted state replay");
            int revision = right.State.revision;
            int effects = CountCoreEffects(right.State);
            ActionResult repeated = right.AdvanceMonth(Advance(right, "replay-advance-2"), rightBudget, null);
            Assert(repeated.revision == rightResult.revision && right.State.revision == revision && CountCoreEffects(right.State) == effects,
                "T04: AdvanceMonth idempotency after load");
        }

        public static void CompromiseAndFreeContainment()
        {
            bool found = false;
            for (int seed = 1; seed <= 5000 && !found; seed++)
            {
                var engine = new IntelligenceEngine();
                engine.StartNew("RUS", seed);
                var budget = new IntelligenceBudget { availableAP = 3, treasury = 55 };
                engine.ExecuteAction(Command(engine, "compromise-auth", IntelligenceActions.AuthorizedCollection, "actor:USA", "AI"), budget);
                engine.AdvanceMonth(Advance(engine, "compromise-month-2"), budget, null);
                ActionResult resolved = engine.AdvanceMonth(Advance(engine, "compromise-month-3"), budget, null);
                if (resolved.resolvedOperations[0].outcome != OperationStates.Compromised) continue;
                found = true;
                Assert(engine.State.incidents.Count == 1 && engine.State.incidents[0].suspectedActorId == null &&
                    engine.State.incidents[0].disclosure != DisclosureStates.Public && resolved.coreEffects.Count == 0,
                    "T14: compromise is not public attribution or Relations mutation");
                budget.availableAP = 0;
                budget.treasury = 0;
                ActionResult contain = engine.ExecuteAction(IncidentCommand(engine, "free-contain", IntelligenceActions.ContainCompromise, engine.State.incidents[0].incidentId), budget);
                Assert(contain.accepted && budget.availableAP == 0 && budget.treasury == 0, "T14: zero-cost containment");
                ActionResult contained = engine.AdvanceMonth(Advance(engine, "free-contain-advance"), budget, null);
                Assert(contained.accepted && engine.State.incidents[0].contained && !engine.State.incidents[0].containmentAvailable,
                    "Containment: terminal and recurring effects stopped");
            }
            Assert(found, "Exposure/compromise: no deterministic COMPROMISED vector found");
        }

        public static void DisclosureThresholdAndSingleEffect()
        {
            var engine = new IntelligenceEngine();
            engine.StartNew("RUS", 15);
            var budget = new IntelligenceBudget { availableAP = 3, treasury = 55 };
            var incident = new Incident { incidentId = "incident-disclosure", operationId = "op-game", ownerId = "actor:RUS", domain = "AI", suspectedActorId = "actor:USA" };
            engine.State.incidents.Add(incident);
            IntelligenceCommand disclosure = IncidentCommand(engine, "disclose-low", IntelligenceActions.DiscloseIncident, incident.incidentId);
            disclosure.explicitDecision = true;
            ActionResult low = engine.ExecuteAction(disclosure, budget);
            Assert(!low.accepted && low.reasonCodes.Contains("DISCLOSURE_THRESHOLD_NOT_MET") && budget.availableAP == 3 && CountCoreEffects(engine.State) == 0,
                "T15: threshold rejection has no effect");
            incident.evidenceState = EvidenceStates.Corroborated;
            incident.attributionConfidence = 70;
            disclosure.commandId = "disclose-ready";
            disclosure.expectedRevision = engine.State.revision;
            ActionResult ready = engine.ExecuteAction(disclosure, budget);
            Assert(ready.accepted && budget.availableAP == 2 && ready.coreEffects.Count == 1 && ready.coreEffects[0].deltas.Count == 3,
                "T15: one explicit disclosure with capped effects");
            int revision = engine.State.revision;
            ActionResult replay = engine.ExecuteAction(disclosure, budget);
            Assert(replay.accepted && engine.State.revision == revision && budget.availableAP == 2 && CountCoreEffects(engine.State) == 1,
                "T15: disclosure replay is idempotent");
            disclosure.commandId = "disclose-twice";
            disclosure.expectedRevision = engine.State.revision;
            ActionResult twice = engine.ExecuteAction(disclosure, budget);
            Assert(!twice.accepted && twice.reasonCodes.Contains("INCIDENT_ALREADY_DISCLOSED") && CountCoreEffects(engine.State) == 1,
                "T15: once per incident");
            incident.correctionAvailable = true;
            ActionResult corrected = engine.ExecuteAction(IncidentCommand(engine, "attribution-correction", IntelligenceActions.AttributionCorrection, incident.incidentId), budget);
            Assert(corrected.accepted && corrected.coreEffects[0].deltas[0].delta == 2 && incident.disclosure == DisclosureStates.Public &&
                incident.suspectedActorId == null && incident.correctionApplied, "Correction: public correction restores at most Relations +2 and retains prior choice");
        }

        public static void VisitAssessmentCoordinationAndLegalSeparation()
        {
            var engine = new IntelligenceEngine();
            engine.StartNew("USA", 33);
            engine.State.month = 13;
            var snapshot = new ResolverSnapshot { globalTension = 40 };
            snapshot.visits.Add(new VisitPlanSnapshot
            {
                visitId = "visit-un-1", leaderEntity = "leader:USA", homeState = "USA", hostState = "DEU",
                summitId = "UN", status = "PLANNED", scheduledMonth = 13, legalReviewStatus = "PENDING"
            });
            engine.SynchronizeResolver(snapshot);
            var budget = new IntelligenceBudget { availableAP = 3, treasury = 65 };
            ActionResult assessed = engine.ExecuteAction(VisitCommand(engine, "visit-assess", IntelligenceActions.AssessVisit, "visit-un-1"), budget);
            Assert(assessed.accepted, "Visit: assessment queued");
            engine.AdvanceMonth(Advance(engine, "visit-assess-advance"), budget, snapshot);
            VisitSecurityAssessment assessment = engine.State.visitAssessments[0];
            Assert(assessment.securityRiskLow >= 0 && assessment.securityRiskHigh <= 100 && assessment.legalReviewStatus == "PENDING" &&
                assessment.bindingLegalEffect == "NONE" && assessment.legalAdvisory.bindingLegalEffect == "NONE", "T12: security does not modify law");
            int initialCenter = (assessment.securityRiskLow + assessment.securityRiskHigh) / 2;
            ActionResult coordinated = engine.ExecuteAction(VisitCommand(engine, "visit-coordinate", IntelligenceActions.CoordinateProtection, "visit-un-1"), budget);
            Assert(coordinated.accepted, "Visit: coordination queued");
            ActionResult coordinationResult = engine.AdvanceMonth(Advance(engine, "visit-coordinate-advance"), budget, snapshot);
            int bonus = coordinationResult.resolvedOperations[0].outcome == OperationStates.Success ? 15 :
                coordinationResult.resolvedOperations[0].outcome == OperationStates.Partial ? 8 : 0;
            Assert(assessment.coordinationBonus == bonus && assessment.legalReviewStatus == "PENDING" && assessment.bindingLegalEffect == "NONE",
                "Visit: exact coordination modifier and unchanged legal status");
            if (bonus > 0) Assert((assessment.securityRiskLow + assessment.securityRiskHigh) / 2 < initialCenter, "Visit: coordination reduces agenda-disruption estimate");
            ActionResult reassess = engine.ExecuteAction(VisitCommand(engine, "visit-reassess", IntelligenceActions.Reassess, "visit-un-1"), budget);
            Assert(reassess.accepted && reassess.operation.costAP == 0 && reassess.operation.treasuryReserved == 0, "Visit: one free reassessment");
            engine.AdvanceMonth(Advance(engine, "visit-reassess-advance"), budget, snapshot);
            int ap = budget.availableAP;
            ActionResult second = engine.ExecuteAction(VisitCommand(engine, "visit-reassess-twice", IntelligenceActions.Reassess, "visit-un-1"), budget);
            Assert(!second.accepted && second.reasonCodes.Contains("REASSESS_ALREADY_USED") && budget.availableAP == ap, "Visit: reassess once per visit");
            Assert(Available(engine.GetAvailableActions(new IntelligenceBudget { availableAP = 0, treasury = 0 }), IntelligenceActions.PostponeVisit).available &&
                Available(engine.GetAvailableActions(new IntelligenceBudget { availableAP = 0, treasury = 0 }), IntelligenceActions.ReturnHome).available,
                "T11: safe visit choices remain external and free");
        }

        public static void ActEightAuditAtZeroResources()
        {
            var engine = new IntelligenceEngine();
            engine.StartNew("BRA", 18);
            engine.State.month = 22;
            engine.SynchronizeResolver(new ResolverSnapshot { globalTension = 20, aiSafetyDebt = true });
            var budget = new IntelligenceBudget { availableAP = 0, treasury = 0 };
            IntelligenceCommand audit = Command(engine, "public-audit", IntelligenceActions.RequestPublicAudit, null, null);
            audit.aiSafetyDebt = true;
            ActionResult result = engine.ExecuteAction(audit, budget);
            Assert(result.accepted && result.publicAudit != null && result.publicAudit.aiSafetyVerified && !result.publicAudit.randomOutcome &&
                !result.publicAudit.lunarRewardsGranted && result.coreEffects.Count == 1 && result.coreEffects[0].deltas.Count == 0 &&
                result.coreEffects[0].flags.Count == 3 && budget.availableAP == 0 && budget.treasury == 0, "T17: free act-eight recovery, no lunar reward");
            audit.commandId = "public-audit-twice";
            audit.expectedRevision = engine.State.revision;
            ActionResult twice = engine.ExecuteAction(audit, budget);
            Assert(!twice.accepted && twice.reasonCodes.Contains("PUBLIC_AUDIT_ALREADY_USED") && CountCoreEffects(engine.State) == 1,
                "T17: public audit once per run");
        }

        public static void Month24AlwaysTerminates()
        {
            var engine = new IntelligenceEngine();
            engine.StartNew("RUS", 24);
            engine.State.month = 23;
            var budget = new IntelligenceBudget { availableAP = 3, treasury = 55 };
            engine.ExecuteAction(Command(engine, "final-auth", IntelligenceActions.AuthorizedCollection, "actor:USA", "MILITARY"), budget);
            engine.AdvanceMonth(Advance(engine, "final-enter-24"), budget, null);
            Assert(engine.State.month == 24 && engine.State.operations[0].state == OperationStates.Active, "T18: ready operation waits for finalization");
            engine.State.operations.Add(new IntelOperation
            {
                operationId = "final-residue", commandId = "final-residue-command", actorId = "actor:RUS", targetId = "actor:DEU",
                domain = "ECONOMY", type = IntelligenceActions.OsintReview, state = OperationStates.Queued, queuedMonth = 24, costAP = 1, treasuryReserved = 1
            });
            budget.availableAP--;
            budget.treasury--;
            ActionResult rejected = engine.ExecuteAction(Command(engine, "beyond-25", IntelligenceActions.AuthorizedCollection, "actor:FRA", "AI"), budget);
            Assert(!rejected.accepted && rejected.reasonCodes.Contains("BEYOND_CAMPAIGN"), "T10: month 25 operation rejected");
            engine.State.operations[0].state = OperationStates.Resolving;
            int apBeforeResolvingCancel = budget.availableAP;
            ActionResult resolvingCancel = engine.ExecuteAction(Cancel(engine, "cancel-resolving", engine.State.operations[0].operationId), budget);
            Assert(!resolvingCancel.accepted && resolvingCancel.reasonCodes.Contains("ALREADY_RESOLVING") && budget.availableAP == apBeforeResolvingCancel,
                "T06: RESOLVING cancellation rejected without locking resolution");
            ActionResult final = engine.AdvanceMonth(Advance(engine, "final-advance"), budget, null);
            Assert(final.accepted && engine.State.isCompleted && engine.State.operations[0].IsTerminal() &&
                engine.State.operations[1].state == OperationStates.Cancelled && engine.State.operations[1].cancellationReason == "CAMPAIGN_FINALIZED",
                "T18: ready resolves and residue cancels");
            for (int i = 0; i < engine.State.operations.Count; i++) Assert(engine.State.operations[i].IsTerminal(), "T18: no nonterminal operation remains");
        }

        public static void NullSafeLoadAndMonthlyReconciliation()
        {
            var empty = new IntelligenceEngine();
            string reason;
            Assert(!empty.Load(null, 1, null, out reason) && reason == "STATE_NULL", "Load: null is a safe rejection");
            var engine = new IntelligenceEngine();
            engine.StartNew("RUS", 8);
            IntelligenceState state = engine.State;
            state.countries = null;
            state.dossiers = null;
            state.operations = null;
            state.incidents = null;
            state.visitAssessments = null;
            state.processedCommands = null;
            state.eventLog = null;
            state.publicChannelUses = null;
            state.monthlyEffects = null;
            IntelligenceState roundTrip = FromJson((IntelligenceState)null, Json(state));
            var loaded = new IntelligenceEngine();
            Assert(loaded.Load(roundTrip, 8, null, out reason) && loaded.State.countries.Count == 8 && loaded.GetDossiers().Count == 40,
                "Load: null lists normalized: " + reason);
            var snapshot = new ResolverSnapshot { globalTension = 20 };
            snapshot.domainValues.Add(new CountryDomainTruth { iso3 = "USA", domain = "ECONOMY", value = 100 });
            snapshot.domainValues.Add(new CountryDomainTruth { iso3 = "RUS", domain = "ECONOMY", value = 33 });
            var budget = new IntelligenceBudget { availableAP = 3, treasury = 55 };
            loaded.AdvanceMonth(Advance(loaded, "reconcile"), budget, snapshot);
            Dossier foreign = Dossier(loaded.GetDossiers(), "actor:RUS", "actor:USA", "ECONOMY");
            Dossier own = Dossier(loaded.GetDossiers(), "actor:RUS", "actor:RUS", "ECONOMY");
            Assert(foreign.estimateLow == 45 && foreign.estimateHigh == 100 && foreign.status == DossierStatuses.Stale,
                "T02: stale reconciliation extends only required foreign boundary");
            Assert(own.estimateLow == 33 && own.estimateHigh == 33, "T02: own exact reconciliation");
        }

        public static void RejectsPersonTargetsWithoutCost()
        {
            var engine = new IntelligenceEngine();
            engine.StartNew("RUS", 16);
            var budget = new IntelligenceBudget { availableAP = 3, treasury = 55 };
            ActionResult leader = engine.ExecuteAction(Command(engine, "person-target", IntelligenceActions.OsintReview, "leader:USA", "AI"), budget);
            Assert(!leader.accepted && leader.reasonCodes.Contains("INVALID_FOREIGN_TARGET") && budget.availableAP == 3 && budget.treasury == 55 && engine.State.operations.Count == 0,
                "T16: leader/person is never an operation target");
            engine.State.incidents.Add(new Incident
            {
                incidentId = "incident-leader-accusation", operationId = "op-game", ownerId = "actor:RUS", domain = "AI",
                suspectedActorId = "leader:USA", evidenceState = EvidenceStates.Corroborated, attributionConfidence = 100
            });
            IntelligenceCommand disclosure = IncidentCommand(engine, "leader-accusation", IntelligenceActions.DiscloseIncident, "incident-leader-accusation");
            disclosure.explicitDecision = true;
            ActionResult accused = engine.ExecuteAction(disclosure, budget);
            Assert(!accused.accepted && accused.reasonCodes.Contains("INVALID_SUSPECTED_ACTOR") && CountCoreEffects(engine.State) == 0,
                "T16: leader cannot be accused");
        }

#if INTELLIGENCE_SELF_TEST_MAIN
        public static int Main()
        {
            try
            {
                RunAll();
                Console.WriteLine("IntelligenceSelfTests: 14/14 PASS (pure C#, no Unity)");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception.ToString());
                return 1;
            }
        }
#endif

        private static IntelligenceCommand Command(IntelligenceEngine engine, string id, string type, string targetId, string domain)
        {
            return new IntelligenceCommand
            {
                commandId = id,
                gameId = engine.State.gameId,
                month = engine.State.month,
                actorId = IntelligenceActor(engine.State.playerIso3),
                type = type,
                expectedRevision = engine.State.revision,
                targetId = targetId,
                domain = domain
            };
        }

        private static IntelligenceCommand Cancel(IntelligenceEngine engine, string id, string operationId)
        {
            IntelligenceCommand command = Command(engine, id, IntelligenceActions.CancelOperation, null, null);
            command.operationId = operationId;
            return command;
        }

        private static IntelligenceCommand IncidentCommand(IntelligenceEngine engine, string id, string type, string incidentId)
        {
            IntelligenceCommand command = Command(engine, id, type, null, null);
            command.incidentId = incidentId;
            return command;
        }

        private static IntelligenceCommand VisitCommand(IntelligenceEngine engine, string id, string type, string visitId)
        {
            IntelligenceCommand command = Command(engine, id, type, null, "DIPLOMACY");
            command.visitId = visitId;
            return command;
        }

        private static MonthAdvanceCommand Advance(IntelligenceEngine engine, string id)
        {
            return new MonthAdvanceCommand
            {
                commandId = id,
                gameId = engine.State.gameId,
                month = engine.State.month,
                actorId = IntelligenceActor(engine.State.playerIso3),
                expectedRevision = engine.State.revision
            };
        }

        private static string IntelligenceActor(string iso3) { return "actor:" + iso3; }

        private static Dossier Dossier(List<Dossier> dossiers, string observer, string target, string domain)
        {
            for (int i = 0; i < dossiers.Count; i++)
                if (dossiers[i].observerId == observer && dossiers[i].targetId == target && dossiers[i].domain == domain) return dossiers[i];
            throw new InvalidOperationException("Dossier not found: " + observer + "/" + target + "/" + domain);
        }

        private static AvailableIntelligenceAction Available(List<AvailableIntelligenceAction> actions, string id)
        {
            for (int i = 0; i < actions.Count; i++) if (actions[i].actionId == id) return actions[i];
            throw new InvalidOperationException("Available action not found: " + id);
        }

        private static int CountCoreEffects(IntelligenceState state)
        {
            int count = 0;
            for (int i = 0; i < state.processedCommands.Count; i++)
                if (state.processedCommands[i] != null && state.processedCommands[i].result != null) count += state.processedCommands[i].result.coreEffects.Count;
            return count;
        }

        private static string Json(object value)
        {
            var serializer = new DataContractJsonSerializer(value.GetType());
            using (var stream = new MemoryStream())
            {
                serializer.WriteObject(stream, value);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }

        private static T FromJson<T>(T ignored, string json)
        {
            var serializer = new DataContractJsonSerializer(typeof(T));
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                return (T)serializer.ReadObject(stream);
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
