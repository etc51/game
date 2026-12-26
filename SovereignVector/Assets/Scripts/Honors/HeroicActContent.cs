using System.Collections.Generic;

namespace SovereignVector.Honors
{
    /// <summary>
    /// Авторские номинации альтернативной истории. Люди, события и источники вымышлены.
    /// Номинация создаётся только после зафиксированного события кампании.
    /// </summary>
    public static class HeroicActContent
    {
        public static HeroicActNomination ForIncident(string countryIso3, int month)
        {
            string id = countryIso3.ToLowerInvariant() + "-incident-shelter";
            return Build(
                id, "evt_act06_resolution", HonorsCategories.War, "Укрытие на линии связи",
                "Инженер Алекс Вертин добровольно остался в повреждённом убежище, восстановил аварийную связь и вывел наблюдателей по безопасному маршруту.",
                month, "alex-vertin", "Алекс Вертин", HonorsOutcomes.Rescue, 12, 0, string.Empty, 0,
                "Алекс понимал риск нового обрушения и мог эвакуироваться с первой группой, но остался ради тех, кто потерял связь.",
                "Двенадцать наблюдателей подтверждено выведены из опасной зоны; агрессивные действия не являются основанием номинации.");
        }

        public static HeroicActNomination ForStorm(string countryIso3, int month)
        {
            string id = countryIso3.ToLowerInvariant() + "-storm-high-water";
            return Build(
                id, "storm_north_atlantic_04", HonorsCategories.Disaster, "Высокая вода",
                "Спасатель Мира Савен добровольно вернулась к затопленной насосной, открыла ручной отвод и предотвратила прорыв воды к жилому сектору.",
                month, "mira-saven", "Мира Савен", HonorsOutcomes.CatastrophePrevention, 640, 2, string.Empty, 0,
                "Мира понимала риск затопления отсека, имела приказ и возможность отойти, но приняла личный риск ради защиты жителей.",
                "Независимый журнал служб подтверждает отвод воды и защиту 640 жителей; последствия шторма описаны без натуралистических подробностей.");
        }

        public static HeroicActNomination ForLunarPrecursor(string countryIso3, int month)
        {
            string id = countryIso3.ToLowerInvariant() + "-moon-quiet-circuit";
            HeroicActNomination nomination = Build(
                id, "evt_act08_contribution", HonorsCategories.Moon, "Тихий контур",
                "Инженер Ник Ардан добровольно вошёл в изолированный отсек наземного лунного стенда, вручную разомкнул нестабильный контур и сохранил уникальные образцы для миссии.",
                month, "nik-ardan", "Ник Ардан", HonorsOutcomes.SciencePreservation, 0, 0, "sv-lunar-precursor", 3,
                "Ник понимал риск отказа защитного контура, мог дождаться дистанционной процедуры, но принял риск ради сохранения научной части программы.",
                "Три независимо зарегистрированных научных набора сохранены; номинация относится к наземному испытанию и не приписывает исход будущего запуска.");
            return nomination;
        }

        private static HeroicActNomination Build(
            string actId, string sourceEventId, string category, string title, string summary,
            int month, string personId, string personName, string outcome, int beneficiaries,
            int preventedSeverity, string missionId, int scienceUnits, string risk, string result)
        {
            string resultId = actId + "-result";
            var nomination = new HeroicActNomination
            {
                ActId = actId,
                SourceEventId = sourceEventId,
                Category = category,
                Title = title,
                Summary = summary,
                OccurredMonth = month,
                PersonId = personId,
                PersonDisplayName = personName,
                IsFictionalPerson = true,
                IsFictionalAct = true,
                IsLiving = true,
                Voluntary = true,
                UnderstoodRisk = true,
                AcceptedPersonalRisk = true,
                SafeAlternativeWasAvailable = true,
                RiskSummary = risk,
                ProtectivePurpose = true,
                AggressionOnly = false,
                OutcomeKind = outcome,
                BeneficiaryCount = beneficiaries,
                PreventedSeverity = preventedSeverity,
                MissionId = missionId,
                PreservedScienceUnitCount = scienceUnits,
                ResultReferenceId = resultId,
                ResultSummary = result,
                RightsReviewStatus = HonorsRightsStatuses.Cleared,
                Evidence = new List<HonorsEvidence>()
            };

            nomination.Evidence.Add(Evidence(actId + "-field", actId + "-rescue-coordination",
                "Вымышленный полевой журнал", "Добровольный риск, защитная цель и измеримый результат подтверждены журналом координатора.",
                HonorsCriteria.VoluntaryConsciousRisk, HonorsCriteria.ProtectivePurpose, HonorsCriteria.ConcreteResult));
            nomination.Evidence.Add(Evidence(actId + "-telemetry", actId + "-independent-telemetry",
                "Вымышленная независимая телеметрия", "Независимая регистрация подтверждает завершённый результат и число защищённых людей или научных наборов.",
                HonorsCriteria.ConcreteResult));
            nomination.Evidence.Add(Evidence(actId + "-rights", actId + "-rights-review",
                "Вымышленная независимая правовая проверка", "Проверка не выявила нарушения права; вывод относится только к описанному поступку.",
                HonorsCriteria.RightsCompliance));
            return nomination;
        }

        private static HonorsEvidence Evidence(string id, string source, string kind, string summary, params string[] criteria)
        {
            return new HonorsEvidence
            {
                EvidenceId = id,
                SourceId = source,
                SourceKind = kind,
                Summary = summary,
                IsIndependent = true,
                IsVerified = true,
                SupportsCriterionIds = new List<string>(criteria)
            };
        }
    }
}
