using System;
using System.Collections.Generic;

namespace SovereignVector.International
{
    // Все значения, роли и персоны в этом модуле относятся только к GAME-сценарию.
    public static class InternationalIds
    {
        public const string GameValueStatus = "GAME";
        public const string RUS = "RUS";
        public const string USA = "USA";
        public const string CHN = "CHN";
        public const string IND = "IND";
        public const string DEU = "DEU";
        public const string FRA = "FRA";
        public const string BRA = "BRA";
        public const string JPN = "JPN";

        public static readonly string[] Countries = { RUS, USA, CHN, IND, DEU, FRA, BRA, JPN };
        public static readonly string[] Organizations =
        {
            "UNGA", "UNSC", "ICJ", "ICC", "G7", "G20", "BRICS", "IMF",
            "WORLD_BANK", "WTO", "EU", "NATO", "ASEAN", "AU", "OPEC"
        };
    }

    public static class InternationalActions
    {
        public const string ProposeResolution = "PROPOSE_RESOLUTION";
        public const string VoteYes = "VOTE_YES";
        public const string VoteNo = "VOTE_NO";
        public const string VoteAbstain = "VOTE_ABSTAIN";
        public const string VetoResolution = "VETO_RESOLUTION";
        public const string EnactSanctions = "ENACT_SANCTIONS";
        public const string ReviewSanctions = "REVIEW_SANCTIONS";
        public const string FormCoalition = "FORM_COALITION";
        public const string RequestAssistance = "REQUEST_ASSISTANCE";
        public const string NegotiateAssistance = "NEGOTIATE_ASSISTANCE";
        public const string InitiateTradeDispute = "INITIATE_TRADE_DISPUTE";
        public const string AdvanceTradeDispute = "ADVANCE_TRADE_DISPUTE";
        public const string IssueSummitInvitation = "ISSUE_SUMMIT_INVITATION";
        public const string AcceptInvitation = "ACCEPT_INVITATION";
        public const string RefuseInvitation = "REFUSE_INVITATION";
        public const string PostponeInvitation = "POSTPONE_INVITATION";
        public const string PlanVisit = "PLAN_VISIT";
        public const string AcceptVisit = "ACCEPT_VISIT";
        public const string RefuseVisit = "REFUSE_VISIT";
        public const string PostponeVisit = "POSTPONE_VISIT";
        public const string CancelVisit = "CANCEL_VISIT";
        public const string RerouteVisit = "REROUTE_VISIT";
        public const string RequestIccWarrant = "REQUEST_ICC_WARRANT";
        public const string ChallengeIccAdmissibility = "CHALLENGE_ICC_ADMISSIBILITY";
        public const string RequestArrestSurrender = "REQUEST_ARREST_SURRENDER";
        public const string AuthorizeSurrender = "AUTHORIZE_SURRENDER";
        public const string RefuseSurrender = "REFUSE_SURRENDER";
        public const string DeferSurrender = "DEFER_SURRENDER";
        public const string FileIcjCase = "FILE_ICJ_CASE";
        public const string RequestIcjProvisionalMeasures = "REQUEST_ICJ_PROVISIONAL_MEASURES";
        public const string ComplyIcj = "COMPLY_ICJ";
        public const string ClarifyIcj = "CLARIFY_ICJ";
        public const string NoncomplyIcj = "NONCOMPLY_ICJ";
        public const string ReferIcjUnsc = "REFER_ICJ_UNSC";
        public const string DiplomaticNote = "DIPLOMATIC_NOTE";
        public const string AdvanceMonth = "ADVANCE_MONTH";
    }

    [Serializable]
    public sealed class CountryState
    {
        public string countryCode;
        public string leaderId;
        public List<OrgAccessState> orgAccess = new List<OrgAccessState>();
        public int legitimacyDomestic;
        public int legitimacyInternational;
        public List<MetricState> relations = new List<MetricState>();
        public List<MetricState> trade = new List<MetricState>();
        public int diplomaticRisk;
        public int politicalCapital;
        public int reserveStress;
        public int legalExposure;
        public int treasury;
    }

    [Serializable]
    public sealed class OrgAccessState
    {
        public string organizationId;
        public string role;
    }

    [Serializable]
    public sealed class MetricState
    {
        public string targetId;
        public int value;
    }

    [Serializable]
    public sealed class OrgState
    {
        public string organizationId;
        public string status = "AVAILABLE";
        public List<string> eligibleVoterIds = new List<string>();
        public string chairId;
        public bool secretariatAvailable = true;
        public List<string> activeAgendaIds = new List<string>();
    }

    [Serializable]
    public sealed class CrisisState
    {
        public string crisisId;
        public string title;
        public string description;
        public int startMonth;
        public int endMonth;
        public string status = "SCHEDULED";
    }

    [Serializable]
    public sealed class ResolutionState
    {
        public string resolutionId;
        public string organizationId;
        public string title;
        public string status;
        public List<string> sponsorIds = new List<string>();
        public List<OperativeClauseState> operativeClauses = new List<OperativeClauseState>();
        public List<VotePositionState> positions = new List<VotePositionState>();
        public List<string> vetoedBy = new List<string>();
        public int votingMonth;
        public int apPaid;
        public List<string> implementationActionIds = new List<string>();
    }

    [Serializable]
    public sealed class OperativeClauseState
    {
        public string clauseId;
        public string kind;
        public string legalEffect;
        public bool chapterVII;
        public List<string> addressees = new List<string>();
        public List<string> territorialScope = new List<string>();
        public int durationMonths;
        public string textKey;
    }

    [Serializable]
    public sealed class VotePositionState
    {
        public string countryCode;
        public string position;
        public int support;
        public bool locked;
    }

    [Serializable]
    public sealed class CoalitionState
    {
        public string coalitionId;
        public string purpose;
        public List<string> memberIds = new List<string>();
        public int minimumSize = 1;
        public List<string> commitments = new List<string>();
        public int expiresMonth;
        public List<string> contradictionFlags = new List<string>();
    }

    [Serializable]
    public sealed class SanctionsState
    {
        public string sanctionsId;
        public string legalBasis;
        public string sourceResolutionId;
        public List<string> confirmedParticipants = new List<string>();
        public List<string> targetIds = new List<string>();
        public List<string> measures = new List<string>();
        public string scope;
        public List<string> exemptions = new List<string>();
        public int reviewMonth;
        public string status;
    }

    [Serializable]
    public sealed class AssistanceState
    {
        public string assistanceId;
        public string providerType;
        public List<string> providerIds = new List<string>();
        public string recipientId;
        public string status;
        public int paidTranches;
        public int totalTranches;
        public List<string> conditions = new List<string>();
        public List<string> explicitConcessions = new List<string>();
        public int nextTrancheMonth;
    }

    [Serializable]
    public sealed class TradeDisputeState
    {
        public string disputeId;
        public string complainantId;
        public string respondentId;
        public List<string> measureIds = new List<string>();
        public string status;
        public int consultationDeadlineMonth;
        public List<string> reportReasonCodes = new List<string>();
        public List<string> complianceActionIds = new List<string>();
    }

    [Serializable]
    public sealed class SummitInvitationState
    {
        public string invitationId;
        public string organizationId;
        public string hostId;
        public string inviteeId;
        public string role;
        public List<string> agendaIds = new List<string>();
        public int summitMonth;
        public string status;
        public int postponementsUsed;
        public bool outcomeRecorded;
    }

    [Serializable]
    public sealed class VisitPlanState
    {
        public string visitId;
        public string travelerId;
        public string homeState;
        public string hostState;
        public List<string> purposeAgendaIds = new List<string>();
        public List<RouteLegState> routeLegs = new List<RouteLegState>();
        public string status;
        public int scheduledMonth;
        public int postponementsUsed;
        public int diplomaticRisk;
        public string currentRouteLegId;
    }

    [Serializable]
    public sealed class RouteLegState
    {
        public string routeLegId;
        public int sequence;
        public string kind;
        public string fromState;
        public string toState;
        public string responsibleState;
        public string entryConsent;
        public string legalReviewStatus;
        public string outcome;
        public List<string> alternativeRouteLegIds = new List<string>();
    }

    [Serializable]
    public sealed class LegalCaseState
    {
        public string caseId;
        public string court;
        public bool fictional = true;
        public List<string> partyIds = new List<string>();
        public string accusedPersonId;
        public string situationId;
        public JurisdictionFactsState jurisdictionFacts = new JurisdictionFactsState();
        public AdmissibilityFactsState admissibilityFacts = new AdmissibilityFactsState();
        public string status;
        public List<string> warrantIds = new List<string>();
        public List<string> reasonCodes = new List<string>();
        public int nextDeadlineMonth;
        public int filedMonth;
        public bool provisionalMeasuresGranted;
        public bool dueProcessViolated;
    }

    [Serializable]
    public sealed class JurisdictionFactsState
    {
        public bool subjectMatterEligible;
        public int eventMonth;
        public int temporalStartMonth = 1;
        public string territorialState;
        public bool territorialStatePartyGame;
        public string suspectNationalityState;
        public bool nationalityStatePartyGame;
        public bool adHocAccepted;
        public List<string> adHocScopeSituationIds = new List<string>();
        public string adoptedUnscReferralResolutionId;
        public string icjBasis = "NONE";
    }

    [Serializable]
    public sealed class AdmissibilityFactsState
    {
        public bool genuineNationalProceedings;
        public bool nationalProceedingsSamePersonSameConduct;
        public bool complementarityObjectionPending;
        public bool gravityThresholdMetGame = true;
        public List<string> proceduralFlags = new List<string>();
    }

    [Serializable]
    public sealed class ArrestSurrenderRequestState
    {
        public string requestId;
        public string warrantId;
        public string caseId;
        public string requestedState;
        public string legalDutyBasis;
        public string targetPersonId;
        public int allegedConductStartMonth;
        public int allegedConductEndMonth;
        public string routeLegId;
        public string domesticLawBasis;
        public string immunityReviewStatus;
        public string status;
        public List<string> reasonCodes = new List<string>();
    }

    [Serializable]
    public sealed class MandatoryResponseState
    {
        public string responseId;
        public string kind;
        public string targetId;
        public int dueMonth;
        public string timeoutActionId;
        public bool resolved;
    }

    [Serializable]
    public sealed class EventRecord
    {
        public string eventId;
        public string eventType;
        public int month;
        public string actorId;
        public string payload;
        public List<string> causeEventIds = new List<string>();
        public List<string> reasonCodes = new List<string>();
    }

    [Serializable]
    public sealed class Consequence
    {
        public string consequenceId;
        public string sourceEventId;
        public string targetId;
        public string metric;
        public int delta;
        public int startMonth;
        public int durationMonths;
        public string reasonCode;
        public string explanation;
    }

    [Serializable]
    public sealed class GameplayEffect
    {
        public string targetId;
        public string recipientId;
        public string description;
        public int DeltaTreasury;
        public int DeltaLegitimacyDomestic;
        public int DeltaLegitimacyInternational;
        public int DeltaRelations;
        public int DeltaTrade;
        public int DeltaDiplomaticRisk;
        public int DeltaPoliticalCapital;
        public int DeltaReserveStress;
        public int DeltaLegalExposure;
    }

    [Serializable]
    public sealed class ActionResult
    {
        public bool accepted;
        public string code;
        public string title;
        public string description;
        public string subjectId;
        public List<EventRecord> events = new List<EventRecord>();
        public List<Consequence> consequences = new List<Consequence>();
        public List<GameplayEffect> effects = new List<GameplayEffect>();
        public int nextRevision;
        public List<string> availableFallbacks = new List<string>();
    }

    [Serializable]
    public sealed class ProcessedCommandState
    {
        public string commandId;
        public ActionResult result;
    }

    [Serializable]
    public sealed class CommandEnvelope
    {
        public string commandId;
        public string gameId;
        public int month;
        public string actorId;
        public string type;
        public string payload;
        public int expectedRevision;
    }

    [Serializable]
    public sealed class MonthlyDeltaState
    {
        public string key;
        public int applied;
    }

    [Serializable]
    public sealed class ObjectiveState
    {
        public string objectiveId;
        public bool completed;
    }

    [Serializable]
    public sealed class InternationalState
    {
        public int schemaVersion = 1;
        public string valueStatus = InternationalIds.GameValueStatus;
        public string gameId;
        public int seed;
        public int month = 1;
        public int revision;
        public string selectedCountry;
        public int actionPointsRemaining = 3;
        public bool isCompleted;
        public int completedObjectives;
        public bool victory;
        public bool hadMultipleTradeSeverances;
        public int nextEventSerial = 1;
        public int nextEntitySerial = 1;
        public int nextCommandSerial = 1;
        public int lastLegalCaseCreatedMonth;
        public List<CountryState> countries = new List<CountryState>();
        public List<OrgState> organizations = new List<OrgState>();
        public List<CrisisState> crises = new List<CrisisState>();
        public List<ResolutionState> resolutions = new List<ResolutionState>();
        public List<CoalitionState> coalitions = new List<CoalitionState>();
        public List<SanctionsState> sanctions = new List<SanctionsState>();
        public List<AssistanceState> assistance = new List<AssistanceState>();
        public List<TradeDisputeState> tradeDisputes = new List<TradeDisputeState>();
        public List<SummitInvitationState> invitations = new List<SummitInvitationState>();
        public List<VisitPlanState> visits = new List<VisitPlanState>();
        public List<LegalCaseState> legalCases = new List<LegalCaseState>();
        public List<ArrestSurrenderRequestState> arrestSurrenderRequests = new List<ArrestSurrenderRequestState>();
        public List<MandatoryResponseState> mandatoryResponses = new List<MandatoryResponseState>();
        public List<Consequence> pendingConsequences = new List<Consequence>();
        public List<ProcessedCommandState> processedCommands = new List<ProcessedCommandState>();
        public List<EventRecord> eventLog = new List<EventRecord>();
        public List<MonthlyDeltaState> monthlyDeltas = new List<MonthlyDeltaState>();
        public List<ObjectiveState> objectives = new List<ObjectiveState>();

        public void EnsureLists()
        {
            countries = countries ?? new List<CountryState>();
            organizations = organizations ?? new List<OrgState>();
            crises = crises ?? new List<CrisisState>();
            resolutions = resolutions ?? new List<ResolutionState>();
            coalitions = coalitions ?? new List<CoalitionState>();
            sanctions = sanctions ?? new List<SanctionsState>();
            assistance = assistance ?? new List<AssistanceState>();
            tradeDisputes = tradeDisputes ?? new List<TradeDisputeState>();
            invitations = invitations ?? new List<SummitInvitationState>();
            visits = visits ?? new List<VisitPlanState>();
            legalCases = legalCases ?? new List<LegalCaseState>();
            arrestSurrenderRequests = arrestSurrenderRequests ?? new List<ArrestSurrenderRequestState>();
            mandatoryResponses = mandatoryResponses ?? new List<MandatoryResponseState>();
            pendingConsequences = pendingConsequences ?? new List<Consequence>();
            processedCommands = processedCommands ?? new List<ProcessedCommandState>();
            eventLog = eventLog ?? new List<EventRecord>();
            monthlyDeltas = monthlyDeltas ?? new List<MonthlyDeltaState>();
            objectives = objectives ?? new List<ObjectiveState>();
        }
    }

    [Serializable]
    public sealed class OrganizationDto
    {
        public string organizationId;
        public string Title;
        public string Description;
        public string valueStatus;
        public string status;
        public string accessRole;
        public bool isMember;
        public bool canVote;
        public int eligibleVoterCount;
    }

    [Serializable]
    public sealed class AvailableActionDto
    {
        public string actionId;
        public string targetId;
        public string Title;
        public string Description;
        public int costAp;
        public bool mandatory;
    }
}
