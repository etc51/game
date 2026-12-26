using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SovereignVector.Core;
using SovereignVector.Intelligence;
using SovereignVector.International;
using ActionResult = SovereignVector.Intelligence.ActionResult;

namespace SovereignVector.Integration
{
    /// <summary>
    /// Checked integration boundary between Intelligence, the authoritative Core state and shared save budget.
    /// It never advances Core or International and never mutates Core flags directly.
    /// </summary>
    public sealed class IntelligenceCampaignAdapter
    {
        public const string ModuleId = "intelligence";
        public const string PublicAuditUnavailable = "PUBLIC_AUDIT_REQUIRES_CHECKED_CORE_FLAG_API";

        private CampaignEngine _core;
        private IntelligenceEngine _engine;
        private InternationalEngine _international;

        public IntelligenceCampaignAdapter()
            : this(null, null)
        {
        }

        public IntelligenceCampaignAdapter(CampaignEngine core)
            : this(core, null)
        {
        }

        public IntelligenceCampaignAdapter(CampaignEngine core, InternationalEngine international)
        {
            _core = core;
            _engine = new IntelligenceEngine();
            _international = international;
        }

        public IntelligenceState State { get { return _engine.State; } }
        public IntelligenceEngine Engine { get { return _engine; } }
        public string LastError { get; private set; }

        public IntelligenceState StartNew(string playerIso3, int seed)
        {
            return StartNew(playerIso3, seed, null);
        }

        public IntelligenceState StartNew(string playerIso3, int seed, InternationalEngine international)
        {
            LastError = string.Empty;
            if (_core == null) _core = new CampaignEngine();
            _core.StartNew(playerIso3, seed);
            _engine.StartNew(playerIso3, seed);
            _international = international;
            _engine.SynchronizeResolver(BuildResolverSnapshot(_core, _international));
            return _engine.State;
        }

        public List<AvailableIntelligenceAction> GetAvailableActions(CampaignExtensionSaveData shared)
        {
            return GetAvailableActions(shared, _international);
        }

        public List<AvailableIntelligenceAction> GetAvailableActions(
            CampaignExtensionSaveData shared,
            InternationalEngine international)
        {
            LastError = string.Empty;
            var empty = new List<AvailableIntelligenceAction>();
            if (shared == null || State == null || !CoreMatches(State.playerIso3, State.gameId))
                return empty;
            if (international != null) _international = international;

            _engine.SynchronizeResolver(BuildResolverSnapshot(_core, _international));
            IntelligenceBudget budget = CreateBudget(shared);
            List<AvailableIntelligenceAction> source = _engine.GetAvailableActions(budget);
            var filtered = new List<AvailableIntelligenceAction>();
            for (int i = 0; i < source.Count; i++)
            {
                AvailableIntelligenceAction action = source[i];
                if (action == null || action.actionId == IntelligenceActions.AdvanceMonth ||
                    action.actionId == IntelligenceActions.RequestPublicAudit || action.externalPoliticsAction)
                    continue;
                filtered.Add(action);
            }
            return filtered;
        }

        /// <summary>
        /// Convenience overload only for the genuinely targetless public channel. All other actions require
        /// an IntelligenceActionSelection so target parameters are not smuggled through availability DTO fields.
        /// </summary>
        public ActionResult Execute(
            AvailableIntelligenceAction action,
            CampaignExtensionSaveData shared,
            InternationalEngine international)
        {
            if (action == null) return Failure(null, "ACTION_NULL", shared);
            if (action.actionId != IntelligenceActions.ContinuePublicChannel)
                return Failure(null, "ACTION_SELECTION_REQUIRED", shared);
            return Execute(new IntelligenceActionSelection { action = action }, shared, international);
        }

        public ActionResult Execute(
            IntelligenceActionSelection selection,
            CampaignExtensionSaveData shared,
            InternationalEngine international)
        {
            LastError = string.Empty;
            if (selection == null || selection.action == null) return Failure(null, "ACTION_SELECTION_REQUIRED", shared);
            string contextError;
            if (!TryValidateExecutionContext(shared, international, out contextError))
                return Failure(selection.commandId, contextError, shared);

            string actionId = selection.action.actionId;
            if (actionId == IntelligenceActions.AdvanceMonth)
                return Failure(selection.commandId, "USE_ADVANCE_MONTH", shared);
            if (selection.action.externalPoliticsAction || IsExternalAction(actionId))
                return Failure(selection.commandId, "DELEGATED_TO_INTERNATIONAL", shared);
            if (actionId == IntelligenceActions.RequestPublicAudit)
                return Failure(selection.commandId, PublicAuditUnavailable, shared);

            if (international != null) _international = international;
            PrepareSelection(selection);
            if (!IsCommandId(selection.commandId)) return Failure(selection.commandId, "INVALID_COMMAND_ID", shared);
            EnsureShared(shared);

            bool replay = FindProcessed(selection.commandId) != null;
            int treasuryBefore = _core.State.GetPlayer().Treasury;
            IntelligenceBudget budget = CreateBudget(shared);
            _engine.SynchronizeResolver(BuildResolverSnapshot(_core, _international));
            ActionResult result = _engine.ExecuteAction(CreateCommand(selection), budget);
            SanitizeFallbacks(result);

            if (!replay)
            {
                SynchronizeActionPoints(shared, budget.availableAP);
                if (result.accepted)
                    ApplyTreasuryChange(selection.commandId, treasuryBefore, budget.treasury, shared, result);
            }
            ApplyCoreEffects(result, shared);
            return result;
        }

        public ActionResult AdvanceMonth(
            CampaignExtensionSaveData shared,
            InternationalEngine international)
        {
            if (State == null) return Failure(null, "ENGINE_NOT_STARTED", shared);
            string commandId = CreateStableCommandId(
                IntelligenceActions.AdvanceMonth,
                State.month,
                State.revision,
                State.gameId,
                Actor(State.playerIso3));
            return AdvanceMonth(commandId, shared, international);
        }

        /// <summary>
        /// Explicit-ID overload is the crash/retry-safe route. Reusing commandId replays the stored month result
        /// instead of advancing another month and resumes only unapplied Core delta markers.
        /// </summary>
        public ActionResult AdvanceMonth(
            string commandId,
            CampaignExtensionSaveData shared,
            InternationalEngine international)
        {
            LastError = string.Empty;
            string contextError;
            if (!TryValidateExecutionContext(shared, international, out contextError))
                return Failure(commandId, contextError, shared);
            if (!IsCommandId(commandId)) return Failure(commandId, "INVALID_COMMAND_ID", shared);
            if (international != null) _international = international;
            EnsureShared(shared);

            bool replay = FindProcessed(commandId) != null;
            int treasuryBefore = _core.State.GetPlayer().Treasury;
            IntelligenceBudget budget = CreateBudget(shared);
            var command = new MonthAdvanceCommand
            {
                commandId = commandId,
                gameId = State.gameId,
                month = State.month,
                actorId = Actor(State.playerIso3),
                expectedRevision = State.revision
            };
            ActionResult result = _engine.AdvanceMonth(command, budget, BuildResolverSnapshot(_core, _international));
            SanitizeFallbacks(result);

            if (!replay)
            {
                SynchronizeActionPoints(shared, budget.availableAP);
                if (result.accepted)
                    ApplyTreasuryChange(commandId, treasuryBefore, budget.treasury, shared, result);
            }
            ApplyCoreEffects(result, shared);
            return result;
        }

        /// <summary>
        /// Loads only Intelligence state and read-only resolver inputs. Core must already contain the matching
        /// authoritative campaign (normally supplied through the constructor). No month or Core effect is applied.
        /// </summary>
        public bool Load(
            IntelligenceState state,
            int seed,
            InternationalEngine international,
            out string reason)
        {
            LastError = string.Empty;
            if (state == null)
            {
                reason = "STATE_NULL";
                LastError = reason;
                return false;
            }
            if (_core == null || _core.State == null)
            {
                reason = "CORE_NOT_INITIALIZED";
                LastError = reason;
                return false;
            }
            if (_core.State.PlayerIso3 != state.playerIso3 || _core.State.Seed != seed)
            {
                reason = "CORE_CAMPAIGN_MISMATCH";
                LastError = reason;
                return false;
            }
            string internationalError;
            if (!TryValidateInternational(international, state.playerIso3, out internationalError))
            {
                reason = internationalError;
                LastError = reason;
                return false;
            }

            ResolverSnapshot resolver = BuildResolverSnapshot(_core, international);
            if (!_engine.Load(state, seed, resolver, out reason))
            {
                LastError = reason;
                return false;
            }
            _international = international;
            reason = string.Empty;
            return true;
        }

        /// <summary>
        /// Deterministically rebuilds a missing/corrupt module to targetMonth. Only scratch Core and local budgets
        /// are used. CoreEffectRequest objects are deliberately ignored and no main shared save is available here.
        /// International is read-only: neither its month nor its AP are advanced or written.
        /// </summary>
        public IntelligenceState Recover(
            string playerIso3,
            int seed,
            int targetMonth,
            InternationalEngine international)
        {
            LastError = string.Empty;
            if (targetMonth < 1 || targetMonth > IntelligenceIds.CampaignMonths)
            {
                LastError = "INVALID_TARGET_MONTH";
                return null;
            }
            string internationalError;
            if (!TryValidateInternational(international, playerIso3, out internationalError))
            {
                LastError = internationalError;
                return null;
            }

            var scratchCore = new CampaignEngine();
            var recovered = new IntelligenceEngine();
            try
            {
                scratchCore.StartNew(playerIso3, seed);
                recovered.StartNew(playerIso3, seed);
            }
            catch (ArgumentException)
            {
                LastError = "UNKNOWN_PLAYER_ISO3";
                return null;
            }

            int localAp = IntelligenceIds.MonthlyActionPoints;
            while (recovered.State.month < targetMonth)
            {
                int localTreasury = scratchCore.State.GetPlayer().Treasury;
                var budget = new IntelligenceBudget { availableAP = localAp, treasury = localTreasury };
                string commandId = CreateStableCommandId(
                    recovered.State,
                    IntelligenceActions.AdvanceMonth,
                    recovered.State.month,
                    recovered.State.revision,
                    "RECOVERY");
                var command = new MonthAdvanceCommand
                {
                    commandId = commandId,
                    gameId = recovered.State.gameId,
                    month = recovered.State.month,
                    actorId = Actor(playerIso3),
                    expectedRevision = recovered.State.revision
                };
                ActionResult result = recovered.AdvanceMonth(
                    command,
                    budget,
                    BuildResolverSnapshot(scratchCore, international));
                if (!result.accepted)
                {
                    LastError = "RECOVERY_MONTH_REJECTED:" + JoinReasons(result.reasonCodes);
                    return null;
                }

                // This is only scratch-budget reconciliation. No returned CoreEffectRequest is applied.
                if (budget.treasury != localTreasury)
                {
                    string coreReason;
                    if (!scratchCore.ApplyModuleDelta(
                        ModuleId,
                        commandId + ":treasury",
                        "country.treasury",
                        budget.treasury - localTreasury,
                        out coreReason))
                    {
                        LastError = "RECOVERY_TREASURY_REJECTED:" + coreReason;
                        return null;
                    }
                }
                localAp = budget.availableAP;
            }

            _core = scratchCore;
            _engine = recovered;
            _international = international;
            return recovered.State;
        }

        // Trusted simulation-only projection. It is internal, never part of planner/query output.
        internal ResolverSnapshot BuildResolverSnapshot(InternationalEngine international)
        {
            return BuildResolverSnapshot(_core, international);
        }

        private static ResolverSnapshot BuildResolverSnapshot(
            CampaignEngine core,
            InternationalEngine international)
        {
            var resolver = new ResolverSnapshot();
            if (core == null || core.State == null) return resolver;
            CampaignState campaign = core.State;
            resolver.globalTension = campaign.GlobalTension;
            resolver.aiSafetyDebt = campaign.HasFlag("ai_safety_debt");
            resolver.criticalAiDebt = campaign.HasFlag("critical_ai_debt");

            for (int i = 0; i < campaign.Countries.Count; i++)
            {
                Core.CountryState country = campaign.Countries[i];
                if (country == null || Array.IndexOf(IntelligenceIds.Countries, country.Iso3) < 0) continue;
                AddDomainTruth(resolver, country.Iso3, "ECONOMY", country.Treasury);
                AddDomainTruth(resolver, country.Iso3, "MILITARY", country.Defense);
                AddDomainTruth(resolver, country.Iso3, "AI", country.Research);
                AddDomainTruth(resolver, country.Iso3, "SPACE", country.LunarProgram);
                AddDomainTruth(resolver, country.Iso3, "DIPLOMACY", country.Influence);

                if (country.Relations != null)
                {
                    for (int j = 0; j < country.Relations.Count; j++)
                    {
                        RelationState relation = country.Relations[j];
                        if (relation == null || Array.IndexOf(IntelligenceIds.Countries, relation.OtherIso3) < 0 ||
                            relation.OtherIso3 == country.Iso3) continue;
                        resolver.relations.Add(new RelationTruth
                        {
                            actorId = Actor(country.Iso3),
                            targetId = Actor(relation.OtherIso3),
                            value = relation.Value
                        });
                    }
                }
                if (country.TradeRestrictions != null)
                {
                    for (int j = 0; j < country.TradeRestrictions.Count; j++)
                    {
                        string other = country.TradeRestrictions[j];
                        if (Array.IndexOf(IntelligenceIds.Countries, other) >= 0 && other != country.Iso3)
                            AddUnique(resolver.publicDisputePairs, CanonicalPair(country.Iso3, other));
                    }
                }
            }

            InternationalState state = international == null ? null : international.State;
            if (state == null || state.visits == null) return resolver;
            for (int i = 0; i < state.visits.Count; i++)
            {
                VisitPlanState visit = state.visits[i];
                if (visit == null || string.IsNullOrEmpty(visit.visitId)) continue;
                resolver.visits.Add(new VisitPlanSnapshot
                {
                    visitId = visit.visitId,
                    leaderEntity = visit.travelerId,
                    homeState = visit.homeState,
                    hostState = visit.hostState,
                    summitId = ResolveSummitId(visit, state),
                    status = visit.status,
                    scheduledMonth = visit.scheduledMonth,
                    legalReviewStatus = ReadLegalReviewStatus(visit)
                });
            }
            return resolver;
        }

        private bool TryValidateExecutionContext(
            CampaignExtensionSaveData shared,
            InternationalEngine international,
            out string reason)
        {
            reason = string.Empty;
            if (State == null)
            {
                reason = "ENGINE_NOT_STARTED";
                return false;
            }
            if (shared == null)
            {
                reason = "SHARED_SAVE_NULL";
                return false;
            }
            if (!CoreMatches(State.playerIso3, State.gameId))
            {
                reason = "CORE_CAMPAIGN_MISMATCH";
                return false;
            }
            if (!string.IsNullOrEmpty(shared.PlayerIso3) && shared.PlayerIso3 != State.playerIso3)
            {
                reason = "SHARED_PLAYER_MISMATCH";
                return false;
            }
            if (shared.SharedActionPointsRemaining < 0 || shared.SharedActionPointsRemaining > IntelligenceIds.MonthlyActionPoints)
            {
                reason = "INVALID_SHARED_AP";
                return false;
            }
            return TryValidateInternational(international ?? _international, State.playerIso3, out reason);
        }

        private static bool TryValidateInternational(
            InternationalEngine international,
            string playerIso3,
            out string reason)
        {
            reason = string.Empty;
            if (international == null || international.State == null ||
                string.IsNullOrEmpty(international.State.gameId))
            {
                reason = "INTERNATIONAL_NOT_INITIALIZED";
                return false;
            }
            if (international.State.selectedCountry != playerIso3)
            {
                reason = "INTERNATIONAL_PLAYER_MISMATCH";
                return false;
            }
            return true;
        }

        private bool CoreMatches(string playerIso3, string gameId)
        {
            if (_core == null || _core.State == null || _core.State.GetPlayer() == null ||
                _core.State.PlayerIso3 != playerIso3) return false;
            string expectedGameId = "EARTH2026_GAME:" + _core.State.Seed.ToString(CultureInfo.InvariantCulture);
            return string.IsNullOrEmpty(gameId) || gameId == expectedGameId;
        }

        private IntelligenceBudget CreateBudget(CampaignExtensionSaveData shared)
        {
            return new IntelligenceBudget
            {
                availableAP = shared.SharedActionPointsRemaining,
                treasury = _core.State.GetPlayer().Treasury
            };
        }

        private void SynchronizeActionPoints(CampaignExtensionSaveData shared, int availableAP)
        {
            shared.SharedActionPointsRemaining = availableAP;
            if (_international != null && _international.State != null)
                _international.State.actionPointsRemaining = availableAP;
        }

        private void ApplyTreasuryChange(
            string commandId,
            int before,
            int after,
            CampaignExtensionSaveData shared,
            ActionResult result)
        {
            int delta = after - before;
            if (delta == 0) return;
            string deltaId = commandId + ":treasury";
            if (shared.AppliedModuleActionIds.Contains(deltaId)) return;
            string reason;
            if (!_core.ApplyModuleDelta(ModuleId, deltaId, "country.treasury", delta, out reason))
            {
                AddUnique(result.reasonCodes, "TREASURY_SYNC_FAILED");
                LastError = "TREASURY_SYNC_FAILED:" + reason;
                return;
            }
            shared.AppliedModuleActionIds.Add(deltaId);
        }

        private void ApplyCoreEffects(ActionResult result, CampaignExtensionSaveData shared)
        {
            if (result == null || !result.accepted) return;
            result.EnsureLists();
            for (int i = 0; i < result.coreEffects.Count; i++)
            {
                CoreEffectRequest request = result.coreEffects[i];
                if (!ApplyCoreEffectRequest(request, result, shared))
                {
                    AddUnique(result.reasonCodes, "CORE_EFFECT_APPLICATION_FAILED");
                    return;
                }
            }
        }

        private bool ApplyCoreEffectRequest(
            CoreEffectRequest request,
            ActionResult result,
            CampaignExtensionSaveData shared)
        {
            if (request == null) return CoreEffectFailure("CORE_EFFECT_REQUEST_NULL");
            request.EnsureLists();
            if (!IsRequestId(request.requestId)) return CoreEffectFailure("INVALID_CORE_REQUEST_ID");
            if (shared.AppliedModuleActionIds.Contains(request.requestId)) return true;
            if (request.commandId != result.processedCommandId || request.revision != result.revision)
                return CoreEffectFailure("CORE_EFFECT_CONTEXT_MISMATCH");
            if (request.flags.Count > 0) return CoreEffectFailure(PublicAuditUnavailable);

            // Validate the complete request before the first mutation. A checked-Core rejection can still leave
            // a partial request; applied delta IDs then make the next replay resume without double application.
            var targets = new List<string>();
            for (int i = 0; i < request.deltas.Count; i++)
            {
                CoreIntegerDelta delta = request.deltas[i];
                string target;
                string error;
                if (!TryMapDelta(delta, request, out target, out error)) return CoreEffectFailure(error);
                string deltaId = DeltaId(request.requestId, i);
                if (deltaId.Length > 96) return CoreEffectFailure("CORE_DELTA_ID_TOO_LONG");
                targets.Add(target);
            }

            for (int i = 0; i < request.deltas.Count; i++)
            {
                string deltaId = DeltaId(request.requestId, i);
                if (shared.AppliedModuleActionIds.Contains(deltaId)) continue;
                CoreIntegerDelta delta = request.deltas[i];
                if (delta.delta != 0)
                {
                    string reason;
                    if (!_core.ApplyModuleDelta(ModuleId, deltaId, targets[i], delta.delta, out reason))
                        return CoreEffectFailure("CORE_DELTA_REJECTED:" + reason);
                }
                shared.AppliedModuleActionIds.Add(deltaId);
            }
            shared.AppliedModuleActionIds.Add(request.requestId);
            return true;
        }

        private bool TryMapDelta(
            CoreIntegerDelta delta,
            CoreEffectRequest request,
            out string target,
            out string error)
        {
            target = null;
            error = null;
            if (delta == null || delta.month != request.month || delta.delta < -20 || delta.delta > 20)
            {
                error = "INVALID_CORE_DELTA";
                return false;
            }
            string ownActor = Actor(State.playerIso3);
            if (delta.scope == "COUNTRY" && delta.targetId == ownActor && delta.metric == "Influence")
            {
                target = "country.influence";
                return true;
            }
            if (delta.scope == "RUN" && string.IsNullOrEmpty(delta.targetId) && delta.metric == "GlobalTension")
            {
                target = "run.global_tension";
                return true;
            }
            if (delta.scope == "RELATIONS" && delta.targetId == ownActor && delta.metric == "Relations")
            {
                string other = IsoFromActor(delta.otherActorId);
                if (other != null && other != State.playerIso3 && _core.State.GetCountry(other) != null)
                {
                    target = "relations." + other;
                    return true;
                }
            }
            error = "CORE_DELTA_NOT_ALLOWED";
            return false;
        }

        private bool CoreEffectFailure(string reason)
        {
            LastError = reason;
            return false;
        }

        private void PrepareSelection(IntelligenceActionSelection selection)
        {
            if (selection.month == 0) selection.month = State.month;
            if (selection.expectedRevision < 0) selection.expectedRevision = State.revision;
            if (!string.IsNullOrEmpty(selection.commandId)) return;
            selection.commandId = CreateStableCommandId(
                selection.action.actionId,
                selection.month,
                selection.expectedRevision,
                State.gameId,
                Actor(State.playerIso3),
                selection.targetId,
                selection.domain,
                selection.operationId,
                selection.incidentId,
                selection.visitId,
                selection.publicPosition,
                selection.explicitDecision ? "1" : "0");
        }

        private IntelligenceCommand CreateCommand(IntelligenceActionSelection selection)
        {
            return new IntelligenceCommand
            {
                commandId = selection.commandId,
                gameId = State.gameId,
                month = selection.month,
                actorId = Actor(State.playerIso3),
                type = selection.action.actionId,
                expectedRevision = selection.expectedRevision,
                targetId = selection.targetId,
                domain = selection.domain,
                operationId = selection.operationId,
                incidentId = selection.incidentId,
                visitId = selection.visitId,
                publicPosition = selection.publicPosition,
                explicitDecision = selection.explicitDecision,
                aiSafetyDebt = _core.State.HasFlag("ai_safety_debt"),
                criticalAiDebt = _core.State.HasFlag("critical_ai_debt")
            };
        }

        private ProcessedIntelligenceCommand FindProcessed(string commandId)
        {
            if (State == null || State.processedCommands == null || string.IsNullOrEmpty(commandId)) return null;
            for (int i = 0; i < State.processedCommands.Count; i++)
            {
                ProcessedIntelligenceCommand processed = State.processedCommands[i];
                if (processed != null && processed.commandId == commandId) return processed;
            }
            return null;
        }

        private string CreateStableCommandId(string type, int month, int revision, params string[] fields)
        {
            return CreateStableCommandId(State, type, month, revision, fields);
        }

        private static string CreateStableCommandId(
            IntelligenceState state,
            string type,
            int month,
            int revision,
            params string[] fields)
        {
            var canonical = new StringBuilder();
            AppendHashField(canonical, state.gameId);
            AppendHashField(canonical, type);
            AppendHashField(canonical, month.ToString(CultureInfo.InvariantCulture));
            AppendHashField(canonical, revision.ToString(CultureInfo.InvariantCulture));
            AppendHashField(canonical, Actor(state.playerIso3));
            if (fields != null)
                for (int i = 0; i < fields.Length; i++) AppendHashField(canonical, fields[i]);
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(canonical.ToString()));
                var id = new StringBuilder("intel-", 70);
                for (int i = 0; i < hash.Length; i++) id.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return id.ToString();
            }
        }

        private static void AppendHashField(StringBuilder target, string value)
        {
            value = value ?? string.Empty;
            target.Append(value.Length.ToString(CultureInfo.InvariantCulture));
            target.Append(':');
            target.Append(value);
            target.Append(';');
        }

        private static string ReadLegalReviewStatus(VisitPlanState visit)
        {
            if (visit.routeLegs == null) return string.Empty;
            RouteLegState fallback = null;
            for (int i = 0; i < visit.routeLegs.Count; i++)
            {
                RouteLegState leg = visit.routeLegs[i];
                if (leg == null) continue;
                if (fallback == null && leg.kind == "ENTRY") fallback = leg;
                if (leg.routeLegId == visit.currentRouteLegId) return leg.legalReviewStatus ?? string.Empty;
            }
            return fallback == null ? string.Empty : fallback.legalReviewStatus ?? string.Empty;
        }

        private static string ResolveSummitId(VisitPlanState visit, InternationalState state)
        {
            if (visit.purposeAgendaIds == null) return string.Empty;
            for (int i = 0; i < visit.purposeAgendaIds.Count; i++)
                if (Array.IndexOf(InternationalIds.Organizations, visit.purposeAgendaIds[i]) >= 0)
                    return visit.purposeAgendaIds[i];
            if (state.invitations == null) return string.Empty;
            for (int i = 0; i < state.invitations.Count; i++)
            {
                SummitInvitationState invitation = state.invitations[i];
                if (invitation == null || invitation.agendaIds == null ||
                    Array.IndexOf(InternationalIds.Organizations, invitation.organizationId) < 0) continue;
                bool participant = visit.hostState == invitation.hostId || visit.homeState == invitation.hostId ||
                    visit.hostState == invitation.inviteeId || visit.homeState == invitation.inviteeId;
                if (!participant || !SharesAny(visit.purposeAgendaIds, invitation.agendaIds)) continue;
                return invitation.organizationId;
            }
            return string.Empty;
        }

        private static bool SharesAny(List<string> left, List<string> right)
        {
            for (int i = 0; i < left.Count; i++)
                if (!string.IsNullOrEmpty(left[i]) && right.Contains(left[i])) return true;
            return false;
        }

        private static void AddDomainTruth(ResolverSnapshot resolver, string iso3, string domain, int value)
        {
            resolver.domainValues.Add(new CountryDomainTruth { iso3 = iso3, domain = domain, value = value });
        }

        private static string CanonicalPair(string left, string right)
        {
            return string.CompareOrdinal(left, right) <= 0 ? left + "|" + right : right + "|" + left;
        }

        private static string Actor(string iso3)
        {
            return "actor:" + iso3;
        }

        private static string IsoFromActor(string actorId)
        {
            if (string.IsNullOrEmpty(actorId) || !actorId.StartsWith("actor:", StringComparison.Ordinal)) return null;
            string iso3 = actorId.Substring(6);
            return Array.IndexOf(IntelligenceIds.Countries, iso3) >= 0 ? iso3 : null;
        }

        private static bool IsExternalAction(string actionId)
        {
            return actionId == IntelligenceActions.PostponeVisit || actionId == IntelligenceActions.ReturnHome ||
                actionId == IntelligenceActions.DeferLegalRequest;
        }

        private static void SanitizeFallbacks(ActionResult result)
        {
            if (result == null) return;
            result.EnsureLists();
            for (int i = result.availableFallbacks.Count - 1; i >= 0; i--)
            {
                string fallback = result.availableFallbacks[i];
                if (fallback == IntelligenceActions.AdvanceMonth || fallback == IntelligenceActions.RequestPublicAudit ||
                    IsExternalAction(fallback)) result.availableFallbacks.RemoveAt(i);
            }
        }

        private static void EnsureShared(CampaignExtensionSaveData shared)
        {
            if (shared.AppliedModuleActionIds == null) shared.AppliedModuleActionIds = new List<string>();
        }

        private ActionResult Failure(string commandId, string reason, CampaignExtensionSaveData shared)
        {
            LastError = reason;
            var result = new ActionResult
            {
                accepted = false,
                processedCommandId = commandId,
                revision = State == null ? 0 : State.revision,
                availableAP = shared == null ? 0 : shared.SharedActionPointsRemaining,
                treasury = _core == null || _core.State == null || _core.State.GetPlayer() == null
                    ? 0 : _core.State.GetPlayer().Treasury
            };
            result.reasonCodes.Add(reason);
            result.availableFallbacks.Add(IntelligenceActions.ContinuePublicChannel);
            return result;
        }

        private static bool IsCommandId(string value)
        {
            return IsSafeId(value, 80);
        }

        private static bool IsRequestId(string value)
        {
            return IsSafeId(value, 64);
        }

        private static bool IsSafeId(string value, int maximumLength)
        {
            if (string.IsNullOrEmpty(value) || value.Length > maximumLength) return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (!(c >= 'A' && c <= 'Z') && !(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9') &&
                    c != '-' && c != '_' && c != ':' && c != '.') return false;
            }
            return true;
        }

        private static string DeltaId(string requestId, int index)
        {
            return requestId + ":delta:" + index.ToString(CultureInfo.InvariantCulture);
        }

        private static string JoinReasons(List<string> reasons)
        {
            if (reasons == null || reasons.Count == 0) return "UNKNOWN";
            return string.Join(",", reasons.ToArray());
        }

        private static void AddUnique(List<string> values, string value)
        {
            if (!values.Contains(value)) values.Add(value);
        }
    }
}
