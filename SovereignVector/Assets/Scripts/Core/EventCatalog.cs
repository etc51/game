using System.Collections.Generic;
using static SovereignVector.Core.ContentUtility;

namespace SovereignVector.Core
{
    public static class EventCatalog
    {
        private static readonly List<EventDefinition> StaticEvents = BuildStaticEvents();

        public static EventDefinition Find(string id, string playerIso3)
        {
            if (id == "evt_act05_diplomacy")
                return BuildDiplomacy(playerIso3);
            if (id == "evt_act04_trade" || id == "evt_act06_incident" || id == "evt_act07_ai")
                return BuildCountryVariant(id, playerIso3);

            for (int i = 0; i < StaticEvents.Count; i++)
            {
                if (StaticEvents[i].Id != id)
                    continue;
                if (!string.IsNullOrEmpty(StaticEvents[i].CountryIso3) && StaticEvents[i].CountryIso3 != playerIso3)
                    return null;
                return StaticEvents[i];
            }
            return null;
        }

        public static List<EventDefinition> GetActEvents(int act, string playerIso3)
        {
            List<EventDefinition> result = new List<EventDefinition>();
            for (int i = 0; i < StaticEvents.Count; i++)
            {
                EventDefinition definition = StaticEvents[i];
                if (definition.Id == "evt_act04_trade" || definition.Id == "evt_act06_incident" || definition.Id == "evt_act07_ai")
                    continue;
                if (definition.Act != act)
                    continue;
                if (!string.IsNullOrEmpty(definition.CountryIso3) && definition.CountryIso3 != playerIso3)
                    continue;
                result.Add(definition);
            }
            if (act == 4)
                result.Add(BuildCountryVariant("evt_act04_trade", playerIso3));
            if (act == 5)
                result.Add(BuildDiplomacy(playerIso3));
            if (act == 6)
                result.Add(BuildCountryVariant("evt_act06_incident", playerIso3));
            if (act == 7)
                result.Add(BuildCountryVariant("evt_act07_ai", playerIso3));
            result.Sort((left, right) =>
            {
                int byWeight = right.Weight.CompareTo(left.Weight);
                return byWeight != 0 ? byWeight : string.CompareOrdinal(left.Id, right.Id);
            });
            return result;
        }

        private static List<EventDefinition> BuildStaticEvents()
        {
            List<EventDefinition> events = new List<EventDefinition>();
            AddActOne(events);
            AddInternalCrises(events);
            AddActThree(events);
            AddActFour(events);
            AddActSix(events);
            AddActSeven(events);
            AddActEight(events);
            AddReturns(events);
            return events;
        }

        private static void AddActOne(List<EventDefinition> events)
        {
            events.Add(EventDefinition("evt_act01_advisor", 1, "Вектор: два взгляда на риск",
                "Альтернативная история. Стратегический штаб должен выбрать, какие риски советник будет выделять в первую очередь.",
                Choice("advisor_internal", "Советник по внутренней устойчивости", "Открывает курс внимания к согласию и снабжению.",
                    "Штаб будет чаще отмечать внутренние издержки решений.", Flag("advisor_internal"), Event("evt_act01_priority")),
                Choice("advisor_external", "Советник по внешнему контуру", "Открывает курс внимания к отношениям и напряжению.",
                    "Штаб будет чаще отмечать внешние обязательства.", Flag("advisor_external"), Event("evt_act01_priority"))));

            events.Add(EventDefinition("evt_act01_priority", 1, "Первый приоритет",
                "Выберите небольшой стартовый импульс. Это игровой баланс, не оценка реальной страны.",
                Choice("priority_stability", "Устойчивость", "Согласие +3, снабжение +3.",
                    "Первый резерв направлен на устойчивость.", Fixed("country.cohesion", 3), Fixed("country.energy", 3), Flag("priority_stability")),
                Choice("priority_influence", "Влияние", "Влияние +4, бюджет −3.",
                    "Первый резерв направлен на внешние контакты.", Fixed("country.influence", 4), Fixed("country.treasury", -3), Flag("priority_influence")),
                Choice("priority_research", "Исследования", "Исследования +4, готовность +2, бюджет −3.",
                    "Первый резерв направлен на научный контур.", Fixed("country.research", 4), Fixed("run.lunar_readiness", 2),
                    Fixed("country.treasury", -3), Flag("priority_research"))));
        }

        private static void AddInternalCrises(List<EventDefinition> events)
        {
            events.Add(CountryEvent("evt_rus_internal", "RUS", "Разрыв сезонной координации",
                "Вымышленный сбой распределения между производственными и транспортными контурами.",
                Choice("rus_release_reserve", "Высвободить координационный резерв", "Снабжение +8…+14, бюджет −12; проверка резерва вернётся.",
                    "Поставки выровнены, но повторный расход потребует нового источника.", Range("country.energy", 8, 14), Fixed("country.treasury", -12), Event("ret_reserve_audit", 6)),
                Choice("rus_temporary_priority", "Ввести временный приоритет", "Производство +10, мандат −8; последствия вернутся в акте 5.",
                    "Централизация ускорила работу, но сузила мандат.", Fixed("country.industry", 10), Fixed("country.legitimacy", -8), Event("ret_mandate_challenge", 9)),
                Choice("rus_municipal_pact", "Заключить муниципальный пакт", "Согласие +6…+10, влияние −5; промышленный долг отложен.",
                    "Координация восстановлена через договорённость.", Range("country.cohesion", 6, 10, "triangular"), Fixed("country.influence", -5), Fixed("country.industry", 3, 6), Event("ret_cohesion_debt", 12))));

            events.Add(CountryEvent("evt_usa_internal", "USA", "Спор о полномочиях координирующих советов",
                "Вымышленный конфликт о том, кто управляет кризисными платформами.",
                Choice("usa_federal_pact", "Заключить федеративный пакт", "Согласие +7, влияние −8; долг координации вернётся.",
                    "Советы приняли общую процедуру.", Fixed("country.cohesion", 7), Fixed("country.influence", -8), Event("ret_cohesion_debt", 12)),
                Choice("usa_central_control", "Создать временное центральное управление", "Бюджет +8, мандат −9; мандат будет оспорен.",
                    "Расходы сокращены ценой политической поддержки.", Fixed("country.treasury", 8), Fixed("country.legitimacy", -9), Event("ret_mandate_challenge", 9)),
                Choice("usa_independent_commission", "Передать спор независимой комиссии", "Мандат +5…+9, исследования −6 до акта 7.",
                    "Комиссия восстановила доверие, но замедлила программы.", Range("country.legitimacy", 5, 9, "triangular"), Fixed("country.research", -6), Fixed("country.research", 6, 12), Event("ret_mandate_challenge", 9))));

            events.Add(CountryEvent("evt_chn_internal", "CHN", "Остановка координационной сети",
                "Вымышленное рассогласование стандартов между промышленными кластерами.",
                Choice("chn_single_standard", "Ввести единый временный стандарт", "Производство +9, согласие −7; долг согласия вернётся.",
                    "Сеть снова работает, но региональные различия обострились.", Fixed("country.industry", 9), Fixed("country.cohesion", -7), Event("ret_cohesion_debt", 12)),
                Choice("chn_regional_pilots", "Запустить региональные пилоты", "Исследования +5…+9, готовность −5; аудит вернётся позже.",
                    "Пилоты дали данные ценой общего темпа.", Range("country.research", 5, 9), Fixed("run.lunar_readiness", -5), Fixed("run.lunar_readiness", 5, 6), Event("ret_reserve_audit", 6)),
                Choice("chn_open_review", "Провести открытую сверку данных", "Мандат +6, влияние −4, общий стандарт получит поддержку.",
                    "Сверка создала основу для совместимых правил.", Fixed("country.legitimacy", 6), Fixed("country.influence", -4), Flag("open_data_review"), Fixed("country.influence", 4, 9), Event("ret_mandate_challenge", 9))));

            events.Add(CountryEvent("evt_ind_internal", "IND", "Очередь региональных требований",
                "Вымышленный спор о последовательности инфраструктурных программ.",
                Choice("ind_rotation", "Установить ротацию программ", "Согласие +7, бюджет −5; расходы потребуют проверки.",
                    "Очерёдность принята как временное соглашение.", Fixed("country.cohesion", 7), Fixed("country.treasury", -5), Event("ret_reserve_audit", 6)),
                Choice("ind_central_priority", "Назначить центральный приоритет", "Производство +7, мандат −6; мандат будет оспорен.",
                    "Главный проект ускорен, остальные ждут.", Fixed("country.industry", 7), Fixed("country.legitimacy", -6), Event("ret_mandate_challenge", 9)),
                Choice("ind_regional_compacts", "Подписать региональные соглашения", "Мандат +5…+9; следующий внешний пакт будет дороже.",
                    "Регионы поддержали общий курс.", Range("country.legitimacy", 5, 9, "triangular"), Flag("external_pact_debt"), Fixed("country.influence", -3, 6), Event("ret_cohesion_debt", 12))));

            events.Add(CountryEvent("evt_deu_internal", "DEU", "Разрыв промышленного доверия",
                "Вымышленный отказ участников цепочек принимать общие прогнозы риска.",
                Choice("deu_chain_guarantees", "Дать гарантии цепочкам", "Производство +8, бюджет −10; резерв будет проверен.",
                    "Гарантии сохранили выпуск, но истощили резерв.", Fixed("country.industry", 8), Fixed("country.treasury", -10), Event("ret_reserve_audit", 6)),
                Choice("deu_required_reserves", "Ввести обязательные резервы", "Снабжение +7, мандат −5; мандат будет оспорен.",
                    "Запасы созданы заранее заданной ценой поддержки.", Fixed("country.energy", 7), Fixed("country.legitimacy", -5), Event("ret_mandate_challenge", 9)),
                Choice("deu_transparent_council", "Создать прозрачный совет", "Согласие +5…+8; переговорный бонус и отложенный долг.",
                    "Общие прогнозы снова признаны участниками.", Range("country.cohesion", 5, 8, "triangular"), Flag("transparent_council"), Fixed("country.influence", 3, 6), Event("ret_cohesion_debt", 12))));

            events.Add(CountryEvent("evt_fra_internal", "FRA", "Паралич координационного совета",
                "Вымышленная блокировка решений между ведомствами и региональными партнёрами.",
                Choice("fra_crisis_mandate", "Использовать кризисный мандат", "Влияние +8, согласие −8; мандат будет оспорен.",
                    "Блокировка снята, но спор о полномочиях остался.", Fixed("country.influence", 8), Fixed("country.cohesion", -8), Event("ret_mandate_challenge", 9)),
                Choice("fra_sector_compact", "Заключить отраслевой договор", "Производство +7, бюджет −7; резерв будет проверен.",
                    "Отрасли согласовали временный порядок.", Fixed("country.industry", 7), Fixed("country.treasury", -7), Event("ret_reserve_audit", 6)),
                Choice("fra_public_alignment", "Провести публичное согласование", "Мандат +6…+10; следующий кризис наступит раньше.",
                    "Открытое согласование восстановило поддержку.", Range("country.legitimacy", 6, 10, "triangular"), Fixed("country.cohesion", -3, 3), Event("ret_cohesion_debt", 9))));

            events.Add(CountryEvent("evt_bra_internal", "BRA", "Спор о распределении внешних контрактов",
                "Вымышленный конфликт о правилах распределения доходов между регионами и научными программами.",
                Choice("bra_stability_fund", "Создать стабилизационный фонд", "Мандат −6 сейчас, бюджет +8 через шесть месяцев.",
                    "Фонд создан, но его правила приняты не всеми.", Fixed("country.legitimacy", -6), Fixed("country.treasury", 8, 6), Event("ret_mandate_challenge", 9)),
                Choice("bra_regional_formula", "Принять региональную формулу", "Согласие +8, бюджет −6; расходы вернутся.",
                    "Распределение признано регионами.", Fixed("country.cohesion", 8), Fixed("country.treasury", -6), Event("ret_reserve_audit", 6)),
                Choice("bra_scientific_share", "Закрепить научную долю", "Исследования +6…+10, производство −5; вопрос вклада вернётся в финале.",
                    "Наука получила долю контрактов.", Range("country.research", 6, 10), Fixed("country.industry", -5), Flag("scientific_credit"), Event("ret_scientific_credit", 15))));

            events.Add(CountryEvent("evt_jpn_internal", "JPN", "Доверие к автоматизированной инфраструктуре",
                "Вымышленная серия рассогласований автономных сервисов без человеческих жертв.",
                Choice("jpn_stop_audit", "Остановить системы и провести аудит", "Мандат +7, исследования −6; часть потерь вернётся после аудита.",
                    "Аудит восстановил доверие и замедлил работу.", Fixed("country.legitimacy", 7), Fixed("country.research", -6), Fixed("country.research", 6, 12), Flag("ai_safety_verified"), Event("ret_mandate_challenge", 9)),
                Choice("jpn_distributed_reserve", "Развернуть распределённый резерв", "Снабжение +7, бюджет −8; резерв будет проверен.",
                    "Резерв ограничил каскад сбоев.", Fixed("country.energy", 7), Fixed("country.treasury", -8), Event("ret_reserve_audit", 6)),
                Choice("jpn_industry_standard", "Ввести отраслевой стандарт", "Производство +6…+10; обязательство общего аудита.",
                    "Стандарт устранил несовместимость сервисов.", Range("country.industry", 6, 10), Flag("audit_commitment"), Fixed("country.research", 3, 6), Event("ret_ai_safety_debt", 12))));
        }

        private static void AddActThree(List<EventDefinition> events)
        {
            events.Add(EventDefinition("evt_act03_budget", 3, "Бюджет: цена приоритета",
                "Альтернативная история. Выберите пакет; невыбранные направления получат меньше поддержки.",
                Choice("budget_internal", "Пакет внутренней устойчивости", "Бюджет −8, согласие +7, снабжение +4; внешний штраф отложен.",
                    "Внутренний пакет принят.", Fixed("country.treasury", -8), Fixed("country.cohesion", 7), Fixed("country.energy", 4),
                    Fixed("country.influence", -3, 3), Flag("budget_internal"), Event("evt_act03_mandate")),
                Choice("budget_external", "Пакет внешней активности", "Бюджет −8, влияние +7; согласие −3 через три месяца.",
                    "Внешний пакет принят.", Fixed("country.treasury", -8), Fixed("country.influence", 7),
                    Fixed("country.cohesion", -3, 3), Flag("budget_external"), Event("evt_act03_mandate")),
                Choice("budget_science", "Пакет научного рывка", "Бюджет −10, исследования +8, готовность +3; согласие −2 позже.",
                    "Научный пакет принят.", Fixed("country.treasury", -10), Fixed("country.research", 8), Fixed("run.lunar_readiness", 3),
                    Fixed("country.cohesion", -2, 3), Flag("budget_science"), Event("evt_act03_mandate")),
                Choice("budget_emergency", "Заморозить новые пакеты", "Без расходов и условий; влияние −2, готовность −1; переход к процедуре мандата.",
                    "Новые расходы заморожены до следующего акта.", Fixed("country.influence", -2), Fixed("run.lunar_readiness", -1),
                    Event("evt_act03_mandate"))));

            events.Add(EventDefinition("evt_act03_mandate", 3, "Процедура мандата",
                "Вымышленная процедура поддержки в альтернативной истории. Свобода действий требует обязательств.",
                Choice("mandate_open", "Публично подтвердить обязательства", "Мандат +7, влияние +3; нарушение курса усилит будущий спор.",
                    "Мандат подтверждён публичными обязательствами.", Fixed("country.legitimacy", 7), Fixed("country.influence", 3), Flag("public_commitment"), Event("ret_mandate_challenge", 9)),
                Choice("mandate_compact", "Ограничить обязательства", "Согласие +4, влияние −3; внутренний долг вернётся.",
                    "Курс получил более узкий, но управляемый мандат.", Fixed("country.cohesion", 4), Fixed("country.influence", -3), Flag("limited_commitment"), Event("ret_cohesion_debt", 9))));
        }

        private static void AddActFour(List<EventDefinition> events)
        {
            ChoiceDefinition special = Choice("trade_special", "Страновой торговый ответ", "Особый игровой вариант текущей страны.",
                "Торговый контур перестроен.", Fixed("country.industry", 4), Fixed("country.treasury", -4), Flag("trade_diversification"), Fixed("country.treasury", -2, 3));
            EventDefinition trade = EventDefinition("evt_act04_trade", 4, "Торговая война: лицензии",
                "Вымышленная группа государств вводит лицензии на компоненты автономных систем и лунной аппаратуры.",
                Choice("trade_retaliation", "Ввести ответные ограничения", "Влияние +5, бюджет +4, напряжение +8…+14; таможенное эхо.",
                    "Ответные ограничения усилили позицию и напряжение.", Fixed("country.influence", 5), Fixed("country.treasury", 4),
                    Range("run.global_tension", 8, 14), Flag("trade_retaliation"), Event("ret_customs_echo", 3)),
                Choice("trade_diversification", "Перестроить поставки", "Бюджет −8, производство +6…+10; бюджет −3 позже.",
                    "Новые поставки снизили зависимость от лицензий.", Fixed("country.treasury", -8), Range("country.industry", 6, 10),
                    Flag("trade_diversification"), Fixed("country.treasury", -3, 3)),
                Choice("trade_compact", "Предложить совместные правила", "Бюджет −5, влияние +6, напряжение −4; партнёры потребуют уступки.",
                    "Общие правила открыли путь к коалиции.", Fixed("country.treasury", -5), Fixed("country.influence", 6),
                    Fixed("run.global_tension", -4), Flag("trade_compact"), Event("ret_coalition_demand", 6)),
                special,
                Choice("trade_wait", "Приостановить торговый ответ", "Без расходов и условий; влияние −2, напряжение −2.",
                    "Новые торговые меры приостановлены без дополнительных обязательств.", Fixed("country.influence", -2),
                    Fixed("run.global_tension", -2)));
            events.Add(trade);
        }

        private static EventDefinition BuildDiplomacy(string iso3)
        {
            List<ChoiceDefinition> choices = new List<ChoiceDefinition>();
            IReadOnlyList<CoalitionDefinition> coalitions = ActionCatalog.AvailableCoalitions;
            for (int i = 0; i < coalitions.Count; i++)
            {
                CoalitionDefinition coalition = coalitions[i];
                if (!coalition.EligibleCountries.Contains(iso3))
                    continue;
                ChoiceDefinition choice = Choice("form_" + coalition.Id, coalition.Title, coalition.Description + " Бюджет −6, влияние +4.",
                    "Коалиция сформирована; её обязательства будут проверены.", Coalition(coalition.Id), Fixed("country.treasury", -6),
                    Fixed("country.influence", 4), Event("ret_coalition_demand", 6));
                if (coalition.Id == "coal_pacific_tech")
                    choice.Requirements.Add(Requirement("country.research", ">=", 60, "Нужны исследования не ниже 60."));
                if (coalition.Id == "coal_autonomy_pact")
                    choice.Requirements.Add(Requirement("country.legitimacy", ">=", 50, "Нужен мандат не ниже 50."));
                if (coalition.Id == "coal_continental")
                    choice.Requirements.Add(FlagRequirement("trade_retaliation", false, "Сначала откажитесь от жёстких ответных торговых мер."));
                if (coalition.Id == "coal_resource_bridge")
                    choice.Effects.Add(Flag("scientific_credit"));
                if (coalition.Id == "coal_open_standards" || coalition.Id == "coal_pacific_tech")
                    choice.Effects.Add(Flag("ai_open_standard"));
                if (coalition.Id == "coal_autonomy_pact")
                    choice.Effects.Add(Flag("strategic_autonomy"));
                if (coalition.Id == "coal_resource_bridge" || coalition.Id == "coal_production_bridge")
                    choice.Effects.Add(Flag("own_lunar_module"));
                choices.Add(choice);
            }
            choices.Add(Choice("diplomacy_autonomy", "Сохранить автономию", "Бюджет −5, производство +4, исследования +3; коалиция не создаётся.",
                "Страна выбрала самостоятельный контур и приняла его цену.", Fixed("country.treasury", -5), Fixed("country.industry", 4),
                Fixed("country.research", 3), Flag("strategic_autonomy"), Fixed("country.influence", -2, 3), Event("ret_mandate_challenge", 6)));
            choices.Add(Choice("diplomacy_pause", "Отложить обязательства", "Без расходов и условий; влияние −2, готовность −1; коалиция не создаётся.",
                "Переговоры отложены без новых обязательств.", Fixed("country.influence", -2), Fixed("run.lunar_readiness", -1)));
            return EventDefinition("evt_act05_diplomacy", 5, "Дипломатия: обязательства",
                "Вымышленные переговоры. Можно создать одну основную коалицию или выбрать автономию.", choices.ToArray());
        }

        private static void AddActSix(List<EventDefinition> events)
        {
            events.Add(EventDefinition("evt_act06_incident", 6, "Серый пролив: сдерживание",
                "Вымышленное столкновение автономных аппаратов в нейтральной зоне. Экипажи не задействованы.",
                Choice("incident_investigate", "Открыть совместное расследование", "Бюджет −4, напряжение −8, влияние +3; совместный аудит получит поддержку.",
                    "Совместное расследование остановило эскалацию.", Fixed("country.treasury", -4), Fixed("run.global_tension", -8),
                    Fixed("country.influence", 3), Flag("joint_investigation"), Event("evt_act06_resolution")),
                Choice("incident_withdraw", "Вывести аппараты", "Напряжение −5, согласие −2; инцидент считается деэскалированным.",
                    "Аппараты выведены из зоны контакта.", Fixed("run.global_tension", -5), Fixed("country.cohesion", -2), Event("evt_act06_resolution")),
                Choice("incident_patrol", "Усилить патруль", "Бюджет −6, сдерживание +3, напряжение +5; память инцидента вернётся.",
                    "Патруль ограничил риск, но не снял спор.", Fixed("country.treasury", -6), Fixed("country.defense", 3),
                    Fixed("run.global_tension", 5), Event("ret_incident_memory", 6), Event("evt_act06_resolution")),
                Choice("incident_control", "Настоять на одностороннем контроле", "Бюджет −8, влияние +5, согласие −4, напряжение +18; высокая цена безопасности.",
                    "Односторонний контроль зафиксирован как эскалация.", Fixed("country.treasury", -8), Fixed("country.influence", 5),
                    Fixed("country.cohesion", -4), Fixed("run.global_tension", 18), Flag("incident_escalated"), Flag("unilateral_control"),
                    Event("ret_incident_memory", 3), Event("evt_act06_resolution")),
                Choice("incident_power_down", "Отключить аппараты и открыть коридор", "Без расходов и условий; влияние −2, напряжение −3; переход к завершению.",
                    "Аппараты отключены, навигационный коридор открыт.", Fixed("country.influence", -2), Fixed("run.global_tension", -3),
                    Event("evt_act06_resolution"))));
            EventDefinition incident = events[events.Count - 1];
            FindChoice(incident, "incident_patrol").Requirements.Add(Requirement("country.defense", ">=", 55, "Нужно сдерживание не ниже 55."));
            FindChoice(incident, "incident_control").Requirements.Add(Requirement("country.defense", ">=", 65, "Нужно сдерживание не ниже 65."));

            events.Add(EventDefinition("evt_act06_resolution", 6, "Серый пролив: формула завершения",
                "Выберите игровую формулу завершения инцидента; тактический бой не моделируется.",
                Choice("resolution_fault", "Признать технический сбой", "Напряжение −4, исследования +2; итог: деэскалация.",
                    "Техническая комиссия признала сбой и завершила инцидент.", Fixed("run.global_tension", -4), Fixed("country.research", 2),
                    Flag("incident_deescalated"), Flag("military_incident_resolved")),
                Choice("resolution_separation", "Создать зону разведения", "Сдерживание +2, напряжение −3; итог: деэскалация.",
                    "Зона разведения восстановила навигационный коридор.", Fixed("country.defense", 2), Fixed("run.global_tension", -3),
                    Flag("incident_deescalated"), Flag("military_incident_resolved")),
                Choice("resolution_freeze", "Заморозить спор", "Напряжение +2; итог: замороженный инцидент и будущий аудит.",
                    "Стороны прекратили контакт без окончательного соглашения.", Fixed("run.global_tension", 2), Flag("incident_frozen"),
                    Flag("military_incident_resolved"), Event("ret_incident_memory", 3))));
        }

        private static void AddActSeven(List<EventDefinition> events)
        {
            events.Add(EventDefinition("evt_act07_ai", 7, "Гонка «Эталон»",
                "Вымышленные программы ИИ ускоряют навигацию и лунное планирование. Реальные модели и лаборатории не подразумеваются.",
                Choice("ai_sprint", "Выбрать рывок", "Бюджет −10, исследования +12, гонка +12; критический долг безопасности.",
                    "Рывок ускорил программу и создал долг безопасности.", Fixed("country.treasury", -10), Fixed("country.research", 12),
                    Fixed("run.ai_race", 12), Flag("ai_safety_debt"), Event("ret_ai_safety_debt", 3)),
                Choice("ai_control", "Выбрать контроль", "Бюджет −8, исследования +7, гонка +5; безопасность подтверждена.",
                    "Проверяемый контур снизил риск миссии.", Fixed("country.treasury", -8), Fixed("country.research", 7), Fixed("run.ai_race", 5),
                    Flag("ai_governance"), Flag("ai_safety_verified"), Flag("ai_safety_debt", false), Fixed("country.treasury", -2, 3)),
                Choice("ai_open", "Принять общий стандарт", "Бюджет −6, исследования +8, влияние +5; требуется влияние 55.",
                    "Общий стандарт распределил выгоду и ответственность.", Fixed("country.treasury", -6), Fixed("country.research", 8),
                    Fixed("country.influence", 5), Fixed("run.ai_race", 6), Flag("ai_open_standard"), Flag("ai_safety_verified"), Flag("ai_safety_debt", false),
                    Event("ret_coalition_demand", 3))));
            EventDefinition ai = events[events.Count - 1];
            FindChoice(ai, "ai_open").Requirements.Add(Requirement("country.influence", ">=", 55, "Нужно влияние не ниже 55."));

            ChoiceDefinition special = Choice("ai_country_special", "Особая национальная доктрина", "Страновой вариант: исследования +6, готовность +4, бюджет −6.",
                "Особая доктрина принята.", Fixed("country.treasury", -6), Fixed("country.research", 6), Fixed("run.lunar_readiness", 4),
                Flag("ai_governance"), Flag("ai_safety_verified"), Flag("ai_safety_debt", false), Fixed("country.cohesion", -2, 3));
            ai.Choices.Add(special);
            ai.Choices.Add(Choice("ai_slow_down", "Ограничить программу проверяемым контуром", "Без расходов и условий; исследования −2, гонка ИИ −3; новых обязательств нет.",
                "Программа переведена в ограниченный режим без новых обязательств.", Fixed("country.research", -2), Fixed("run.ai_race", -3)));
        }

        private static void AddActEight(List<EventDefinition> events)
        {
            EventDefinition architecture = EventDefinition("evt_act08_architecture", 8, "Луна: архитектура «Точки Рассвета»",
                "Стратегическое планирование роботизированной миссии. Запуск выполняется отдельной командой после последнего вклада.",
                Choice("lunar_shared", "Совместная миссия", "Нужна коалиция. Бюджет −10, готовность +8; равноправный вклад.",
                    "Архитектура совместной миссии утверждена.", Fixed("country.treasury", -10), Fixed("run.lunar_readiness", 8),
                    Flag("lunar_shared"), Flag("lunar_equal_role"), Flag("scientific_credit"), Event("evt_act08_contribution")),
                Choice("lunar_independent", "Независимый запуск", "Нужны производство и исследования не ниже 60. Бюджет −14, готовность +12, собственный модуль.",
                    "Независимая архитектура утверждена.", Fixed("country.treasury", -14), Fixed("run.lunar_readiness", 12),
                    Fixed("country.lunar_program", 12), Flag("lunar_independent"), Flag("own_lunar_module"), Flag("own_lunar_architecture"), Flag("lunar_leader"),
                    Event("evt_act08_contribution")),
                Choice("lunar_network", "Открытая сеть сервисов", "Нужно влияние 60. Бюджет −12, готовность +10; равноправная роль.",
                    "Открытая сеть объединила наземные и орбитальные сервисы.", Fixed("country.treasury", -12), Fixed("run.lunar_readiness", 10),
                    Flag("lunar_network"), Flag("lunar_equal_role"), Flag("scientific_credit"), Event("evt_act08_contribution")),
                Choice("lunar_contingency", "Сохранить аварийный автономный контур", "Без расходов и условий; готовность −2. Не даёт собственного модуля или лидерства; обычные требования запуска сохраняются.",
                    "Аварийный автономный контур сохранён без дополнительных ресурсов.", Fixed("run.lunar_readiness", -2),
                    Flag("lunar_independent"), Event("evt_act08_contribution")));
            FindChoice(architecture, "lunar_shared").Requirements.Add(Requirement("coalition.count", ">=", 2, "Нужна основная коалиция."));
            FindChoice(architecture, "lunar_independent").Requirements.Add(Requirement("country.industry", ">=", 60, "Нужно производство не ниже 60."));
            FindChoice(architecture, "lunar_independent").Requirements.Add(Requirement("country.research", ">=", 60, "Нужны исследования не ниже 60."));
            FindChoice(architecture, "lunar_network").Requirements.Add(Requirement("country.influence", ">=", 60, "Нужно влияние не ниже 60."));
            events.Add(architecture);

            events.Add(EventDefinition("evt_act08_contribution", 8, "Луна: последний вклад",
                "Последнее решение перед запуском. Надёжность и все требования можно проверить до подтверждения.",
                Choice("contribution_budget", "Выделить последний резерв", "Бюджет −12, готовность +10.",
                    "Последний резерв направлен на проверку аппаратуры.", Fixed("country.treasury", -12), Fixed("run.lunar_readiness", 10), Fixed("country.lunar_program", 10)),
                Choice("contribution_audit", "Провести аудит долга безопасности", "Нужен долг ИИ. Бюджет −8, исследования −3, готовность +5; долг погашен.",
                    "Аудит погасил долг безопасности.", Fixed("country.treasury", -8), Fixed("country.research", -3), Fixed("run.lunar_readiness", 5),
                    Flag("ai_safety_debt", false), Flag("critical_ai_debt", false), Flag("ai_safety_verified")),
                Choice("contribution_coalition", "Принять равноправный вклад коалиции", "Нужна коалиция. Бюджет −4, готовность +8; научный вклад признан.",
                    "Партнёры усилили миссию на равноправных условиях.", Fixed("country.treasury", -4), Fixed("run.lunar_readiness", 8),
                    Flag("scientific_credit"), Flag("lunar_equal_role")),
                Choice("contribution_component", "Завершить собственный компонент", "Бюджет −8, готовность +6; собственный модуль и научный вклад.",
                    "Собственный роботизированный компонент готов.", Fixed("country.treasury", -8), Fixed("run.lunar_readiness", 6),
                    Fixed("country.lunar_program", 6), Flag("own_lunar_module"), Flag("own_lunar_architecture"), Flag("lunar_leader"), Flag("scientific_credit")),
                Choice("contribution_hold", "Зафиксировать текущую конфигурацию", "Без расходов и условий; дополнительных эффектов нет.",
                    "Текущая конфигурация зафиксирована без дополнительного вклада.")));
            EventDefinition contribution = events[events.Count - 1];
            FindChoice(contribution, "contribution_audit").Requirements.Add(FlagRequirement("ai_safety_debt", true, "Аудит нужен только при непогашенном долге ИИ."));
            FindChoice(contribution, "contribution_coalition").Requirements.Add(Requirement("coalition.count", ">=", 2, "Нужна основная коалиция."));
        }

        private static void AddReturns(List<EventDefinition> events)
        {
            events.Add(EventDefinition("ret_reserve_audit", 0, "Возвращение: проверка резерва", "Ранний расход резерва потребовал нового источника финансирования.",
                Choice("return_reserve_pay", "Пополнить резерв", "Бюджет −6, снабжение +4.", "Резерв частично восстановлен.", Fixed("country.treasury", -6), Fixed("country.energy", 4)),
                Choice("return_reserve_deficit", "Признать дефицит", "Бюджет +3, мандат −4.", "Дефицит признан и включён в новый курс.", Fixed("country.treasury", 3), Fixed("country.legitimacy", -4)),
                Choice("return_reserve_freeze", "Заморозить часть программ", "Без расходов и условий; снабжение −2, мандат не снижается.",
                    "Часть программ заморожена без новых расходов.", Fixed("country.energy", -2))));

            events.Add(EventDefinition("ret_mandate_challenge", 0, "Возвращение: спор о мандате", "Прежнее решение потребовало доказательства поддержки курса.",
                Choice("return_mandate_concede", "Пойти на уступку", "Влияние −3, мандат +5.", "Уступка сохранила процедуру поддержки.", Fixed("country.influence", -3), Fixed("country.legitimacy", 5)),
                Choice("return_mandate_autonomy", "Подтвердить автономный курс", "Согласие −3, автономия закреплена.", "Автономия сохранена ценой части поддержки.", Fixed("country.cohesion", -3), Flag("strategic_autonomy"))));

            events.Add(EventDefinition("ret_cohesion_debt", 0, "Возвращение: долг согласия", "Ранее отложенные внутренние разногласия сузили пространство решений.",
                Choice("return_cohesion_support", "Принять внутренний пакет", "Бюджет −5, согласие +7.", "Внутренний пакет погасил часть долга.", Fixed("country.treasury", -5), Fixed("country.cohesion", 7)),
                Choice("return_cohesion_external", "Сохранить внешний приоритет", "Влияние +3, согласие −4.", "Внешний курс сохранён ценой согласия.", Fixed("country.influence", 3), Fixed("country.cohesion", -4)),
                Choice("return_cohesion_pause", "Отложить спор до нового согласования", "Без расходов и условий; влияние −2, согласие не снижается.",
                    "Спор отложен без дополнительного ущерба согласию.", Fixed("country.influence", -2))));

            events.Add(EventDefinition("ret_customs_echo", 0, "Возвращение: таможенное эхо", "Потенциальный союзник требует исключение из ответных ограничений.",
                Choice("return_customs_soften", "Смягчить режим", "Влияние −2, напряжение −5, ограничения сняты.", "Исключения снизили напряжение.", Fixed("country.influence", -2), Fixed("run.global_tension", -5), Flag("trade_retaliation", false)),
                Choice("return_customs_keep", "Сохранить режим", "Бюджет +3, напряжение +4.", "Режим сохранён вместе с его издержками.", Fixed("country.treasury", 3), Fixed("run.global_tension", 4))));

            events.Add(EventDefinition("ret_coalition_demand", 0, "Возвращение: требование коалиции", "Партнёры напомнили о принятых обязательствах.",
                Choice("return_coalition_fulfil", "Выполнить обязательство", "Бюджет −5, готовность +4, научный вклад признан.", "Обязательство выполнено.", Fixed("country.treasury", -5), Fixed("run.lunar_readiness", 4), Flag("scientific_credit")),
                Choice("return_coalition_leave", "Выйти из коалиции", "Коалиция распущена, влияние −6, автономия сохранена.", "Страна вышла из основной коалиции.", Fixed("country.influence", -6), Flag("strategic_autonomy"),
                    new Effect { Target = "coalition.current", Operation = "remove", Distribution = "uniform" })));

            events.Add(EventDefinition("ret_incident_memory", 0, "Возвращение: память инцидента", "Серый пролив изменил цену безопасности ИИ.",
                Choice("return_incident_audit", "Провести совместный аудит", "Бюджет −5, долг ИИ снят, безопасность подтверждена.", "Совместный аудит снизил риск.", Fixed("country.treasury", -5), Flag("ai_safety_debt", false), Flag("critical_ai_debt", false), Flag("ai_safety_verified")),
                Choice("return_incident_defense", "Усилить сдерживание", "Бюджет −4, сдерживание +4, напряжение +5.", "Сдерживание усилено без снятия спора.", Fixed("country.treasury", -4), Fixed("country.defense", 4), Fixed("run.global_tension", 5)),
                Choice("return_incident_observe", "Сохранить наблюдение", "Без расходов и условий; сдерживание −1, напряжение −1; долг ИИ не меняется.",
                    "Наблюдение продолжено без новых расходов.", Fixed("country.defense", -1), Fixed("run.global_tension", -1))));

            events.Add(EventDefinition("ret_ai_safety_debt", 0, "Возвращение: долг безопасности ИИ", "Быстрый технологический выбор требует проверки перед миссией.",
                Choice("return_ai_audit", "Оплатить полный аудит", "Бюджет −8, долг снят, безопасность подтверждена.", "Долг безопасности погашен.", Fixed("country.treasury", -8), Flag("ai_safety_debt", false), Flag("critical_ai_debt", false), Flag("ai_safety_verified")),
                Choice("return_ai_risk", "Принять риск", "Исследования +3, критический долг сохраняется и снизит надёжность.", "Риск принят как явное обязательство.", Fixed("country.research", 3), Flag("critical_ai_debt"))));

            events.Add(EventDefinition("ret_scientific_credit", 0, "Возвращение: научный вклад", "Партнёры и регионы спорят о равноправии результата.",
                Choice("return_credit_recognise", "Признать равноправный вклад", "Влияние +3, научный вклад и равная роль закреплены.", "Вклад всех участников признан.", Fixed("country.influence", 3), Flag("scientific_credit"), Flag("lunar_equal_role")),
                Choice("return_credit_compensate", "Выплатить компенсацию", "Бюджет −5, научный вклад сохранён.", "Компенсация завершила спор.", Fixed("country.treasury", -5), Flag("scientific_credit"))));
        }

        private static EventDefinition BuildCountryVariant(string id, string iso3)
        {
            EventDefinition source = null;
            for (int i = 0; i < StaticEvents.Count; i++)
            {
                if (StaticEvents[i].Id == id)
                    source = StaticEvents[i];
            }
            if (source == null)
                return null;

            EventDefinition copy = new EventDefinition
            {
                Id = source.Id, Act = source.Act, CountryIso3 = source.CountryIso3,
                Title = source.Title, Body = source.Body, Weight = source.Weight,
                Once = source.Once, AlternateHistory = source.AlternateHistory
            };
            for (int i = 0; i < source.Choices.Count; i++)
            {
                ChoiceDefinition oldChoice = source.Choices[i];
                ChoiceDefinition newChoice = new ChoiceDefinition
                {
                    Id = oldChoice.Id, Text = oldChoice.Text, Preview = oldChoice.Preview, ResultText = oldChoice.ResultText
                };
                newChoice.Requirements.AddRange(oldChoice.Requirements);
                newChoice.Effects.AddRange(oldChoice.Effects);
                copy.Choices.Add(newChoice);
            }

            if (id == "evt_act04_trade")
                CustomizeTrade(FindChoice(copy, "trade_special"), iso3);
            if (id == "evt_act07_ai")
                CustomizeAi(FindChoice(copy, "ai_country_special"), iso3);
            if (id == "evt_act06_incident")
                AddCountryIncidentChoice(copy, iso3);
            return copy;
        }

        private static void CustomizeTrade(ChoiceDefinition choice, string iso3)
        {
            choice.Effects.Clear();
            switch (iso3)
            {
                case "RUS":
                    choice.Text = "Контурное замещение"; choice.Preview = "Производство +7…+11, бюджет −10, гонка ИИ +4; нужно снабжение 45.";
                    choice.Requirements.Add(Requirement("country.energy", ">=", 45, "Нужно снабжение не ниже 45."));
                    choice.Effects.Add(Range("country.industry", 7, 11)); choice.Effects.Add(Fixed("country.treasury", -10));
                    choice.Effects.Add(Fixed("run.ai_race", 4)); break;
                case "USA":
                    choice.Text = "Общий лицензионный режим"; choice.Preview = "Влияние +8, напряжение +8…+14.";
                    choice.Effects.Add(Fixed("country.influence", 8)); choice.Effects.Add(Range("run.global_tension", 8, 14));
                    choice.Effects.Add(Flag("trade_retaliation")); break;
                case "CHN":
                    choice.Text = "Альтернативная сертификация"; choice.Preview = "Производство +6…+10, бюджет −6; производственный мост.";
                    choice.Effects.Add(Range("country.industry", 6, 10)); choice.Effects.Add(Fixed("country.treasury", -6));
                    choice.Effects.Add(Flag("trade_diversification")); break;
                case "IND":
                    choice.Text = "Многоходовая диверсификация"; choice.Preview = "Бюджет +4…+8, отношения с США и Китаем +3.";
                    choice.Effects.Add(Range("country.treasury", 4, 8)); choice.Effects.Add(Relation("USA", 3)); choice.Effects.Add(Relation("CHN", 3));
                    choice.Effects.Add(Flag("trade_diversification")); break;
                case "DEU":
                    choice.Text = "Взаимная сертификация"; choice.Preview = "Производство +4, напряжение −6, общий торговый стандарт.";
                    choice.Effects.Add(Fixed("country.industry", 4)); choice.Effects.Add(Fixed("run.global_tension", -6));
                    choice.Effects.Add(Flag("trade_compact")); break;
                case "FRA":
                    choice.Text = "Автономные исключения"; choice.Preview = "Производство +5, сдерживание +4, отношения с США −4.";
                    choice.Effects.Add(Fixed("country.industry", 5)); choice.Effects.Add(Fixed("country.defense", 4)); choice.Effects.Add(Relation("USA", -4));
                    choice.Effects.Add(Flag("strategic_autonomy")); break;
                case "BRA":
                    choice.Text = "Посреднический коридор"; choice.Preview = "Влияние +7…+11, бюджет +4, равноправный научный вклад.";
                    choice.Effects.Add(Range("country.influence", 7, 11)); choice.Effects.Add(Fixed("country.treasury", 4)); choice.Effects.Add(Flag("scientific_credit")); break;
                default:
                    choice.Text = "Совместимые стандарты"; choice.Preview = "Исследования +4, напряжение −5, общий торговый стандарт.";
                    choice.Effects.Add(Fixed("country.research", 4)); choice.Effects.Add(Fixed("run.global_tension", -5)); choice.Effects.Add(Flag("trade_compact")); break;
            }
            choice.ResultText = "Страновой торговый курс принят; его издержки будут учтены в следующих актах.";
            choice.Effects.Add(Fixed("country.treasury", -2, 3));
            choice.Effects.Add(Event("ret_customs_echo", 6));
        }

        private static void CustomizeAi(ChoiceDefinition choice, string iso3)
        {
            choice.Effects.Clear();
            choice.Effects.Add(Fixed("country.treasury", -6));
            switch (iso3)
            {
                case "RUS":
                    choice.Text = "Суверенный ИИ-контур"; choice.Preview = "Исследования +8, производство +3, готовность +4; долг безопасности.";
                    choice.Effects.Add(Fixed("country.research", 8)); choice.Effects.Add(Fixed("country.industry", 3)); choice.Effects.Add(Flag("ai_safety_debt")); break;
                case "USA":
                    choice.Text = "Открытая сетевая модель"; choice.Preview = "Исследования +7, влияние +4; открытый стандарт и аудит.";
                    choice.Effects.Add(Fixed("country.research", 7)); choice.Effects.Add(Fixed("country.influence", 4)); choice.Effects.Add(Flag("ai_open_standard")); break;
                case "CHN":
                    choice.Text = "Ускоренная общая модель"; choice.Preview = "Исследования +10, гонка +8; долг безопасности.";
                    choice.Effects.Add(Fixed("country.research", 10)); choice.Effects.Add(Fixed("run.ai_race", 8)); choice.Effects.Add(Flag("ai_safety_debt")); break;
                case "IND":
                    choice.Text = "Региональные испытательные зоны"; choice.Preview = "Исследования +7, согласие +2; безопасность подтверждена.";
                    choice.Effects.Add(Fixed("country.research", 7)); choice.Effects.Add(Fixed("country.cohesion", 2)); break;
                case "DEU":
                    choice.Text = "Узкие проверяемые системы"; choice.Preview = "Исследования +5, гонка +2; долг безопасности снят.";
                    choice.Effects.Add(Fixed("country.research", 5)); choice.Effects.Add(Fixed("run.ai_race", 2)); break;
                case "FRA":
                    choice.Text = "Суверенная проверка ИИ"; choice.Preview = "Исследования +6, сдерживание +3; автономия и управление.";
                    choice.Effects.Add(Fixed("country.research", 6)); choice.Effects.Add(Fixed("country.defense", 3)); choice.Effects.Add(Flag("strategic_autonomy")); break;
                case "BRA":
                    choice.Text = "Общая научная проверка"; choice.Preview = "Исследования +6, влияние +3; равноправный научный вклад.";
                    choice.Effects.Add(Fixed("country.research", 6)); choice.Effects.Add(Fixed("country.influence", 3)); choice.Effects.Add(Flag("scientific_credit")); break;
                default:
                    choice.Text = "Безопасные узкие системы"; choice.Preview = "Исследования +6, готовность +5; безопасность подтверждена.";
                    choice.Effects.Add(Fixed("country.research", 6)); choice.Effects.Add(Fixed("run.lunar_readiness", 5)); break;
            }
            if (iso3 != "RUS" && iso3 != "CHN")
            {
                choice.Effects.Add(Flag("ai_governance")); choice.Effects.Add(Flag("ai_safety_verified")); choice.Effects.Add(Flag("ai_safety_debt", false));
            }
            choice.Effects.Add(Fixed("run.lunar_readiness", 4));
            choice.Effects.Add(Event("ret_ai_safety_debt", 3));
            choice.ResultText = "Особая национальная ИИ-доктрина принята.";
        }

        private static void AddCountryIncidentChoice(EventDefinition definition, string iso3)
        {
            ChoiceDefinition choice;
            switch (iso3)
            {
                case "RUS":
                case "FRA":
                    choice = Choice("incident_country_special", "Использовать закрытый канал", "Бюджет −2, напряжение −6; автономный канал деэскалации.",
                        "Закрытый канал остановил дальнейший контакт аппаратов.", Fixed("country.treasury", -2), Fixed("run.global_tension", -6), Event("evt_act06_resolution")); break;
                case "IND":
                case "BRA":
                    choice = Choice("incident_country_special", "Предложить нейтральное посредничество", "Влияние +4, напряжение −7; посредническая деэскалация.",
                        "Посредники согласовали безопасный коридор.", Fixed("country.influence", 4), Fixed("run.global_tension", -7), Flag("joint_investigation"), Event("evt_act06_resolution")); break;
                case "JPN":
                    choice = Choice("incident_country_special", "Создать техническую комиссию", "Исследования +2, напряжение −7; техническая деэскалация.",
                        "Техническая комиссия подтвердила порядок разведения.", Fixed("country.research", 2), Fixed("run.global_tension", -7), Flag("joint_investigation"), Event("evt_act06_resolution")); break;
                default:
                    choice = Choice("incident_country_special", "Предложить общий протокол расследования", "Бюджет −3, влияние +2, напряжение −7.",
                        "Общий протокол позволил сторонам отвести аппараты.", Fixed("country.treasury", -3), Fixed("country.influence", 2), Fixed("run.global_tension", -7), Flag("joint_investigation"), Event("evt_act06_resolution")); break;
            }
            definition.Choices.Add(choice);
        }

        private static ChoiceDefinition FindChoice(EventDefinition definition, string id)
        {
            for (int i = 0; i < definition.Choices.Count; i++)
            {
                if (definition.Choices[i].Id == id)
                    return definition.Choices[i];
            }
            return null;
        }
    }
}
