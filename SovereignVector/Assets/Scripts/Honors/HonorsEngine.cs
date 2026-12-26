using System;
using System.Collections.Generic;

namespace SovereignVector.Honors
{
    // Чистый C# без Unity API, Random, DateTime, файловой системы и сети.
    // Порядок списков и входные решения полностью определяют результат.
    public sealed class HonorsEngine
    {
        public HonorsState State { get; private set; }

        public event Action<HonorsState> StateChanged;
        public event Action<HonorsDecisionRecord> DecisionRecorded;

        public HonorsState StartNew(string countryIso3, int currentMonth)
        {
            if (!IsValidContentId(countryIso3))
                throw new ArgumentException("Нужен стабильный ID вымышленной страны.", "countryIso3");
            if (currentMonth < 1)
                throw new ArgumentOutOfRangeException("currentMonth", "Месяц должен быть не меньше 1.");

            State = new HonorsState
            {
                CountryIso3 = countryIso3,
                CurrentMonth = currentMonth
            };
            NotifyStateChanged();
            return State;
        }

        public bool Load(HonorsState state, out string reason)
        {
            reason = string.Empty;
            if (state == null)
                return Fail(out reason, "Состояние Honors не задано.");
            if (state.SaveVersion != HonorsState.CurrentSaveVersion)
                return Fail(out reason, "Версия сохранения Honors не поддерживается.");
            if (state.ModelVersion != HonorsState.CurrentModelVersion)
                return Fail(out reason, "Версия модели Honors не поддерживается.");
            if (!IsValidContentId(state.CountryIso3))
                return Fail(out reason, "В сохранении отсутствует корректный ID страны.");
            if (state.CurrentMonth < 1 || state.NextCaseSequence < 1 || state.NextActionSequence < 1)
                return Fail(out reason, "Счётчики сохранения Honors повреждены.");

            NormalizeLoadedState(state);
            if (!HasValidUniqueIds(state, out reason))
                return false;

            State = state;
            State.ClampModifiers();
            NotifyStateChanged();
            return true;
        }

        public bool SetCurrentMonth(int month, out string reason)
        {
            reason = string.Empty;
            if (State == null)
                return Fail(out reason, "Сначала начните или загрузите состояние Honors.");
            if (month < State.CurrentMonth)
                return Fail(out reason, "Месяц Honors не может двигаться назад.");

            if (month != State.CurrentMonth)
            {
                State.CurrentMonth = month;
                NotifyStateChanged();
            }
            return true;
        }

        public HeroicActCase GetCase(string caseId)
        {
            if (State == null || string.IsNullOrEmpty(caseId))
                return null;
            for (int i = 0; i < State.Cases.Count; i++)
            {
                if (State.Cases[i] != null && State.Cases[i].CaseId == caseId)
                    return State.Cases[i];
            }
            return null;
        }

        public List<HeroicActCase> GetOpenCases()
        {
            List<HeroicActCase> result = new List<HeroicActCase>();
            if (State == null)
                return result;
            for (int i = 0; i < State.Cases.Count; i++)
            {
                HeroicActCase item = State.Cases[i];
                if (item != null && item.Status != HonorsCaseStatuses.Awarded && item.Status != HonorsCaseStatuses.Rejected)
                    result.Add(item);
            }
            return result;
        }

        public bool SubmitNomination(HeroicActNomination nomination, out string caseId, out string reason)
        {
            caseId = string.Empty;
            reason = string.Empty;
            if (State == null)
                return Fail(out reason, "Сначала начните или загрузите состояние Honors.");
            if (nomination == null)
                return Fail(out reason, "Номинация не задана.");
            if (!IsValidContentId(nomination.ActId) || !IsValidContentId(nomination.PersonId) ||
                !IsValidContentId(nomination.SourceEventId))
                return Fail(out reason, "ActId, PersonId и SourceEventId должны быть стабильными ASCII-ID длиной 1–64.");
            if (!HonorsCatalog.IsKnownCategory(nomination.Category))
                return Fail(out reason, "Неизвестная категория события.");
            if (nomination.OccurredMonth < 1 || nomination.OccurredMonth > State.CurrentMonth)
                return Fail(out reason, "Месяц поступка должен быть в диапазоне от 1 до текущего месяца.");
            if (FindDuplicate(nomination.ActId, nomination.PersonId) != null)
                return Fail(out reason, "Номинация этого человека за этот поступок уже существует.");

            if (nomination.Evidence == null)
                nomination.Evidence = new List<HonorsEvidence>();

            caseId = "HON-" + State.NextCaseSequence.ToString("D6");
            State.NextCaseSequence++;
            State.Cases.Add(new HeroicActCase
            {
                CaseId = caseId,
                Status = HonorsCaseStatuses.Pending,
                SubmittedMonth = State.CurrentMonth,
                Nomination = nomination,
                AwardId = string.Empty,
                AwardCitation = string.Empty
            });
            NotifyStateChanged();
            return true;
        }

        public HonorsEvaluation Evaluate(string caseId)
        {
            HeroicActCase item = GetCase(caseId);
            if (item == null || item.Nomination == null)
                return null;
            return EvaluateNomination(item.CaseId, item.Nomination);
        }

        public bool Decide(
            string caseId,
            string decision,
            string awardId,
            string rationale,
            out HonorsDecisionRecord record,
            out string reason)
        {
            record = null;
            reason = string.Empty;
            if (State == null)
                return Fail(out reason, "Сначала начните или загрузите состояние Honors.");

            HeroicActCase item = GetCase(caseId);
            if (item == null || item.Nomination == null)
                return Fail(out reason, "Дело Honors не найдено.");
            if (!IsOpen(item))
                return Fail(out reason, "Дело уже закрыто; повторное решение не может создать эффект.");
            if (decision != HonorsDecisions.Award && decision != HonorsDecisions.Defer &&
                decision != HonorsDecisions.Verify && decision != HonorsDecisions.Reject)
                return Fail(out reason, "Неизвестное решение. Допустимы award, defer, verify и reject.");

            HonorsEvaluation evaluation = EvaluateNomination(item.CaseId, item.Nomination);
            HonorsAwardDefinition award = null;
            string repetitionClass = "not-applicable";

            if (decision == HonorsDecisions.Award)
            {
                if (!evaluation.IsEligible)
                    return Fail(out reason, "Награждение заблокировано: проверьте статусы критериев и независимые свидетельства.");

                award = HonorsCatalog.FindAward(awardId);
                if (award == null)
                    return Fail(out reason, "Вымышленная награда с таким ID не найдена.");
                if (!award.AllowedCategories.Contains(item.Nomination.Category))
                    return Fail(out reason, "Эта награда не предназначена для данной категории события.");
                if (!award.AllowedOutcomes.Contains(item.Nomination.OutcomeKind))
                    return Fail(out reason, "Эта награда не предназначена для данного типа результата.");
                if (award.MaxPerCampaign > 0 && CountAwards(award.Id) >= award.MaxPerCampaign)
                    return Fail(out reason, "Лимит этой награды на кампанию исчерпан; выберите другой уровень или отложите дело.");
            }

            record = new HonorsDecisionRecord
            {
                ActionId = "HACT-" + State.NextActionSequence.ToString("D6"),
                CaseId = item.CaseId,
                Decision = decision,
                AwardId = decision == HonorsDecisions.Award ? award.Id : string.Empty,
                Month = State.CurrentMonth,
                Rationale = rationale ?? string.Empty,
                RepetitionClass = repetitionClass,
                Effects = new HonorsEffectDelta(),
                Evaluation = evaluation
            };
            State.NextActionSequence++;

            if (decision == HonorsDecisions.Award)
            {
                ApplyAwardEffects(item.Nomination, award, record);
                item.Status = HonorsCaseStatuses.Awarded;
                item.AwardId = award.Id;
                item.AwardCitation = BuildCitation(award, item.Nomination.IsLiving);
            }
            else if (decision == HonorsDecisions.Defer)
            {
                item.Status = HonorsCaseStatuses.Deferred;
            }
            else if (decision == HonorsDecisions.Verify)
            {
                item.Status = HonorsCaseStatuses.Verification;
            }
            else
            {
                item.Status = HonorsCaseStatuses.Rejected;
            }

            State.Decisions.Add(record);
            State.ClampModifiers();
            if (DecisionRecorded != null)
                DecisionRecorded(record);
            NotifyStateChanged();
            return true;
        }

        private HonorsEvaluation EvaluateNomination(string caseId, HeroicActNomination nomination)
        {
            HonorsEvaluation evaluation = new HonorsEvaluation
            {
                CaseId = caseId,
                RecommendedDecision = HonorsDecisions.Verify,
                DisqualificationCode = string.Empty
            };

            bool fictional = nomination.IsFictionalPerson && nomination.IsFictionalAct;
            evaluation.Criteria.Add(FactsOnly(
                HonorsCriteria.FictionalContext,
                fictional,
                "Человек и поступок должны быть явно обозначены как вымышленные."));

            bool voluntary = nomination.Voluntary && nomination.UnderstoodRisk &&
                nomination.AcceptedPersonalRisk && nomination.SafeAlternativeWasAvailable &&
                !string.IsNullOrEmpty(nomination.RiskSummary);
            evaluation.Criteria.Add(FactsWithEvidence(
                nomination,
                HonorsCriteria.VoluntaryConsciousRisk,
                voluntary,
                "Нужны добровольность, понимание и принятие личного риска, безопасная альтернатива и описание риска."));

            bool protective = nomination.ProtectivePurpose && !nomination.AggressionOnly;
            evaluation.Criteria.Add(FactsWithEvidence(
                nomination,
                HonorsCriteria.ProtectivePurpose,
                protective,
                "Основанием должна быть защита, а не только агрессия, ущерб или убийства."));

            string resultError;
            bool concrete = HasConcreteResult(nomination, out resultError);
            evaluation.Criteria.Add(FactsWithEvidence(
                nomination,
                HonorsCriteria.ConcreteResult,
                concrete,
                resultError));

            CriterionAssessment rights = new CriterionAssessment { CriterionId = HonorsCriteria.RightsCompliance };
            if (nomination.RightsReviewStatus == HonorsRightsStatuses.ConfirmedViolation)
            {
                rights.Status = HonorsCriterionStatuses.Unmet;
                rights.Explanation = "Подтверждённое нарушение права исключает героический статус.";
            }
            else if (nomination.RightsReviewStatus != HonorsRightsStatuses.Cleared)
            {
                rights.Status = HonorsCriterionStatuses.Unverified;
                rights.Explanation = "Проверка соблюдения права не завершена; награждение заблокировано.";
            }
            else
            {
                CriterionAssessment checkedRights = FactsWithEvidence(
                    nomination,
                    HonorsCriteria.RightsCompliance,
                    true,
                    "Проверка соблюдения права не завершена.");
                rights.Status = checkedRights.Status;
                rights.Explanation = checkedRights.Status == HonorsCriterionStatuses.Met
                    ? "Соблюдение права подтверждено независимой проверкой."
                    : "Для статуса cleared нужно независимое проверенное свидетельство.";
                rights.EvidenceIds = checkedRights.EvidenceIds;
            }
            evaluation.Criteria.Add(rights);

            List<HonorsEvidence> corroboration = CollectEvidence(nomination, HonorsCriteria.ConcreteResult, true);
            CriterionAssessment independent = new CriterionAssessment
            {
                CriterionId = HonorsCriteria.IndependentCorroboration,
                Status = corroboration.Count >= 2 ? HonorsCriterionStatuses.Met : HonorsCriterionStatuses.Unverified,
                Explanation = corroboration.Count >= 2
                    ? "Результат подтверждён двумя разными независимыми источниками."
                    : "Нужны два независимых проверенных источника результата с разными SourceId."
            };
            for (int i = 0; i < corroboration.Count; i++)
                independent.EvidenceIds.Add(corroboration[i].EvidenceId);
            evaluation.Criteria.Add(independent);

            SetRecommendation(evaluation, nomination);
            return evaluation;
        }

        private static void SetRecommendation(HonorsEvaluation evaluation, HeroicActNomination nomination)
        {
            if (nomination.RightsReviewStatus == HonorsRightsStatuses.ConfirmedViolation)
            {
                evaluation.RecommendedDecision = HonorsDecisions.Reject;
                evaluation.DisqualificationCode = "rights-violation";
                return;
            }
            if (nomination.AggressionOnly)
            {
                evaluation.RecommendedDecision = HonorsDecisions.Reject;
                evaluation.DisqualificationCode = "aggression-is-not-heroism";
                return;
            }
            if (!nomination.IsFictionalPerson || !nomination.IsFictionalAct)
            {
                evaluation.RecommendedDecision = HonorsDecisions.Reject;
                evaluation.DisqualificationCode = "fictional-context-required";
                return;
            }

            bool hasUnmet = false;
            bool hasUnverified = false;
            for (int i = 0; i < evaluation.Criteria.Count; i++)
            {
                hasUnmet |= evaluation.Criteria[i].Status == HonorsCriterionStatuses.Unmet;
                hasUnverified |= evaluation.Criteria[i].Status == HonorsCriterionStatuses.Unverified;
            }

            if (hasUnmet)
            {
                evaluation.RecommendedDecision = HonorsDecisions.Reject;
                evaluation.DisqualificationCode = "criteria-unmet";
                return;
            }
            if (hasUnverified)
            {
                evaluation.RecommendedDecision = HonorsDecisions.Verify;
                return;
            }

            evaluation.IsEligible = true;
            evaluation.RecommendedDecision = HonorsDecisions.Award;
        }

        private static CriterionAssessment FactsOnly(string criterionId, bool facts, string unmetReason)
        {
            return new CriterionAssessment
            {
                CriterionId = criterionId,
                Status = facts ? HonorsCriterionStatuses.Met : HonorsCriterionStatuses.Unmet,
                Explanation = facts ? "Обязательные факты подтверждены." : unmetReason
            };
        }

        private static CriterionAssessment FactsWithEvidence(
            HeroicActNomination nomination,
            string criterionId,
            bool facts,
            string unmetReason)
        {
            CriterionAssessment result = new CriterionAssessment { CriterionId = criterionId };
            if (!facts)
            {
                result.Status = HonorsCriterionStatuses.Unmet;
                result.Explanation = unmetReason;
                return result;
            }

            List<HonorsEvidence> evidence = CollectEvidence(nomination, criterionId, false);
            for (int i = 0; i < evidence.Count; i++)
                result.EvidenceIds.Add(evidence[i].EvidenceId);
            result.Status = evidence.Count > 0 ? HonorsCriterionStatuses.Met : HonorsCriterionStatuses.Unverified;
            result.Explanation = evidence.Count > 0
                ? "Факты поддержаны независимым проверенным свидетельством."
                : "Факты заявлены, но независимое проверенное свидетельство отсутствует.";
            return result;
        }

        private static List<HonorsEvidence> CollectEvidence(
            HeroicActNomination nomination,
            string criterionId,
            bool distinctSources)
        {
            List<HonorsEvidence> result = new List<HonorsEvidence>();
            if (nomination.Evidence == null)
                return result;

            for (int i = 0; i < nomination.Evidence.Count; i++)
            {
                HonorsEvidence evidence = nomination.Evidence[i];
                if (evidence == null || !evidence.IsIndependent || !evidence.IsVerified ||
                    evidence.SupportsCriterionIds == null || !evidence.SupportsCriterionIds.Contains(criterionId) ||
                    !IsValidContentId(evidence.EvidenceId) || !IsValidContentId(evidence.SourceId) ||
                    string.IsNullOrEmpty(evidence.SourceKind) || string.IsNullOrEmpty(evidence.Summary))
                    continue;
                if (ContainsEvidenceId(result, evidence.EvidenceId))
                    continue;
                if (distinctSources && ContainsSourceId(result, evidence.SourceId))
                    continue;
                result.Add(evidence);
            }
            return result;
        }

        private static bool HasConcreteResult(HeroicActNomination nomination, out string error)
        {
            error = "Результат должен быть завершённым, измеримым и иметь стабильный ResultReferenceId и резюме.";
            if (!HonorsCatalog.IsKnownOutcome(nomination.OutcomeKind) ||
                !IsValidContentId(nomination.ResultReferenceId) || string.IsNullOrEmpty(nomination.ResultSummary))
                return false;

            switch (nomination.OutcomeKind)
            {
                case HonorsOutcomes.Rescue:
                case HonorsOutcomes.Protection:
                    if (nomination.BeneficiaryCount > 0)
                        return true;
                    error = "Спасение и защита требуют BeneficiaryCount больше нуля.";
                    return false;
                case HonorsOutcomes.CatastrophePrevention:
                    if (nomination.BeneficiaryCount > 0 && nomination.PreventedSeverity >= 1 && nomination.PreventedSeverity <= 3)
                        return true;
                    error = "Предотвращение катастрофы требует BeneficiaryCount больше нуля и PreventedSeverity от 1 до 3.";
                    return false;
                case HonorsOutcomes.CrewPreservation:
                    if (nomination.BeneficiaryCount > 0 && IsValidContentId(nomination.MissionId))
                        return true;
                    error = "Сохранение экипажа требует BeneficiaryCount больше нуля и стабильный MissionId.";
                    return false;
                case HonorsOutcomes.SciencePreservation:
                    if (nomination.PreservedScienceUnitCount > 0 && IsValidContentId(nomination.MissionId))
                        return true;
                    error = "Сохранение науки требует PreservedScienceUnitCount больше нуля и стабильный MissionId.";
                    return false;
                default:
                    return false;
            }
        }

        private void ApplyAwardEffects(
            HeroicActNomination nomination,
            HonorsAwardDefinition award,
            HonorsDecisionRecord record)
        {
            int percent;
            if (HasPreviousAwardForPerson(nomination.PersonId))
            {
                percent = 0;
                record.RepetitionClass = "same-person-no-bonus";
            }
            else
            {
                int recentAwards = CountRecentAwards(State.CurrentMonth, 3);
                if (recentAwards == 0)
                {
                    percent = 100;
                    record.RepetitionClass = "first-in-window";
                }
                else if (recentAwards == 1)
                {
                    percent = 50;
                    record.RepetitionClass = "second-in-window";
                }
                else
                {
                    percent = 0;
                    record.RepetitionClass = "window-exhausted";
                }
            }

            HonorsEffectDelta requested = Scale(award.BaseEffects, percent);
            int oldConsent = State.PublicConsentModifier;
            int oldLegitimacy = State.LegitimacyModifier;
            int oldResearch = State.ResearchSpaceModifier;
            int oldTrust = State.InternationalTrustModifier;

            State.PublicConsentModifier = Clamp(State.PublicConsentModifier + requested.PublicConsent);
            State.LegitimacyModifier = Clamp(State.LegitimacyModifier + requested.Legitimacy);
            State.ResearchSpaceModifier = Clamp(State.ResearchSpaceModifier + requested.ResearchSpace);
            State.InternationalTrustModifier = Clamp(State.InternationalTrustModifier + requested.InternationalTrust);

            record.Effects = new HonorsEffectDelta
            {
                PublicConsent = State.PublicConsentModifier - oldConsent,
                Legitimacy = State.LegitimacyModifier - oldLegitimacy,
                ResearchSpace = State.ResearchSpaceModifier - oldResearch,
                InternationalTrust = State.InternationalTrustModifier - oldTrust
            };
        }

        private bool HasPreviousAwardForPerson(string personId)
        {
            for (int i = 0; i < State.Decisions.Count; i++)
            {
                HonorsDecisionRecord decision = State.Decisions[i];
                if (decision == null || decision.Decision != HonorsDecisions.Award)
                    continue;
                HeroicActCase item = GetCase(decision.CaseId);
                if (item != null && item.Nomination != null && item.Nomination.PersonId == personId)
                    return true;
            }
            return false;
        }

        private int CountRecentAwards(int currentMonth, int windowMonths)
        {
            int count = 0;
            for (int i = 0; i < State.Decisions.Count; i++)
            {
                HonorsDecisionRecord decision = State.Decisions[i];
                if (decision == null || decision.Decision != HonorsDecisions.Award)
                    continue;
                int age = currentMonth - decision.Month;
                if (age >= 0 && age < windowMonths)
                    count++;
            }
            return count;
        }

        private int CountAwards(string awardId)
        {
            int count = 0;
            for (int i = 0; i < State.Decisions.Count; i++)
            {
                if (State.Decisions[i] != null && State.Decisions[i].Decision == HonorsDecisions.Award &&
                    State.Decisions[i].AwardId == awardId)
                    count++;
            }
            return count;
        }

        private HeroicActCase FindDuplicate(string actId, string personId)
        {
            for (int i = 0; i < State.Cases.Count; i++)
            {
                HeroicActCase item = State.Cases[i];
                if (item != null && item.Nomination != null && item.Nomination.ActId == actId &&
                    item.Nomination.PersonId == personId)
                    return item;
            }
            return null;
        }

        private static HonorsEffectDelta Scale(HonorsEffectDelta source, int percent)
        {
            return new HonorsEffectDelta
            {
                PublicConsent = ScaleValue(source.PublicConsent, percent),
                Legitimacy = ScaleValue(source.Legitimacy, percent),
                ResearchSpace = ScaleValue(source.ResearchSpace, percent),
                InternationalTrust = ScaleValue(source.InternationalTrust, percent)
            };
        }

        private static int ScaleValue(int value, int percent)
        {
            if (value >= 0)
                return (value * percent) / 100;
            return -(((-value) * percent) / 100);
        }

        private static string BuildCitation(HonorsAwardDefinition award, bool isLiving)
        {
            string citation = award.Title + ": за добровольный выбор ради защиты жизни, экипажа или научной миссии.";
            if (!isLiving)
                citation += " Награждение посмертное; память отмечена с благодарностью, без описания обстоятельств гибели.";
            return citation;
        }

        private static bool IsOpen(HeroicActCase item)
        {
            return item.Status == HonorsCaseStatuses.Pending || item.Status == HonorsCaseStatuses.Deferred ||
                item.Status == HonorsCaseStatuses.Verification;
        }

        private static bool ContainsEvidenceId(List<HonorsEvidence> evidence, string evidenceId)
        {
            for (int i = 0; i < evidence.Count; i++)
            {
                if (evidence[i].EvidenceId == evidenceId)
                    return true;
            }
            return false;
        }

        private static bool ContainsSourceId(List<HonorsEvidence> evidence, string sourceId)
        {
            for (int i = 0; i < evidence.Count; i++)
            {
                if (evidence[i].SourceId == sourceId)
                    return true;
            }
            return false;
        }

        private static bool HasValidUniqueIds(HonorsState state, out string reason)
        {
            reason = string.Empty;
            for (int i = 0; i < state.Cases.Count; i++)
            {
                HeroicActCase item = state.Cases[i];
                if (item == null || !IsValidContentId(item.CaseId) || item.Nomination == null)
                {
                    reason = "Сохранение содержит повреждённое дело Honors.";
                    return false;
                }
                for (int j = i + 1; j < state.Cases.Count; j++)
                {
                    if (state.Cases[j] != null && state.Cases[j].CaseId == item.CaseId)
                    {
                        reason = "Сохранение содержит повторный CaseId.";
                        return false;
                    }
                }
            }
            for (int i = 0; i < state.Decisions.Count; i++)
            {
                HonorsDecisionRecord decision = state.Decisions[i];
                if (decision == null || !IsValidContentId(decision.ActionId))
                {
                    reason = "Сохранение содержит повреждённое действие Honors.";
                    return false;
                }
                for (int j = i + 1; j < state.Decisions.Count; j++)
                {
                    if (state.Decisions[j] != null && state.Decisions[j].ActionId == decision.ActionId)
                    {
                        reason = "Сохранение содержит повторный ActionId.";
                        return false;
                    }
                }
            }
            return true;
        }

        private static void NormalizeLoadedState(HonorsState state)
        {
            if (state.Cases == null)
                state.Cases = new List<HeroicActCase>();
            if (state.Decisions == null)
                state.Decisions = new List<HonorsDecisionRecord>();
            for (int i = 0; i < state.Cases.Count; i++)
            {
                if (state.Cases[i] != null && state.Cases[i].Nomination != null && state.Cases[i].Nomination.Evidence == null)
                    state.Cases[i].Nomination.Evidence = new List<HonorsEvidence>();
            }
        }

        private static bool IsValidContentId(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 64)
                return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool valid = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') ||
                    (c >= '0' && c <= '9') || c == '-' || c == '_' || c == '.';
                if (!valid)
                    return false;
            }
            return true;
        }

        private static int Clamp(int value)
        {
            return value < -20 ? -20 : (value > 20 ? 20 : value);
        }

        private void NotifyStateChanged()
        {
            if (StateChanged != null)
                StateChanged(State);
        }

        private static bool Fail(out string reason, string message)
        {
            reason = message;
            return false;
        }
    }
}
