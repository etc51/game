using System;
using System.Collections.Generic;

namespace SovereignVector.Honors
{
    // Модуль описывает только вымышленных людей и события альтернативной истории.
    // Все DTO совместимы с Unity JsonUtility через публичные поля.
    public static class HonorsDecisions
    {
        public const string Award = "award";
        public const string Defer = "defer";
        public const string Verify = "verify";
        public const string Reject = "reject";
    }

    public static class HonorsCaseStatuses
    {
        public const string Pending = "pending";
        public const string Deferred = "deferred";
        public const string Verification = "verification";
        public const string Awarded = "awarded";
        public const string Rejected = "rejected";
    }

    public static class HonorsCriterionStatuses
    {
        public const string Met = "met";
        public const string Unmet = "unmet";
        public const string Unverified = "unverified";
    }

    public static class HonorsCriteria
    {
        public const string FictionalContext = "fictional-context";
        public const string VoluntaryConsciousRisk = "voluntary-conscious-risk";
        public const string ProtectivePurpose = "protective-purpose";
        public const string ConcreteResult = "concrete-result";
        public const string RightsCompliance = "rights-compliance";
        public const string IndependentCorroboration = "independent-corroboration";
    }

    public static class HonorsCategories
    {
        public const string War = "war";
        public const string Disaster = "disaster";
        public const string Intelligence = "intelligence";
        public const string Moon = "moon";
    }

    public static class HonorsOutcomes
    {
        public const string Rescue = "rescue";
        public const string Protection = "protection";
        public const string CatastrophePrevention = "catastrophe-prevention";
        public const string CrewPreservation = "crew-preservation";
        public const string SciencePreservation = "science-preservation";
    }

    public static class HonorsRightsStatuses
    {
        public const string NotReviewed = "not-reviewed";
        public const string AllegedUnresolved = "alleged-unresolved";
        public const string Cleared = "cleared";
        public const string ConfirmedViolation = "confirmed-violation";
    }

    [Serializable]
    public sealed class HonorsEvidence
    {
        public string EvidenceId;
        public string SourceId;
        public string SourceKind;
        public string Summary;
        public bool IsIndependent;
        public bool IsVerified;
        public List<string> SupportsCriterionIds = new List<string>();
    }

    [Serializable]
    public sealed class HeroicActNomination
    {
        public string ActId;
        public string SourceEventId;
        public string Category;
        public string Title;
        public string Summary;
        public int OccurredMonth;

        public string PersonId;
        public string PersonDisplayName;
        public bool IsFictionalPerson;
        public bool IsFictionalAct;
        public bool IsLiving = true;

        public bool Voluntary;
        public bool UnderstoodRisk;
        public bool AcceptedPersonalRisk;
        public bool SafeAlternativeWasAvailable;
        public string RiskSummary;

        public bool ProtectivePurpose;
        public bool AggressionOnly;
        public string OutcomeKind;
        public int BeneficiaryCount;
        public int PreventedSeverity;
        public string MissionId;
        public int PreservedScienceUnitCount;
        public string ResultReferenceId;
        public string ResultSummary;

        public string RightsReviewStatus = HonorsRightsStatuses.NotReviewed;
        public List<HonorsEvidence> Evidence = new List<HonorsEvidence>();
    }

    [Serializable]
    public sealed class CriterionAssessment
    {
        public string CriterionId;
        public string Status;
        public string Explanation;
        public List<string> EvidenceIds = new List<string>();
    }

    [Serializable]
    public sealed class HonorsEvaluation
    {
        public string CaseId;
        public bool IsEligible;
        public string RecommendedDecision;
        public string DisqualificationCode;
        public List<CriterionAssessment> Criteria = new List<CriterionAssessment>();

        public CriterionAssessment FindCriterion(string criterionId)
        {
            for (int i = 0; i < Criteria.Count; i++)
            {
                if (Criteria[i].CriterionId == criterionId)
                    return Criteria[i];
            }
            return null;
        }
    }

    [Serializable]
    public sealed class HonorsEffectDelta
    {
        public int PublicConsent;
        public int Legitimacy;
        public int ResearchSpace;
        public int InternationalTrust;

        public bool IsZero()
        {
            return PublicConsent == 0 && Legitimacy == 0 && ResearchSpace == 0 && InternationalTrust == 0;
        }
    }

    [Serializable]
    public sealed class HeroicActCase
    {
        public string CaseId;
        public string Status = HonorsCaseStatuses.Pending;
        public int SubmittedMonth;
        public HeroicActNomination Nomination;
        public string AwardId;
        public string AwardCitation;
    }

    [Serializable]
    public sealed class HonorsDecisionRecord
    {
        public string ActionId;
        public string CaseId;
        public string Decision;
        public string AwardId;
        public int Month;
        public string Rationale;
        public string RepetitionClass = "not-applicable";
        public HonorsEffectDelta Effects = new HonorsEffectDelta();
        public HonorsEvaluation Evaluation;
    }

    [Serializable]
    public sealed class HonorsAwardDefinition
    {
        public string Id;
        public string Title;
        public int Rank;
        public int MaxPerCampaign;
        public List<string> AllowedCategories = new List<string>();
        public List<string> AllowedOutcomes = new List<string>();
        public HonorsEffectDelta BaseEffects = new HonorsEffectDelta();
    }

    [Serializable]
    public sealed class HonorsState
    {
        public const int CurrentSaveVersion = 1;
        public const string CurrentModelVersion = "1.0.0";

        public int SaveVersion = CurrentSaveVersion;
        public string ModelVersion = CurrentModelVersion;
        public string CountryIso3;
        public int CurrentMonth = 1;
        public int NextCaseSequence = 1;
        public int NextActionSequence = 1;
        public List<HeroicActCase> Cases = new List<HeroicActCase>();
        public List<HonorsDecisionRecord> Decisions = new List<HonorsDecisionRecord>();

        // Накопленные ограниченные модификаторы. Адаптер кампании применяет
        // именно DecisionRecord.Effects один раз, а не читает эти поля как дельту.
        public int PublicConsentModifier;
        public int LegitimacyModifier;
        public int ResearchSpaceModifier;
        public int InternationalTrustModifier;

        public void ClampModifiers()
        {
            PublicConsentModifier = Clamp(PublicConsentModifier);
            LegitimacyModifier = Clamp(LegitimacyModifier);
            ResearchSpaceModifier = Clamp(ResearchSpaceModifier);
            InternationalTrustModifier = Clamp(InternationalTrustModifier);
        }

        private static int Clamp(int value)
        {
            return value < -20 ? -20 : (value > 20 ? 20 : value);
        }
    }
}
