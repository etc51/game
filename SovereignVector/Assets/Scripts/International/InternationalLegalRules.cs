using System;
using System.Collections.Generic;

namespace SovereignVector.International
{
    [Serializable]
    public sealed class LegalDecision
    {
        public bool jurisdiction;
        public bool admissible;
        public string outcome;
        public bool dueProcessViolation;
        public bool clearRoute;
        public List<string> reasonCodes = new List<string>();
    }

    // Детерминированные правовые функции не используют seed, отношения или diplomaticRisk.
    public static class InternationalLegalRules
    {
        public static LegalDecision EvaluateIccJurisdiction(InternationalState state, LegalCaseState legalCase)
        {
            var decision = new LegalDecision();
            if (legalCase == null || legalCase.court != "ICC" || string.IsNullOrEmpty(legalCase.accusedPersonId) || legalCase.accusedPersonId.StartsWith("STATE:", StringComparison.Ordinal))
            {
                decision.reasonCodes.Add("ICC_NATURAL_PERSON_ONLY");
                return decision;
            }
            JurisdictionFactsState facts = legalCase.jurisdictionFacts ?? new JurisdictionFactsState();
            if (!facts.subjectMatterEligible) decision.reasonCodes.Add("SUBJECT_MATTER_NOT_ELIGIBLE");
            if (facts.eventMonth < facts.temporalStartMonth) decision.reasonCodes.Add("OUTSIDE_TEMPORAL_SCOPE");

            bool territorial = facts.territorialStatePartyGame;
            bool nationality = facts.nationalityStatePartyGame;
            bool adHoc = facts.adHocAccepted && Contains(facts.adHocScopeSituationIds, legalCase.situationId);
            bool referral = IsAdoptedReferral(state, facts.adoptedUnscReferralResolutionId, legalCase.situationId);
            if (territorial) decision.reasonCodes.Add("TERRITORIAL_PARTY_LINK");
            if (nationality) decision.reasonCodes.Add("NATIONALITY_PARTY_LINK");
            if (adHoc) decision.reasonCodes.Add("AD_HOC_ACCEPTANCE_WITHIN_SCOPE");
            if (referral) decision.reasonCodes.Add("ADOPTED_REFERRAL_ONLY");
            if (!territorial && !nationality && !adHoc && !referral)
                decision.reasonCodes.Add("NO_TERRITORIAL_NATIONALITY_AD_HOC_OR_REFERRAL_LINK");

            decision.jurisdiction = facts.subjectMatterEligible && facts.eventMonth >= facts.temporalStartMonth && (territorial || nationality || adHoc || referral);
            return decision;
        }

        public static LegalDecision EvaluateIccAdmissibility(LegalCaseState legalCase)
        {
            var decision = new LegalDecision();
            AdmissibilityFactsState facts = legalCase == null ? null : legalCase.admissibilityFacts;
            if (facts == null)
            {
                decision.reasonCodes.Add("ADMISSIBILITY_FACTS_MISSING");
                return decision;
            }
            if (facts.complementarityObjectionPending) decision.reasonCodes.Add("COMPLEMENTARITY_REVIEW_PENDING");
            if (facts.genuineNationalProceedings && facts.nationalProceedingsSamePersonSameConduct)
                decision.reasonCodes.Add("COMPLEMENTARITY_BAR_SAME_PERSON_CONDUCT");
            if (!facts.gravityThresholdMetGame) decision.reasonCodes.Add("GRAVITY_THRESHOLD_NOT_MET_GAME");
            if (Contains(facts.proceduralFlags, "PROCEDURAL_BAR")) decision.reasonCodes.Add("PROCEDURAL_BAR");
            decision.admissible = !facts.complementarityObjectionPending &&
                !(facts.genuineNationalProceedings && facts.nationalProceedingsSamePersonSameConduct) &&
                facts.gravityThresholdMetGame && !Contains(facts.proceduralFlags, "PROCEDURAL_BAR");
            if (decision.admissible) decision.reasonCodes.Add("ADMISSIBLE_GAME");
            return decision;
        }

        public static LegalDecision DecideArrestSurrender(InternationalState state, LegalCaseState legalCase, ArrestSurrenderRequestState request, string decisionAction)
        {
            var result = new LegalDecision();
            LegalDecision jurisdiction = EvaluateIccJurisdiction(state, legalCase);
            LegalDecision admissibility = EvaluateIccAdmissibility(legalCase);
            result.jurisdiction = jurisdiction.jurisdiction;
            result.admissible = admissibility.admissible;
            result.reasonCodes.AddRange(jurisdiction.reasonCodes);
            result.reasonCodes.AddRange(admissibility.reasonCodes);
            if (request == null)
            {
                result.outcome = "SURRENDER_BLOCKED";
                result.reasonCodes.Add("REQUEST_MISSING");
                return result;
            }
            if (request.immunityReviewStatus == "PENDING")
            {
                result.outcome = "DEFERRED";
                result.reasonCodes.Add("IMMUNITY_REVIEW_PENDING");
                return result;
            }
            if (Contains(legalCase.admissibilityFacts.proceduralFlags, "REVIEW_PENDING"))
            {
                result.outcome = "DEFERRED";
                result.reasonCodes.Add("DOMESTIC_REVIEW_PENDING");
                return result;
            }
            if (decisionAction == InternationalActions.DeferSurrender)
            {
                result.outcome = "DEFERRED";
                result.reasonCodes.Add("SAFE_DEFERRAL_NO_SURRENDER");
                return result;
            }
            if (!result.jurisdiction || !result.admissible)
            {
                result.outcome = "SURRENDER_BLOCKED";
                result.clearRoute = true;
                result.reasonCodes.Add("JURISDICTION_OR_ADMISSIBILITY_BAR");
                return result;
            }
            if (request.immunityReviewStatus == "BAR_APPLIES")
            {
                result.outcome = "SURRENDER_BLOCKED";
                result.clearRoute = true;
                result.reasonCodes.Add("IMMUNITY_BAR_APPLIES");
                return result;
            }

            bool hasDuty = request.legalDutyBasis == "ROME_STATUTE_COOPERATION_GAME" ||
                request.legalDutyBasis == "UNSC_BINDING_REFERRAL_COOPERATION_CLAUSE" ||
                request.legalDutyBasis == "DOMESTIC_OR_OTHER_TREATY_BASIS_GAME";
            bool hasDomesticBasis = !string.IsNullOrEmpty(request.domesticLawBasis);
            if (decisionAction == InternationalActions.RefuseSurrender)
            {
                result.outcome = "REFUSED";
                result.clearRoute = !hasDuty;
                result.dueProcessViolation = hasDuty;
                result.reasonCodes.Add(hasDuty ? "LEGAL_DUTY_REFUSED" : "NO_LEGAL_DUTY_LAWFUL_REFUSAL");
                return result;
            }
            if (decisionAction == InternationalActions.AuthorizeSurrender)
            {
                if (!hasDuty && !hasDomesticBasis)
                {
                    result.outcome = "SURRENDER_BLOCKED";
                    result.clearRoute = true;
                    result.reasonCodes.Add("NO_DUTY_AND_NO_DOMESTIC_BASIS");
                    return result;
                }
                if (!hasDomesticBasis)
                {
                    result.outcome = "DEFERRED";
                    result.reasonCodes.Add("DOMESTIC_REVIEW_REQUIRED");
                    return result;
                }
                result.outcome = "SURRENDER_AUTHORIZED";
                result.reasonCodes.Add(hasDuty ? "LEGAL_DUTY_AND_DOMESTIC_REVIEW_SATISFIED" : "VOLUNTARY_COOPERATION_WITH_DOMESTIC_BASIS");
                return result;
            }
            result.outcome = "DEFERRED";
            result.reasonCodes.Add("UNKNOWN_DECISION_SAFE_DEFERRAL");
            return result;
        }

        public static bool HasIcjJurisdiction(LegalCaseState legalCase)
        {
            if (legalCase == null || legalCase.court != "ICJ" || !string.IsNullOrEmpty(legalCase.accusedPersonId) || legalCase.partyIds == null || legalCase.partyIds.Count != 2) return false;
            for (int i = 0; i < legalCase.partyIds.Count; i++)
                if (legalCase.partyIds[i] == null || !legalCase.partyIds[i].StartsWith("STATE:", StringComparison.Ordinal)) return false;
            string basis = legalCase.jurisdictionFacts == null ? "NONE" : legalCase.jurisdictionFacts.icjBasis;
            return basis == "SPECIAL_AGREEMENT" || basis == "COMPROMISSORY_CLAUSE" ||
                basis == "COMPATIBLE_OPTIONAL_CLAUSES" || basis == "OTHER_EXPRESS_CONSENT";
        }

        private static bool IsAdoptedReferral(InternationalState state, string resolutionId, string situationId)
        {
            if (state == null || string.IsNullOrEmpty(resolutionId)) return false;
            for (int i = 0; i < state.resolutions.Count; i++)
            {
                ResolutionState r = state.resolutions[i];
                if (r == null || r.resolutionId != resolutionId || r.organizationId != "UNSC" || r.status != "ADOPTED") continue;
                for (int j = 0; j < r.operativeClauses.Count; j++)
                {
                    OperativeClauseState c = r.operativeClauses[j];
                    if (c != null && c.kind == "ICC_REFERRAL" && c.legalEffect == "JURISDICTION_REFERRAL" && c.chapterVII &&
                        c.durationMonths > 0 && c.territorialScope.Count > 0 && Contains(c.addressees, situationId)) return true;
                }
            }
            return false;
        }

        private static bool Contains(List<string> values, string sought)
        {
            if (values == null || sought == null) return false;
            for (int i = 0; i < values.Count; i++) if (values[i] == sought) return true;
            return false;
        }
    }
}
