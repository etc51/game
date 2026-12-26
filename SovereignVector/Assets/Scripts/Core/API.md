# SOVEREIGN VECTOR — интеграция чистого C# ядра

Пространство имён: `SovereignVector.Core`.

Ядро не зависит от сцены, камеры, UI, Input System, карты и сторонних пакетов. Все видимые названия, пояснения, события и сообщения находятся на ru-RU. Все числа являются игровыми параметрами альтернативной истории, а не реальной статистикой. Игровые индексы ограничены диапазоном 0…100; двусторонние отношения — −100…100.

## 1. Состав

- `CoreDTO.cs` — сериализуемые `JsonUtility` DTO: `CampaignState`, `CountryState`, `CountryDefinition`, `EventDefinition`, `ChoiceDefinition`, `Effect` и вспомогательные модели.
- `DeterministicRandom.cs` — Xorshift32 для месячных ходов и стабильные ключевые броски для решений и миссий.
- `CountryCatalog.cs` — восемь профилей, стартовые параметры, цели и страновые финальные требования.
- `EventCatalog.cs` — восемь актов, восемь внутренних кризисов, страновые решения и возвращающиеся события.
- `ActionCatalog.cs` — пять экономических действий и шесть коалиций.
- `CampaignEngine*.cs` — состояние, события, тики, ИИ, действия, отложенные эффекты, миссия и финалы.
- `SaveService.cs` — JSON-файлы в `Application.persistentDataPath/Saves`.
- `Assets/Tests/Core/CoreSelfTests.cs` — автономные проверки без NUnit; файл сам ничего не запускает.

## 2. Минимальное подключение

```csharp
using SovereignVector.Core;

var engine = new CampaignEngine();
engine.StateChanged += OnStateChanged;
engine.LogAdded += OnLogAdded;
engine.OperationStarted += OnOperationStarted;
engine.MissionResolved += OnMissionResolved;

CampaignState state = engine.StartNew("RUS", 12345);
EventDefinition current = engine.TryGetCurrentEvent();
```

`StartNew(string iso3, int seed)` возвращает новый `CampaignState` с `DifficultyId.Normal`. Явный выбор до старта выполняется через `StartNew(string iso3, int seed, SovereignVector.Difficulty.DifficultyId difficultyId)`. Поддерживаются только `RUS`, `USA`, `CHN`, `IND`, `DEU`, `FRA`, `BRA`, `JPN`, без учёта регистра. Неподдерживаемый код вызывает `ArgumentException`. Поля `CampaignState.DifficultyId` и `CampaignState.EmergencyReserveRemaining` сериализуются; подробности интеграции приведены в `DifficultyIntegration.md`.

`engine.State` — текущее изменяемое ядром состояние. Интеграционный код должен рассматривать его как read-only и изменять игру только командами движка. Ссылки на DTO и списки не являются глубокими неизменяемыми снимками.

## 3. События и месячный цикл

```csharp
EventDefinition current;
if (engine.TryGetCurrentEvent(out current))
{
    foreach (ChoiceDefinition choice in current.Choices)
    {
        string reason;
        bool available = engine.CanAfford(choice, out reason);
        // Показать choice.Text, choice.Preview и reason, если вариант недоступен.
    }
}

bool applied = engine.ApplyChoice("advisor_internal");
string error = engine.LastError;

bool advanced = engine.AdvanceMonth();
```

Доступны две формы чтения события:

- `EventDefinition TryGetCurrentEvent()` — возвращает текущее определение или `null`;
- `bool TryGetCurrentEvent(out EventDefinition definition)` — стандартная форма с результатом.

`ApplyChoice(string choiceId)` применяет вариант только текущего события. Форма `ApplyChoice(string choiceId, out string reason)` возвращает причину отказа. `GetChoiceUnavailableReason(string choiceId)` даёт такое же объяснение для UI без применения решения.

`AdvanceMonth()` имеет форму `AdvanceMonth(out string reason)`. Переход блокируется, пока очередь `PendingEventIds` не пуста. Нельзя молча пропустить обязательное событие.

- 24 месяца, 8 актов, по 3 месяца на акт.
- Акт вычисляется как `((Month - 1) / 3) + 1`.
- Акты 1, 3, 6 и 8 содержат два последовательных решения.
- После решения диапазоновый бросок и его выпавшее значение попадают в журнал.
- Каждый месяц все семь неигровых стран получают базовый доход. Основной ход зависит от `ShouldRunAiAction(State.Month)`: Normal/Hard — ежемесячно, Easy — в чётные месяцы. Hard получает второе экономическое решение в месяцы 6/12/18/24. Торговля, отношения и лунный запуск выполняются только в основной ход.
- Отрицательные штрафы игрока к игровым индексам в `ApplyChoice` масштабируются через `ScaleCrisisStatPenalty`; деньги, положительные эффекты, отношения, флаги и события исключены. Оба отрицательных конца диапазона пересчитываются до броска.
- Отложенные эффекты и события исполняются в указанный месяц. Случайное значение отложенного эффекта определяется после масштабирования в момент исходного выбора и сохраняется как уже рассчитанное значение.
- Переход за пределы месяца 24 без успешной миссии завершает кампанию поражением.

## 4. Экономика, дипломатия, торговля и инцидент

### Экономические действия

```csharp
IReadOnlyList<ActionDefinition> actions = engine.GetEconomicActions();
string reason;
if (engine.CanAfford("space", out reason))
    engine.PerformEconomicAction("space", out reason);
```

ID и эффекты:

| ID | Стоимость | Основной эффект |
|---|---:|---|
| `industry` | 8 | Производство +7, снабжение −1 |
| `energy` | 7 | Снабжение +8 |
| `welfare` | 6 | Согласие +6, мандат +3 |
| `research` | 8 | Исследования +8, гонка ИИ +3 |
| `space` | 10 | Лунная готовность +9, программа +9, исследования +2 |

Разрешено одно экономическое действие игрока за месяц. Действие можно выполнять до или после текущего события. Есть формы `PerformEconomicAction(id)` и `PerformEconomicAction(id, out reason)`.

Стартовая казна и месячный доход игрока рассчитываются через модификаторы выбранной сложности. Одноразовый резерв используется явно:

```csharp
bool used = engine.UseEmergencyReserve(out reason);
```

Положительный остаток переводится в казну один раз и обнуляется. При успехе вызываются журнал и `StateChanged`; повторный, нулевой или отрицательный остаток отклоняется.

### Переговоры

```csharp
bool ok = engine.Negotiate("JPN", out reason);
```

Стоимость 4; отношения +12, влияние +3, исследования +2. Повторный технологический договор с тем же партнёром запрещён. При действующих торговых ограничениях переговоры недоступны. Договоры учитываются целями IND и BRA.

### Торговые ограничения

```csharp
engine.SetTradeRestriction("USA", true, out reason);  // ввести
engine.SetTradeRestriction("USA", false, out reason); // снять
```

Введение стоит 3, меняет отношения и напряжение и создаёт дополнительный расход 3 в следующем месяце. Ограничения взаимны в состоянии обеих стран. Снятие улучшает отношения и снижает напряжение.

### Ограниченный военный инцидент

```csharp
engine.ResolveMilitaryIncident("incident_investigate", out reason);
engine.ResolveMilitaryIncident("resolution_fault", out reason);
```

Метод является точной командой над двухшаговым событием акта 6; те же варианты можно применять через `ApplyChoice`. Сначала выбирается сдерживание, затем формула завершения. Тактический бой и управление юнитами не моделируются. `OperationStarted` сообщает UI о шаге инцидента.

## 5. Лунная миссия и финалы

```csharp
string reason;
if (engine.CanLaunchLunarMission(out reason))
{
    MissionResult preview = engine.GetLunarMissionPreview();
    int reliability = engine.GetLunarReliability();
    bool started = engine.LaunchLunarMission(out reason);
}
```

Публичные методы:

- `bool CanLaunchLunarMission(out string reason)`;
- `int GetLunarMissionCost()`;
- `int GetLunarReliability()`;
- `MissionResult GetLunarMissionPreview()`;
- `bool LaunchLunarMission()` и `bool LaunchLunarMission(out string reason)`.

Запуск доступен в акте 8 после выбора архитектуры и последнего вклада. Минимальные требования Normal: готовность 40, производство 45, исследования 45 и достаточный бюджет. Easy использует 35/40/40, Hard — 45/45/45. Бросок от 1 до 100 успешен при значении не выше надёжности.

Надёжность учитывает готовность, производство, исследования, коалиционную архитектуру, проверку ИИ, собственный модуль, долги ИИ, напряжение и торговые ограничения. После базовой формулы применяется модификатор сложности игрока. Итог ограничен 5…95%; лунный ИИ сохраняет базовую формулу.

После запуска кампания завершается:

- `ending_shared_orbit` — победа через сохранённую коалицию и совместную/сетевую архитектуру;
- `ending_sovereign_vector` — победа через независимый запуск и повышенные требования 70 к производству, исследованиям и готовности;
- `ending_survival_without_vector` — технический успех без полной победы;
- `ending_failed_launch` — неудачный запуск или истёкший срок;
- отдельно предусмотрены внутренний распад, долговой кризис и неуправляемая эскалация.

Для победы нужны минимум две из трёх целей и страновая проверка. Цели с заданным контрольным актом фиксируются один раз; финальные цели оцениваются при запуске.

`MissionResolved` вызывается только для миссии игрока. Запуски ИИ видны через `LogAdded` и `OperationStarted`.

## 6. Сохранение и загрузка

```csharp
string reason;
bool saved = engine.Save("основной_1", out reason);
bool loaded = engine.Load("основной_1", out reason);
```

Путь по умолчанию:

```text
Application.persistentDataPath/Saves/<слот>.json
```

`SaveService` также можно использовать отдельно:

```csharp
var saves = new SaveService();
CampaignState loadedState;
bool ok = saves.TryLoad("основной_1", out loadedState, out reason);
if (ok)
    engine.Load(loadedState, out reason);
```

Имя слота: до 48 символов, только буквы, цифры, `-` и `_`. Сохраняются страна, сложность, остаток резерва, месяц/акт, все показатели, отношения, ограничения, очереди событий, флаги, история решений, отложенные эффекты, цели, операции, миссия и состояние RNG. Версия формата остаётся `CampaignState.CurrentSaveVersion == 1`. При `Load` старые записи без новых полей получают Normal и полный резерв Normal; сохранённый нулевой остаток новых записей не восполняется.

`AutoSaveSlot` по умолчанию пуст. Если задать имя слота, движок сохраняется при входе в новый акт:

```csharp
engine.AutoSaveSlot = "авто_акты";
```

Ошибка автосохранения записывается в журнал и не откатывает игровой тик.

## 7. События движка

- `Action<CampaignState> StateChanged` — после команды, изменившей состояние;
- `Action<LogEntry> LogAdded` — для каждой новой записи, включая ходы ИИ;
- `Action<OperationState> OperationStarted` — экономика, дипломатия, торговля, инцидент и запуски;
- `Action<MissionResult> MissionResolved` — результат миссии игрока.

События C# не сериализуются. Подписки нужно восстановить после создания движка. Обработчики вызываются синхронно; исключение обработчика не перехватывается ядром.

## 8. Детерминизм

- Ходы ИИ используют Xorshift32; текущее состояние генератора находится в `CampaignState.RngState`.
- Решения используют стабильный ключ из seed, страны, месяца, ID события, ID решения, ID исхода и индекса эффекта.
- Качество ИИ использует отдельный ключ `ai_quality:<ISO3>:<месяц>:<номер решения>` и не меняет состояние Xorshift32.
- Поддерживаются `uniform` и симметричная `triangular` свёртка.
- При равных границах диапазона бросок не меняет значение.
- Одинаковый seed и одинаковая последовательность команд дают одинаковое состояние. Изменение команд или их порядка закономерно меняет ход ИИ и ключи последующих решений.

## 9. Автономные проверки

`SovereignVector.CoreTests.CoreSelfTests.RunAll()` проверяет старт всех стран, воспроизводимость, ходы ИИ, отложенные эффекты, JSON round-trip, миссию, дедлайн, модификаторы сложности, одноразовый резерв, кризисные штрафы и нормализацию legacy save v1. Нужен только Unity C# и `JsonUtility`; NUnit не используется. Проверки не выполняются автоматически при импорте.

## 10. Известные ограничения

- Это самодостаточное игровое ядро вертикального среза, а не весь текстовый объём и не полная реализация внешнего `scenario-schema.json`. Контент задан C#-каталогами и доступен как DTO.
- Нет UI, карты, Editor-скриптов, тактического боя, отдельного лунного симулятора и сетевого режима.
- ИИ — детерминированная эвристика с ежемесячными решениями, а не долгосрочный планировщик.
- Одновременно существует одна основная коалиция; повторные возвращающиеся события с тем же ID показываются один раз.
- Сохранение — обычная прямая запись JSON, без шифрования, облачной синхронизации, миграций версий и транзакционной замены файла.
- Мультитендовая синхронизация не реализована: вызывайте движок из одного потока Unity.
- По требованию переноса разработки на другой ПК Unity, Editor, player, компиляция и тесты на текущей машине не запускались; выполнение `CoreSelfTests.RunAll()` остаётся шагом интеграции на целевом ПК.
