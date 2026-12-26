using System;
using System.Collections.Generic;

namespace SovereignVector.Intelligence
{
    // Pure C# DTOs. Lists are intentional: every persisted object is JsonUtility-compatible.
    // All values are fictional GAME values, never real-world ratings or allegations.
    public static class IntelligenceIds
    {
        public const string GameValueStatus = "GAME";
        public const string Schema = "sovereign-vector.intelligence-security/v1";
        public const int CampaignMonths = 24;
        public const int MonthlyActionPoints = 3;
        public const int MaxActiveOperations = 2;
        public const int MaxQueuedOrActiveOperations = 4;
        public static readonly string[] Countries = { "RUS", "USA", "CHN", "IND", "DEU", "FRA", "BRA", "JPN" };
        public static readonly string[] Domains = { "ECONOMY", "MILITARY", "AI", "SPACE", "DIPLOMACY" };
    }

    public static class IntelligenceActions
    {
        public const string OsintReview = "OSINT_REVIEW";
        public const string LiaisonRequest = "LIAISON_REQUEST";
        public const string AuthorizedCollection = "AUTHORIZED_COLLECTION";
        public const string VerifySource = "VERIFY_SOURCE";
        public const string SecurityAudit = "SECURITY_AUDIT";
        public const string ProtectProgram = "PROTECT_PROGRAM";
        public const string ContainCompromise = "CONTAIN_COMPROMISE";
        public const string AssessVisit = "ASSESS_VISIT";
        public const string CoordinateProtection = "COORDINATE_PROTECTION";
        public const string Reassess = "REASSESS";
        public const string ContinuePublicChannel = "CONTINUE_PUBLIC_CHANNEL";
        public const string DiscloseIncident = "DISCLOSE_INCIDENT";
        public const string AttributionCorrection = "ATTRIBUTION_CORRECTION";
        public const string RequestPublicAudit = "REQUEST_PUBLIC_AUDIT";
        public const string CancelOperation = "CANCEL_OPERATION";
        public const string AdvanceMonth = "ADVANCE_MONTH";
        public const string PostponeVisit = "POSTPONE_VISIT";
        public const string ReturnHome = "RETURN_HOME";
        public const string DeferLegalRequest = "DEFER_LEGAL_REQUEST";
    }

    public static class OperationStates
    {
        public const string Queued = "QUEUED";
        public const string Active = "ACTIVE";
        public const string Resolving = "RESOLVING";
        public const string Success = "SUCCESS";
        public const string Partial = "PARTIAL";
        public const string NoResult = "NO_RESULT";
        public const string Compromised = "COMPROMISED";
        public const string Cancelled = "CANCELLED";
    }

    public static class DossierStatuses
    {
        public const string Current = "CURRENT";
        public const string Stale = "STALE";
        public const string Contested = "CONTESTED";
    }

    public static class EvidenceStates
    {
        public const string Unverified = "UNVERIFIED";
        public const string Indicated = "INDICATED";
        public const string Corroborated = "CORROBORATED";
        public const string Reviewed = "REVIEWED";
    }

    public static class DisclosureStates
    {
        public const string Private = "PRIVATE";
        public const string HostNotified = "HOST_NOTIFIED";
        public const string Public = "PUBLIC";
    }

    [Serializable]
    public sealed class ProgramProtectionState
    {
        public string domain;
        public int expiresMonth;
        public int protectionBonus;
    }

    [Serializable]
    public sealed class CountrySecurityState
    {
        public string iso3;
        public string valueStatus = IntelligenceIds.GameValueStatus;
        public int foreignCollection;
        public int analysis;
        public int counterintelligence;
        public int protectiveSecurity;
        public int interagencyCoordination;
        public int legalOversight;
        public int internationalLiaison;
        public int securityPosture;
        public int compromisePressure;
        public List<ProgramProtectionState> programProtection = new List<ProgramProtectionState>();

        public void EnsureLists()
        {
            programProtection = programProtection ?? new List<ProgramProtectionState>();
        }
    }

    // Public output DTO. There is deliberately no trueValue, seed, roll or target Core-state field.
    [Serializable]
    public sealed class IntelProvenance
    {
        public string sourceId;
        public string kind;
        public string classification = "OPEN_ESTIMATE";
        public int month;
        public string operationId;
        public int reliability;
    }

    [Serializable]
    public sealed class Dossier
    {
        public string observerId;
        public string targetId;
        public string domain;
        public int estimateLow;
        public int estimateHigh;
        public int confidence;
        public int coverage;
        public int uncertainty;
        public int lastUpdatedMonth;
        public List<IntelProvenance> sources = new List<IntelProvenance>();
        public string status = DossierStatuses.Current;
        public int revision;

        public void EnsureLists()
        {
            sources = sources ?? new List<IntelProvenance>();
        }
    }

    [Serializable]
    public sealed class OperationResult
    {
        public string operationId;
        public string outcome;
        public int quality;
        public bool exposed;
        public List<string> reasonCodes = new List<string>();
        public int dossierRevision = -1;
        public string incidentId;
        public string coreEffectRequestId;

        public void EnsureLists()
        {
            reasonCodes = reasonCodes ?? new List<string>();
        }
    }

    [Serializable]
    public sealed class IntelOperation
    {
        public string operationId;
        public string commandId;
        public string actorId;
        public string targetId;
        public string domain;
        public string type;
        public string state = OperationStates.Queued;
        public int queuedMonth;
        public int activationMonth;
        public int readyMonth;
        public int costAP;
        public int treasuryReserved;
        public string visitId;
        public string incidentId;
        public string summitId;
        public string legalReviewStatus;
        public string cancellationReason;
        public OperationResult result;

        public bool IsTerminal()
        {
            return state == OperationStates.Success || state == OperationStates.Partial ||
                state == OperationStates.NoResult || state == OperationStates.Compromised ||
                state == OperationStates.Cancelled;
        }
    }

    [Serializable]
    public sealed class Incident
    {
        public string incidentId;
        public string operationId;
        public string ownerId;
        public string domain;
        public string suspectedActorId;
        public string disclosedActorId;
        public int attributionConfidence;
        public string evidenceState = EvidenceStates.Unverified;
        public string disclosure = DisclosureStates.Private;
        public bool containmentAvailable = true;
        public bool contained;
        public bool correctionAvailable;
        public bool correctionApplied;
        public int createdMonth;
        public int containedMonth;
        public string classification = "FICTIONAL_ALT_HISTORY";
    }

    [Serializable]
    public sealed class LegalAdvisory
    {
        public string requestId;
        public int estimateLow = -1;
        public int estimateHigh = -1;
        public List<string> sourceProvenance = new List<string>();
        public int attributionConfidence;
        public string evidenceState = EvidenceStates.Unverified;
        public string postponementRecommendation = "NONE";
        public string bindingLegalEffect = "NONE";
    }

    [Serializable]
    public sealed class VisitSecurityAssessment
    {
        public string visitId;
        public string leaderEntity;
        public string summitId;
        public int securityRiskLow;
        public int securityRiskHigh;
        public int confidence;
        public int coordinationBonus;
        public int assessmentMonth;
        public string legalReviewStatus;
        public string agendaEffect;
        public bool reassessUsed;
        public string bindingLegalEffect = "NONE";
        public LegalAdvisory legalAdvisory = new LegalAdvisory();
    }

    [Serializable]
    public sealed class PublicAuditResult
    {
        public int month;
        public int costAP;
        public int costTreasury;
        public bool randomOutcome;
        public bool aiSafetyVerified = true;
        public bool aiSafetyDebt;
        public bool criticalAiDebt;
        public bool lunarRewardsGranted;
    }

    [Serializable]
    public sealed class CoreIntegerDelta
    {
        public string scope;
        public string targetId;
        public string metric;
        public string otherActorId;
        public int delta;
        public int month;
    }

    [Serializable]
    public sealed class CoreFlagChange
    {
        public string flag;
        public bool value;
    }

    // A request only. IntelligenceEngine never applies it to Core or International.
    [Serializable]
    public sealed class CoreEffectRequest
    {
        public string requestId;
        public string commandId;
        public int revision;
        public int month;
        public List<string> reasonCodes = new List<string>();
        public List<CoreIntegerDelta> deltas = new List<CoreIntegerDelta>();
        public List<CoreFlagChange> flags = new List<CoreFlagChange>();

        public void EnsureLists()
        {
            reasonCodes = reasonCodes ?? new List<string>();
            deltas = deltas ?? new List<CoreIntegerDelta>();
            flags = flags ?? new List<CoreFlagChange>();
        }
    }

    [Serializable]
    public sealed class IntelligenceEventRecord
    {
        public string eventId;
        public string eventType;
        public int month;
        public int revision;
        public string actorId;
        public string entityId;
        public List<string> reasonCodes = new List<string>();
    }

    [Serializable]
    public sealed class PublicChannelUse
    {
        public string actorId;
        public int month;
    }

    [Serializable]
    public sealed class MonthlyEffectAccumulator
    {
        public string actorId;
        public int month;
        public int relations;
        public int influence;
        public int globalTension;
    }

    [Serializable]
    public sealed class ActionResult
    {
        public bool accepted;
        public List<string> reasonCodes = new List<string>();
        public int revision;
        public string processedCommandId;
        public List<string> availableFallbacks = new List<string>();
        public string operationId;
        public IntelOperation operation;
        public List<OperationResult> resolvedOperations = new List<OperationResult>();
        public List<CoreEffectRequest> coreEffects = new List<CoreEffectRequest>();
        public List<IntelligenceEventRecord> events = new List<IntelligenceEventRecord>();
        public PublicAuditResult publicAudit;
        public int availableAP;
        public int treasury;

        public void EnsureLists()
        {
            reasonCodes = reasonCodes ?? new List<string>();
            availableFallbacks = availableFallbacks ?? new List<string>();
            resolvedOperations = resolvedOperations ?? new List<OperationResult>();
            coreEffects = coreEffects ?? new List<CoreEffectRequest>();
            events = events ?? new List<IntelligenceEventRecord>();
        }
    }

    [Serializable]
    public sealed class ProcessedIntelligenceCommand
    {
        public string commandId;
        public ActionResult result;
    }

    [Serializable]
    public sealed class IntelligenceState
    {
        public int schemaVersion = 1;
        public string schema = IntelligenceIds.Schema;
        public string valueStatus = IntelligenceIds.GameValueStatus;
        public string gameId;
        public string playerIso3;
        public int month = 1;
        public int revision;
        public int globalTension = 20;
        public bool isCompleted;
        public bool publicAuditUsed;
        public bool aiSafetyDebt;
        public bool criticalAiDebt;
        public int nextOperationSerial = 1;
        public int nextIncidentSerial = 1;
        public int nextEventSerial = 1;
        public int nextCoreEffectSerial = 1;
        public PublicAuditResult publicAuditResult;
        public List<CountrySecurityState> countries = new List<CountrySecurityState>();
        public List<Dossier> dossiers = new List<Dossier>();
        public List<IntelOperation> operations = new List<IntelOperation>();
        public List<Incident> incidents = new List<Incident>();
        public List<VisitSecurityAssessment> visitAssessments = new List<VisitSecurityAssessment>();
        public List<ProcessedIntelligenceCommand> processedCommands = new List<ProcessedIntelligenceCommand>();
        public List<IntelligenceEventRecord> eventLog = new List<IntelligenceEventRecord>();
        public List<PublicChannelUse> publicChannelUses = new List<PublicChannelUse>();
        public List<MonthlyEffectAccumulator> monthlyEffects = new List<MonthlyEffectAccumulator>();

        public void EnsureLists()
        {
            countries = countries ?? new List<CountrySecurityState>();
            dossiers = dossiers ?? new List<Dossier>();
            operations = operations ?? new List<IntelOperation>();
            incidents = incidents ?? new List<Incident>();
            visitAssessments = visitAssessments ?? new List<VisitSecurityAssessment>();
            processedCommands = processedCommands ?? new List<ProcessedIntelligenceCommand>();
            eventLog = eventLog ?? new List<IntelligenceEventRecord>();
            publicChannelUses = publicChannelUses ?? new List<PublicChannelUse>();
            monthlyEffects = monthlyEffects ?? new List<MonthlyEffectAccumulator>();
        }
    }

    // Adapter-owned shared budget. The engine mutates this object and never keeps a second AP/Treasury pool.
    [Serializable]
    public sealed class IntelligenceBudget
    {
        public int availableAP = IntelligenceIds.MonthlyActionPoints;
        public int treasury;
    }

    // Typed replacement for a JSON payload; commandId is an opaque, stable, caller-generated unique ID.
    [Serializable]
    public sealed class IntelligenceCommand
    {
        public string commandId;
        public string gameId;
        public int month;
        public string actorId;
        public string type;
        public int expectedRevision;
        public string targetId;
        public string domain;
        public string operationId;
        public string incidentId;
        public string visitId;
        public string summitId;
        public string legalReviewStatus;
        public string publicPosition;
        public bool explicitDecision;
        public bool aiSafetyDebt;
        public bool criticalAiDebt;
    }

    [Serializable]
    public sealed class MonthAdvanceCommand
    {
        public string commandId;
        public string gameId;
        public int month;
        public string actorId;
        public int expectedRevision;
    }

    // Trusted simulation-adapter input, never returned by query/planner DTOs.
    [Serializable]
    public sealed class CountryDomainTruth
    {
        public string iso3;
        public string domain;
        public int value;
    }

    [Serializable]
    public sealed class RelationTruth
    {
        public string actorId;
        public string targetId;
        public int value;
    }

    [Serializable]
    public sealed class VisitPlanSnapshot
    {
        public string visitId;
        public string leaderEntity;
        public string homeState;
        public string hostState;
        public string summitId;
        public string status;
        public int scheduledMonth;
        public string legalReviewStatus;
    }

    [Serializable]
    public sealed class ResolverSnapshot
    {
        public int globalTension = 20;
        public bool aiSafetyDebt;
        public bool criticalAiDebt;
        public List<CountryDomainTruth> domainValues = new List<CountryDomainTruth>();
        public List<RelationTruth> relations = new List<RelationTruth>();
        public List<string> publicDisputePairs = new List<string>();
        public List<VisitPlanSnapshot> visits = new List<VisitPlanSnapshot>();

        public void EnsureLists()
        {
            domainValues = domainValues ?? new List<CountryDomainTruth>();
            relations = relations ?? new List<RelationTruth>();
            publicDisputePairs = publicDisputePairs ?? new List<string>();
            visits = visits ?? new List<VisitPlanSnapshot>();
        }
    }

    [Serializable]
    public sealed class RiskPreview
    {
        public int exposureLow;
        public int exposureHigh;
        public int compromiseLow;
        public int compromiseHigh;
    }

    [Serializable]
    public sealed class AvailableIntelligenceAction
    {
        public string actionId;
        public int costAP;
        public int costTreasury;
        public int durationMonths;
        public bool available;
        public bool externalPoliticsAction;
        public List<string> domains = new List<string>();
        public List<string> reasonCodes = new List<string>();
        public List<string> availableFallbacks = new List<string>();
        public RiskPreview riskPreview;
    }

    // Explicit AI whitelist: own country, own dossiers/operations/incidents/visits and public context only.
    [Serializable]
    public sealed class PlannerProjection
    {
        public string ownCountryId;
        public int month;
        public int publicGlobalTension;
        public CountrySecurityState ownCountry;
        public List<Dossier> ownDossiers = new List<Dossier>();
        public List<IntelOperation> ownOperations = new List<IntelOperation>();
        public List<Incident> ownIncidents = new List<Incident>();
        public List<VisitSecurityAssessment> ownVisitAssessments = new List<VisitSecurityAssessment>();
        public List<string> publicSafeChoices = new List<string>();
    }
}
