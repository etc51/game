using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SovereignVector.Intelligence
{
    // Pure C# simulation service. No Unity, Core, International, UI or rendering dependency.
    // The caller owns the shared 3 AP/month budget and applies returned CoreEffectRequest DTOs.
    public sealed class IntelligenceEngine
    {
        private IntelligenceState _state;
        private int _runSeed;
        private List<CountryDomainTruth> _truth = IntelligenceCatalog.CreateInitialTruth();
        private readonly Dictionary<string, int> _relations = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly HashSet<string> _disputes = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, VisitPlanSnapshot> _visits = new Dictionary<string, VisitPlanSnapshot>(StringComparer.Ordinal);

        public IntelligenceState State { get { return _state; } }

        public IntelligenceState StartNew(string playerIso3, int seed)
        {
            if (!IntelligenceCatalog.IsCountry(playerIso3)) throw new ArgumentException("UNKNOWN_PLAYER_ISO3", "playerIso3");
            _runSeed = seed;
            _truth = IntelligenceCatalog.CreateInitialTruth();
            _state = IntelligenceCatalog.Create(playerIso3, seed);
            SynchronizeResolver(new ResolverSnapshot { globalTension = 20 });
            return _state;
        }

        // Null-safe load. The seed remains service-side and is never written into IntelligenceState.
        public bool Load(IntelligenceState state, int seed, ResolverSnapshot resolver, out string reason)
        {
            if (state == null)
            {
                reason = "STATE_NULL";
                return false;
            }
            if (state.schemaVersion != 1)
            {
                reason = "UNSUPPORTED_SCHEMA_VERSION";
                return false;
            }
            if (!IntelligenceCatalog.IsCountry(state.playerIso3))
            {
                reason = "UNKNOWN_PLAYER_ISO3";
                return false;
            }
            string expectedGameId = "EARTH2026_GAME:" + seed.ToString(CultureInfo.InvariantCulture);
            if (!string.IsNullOrEmpty(state.gameId) && state.gameId != expectedGameId)
            {
                reason = "GAME_ID_SEED_MISMATCH";
                return false;
            }

            _runSeed = seed;
            _state = state;
            _state.gameId = expectedGameId;
            _truth = IntelligenceCatalog.CreateInitialTruth();
            SynchronizeResolver(resolver ?? new ResolverSnapshot { globalTension = state.globalTension });
            IntelligenceCatalog.Normalize(_state, _truth);
            reason = string.Empty;
            return true;
        }

        // Trusted adapter input. Supply current exact values before commands; null entries are ignored safely.
        // This method does not spend AP, increment revision or expose the snapshot through query DTOs.
        public void SynchronizeResolver(ResolverSnapshot resolver)
        {
            if (resolver == null) return;
            resolver.EnsureLists();
            if (_truth == null) _truth = IntelligenceCatalog.CreateInitialTruth();
            for (int i = 0; i < resolver.domainValues.Count; i++)
            {
                CountryDomainTruth value = resolver.domainValues[i];
                if (value == null || !IntelligenceCatalog.IsCountry(value.iso3) || !IntelligenceCatalog.IsDomain(value.domain)) continue;
                SetTruth(value.iso3, value.domain, IntelligenceCatalog.Clamp(value.value, 0, 100));
            }

            _relations.Clear();
            for (int i = 0; i < resolver.relations.Count; i++)
            {
                RelationTruth relation = resolver.relations[i];
                if (relation == null || IntelligenceCatalog.IsoFromActor(relation.actorId) == null || IntelligenceCatalog.IsoFromActor(relation.targetId) == null) continue;
                _relations[RelationKey(relation.actorId, relation.targetId)] = IntelligenceCatalog.Clamp(relation.value, -100, 100);
            }
            _disputes.Clear();
            for (int i = 0; i < resolver.publicDisputePairs.Count; i++)
            {
                string pair = CanonicalPair(resolver.publicDisputePairs[i]);
                if (pair != null) _disputes.Add(pair);
            }
            _visits.Clear();
            for (int i = 0; i < resolver.visits.Count; i++)
            {
                VisitPlanSnapshot visit = resolver.visits[i];
                if (visit == null || !IsSafeEntityId(visit.visitId) || visit.leaderEntity == null ||
                    !visit.leaderEntity.StartsWith("leader:", StringComparison.Ordinal) ||
                    !IntelligenceCatalog.IsCountry(visit.leaderEntity.Substring(7))) continue;
                _visits[visit.visitId] = visit;
            }
            if (_state != null)
            {
                _state.globalTension = IntelligenceCatalog.Clamp(resolver.globalTension, 0, 100);
                _state.aiSafetyDebt = resolver.aiSafetyDebt;
                _state.criticalAiDebt = resolver.criticalAiDebt;
            }
        }

        public List<CountrySecurityState> GetCountryCapabilities()
        {
            var copy = new List<CountrySecurityState>();
            if (_state == null) return copy;
            for (int i = 0; i < _state.countries.Count; i++) copy.Add(CopyCountry(_state.countries[i]));
            return copy;
        }

        // Returns only the player's own observer projection; foreign exact domain values are absent by construction.
        public List<Dossier> GetDossiers()
        {
            var copy = new List<Dossier>();
            if (_state == null) return copy;
            string observer = IntelligenceCatalog.Actor(_state.playerIso3);
            for (int i = 0; i < _state.dossiers.Count; i++)
                if (_state.dossiers[i] != null && _state.dossiers[i].observerId == observer) copy.Add(CopyDossier(_state.dossiers[i]));
            return copy;
        }

        public PlannerProjection GetPlannerProjection()
        {
            var projection = new PlannerProjection { publicSafeChoices = new List<string>() };
            if (_state == null) return projection;
            string own = IntelligenceCatalog.Actor(_state.playerIso3);
            projection.ownCountryId = own;
            projection.month = _state.month;
            projection.publicGlobalTension = _state.globalTension;
            projection.ownCountry = CopyCountry(IntelligenceCatalog.FindCountry(_state, _state.playerIso3));
            for (int i = 0; i < _state.dossiers.Count; i++)
                if (_state.dossiers[i].observerId == own) projection.ownDossiers.Add(CopyDossier(_state.dossiers[i]));
            for (int i = 0; i < _state.operations.Count; i++)
                if (_state.operations[i].actorId == own) projection.ownOperations.Add(CopyOperation(_state.operations[i]));
            for (int i = 0; i < _state.incidents.Count; i++)
                if (_state.incidents[i].ownerId == own) projection.ownIncidents.Add(CopyIncident(_state.incidents[i]));
            for (int i = 0; i < _state.visitAssessments.Count; i++)
                if (_state.visitAssessments[i].leaderEntity == "leader:" + _state.playerIso3) projection.ownVisitAssessments.Add(CopyVisit(_state.visitAssessments[i]));
            AddSafeFallbacks(projection.publicSafeChoices, own);
            return projection;
        }

        public List<AvailableIntelligenceAction> GetAvailableActions(IntelligenceBudget budget)
        {
            var actions = new List<AvailableIntelligenceAction>();
            if (_state == null) return actions;
            string actor = IntelligenceCatalog.Actor(_state.playerIso3);
            string[] queuedActions =
            {
                IntelligenceActions.OsintReview, IntelligenceActions.LiaisonRequest, IntelligenceActions.AuthorizedCollection,
                IntelligenceActions.VerifySource, IntelligenceActions.SecurityAudit, IntelligenceActions.ProtectProgram,
                IntelligenceActions.ContainCompromise, IntelligenceActions.AssessVisit, IntelligenceActions.CoordinateProtection,
                IntelligenceActions.Reassess
            };
            for (int i = 0; i < queuedActions.Length; i++)
            {
                OperationDefinition definition = IntelligenceCatalog.Definition(queuedActions[i]);
                var available = new AvailableIntelligenceAction
                {
                    actionId = definition.id,
                    costAP = definition.costAP,
                    costTreasury = definition.costTreasury,
                    durationMonths = definition.duration,
                    available = true
                };
                available.domains.AddRange(definition.domains);
                if (_state.isCompleted) available.reasonCodes.Add("CAMPAIGN_FINALIZED");
                if (!IsValidBudget(budget)) available.reasonCodes.Add("INVALID_BUDGET");
                else
                {
                    if (budget.availableAP < definition.costAP) available.reasonCodes.Add("INSUFFICIENT_AP");
                    if (budget.treasury < definition.costTreasury) available.reasonCodes.Add("INSUFFICIENT_TREASURY");
                }
                if (_state.month + definition.duration - 1 > IntelligenceIds.CampaignMonths) available.reasonCodes.Add("BEYOND_CAMPAIGN");
                bool containment = definition.id == IntelligenceActions.ContainCompromise;
                if (!containment && CountQueuedOrActive(actor) >= IntelligenceIds.MaxQueuedOrActiveOperations) available.reasonCodes.Add("QUEUE_LIMIT");
                if (containment && !HasActiveOwnIncident(actor)) available.reasonCodes.Add("NO_ACTIVE_INCIDENT");
                if (definition.id == IntelligenceActions.Reassess && !HasReassessableVisit(actor)) available.reasonCodes.Add("NO_REASSESSABLE_VISIT");
                if (definition.id == IntelligenceActions.AuthorizedCollection)
                    available.riskPreview = BuildRiskPreview(actor);
                available.available = available.reasonCodes.Count == 0;
                if (!available.available) AddSafeFallbacks(available.availableFallbacks, actor);
                actions.Add(available);
            }
            actions.Add(BuildImmediateAvailability(IntelligenceActions.ContinuePublicChannel, 0, 0, budget, !HasPublicChannelUse(actor), "PUBLIC_CHANNEL_ALREADY_USED"));
            bool disclosurePossible = HasDisclosableIncident(actor);
            actions.Add(BuildImmediateAvailability(IntelligenceActions.DiscloseIncident, 1, 0, budget, disclosurePossible, "DISCLOSURE_THRESHOLD_NOT_MET"));
            actions.Add(BuildImmediateAvailability(IntelligenceActions.AttributionCorrection, 0, 0, budget, HasCorrectableIncident(actor), "ATTRIBUTION_CORRECTION_NOT_AVAILABLE"));
            bool auditPossible = !_state.publicAuditUsed && _state.month >= 22 && (_state.aiSafetyDebt || _state.criticalAiDebt);
            actions.Add(BuildImmediateAvailability(IntelligenceActions.RequestPublicAudit, 0, 0, budget, auditPossible, "PUBLIC_AUDIT_NOT_AVAILABLE"));
            actions.Add(BuildImmediateAvailability(IntelligenceActions.AdvanceMonth, 0, 0, budget, !_state.isCompleted, "CAMPAIGN_FINALIZED"));
            actions.Add(ExternalSafeAction(IntelligenceActions.PostponeVisit));
            actions.Add(ExternalSafeAction(IntelligenceActions.ReturnHome));
            actions.Add(ExternalSafeAction(IntelligenceActions.DeferLegalRequest));
            return actions;
        }

        public ActionResult ExecuteAction(IntelligenceCommand command, IntelligenceBudget budget)
        {
            if (_state == null) return UnstoredFailure(command == null ? null : command.commandId, "ENGINE_NOT_STARTED", budget);
            if (command == null) return UnstoredFailure(null, "COMMAND_NULL", budget);
            if (!string.IsNullOrEmpty(command.commandId))
            {
                ProcessedIntelligenceCommand previous = IntelligenceCatalog.FindProcessed(_state, command.commandId);
                if (previous != null && previous.result != null) return CopyActionResult(previous.result);
            }

            ActionResult result = NewResult(command.commandId, budget);
            string validation = ValidateEnvelope(command.commandId, command.gameId, command.month, command.actorId, command.expectedRevision);
            if (validation != null) return Reject(command.commandId, budget, validation);
            if (command.actorId != IntelligenceCatalog.Actor(_state.playerIso3)) return Reject(command.commandId, budget, "ONLY_SELECTED_ACTOR_COMMANDS");
            if (!IsValidBudget(budget)) return Reject(command.commandId, budget, "INVALID_BUDGET");
            if (_state.isCompleted) return Reject(command.commandId, budget, "CAMPAIGN_FINALIZED");

            if (command.type == IntelligenceActions.CancelOperation) return CancelOperation(command, budget);
            if (command.type == IntelligenceActions.ContinuePublicChannel) return ContinuePublicChannel(command, budget);
            if (command.type == IntelligenceActions.DiscloseIncident) return DiscloseIncident(command, budget);
            if (command.type == IntelligenceActions.AttributionCorrection) return CorrectAttribution(command, budget);
            if (command.type == IntelligenceActions.RequestPublicAudit) return RequestPublicAudit(command, budget);

            OperationDefinition definition = IntelligenceCatalog.Definition(command.type);
            if (definition == null) return Reject(command.commandId, budget, "UNKNOWN_ACTION");
            IntelOperation draft;
            string operationError = ValidateOperation(command, definition, out draft);
            if (operationError != null) return Reject(command.commandId, budget, operationError);
            if (CountQueuedOrActive(command.actorId) >= IntelligenceIds.MaxQueuedOrActiveOperations && definition.id != IntelligenceActions.ContainCompromise)
                return Reject(command.commandId, budget, "QUEUE_LIMIT");
            if (_state.month + definition.duration - 1 > IntelligenceIds.CampaignMonths)
                return Reject(command.commandId, budget, "BEYOND_CAMPAIGN");
            if (budget.availableAP < definition.costAP) return Reject(command.commandId, budget, "INSUFFICIENT_AP");
            if (budget.treasury < definition.costTreasury) return Reject(command.commandId, budget, "INSUFFICIENT_TREASURY");

            budget.availableAP -= definition.costAP;
            budget.treasury -= definition.costTreasury;
            draft.operationId = NextOperationId();
            draft.commandId = command.commandId;
            draft.actorId = command.actorId;
            draft.type = definition.id;
            draft.state = OperationStates.Queued;
            draft.queuedMonth = _state.month;
            draft.costAP = definition.costAP;
            draft.treasuryReserved = definition.costTreasury;
            _state.operations.Add(draft);
            _state.revision++;
            result = NewResult(command.commandId, budget);
            result.accepted = true;
            result.operationId = draft.operationId;
            result.reasonCodes.Add("OPERATION_QUEUED");
            if (definition.id == IntelligenceActions.AuthorizedCollection) result.reasonCodes.Add("LEGAL_REVIEW_CLEAR");
            AddEvent(result, "IntelOperationQueued", draft.actorId, draft.operationId, result.reasonCodes);
            TryActivate(draft, result);
            result.revision = _state.revision;
            result.operation = CopyOperation(draft);
            return Accept(result);
        }

        public ActionResult AdvanceMonth(MonthAdvanceCommand command, IntelligenceBudget budget, ResolverSnapshot resolver)
        {
            if (_state == null) return UnstoredFailure(command == null ? null : command.commandId, "ENGINE_NOT_STARTED", budget);
            if (command == null) return UnstoredFailure(null, "COMMAND_NULL", budget);
            if (!string.IsNullOrEmpty(command.commandId))
            {
                ProcessedIntelligenceCommand previous = IntelligenceCatalog.FindProcessed(_state, command.commandId);
                if (previous != null && previous.result != null) return CopyActionResult(previous.result);
            }
            string validation = ValidateEnvelope(command.commandId, command.gameId, command.month, command.actorId, command.expectedRevision);
            if (validation != null) return Reject(command.commandId, budget, validation);
            if (command.actorId != IntelligenceCatalog.Actor(_state.playerIso3)) return Reject(command.commandId, budget, "ONLY_PLAYER_ADVANCES_MONTH");
            if (!IsValidBudget(budget)) return Reject(command.commandId, budget, "INVALID_BUDGET");
            if (_state.isCompleted) return Reject(command.commandId, budget, "CAMPAIGN_FINALIZED");

            SynchronizeResolver(resolver);
            _state.revision++;
            ActionResult result = NewResult(command.commandId, budget);
            result.accepted = true;
            result.reasonCodes.Add("MONTH_ADVANCED");
            ExpireProtections();

            var ready = new List<IntelOperation>();
            for (int i = 0; i < _state.operations.Count; i++)
            {
                IntelOperation operation = _state.operations[i];
                if ((operation.state == OperationStates.Active || operation.state == OperationStates.Resolving) &&
                    operation.readyMonth > 0 && operation.readyMonth <= _state.month) ready.Add(operation);
            }
            for (int i = 0; i < ready.Count; i++)
            {
                ready[i].state = OperationStates.Resolving;
                ResolveOperation(ready[i], result, budget);
            }
            ApplyRecurringIncidentPressure();
            ReconcileDossiers();

            if (_state.month == IntelligenceIds.CampaignMonths)
            {
                FinalizeCampaign(result, budget);
            }
            else
            {
                _state.month++;
                budget.availableAP = IntelligenceIds.MonthlyActionPoints;
                for (int i = 0; i < _state.operations.Count; i++)
                    if (_state.operations[i].state == OperationStates.Queued) TryActivate(_state.operations[i], result);
                int queuedReservation = 0;
                for (int i = 0; i < _state.operations.Count; i++)
                    if (_state.operations[i].actorId == command.actorId && _state.operations[i].state == OperationStates.Queued)
                        queuedReservation += _state.operations[i].costAP;
                budget.availableAP = IntelligenceCatalog.Clamp(IntelligenceIds.MonthlyActionPoints - queuedReservation, 0, IntelligenceIds.MonthlyActionPoints);
            }
            result.revision = _state.revision;
            result.availableAP = budget.availableAP;
            result.treasury = budget.treasury;
            return Accept(result);
        }

        private string ValidateOperation(IntelligenceCommand command, OperationDefinition definition, out IntelOperation operation)
        {
            operation = new IntelOperation
            {
                targetId = command.targetId,
                domain = command.domain,
                visitId = command.visitId,
                incidentId = command.incidentId
            };
            if (definition.id == IntelligenceActions.ContainCompromise && string.IsNullOrEmpty(operation.domain))
            {
                Incident existing = IntelligenceCatalog.FindIncident(_state, command.incidentId);
                if (existing != null) operation.domain = existing.domain;
            }
            if (!Contains(definition.domains, operation.domain)) return "DOMAIN_NOT_ALLOWED";
            string actorIso = IntelligenceCatalog.IsoFromActor(command.actorId);
            if (actorIso == null) return "INVALID_ACTOR";

            bool collection = definition.id == IntelligenceActions.OsintReview || definition.id == IntelligenceActions.LiaisonRequest ||
                definition.id == IntelligenceActions.AuthorizedCollection || definition.id == IntelligenceActions.VerifySource;
            if (collection)
            {
                if (IntelligenceCatalog.IsoFromActor(command.targetId) == null || command.targetId == command.actorId) return "INVALID_FOREIGN_TARGET";
                if (IntelligenceCatalog.FindDossier(_state, command.actorId, command.targetId, command.domain) == null)
                {
                    string targetIso = IntelligenceCatalog.IsoFromActor(command.targetId);
                    _state.dossiers.Add(IntelligenceCatalog.CreateDossier(command.actorId, command.targetId, command.domain, _state.month,
                        IntelligenceCatalog.Truth(_truth, targetIso, command.domain)));
                }
                if (definition.id == IntelligenceActions.AuthorizedCollection)
                {
                    CountrySecurityState actor = IntelligenceCatalog.FindCountry(_state, actorIso);
                    // Deterministic in-game mandate review only; no operational scenario is represented.
                    if (actor.legalOversight < 35) return "LEGAL_REVIEW_NOT_CLEAR";
                }
                if (definition.id == IntelligenceActions.VerifySource && !string.IsNullOrEmpty(command.incidentId))
                {
                    Incident incident = IntelligenceCatalog.FindIncident(_state, command.incidentId);
                    if (incident == null || incident.ownerId != command.actorId) return "INCIDENT_NOT_FOUND";
                }
            }
            else if (definition.id == IntelligenceActions.SecurityAudit || definition.id == IntelligenceActions.ProtectProgram)
            {
                if (!string.IsNullOrEmpty(command.targetId) && command.targetId != command.actorId) return "OWN_COUNTRY_TARGET_REQUIRED";
                operation.targetId = command.actorId;
            }
            else if (definition.id == IntelligenceActions.ContainCompromise)
            {
                Incident incident = IntelligenceCatalog.FindIncident(_state, command.incidentId);
                if (incident == null || incident.ownerId != command.actorId) return "INCIDENT_NOT_FOUND";
                if (incident.contained || !incident.containmentAvailable) return "INCIDENT_ALREADY_CONTAINED";
                operation.domain = incident.domain;
                operation.targetId = command.actorId;
            }
            else if (definition.id == IntelligenceActions.AssessVisit || definition.id == IntelligenceActions.CoordinateProtection || definition.id == IntelligenceActions.Reassess)
            {
                VisitPlanSnapshot visit;
                if (!IsSafeEntityId(command.visitId) || !_visits.TryGetValue(command.visitId, out visit)) return "VISIT_NOT_FOUND";
                if (visit.leaderEntity != "leader:" + actorIso) return "NOT_OWN_VISIT";
                if (visit.status == "CANCELLED" || visit.status == "COMPLETED" || visit.status == "RETURNED_HOME") return "VISIT_NOT_ACTIVE";
                if (!IntelligenceCatalog.IsCountry(visit.hostState) && IntelligenceCatalog.IsoFromActor(visit.hostState) == null) return "INVALID_VISIT_HOST";
                VisitSecurityAssessment assessment = IntelligenceCatalog.FindVisit(_state, command.visitId);
                if (definition.id != IntelligenceActions.AssessVisit && assessment == null) return "VISIT_ASSESSMENT_REQUIRED";
                if (definition.id == IntelligenceActions.Reassess && assessment.reassessUsed) return "REASSESS_ALREADY_USED";
                operation.targetId = "visit:" + command.visitId;
                operation.domain = "DIPLOMACY";
                operation.summitId = visit.summitId;
                operation.legalReviewStatus = visit.legalReviewStatus;
            }

            string uniqueTarget = operation.targetId;
            if (definition.id == IntelligenceActions.ContainCompromise) uniqueTarget = "incident:" + command.incidentId;
            for (int i = 0; i < _state.operations.Count; i++)
            {
                IntelOperation existing = _state.operations[i];
                string existingTarget = existing.targetId;
                if (existing.type == IntelligenceActions.ContainCompromise) existingTarget = "incident:" + existing.incidentId;
                if (!existing.IsTerminal() && existing.actorId == command.actorId && existingTarget == uniqueTarget && existing.domain == operation.domain)
                    return "DUPLICATE_ACTIVE_KEY";
            }
            return null;
        }

        private ActionResult CancelOperation(IntelligenceCommand command, IntelligenceBudget budget)
        {
            IntelOperation operation = IntelligenceCatalog.FindOperation(_state, command.operationId);
            if (operation == null || operation.actorId != command.actorId) return Reject(command.commandId, budget, "OPERATION_NOT_FOUND");
            if (operation.state == OperationStates.Resolving) return Reject(command.commandId, budget, "ALREADY_RESOLVING");
            if (operation.IsTerminal()) return Reject(command.commandId, budget, "OPERATION_ALREADY_TERMINAL");

            bool queued = operation.state == OperationStates.Queued;
            operation.state = OperationStates.Cancelled;
            operation.cancellationReason = "PLAYER_CANCELLED";
            if (queued)
            {
                budget.availableAP = IntelligenceCatalog.Clamp(budget.availableAP + operation.costAP, 0, IntelligenceIds.MonthlyActionPoints);
                budget.treasury = IntelligenceCatalog.Clamp(budget.treasury + operation.treasuryReserved, 0, 100);
            }
            _state.revision++;
            ActionResult result = NewResult(command.commandId, budget);
            result.accepted = true;
            result.operationId = operation.operationId;
            result.operation = CopyOperation(operation);
            result.reasonCodes.Add(queued ? "CANCELLED_WITH_FULL_REFUND" : "ACTIVE_CANCELLED_WITHOUT_REFUND");
            AddEvent(result, "IntelOperationCancelled", operation.actorId, operation.operationId, result.reasonCodes);
            result.revision = _state.revision;
            return Accept(result);
        }

        private ActionResult ContinuePublicChannel(IntelligenceCommand command, IntelligenceBudget budget)
        {
            if (HasPublicChannelUse(command.actorId)) return Reject(command.commandId, budget, "PUBLIC_CHANNEL_ALREADY_USED");
            Dossier dossier = null;
            if (!string.IsNullOrEmpty(command.targetId) || !string.IsNullOrEmpty(command.domain))
            {
                if (IntelligenceCatalog.IsoFromActor(command.targetId) == null || command.targetId == command.actorId || !IntelligenceCatalog.IsDomain(command.domain))
                    return Reject(command.commandId, budget, "INVALID_FOREIGN_TARGET");
                dossier = IntelligenceCatalog.FindDossier(_state, command.actorId, command.targetId, command.domain);
                if (dossier == null) return Reject(command.commandId, budget, "DOSSIER_NOT_FOUND");
            }

            _state.publicChannelUses.Add(new PublicChannelUse { actorId = command.actorId, month = _state.month });
            _state.revision++;
            ActionResult result = NewResult(command.commandId, budget);
            result.accepted = true;
            result.reasonCodes.Add("PUBLIC_CHANNEL_CONTINUED");
            if (dossier != null)
            {
                dossier.coverage = IntelligenceCatalog.Clamp(dossier.coverage + 2, 0, 100);
                if (dossier.confidence < 40) dossier.confidence = Math.Min(40, dossier.confidence + 1);
                dossier.uncertainty = 100 - dossier.confidence;
                dossier.lastUpdatedMonth = _state.month;
                dossier.status = DossierStatuses.Current;
                dossier.revision++;
                AddProvenance(dossier, null, IntelligenceActions.ContinuePublicChannel, 50);
                result.reasonCodes.Add("PUBLIC_ESTIMATE_SMALL_IMPROVEMENT");
                AddEvent(result, "DossierUpdated", command.actorId, DossierKey(dossier), result.reasonCodes);
            }
            result.revision = _state.revision;
            return Accept(result);
        }

        private ActionResult DiscloseIncident(IntelligenceCommand command, IntelligenceBudget budget)
        {
            Incident incident = IntelligenceCatalog.FindIncident(_state, command.incidentId);
            if (incident == null || incident.ownerId != command.actorId) return Reject(command.commandId, budget, "INCIDENT_NOT_FOUND");
            if (incident.disclosure == DisclosureStates.Public) return Reject(command.commandId, budget, "INCIDENT_ALREADY_DISCLOSED");
            if (!command.explicitDecision) return Reject(command.commandId, budget, "EXPLICIT_DECISION_REQUIRED");
            if (incident.suspectedActorId == null || IntelligenceCatalog.IsoFromActor(incident.suspectedActorId) == null)
                return Reject(command.commandId, budget, "INVALID_SUSPECTED_ACTOR");
            if (incident.evidenceState != EvidenceStates.Corroborated && incident.evidenceState != EvidenceStates.Reviewed)
                return Reject(command.commandId, budget, "DISCLOSURE_THRESHOLD_NOT_MET");
            if (incident.attributionConfidence < 70) return Reject(command.commandId, budget, "DISCLOSURE_THRESHOLD_NOT_MET");
            if (budget.availableAP < 1) return Reject(command.commandId, budget, "INSUFFICIENT_AP");

            budget.availableAP--;
            _state.revision++;
            incident.disclosure = DisclosureStates.Public;
            incident.disclosedActorId = incident.suspectedActorId;
            MonthlyEffectAccumulator accumulator = GetMonthlyAccumulator(command.actorId);
            int relationsDelta = CappedDelta(-4, accumulator.relations, -4, 2);
            int influenceDelta = CappedDelta(-2, accumulator.influence, -2, 1);
            int tensionDelta = CappedDelta(2, accumulator.globalTension, 0, 2);
            accumulator.relations += relationsDelta;
            accumulator.influence += influenceDelta;
            accumulator.globalTension += tensionDelta;

            ActionResult result = NewResult(command.commandId, budget);
            result.accepted = true;
            result.reasonCodes.Add("EVIDENCE_THRESHOLD_MET");
            CoreEffectRequest request = NewCoreEffect(command.commandId, "PUBLIC_INCIDENT_DISCLOSURE_GAME");
            if (relationsDelta != 0)
                request.deltas.Add(new CoreIntegerDelta { scope = "RELATIONS", targetId = command.actorId, otherActorId = incident.suspectedActorId, metric = "Relations", delta = relationsDelta, month = _state.month });
            if (influenceDelta != 0)
                request.deltas.Add(new CoreIntegerDelta { scope = "COUNTRY", targetId = command.actorId, metric = "Influence", delta = influenceDelta, month = _state.month });
            if (tensionDelta != 0)
                request.deltas.Add(new CoreIntegerDelta { scope = "RUN", metric = "GlobalTension", delta = tensionDelta, month = _state.month });
            result.coreEffects.Add(request);
            AddEvent(result, "IncidentDisclosed", command.actorId, incident.incidentId, result.reasonCodes);
            AddEvent(result, "CoreEffectsRequested", command.actorId, request.requestId, request.reasonCodes);
            result.revision = _state.revision;
            return Accept(result);
        }

        private ActionResult CorrectAttribution(IntelligenceCommand command, IntelligenceBudget budget)
        {
            Incident incident = IntelligenceCatalog.FindIncident(_state, command.incidentId);
            if (incident == null || incident.ownerId != command.actorId) return Reject(command.commandId, budget, "INCIDENT_NOT_FOUND");
            if (!incident.correctionAvailable || incident.disclosure != DisclosureStates.Public)
                return Reject(command.commandId, budget, "ATTRIBUTION_CORRECTION_NOT_AVAILABLE");
            if (incident.correctionApplied) return Reject(command.commandId, budget, "ATTRIBUTION_CORRECTION_ALREADY_APPLIED");

            _state.revision++;
            incident.correctionApplied = true;
            incident.correctionAvailable = false;
            incident.suspectedActorId = null;
            incident.attributionConfidence = 0;
            incident.evidenceState = EvidenceStates.Reviewed;
            MonthlyEffectAccumulator accumulator = GetMonthlyAccumulator(command.actorId);
            int relationsDelta = CappedDelta(2, accumulator.relations, -4, 2);
            accumulator.relations += relationsDelta;

            ActionResult result = NewResult(command.commandId, budget);
            result.accepted = true;
            result.reasonCodes.Add("ATTRIBUTION_CORRECTED_PRIOR_DISCLOSURE_RETAINED");
            CoreEffectRequest request = NewCoreEffect(command.commandId, "PUBLIC_ATTRIBUTION_CORRECTION_MAX_PLUS_TWO");
            if (relationsDelta != 0 && IntelligenceCatalog.IsoFromActor(incident.disclosedActorId) != null)
                request.deltas.Add(new CoreIntegerDelta { scope = "RELATIONS", targetId = command.actorId, otherActorId = incident.disclosedActorId, metric = "Relations", delta = relationsDelta, month = _state.month });
            result.coreEffects.Add(request);
            AddEvent(result, "AttributionCorrected", command.actorId, incident.incidentId, result.reasonCodes);
            AddEvent(result, "CoreEffectsRequested", command.actorId, request.requestId, request.reasonCodes);
            result.revision = _state.revision;
            return Accept(result);
        }

        private ActionResult RequestPublicAudit(IntelligenceCommand command, IntelligenceBudget budget)
        {
            if (_state.month < 22 || _state.month > 24) return Reject(command.commandId, budget, "PUBLIC_AUDIT_WRONG_MONTH");
            if (_state.publicAuditUsed) return Reject(command.commandId, budget, "PUBLIC_AUDIT_ALREADY_USED");
            bool debt = _state.aiSafetyDebt || _state.criticalAiDebt || command.aiSafetyDebt || command.criticalAiDebt;
            if (!debt) return Reject(command.commandId, budget, "AI_SAFETY_DEBT_REQUIRED");

            _state.publicAuditUsed = true;
            _state.aiSafetyDebt = false;
            _state.criticalAiDebt = false;
            _state.publicAuditResult = new PublicAuditResult
            {
                month = _state.month,
                costAP = 0,
                costTreasury = 0,
                randomOutcome = false,
                aiSafetyVerified = true,
                aiSafetyDebt = false,
                criticalAiDebt = false,
                lunarRewardsGranted = false
            };
            _state.revision++;
            ActionResult result = NewResult(command.commandId, budget);
            result.accepted = true;
            result.publicAudit = _state.publicAuditResult;
            result.reasonCodes.Add("PUBLIC_AUDIT_NO_RNG_NO_LUNAR_REWARD");
            CoreEffectRequest request = NewCoreEffect(command.commandId, "ACT_EIGHT_FREE_PUBLIC_RECOVERY");
            request.flags.Add(new CoreFlagChange { flag = "ai_safety_debt", value = false });
            request.flags.Add(new CoreFlagChange { flag = "critical_ai_debt", value = false });
            request.flags.Add(new CoreFlagChange { flag = "ai_safety_verified", value = true });
            result.coreEffects.Add(request);
            AddEvent(result, "PublicAuditCompleted", command.actorId, "ai_safety_verified", result.reasonCodes);
            AddEvent(result, "CoreEffectsRequested", command.actorId, request.requestId, request.reasonCodes);
            result.revision = _state.revision;
            return Accept(result);
        }

        private void ResolveOperation(IntelOperation operation, ActionResult result, IntelligenceBudget budget)
        {
            OperationDefinition definition = IntelligenceCatalog.Definition(operation.type);
            if (definition == null)
            {
                operation.state = OperationStates.NoResult;
                operation.result = new OperationResult { operationId = operation.operationId, outcome = OperationStates.NoResult };
                operation.result.reasonCodes.Add("UNKNOWN_ACTION_SAFE_NO_RESULT");
                result.resolvedOperations.Add(CopyOperationResult(operation.result));
                return;
            }

            if (operation.type == IntelligenceActions.LiaisonRequest && PartnerRefuses(operation.actorId, operation.targetId))
            {
                operation.state = OperationStates.NoResult;
                operation.result = new OperationResult { operationId = operation.operationId, outcome = OperationStates.NoResult, quality = 0 };
                operation.result.reasonCodes.Add("PARTNER_REFUSED_NO_RNG");
                operation.result.reasonCodes.Add("TREASURY_RESERVATION_REFUNDED");
                budget.treasury = IntelligenceCatalog.Clamp(budget.treasury + operation.treasuryReserved, 0, 100);
                result.reasonCodes.Add("PARTNER_REFUSAL_DOES_NOT_BLOCK_MONTH");
                result.resolvedOperations.Add(CopyOperationResult(operation.result));
                AddEvent(result, "IntelOperationResolved", operation.actorId, operation.operationId, operation.result.reasonCodes);
                return;
            }

            int quality = ComputeQuality(operation, definition);
            string outcome = quality >= 65 ? OperationStates.Success : quality >= 45 ? OperationStates.Partial : OperationStates.NoResult;
            bool exposed = false;
            if (definition.canCompromise)
            {
                CountrySecurityState actor = Country(operation.actorId);
                CountrySecurityState target = Country(operation.targetId);
                int exposureChance = IntelligenceCatalog.Clamp(12 + Round(_state.globalTension / 10.0) +
                    Round(target.counterintelligence / 20.0) - Round(actor.counterintelligence / 25.0), 0, 50);
                exposed = KeyedPercent(operation.operationId, "EXPOSURE") < exposureChance;
                int compromiseChance = IntelligenceCatalog.Clamp(4 + (exposed ? 8 : 0) + Round(target.counterintelligence / 25.0) -
                    Round(actor.protectiveSecurity / 25.0), 0, 30);
                if (KeyedPercent(operation.operationId, "COMPROMISE") < compromiseChance) outcome = OperationStates.Compromised;
            }

            var operationResult = new OperationResult
            {
                operationId = operation.operationId,
                outcome = outcome,
                quality = quality,
                exposed = exposed
            };
            if (exposed) operationResult.reasonCodes.Add("HOST_NOTIFIED_NO_PUBLIC_ATTRIBUTION");
            if (operation.type == IntelligenceActions.AuthorizedCollection) operationResult.reasonCodes.Add("LEGAL_REVIEW_CLEAR");
            operation.result = operationResult;
            operation.state = outcome;

            if (operation.type == IntelligenceActions.OsintReview || operation.type == IntelligenceActions.LiaisonRequest ||
                operation.type == IntelligenceActions.AuthorizedCollection || operation.type == IntelligenceActions.VerifySource)
                ResolveDossierOperation(operation, definition, result);
            else if (operation.type == IntelligenceActions.SecurityAudit)
                ResolveSecurityAudit(operation, outcome);
            else if (operation.type == IntelligenceActions.ProtectProgram)
                ResolveProtection(operation, outcome);
            else if (operation.type == IntelligenceActions.ContainCompromise)
                ResolveContainment(operation, result);
            else if (operation.type == IntelligenceActions.AssessVisit || operation.type == IntelligenceActions.Reassess)
                ResolveVisitAssessment(operation, outcome, result);
            else if (operation.type == IntelligenceActions.CoordinateProtection)
                ResolveCoordination(operation, outcome, result);

            result.resolvedOperations.Add(CopyOperationResult(operationResult));
            AddEvent(result, "IntelOperationResolved", operation.actorId, operation.operationId, operationResult.reasonCodes);
        }

        private void ResolveDossierOperation(IntelOperation operation, OperationDefinition definition, ActionResult result)
        {
            Dossier dossier = IntelligenceCatalog.FindDossier(_state, operation.actorId, operation.targetId, operation.domain);
            if (dossier == null)
            {
                operation.result.reasonCodes.Add("DOSSIER_NOT_FOUND");
                return;
            }
            int trueValue = IntelligenceCatalog.Truth(_truth, IntelligenceCatalog.IsoFromActor(operation.targetId), operation.domain);
            string outcome = operation.result.outcome;
            int oldWidth = dossier.estimateHigh - dossier.estimateLow;
            int oldCenter = (dossier.estimateLow + dossier.estimateHigh) / 2;

            if (outcome == OperationStates.Compromised)
            {
                SetWidth(dossier, oldCenter, Math.Max(4, Round(oldWidth * 1.25)));
                dossier.confidence -= 15;
                dossier.status = DossierStatuses.Contested;
                operation.result.reasonCodes.Add("COMPROMISED_NO_DOSSIER_IMPROVEMENT");
                Incident incident = CreateIncident(operation);
                operation.result.incidentId = incident.incidentId;
                AddEvent(result, "IncidentCreated", operation.actorId, incident.incidentId, operation.result.reasonCodes);
            }
            else if (operation.type == IntelligenceActions.VerifySource && (outcome == OperationStates.NoResult || KeyedPercent(operation.operationId, "ESTIMATE_ERROR") < 20))
            {
                SetWidth(dossier, oldCenter, Math.Max(4, Round(oldWidth * 1.20)));
                dossier.confidence -= 12;
                dossier.status = DossierStatuses.Contested;
                operation.result.reasonCodes.Add("UNRELIABLE_SOURCE_HONEST_NEGATIVE_RESULT");
            }
            else if (outcome == OperationStates.Success || outcome == OperationStates.Partial)
            {
                double factor = outcome == OperationStates.Success ? definition.successFactor : definition.partialFactor;
                int width = Math.Max(4, Round(oldWidth * factor));
                int error = (int)(KeyedValue(operation.operationId, "ESTIMATE_ERROR") % (ulong)(width + 1)) - width / 2;
                int center = oldCenter + error;
                SetWidth(dossier, center, width);
                double gainFactor = outcome == OperationStates.Success ? 1.0 : 0.55;
                dossier.coverage += (int)Math.Floor(definition.coverageSuccess * gainFactor);
                dossier.confidence += (int)Math.Floor(definition.confidenceSuccess * gainFactor);
                dossier.status = DossierStatuses.Current;
            }
            else
            {
                SetWidth(dossier, oldCenter, Math.Max(4, Round(oldWidth * 1.10)));
                dossier.confidence -= 5;
                dossier.status = DossierStatuses.Stale;
                operation.result.reasonCodes.Add("NO_RESULT_UNCERTAINTY_RETAINED");
            }

            int reliability = outcome == OperationStates.Success ? 80 : outcome == OperationStates.Partial ? 60 : 30;
            AddProvenance(dossier, operation.operationId, operation.type, reliability);
            IntelligenceCatalog.NormalizeDossier(dossier, trueValue, _state.month);
            dossier.lastUpdatedMonth = _state.month;
            dossier.revision++;
            operation.result.dossierRevision = dossier.revision;
            AddEvent(result, "DossierUpdated", operation.actorId, DossierKey(dossier), operation.result.reasonCodes);

            if (operation.type == IntelligenceActions.VerifySource && !string.IsNullOrEmpty(operation.incidentId))
                ReviewIncidentAttribution(operation, result, outcome);
        }

        private void ReviewIncidentAttribution(IntelOperation operation, ActionResult result, string outcome)
        {
            Incident incident = IntelligenceCatalog.FindIncident(_state, operation.incidentId);
            if (incident == null) return;
            if (outcome == OperationStates.Success || outcome == OperationStates.Partial)
            {
                int gain = outcome == OperationStates.Success ? 35 : 20;
                incident.attributionConfidence = IntelligenceCatalog.Clamp(incident.attributionConfidence + gain, 0, 100);
                if (incident.evidenceState == EvidenceStates.Unverified) incident.evidenceState = EvidenceStates.Indicated;
                else if (incident.evidenceState == EvidenceStates.Indicated) incident.evidenceState = EvidenceStates.Corroborated;
                if (incident.evidenceState == EvidenceStates.Corroborated && incident.attributionConfidence >= 70 &&
                    IntelligenceCatalog.IsoFromActor(operation.targetId) != null)
                    incident.suspectedActorId = operation.targetId;
                operation.result.reasonCodes.Add("FICTIONAL_ATTRIBUTION_REVIEWED");
            }
            else
            {
                incident.attributionConfidence = Math.Max(0, incident.attributionConfidence - 20);
                if (incident.disclosure != DisclosureStates.Public) incident.suspectedActorId = null;
                else incident.correctionAvailable = true;
                operation.result.reasonCodes.Add("ATTRIBUTION_NOT_CONFIRMED");
            }
        }

        private void ResolveSecurityAudit(IntelOperation operation, string outcome)
        {
            CountrySecurityState country = Country(operation.actorId);
            if (outcome == OperationStates.Success)
            {
                country.securityPosture = IntelligenceCatalog.Clamp(country.securityPosture + 10, 0, 100);
                country.compromisePressure = IntelligenceCatalog.Clamp(country.compromisePressure - 12, 0, 100);
            }
            else if (outcome == OperationStates.Partial)
            {
                country.securityPosture = IntelligenceCatalog.Clamp(country.securityPosture + 5, 0, 100);
                country.compromisePressure = IntelligenceCatalog.Clamp(country.compromisePressure - 6, 0, 100);
            }
            else operation.result.reasonCodes.Add("AUDIT_NO_CHANGE_PUBLIC_CHANNEL_REMAINS");
        }

        private void ResolveProtection(IntelOperation operation, string outcome)
        {
            CountrySecurityState country = Country(operation.actorId);
            int posture = outcome == OperationStates.Success ? 14 : outcome == OperationStates.Partial ? 7 : 0;
            country.securityPosture = IntelligenceCatalog.Clamp(country.securityPosture + posture, 0, 100);
            if (outcome != OperationStates.Success && outcome != OperationStates.Partial) return;
            ProgramProtectionState protection = null;
            for (int i = 0; i < country.programProtection.Count; i++)
                if (country.programProtection[i].domain == operation.domain) protection = country.programProtection[i];
            if (protection == null)
            {
                protection = new ProgramProtectionState { domain = operation.domain };
                country.programProtection.Add(protection);
            }
            protection.expiresMonth = Math.Min(IntelligenceIds.CampaignMonths + 1, _state.month + 3);
            protection.protectionBonus = outcome == OperationStates.Success ? 14 : 7;
            operation.result.reasonCodes.Add("PROGRAM_CONTINUITY_ONLY_NO_CORE_REWARD");
        }

        private void ResolveContainment(IntelOperation operation, ActionResult result)
        {
            Incident incident = IntelligenceCatalog.FindIncident(_state, operation.incidentId);
            if (incident == null || incident.contained)
            {
                operation.result.reasonCodes.Add("INCIDENT_ALREADY_CONTAINED");
                return;
            }
            incident.contained = true;
            incident.containmentAvailable = false;
            incident.containedMonth = _state.month;
            operation.result.reasonCodes.Add("CONTAINMENT_PUBLIC_FALLBACK");
            operation.result.reasonCodes.Add("NO_ATTRIBUTION_ASSIGNED");
            AddEvent(result, "IncidentContained", operation.actorId, incident.incidentId, operation.result.reasonCodes);
        }

        private void ResolveVisitAssessment(IntelOperation operation, string outcome, ActionResult result)
        {
            VisitPlanSnapshot plan;
            if (!_visits.TryGetValue(operation.visitId, out plan))
            {
                operation.state = OperationStates.NoResult;
                operation.result.outcome = OperationStates.NoResult;
                operation.result.reasonCodes.Add("VISIT_NOT_FOUND_PUBLIC_CHANNEL_REMAINS");
                return;
            }
            VisitSecurityAssessment assessment = IntelligenceCatalog.FindVisit(_state, operation.visitId);
            if (assessment == null)
            {
                assessment = new VisitSecurityAssessment
                {
                    visitId = operation.visitId,
                    leaderEntity = "leader:" + IntelligenceCatalog.IsoFromActor(operation.actorId),
                    legalAdvisory = new LegalAdvisory { requestId = operation.visitId }
                };
                _state.visitAssessments.Add(assessment);
            }
            if (operation.type == IntelligenceActions.Reassess)
            {
                if (assessment.reassessUsed)
                {
                    operation.state = OperationStates.NoResult;
                    operation.result.outcome = OperationStates.NoResult;
                    operation.result.reasonCodes.Add("REASSESS_ALREADY_USED");
                    return;
                }
                assessment.reassessUsed = true;
            }
            assessment.summitId = operation.summitId;
            assessment.legalReviewStatus = operation.legalReviewStatus;
            assessment.bindingLegalEffect = "NONE";
            WriteRiskInterval(assessment, operation.actorId, outcome);
            assessment.legalAdvisory.requestId = operation.visitId;
            assessment.legalAdvisory.estimateLow = assessment.securityRiskLow;
            assessment.legalAdvisory.estimateHigh = assessment.securityRiskHigh;
            assessment.legalAdvisory.bindingLegalEffect = "NONE";
            assessment.legalAdvisory.sourceProvenance.Clear();
            assessment.legalAdvisory.sourceProvenance.Add("PUBLIC_VISIT_CONTEXT_GAME");
            assessment.legalAdvisory.postponementRecommendation = assessment.agendaEffect == "OFFER_POSTPONE_VISIT_LEGAL_RESPONSES_REMAIN_SEPARATE" ? "POSTPONE_VISIT" : "NONE";
            operation.result.reasonCodes.Add("SECURITY_IS_NOT_LEGAL_EXPOSURE");
            AddEvent(result, "VisitSecurityAssessed", operation.actorId, operation.visitId, operation.result.reasonCodes);
        }

        private void ResolveCoordination(IntelOperation operation, string outcome, ActionResult result)
        {
            VisitSecurityAssessment assessment = IntelligenceCatalog.FindVisit(_state, operation.visitId);
            if (assessment == null)
            {
                operation.state = OperationStates.NoResult;
                operation.result.outcome = OperationStates.NoResult;
                operation.result.reasonCodes.Add("VISIT_ASSESSMENT_REQUIRED");
                return;
            }
            int bonus = outcome == OperationStates.Success ? 15 : outcome == OperationStates.Partial ? 8 : 0;
            assessment.coordinationBonus = Math.Max(assessment.coordinationBonus, bonus);
            WriteRiskInterval(assessment, operation.actorId, outcome);
            assessment.legalAdvisory.estimateLow = assessment.securityRiskLow;
            assessment.legalAdvisory.estimateHigh = assessment.securityRiskHigh;
            assessment.legalAdvisory.bindingLegalEffect = "NONE";
            operation.result.reasonCodes.Add("AGENDA_CONTINUITY_ONLY_NO_LEGAL_MODIFIER");
            AddEvent(result, "VisitProtectionCoordinated", operation.actorId, operation.visitId, operation.result.reasonCodes);
        }

        private void WriteRiskInterval(VisitSecurityAssessment assessment, string actorId, string outcome)
        {
            CountrySecurityState actor = Country(actorId);
            int baseRisk = BaseRisk(assessment.summitId);
            int center = IntelligenceCatalog.Clamp(baseRisk + Round(_state.globalTension / 5.0) - Round(actor.protectiveSecurity / 5.0) -
                assessment.coordinationBonus, 5, 80);
            int halfWidth = outcome == OperationStates.Success ? 4 : outcome == OperationStates.Partial ? 8 : 14;
            assessment.securityRiskLow = IntelligenceCatalog.Clamp(center - halfWidth, 0, 100);
            assessment.securityRiskHigh = IntelligenceCatalog.Clamp(center + halfWidth, 0, 100);
            assessment.confidence = outcome == OperationStates.Success ? 75 : outcome == OperationStates.Partial ? 55 : 30;
            assessment.assessmentMonth = _state.month;
            assessment.agendaEffect = center < 40 ? "NORMAL" : center < 65 ?
                "LOSE_ONE_OPTIONAL_BILATERAL_SLOT_PUBLIC_TRACK_REMAINS" : "OFFER_POSTPONE_VISIT_LEGAL_RESPONSES_REMAIN_SEPARATE";
        }

        private void TryActivate(IntelOperation operation, ActionResult result)
        {
            if (operation.state != OperationStates.Queued) return;
            bool bypass = operation.type == IntelligenceActions.ContainCompromise;
            if (!bypass && CountActive(operation.actorId) >= IntelligenceIds.MaxActiveOperations) return;
            OperationDefinition definition = IntelligenceCatalog.Definition(operation.type);
            if (definition == null || _state.month + definition.duration - 1 > IntelligenceIds.CampaignMonths) return;
            operation.state = OperationStates.Active;
            operation.activationMonth = _state.month;
            operation.readyMonth = _state.month + definition.duration - 1;
            AddEvent(result, "IntelOperationActivated", operation.actorId, operation.operationId, null);
        }

        private void FinalizeCampaign(ActionResult result, IntelligenceBudget budget)
        {
            for (int i = 0; i < _state.operations.Count; i++)
            {
                IntelOperation operation = _state.operations[i];
                if (operation.IsTerminal()) continue;
                operation.state = OperationStates.Cancelled;
                operation.cancellationReason = "CAMPAIGN_FINALIZED";
                budget.treasury = IntelligenceCatalog.Clamp(budget.treasury + operation.treasuryReserved, 0, 100);
                if (operation.activationMonth == 0)
                    budget.availableAP = IntelligenceCatalog.Clamp(budget.availableAP + operation.costAP, 0, IntelligenceIds.MonthlyActionPoints);
                AddEvent(result, "IntelOperationCancelled", operation.actorId, operation.operationId, new List<string> { "CAMPAIGN_FINALIZED" });
            }
            _state.isCompleted = true;
            result.reasonCodes.Add("CAMPAIGN_FINALIZED_WITHOUT_OPERATION_LOCK");
        }

        private void ExpireProtections()
        {
            for (int i = 0; i < _state.countries.Count; i++)
            {
                CountrySecurityState country = _state.countries[i];
                for (int j = country.programProtection.Count - 1; j >= 0; j--)
                    if (country.programProtection[j].expiresMonth <= _state.month) country.programProtection.RemoveAt(j);
            }
        }

        private void ApplyRecurringIncidentPressure()
        {
            for (int i = 0; i < _state.incidents.Count; i++)
            {
                Incident incident = _state.incidents[i];
                if (incident.contained || incident.createdMonth >= _state.month) continue;
                CountrySecurityState owner = Country(incident.ownerId);
                owner.compromisePressure = IntelligenceCatalog.Clamp(owner.compromisePressure + 3, 0, 100);
                IntelOperation source = IntelligenceCatalog.FindOperation(_state, incident.operationId);
                if (source == null) continue;
                Dossier dossier = IntelligenceCatalog.FindDossier(_state, incident.ownerId, source.targetId, incident.domain);
                if (dossier == null) continue;
                dossier.confidence = IntelligenceCatalog.Clamp(dossier.confidence - 2, 5, 95);
                dossier.uncertainty = 100 - dossier.confidence;
                dossier.status = DossierStatuses.Contested;
                dossier.revision++;
            }
        }

        private void ReconcileDossiers()
        {
            for (int i = 0; i < _state.dossiers.Count; i++)
            {
                Dossier dossier = _state.dossiers[i];
                int low = dossier.estimateLow;
                int high = dossier.estimateHigh;
                string status = dossier.status;
                int truth = IntelligenceCatalog.Truth(_truth, IntelligenceCatalog.IsoFromActor(dossier.targetId), dossier.domain);
                IntelligenceCatalog.NormalizeDossier(dossier, truth, _state.month);
                if (low != dossier.estimateLow || high != dossier.estimateHigh || status != dossier.status) dossier.revision++;
            }
        }

        private Incident CreateIncident(IntelOperation operation)
        {
            var incident = new Incident
            {
                incidentId = NextIncidentId(),
                operationId = operation.operationId,
                ownerId = operation.actorId,
                domain = operation.domain,
                suspectedActorId = null,
                attributionConfidence = 0,
                evidenceState = EvidenceStates.Unverified,
                disclosure = operation.result.exposed ? DisclosureStates.HostNotified : DisclosureStates.Private,
                containmentAvailable = true,
                contained = false,
                createdMonth = _state.month
            };
            _state.incidents.Add(incident);
            return incident;
        }

        private int ComputeQuality(IntelOperation operation, OperationDefinition definition)
        {
            CountrySecurityState actor = Country(operation.actorId);
            double capability = WeightedCapability(actor, definition.category);
            int noise = (int)(KeyedValue(operation.operationId, "QUALITY") % 21UL) - 10;
            double value = 18 + 0.50 * capability + 0.12 * (100 - 50) + definition.supportBonus + noise;
            return IntelligenceCatalog.Clamp(Round(value), 0, 100);
        }

        private static double WeightedCapability(CountrySecurityState actor, string category)
        {
            if (category == "collection")
                return actor.foreignCollection * 0.35 + actor.analysis * 0.25 + actor.internationalLiaison * 0.15 +
                    actor.interagencyCoordination * 0.15 + actor.legalOversight * 0.10;
            if (category == "counterintelligence")
                return actor.counterintelligence * 0.45 + actor.analysis * 0.20 + actor.interagencyCoordination * 0.15 +
                    actor.protectiveSecurity * 0.10 + actor.legalOversight * 0.10;
            if (category == "protection")
                return actor.protectiveSecurity * 0.45 + actor.counterintelligence * 0.20 + actor.interagencyCoordination * 0.20 +
                    actor.analysis * 0.10 + actor.legalOversight * 0.05;
            return actor.protectiveSecurity * 0.40 + actor.interagencyCoordination * 0.25 + actor.analysis * 0.15 +
                actor.internationalLiaison * 0.10 + actor.legalOversight * 0.10;
        }

        private ulong KeyedValue(string operationId, string channel)
        {
            string input = _runSeed.ToString(CultureInfo.InvariantCulture) + "|intelligence-security/v1|" + operationId + "|" + channel;
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
                ulong value = 0;
                for (int i = 0; i < 8; i++) value = (value << 8) | hash[i];
                return value;
            }
        }

        private int KeyedPercent(string operationId, string channel)
        {
            return (int)(KeyedValue(operationId, channel) % 100UL);
        }

        private RiskPreview BuildRiskPreview(string actorId)
        {
            CountrySecurityState actor = Country(actorId);
            int baseExposure = 12 + Round(_state.globalTension / 10.0) - Round(actor.counterintelligence / 25.0);
            int exposureLow = IntelligenceCatalog.Clamp(baseExposure, 0, 50);
            int exposureHigh = IntelligenceCatalog.Clamp(baseExposure + 5, 0, 50);
            int baseCompromise = 4 - Round(actor.protectiveSecurity / 25.0);
            return new RiskPreview
            {
                exposureLow = exposureLow,
                exposureHigh = exposureHigh,
                compromiseLow = IntelligenceCatalog.Clamp(baseCompromise, 0, 30),
                compromiseHigh = IntelligenceCatalog.Clamp(baseCompromise + 12, 0, 30)
            };
        }

        private bool PartnerRefuses(string actorId, string targetId)
        {
            int relation;
            if (!_relations.TryGetValue(RelationKey(actorId, targetId), out relation)) relation = 0;
            return relation < -20 || _disputes.Contains(CanonicalPair(actorId + "|" + targetId));
        }

        private string CanonicalPair(string pair)
        {
            if (string.IsNullOrEmpty(pair)) return null;
            string[] parts = pair.Split('|');
            if (parts.Length != 2) return null;
            string left = IntelligenceCatalog.IsoFromActor(parts[0]) ?? (IntelligenceCatalog.IsCountry(parts[0]) ? parts[0] : null);
            string right = IntelligenceCatalog.IsoFromActor(parts[1]) ?? (IntelligenceCatalog.IsCountry(parts[1]) ? parts[1] : null);
            if (left == null || right == null || left == right) return null;
            return string.CompareOrdinal(left, right) <= 0 ? left + "|" + right : right + "|" + left;
        }

        private static string RelationKey(string actorId, string targetId)
        {
            return actorId + ">" + targetId;
        }

        private void SetTruth(string iso3, string domain, int value)
        {
            for (int i = 0; i < _truth.Count; i++)
            {
                if (_truth[i].iso3 != iso3 || _truth[i].domain != domain) continue;
                _truth[i].value = value;
                return;
            }
            _truth.Add(new CountryDomainTruth { iso3 = iso3, domain = domain, value = value });
        }

        private CountrySecurityState Country(string actorId)
        {
            return IntelligenceCatalog.FindCountry(_state, IntelligenceCatalog.IsoFromActor(actorId));
        }

        private int CountActive(string actorId)
        {
            int count = 0;
            for (int i = 0; i < _state.operations.Count; i++)
                if (_state.operations[i].actorId == actorId && _state.operations[i].state == OperationStates.Active &&
                    _state.operations[i].type != IntelligenceActions.ContainCompromise) count++;
            return count;
        }

        private int CountQueuedOrActive(string actorId)
        {
            int count = 0;
            for (int i = 0; i < _state.operations.Count; i++)
                if (_state.operations[i].actorId == actorId &&
                    (_state.operations[i].state == OperationStates.Queued || _state.operations[i].state == OperationStates.Active)) count++;
            return count;
        }

        private bool HasActiveOwnIncident(string actorId)
        {
            for (int i = 0; i < _state.incidents.Count; i++)
                if (_state.incidents[i].ownerId == actorId && !_state.incidents[i].contained && _state.incidents[i].containmentAvailable) return true;
            return false;
        }

        private bool HasDisclosableIncident(string actorId)
        {
            for (int i = 0; i < _state.incidents.Count; i++)
            {
                Incident incident = _state.incidents[i];
                if (incident.ownerId == actorId && incident.disclosure != DisclosureStates.Public && incident.attributionConfidence >= 70 &&
                    (incident.evidenceState == EvidenceStates.Corroborated || incident.evidenceState == EvidenceStates.Reviewed) &&
                    IntelligenceCatalog.IsoFromActor(incident.suspectedActorId) != null) return true;
            }
            return false;
        }

        private bool HasCorrectableIncident(string actorId)
        {
            for (int i = 0; i < _state.incidents.Count; i++)
                if (_state.incidents[i].ownerId == actorId && _state.incidents[i].correctionAvailable &&
                    !_state.incidents[i].correctionApplied && _state.incidents[i].disclosure == DisclosureStates.Public) return true;
            return false;
        }

        private bool HasReassessableVisit(string actorId)
        {
            string leader = "leader:" + IntelligenceCatalog.IsoFromActor(actorId);
            for (int i = 0; i < _state.visitAssessments.Count; i++)
                if (_state.visitAssessments[i].leaderEntity == leader && !_state.visitAssessments[i].reassessUsed) return true;
            return false;
        }

        private bool HasPublicChannelUse(string actorId)
        {
            for (int i = 0; i < _state.publicChannelUses.Count; i++)
                if (_state.publicChannelUses[i].actorId == actorId && _state.publicChannelUses[i].month == _state.month) return true;
            return false;
        }

        private MonthlyEffectAccumulator GetMonthlyAccumulator(string actorId)
        {
            for (int i = 0; i < _state.monthlyEffects.Count; i++)
                if (_state.monthlyEffects[i].actorId == actorId && _state.monthlyEffects[i].month == _state.month) return _state.monthlyEffects[i];
            var created = new MonthlyEffectAccumulator { actorId = actorId, month = _state.month };
            _state.monthlyEffects.Add(created);
            return created;
        }

        private static int CappedDelta(int requested, int applied, int minimum, int maximum)
        {
            return Math.Max(minimum - applied, Math.Min(maximum - applied, requested));
        }

        private static int BaseRisk(string summitId)
        {
            switch (summitId)
            {
                case "UN": return 35;
                case "G7": return 30;
                case "G20": return 32;
                case "BRICS": return 30;
                case "LUNAR_PUBLIC_REVIEW": return 20;
                default: return 35;
            }
        }

        private static void SetWidth(Dossier dossier, int center, int width)
        {
            width = Math.Max(4, Math.Min(100, width));
            int low = center - width / 2;
            int high = low + width;
            if (low < 0) { high -= low; low = 0; }
            if (high > 100) { low -= high - 100; high = 100; }
            dossier.estimateLow = IntelligenceCatalog.Clamp(low, 0, 100);
            dossier.estimateHigh = IntelligenceCatalog.Clamp(high, dossier.estimateLow, 100);
        }

        private void AddProvenance(Dossier dossier, string operationId, string kind, int reliability)
        {
            dossier.sources.Add(new IntelProvenance
            {
                sourceId = operationId ?? "PUBLIC_CHANNEL_MONTH_" + _state.month.ToString(CultureInfo.InvariantCulture),
                operationId = operationId,
                kind = kind,
                month = _state.month,
                reliability = reliability,
                classification = "OPEN_ESTIMATE"
            });
        }

        private static string DossierKey(Dossier dossier)
        {
            return dossier.observerId + "/" + dossier.targetId + "/" + dossier.domain;
        }

        private string NextOperationId()
        {
            string id;
            do
            {
                id = "intel-op-" + _state.nextOperationSerial.ToString("D6", CultureInfo.InvariantCulture);
                _state.nextOperationSerial++;
            } while (IntelligenceCatalog.FindOperation(_state, id) != null);
            return id;
        }

        private string NextIncidentId()
        {
            string id;
            do
            {
                id = "intel-incident-" + _state.nextIncidentSerial.ToString("D6", CultureInfo.InvariantCulture);
                _state.nextIncidentSerial++;
            } while (IntelligenceCatalog.FindIncident(_state, id) != null);
            return id;
        }

        private CoreEffectRequest NewCoreEffect(string commandId, string reason)
        {
            var request = new CoreEffectRequest
            {
                requestId = "intel-corefx-" + _state.nextCoreEffectSerial.ToString("D6", CultureInfo.InvariantCulture),
                commandId = commandId,
                revision = _state.revision,
                month = _state.month
            };
            _state.nextCoreEffectSerial++;
            request.reasonCodes.Add(reason);
            return request;
        }

        private string ValidateEnvelope(string commandId, string gameId, int month, string actorId, int expectedRevision)
        {
            if (!IsSafeEntityId(commandId)) return "COMMAND_ID_REQUIRED";
            if (gameId != _state.gameId) return "GAME_ID_MISMATCH";
            if (month != _state.month) return "MONTH_MISMATCH";
            if (IntelligenceCatalog.IsoFromActor(actorId) == null) return "INVALID_ACTOR";
            if (expectedRevision != _state.revision) return "REVISION_MISMATCH";
            return null;
        }

        private static bool IsValidBudget(IntelligenceBudget budget)
        {
            return budget != null && budget.availableAP >= 0 && budget.availableAP <= IntelligenceIds.MonthlyActionPoints &&
                budget.treasury >= 0 && budget.treasury <= 100;
        }

        private static bool IsSafeEntityId(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 128) return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (!(c >= 'A' && c <= 'Z') && !(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9') &&
                    c != '-' && c != '_' && c != ':' && c != '.') return false;
            }
            return true;
        }

        private static bool Contains(string[] values, string sought)
        {
            if (values == null || sought == null) return false;
            for (int i = 0; i < values.Length; i++) if (values[i] == sought) return true;
            return false;
        }

        private ActionResult NewResult(string commandId, IntelligenceBudget budget)
        {
            var result = new ActionResult
            {
                processedCommandId = commandId,
                revision = _state == null ? 0 : _state.revision,
                availableAP = budget == null ? 0 : budget.availableAP,
                treasury = budget == null ? 0 : budget.treasury
            };
            if (_state != null) AddSafeFallbacks(result.availableFallbacks, IntelligenceCatalog.Actor(_state.playerIso3));
            return result;
        }

        private ActionResult Reject(string commandId, IntelligenceBudget budget, string reason)
        {
            ActionResult result = NewResult(commandId, budget);
            result.accepted = false;
            result.reasonCodes.Add(reason);
            return Accept(result);
        }

        private ActionResult Accept(ActionResult result)
        {
            result.EnsureLists();
            if (_state != null && IsSafeEntityId(result.processedCommandId) && IntelligenceCatalog.FindProcessed(_state, result.processedCommandId) == null)
                _state.processedCommands.Add(new ProcessedIntelligenceCommand { commandId = result.processedCommandId, result = CopyActionResult(result) });
            return result;
        }

        private static ActionResult UnstoredFailure(string commandId, string reason, IntelligenceBudget budget)
        {
            var result = new ActionResult { processedCommandId = commandId, availableAP = budget == null ? 0 : budget.availableAP, treasury = budget == null ? 0 : budget.treasury };
            result.reasonCodes.Add(reason);
            result.availableFallbacks.Add(IntelligenceActions.ContinuePublicChannel);
            result.availableFallbacks.Add(IntelligenceActions.AdvanceMonth);
            return result;
        }

        private void AddSafeFallbacks(List<string> fallbacks, string actorId)
        {
            AddUnique(fallbacks, IntelligenceActions.ContinuePublicChannel);
            if (_state == null || !_state.isCompleted) AddUnique(fallbacks, IntelligenceActions.AdvanceMonth);
            AddUnique(fallbacks, IntelligenceActions.PostponeVisit);
            AddUnique(fallbacks, IntelligenceActions.ReturnHome);
            AddUnique(fallbacks, IntelligenceActions.DeferLegalRequest);
            if (_state != null && HasActiveOwnIncident(actorId)) AddUnique(fallbacks, IntelligenceActions.ContainCompromise);
            if (_state != null && !_state.publicAuditUsed && _state.month >= 22 && (_state.aiSafetyDebt || _state.criticalAiDebt))
                AddUnique(fallbacks, IntelligenceActions.RequestPublicAudit);
        }

        private AvailableIntelligenceAction BuildImmediateAvailability(string actionId, int costAP, int costTreasury, IntelligenceBudget budget, bool condition, string conditionReason)
        {
            var action = new AvailableIntelligenceAction { actionId = actionId, costAP = costAP, costTreasury = costTreasury, available = true };
            if (_state.isCompleted) action.reasonCodes.Add("CAMPAIGN_FINALIZED");
            if (!IsValidBudget(budget)) action.reasonCodes.Add("INVALID_BUDGET");
            else
            {
                if (budget.availableAP < costAP) action.reasonCodes.Add("INSUFFICIENT_AP");
                if (budget.treasury < costTreasury) action.reasonCodes.Add("INSUFFICIENT_TREASURY");
            }
            if (!condition) action.reasonCodes.Add(conditionReason);
            action.available = action.reasonCodes.Count == 0;
            if (!action.available) AddSafeFallbacks(action.availableFallbacks, IntelligenceCatalog.Actor(_state.playerIso3));
            return action;
        }

        private static AvailableIntelligenceAction ExternalSafeAction(string actionId)
        {
            var action = new AvailableIntelligenceAction
            {
                actionId = actionId,
                costAP = 0,
                costTreasury = 0,
                available = true,
                externalPoliticsAction = true
            };
            action.reasonCodes.Add("DELEGATED_TO_INTERNATIONAL_NO_LEGAL_MUTATION_HERE");
            return action;
        }

        private static void AddUnique(List<string> values, string value)
        {
            if (!values.Contains(value)) values.Add(value);
        }

        private void AddEvent(ActionResult result, string type, string actorId, string entityId, List<string> reasons)
        {
            var record = new IntelligenceEventRecord
            {
                eventId = "intel-event-" + _state.nextEventSerial.ToString("D6", CultureInfo.InvariantCulture),
                eventType = type,
                month = _state.month,
                revision = _state.revision,
                actorId = actorId,
                entityId = entityId
            };
            _state.nextEventSerial++;
            if (reasons != null) record.reasonCodes.AddRange(reasons);
            _state.eventLog.Add(record);
            result.events.Add(CopyEvent(record));
        }

        private static int Round(double value)
        {
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }

        private static CountrySecurityState CopyCountry(CountrySecurityState source)
        {
            if (source == null) return null;
            var copy = new CountrySecurityState
            {
                iso3 = source.iso3,
                valueStatus = source.valueStatus,
                foreignCollection = source.foreignCollection,
                analysis = source.analysis,
                counterintelligence = source.counterintelligence,
                protectiveSecurity = source.protectiveSecurity,
                interagencyCoordination = source.interagencyCoordination,
                legalOversight = source.legalOversight,
                internationalLiaison = source.internationalLiaison,
                securityPosture = source.securityPosture,
                compromisePressure = source.compromisePressure
            };
            for (int i = 0; i < source.programProtection.Count; i++)
                if (source.programProtection[i] != null) copy.programProtection.Add(new ProgramProtectionState
                {
                    domain = source.programProtection[i].domain,
                    expiresMonth = source.programProtection[i].expiresMonth,
                    protectionBonus = source.programProtection[i].protectionBonus
                });
            return copy;
        }

        private static Dossier CopyDossier(Dossier source)
        {
            if (source == null) return null;
            var copy = new Dossier
            {
                observerId = source.observerId,
                targetId = source.targetId,
                domain = source.domain,
                estimateLow = source.estimateLow,
                estimateHigh = source.estimateHigh,
                confidence = source.confidence,
                coverage = source.coverage,
                uncertainty = source.uncertainty,
                lastUpdatedMonth = source.lastUpdatedMonth,
                status = source.status,
                revision = source.revision
            };
            for (int i = 0; i < source.sources.Count; i++)
                if (source.sources[i] != null) copy.sources.Add(new IntelProvenance
                {
                    sourceId = source.sources[i].sourceId,
                    kind = source.sources[i].kind,
                    classification = source.sources[i].classification,
                    month = source.sources[i].month,
                    operationId = source.sources[i].operationId,
                    reliability = source.sources[i].reliability
                });
            return copy;
        }

        private static OperationResult CopyOperationResult(OperationResult source)
        {
            if (source == null) return null;
            var copy = new OperationResult
            {
                operationId = source.operationId,
                outcome = source.outcome,
                quality = source.quality,
                exposed = source.exposed,
                dossierRevision = source.dossierRevision,
                incidentId = source.incidentId,
                coreEffectRequestId = source.coreEffectRequestId
            };
            copy.reasonCodes.AddRange(source.reasonCodes);
            return copy;
        }

        private static IntelOperation CopyOperation(IntelOperation source)
        {
            if (source == null) return null;
            return new IntelOperation
            {
                operationId = source.operationId,
                commandId = source.commandId,
                actorId = source.actorId,
                targetId = source.targetId,
                domain = source.domain,
                type = source.type,
                state = source.state,
                queuedMonth = source.queuedMonth,
                activationMonth = source.activationMonth,
                readyMonth = source.readyMonth,
                costAP = source.costAP,
                treasuryReserved = source.treasuryReserved,
                visitId = source.visitId,
                incidentId = source.incidentId,
                summitId = source.summitId,
                legalReviewStatus = source.legalReviewStatus,
                cancellationReason = source.cancellationReason,
                result = CopyOperationResult(source.result)
            };
        }

        private static Incident CopyIncident(Incident source)
        {
            if (source == null) return null;
            return new Incident
            {
                incidentId = source.incidentId,
                operationId = source.operationId,
                ownerId = source.ownerId,
                domain = source.domain,
                suspectedActorId = source.suspectedActorId,
                disclosedActorId = source.disclosedActorId,
                attributionConfidence = source.attributionConfidence,
                evidenceState = source.evidenceState,
                disclosure = source.disclosure,
                containmentAvailable = source.containmentAvailable,
                contained = source.contained,
                correctionAvailable = source.correctionAvailable,
                correctionApplied = source.correctionApplied,
                createdMonth = source.createdMonth,
                containedMonth = source.containedMonth,
                classification = source.classification
            };
        }

        private static VisitSecurityAssessment CopyVisit(VisitSecurityAssessment source)
        {
            if (source == null) return null;
            var copy = new VisitSecurityAssessment
            {
                visitId = source.visitId,
                leaderEntity = source.leaderEntity,
                summitId = source.summitId,
                securityRiskLow = source.securityRiskLow,
                securityRiskHigh = source.securityRiskHigh,
                confidence = source.confidence,
                coordinationBonus = source.coordinationBonus,
                assessmentMonth = source.assessmentMonth,
                legalReviewStatus = source.legalReviewStatus,
                agendaEffect = source.agendaEffect,
                reassessUsed = source.reassessUsed,
                bindingLegalEffect = source.bindingLegalEffect
            };
            if (source.legalAdvisory != null)
            {
                copy.legalAdvisory = new LegalAdvisory
                {
                    requestId = source.legalAdvisory.requestId,
                    estimateLow = source.legalAdvisory.estimateLow,
                    estimateHigh = source.legalAdvisory.estimateHigh,
                    attributionConfidence = source.legalAdvisory.attributionConfidence,
                    evidenceState = source.legalAdvisory.evidenceState,
                    postponementRecommendation = source.legalAdvisory.postponementRecommendation,
                    bindingLegalEffect = source.legalAdvisory.bindingLegalEffect
                };
                copy.legalAdvisory.sourceProvenance.AddRange(source.legalAdvisory.sourceProvenance);
            }
            return copy;
        }

        private static CoreEffectRequest CopyCoreEffect(CoreEffectRequest source)
        {
            var copy = new CoreEffectRequest
            {
                requestId = source.requestId,
                commandId = source.commandId,
                revision = source.revision,
                month = source.month
            };
            copy.reasonCodes.AddRange(source.reasonCodes);
            for (int i = 0; i < source.deltas.Count; i++)
                if (source.deltas[i] != null) copy.deltas.Add(new CoreIntegerDelta
                {
                    scope = source.deltas[i].scope,
                    targetId = source.deltas[i].targetId,
                    metric = source.deltas[i].metric,
                    otherActorId = source.deltas[i].otherActorId,
                    delta = source.deltas[i].delta,
                    month = source.deltas[i].month
                });
            for (int i = 0; i < source.flags.Count; i++)
                if (source.flags[i] != null) copy.flags.Add(new CoreFlagChange { flag = source.flags[i].flag, value = source.flags[i].value });
            return copy;
        }

        private static IntelligenceEventRecord CopyEvent(IntelligenceEventRecord source)
        {
            var copy = new IntelligenceEventRecord
            {
                eventId = source.eventId,
                eventType = source.eventType,
                month = source.month,
                revision = source.revision,
                actorId = source.actorId,
                entityId = source.entityId
            };
            copy.reasonCodes.AddRange(source.reasonCodes);
            return copy;
        }

        private static ActionResult CopyActionResult(ActionResult source)
        {
            if (source == null) return null;
            var copy = new ActionResult
            {
                accepted = source.accepted,
                revision = source.revision,
                processedCommandId = source.processedCommandId,
                operationId = source.operationId,
                operation = CopyOperation(source.operation),
                publicAudit = source.publicAudit,
                availableAP = source.availableAP,
                treasury = source.treasury
            };
            copy.reasonCodes.AddRange(source.reasonCodes);
            copy.availableFallbacks.AddRange(source.availableFallbacks);
            for (int i = 0; i < source.resolvedOperations.Count; i++) copy.resolvedOperations.Add(CopyOperationResult(source.resolvedOperations[i]));
            for (int i = 0; i < source.coreEffects.Count; i++) copy.coreEffects.Add(CopyCoreEffect(source.coreEffects[i]));
            for (int i = 0; i < source.events.Count; i++) copy.events.Add(CopyEvent(source.events[i]));
            return copy;
        }
    }
}
