using System;
using System.Collections.Generic;
using SovereignVector.Core;
using SovereignVector.Integration;
using SovereignVector.Intelligence;
using SovereignVector.International;
using ActionResult = SovereignVector.Intelligence.ActionResult;

namespace SovereignVector.IntegrationTests
{
    // Pure C# contract tests. They use real Core/International/Intelligence sources; only UnityEngine is stubbed.
    public static class IntelligenceCampaignAdapterSelfTests
    {
        private static int _passed;
        private static int _total;

        public static void RunAll()
        {
            _passed = 0;
            _total = 0;
            Run("Available actions, shared budget and command replay", AvailableActionsSharedBudgetAndReplay);
            Run("Selection requirements and public-audit boundary", SelectionAndPublicAuditBoundary);
            Run("Eight-country resolver, relations, disputes and visits", ResolverMapping);
            Run("Disclosure Core effects and delta idempotency", DisclosureEffectsAreIdempotent);
            Run("Partial Core effect recovery", PartialCoreEffectRecovery);
            Run("Explicit month command replay without external month closing", MonthReplayDoesNotCloseExternalModules);
            Run("Load without month or effect application", LoadIsReadOnly);
            Run("Recovery with local budget and untouched main shared state", RecoveryIsLocal);
            Console.WriteLine("IntelligenceCampaignAdapterSelfTests: " + _passed + "/" + _total + " PASS (pure C#, no Unity)");
        }

        private static void AvailableActionsSharedBudgetAndReplay()
        {
            const int seed = 4201;
            CampaignEngine core = new CampaignEngine();
            InternationalEngine international = NewInternational("RUS", seed);
            var adapter = new IntelligenceCampaignAdapter(core, international);
            adapter.StartNew("RUS", seed);
            CampaignExtensionSaveData shared = NewShared("RUS", 3);
            international.State.actionPointsRemaining = 1; // shared.AP is authoritative for Intelligence.

            List<AvailableIntelligenceAction> actions = adapter.GetAvailableActions(shared);
            Assert(actions.Count > 0, "Должны быть внутренние Intelligence-действия.");
            Assert(FindAction(actions, IntelligenceActions.AdvanceMonth) == null, "ADVANCE_MONTH должен быть скрыт.");
            Assert(FindAction(actions, IntelligenceActions.RequestPublicAudit) == null, "Public audit должен быть скрыт.");
            for (int i = 0; i < actions.Count; i++)
                Assert(!actions[i].externalPoliticsAction, "External politics action попал в выдачу адаптера.");

            AvailableIntelligenceAction osint = FindAction(actions, IntelligenceActions.OsintReview);
            Assert(osint != null && osint.available, "OSINT_REVIEW должен быть доступен.");
            int treasury = core.State.GetPlayer().Treasury;
            var selection = new IntelligenceActionSelection
            {
                action = osint,
                targetId = "actor:USA",
                domain = "ECONOMY"
            };
            ActionResult first = adapter.Execute(selection, shared, international);
            Assert(first.accepted, "OSINT отклонён: " + Join(first.reasonCodes));
            Assert(first.processedCommandId == selection.commandId && selection.commandId.Length == 70,
                "Adapter должен создать стабильный SHA-256 commandId.");
            Assert(shared.SharedActionPointsRemaining == 2 && international.State.actionPointsRemaining == 2,
                "AP не синхронизированы из shared в International.");
            Assert(core.State.GetPlayer().Treasury == treasury - 1, "Treasury-стоимость не применена через Core.");
            Assert(shared.AppliedModuleActionIds.Contains(selection.commandId + ":treasury"),
                "Отсутствует idempotency-ID Treasury-дельты.");

            int revision = adapter.State.revision;
            string operationId = first.operationId;
            ActionResult replay = adapter.Execute(selection, shared, international);
            Assert(replay.accepted && replay.operationId == operationId, "Повтор не вернул исходный результат.");
            Assert(adapter.State.revision == revision && adapter.State.operations.Count == 1,
                "Повтор создал новую операцию или revision.");
            Assert(shared.SharedActionPointsRemaining == 2 && core.State.GetPlayer().Treasury == treasury - 1,
                "Повтор повторно списал бюджет.");
        }

        private static void SelectionAndPublicAuditBoundary()
        {
            const int seed = 4202;
            CampaignEngine core = new CampaignEngine();
            InternationalEngine international = NewInternational("RUS", seed);
            var adapter = new IntelligenceCampaignAdapter(core, international);
            adapter.StartNew("RUS", seed);
            CampaignExtensionSaveData shared = NewShared("RUS", 3);
            List<AvailableIntelligenceAction> actions = adapter.GetAvailableActions(shared);
            AvailableIntelligenceAction osint = FindAction(actions, IntelligenceActions.OsintReview);

            int revision = adapter.State.revision;
            ActionResult needsSelection = adapter.Execute(osint, shared, international);
            Assert(!needsSelection.accepted && HasReason(needsSelection, "ACTION_SELECTION_REQUIRED"),
                "Targeted action не должен выполняться без selection.");
            Assert(adapter.State.revision == revision && shared.SharedActionPointsRemaining == 3,
                "Отказ без selection изменил состояние.");

            ActionResult channel = adapter.Execute(
                FindAction(actions, IntelligenceActions.ContinuePublicChannel), shared, international);
            Assert(channel.accepted && shared.SharedActionPointsRemaining == 3,
                "Targetless public channel должен работать через convenience overload.");

            core.State.SetFlag("ai_safety_debt", true);
            var auditSelection = new IntelligenceActionSelection
            {
                action = new AvailableIntelligenceAction { actionId = IntelligenceActions.RequestPublicAudit, available = true }
            };
            ActionResult audit = adapter.Execute(auditSelection, shared, international);
            Assert(!audit.accepted && HasReason(audit, IntelligenceCampaignAdapter.PublicAuditUnavailable),
                "Public audit должен отклоняться без checked Core flag API.");
            Assert(!adapter.State.publicAuditUsed && core.State.HasFlag("ai_safety_debt") &&
                !core.State.HasFlag("ai_safety_verified"), "Audit или Core flags были изменены напрямую.");
            Assert(FindAction(adapter.GetAvailableActions(shared), IntelligenceActions.RequestPublicAudit) == null,
                "Public audit появился в adapter availability.");
        }

        private static void ResolverMapping()
        {
            const int seed = 4203;
            CampaignEngine core = new CampaignEngine();
            InternationalEngine international = NewInternational("RUS", seed);
            var adapter = new IntelligenceCampaignAdapter(core, international);
            adapter.StartNew("RUS", seed);

            core.State.GlobalTension = 64;
            core.State.GetPlayer().Treasury = 77;
            core.State.GetCountry("USA").Defense = 66;
            core.State.GetPlayer().SetRelation("USA", -35);
            core.State.GetCountry("USA").SetRelation("RUS", -35);
            core.State.GetPlayer().SetTradeRestriction("USA", true);
            core.State.SetFlag("ai_safety_debt", true);
            core.State.SetFlag("critical_ai_debt", true);

            var directVisit = new VisitPlanState
            {
                visitId = "visit:test-direct",
                travelerId = "leader:RUS",
                homeState = "RUS",
                hostState = "USA",
                status = "IN_PROGRESS",
                scheduledMonth = 3,
                currentRouteLegId = "route:entry"
            };
            directVisit.purposeAgendaIds.Add("G20");
            directVisit.routeLegs.Add(new RouteLegState
            {
                routeLegId = "route:entry",
                kind = "ENTRY",
                legalReviewStatus = "PENDING"
            });
            international.State.visits.Add(directVisit);

            var invitationVisit = new VisitPlanState
            {
                visitId = "visit:test-invitation",
                travelerId = "leader:RUS",
                homeState = "RUS",
                hostState = "USA",
                status = "AWAITING_RESPONSE",
                scheduledMonth = 4,
                currentRouteLegId = "route:clear"
            };
            invitationVisit.purposeAgendaIds.Add("TWO_CALENDARS_SUMMIT");
            invitationVisit.routeLegs.Add(new RouteLegState
            {
                routeLegId = "route:clear",
                kind = "ENTRY",
                legalReviewStatus = "CLEAR"
            });
            international.State.visits.Add(invitationVisit);
            var invitation = new SummitInvitationState
            {
                invitationId = "invitation:test",
                organizationId = "G7",
                hostId = "USA",
                inviteeId = "RUS",
                summitMonth = 4,
                status = "ACCEPTED"
            };
            invitation.agendaIds.Add("TWO_CALENDARS_SUMMIT");
            international.State.invitations.Add(invitation);

            ResolverSnapshot resolver = adapter.BuildResolverSnapshot(international);
            Assert(resolver.domainValues.Count == 40, "Resolver должен содержать 8 стран × 5 доменов.");
            Assert(Truth(resolver, "RUS", "ECONOMY") == 77 && Truth(resolver, "USA", "MILITARY") == 66,
                "Resolver не использует актуальные Core domain values.");
            Assert(resolver.globalTension == 64 && resolver.aiSafetyDebt && resolver.criticalAiDebt,
                "Resolver не использует public tension и AI debt flags.");
            Assert(Relation(resolver, "actor:RUS", "actor:USA") == -35, "Resolver потерял отношение.");
            Assert(resolver.publicDisputePairs.Contains("RUS|USA"), "Resolver потерял публичный dispute pair.");
            Assert(resolver.visits.Count == 2, "Resolver потерял International visits.");
            Assert(resolver.visits[0].legalReviewStatus == "PENDING" && resolver.visits[0].summitId == "G20",
                "Ошибка read-only legal status или прямой organization mapping.");
            Assert(resolver.visits[1].legalReviewStatus == "CLEAR" && resolver.visits[1].summitId == "G7",
                "Ошибка mapping purposeAgendaIds через invitation.organizationId.");
            Assert(directVisit.routeLegs[0].legalReviewStatus == "PENDING" && international.State.revision == 0,
                "Построение resolver изменило International.");
        }

        private static void DisclosureEffectsAreIdempotent()
        {
            const int seed = 4204;
            CampaignEngine core = new CampaignEngine();
            InternationalEngine international = NewInternational("RUS", seed);
            var adapter = new IntelligenceCampaignAdapter(core, international);
            adapter.StartNew("RUS", seed);
            CampaignExtensionSaveData shared = NewShared("RUS", 3);
            AddDisclosableIncident(adapter.State);
            List<AvailableIntelligenceAction> actions = adapter.GetAvailableActions(shared);
            var selection = new IntelligenceActionSelection
            {
                action = FindAction(actions, IntelligenceActions.DiscloseIncident),
                incidentId = "intel-incident-test",
                explicitDecision = true
            };
            int influence = core.State.GetPlayer().Influence;
            int tension = core.State.GlobalTension;

            ActionResult first = adapter.Execute(selection, shared, international);
            Assert(first.accepted && first.coreEffects.Count == 1 && first.coreEffects[0].deltas.Count == 3,
                "Disclosure не создал ожидаемый CoreEffectRequest.");
            CoreEffectRequest request = first.coreEffects[0];
            Assert(core.State.GetPlayer().GetRelation("USA") == -4, "Relations delta не применена.");
            Assert(core.State.GetPlayer().Influence == influence - 2, "Influence delta не применена.");
            Assert(core.State.GlobalTension == tension + 2, "GlobalTension delta не применена.");
            Assert(shared.AppliedModuleActionIds.Contains(request.requestId), "Request marker не записан.");
            for (int i = 0; i < 3; i++)
                Assert(shared.AppliedModuleActionIds.Contains(request.requestId + ":delta:" + i),
                    "Отдельный delta marker не записан: " + i);

            int revision = adapter.State.revision;
            int relation = core.State.GetPlayer().GetRelation("USA");
            influence = core.State.GetPlayer().Influence;
            tension = core.State.GlobalTension;
            ActionResult replay = adapter.Execute(selection, shared, international);
            Assert(replay.accepted && adapter.State.revision == revision, "Replay disclosure отклонён или повторно исполнен.");
            Assert(core.State.GetPlayer().GetRelation("USA") == relation &&
                core.State.GetPlayer().Influence == influence && core.State.GlobalTension == tension,
                "Replay повторно применил Core deltas.");
            Assert(shared.SharedActionPointsRemaining == 2 && international.State.actionPointsRemaining == 2,
                "Replay изменил общий AP.");
        }

        private static void PartialCoreEffectRecovery()
        {
            const int seed = 4205;
            CampaignEngine core = new CampaignEngine();
            InternationalEngine international = NewInternational("RUS", seed);
            var adapter = new IntelligenceCampaignAdapter(core, international);
            adapter.StartNew("RUS", seed);
            CampaignExtensionSaveData shared = NewShared("RUS", 3);
            AddDisclosableIncident(adapter.State);
            var selection = new IntelligenceActionSelection
            {
                action = FindAction(adapter.GetAvailableActions(shared), IntelligenceActions.DiscloseIncident),
                incidentId = "intel-incident-test",
                explicitDecision = true
            };
            ActionResult first = adapter.Execute(selection, shared, international);
            Assert(first.accepted, "Подготовка partial recovery не выполнена.");
            string requestId = first.coreEffects[0].requestId;
            int influenceAfterAll = core.State.GetPlayer().Influence;
            int relationAfterAll = core.State.GetPlayer().GetRelation("USA");
            int tensionAfterAll = core.State.GlobalTension;

            // Эмуляция сбоя после deltas 0 и 2, но до delta 1 и общего request marker.
            shared.AppliedModuleActionIds.Remove(requestId);
            Assert(shared.AppliedModuleActionIds.Remove(requestId + ":delta:1"), "Не удалось подготовить partial marker.");
            string restoreReason;
            Assert(core.ApplyModuleDelta("intelligence", "test:restore-influence", "country.influence", 2, out restoreReason),
                "Не удалось подготовить Core state: " + restoreReason);

            ActionResult resumed = adapter.Execute(selection, shared, international);
            Assert(resumed.accepted && shared.AppliedModuleActionIds.Contains(requestId) &&
                shared.AppliedModuleActionIds.Contains(requestId + ":delta:1"), "Partial request не восстановлен.");
            Assert(core.State.GetPlayer().Influence == influenceAfterAll &&
                core.State.GetPlayer().GetRelation("USA") == relationAfterAll && core.State.GlobalTension == tensionAfterAll,
                "Resume пропустил нужную дельту или повторно применил уже записанные дельты.");
        }

        private static void MonthReplayDoesNotCloseExternalModules()
        {
            const int seed = 4206;
            CampaignEngine core = new CampaignEngine();
            InternationalEngine international = NewInternational("RUS", seed);
            var adapter = new IntelligenceCampaignAdapter(core, international);
            adapter.StartNew("RUS", seed);
            CampaignExtensionSaveData shared = NewShared("RUS", 3);
            var selection = new IntelligenceActionSelection
            {
                action = FindAction(adapter.GetAvailableActions(shared), IntelligenceActions.OsintReview),
                targetId = "actor:USA",
                domain = "ECONOMY"
            };
            Assert(adapter.Execute(selection, shared, international).accepted, "Не удалось подготовить операцию месяца.");
            int coreMonth = core.State.Month;
            int internationalMonth = international.State.month;
            int internationalRevision = international.State.revision;

            ActionResult advanced = adapter.AdvanceMonth("integration:month:1", shared, international);
            Assert(advanced.accepted && adapter.State.month == 2, "Intelligence month не продвинут.");
            Assert(shared.SharedActionPointsRemaining == 3 && international.State.actionPointsRemaining == 3,
                "Month advance не синхронизировал базовые AP.");
            Assert(core.State.Month == coreMonth && international.State.month == internationalMonth &&
                international.State.revision == internationalRevision,
                "Adapter вызвал закрытие Core или International месяца.");

            int intelligenceRevision = adapter.State.revision;
            ActionResult replay = adapter.AdvanceMonth("integration:month:1", shared, international);
            Assert(replay.accepted && adapter.State.month == 2 && adapter.State.revision == intelligenceRevision,
                "Explicit month replay продвинул месяц повторно.");
        }

        private static void LoadIsReadOnly()
        {
            const int seed = 4207;
            CampaignEngine core = new CampaignEngine();
            InternationalEngine international = NewInternational("RUS", seed);
            var adapter = new IntelligenceCampaignAdapter(core, international);
            adapter.StartNew("RUS", seed);
            int coreMonth = core.State.Month;
            int coreTreasury = core.State.GetPlayer().Treasury;
            int internationalMonth = international.State.month;
            int internationalRevision = international.State.revision;
            int month = adapter.State.month;
            int revision = adapter.State.revision;

            string reason;
            bool loaded = adapter.Load(adapter.State, seed, international, out reason);
            Assert(loaded, "Load отклонён: " + reason);
            Assert(adapter.State.month == month && adapter.State.revision == revision,
                "Load продвинул месяц или revision.");
            Assert(core.State.Month == coreMonth && core.State.GetPlayer().Treasury == coreTreasury &&
                international.State.month == internationalMonth && international.State.revision == internationalRevision,
                "Load применил внешние эффекты или закрыл месяц.");
        }

        private static void RecoveryIsLocal()
        {
            const int seed = 4208;
            CampaignEngine core = new CampaignEngine();
            InternationalEngine international = NewInternational("RUS", seed);
            var adapter = new IntelligenceCampaignAdapter(core, international);
            adapter.StartNew("RUS", seed);
            CampaignExtensionSaveData mainShared = NewShared("RUS", 1);
            mainShared.AppliedModuleActionIds.Add("main:marker");
            int sharedCount = mainShared.AppliedModuleActionIds.Count;
            int internationalMonth = international.State.month;
            int internationalAp = international.State.actionPointsRemaining;
            int internationalRevision = international.State.revision;

            IntelligenceState recovered = adapter.Recover("RUS", seed, 4, international);
            Assert(recovered != null && recovered.month == 4 && recovered.revision == 3,
                "Recover не дошёл до targetMonth детерминированными месячными командами.");
            Assert(recovered.processedCommands.Count == 3, "Recover не оставил ожидаемые month commands.");
            Assert(mainShared.SharedActionPointsRemaining == 1 && mainShared.AppliedModuleActionIds.Count == sharedCount &&
                mainShared.AppliedModuleActionIds[0] == "main:marker", "Recover записал в основной shared.");
            Assert(international.State.month == internationalMonth && international.State.actionPointsRemaining == internationalAp &&
                international.State.revision == internationalRevision, "Recover продвинул или изменил International.");

            IntelligenceState monthOne = adapter.Recover("RUS", seed, 1, international);
            Assert(monthOne != null && monthOne.month == 1 && monthOne.revision == 0,
                "Recover(targetMonth=1) не должен выполнять AdvanceMonth.");
            Assert(adapter.Recover("RUS", seed, 25, international) == null && adapter.LastError == "INVALID_TARGET_MONTH",
                "Recover должен отклонять targetMonth вне 1..24.");
        }

        private static InternationalEngine NewInternational(string playerIso3, int seed)
        {
            var international = new InternationalEngine();
            SovereignVector.International.ActionResult result = international.StartNew(playerIso3, seed);
            Assert(result.accepted, "International StartNew отклонён.");
            return international;
        }

        private static CampaignExtensionSaveData NewShared(string playerIso3, int ap)
        {
            return new CampaignExtensionSaveData
            {
                PlayerIso3 = playerIso3,
                SharedActionPointsRemaining = ap,
                AppliedModuleActionIds = new List<string>()
            };
        }

        private static void AddDisclosableIncident(IntelligenceState state)
        {
            state.incidents.Add(new Incident
            {
                incidentId = "intel-incident-test",
                operationId = "intel-op-test",
                ownerId = "actor:RUS",
                domain = "AI",
                suspectedActorId = "actor:USA",
                attributionConfidence = 90,
                evidenceState = EvidenceStates.Corroborated,
                disclosure = DisclosureStates.Private,
                containmentAvailable = true,
                createdMonth = state.month
            });
        }

        private static AvailableIntelligenceAction FindAction(
            List<AvailableIntelligenceAction> actions,
            string actionId)
        {
            for (int i = 0; i < actions.Count; i++)
                if (actions[i].actionId == actionId) return actions[i];
            return null;
        }

        private static int Truth(ResolverSnapshot resolver, string iso3, string domain)
        {
            for (int i = 0; i < resolver.domainValues.Count; i++)
                if (resolver.domainValues[i].iso3 == iso3 && resolver.domainValues[i].domain == domain)
                    return resolver.domainValues[i].value;
            return -1;
        }

        private static int Relation(ResolverSnapshot resolver, string actorId, string targetId)
        {
            for (int i = 0; i < resolver.relations.Count; i++)
                if (resolver.relations[i].actorId == actorId && resolver.relations[i].targetId == targetId)
                    return resolver.relations[i].value;
            return int.MinValue;
        }

        private static bool HasReason(ActionResult result, string reason)
        {
            return result != null && result.reasonCodes.Contains(reason);
        }

        private static string Join(List<string> values)
        {
            return values == null ? string.Empty : string.Join(",", values.ToArray());
        }

        private static void Run(string name, Action test)
        {
            _total++;
            try
            {
                test();
                _passed++;
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException("FAIL: " + name + ": " + exception.Message, exception);
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

#if INTEGRATION_SELF_TEST_MAIN
        public static int Main()
        {
            try
            {
                RunAll();
                return 0;
            }
            catch (Exception exception)
            {
                Console.WriteLine(exception);
                Console.WriteLine("IntelligenceCampaignAdapterSelfTests: " + _passed + "/" + _total + " PASS");
                return 1;
            }
        }
#endif
    }
}
