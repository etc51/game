# SOVEREIGN VECTOR: EARTH 2026 — космические системы

**Исследовательский срез: 2026-12-26.** Документ предназначен для проектирования игрового мира, но описывает реальные организации и миссии только по открытым официальным или профильным источникам. Игровые сценарии в конце полностью вымышлены.

Главное правило: **существование программы, запуск, ввод в эксплуатацию, работа отдельного прибора и доступность архива — разные состояния**. Статус серии не означает исправность каждого аппарата. Старый календарь не является подтверждением текущего срока.

## 1. Правила статусов

| Статус | Значение в модели |
|---|---|
| `operational` | Действующая система, миссия или инфраструктура; для серии — не гарантия работоспособности всех единиц. |
| `commissioning` | Запуск состоялся, но настройка, проверка или ввод в полный сервис продолжаются. |
| `inTransit` | Существующий аппарат летит к будущей фазе миссии. |
| `completed` | Основная работа завершена; обработка данных может продолжаться. |
| `inactiveOrHibernating` | Подтверждён неактивный/спящий режим, без предположения о пробуждении. |
| `failed` | Миссия или запуск завершились неудачей. |
| `historical` | Прошлое событие или система, не текущая возможность. |
| `planned` | Подтверждены разработка или официальный план, но целевая миссия ещё не выполняется. |
| `proposed` | Концепт, а не существующая система. |
| `unknownCurrentStatus` | Прошлое существование/работа подтверждены, свежего текущего статуса недостаточно. |

`observed` в JSON фиксирует документированный факт, включая стадию разработки. `planned` содержит только будущие цели или сроки. У будущего аппарата `observed.developmentObserved: true` не означает, что он запущен.

## 2. Агентства и распределение ролей

| Страна | Основные организации и международные/коммерческие роли | Важные ограничения |
|---|---|---|
| **RUS** | Роскосмос — государственные спутниковые программы; ИКИ РАН — научные миссии; [САО РАН](https://www.sao.ru/Doc-en/) — BTA и RATAN-600. SRG/eROSITA — международное сотрудничество. | Нет подтверждённого действующего лунного или марсианского ровера. Старые сроки «Луны-26/27» и РОС не приняты как актуальные. |
| **USA** | NASA, NOAA/NESDIS, USGS, US Space Force, NSF/DOE и NRAO. [Commercial Space](https://www.nasa.gov/humans-in-space/commercial-space/) и [CLPS](https://www.nasa.gov/reference/commercial-lunar-payload-services/) используют закупку услуг у коммерческих владельцев и операторов. JWST — NASA/ESA/CSA, SWOT — CNES/NASA. | Starlink — коммерческий актив SpaceX, не государственный спутник NASA. Artemis III/IV, Moon Base, Dragonfly и NEO Surveyor — будущие проекты. |
| **CHN** | CNSA, CMA, NAOC/CAS, China Satellite Navigation Office. [CMA](https://www.cma.gov.cn/en/observation/news/202402/t20240206_6062561.html) документирует гражданские классы спутников; CBERS — сотрудничество с Бразилией. | Класс системы не раскрывает текущее состояние каждого аппарата. Для Yutu-2 и Zhurong нет достаточного свежего статуса. |
| **IND** | ISRO/Department of Space; IN-SPACe — авторизация негосударственных участников; NCRA/TIFR и ARIES — наземная астрономия. NISAR — сотрудничество с NASA. | Суборбитальный запуск частной компании не равен орбитальной ракете. Pragyan завершил поверхностную работу; Gaganyaan и Chandrayaan-4 остаются разработками. |
| **DEU** | DLR — космические программы и операции; MPIfR — Effelsberg. Airbus участвует в PPP и коммерческой дистрибуции TerraSAR-X/TanDEM-X. Германия участвует в ESA/ESO и MMX/IDEFIX. | ESA/ESO не являются национальными активами. ELT строится; MirrorSAR — концепт; IDEFIX ещё не работает на Фобосе. |
| **FRA** | [CNES](https://cnes.fr/en/projects-alphabetical-order) — программное агентство, технический центр и оператор; DGA/Space Command — роли в CSO; Airbus — партнёр Pléiades. Участие в ESA/ESO, SWOT и IDEFIX. | Galileo, Copernicus и миссии ESA не присваиваются Франции. Свежая поаппаратная таблица CSO не найдена. |
| **BRA** | [AEB](https://www.gov.br/aeb/pt-br/centrais-de-conteudo/publicacoes/LivretoBrazilianSpaceAgency.pdf) координирует политику; INPE и DCTA участвуют в национальной инфраструктуре; LNA — астрономия. CBERS — с Китаем, SOAR — международный проект. | Alcântara и Barreira do Inferno существуют, но коммерческое использование площадки не доказывает собственную бразильскую орбитальную ракету. Планетарный ровер не создан в модели. |
| **JPN** | JAXA; Cabinet Office/QSS — QZSS; JMA — Himawari; NAOJ — Subaru, Nobeyama и участие в ALMA. MMX/IDEFIX — с DLR/CNES, Ramses — с ESA. | QZS-7 ещё в commissioning. SLIM завершён. GOSAT и отдельные Himawari не получили полной свежей поаппаратной таблицы. |

## 3. Реальные спутниковые классы по странам

Формулировка «действует» ниже относится к указанной системе или перечисленным примерам. Она не распространяется автоматически на все исторические аппараты серии.

| Страна / система | Класс и роль | Статус на срезе и источник |
|---|---|---|
| RUS — ГЛОНАСС | Навигация/PNT | `operational` как класс по [материалам Роскосмоса](https://www.roscosmos.ru/tag/npo-lavochkina/); точный текущий состав не заявлен. |
| RUS — Электро-Л | Геостационарная метеорология | `operational` как серия; запуск «Электро-Л» №5 отмечен в 2026 году. [Описание комплекса](https://www.roscosmos.ru/24987/). |
| RUS — Метеор-М | Низкоорбитальная метеорология | `operational` как класс по [официальному архиву](https://www.roscosmos.ru/tag/npo-lavochkina/); без поаппаратной гарантии. |
| RUS — Арктика-М | Высокоширотное/арктическое наблюдение | `operational` как класс по [официальному архиву](https://www.roscosmos.ru/tag/npo-lavochkina/); без поаппаратной гарантии. |
| RUS — Кондор-ФКА | Радарное наблюдение Земли | `operational` как класс по [официальному архиву](https://www.roscosmos.ru/tag/npo-lavochkina/); без поаппаратной гарантии. |
| USA — GPS | Глобальная навигация/PNT | `operational`; космический и наземный сегменты развивает и эксплуатирует US Space Force, номинальная архитектура — 24 работающих спутника. [GPS.gov](https://www.gps.gov/gps). |
| USA — GOES-R | Геостационарная метеорология | `operational`: GOES-19 — East, GOES-18 — West, GOES-16/17 — резерв. [NOAA](https://www.nesdis.noaa.gov/our-satellites/currently-flying/geostationary-satellites); продолжение наблюдений подтверждено [2026-11-19](https://www.nesdis.noaa.gov/news/10-years-of-life-saving-observations-noaas-goes-r-series-satellites). |
| USA — Landsat 8/9 | Мультиспектральная съёмка суши | `operational`; продолжают съёмку и пополняют архив. [USGS, обновлено 2026-04-13](https://www.usgs.gov/faqs/what-are-acquisition-schedules-landsat-satellites). |
| USA — TDRS | Ретрансляция и слежение | `operational` для существующих пользователей; семь активных аппаратов по [карточке NASA](https://www.nasa.gov/mission/tracking-and-data-relay-satellites/). Новые миссии не принимаются с 2024-11-08, идёт [переход к коммерческим ретрансляторам](https://www.nasa.gov/centers-and-facilities/goddard/nasa-to-embrace-commercial-sector-fly-out-legacy-relay-fleet/). |
| USA — Starlink | Коммерческая LEO-связь | `operational` как коммерческая группировка SpaceX; точное текущее число не используется. [Starlink Technology](https://starlink.com/technology). |
| CHN — BeiDou | Глобальная навигация/PNT | `operational` как система по [официальному порталу](http://en.beidou.gov.cn/); поаппаратный состав не воспроизводится. |
| CHN — Fengyun | Метеорология | `unknownCurrentStatus` для поаппаратного состояния; класс и применения подтверждены [CMA](https://www.cma.gov.cn/en/observation/news/202402/t20240206_6062561.html). |
| CHN — Gaofen | Дистанционное зондирование Земли | `unknownCurrentStatus` для поаппаратного состояния; класс подтверждён [CMA](https://www.cma.gov.cn/en/observation/news/202402/t20240206_6062561.html). |
| CHN — Yaogan | Класс дистанционного зондирования | `unknownCurrentStatus`; только общедоступное описание класса по [CMA](https://www.cma.gov.cn/en/observation/news/202402/t20240206_6062561.html), без технических или тактических параметров. |
| IND — NavIC/NVS | Региональная навигация | `operational` как класс; конкретные единицы сверять с [таблицей ISRO](https://www.isro.gov.in/SpacecraftMissions.html). |
| IND — INSAT/GSAT | Связь и метеорология | `operational` для системы; INSAT-3D/3DR/3DS названы operational в [обновлённой таблице ISRO](https://www.isro.gov.in/SpacecraftMissions.html). |
| IND — Cartosat | Оптическая ДЗЗ и картографирование | `operational` для класса; 2C/2D/2E/2F — подтверждённые примеры по [ISRO](https://www.isro.gov.in/SpacecraftMissions.html). |
| IND — EOS/RISAT | Океаническая, оптическая и радарная ДЗЗ | EOS-06 и NISAR operational; RISAT-1B/EOS-09 и ANVESHA/EOS-N1 — launch unsuccessful по [ISRO](https://www.isro.gov.in/SpacecraftMissions.html). Неуспешные запуски не показаны как орбитальные аппараты. |
| DEU — TerraSAR-X/TanDEM-X | SAR, интерферометрия, рельеф | `operational`; продолжение работы и PPP с Airbus подтверждены [DLR](https://www.dlr.de/en/latest/news/2025/15-years-of-tandem-x-anniversary-for-the-pioneering-dlr-earth-observation-mission). |
| DEU — EnMAP | Гиперспектральная ДЗЗ | `operational` по [миссионной странице DLR](https://www.dlr.de/en/research-and-transfer/projects-and-missions/enmap). |
| DEU — MirrorSAR | Концепт следующего поколения | `proposed`; не существующая группировка. В JSON привязан к исследовательскому контексту [TanDEM-X](https://www.dlr.de/en/research-and-transfer/projects-and-missions/tandem-x). |
| FRA — Pléiades | Оптическая ДЗЗ, гражданские/оборонные пользователи | `operational`: два аппарата, оба полностью работоспособны на дату официального сообщения; эксплуатация продлена до конца 2028 года. [CNES/Airbus](https://cnes.fr/en/press-releases/airbus-cnes-continue-pleiades-mission-end-2028). |
| FRA — MicroCarb | Малый спутник CO₂ | `operational` по [CNES](https://cnes.fr/en/projects/microcarb). |
| FRA/USA — SWOT | Гидрология и океанография | `operational`, совместная CNES–NASA миссия по [CNES](https://cnes.fr/en/projects/swot). |
| FRA — CSO | Военная оптическая серия | `unknownCurrentStatus` для каждого аппарата. CSO-3 запущен 2025-03-06, роли CNES/DGA/Space Command подтверждены [CNESmag 97](https://cnes.fr/sites/default/files/2025-06/cnesmag-97-en.pdf); тактические сведения исключены. |
| BRA — SCD-1/2 | Сбор экологических данных | `operational` с различиями: SCD-2 полностью работает, SCD-1 имеет ограничение дневного периода в [отчёте AEB за 2025 год](https://www.gov.br/aeb/pt-br/acesso-a-informacao/auditorias/prestacao-de-contas/relatorio-de-gestao-aeb-2025.pdf); класс также описан [INPE](https://www.gov.br/inpe/pt-br/acesso-a-informacao/perguntas-frequentes/principais-produtos-e-servicos-do-inpe/satelites/satelites-scd). |
| BRA/CHN — CBERS-4/4A | Наблюдение Земли | `operational` с оговоркой свежести: операции сохранялись в 2025 году по [AEB](https://www.gov.br/aeb/pt-br/acesso-a-informacao/auditorias/prestacao-de-contas/relatorio-de-gestao-aeb-2025.pdf). Каталог доступен у [INPE](http://www.obt.inpe.br/OBT/assuntos/catalogo-cbers-amz-1). |
| BRA — Amazonia-1 | Наблюдение Земли | `unknownCurrentStatus`: есть [данные INPE](https://data.inpe.br/dados/amazonia-1/), но архив не доказывает текущее техническое состояние аппарата. |
| BRA — SGDC-1 | Стратегическая государственная связь | `operational` как первый реальный аппарат системы; постановление опубликовано 2026-11-17. [AEB](https://www.gov.br/aeb/pt-br/assuntos/noticias/governo-federal-institui-sistema-de-satelites-de-defesa-e-comunicacoes-estrategicas). Это не ракета. |
| JPN — QZSS/Michibiki | Региональная навигация | Существующий сервис `operational` с 2018 года, оператор QSS. [Cabinet Office](https://qzss.go.jp/en/overview/services/sv02_why.html). Расширение до семи спутников — [программа](https://qzss.go.jp/en/overview/services/seven-satellite.html), не семь работающих аппаратов. |
| JPN — QZS-7 | Навигационный спутник | `commissioning`: запущен 2026-08-11, на 2026-11-13 настраивается и проверяется; начало сервисов планируется в конце февраля 2027 года. [Официальный статус](https://qzss.go.jp/en/overview/notices/qzs7_261113.html). |
| JPN — ALOS-2/ALOS-4 | Радарная ДЗЗ | `operational` с оговоркой: свежий [JAXA RA](https://earth.jaxa.jp/en/research/cooperation/ra4/index.html) подтверждает использование данных двух названных аппаратов, а не всей исторической серии. |
| JPN — Himawari-8/9 | Геостационарная метеорология JMA | `operational` как класс; доступны [данные JMA](https://www.data.jma.go.jp/mscweb/data/himawari/), переход потока на Himawari-9 описан [NOAA](https://coastwatch.noaa.gov/cwn/news/2025-11-21/switch-himawari-8-himawari-9.html). Одинаковая исправность обоих аппаратов не заявлена. |
| JPN — GOSAT-2/GOSAT-GW | Парниковые газы и исследовательская ДЗЗ | `unknownCurrentStatus` для каждого аппарата: программы названы в [JAXA RA 2026](https://earth.jaxa.jp/en/research/cooperation/ra4/index.html), но это не полная эксплуатационная таблица. |

## 4. Космические обсерватории

| Система | Принадлежность | Состояние |
|---|---|---|
| Hubble | NASA/ESA | `operational`; официальная карточка обновлена 2026-12-25. [NASA](https://science.nasa.gov/mission/hubble/). |
| JWST | NASA/ESA/CSA | `operational`, инфракрасная обсерватория у L2; карточка обновлена 2026-12-24. [NASA](https://science.nasa.gov/mission/webb/). |
| Roman | NASA | `commissioning`: запуск 2026-08-30, [первые изображения 2026-12-07](https://www.nasa.gov/news-release/nasa-releases-first-images-from-nancy-grace-roman-space-telescope/); полный научный режим ожидается с 2027-01-01. [Миссия](https://science.nasa.gov/mission/roman-space-telescope/). |
| Euclid | ESA + консорциум | `operational`; находится в научном сегменте [ESA Mission Navigator](https://www.esa.int/Science_Exploration/Space_Science/Mission_navigator). |
| CHEOPS | ESA + консорциум | `operational`; продолжение научных программ отражено в [ESA Science News 2026-06](https://www.cosmos.esa.int/web/scinews/2026-06). |
| XMM-Newton | ESA | `operational`; научная программа продолжается по [ESA](https://www.cosmos.esa.int/web/scinews/2026-06). |
| Gaia | ESA | `completed`: наблюдения завершены 2025-01-15, аппарат выключен 2025-03-27, обработка данных продолжается. [ESA](https://www.esa.int/articles/about-us/directorates/operations/farewell-gaia-spacecraft-operations-come-to-an-end). |
| Спектр-РГ | Роскосмос/ИКИ РАН + немецкие и другие партнёры | Статус раздельный: eROSITA в safe mode с 2022-02-26; ART-XC продолжил наблюдения. [ИКИ РАН](https://iki.cosmos.ru/en/research/missions/spektr-rg). В JSON общий `operational` относится к ART-XC, не к eROSITA. |
| Aditya-L1 | ISRO | `operational` по [Annual Report 2025–26](https://www.isro.gov.in/media_isro/pdf/AnnualReport/Annual_Report_2025_26_Eng_29042026_Rev.pdf). |
| XPoSat | ISRO | `operational` по [Annual Report 2025–26](https://www.isro.gov.in/media_isro/pdf/AnnualReport/Annual_Report_2025_26_Eng_29042026_Rev.pdf). |

## 5. Наземные обсерватории

| Инструмент | Оператор и география | Состояние / роль |
|---|---|---|
| BTA 6 м и RATAN-600 | САО РАН, Россия | `operational`; расписания 2026–2027 подтверждают продолжение работы. [САО РАН](https://www.sao.ru/Doc-en/). |
| Rubin / LSST | NSF NOIRLab + DOE SLAC, Чили | `operational`; десятилетний LSST начался 2026-06-30. Поддерживает обнаружение астероидов и быстрые оповещения о транзиентах. [Rubin](https://rubinobservatory.org/news/action-rubin-lsst-begins). |
| VLA и VLBA | NRAO, США | `operational` как радиоинтерферометрические комплексы; без утверждения суточного графика каждой антенны. [NRAO](https://public.nrao.edu/telescopes/). |
| FAST | NAOC/CAS, Китай | `operational` как класс обсерватории; принадлежность подтверждена [NAOC](http://english.nao.cas.cn/), действующий портал — [FAST](https://fast.bao.ac.cn/). |
| LAMOST | NAOC/CAS, Китай | `operational` как класс оптического спектроскопического обзора по [NAOC](http://english.nao.cas.cn/). |
| GMRT | NCRA/TIFR, Индия | `operational`; 30 антенн по 45 м. [GMRT](https://www.gmrt.ncra.tifr.res.in/doc/GMRT_specs.pdf). |
| Devasthal 3,6 м | ARIES, Индия | `operational` как наземный оптический инструмент по [ARIES](https://www.aries.res.in/). |
| Effelsberg 100 м | MPIfR, Германия | `operational`; оператор MPIfR, не DLR. [MPIfR](https://www.mpifr-bonn.mpg.de/effelsberg). |
| ELT | ESO, Чили | `planned`: строительство продолжается; технический первый свет ожидается в марте 2029, научный — в конце 2030 года. [ESO](https://www.eso.org/public/announcements/ann25001/), [этап 2026](https://www.eso.org/public/announcements/ann26009/). |
| Nançay | Франция | `operational`: NenuFAR, радиогелиограф и декаметровая решётка. [Nançay](https://www.obs-nancay.fr/). |
| Pico dos Dias / SOAR | LNA, Бразилия; SOAR в Чили | `operational` как инфраструктура и приём заявок; SOAR — международный телескоп. [LNA](https://www.lna.br/). |
| Subaru 8,2 м | NAOJ, Гавайи | `operational`; японская обсерватория за пределами Японии. [NAOJ](https://www.nao.ac.jp/en/telescopes/subaru/). |
| Nobeyama 45 м | NAOJ, Япония | `operational`; радиотелескоп. [NAOJ](https://www.nao.ac.jp/en/telescopes/nobeyama45m/). |
| ALMA | Международное партнёрство, Чили; участие NAOJ | `operational`; не национальный одиночный телескоп Японии. [NAOJ](https://www.nao.ac.jp/en/telescopes/alma/). |

## 6. Лунные и марсианские роверы, посадки и пилотируемые планы

| Система | Статус | Обоснование |
|---|---|---|
| Curiosity | `operational` | Продолжает исследования Марса; Active Mission. [NASA](https://science.nasa.gov/mission/msl-curiosity/). |
| Perseverance | `operational` | Active Mission; в декабре 2026 года официальная лента отражает восстановление основного UHF-радио и возобновление научных операций. [NASA](https://science.nasa.gov/mission/mars-2020-perseverance/). |
| Pragyan / Chandrayaan-3 | `completed` | Цели выполнены, нагрузки работали один лунный день; переведён в sleep mode 2023-09-04. [ISRO](https://www.isro.gov.in/Chandrayaan3.html), [анализ данных](https://www.isro.gov.in/Ch3_Data_Utilisation_AO.html). |
| Yutu-2 / Chang'e-4 | `unknownCurrentStatus` | Историческая работа подтверждена, но найденный [материал CNSA](https://www.cnsa.gov.cn/english/n6465719/c6809758/content.html) не является свежим статусом конца 2026 года. |
| Zhurong / Tianwen-1 | `unknownCurrentStatus` | Первоначальные задачи выполнены; свежий выход из гибернации не подтверждён. [CNSA](https://www.cnsa.gov.cn/english/n6465719/c6812390/content.html). |
| SLIM / LEV-1 / LEV-2 | `completed` | Посадка 2024-01-20, малые роверы реально работали; активность SLIM завершена 2024-08-26. [JAXA SLIM](https://global.jaxa.jp/press/slim/), [LEV-2](https://www.ihub-tansa.jaxa.jp/english/LEV2_en.html). |
| IDEFIX / MMX | `inTransit` как полезная нагрузка | Ровер DLR/CNES летит в составе MMX, но ещё не работает на поверхности Фобоса. [JAXA](https://global.jaxa.jp/projects/activity/int/topics.html). |
| ExoMars Rosalind Franklin | `planned` | Разрабатываемая миссия; окна запуска в сентябре/декабре 2028 года, прибытие в 2030 году. Ровер не на Марсе. [ESA](https://explorationscience.esa.int/project/exomars-rosalind-franklin-rfm/). |
| Луна-25 | `failed` | Аппарат потерян 2023-08-19; не действующая станция и не ровер. [Роскосмос](http://www.roscosmos.ru/40091/). |
| Artemis II | `completed` | Запуск 2026-04-01, приводнение 2026-04-10. [NASA](https://www.nasa.gov/mission/artemis-ii/). |
| Artemis III | `planned` | План 2027 года: демонстрация на низкой околоземной орбите с Orion и коммерческими посадочными системами, не завершённая высадка. [NASA Artemis](https://www.nasa.gov/humans-in-space/artemis/). |
| Artemis IV | `planned` | Планируемая высадка в 2028 году; не наблюдаемое событие. [NASA Artemis](https://www.nasa.gov/humans-in-space/artemis/). |
| Moon Base | `planned` | Программа планирования инфраструктуры, не существующая база. [NASA](https://www.nasa.gov/moonbase/). |
| Gaganyaan | `planned` | Разработка пилотируемой программы по [ISRO Annual Report](https://www.isro.gov.in/media_isro/pdf/AnnualReport/Annual_Report_2025_26_Eng_29042026_Rev.pdf), не действующий сервис перевозки экипажей. |
| Chandrayaan-4 | `planned` | Будущая миссия в разработке по [ISRO Annual Report](https://www.isro.gov.in/media_isro/pdf/AnnualReport/Annual_Report_2025_26_Eng_29042026_Rev.pdf). |

Для России и Бразилии действующие лунные/марсианские роверы не вводятся. Исторические миссии можно использовать отдельно, но не как текущие возможности.

## 7. Титан, Европа и система Юпитера

| Миссия | Текущее состояние | Будущая цель |
|---|---|---|
| Europa Clipper | `inTransit`; запущен 2024-10-14, гравитационный пролёт Земли состоялся в декабре 2026 года. [NASA](https://science.nasa.gov/mission/europa-clipper/earth-flyby/). | Прибытие к Юпитеру в апреле 2030 года; 49 близких пролётов Европы при обращении вокруг Юпитера. Это **не орбитальный аппарат Европы**. [NASA](https://science.nasa.gov/mission/europa-clipper/). |
| JUICE | `inTransit`; запущен 2023-04-14, успешный пролёт Земли 2026-09-28. [ESA](https://www.esa.int/articles/about-us/directorates/science/juice/successful-earth-flyby-improves-juice-s-course-to-jupiter). | Прибытие к Юпитеру в июле 2031 года; два пролёта Европы в июле 2032 года, не орбита вокруг Европы. [ESA](https://www.esa.int/missions/about-us/directorates/science/juice). |
| Dragonfly | `planned`; Future Mission, сборка и испытания продолжаются. | Запуск не ранее июля 2028 года, прибытие к Титану в конце 2034 года. Аппарат ещё не на Титане. [NASA](https://science.nasa.gov/mission/dragonfly/). |

## 8. Астероиды и планетарная защита

| Миссия / программа | Статус и подтверждённый этап |
|---|---|
| Tianwen-2 | `operational`: запуск 2025-05-29, сближение с 2016 HO3 в начале июля 2026 года, первый отбор образцов 2026-12-05. Возвращение к Земле в апреле 2027 года — план, не завершённый факт. [CNSA](https://www.cnsa.gov.cn/english/n6465652/n6465653/c10820726/content.html). |
| Hera | `operational`: прибыла к Didymos/Dimorphos в ноябре 2026 года и активно исследует систему; свежие наблюдения опубликованы 2026-12-14. [ESA Hera](https://www.esa.int/missions/about-us/directorates/operations/space-safety/hera), [декабрьский результат](https://www.esa.int/articles/about-us/directorates/operations/space-safety/hera/dimorphos-asteroid-casts-shade-on-its-didymos-parent). |
| OSIRIS-APEX | `inTransit`; Active Mission, встреча с Apophis ожидается в 2029 году. [NASA](https://science.nasa.gov/mission/osiris-apex/). |
| Hayabusa2 Extended | `inTransit`; пролёт Torifune состоялся 2026-07-05, цель 1998 KY26 в 2031 году остаётся будущей. [JAXA/ISAS](https://www.isas.jaxa.jp/en/missions/spacecraft/current/hayabusa2.html). |
| MMX | `inTransit`: запуск на H3 F10 2026-10-20, начальная критическая фаза завершена 2026-10-21, в декабре получены изображения. Операции у Фобоса ещё впереди. [JAXA Press 2026](https://global.jaxa.jp/press/). |
| DART | `completed`: демонстрация кинетического воздействия на Dimorphos в сентябре 2022 года; научная планетарная защита, не ASAT. [NASA Planetary Defense](https://science.nasa.gov/planetary-defense-neoo/). |
| NEO Surveyor | `planned`: Future Mission, интеграция и испытания; запуск не ранее сентября 2027 года. Инфракрасный поиск NEO ещё не работает как космический телескоп. [NASA](https://science.nasa.gov/mission/neo-surveyor/). |
| Ramses | `planned`: разработка ESA/JAXA для исследования Apophis в контексте 2029 года, не аппарат у астероида. [ESA Planetary Defence](https://www.esa.int/about-us/directorates/operations/space-safety/planetary-defence). |

## 9. Противоспутниковые возможности — только стратегический уровень

Основной независимый источник — [Secure World Foundation, 2026 Global Counterspace Capabilities Report](https://www.swfound.org/publications-and-reports/2026-global-counterspace-capabilities-report), опубликован 2026-04-08 и охватывающий события через февраль 2026 года.

В модель включены только четыре публично подтверждённые исторические записи:

| Страна | Год | Событие |
|---|---:|---|
| Китай | 2007 | FY-1C |
| США | 2008 | USA-193 |
| Индия | 2019 | Mission Shakti |
| Россия | 2021 | Cosmos-1408 |

Для Германии, Франции, Бразилии и Японии кинетическая ASAT-демонстрация не заявляется. Учения, мониторинг космической обстановки и общие оборонные программы не приравниваются к кинетическому перехвату. Непроверенные сообщения декабря 2026 года о новых испытаниях не включены.

**Исключены:** орбиты перехвата, дальности, процедуры наведения, тактика, уязвимости конкретных систем и инструкции по применению. Для игры достаточно абстрактных последствий: дипломатический кризис, новые фрагменты, предупреждения операторам и прерывание сервисов.

## 10. Орбитальный мусор и устойчивость

[ESA Space Environment Report 2026](https://www.esa.int/articles/esa-space-environment-report-2026) опубликован 2026-09-14 и использует данные до конца 2025 года. Поэтому здесь нет «текущего» числа объектов без датированной таблицы.

**Источники риска:** взрывы и разрушения, столкновения, высвобождаемые объекты, неработающие аппараты/разгонные блоки и исторические разрушающие ASAT-события.

**Последствия:** повреждение или потеря аппаратов, новые фрагменты, манёвры уклонения, нагрузка на службы слежения, перерывы связи/навигации/наблюдений, риск при входе в атмосферу, ответственность и необходимость обмена данными.

**Меры:** планирование смягчения на всём жизненном цикле, ограничение выделяемых объектов, предотвращение взрывов, пассивация, post-mission disposal/PMD, предотвращение столкновений, координация движения, улучшение trackability и развитие активного удаления. Основа — [IADC Space Debris Mitigation Guidelines, Rev. 4, 2025-01-16](https://www.iadc-home.org/documents_public/file_down/id/5836).

Эффект Кесслера следует моделировать как **риск самоподдерживающегося роста фрагментации**, а не как уже неизбежную мгновенную цепную реакцию во всех областях орбиты.

## 11. Пробелы и запрет на ложную точность

1. **Российские будущие сроки:** старые даты «Луны-26/27» и РОС требуют новых официальных решений; актуальное расписание не установлено.
2. **Yutu-2 и Zhurong:** нужна свежая официальная карточка состояния; до неё сохраняется `unknownCurrentStatus`.
3. **Серии RUS/CHN:** нужны датированные эксплуатационные ведомости, если игре потребуется состояние конкретного спутника.
4. **Amazonia-1:** архив INPE не заменяет технический статус аппарата.
5. **CSO:** подтверждены серия и запуск CSO-3, но не состояние каждого аппарата на срезе.
6. **GOSAT/Himawari:** RA JAXA и потоки JMA не образуют полную поаппаратную таблицу.
7. **Коммерческие группировки:** live-страница и маркетинговые числа не заменяют датированный независимый срез.
8. **Наземные телескопы:** статус учреждения не гарантирует наблюдение в конкретную ночь; нужен журнал/расписание.
9. **Counterspace после февраля 2026:** требуется новый официальный или независимый датированный источник; слухи не добавляются.

## 12. Вымышленные игровые крючки

Все события, новые объекты и участники ниже вымышлены. В JSON каждый сценарий имеет `fiction: true` и ссылки на реальные сущности только как на контекст.

| Сценарий | Игровая задача |
|---|---|
| **Координация нового NEO** | Распределить подтверждающие наблюдения после вымышленного сигнала Rubin, отличить действующие инструменты от будущих NEO Surveyor/Ramses и организовать международный обмен данными. |
| **Связь при предупреждении о мусоре** | Сохранить вымышленные метеорологические и навигационные сервисы, выбирая маршруты между существующим TDRS и коммерческой инфраструктурой; не моделировать разрушение реальных аппаратов. |
| **Международная лунная доставка** | Заключить вымышленный CLPS-контракт и управлять риском поставщика, не считая Artemis III/IV или Moon Base уже доступными. |
| **Раздельные приборы «Спектра-РГ»** | Учесть safe mode eROSITA и доступность ART-XC, затем выбрать дополнительные вымышленные заявки к другим обсерваториям. |
| **Логистика MMX/IDEFIX** | Готовить будущее развёртывание во время круиза, не перемещая ровер на Фобос до прибытия реальной миссии. |
| **Восстановление сети наблюдений** | Собрать оптические и радиоданные вымышленного транзиента через обсерватории разных стран с учётом их географии и принадлежности. |

Эти крючки используют реальные статусы как ограничения дизайна, но не обещают доступ к реальным системам, не вводят реальных персонажей и не являются прогнозами миссий после 2026-12-26.
