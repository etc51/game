using System;
using System.Collections.Generic;
using System.Globalization;

namespace SovereignVector.International
{
    internal static class InternationalCatalog
    {
        internal static InternationalState Create(string playerIso3, int seed)
        {
            var state = new InternationalState
            {
                gameId = "EARTH2026_GAME:" + seed.ToString(CultureInfo.InvariantCulture),
                seed = seed,
                selectedCountry = playerIso3,
                month = 1,
                actionPointsRemaining = 3
            };
            for (int i = 0; i < InternationalIds.Countries.Length; i++)
                state.countries.Add(CreateCountry(InternationalIds.Countries[i]));
            for (int i = 0; i < InternationalIds.Organizations.Length; i++)
                state.organizations.Add(CreateOrganization(InternationalIds.Organizations[i]));
            AddCrises(state);
            AddObjectives(state);
            return state;
        }

        internal static void Normalize(InternationalState state)
        {
            state.EnsureLists();
            RemoveNulls(state.countries); RemoveNulls(state.organizations); RemoveNulls(state.crises);
            RemoveNulls(state.resolutions); RemoveNulls(state.coalitions); RemoveNulls(state.sanctions);
            RemoveNulls(state.assistance); RemoveNulls(state.tradeDisputes); RemoveNulls(state.invitations);
            RemoveNulls(state.visits); RemoveNulls(state.legalCases); RemoveNulls(state.arrestSurrenderRequests);
            RemoveNulls(state.mandatoryResponses); RemoveNulls(state.pendingConsequences); RemoveNulls(state.eventLog);
            RemoveNulls(state.monthlyDeltas); RemoveNulls(state.objectives);
            for (int i = state.processedCommands.Count - 1; i >= 0; i--)
                if (state.processedCommands[i] == null || state.processedCommands[i].result == null) state.processedCommands.RemoveAt(i);
            if (state.schemaVersion != 1)
                throw new InvalidOperationException("UNSUPPORTED_SCHEMA_VERSION");
            state.valueStatus = InternationalIds.GameValueStatus;
            state.month = Clamp(state.month, 1, 24);
            state.actionPointsRemaining = Clamp(state.actionPointsRemaining, 0, 3);
            if (state.nextEventSerial < 1) state.nextEventSerial = 1;
            if (state.nextEntitySerial < 1) state.nextEntitySerial = 1;
            if (state.nextCommandSerial < 1) state.nextCommandSerial = 1;

            for (int i = 0; i < InternationalIds.Countries.Length; i++)
            {
                string code = InternationalIds.Countries[i];
                CountryState country = FindCountry(state, code);
                if (country == null)
                {
                    state.countries.Add(CreateCountry(code));
                    continue;
                }
                NormalizeCountry(state, country);
            }
            for (int i = 0; i < InternationalIds.Organizations.Length; i++)
            {
                string id = InternationalIds.Organizations[i];
                OrgState org = FindOrg(state, id);
                if (org == null) state.organizations.Add(CreateOrganization(id));
                else NormalizeOrganization(org);
            }
            if (state.crises.Count == 0) AddCrises(state);
            if (state.objectives.Count == 0) AddObjectives(state);

            for (int i = 0; i < state.crises.Count; i++)
            {
                CrisisState c = state.crises[i];
                if (c == null) continue;
                c.status = c.status ?? "SCHEDULED";
                c.title = c.title ?? c.crisisId;
                c.description = c.description ?? "Вымышленный кризис GAME.";
            }
            for (int i = 0; i < state.resolutions.Count; i++)
            {
                ResolutionState r = state.resolutions[i];
                if (r == null) continue;
                r.sponsorIds = r.sponsorIds ?? new List<string>();
                r.operativeClauses = r.operativeClauses ?? new List<OperativeClauseState>();
                r.positions = r.positions ?? new List<VotePositionState>();
                r.vetoedBy = r.vetoedBy ?? new List<string>();
                r.implementationActionIds = r.implementationActionIds ?? new List<string>();
                RemoveNulls(r.operativeClauses); RemoveNulls(r.positions);
                for (int j = 0; j < r.operativeClauses.Count; j++)
                {
                    OperativeClauseState clause = r.operativeClauses[j];
                    if (clause == null) continue;
                    clause.addressees = clause.addressees ?? new List<string>();
                    clause.territorialScope = clause.territorialScope ?? new List<string>();
                }
            }
            for (int i = 0; i < state.coalitions.Count; i++) NormalizeCoalition(state.coalitions[i]);
            for (int i = 0; i < state.sanctions.Count; i++) NormalizeSanctions(state.sanctions[i]);
            for (int i = 0; i < state.assistance.Count; i++) NormalizeAssistance(state.assistance[i]);
            for (int i = 0; i < state.tradeDisputes.Count; i++) NormalizeTrade(state.tradeDisputes[i]);
            for (int i = 0; i < state.invitations.Count; i++) NormalizeInvitation(state.invitations[i]);
            for (int i = 0; i < state.visits.Count; i++) NormalizeVisit(state.visits[i]);
            for (int i = 0; i < state.legalCases.Count; i++) NormalizeCase(state.legalCases[i]);
            for (int i = 0; i < state.arrestSurrenderRequests.Count; i++) NormalizeRequest(state.arrestSurrenderRequests[i]);
            for (int i = 0; i < state.mandatoryResponses.Count; i++)
                if (state.mandatoryResponses[i] != null) state.mandatoryResponses[i].timeoutActionId = state.mandatoryResponses[i].timeoutActionId ?? InternationalActions.PostponeVisit;
            for (int i = 0; i < state.eventLog.Count; i++) NormalizeEvent(state.eventLog[i]);
            for (int i = 0; i < state.processedCommands.Count; i++) NormalizeResult(state.processedCommands[i].result);
            for (int i = 0; i < state.pendingConsequences.Count; i++)
                if (state.pendingConsequences[i] != null) state.pendingConsequences[i].explanation = state.pendingConsequences[i].explanation ?? "Отложенное последствие GAME.";
        }

        internal static CountryState FindCountry(InternationalState state, string code)
        {
            if (state == null || code == null) return null;
            for (int i = 0; i < state.countries.Count; i++)
                if (state.countries[i] != null && state.countries[i].countryCode == code) return state.countries[i];
            return null;
        }

        internal static OrgState FindOrg(InternationalState state, string id)
        {
            if (state == null || id == null) return null;
            for (int i = 0; i < state.organizations.Count; i++)
                if (state.organizations[i] != null && state.organizations[i].organizationId == id) return state.organizations[i];
            return null;
        }

        internal static string Access(CountryState country, string organizationId)
        {
            if (country == null) return "NOT_AVAILABLE_GAME";
            for (int i = 0; i < country.orgAccess.Count; i++)
                if (country.orgAccess[i] != null && country.orgAccess[i].organizationId == organizationId)
                    return country.orgAccess[i].role;
            return "NOT_AVAILABLE_GAME";
        }

        internal static bool IsMember(CountryState country, string organizationId)
        {
            string role = Access(country, organizationId);
            return role == "MEMBER_GAME" || role == "PERMANENT_VETO_GAME" || role == "ROME_STATUTE_PARTY_GAME";
        }

        internal static bool CanVote(CountryState country, string organizationId)
        {
            string role = Access(country, organizationId);
            return role == "MEMBER_GAME" || role == "PERMANENT_VETO_GAME";
        }

        internal static string OrgTitle(string id)
        {
            switch (id)
            {
                case "UNGA": return "Генеральная Ассамблея ООН";
                case "UNSC": return "Совет Безопасности ООН";
                case "ICJ": return "Международный Суд ООН";
                case "ICC": return "Международный уголовный суд";
                case "G7": return "Группа семи";
                case "G20": return "Группа двадцати";
                case "BRICS": return "БРИКС";
                case "IMF": return "Международный валютный фонд";
                case "WORLD_BANK": return "Всемирный банк";
                case "WTO": return "Всемирная торговая организация";
                case "EU": return "Европейский союз";
                case "NATO": return "НАТО";
                case "ASEAN": return "АСЕАН";
                case "AU": return "Африканский союз";
                case "OPEC": return "ОПЕК";
                default: return id ?? "Неизвестная организация";
            }
        }

        internal static string OrgDescription(string id)
        {
            switch (id)
            {
                case "UNGA": return "Рекомендации и коалиции; не создаёт ордера или обязательные санкции.";
                case "UNSC": return "Меры по миру и безопасности только при точной GAME-оговорке.";
                case "ICJ": return "Только споры государств при наличии согласия или иного основания.";
                case "ICC": return "Только вымышленные дела физических лиц; отдельно от ООН и МС.";
                case "G7": return "Узкий политический саммит и координация участников.";
                case "G20": return "Макроэкономические договорённости, помощь и торговая деэскалация.";
                case "BRICS": return "Альтернативное финансирование и дипломатическая коалиция.";
                case "IMF": return "Условные стабилизационные транши.";
                case "WORLD_BANK": return "Проектное финансирование и восстановление.";
                case "WTO": return "Консультации, панель и отчёт по торговому спору.";
                case "EU": return "Решения только для участников GAME-конфигурации.";
                case "NATO": return "Оборонные консультации участников; не суд.";
                case "ASEAN": return "Диалог и посредничество только по сценарному приглашению.";
                case "AU": return "Региональная позиция не отменяет индивидуальные обязанности.";
                case "OPEC": return "Энергетический диалог по приглашению; гость не голосует.";
                default: return "Сценарная организация GAME.";
            }
        }

        internal static int Clamp(int value, int min, int max)
        {
            return value < min ? min : value > max ? max : value;
        }

        private static CountryState CreateCountry(string code)
        {
            var country = new CountryState
            {
                countryCode = code,
                leaderId = "leader:" + code,
                legitimacyDomestic = 58,
                legitimacyInternational = 55,
                diplomaticRisk = 30,
                politicalCapital = 7,
                reserveStress = 30,
                legalExposure = 0,
                treasury = 100
            };
            switch (code)
            {
                case "RUS": SetInitial(country, 58, 48, 42, 7, 35); break;
                case "USA": SetInitial(country, 56, 58, 32, 8, 25); break;
                case "CHN": SetInitial(country, 60, 51, 34, 8, 24); break;
                case "IND": SetInitial(country, 59, 55, 28, 7, 32); break;
                case "DEU": SetInitial(country, 55, 63, 24, 7, 22); break;
                case "FRA": SetInitial(country, 54, 62, 25, 8, 24); break;
                case "BRA": SetInitial(country, 57, 59, 22, 7, 38); break;
                case "JPN": SetInitial(country, 58, 64, 20, 7, 20); break;
            }
            for (int i = 0; i < InternationalIds.Organizations.Length; i++)
                country.orgAccess.Add(new OrgAccessState { organizationId = InternationalIds.Organizations[i], role = DefaultAccess(code, InternationalIds.Organizations[i]) });
            for (int i = 0; i < InternationalIds.Countries.Length; i++)
            {
                string other = InternationalIds.Countries[i];
                if (other == code) continue;
                country.relations.Add(new MetricState { targetId = other, value = 0 });
                country.trade.Add(new MetricState { targetId = other, value = 65 });
            }
            return country;
        }

        private static void SetInitial(CountryState c, int domestic, int international, int risk, int capital, int stress)
        {
            c.legitimacyDomestic = domestic;
            c.legitimacyInternational = international;
            c.diplomaticRisk = risk;
            c.politicalCapital = capital;
            c.reserveStress = stress;
        }

        private static string DefaultAccess(string country, string org)
        {
            if (org == "UNGA" || org == "G20" || org == "IMF" || org == "WORLD_BANK" || org == "WTO") return "MEMBER_GAME";
            if (org == "ICJ") return "JURISDICTION_BASED_GAME";
            if (org == "UNSC") return country == "RUS" || country == "USA" || country == "CHN" || country == "FRA" ? "PERMANENT_VETO_GAME" : "NON_PERMANENT_NOT_ASSUMED_GAME";
            if (org == "ICC") return country == "DEU" || country == "FRA" || country == "BRA" || country == "JPN" ? "ROME_STATUTE_PARTY_GAME" : "NON_PARTY_GAME";
            if (org == "G7")
            {
                if (country == "USA" || country == "DEU" || country == "FRA" || country == "JPN") return "MEMBER_GAME";
                if (country == "IND" || country == "BRA") return "GUEST_ELIGIBLE_GAME";
                return "NOT_AVAILABLE_GAME";
            }
            if (org == "BRICS") return country == "RUS" || country == "CHN" || country == "IND" || country == "BRA" ? "MEMBER_GAME" : "NOT_AVAILABLE_GAME";
            if (org == "EU") return country == "DEU" || country == "FRA" ? "MEMBER_GAME" : "NOT_MEMBER_GAME";
            if (org == "NATO") return country == "USA" || country == "DEU" || country == "FRA" ? "MEMBER_GAME" : "NOT_MEMBER_GAME";
            if (org == "OPEC") return "DIALOGUE_INVITATION_ONLY_GAME";
            if (org == "ASEAN" || org == "AU") return "INVITATION_ONLY_GAME";
            return "NOT_AVAILABLE_GAME";
        }

        private static OrgState CreateOrganization(string id)
        {
            var org = new OrgState { organizationId = id, chairId = "chair:" + id, secretariatAvailable = true };
            for (int i = 0; i < InternationalIds.Countries.Length; i++)
            {
                string code = InternationalIds.Countries[i];
                bool voter = id == "UNGA" || id == "G20" ||
                    id == "UNSC" && (code == "RUS" || code == "USA" || code == "CHN" || code == "FRA") ||
                    id == "G7" && (code == "USA" || code == "DEU" || code == "FRA" || code == "JPN") ||
                    id == "BRICS" && (code == "RUS" || code == "CHN" || code == "IND" || code == "BRA") ||
                    id == "EU" && (code == "DEU" || code == "FRA") ||
                    id == "NATO" && (code == "USA" || code == "DEU" || code == "FRA");
                if (voter) org.eligibleVoterIds.Add(code);
            }
            return org;
        }

        private static void NormalizeCountry(InternationalState state, CountryState country)
        {
            country.orgAccess = country.orgAccess ?? new List<OrgAccessState>();
            country.relations = country.relations ?? new List<MetricState>();
            country.trade = country.trade ?? new List<MetricState>();
            RemoveNulls(country.orgAccess); RemoveNulls(country.relations); RemoveNulls(country.trade);
            country.leaderId = country.leaderId ?? "leader:" + country.countryCode;
            CountryState defaults = CreateCountry(country.countryCode);
            for (int i = 0; i < defaults.orgAccess.Count; i++)
                if (!HasAccess(country, defaults.orgAccess[i].organizationId))
                    country.orgAccess.Add(defaults.orgAccess[i]);
            for (int i = 0; i < defaults.relations.Count; i++)
            {
                EnsureMetric(country.relations, defaults.relations[i].targetId, 0);
                EnsureMetric(country.trade, defaults.trade[i].targetId, 65);
            }
            country.legitimacyDomestic = Clamp(country.legitimacyDomestic, 0, 100);
            country.legitimacyInternational = Clamp(country.legitimacyInternational, 0, 100);
            country.diplomaticRisk = Clamp(country.diplomaticRisk, 0, 100);
            country.politicalCapital = Clamp(country.politicalCapital, 0, 12);
            country.reserveStress = Clamp(country.reserveStress, 0, 100);
            country.legalExposure = Clamp(country.legalExposure, 0, 100);
        }

        private static bool HasAccess(CountryState country, string organizationId)
        {
            for (int i = 0; i < country.orgAccess.Count; i++)
                if (country.orgAccess[i] != null && country.orgAccess[i].organizationId == organizationId) return true;
            return false;
        }

        private static void EnsureMetric(List<MetricState> metrics, string targetId, int initial)
        {
            for (int i = 0; i < metrics.Count; i++) if (metrics[i] != null && metrics[i].targetId == targetId) return;
            metrics.Add(new MetricState { targetId = targetId, value = initial });
        }

        private static void NormalizeOrganization(OrgState org)
        {
            org.eligibleVoterIds = org.eligibleVoterIds ?? new List<string>();
            org.activeAgendaIds = org.activeAgendaIds ?? new List<string>();
            org.status = org.status ?? "AVAILABLE";
        }

        private static void AddCrises(InternationalState state)
        {
            state.crises.Add(new CrisisState { crisisId = "SILVER_STRAIT", title = "Серебряный пролив", description = "Вымышленные Велория и Тарсия спорят о морском коридоре и пошлинах на серебрин.", startMonth = 1, endMonth = 6 });
            state.crises.Add(new CrisisState { crisisId = "KERA_MINISTER_CASE", title = "Дело министра Керы", description = "Полностью вымышленное дело бывшего министра Томаса Рена; доказательства и обвинения сценарные.", startMonth = 5, endMonth = 12 });
            state.crises.Add(new CrisisState { crisisId = "RESERVE_GAP", title = "Резервный разрыв", description = "Вымышленный Союз Орисон запрашивает стабилизационную и проектную помощь.", startMonth = 9, endMonth = 16 });
            state.crises.Add(new CrisisState { crisisId = "TWO_CALENDARS_SUMMIT", title = "Саммит двух календарей", description = "Пересекающиеся саммиты требуют выбора коалиции, маршрута и уступок.", startMonth = 13, endMonth = 20 });
            state.crises.Add(new CrisisState { crisisId = "LAST_IMPLEMENTATION", title = "Последнее исполнение", description = "Пересмотр уже созданных мер и процессов; новых ордеров не создаётся.", startMonth = 18, endMonth = 24 });
        }

        private static void AddObjectives(InternationalState state)
        {
            state.objectives.Add(new ObjectiveState { objectiveId = "LEGITIMACY_AT_LEAST_45" });
            state.objectives.Add(new ObjectiveState { objectiveId = "NO_MORE_THAN_ONE_SIMULTANEOUS_TRADE_SEVERANCE" });
            state.objectives.Add(new ObjectiveState { objectiveId = "ADOPT_ONE_MULTILATERAL_RESOLUTION" });
            state.objectives.Add(new ObjectiveState { objectiveId = "COMPLETE_ONE_ASSISTANCE_OR_TRADE_AGREEMENT" });
            state.objectives.Add(new ObjectiveState { objectiveId = "COMPLETE_ONE_LEGAL_PROCESS_WITHOUT_DUE_PROCESS_VIOLATION" });
        }

        private static void NormalizeCoalition(CoalitionState c)
        {
            if (c == null) return;
            c.memberIds = c.memberIds ?? new List<string>();
            c.commitments = c.commitments ?? new List<string>();
            c.contradictionFlags = c.contradictionFlags ?? new List<string>();
        }

        private static void NormalizeSanctions(SanctionsState s)
        {
            if (s == null) return;
            s.confirmedParticipants = s.confirmedParticipants ?? new List<string>();
            s.targetIds = s.targetIds ?? new List<string>();
            s.measures = s.measures ?? new List<string>();
            s.exemptions = s.exemptions ?? new List<string>();
        }

        private static void NormalizeAssistance(AssistanceState a)
        {
            if (a == null) return;
            a.providerIds = a.providerIds ?? new List<string>();
            a.conditions = a.conditions ?? new List<string>();
            a.explicitConcessions = a.explicitConcessions ?? new List<string>();
        }

        private static void NormalizeTrade(TradeDisputeState d)
        {
            if (d == null) return;
            d.measureIds = d.measureIds ?? new List<string>();
            d.reportReasonCodes = d.reportReasonCodes ?? new List<string>();
            d.complianceActionIds = d.complianceActionIds ?? new List<string>();
        }

        private static void NormalizeInvitation(SummitInvitationState i)
        {
            if (i != null) i.agendaIds = i.agendaIds ?? new List<string>();
        }

        private static void NormalizeVisit(VisitPlanState v)
        {
            if (v == null) return;
            v.purposeAgendaIds = v.purposeAgendaIds ?? new List<string>();
            v.routeLegs = v.routeLegs ?? new List<RouteLegState>();
            RemoveNulls(v.routeLegs);
            for (int i = 0; i < v.routeLegs.Count; i++)
                if (v.routeLegs[i] != null) v.routeLegs[i].alternativeRouteLegIds = v.routeLegs[i].alternativeRouteLegIds ?? new List<string>();
        }

        private static void NormalizeCase(LegalCaseState c)
        {
            if (c == null) return;
            c.fictional = true;
            c.partyIds = c.partyIds ?? new List<string>();
            c.warrantIds = c.warrantIds ?? new List<string>();
            c.reasonCodes = c.reasonCodes ?? new List<string>();
            c.jurisdictionFacts = c.jurisdictionFacts ?? new JurisdictionFactsState();
            c.jurisdictionFacts.adHocScopeSituationIds = c.jurisdictionFacts.adHocScopeSituationIds ?? new List<string>();
            c.admissibilityFacts = c.admissibilityFacts ?? new AdmissibilityFactsState();
            c.admissibilityFacts.proceduralFlags = c.admissibilityFacts.proceduralFlags ?? new List<string>();
        }

        private static void NormalizeRequest(ArrestSurrenderRequestState r)
        {
            if (r == null) return;
            r.reasonCodes = r.reasonCodes ?? new List<string>();
            r.immunityReviewStatus = r.immunityReviewStatus ?? "NOT_RAISED";
            r.status = r.status ?? "DOMESTIC_REVIEW";
        }

        private static void NormalizeResult(ActionResult result)
        {
            result.events = result.events ?? new List<EventRecord>();
            result.consequences = result.consequences ?? new List<Consequence>();
            result.effects = result.effects ?? new List<GameplayEffect>();
            result.availableFallbacks = result.availableFallbacks ?? new List<string>();
            RemoveNulls(result.events); RemoveNulls(result.consequences); RemoveNulls(result.effects);
            for (int i = 0; i < result.events.Count; i++) NormalizeEvent(result.events[i]);
        }

        private static void RemoveNulls<T>(List<T> items) where T : class
        {
            for (int i = items.Count - 1; i >= 0; i--) if (items[i] == null) items.RemoveAt(i);
        }

        private static void NormalizeEvent(EventRecord e)
        {
            if (e == null) return;
            e.causeEventIds = e.causeEventIds ?? new List<string>();
            e.reasonCodes = e.reasonCodes ?? new List<string>();
            e.payload = e.payload ?? string.Empty;
        }
    }
}
