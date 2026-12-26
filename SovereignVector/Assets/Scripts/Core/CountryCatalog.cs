using System.Collections.Generic;

namespace SovereignVector.Core
{
    public static class CountryCatalog
    {
        private static readonly List<CountryDefinition> Definitions = Build();

        public static IReadOnlyList<CountryDefinition> All
        {
            get { return Definitions; }
        }

        public static CountryDefinition Get(string iso3)
        {
            if (string.IsNullOrEmpty(iso3))
                return null;
            string normalized = iso3.ToUpperInvariant();
            for (int i = 0; i < Definitions.Count; i++)
            {
                if (Definitions[i].Iso3 == normalized)
                    return Definitions[i];
            }
            return null;
        }

        public static bool IsSupported(string iso3)
        {
            return Get(iso3) != null;
        }

        private static List<CountryDefinition> Build()
        {
            List<CountryDefinition> list = new List<CountryDefinition>();

            CountryDefinition rus = Definition("RUS", "Россия", "Сначала сохраним контур снабжения. Остальное строится на нём.",
                55, 55, 60, 58, 72, 52, 68, 48);
            rus.Goals.Add(Goal("obj_rus_energy", "Контур снабжения", "Снабжение не ниже 70 к концу акта 4.", 4));
            rus.Goals.Add(Goal("obj_rus_cohesion", "Внутреннее согласие", "Согласие не ниже 60 к концу акта 6.", 6));
            rus.Goals.Add(Goal("obj_rus_module", "Собственный модуль", "Создать собственный лунный модуль к акту 8.", 8));
            rus.FinalEnergy = 70; rus.FinalCohesion = 55; rus.FinalLunarReadiness = 60;
            list.Add(rus);

            CountryDefinition usa = Definition("USA", "США", "Сеть сильнее отдельных узлов, если правила одинаковы для всех.",
                65, 55, 52, 70, 65, 72, 72, 70);
            usa.Goals.Add(Goal("obj_usa_network", "Сеть союзников", "Сформировать коалицию минимум из трёх стран к концу акта 5.", 5));
            usa.Goals.Add(Goal("obj_usa_ai_rule", "Правила ИИ", "Принять управление ИИ или открытый стандарт к концу акта 7.", 7));
            usa.Goals.Add(Goal("obj_usa_mandate", "Мандат перед запуском", "Мандат не ниже 50 перед лунным актом.", 8));
            usa.FinalInfluence = 70; usa.FinalLunarReadiness = 65;
            list.Add(usa);

            CountryDefinition chn = Definition("CHN", "Китай", "Стандарт — это инфраструктура, которую нельзя заменить одной декларацией.",
                68, 58, 65, 78, 62, 68, 66, 58);
            chn.Goals.Add(Goal("obj_chn_industry", "Промышленный стандарт", "Производство не ниже 75 к концу акта 4.", 4));
            chn.Goals.Add(Goal("obj_chn_research", "Научная база", "Исследования не ниже 70 к концу акта 7.", 7));
            chn.Goals.Add(Goal("obj_chn_moon", "Лунная архитектура", "Готовность не ниже 75 и собственная лунная архитектура к акту 8.", 8));
            chn.FinalIndustry = 75; chn.FinalResearch = 70; chn.FinalLunarReadiness = 75;
            chn.RequiredFinalFlag = "own_lunar_architecture";
            list.Add(chn);

            CountryDefinition ind = Definition("IND", "Индия", "Баланс не означает равную дистанцию. Он означает сохранить выбор.",
                52, 62, 58, 55, 52, 58, 48, 55);
            ind.Goals.Add(Goal("obj_ind_balance", "Неблоковый баланс", "Заключить два двусторонних технологических договора.", 5));
            ind.Goals.Add(Goal("obj_ind_mandate", "Внутренняя опора", "Мандат не ниже 60 и согласие не ниже 55.", 6));
            ind.Goals.Add(Goal("obj_ind_moon", "Равноправное участие", "Участвовать в миссии без статуса зависимого партнёра.", 8));
            ind.FinalInfluence = 60; ind.FinalLunarReadiness = 65;
            list.Add(ind);

            CountryDefinition deu = Definition("DEU", "Германия", "Устойчивость начинается с правил, которые выдерживают кризис.",
                60, 58, 56, 70, 48, 64, 45, 62);
            deu.Goals.Add(Goal("obj_deu_industry", "Промышленная устойчивость", "Производство не ниже 65 после торгового акта.", 4));
            deu.Goals.Add(Goal("obj_deu_rules", "Общие правила", "Подписать общий торговый или ИИ-стандарт.", 7));
            deu.Goals.Add(Goal("obj_deu_tension", "Ограничение напряжения", "Глобальная напряжение не выше 45 после акта 6.", 6));
            deu.FinalIndustry = 65; deu.FinalLunarReadiness = 60; deu.MaximumFinalTension = 45;
            list.Add(deu);

            CountryDefinition fra = Definition("FRA", "Франция", "Союз усиливает автономию только при ясных границах.",
                58, 54, 55, 64, 60, 64, 62, 60);
            fra.Goals.Add(Goal("obj_fra_autonomy", "Стратегическая автономия", "Сформировать курс стратегической автономии.", 5));
            fra.Goals.Add(Goal("obj_fra_influence", "Самостоятельная сила", "Влияние и сдерживание не ниже 60.", 6));
            fra.Goals.Add(Goal("obj_fra_moon", "Равноправная роль", "Получить руководящую или равноправную роль в лунной архитектуре.", 8));
            fra.FinalDefense = 60; fra.FinalInfluence = 60; fra.FinalLunarReadiness = 65;
            fra.RequiredFinalFlag = "strategic_autonomy";
            list.Add(fra);

            CountryDefinition bra = Definition("BRA", "Бразилия", "Мост приносит влияние, если обе стороны признают наш вклад.",
                48, 60, 57, 50, 65, 46, 42, 50);
            bra.Goals.Add(Goal("obj_bra_budget", "Финансовый резерв", "Бюджет не ниже 50 перед лунным актом.", 8));
            bra.Goals.Add(Goal("obj_bra_bridge", "Дипломатический мост", "Создать Южный мост или два договора с разными партнёрами.", 5));
            bra.Goals.Add(Goal("obj_bra_share", "Равноправная наука", "Закрепить равноправный научный вклад в миссию.", 8));
            bra.FinalTreasury = 50; bra.FinalInfluence = 60; bra.FinalLunarReadiness = 60;
            bra.RequiredFinalFlag = "scientific_credit";
            list.Add(bra);

            CountryDefinition jpn = Definition("JPN", "Япония", "Надёжность — не задержка инновации, а её способность продолжаться.",
                62, 60, 62, 72, 46, 74, 50, 60);
            jpn.Goals.Add(Goal("obj_jpn_research", "Точные исследования", "Исследования не ниже 75 к концу акта 7.", 7));
            jpn.Goals.Add(Goal("obj_jpn_safety", "Проверенная безопасность", "Подтвердить безопасность ИИ и погасить долг безопасности.", 7));
            jpn.Goals.Add(Goal("obj_jpn_moon", "Собственный компонент", "Готовность не ниже 70 и собственный роботизированный компонент.", 8));
            jpn.FinalResearch = 75; jpn.FinalIndustry = 65; jpn.FinalLunarReadiness = 70;
            jpn.RequiredFinalFlag = "ai_safety_verified";
            list.Add(jpn);

            return list;
        }

        private static CountryDefinition Definition(string iso3, string name, string introduction,
            int treasury, int legitimacy, int cohesion, int industry, int energy, int research, int defense, int influence)
        {
            return new CountryDefinition
            {
                Iso3 = iso3,
                DisplayName = name,
                Introduction = introduction,
                Treasury = treasury,
                Legitimacy = legitimacy,
                Cohesion = cohesion,
                Industry = industry,
                Energy = energy,
                Research = research,
                Defense = defense,
                Influence = influence
            };
        }

        private static GoalDefinition Goal(string id, string title, string description, int dueAct)
        {
            return new GoalDefinition { Id = id, Title = title, Description = description, DueAct = dueAct };
        }
    }
}
