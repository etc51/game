using System;
using System.Collections.Generic;
using System.Globalization;

namespace SovereignVector.Intelligence
{
    internal sealed class OperationDefinition
    {
        internal string id;
        internal string category;
        internal int costAP;
        internal int costTreasury;
        internal int duration;
        internal int supportBonus;
        internal double successFactor;
        internal double partialFactor;
        internal int coverageSuccess;
        internal int confidenceSuccess;
        internal bool canCompromise;
        internal string[] domains;
    }

    internal static class IntelligenceCatalog
    {
        private static readonly OperationDefinition[] Definitions =
        {
            new OperationDefinition { id = IntelligenceActions.OsintReview, category = "collection", costAP = 1, costTreasury = 1, duration = 1, supportBonus = 4, successFactor = 0.65, partialFactor = 0.82, coverageSuccess = 18, confidenceSuccess = 14, domains = IntelligenceIds.Domains },
            new OperationDefinition { id = IntelligenceActions.LiaisonRequest, category = "collection", costAP = 1, costTreasury = 2, duration = 1, supportBonus = 8, successFactor = 0.50, partialFactor = 0.78, coverageSuccess = 24, confidenceSuccess = 18, domains = IntelligenceIds.Domains },
            new OperationDefinition { id = IntelligenceActions.AuthorizedCollection, category = "collection", costAP = 2, costTreasury = 4, duration = 2, supportBonus = 10, successFactor = 0.38, partialFactor = 0.70, coverageSuccess = 32, confidenceSuccess = 24, canCompromise = true, domains = IntelligenceIds.Domains },
            new OperationDefinition { id = IntelligenceActions.VerifySource, category = "counterintelligence", costAP = 1, costTreasury = 1, duration = 1, supportBonus = 6, successFactor = 0.75, partialFactor = 0.90, coverageSuccess = 8, confidenceSuccess = 10, domains = IntelligenceIds.Domains },
            new OperationDefinition { id = IntelligenceActions.SecurityAudit, category = "counterintelligence", costAP = 1, costTreasury = 2, duration = 1, supportBonus = 6, domains = IntelligenceIds.Domains },
            new OperationDefinition { id = IntelligenceActions.ProtectProgram, category = "protection", costAP = 1, costTreasury = 3, duration = 2, supportBonus = 8, domains = new[] { "ECONOMY", "AI", "SPACE" } },
            new OperationDefinition { id = IntelligenceActions.ContainCompromise, category = "counterintelligence", costAP = 0, costTreasury = 0, duration = 1, supportBonus = 10, domains = IntelligenceIds.Domains },
            new OperationDefinition { id = IntelligenceActions.AssessVisit, category = "visit", costAP = 1, costTreasury = 1, duration = 1, supportBonus = 8, domains = new[] { "DIPLOMACY" } },
            new OperationDefinition { id = IntelligenceActions.CoordinateProtection, category = "visit", costAP = 1, costTreasury = 2, duration = 1, supportBonus = 8, domains = new[] { "DIPLOMACY" } },
            new OperationDefinition { id = IntelligenceActions.Reassess, category = "visit", costAP = 0, costTreasury = 0, duration = 1, supportBonus = 4, domains = new[] { "DIPLOMACY" } }
        };

        internal static OperationDefinition Definition(string actionId)
        {
            for (int i = 0; i < Definitions.Length; i++)
                if (Definitions[i].id == actionId) return Definitions[i];
            return null;
        }

        internal static bool IsCountry(string iso3)
        {
            if (iso3 == null) return false;
            for (int i = 0; i < IntelligenceIds.Countries.Length; i++)
                if (IntelligenceIds.Countries[i] == iso3) return true;
            return false;
        }

        internal static bool IsDomain(string domain)
        {
            if (domain == null) return false;
            for (int i = 0; i < IntelligenceIds.Domains.Length; i++)
                if (IntelligenceIds.Domains[i] == domain) return true;
            return false;
        }

        internal static string Actor(string iso3)
        {
            return IsCountry(iso3) ? "actor:" + iso3 : null;
        }

        internal static string IsoFromActor(string actorId)
        {
            if (string.IsNullOrEmpty(actorId) || !actorId.StartsWith("actor:", StringComparison.Ordinal)) return null;
            string iso3 = actorId.Substring(6);
            return IsCountry(iso3) ? iso3 : null;
        }

        internal static IntelligenceState Create(string playerIso3, int seed)
        {
            var state = new IntelligenceState
            {
                gameId = "EARTH2026_GAME:" + seed.ToString(CultureInfo.InvariantCulture),
                playerIso3 = playerIso3,
                month = 1,
                globalTension = 20
            };
            for (int i = 0; i < IntelligenceIds.Countries.Length; i++)
                state.countries.Add(CreateCountry(IntelligenceIds.Countries[i]));

            List<CountryDomainTruth> truth = CreateInitialTruth();
            for (int i = 0; i < IntelligenceIds.Domains.Length; i++)
            {
                string domain = IntelligenceIds.Domains[i];
                for (int j = 0; j < IntelligenceIds.Countries.Length; j++)
                {
                    string target = IntelligenceIds.Countries[j];
                    state.dossiers.Add(CreateDossier(Actor(playerIso3), Actor(target), domain, 1, Truth(truth, target, domain)));
                }
            }
            return state;
        }

        internal static List<CountryDomainTruth> CreateInitialTruth()
        {
            var values = new List<CountryDomainTruth>();
            AddCountryTruth(values, "RUS", 55, 68, 52, 10, 48);
            AddCountryTruth(values, "USA", 65, 72, 72, 10, 70);
            AddCountryTruth(values, "CHN", 68, 66, 68, 10, 58);
            AddCountryTruth(values, "IND", 52, 48, 58, 10, 55);
            AddCountryTruth(values, "DEU", 60, 45, 64, 10, 62);
            AddCountryTruth(values, "FRA", 58, 62, 64, 10, 60);
            AddCountryTruth(values, "BRA", 48, 42, 46, 10, 50);
            AddCountryTruth(values, "JPN", 62, 50, 74, 10, 60);
            return values;
        }

        internal static void Normalize(IntelligenceState state, List<CountryDomainTruth> truth)
        {
            state.EnsureLists();
            state.schemaVersion = 1;
            state.schema = IntelligenceIds.Schema;
            state.valueStatus = IntelligenceIds.GameValueStatus;
            state.month = Clamp(state.month, 1, IntelligenceIds.CampaignMonths);
            state.revision = Math.Max(0, state.revision);
            state.globalTension = Clamp(state.globalTension, 0, 100);
            state.nextOperationSerial = Math.Max(1, state.nextOperationSerial);
            state.nextIncidentSerial = Math.Max(1, state.nextIncidentSerial);
            state.nextEventSerial = Math.Max(1, state.nextEventSerial);
            state.nextCoreEffectSerial = Math.Max(1, state.nextCoreEffectSerial);

            var countries = new List<CountrySecurityState>();
            for (int i = 0; i < IntelligenceIds.Countries.Length; i++)
            {
                string iso3 = IntelligenceIds.Countries[i];
                CountrySecurityState country = FindCountry(state, iso3);
                if (country == null) country = CreateCountry(iso3);
                NormalizeCountry(country);
                countries.Add(country);
            }
            state.countries = countries;

            var dossiers = new List<Dossier>();
            for (int i = 0; i < state.dossiers.Count; i++)
            {
                Dossier dossier = state.dossiers[i];
                if (dossier == null || IsoFromActor(dossier.observerId) == null || IsoFromActor(dossier.targetId) == null || !IsDomain(dossier.domain)) continue;
                if (FindDossier(dossiers, dossier.observerId, dossier.targetId, dossier.domain) != null) continue;
                dossier.EnsureLists();
                NormalizeDossier(dossier, Truth(truth, IsoFromActor(dossier.targetId), dossier.domain), state.month);
                dossiers.Add(dossier);
            }
            state.dossiers = dossiers;
            for (int i = 0; i < IntelligenceIds.Domains.Length; i++)
            {
                string domain = IntelligenceIds.Domains[i];
                for (int j = 0; j < IntelligenceIds.Countries.Length; j++)
                {
                    string target = IntelligenceIds.Countries[j];
                    if (FindDossier(state, Actor(state.playerIso3), Actor(target), domain) == null)
                        state.dossiers.Add(CreateDossier(Actor(state.playerIso3), Actor(target), domain, state.month, Truth(truth, target, domain)));
                }
            }

            for (int i = state.operations.Count - 1; i >= 0; i--)
            {
                IntelOperation operation = state.operations[i];
                if (operation == null || string.IsNullOrEmpty(operation.operationId) || IsoFromActor(operation.actorId) == null ||
                    operation.actorId != Actor(state.playerIso3) || Definition(operation.type) == null || !IsDomain(operation.domain))
                {
                    state.operations.RemoveAt(i);
                    continue;
                }
                bool foreignCollection = operation.type == IntelligenceActions.OsintReview || operation.type == IntelligenceActions.LiaisonRequest ||
                    operation.type == IntelligenceActions.AuthorizedCollection || operation.type == IntelligenceActions.VerifySource;
                if (foreignCollection && (IsoFromActor(operation.targetId) == null || operation.targetId == operation.actorId))
                {
                    state.operations.RemoveAt(i);
                    continue;
                }
                operation.queuedMonth = Clamp(operation.queuedMonth, 1, IntelligenceIds.CampaignMonths);
                operation.activationMonth = Clamp(operation.activationMonth, 0, IntelligenceIds.CampaignMonths);
                operation.readyMonth = Clamp(operation.readyMonth, 0, IntelligenceIds.CampaignMonths);
                operation.costAP = Clamp(operation.costAP, 0, 2);
                operation.treasuryReserved = Clamp(operation.treasuryReserved, 0, 4);
                if (operation.result != null) operation.result.EnsureLists();
            }
            for (int i = state.incidents.Count - 1; i >= 0; i--)
            {
                Incident incident = state.incidents[i];
                if (incident == null || string.IsNullOrEmpty(incident.incidentId) || IsoFromActor(incident.ownerId) == null)
                {
                    state.incidents.RemoveAt(i);
                    continue;
                }
                incident.classification = "FICTIONAL_ALT_HISTORY";
                incident.attributionConfidence = Clamp(incident.attributionConfidence, 0, 100);
                if (!IsValidSuspect(incident.suspectedActorId)) incident.suspectedActorId = null;
                if (!IsValidSuspect(incident.disclosedActorId)) incident.disclosedActorId = null;
            }
            for (int i = state.visitAssessments.Count - 1; i >= 0; i--)
            {
                VisitSecurityAssessment assessment = state.visitAssessments[i];
                if (assessment == null || string.IsNullOrEmpty(assessment.visitId))
                {
                    state.visitAssessments.RemoveAt(i);
                    continue;
                }
                assessment.securityRiskLow = Clamp(assessment.securityRiskLow, 0, 100);
                assessment.securityRiskHigh = Clamp(assessment.securityRiskHigh, assessment.securityRiskLow, 100);
                assessment.confidence = Clamp(assessment.confidence, 5, 95);
                assessment.coordinationBonus = Clamp(assessment.coordinationBonus, 0, 15);
                assessment.bindingLegalEffect = "NONE";
                assessment.legalAdvisory = assessment.legalAdvisory ?? new LegalAdvisory();
                assessment.legalAdvisory.bindingLegalEffect = "NONE";
                assessment.legalAdvisory.sourceProvenance = assessment.legalAdvisory.sourceProvenance ?? new List<string>();
            }
            for (int i = state.processedCommands.Count - 1; i >= 0; i--)
            {
                ProcessedIntelligenceCommand processed = state.processedCommands[i];
                if (processed == null || string.IsNullOrEmpty(processed.commandId) || processed.result == null)
                {
                    state.processedCommands.RemoveAt(i);
                    continue;
                }
                processed.result.EnsureLists();
                if (processed.result.operation != null && processed.result.operation.result != null) processed.result.operation.result.EnsureLists();
                for (int j = 0; j < processed.result.resolvedOperations.Count; j++)
                    if (processed.result.resolvedOperations[j] != null) processed.result.resolvedOperations[j].EnsureLists();
                for (int j = 0; j < processed.result.coreEffects.Count; j++)
                {
                    CoreEffectRequest effect = processed.result.coreEffects[j];
                    if (effect == null)
                    {
                        processed.result.coreEffects.RemoveAt(j--);
                        continue;
                    }
                    effect.EnsureLists();
                }
                for (int j = 0; j < processed.result.events.Count; j++)
                {
                    IntelligenceEventRecord record = processed.result.events[j];
                    if (record == null)
                    {
                        processed.result.events.RemoveAt(j--);
                        continue;
                    }
                    record.reasonCodes = record.reasonCodes ?? new List<string>();
                }
            }
            for (int i = 0; i < state.eventLog.Count; i++)
                if (state.eventLog[i] != null) state.eventLog[i].reasonCodes = state.eventLog[i].reasonCodes ?? new List<string>();
        }

        internal static CountrySecurityState FindCountry(IntelligenceState state, string iso3)
        {
            if (state == null || iso3 == null) return null;
            for (int i = 0; i < state.countries.Count; i++)
                if (state.countries[i] != null && state.countries[i].iso3 == iso3) return state.countries[i];
            return null;
        }

        internal static Dossier FindDossier(IntelligenceState state, string observerId, string targetId, string domain)
        {
            return state == null ? null : FindDossier(state.dossiers, observerId, targetId, domain);
        }

        internal static Dossier FindDossier(List<Dossier> dossiers, string observerId, string targetId, string domain)
        {
            if (dossiers == null) return null;
            for (int i = 0; i < dossiers.Count; i++)
            {
                Dossier d = dossiers[i];
                if (d != null && d.observerId == observerId && d.targetId == targetId && d.domain == domain) return d;
            }
            return null;
        }

        internal static IntelOperation FindOperation(IntelligenceState state, string operationId)
        {
            if (state == null || operationId == null) return null;
            for (int i = 0; i < state.operations.Count; i++)
                if (state.operations[i] != null && state.operations[i].operationId == operationId) return state.operations[i];
            return null;
        }

        internal static Incident FindIncident(IntelligenceState state, string incidentId)
        {
            if (state == null || incidentId == null) return null;
            for (int i = 0; i < state.incidents.Count; i++)
                if (state.incidents[i] != null && state.incidents[i].incidentId == incidentId) return state.incidents[i];
            return null;
        }

        internal static VisitSecurityAssessment FindVisit(IntelligenceState state, string visitId)
        {
            if (state == null || visitId == null) return null;
            for (int i = 0; i < state.visitAssessments.Count; i++)
                if (state.visitAssessments[i] != null && state.visitAssessments[i].visitId == visitId) return state.visitAssessments[i];
            return null;
        }

        internal static ProcessedIntelligenceCommand FindProcessed(IntelligenceState state, string commandId)
        {
            if (state == null || commandId == null) return null;
            for (int i = 0; i < state.processedCommands.Count; i++)
                if (state.processedCommands[i] != null && state.processedCommands[i].commandId == commandId) return state.processedCommands[i];
            return null;
        }

        internal static Dossier CreateDossier(string observerId, string targetId, string domain, int month, int trueValue)
        {
            bool own = observerId == targetId;
            int halfWidth = domain == "ECONOMY" || domain == "DIPLOMACY" ? 20 : domain == "MILITARY" ? 25 : 30;
            int confidence = own ? 95 : domain == "ECONOMY" || domain == "DIPLOMACY" ? 30 : domain == "MILITARY" ? 25 : 20;
            int coverage = own ? 100 : domain == "ECONOMY" || domain == "DIPLOMACY" ? 35 : domain == "MILITARY" ? 30 : 20;
            var dossier = new Dossier
            {
                observerId = observerId,
                targetId = targetId,
                domain = domain,
                estimateLow = own ? trueValue : Clamp(trueValue - halfWidth, 0, 100),
                estimateHigh = own ? trueValue : Clamp(trueValue + halfWidth, 0, 100),
                confidence = confidence,
                coverage = coverage,
                lastUpdatedMonth = month,
                status = DossierStatuses.Current
            };
            dossier.sources.Add(new IntelProvenance
            {
                sourceId = own ? "OWN_EXACT_STATE_GAME" : "PUBLIC_SCENARIO_BRIEF_MONTH_1",
                kind = own ? "OWN_COUNTRY" : "PUBLIC_SCENARIO_BRIEF",
                classification = own ? "FICTIONAL_ALT_HISTORY" : "OPEN_ESTIMATE",
                month = 1,
                reliability = own ? 100 : 50
            });
            NormalizeDossier(dossier, trueValue, month);
            return dossier;
        }

        internal static void NormalizeDossier(Dossier dossier, int trueValue, int month)
        {
            bool own = dossier.observerId == dossier.targetId;
            dossier.estimateLow = Clamp(dossier.estimateLow, 0, 100);
            dossier.estimateHigh = Clamp(dossier.estimateHigh, 0, 100);
            if (dossier.estimateLow > dossier.estimateHigh)
            {
                int swap = dossier.estimateLow;
                dossier.estimateLow = dossier.estimateHigh;
                dossier.estimateHigh = swap;
            }
            dossier.confidence = Clamp(dossier.confidence, 5, 95);
            dossier.coverage = Clamp(dossier.coverage, 0, 100);
            dossier.uncertainty = 100 - dossier.confidence;
            dossier.lastUpdatedMonth = Clamp(dossier.lastUpdatedMonth, 1, IntelligenceIds.CampaignMonths);
            dossier.revision = Math.Max(0, dossier.revision);
            if (dossier.status != DossierStatuses.Current && dossier.status != DossierStatuses.Stale && dossier.status != DossierStatuses.Contested)
                dossier.status = DossierStatuses.Current;
            if (own)
            {
                dossier.estimateLow = trueValue;
                dossier.estimateHigh = trueValue;
                dossier.confidence = 95;
                dossier.coverage = 100;
                dossier.uncertainty = 5;
            }
            else
            {
                if (trueValue < dossier.estimateLow)
                {
                    dossier.estimateLow = trueValue;
                    dossier.status = DossierStatuses.Stale;
                }
                if (trueValue > dossier.estimateHigh)
                {
                    dossier.estimateHigh = trueValue;
                    dossier.status = DossierStatuses.Stale;
                }
            }
            dossier.EnsureLists();
            if (dossier.sources.Count == 0)
                dossier.sources.Add(new IntelProvenance { sourceId = "RECOVERED_NULL_SAFE_LOAD", kind = "PUBLIC_SCENARIO_BRIEF", month = month, reliability = 25 });
        }

        internal static int Truth(List<CountryDomainTruth> values, string iso3, string domain)
        {
            if (values != null)
                for (int i = 0; i < values.Count; i++)
                    if (values[i] != null && values[i].iso3 == iso3 && values[i].domain == domain) return Clamp(values[i].value, 0, 100);
            return 50;
        }

        internal static bool IsValidSuspect(string suspectedActorId)
        {
            return suspectedActorId == null || IsoFromActor(suspectedActorId) != null;
        }

        internal static int Clamp(int value, int minimum, int maximum)
        {
            return value < minimum ? minimum : value > maximum ? maximum : value;
        }

        private static CountrySecurityState CreateCountry(string iso3)
        {
            var c = new CountrySecurityState { iso3 = iso3, securityPosture = 50 };
            switch (iso3)
            {
                case "RUS": Set(c, 66, 60, 70, 72, 58, 50, 48); break;
                case "USA": Set(c, 78, 76, 72, 78, 70, 78, 82); break;
                case "CHN": Set(c, 72, 68, 74, 68, 70, 48, 58); break;
                case "IND": Set(c, 52, 58, 58, 66, 54, 62, 52); break;
                case "DEU": Set(c, 62, 68, 64, 68, 72, 82, 76); break;
                case "FRA": Set(c, 68, 68, 66, 72, 66, 74, 70); break;
                case "BRA": Set(c, 48, 56, 54, 62, 58, 72, 56); break;
                case "JPN": Set(c, 58, 70, 56, 68, 74, 76, 70); break;
            }
            return c;
        }

        private static void Set(CountrySecurityState c, int collection, int analysis, int counterintelligence, int protection, int coordination, int oversight, int liaison)
        {
            c.foreignCollection = collection;
            c.analysis = analysis;
            c.counterintelligence = counterintelligence;
            c.protectiveSecurity = protection;
            c.interagencyCoordination = coordination;
            c.legalOversight = oversight;
            c.internationalLiaison = liaison;
        }

        private static void NormalizeCountry(CountrySecurityState c)
        {
            c.EnsureLists();
            c.valueStatus = IntelligenceIds.GameValueStatus;
            c.foreignCollection = Clamp(c.foreignCollection, 0, 100);
            c.analysis = Clamp(c.analysis, 0, 100);
            c.counterintelligence = Clamp(c.counterintelligence, 0, 100);
            c.protectiveSecurity = Clamp(c.protectiveSecurity, 0, 100);
            c.interagencyCoordination = Clamp(c.interagencyCoordination, 0, 100);
            c.legalOversight = Clamp(c.legalOversight, 0, 100);
            c.internationalLiaison = Clamp(c.internationalLiaison, 0, 100);
            c.securityPosture = Clamp(c.securityPosture, 0, 100);
            c.compromisePressure = Clamp(c.compromisePressure, 0, 100);
            for (int i = c.programProtection.Count - 1; i >= 0; i--)
            {
                ProgramProtectionState p = c.programProtection[i];
                if (p == null || (p.domain != "ECONOMY" && p.domain != "AI" && p.domain != "SPACE")) c.programProtection.RemoveAt(i);
                else p.protectionBonus = Clamp(p.protectionBonus, 0, 100);
            }
        }

        private static void AddCountryTruth(List<CountryDomainTruth> values, string iso3, int economy, int military, int ai, int space, int diplomacy)
        {
            values.Add(new CountryDomainTruth { iso3 = iso3, domain = "ECONOMY", value = economy });
            values.Add(new CountryDomainTruth { iso3 = iso3, domain = "MILITARY", value = military });
            values.Add(new CountryDomainTruth { iso3 = iso3, domain = "AI", value = ai });
            values.Add(new CountryDomainTruth { iso3 = iso3, domain = "SPACE", value = space });
            values.Add(new CountryDomainTruth { iso3 = iso3, domain = "DIPLOMACY", value = diplomacy });
        }
    }
}
