using System;
using System.Collections.Generic;
using SovereignVector.Honors;
using UnityEngine;

namespace SovereignVector.HonorsTests
{
    // Все люди, события, источники и страны в тестах вымышлены.
    // NUnit и Unity Test Framework не требуются. Файл сам ничего не запускает:
    // на другом ПК RunAll() можно вызвать из собственного Editor-скрипта.
    public static class HonorsSelfTests
    {
        public static void RunAll()
        {
            EligibleRescueAward();
            AggressionDoesNotQualify();
            RightsViolationAndUnresolvedAllegation();
            IndependentCorroborationRequired();
            SafeDecisionsAndTerminalState();
            PosthumousAwardIsDelicateAndNeutral();
            RepeatedAwardsCannotBeFarmed();
            HighestAwardHasCampaignLimit();
            EventKindsAndLunarAwardRules();
            ConcreteResultAndFictionRequired();
            DeterminismAndJsonRoundTrip();
            AuthoredCampaignNominationsAreEligible();
        }

        public static void EligibleRescueAward()
        {
            HonorsEngine engine = NewEngine();
            string caseId = Submit(engine, ValidNomination("act-rescue", "person-a", HonorsCategories.War));
            HonorsEvaluation evaluation = engine.Evaluate(caseId);
            Assert(evaluation.IsEligible, "Номинация: полное дело должно быть допустимо.");
            Assert(evaluation.RecommendedDecision == HonorsDecisions.Award, "Номинация: ожидалась рекомендация award.");
            for (int i = 0; i < evaluation.Criteria.Count; i++)
                Assert(evaluation.Criteria[i].Status == HonorsCriterionStatuses.Met, "Номинация: не все критерии met.");

            HonorsDecisionRecord record = Decide(engine, caseId, HonorsDecisions.Award, "star-of-protection");
            Assert(record.Effects.PublicConsent == 3 && record.Effects.Legitimacy == 2, "Награда: неверный базовый эффект.");
            Assert(record.Effects.ResearchSpace == 1 && record.Effects.InternationalTrust == 1, "Награда: неверный эффект науки или доверия.");
            Assert(engine.GetCase(caseId).Status == HonorsCaseStatuses.Awarded, "Награда: дело не закрыто статусом awarded.");
            Assert(record.ActionId == "HACT-000001" && caseId == "HON-000001", "ID: нестабильный первый идентификатор.");
        }

        public static void AggressionDoesNotQualify()
        {
            HonorsEngine engine = NewEngine();
            HeroicActNomination nomination = ValidNomination("act-aggression", "person-aggression", HonorsCategories.War);
            nomination.AggressionOnly = true;
            string caseId = Submit(engine, nomination);
            HonorsEvaluation evaluation = engine.Evaluate(caseId);
            Assert(!evaluation.IsEligible && evaluation.RecommendedDecision == HonorsDecisions.Reject, "Агрессия: должна рекомендоваться rejection.");
            Assert(evaluation.DisqualificationCode == "aggression-is-not-heroism", "Агрессия: неверный код исключения.");
            AssertCriterion(evaluation, HonorsCriteria.ProtectivePurpose, HonorsCriterionStatuses.Unmet);

            HonorsDecisionRecord record;
            string reason;
            Assert(!engine.Decide(caseId, HonorsDecisions.Award, "guardian-of-life", "Попытка наградить ущерб", out record, out reason),
                "Агрессия: награждение должно быть заблокировано.");
            Assert(engine.State.Decisions.Count == 0 && engine.State.PublicConsentModifier == 0, "Агрессия: не должно быть эффекта.");
            record = Decide(engine, caseId, HonorsDecisions.Reject, string.Empty);
            Assert(record.Effects.IsZero(), "Агрессия: отклонение должно иметь нулевой эффект.");
        }

        public static void RightsViolationAndUnresolvedAllegation()
        {
            HonorsEngine violationEngine = NewEngine();
            HeroicActNomination violation = ValidNomination("act-rights", "person-rights", HonorsCategories.Disaster);
            violation.RightsReviewStatus = HonorsRightsStatuses.ConfirmedViolation;
            string violationCase = Submit(violationEngine, violation);
            HonorsEvaluation violationEvaluation = violationEngine.Evaluate(violationCase);
            Assert(violationEvaluation.DisqualificationCode == "rights-violation", "Право: нарушение должно иметь отдельный код.");
            AssertCriterion(violationEvaluation, HonorsCriteria.RightsCompliance, HonorsCriterionStatuses.Unmet);
            Assert(!violationEvaluation.IsEligible, "Право: подтверждённое нарушение исключает награду.");

            HonorsEngine reviewEngine = NewEngine();
            HeroicActNomination review = ValidNomination("act-review", "person-review", HonorsCategories.Intelligence);
            review.RightsReviewStatus = HonorsRightsStatuses.AllegedUnresolved;
            string reviewCase = Submit(reviewEngine, review);
            HonorsEvaluation reviewEvaluation = reviewEngine.Evaluate(reviewCase);
            AssertCriterion(reviewEvaluation, HonorsCriteria.RightsCompliance, HonorsCriterionStatuses.Unverified);
            Assert(reviewEvaluation.RecommendedDecision == HonorsDecisions.Verify, "Право: незавершённая проверка требует verify.");
            HonorsDecisionRecord record = Decide(reviewEngine, reviewCase, HonorsDecisions.Verify, string.Empty);
            Assert(record.Effects.IsZero() && reviewEngine.GetCase(reviewCase).Status == HonorsCaseStatuses.Verification,
                "Право: verify не должен давать эффект и должен сохранять дело открытым.");
        }

        public static void IndependentCorroborationRequired()
        {
            HonorsEngine engine = NewEngine();
            HeroicActNomination nomination = ValidNomination("act-evidence", "person-evidence", HonorsCategories.War);
            nomination.Evidence.RemoveAt(3); // Удалён второй независимый источник concrete-result.
            string caseId = Submit(engine, nomination);
            HonorsEvaluation evaluation = engine.Evaluate(caseId);
            AssertCriterion(evaluation, HonorsCriteria.ConcreteResult, HonorsCriterionStatuses.Met);
            AssertCriterion(evaluation, HonorsCriteria.IndependentCorroboration, HonorsCriterionStatuses.Unverified);
            Assert(!evaluation.IsEligible && evaluation.RecommendedDecision == HonorsDecisions.Verify,
                "Доказательства: одного источника недостаточно для награды.");

            nomination.Evidence[0].IsIndependent = false;
            evaluation = engine.Evaluate(caseId);
            AssertCriterion(evaluation, HonorsCriteria.VoluntaryConsciousRisk, HonorsCriterionStatuses.Unverified);
        }

        public static void SafeDecisionsAndTerminalState()
        {
            HonorsEngine engine = NewEngine();
            string caseId = Submit(engine, ValidNomination("act-safe", "person-safe", HonorsCategories.Disaster));
            HonorsDecisionRecord deferred = Decide(engine, caseId, HonorsDecisions.Defer, string.Empty);
            Assert(deferred.Effects.IsZero() && engine.GetOpenCases().Count == 1, "Безопасный выбор: defer должен быть безэффектным и обратимым.");
            Decide(engine, caseId, HonorsDecisions.Verify, string.Empty);
            HonorsDecisionRecord rejected = Decide(engine, caseId, HonorsDecisions.Reject, "Недостаточно оснований.");
            Assert(rejected.Effects.IsZero() && engine.GetOpenCases().Count == 0, "Отклонение: дело должно закрыться без эффекта.");

            HonorsDecisionRecord record;
            string reason;
            Assert(!engine.Decide(caseId, HonorsDecisions.Award, "ribbon-of-care", string.Empty, out record, out reason),
                "Терминальность: закрытое дело нельзя наградить.");
            Assert(!engine.Decide(caseId, HonorsDecisions.Defer, string.Empty, string.Empty, out record, out reason),
                "Терминальность: закрытое дело нельзя отложить повторно.");
            Assert(engine.State.Decisions.Count == 3, "Терминальность: неуспешные попытки не должны попадать в журнал.");
        }

        public static void PosthumousAwardIsDelicateAndNeutral()
        {
            HonorsEngine livingEngine = NewEngine();
            HonorsEngine posthumousEngine = NewEngine();
            HeroicActNomination living = ValidNomination("act-memory", "person-memory", HonorsCategories.Moon);
            living.OutcomeKind = HonorsOutcomes.CrewPreservation;
            living.MissionId = "mission-aster";
            HeroicActNomination posthumous = ValidNomination("act-memory", "person-memory", HonorsCategories.Moon);
            posthumous.OutcomeKind = HonorsOutcomes.CrewPreservation;
            posthumous.MissionId = "mission-aster";
            posthumous.IsLiving = false;

            string livingCase = Submit(livingEngine, living);
            string posthumousCase = Submit(posthumousEngine, posthumous);
            HonorsDecisionRecord livingRecord = Decide(livingEngine, livingCase, HonorsDecisions.Award, "lunar-merit");
            HonorsDecisionRecord posthumousRecord = Decide(posthumousEngine, posthumousCase, HonorsDecisions.Award, "lunar-merit");
            Assert(SameEffects(livingRecord.Effects, posthumousRecord.Effects), "Посмертно: смерть не должна менять игровой эффект.");
            string citation = posthumousEngine.GetCase(posthumousCase).AwardCitation;
            Assert(citation.Contains("посмертное") && citation.Contains("без описания обстоятельств гибели"),
                "Посмертно: цитата должна быть нейтральной и деликатной.");
            Assert(!livingEngine.GetCase(livingCase).AwardCitation.Contains("посмертное"), "Посмертно: неверная цитата живого человека.");
        }

        public static void RepeatedAwardsCannotBeFarmed()
        {
            HonorsEngine engine = NewEngine();
            int[] expectedConsent = { 3, 1, 0 };
            string[] expectedClasses = { "first-in-window", "second-in-window", "window-exhausted" };
            for (int i = 0; i < 3; i++)
            {
                string suffix = (i + 1).ToString();
                string caseId = Submit(engine, ValidNomination("act-repeat-" + suffix, "person-repeat-" + suffix, HonorsCategories.War));
                HonorsDecisionRecord record = Decide(engine, caseId, HonorsDecisions.Award, "star-of-protection");
                Assert(record.Effects.PublicConsent == expectedConsent[i], "Антиабуз: неверное затухание повторной награды.");
                Assert(record.RepetitionClass == expectedClasses[i], "Антиабуз: неверный класс повторения.");
            }
            Assert(engine.State.PublicConsentModifier == 4, "Антиабуз: неверная сумма после трёх наград.");

            string duplicateCase;
            string reason;
            Assert(!engine.SubmitNomination(ValidNomination("act-repeat-1", "person-repeat-1", HonorsCategories.War), out duplicateCase, out reason),
                "Антиабуз: дубликат ActId + PersonId должен отклоняться.");
            Assert(engine.State.Cases.Count == 3, "Антиабуз: дубликат не должен создавать дело.");

            string monthReason;
            Assert(engine.SetCurrentMonth(4, out monthReason), "Антиабуз: переход месяца должен быть доступен.");
            string samePersonCase = Submit(engine, ValidNomination("act-same-person-later", "person-repeat-1", HonorsCategories.War));
            HonorsDecisionRecord samePerson = Decide(engine, samePersonCase, HonorsDecisions.Award, "star-of-protection");
            Assert(samePerson.RepetitionClass == "same-person-no-bonus" && samePerson.Effects.IsZero(),
                "Антиабуз: повторная награда того же человека не должна давать ресурсы.");
        }

        public static void HighestAwardHasCampaignLimit()
        {
            HonorsEngine engine = NewEngine();
            string firstCase = Submit(engine, ValidNomination("act-high-1", "person-high-1", HonorsCategories.War));
            Decide(engine, firstCase, HonorsDecisions.Award, "guardian-of-life");
            string secondCase = Submit(engine, ValidNomination("act-high-2", "person-high-2", HonorsCategories.War));

            HonorsDecisionRecord record;
            string reason;
            Assert(!engine.Decide(secondCase, HonorsDecisions.Award, "guardian-of-life", string.Empty, out record, out reason),
                "Лимит: высшая награда должна быть одна за кампанию.");
            Assert(engine.GetCase(secondCase).Status == HonorsCaseStatuses.Pending, "Лимит: неуспешная попытка не должна закрывать дело.");
            HonorsDecisionRecord lower = Decide(engine, secondCase, HonorsDecisions.Award, "ribbon-of-care");
            Assert(lower.Effects.PublicConsent == 0, "Лимит: вторая награда в окне с половинным 1 даёт 0 после округления вниз.");
        }

        public static void EventKindsAndLunarAwardRules()
        {
            string[] categories =
            {
                HonorsCategories.War,
                HonorsCategories.Disaster,
                HonorsCategories.Intelligence,
                HonorsCategories.Moon
            };
            HonorsEngine engine = NewEngine();
            for (int i = 0; i < categories.Length; i++)
            {
                string caseId = Submit(engine, ValidNomination("act-kind-" + i, "person-kind-" + i, categories[i]));
                Assert(engine.Evaluate(caseId).IsEligible, "Категории: допустимое дело должно работать для каждого вида события.");
            }

            HeroicActNomination science = ValidNomination("act-science", "person-science", HonorsCategories.Moon);
            science.OutcomeKind = HonorsOutcomes.SciencePreservation;
            science.MissionId = "mission-lyra";
            science.PreservedScienceUnitCount = 6;
            string scienceCase = Submit(engine, science);
            HonorsDecisionRecord lunar = Decide(engine, scienceCase, HonorsDecisions.Award, "lunar-merit");
            Assert(lunar.Effects.ResearchSpace == 2 && lunar.Effects.InternationalTrust == 1,
                "Луна: неверный ограниченный эффект лунной награды.");

            string warCase = Submit(engine, ValidNomination("act-war-lunar", "person-war-lunar", HonorsCategories.War));
            HonorsDecisionRecord record;
            string reason;
            Assert(!engine.Decide(warCase, HonorsDecisions.Award, "lunar-merit", string.Empty, out record, out reason),
                "Луна: лунная награда не должна применяться к войне.");
        }

        public static void ConcreteResultAndFictionRequired()
        {
            HonorsEngine engine = NewEngine();
            HeroicActNomination noResult = ValidNomination("act-no-result", "person-no-result", HonorsCategories.Disaster);
            noResult.BeneficiaryCount = 0;
            string noResultCase = Submit(engine, noResult);
            HonorsEvaluation evaluation = engine.Evaluate(noResultCase);
            AssertCriterion(evaluation, HonorsCriteria.ConcreteResult, HonorsCriterionStatuses.Unmet);
            Assert(!evaluation.IsEligible, "Результат: отсутствие измеримого результата должно блокировать награду.");

            HeroicActNomination notFictional = ValidNomination("act-real-claim", "person-real-claim", HonorsCategories.War);
            notFictional.IsFictionalPerson = false;
            string fictionCase = Submit(engine, notFictional);
            evaluation = engine.Evaluate(fictionCase);
            AssertCriterion(evaluation, HonorsCriteria.FictionalContext, HonorsCriterionStatuses.Unmet);
            Assert(evaluation.DisqualificationCode == "fictional-context-required", "Вымысел: нужна явная блокировка не вымышленной персоны.");
        }

        public static void DeterminismAndJsonRoundTrip()
        {
            HonorsEngine left = NewEngine();
            HonorsEngine right = NewEngine();
            string leftCase = Submit(left, ValidNomination("act-json", "person-json", HonorsCategories.Intelligence));
            string rightCase = Submit(right, ValidNomination("act-json", "person-json", HonorsCategories.Intelligence));
            Decide(left, leftCase, HonorsDecisions.Defer, "Сначала безопасное откладывание.");
            Decide(right, rightCase, HonorsDecisions.Defer, "Сначала безопасное откладывание.");
            Decide(left, leftCase, HonorsDecisions.Award, "order-of-shelter");
            Decide(right, rightCase, HonorsDecisions.Award, "order-of-shelter");

            string leftJson = JsonUtility.ToJson(left.State, true);
            string rightJson = JsonUtility.ToJson(right.State, true);
            Assert(leftJson == rightJson, "Детерминизм: одинаковые входы дали разное состояние.");

            HonorsState copy = JsonUtility.FromJson<HonorsState>(leftJson);
            HonorsEngine loaded = new HonorsEngine();
            string reason;
            Assert(loaded.Load(copy, out reason), "JSON: загрузка отклонена: " + reason);
            Assert(JsonUtility.ToJson(loaded.State, true) == leftJson, "JSON: состояние не совпало после round-trip.");
            Assert(loaded.State.NextCaseSequence == 2 && loaded.State.NextActionSequence == 3, "JSON: потеряны счётчики ID.");

            string loadedCase = Submit(loaded, ValidNomination("act-after-load", "person-after-load", HonorsCategories.Disaster));
            Assert(loadedCase == "HON-000002", "JSON: следующий CaseId не восстановлен.");
        }

        private static HonorsEngine NewEngine()
        {
            HonorsEngine engine = new HonorsEngine();
            engine.StartNew("AURELIA", 1);
            return engine;
        }

        private static HeroicActNomination ValidNomination(string actId, string personId, string category)
        {
            HeroicActNomination nomination = new HeroicActNomination
            {
                ActId = actId,
                SourceEventId = "event-" + actId,
                Category = category,
                Title = "Вымышленный защитный поступок",
                Summary = "Вымышленный человек защитил людей в альтернативной истории.",
                OccurredMonth = 1,
                PersonId = personId,
                PersonDisplayName = "Вымышленный герой " + personId,
                IsFictionalPerson = true,
                IsFictionalAct = true,
                IsLiving = true,
                Voluntary = true,
                UnderstoodRisk = true,
                AcceptedPersonalRisk = true,
                SafeAlternativeWasAvailable = true,
                RiskSummary = "Осознанный личный риск при наличии безопасного отхода.",
                ProtectivePurpose = true,
                AggressionOnly = false,
                OutcomeKind = HonorsOutcomes.Rescue,
                BeneficiaryCount = 4,
                PreventedSeverity = 0,
                MissionId = string.Empty,
                PreservedScienceUnitCount = 0,
                ResultReferenceId = "result-" + actId,
                ResultSummary = "Четыре вымышленных человека выведены в безопасную зону.",
                RightsReviewStatus = HonorsRightsStatuses.Cleared
            };
            nomination.Evidence.Add(Evidence("ev-risk-" + actId, "source-risk-" + actId, "observer-log", HonorsCriteria.VoluntaryConsciousRisk));
            nomination.Evidence.Add(Evidence("ev-purpose-" + actId, "source-purpose-" + actId, "civil-log", HonorsCriteria.ProtectivePurpose));
            nomination.Evidence.Add(Evidence("ev-result-a-" + actId, "source-result-a-" + actId, "telemetry", HonorsCriteria.ConcreteResult));
            nomination.Evidence.Add(Evidence("ev-result-b-" + actId, "source-result-b-" + actId, "independent-observer", HonorsCriteria.ConcreteResult));
            nomination.Evidence.Add(Evidence("ev-rights-" + actId, "source-rights-" + actId, "rights-review", HonorsCriteria.RightsCompliance));
            return nomination;
        }

        public static void AuthoredCampaignNominationsAreEligible()
        {
            HonorsEngine engine = new HonorsEngine();
            engine.StartNew("RUS", 22);
            HeroicActNomination[] nominations =
            {
                HeroicActContent.ForIncident("RUS", 18),
                HeroicActContent.ForStorm("RUS", 4),
                HeroicActContent.ForLunarPrecursor("RUS", 22)
            };
            foreach (HeroicActNomination nomination in nominations)
            {
                string caseId = Submit(engine, nomination);
                HonorsEvaluation evaluation = engine.Evaluate(caseId);
                Assert(evaluation != null && evaluation.IsEligible, "Авторская номинация не проходит правила: " + nomination.ActId);
                Assert(evaluation.FindCriterion(HonorsCriteria.IndependentCorroboration).EvidenceIds.Count >= 2,
                    "Нужны два независимых источника результата: " + nomination.ActId);
            }
        }

        private static HonorsEvidence Evidence(string id, string sourceId, string kind, params string[] criteria)
        {
            return new HonorsEvidence
            {
                EvidenceId = id,
                SourceId = sourceId,
                SourceKind = kind,
                Summary = "Вымышленное независимо проверенное свидетельство.",
                IsIndependent = true,
                IsVerified = true,
                SupportsCriterionIds = new List<string>(criteria)
            };
        }

        private static string Submit(HonorsEngine engine, HeroicActNomination nomination)
        {
            string caseId;
            string reason;
            Assert(engine.SubmitNomination(nomination, out caseId, out reason), "Создание дела отклонено: " + reason);
            return caseId;
        }

        private static HonorsDecisionRecord Decide(HonorsEngine engine, string caseId, string decision, string awardId)
        {
            HonorsDecisionRecord record;
            string reason;
            Assert(engine.Decide(caseId, decision, awardId, "Проверка правил.", out record, out reason),
                "Решение " + decision + " отклонено: " + reason);
            return record;
        }

        private static void AssertCriterion(HonorsEvaluation evaluation, string criterionId, string expectedStatus)
        {
            CriterionAssessment criterion = evaluation.FindCriterion(criterionId);
            Assert(criterion != null, "Критерий не найден: " + criterionId);
            Assert(criterion.Status == expectedStatus, "Критерий " + criterionId + ": ожидался " + expectedStatus + ", получен " + criterion.Status + ".");
        }

        private static bool SameEffects(HonorsEffectDelta left, HonorsEffectDelta right)
        {
            return left.PublicConsent == right.PublicConsent && left.Legitimacy == right.Legitimacy &&
                left.ResearchSpace == right.ResearchSpace && left.InternationalTrust == right.InternationalTrust;
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
