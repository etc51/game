# SOVEREIGN VECTOR — Difficulty API

Пространство имён: `SovereignVector.Difficulty`.

Модуль содержит только неизменяемые GAME-настройки и чистые вычисления. Он не использует `UnityEngine`, не ссылается на `SovereignVector.Core`, не содержит RNG, не меняет состояние кампании и ничего не запускает автоматически. Длительность всех профилей — ровно 24 месяца.

## 1. Типы и точные публичные сигнатуры

### `DifficultyId`

```csharp
public enum DifficultyId
{
    Easy = 0,
    Normal = 1,
    Hard = 2
}
```

Числовые значения стабильны и предназначены для сохранения. Для UI доступны строки `Easy`, `Normal`, `Hard` без учёта регистра через `DifficultyCatalog.TryGet`.

### `DifficultyDefinition`

Публичного конструктора нет; экземпляры создаёт только `DifficultyCatalog`.

```csharp
public sealed class DifficultyDefinition
{
    public DifficultyId Id { get; private set; }
    public string DisplayName { get; private set; }
    public string Description { get; private set; }
    public int CampaignMonths { get; private set; }
    public DifficultyModifiers Modifiers { get; private set; }
}
```

`CampaignMonths == 24`. `DisplayName`: `Лёгкий`, `Средний`, `Сложный`. Ссылки на определения и их модификаторы можно безопасно переиспользовать: публичных операций изменения нет.

### `DifficultyModifiers`

Публичного конструктора нет; экземпляры создаёт только `DifficultyCatalog`.

```csharp
public sealed class DifficultyModifiers
{
    public const int MinimumLunarReliability = 5;
    public const int MaximumLunarReliability = 95;

    public int StartingTreasuryDelta { get; private set; }
    public int MonthlyIncomeDelta { get; private set; }
    public int EmergencyReserveAmount { get; private set; }
    public int MinimumLunarReadiness { get; private set; }
    public int MinimumLunarIndustry { get; private set; }
    public int MinimumLunarResearch { get; private set; }
    public int LunarReliabilityDelta { get; private set; }
    public int AiActionIntervalMonths { get; private set; }
    public int AiDecisionQualityPercent { get; private set; }
    public int AiBonusActionEveryMonths { get; private set; }
    public int CrisisPenaltyPercent { get; private set; }
    public int HintCountPerDecision { get; private set; }

    public int GetStartingTreasury(int countryBaseTreasury);
    public int GetMonthlyIncome(int baseIncome);
    public int ApplyLunarReliability(int baseReliability);
    public int ScaleCrisisStatPenalty(int basePenalty);
    public bool ShouldRunAiAction(int month);
    public bool ShouldRunAiBonusAction(int month);
    public bool UsePreferredAiAction(int percentRoll);
}
```

Вычисления:

```text
GetStartingTreasury = clamp(countryBaseTreasury + StartingTreasuryDelta, 0, 100)
GetMonthlyIncome    = clamp(baseIncome + MonthlyIncomeDelta, 1, 100)
ApplyLunarReliability = clamp(baseReliability + LunarReliabilityDelta, 5, 95)
ScaleCrisisStatPenalty = -min(100,
    floor((abs(basePenalty) * CrisisPenaltyPercent + 50) / 100))
ShouldRunAiAction(month) = month % AiActionIntervalMonths == 0
ShouldRunAiBonusAction(month) =
    AiBonusActionEveryMonths > 0 && month % AiBonusActionEveryMonths == 0
UsePreferredAiAction(percentRoll) = percentRoll <= AiDecisionQualityPercent
```

Для нулевого `basePenalty` результат всегда `0`. Масштабирование штрафов целочисленное, половины округляются от нуля.

Аргументы вне диапазонов вызывают `ArgumentOutOfRangeException`:

| Метод | Допустимый аргумент |
|---|---|
| `GetStartingTreasury` | `countryBaseTreasury`: 0…100 |
| `GetMonthlyIncome` | `baseIncome`: 1…100 |
| `ApplyLunarReliability` | `baseReliability`: 0…100 |
| `ScaleCrisisStatPenalty` | `basePenalty`: −100…0 |
| `ShouldRunAiAction`, `ShouldRunAiBonusAction` | `month`: 1…24 |
| `UsePreferredAiAction` | `percentRoll`: 1…100 |

### `DifficultyCatalog`

```csharp
public static class DifficultyCatalog
{
    public static IReadOnlyList<DifficultyDefinition> All { get; }
    public static DifficultyDefinition Default { get; }
    public static DifficultyDefinition Get(DifficultyId id);
    public static bool TryGet(string id, out DifficultyDefinition definition);
}
```

- `All` содержит `Easy`, `Normal`, `Hard` в этом порядке и является `ReadOnlyCollection<DifficultyDefinition>` через интерфейс `IReadOnlyList`.
- `Default` возвращает `Normal`.
- `Get` возвращает общий неизменяемый экземпляр; неизвестное значение enum вызывает `ArgumentOutOfRangeException`.
- `TryGet` принимает `Easy`, `Normal`, `Hard` без учёта регистра. Для `null`, пустой или неизвестной строки возвращает `false` и устанавливает `definition = null`.

## 2. Таблица GAME-параметров

| Параметр | Easy | Normal | Hard |
|---|---:|---:|---:|
| `StartingTreasuryDelta` | +8 | 0 | −4 |
| `MonthlyIncomeDelta` | +1 | 0 | −1 |
| `EmergencyReserveAmount` | 24 | 18 | 15 |
| `MinimumLunarReadiness` | 35 | 40 | 45 |
| `MinimumLunarIndustry` | 40 | 45 | 45 |
| `MinimumLunarResearch` | 40 | 45 | 45 |
| `LunarReliabilityDelta`, процентные пункты | +8 | 0 | −6 |
| `AiActionIntervalMonths` | 2 | 1 | 1 |
| `AiDecisionQualityPercent` | 70 | 85 | 100 |
| `AiBonusActionEveryMonths`; 0 — нет | 0 | 0 | 6 |
| `CrisisPenaltyPercent` | 75 | 100 | 125 |
| `HintCountPerDecision` | 3 | 2 | 1 |

Normal сохраняет текущие базовые стартовые бюджеты, доход, пороги запуска 40/45/45, надёжность и ежемесячный основной ход ИИ. Резерв и подсказки — новые интеграционные возможности, а не скрытое изменение старых правил.

## 3. Минимальное использование

```csharp
using SovereignVector.Difficulty;

DifficultyDefinition selected = DifficultyCatalog.Get(DifficultyId.Normal);
DifficultyModifiers modifiers = selected.Modifiers;

int startingTreasury = modifiers.GetStartingTreasury(countryBaseTreasury);
int monthlyIncome = modifiers.GetMonthlyIncome(baseIncome);
int reliability = modifiers.ApplyLunarReliability(baseReliability);
```

Выбор из строки UI:

```csharp
DifficultyDefinition selected;
if (!DifficultyCatalog.TryGet(menuValue, out selected))
    selected = DifficultyCatalog.Default;
```

## 4. Рекомендации по минимальной интеграции

Все перечисленные изменения относятся к последующей интеграции; этот модуль сам не меняет существующие файлы.

1. **Выбор и сохранение.** Выбирайте `DifficultyId` до `StartNew`. Сохраняйте его и остаток резерва в состоянии кампании. Не меняйте gameplay-сложность посреди сохранённой партии; переключение объёма подсказок можно разрешить отдельно.
2. **Стартовые архетипы.** Для игрока замените только казну на `GetStartingTreasury(definition.Treasury)`. Не масштабируйте `Legitimacy`, `Cohesion`, `Industry`, `Energy`, `Research`, `Defense`, `Influence`, цели, обязательные флаги и финальные страновые требования. Аддитивный сдвиг сохраняет разницу стартовых бюджетов стран.
3. **Доход.** В месячной экономике игрока сначала вычислите текущий базовый `1 + Industry / 50`, затем вызовите `GetMonthlyIncome`. Доход ИИ остаётся базовым. В 24-месячной кампании 23 доходных перехода: месяцы 2…24.
4. **Резерв.** `EmergencyReserveAmount` — одноразовый запас игрока, а не автоматическое спасение и не ежемесячный доход. Переводите его в казну только явной командой, уменьшайте сохраняемый остаток и не пополняйте между актами. Использование не гарантирует победу и само по себе не восстанавливает мандат или согласие.
5. **Лунный запуск.** Подставьте три минимальных порога вместо базовых 40/45/45. После существующей формулы надёжности вызовите `ApplyLunarReliability`, затем используйте уже рассчитанное значение в preview и в ключе броска. Стоимость архитектур и запуска, страновые финальные требования и правило одного запуска не меняются.
6. **Темп ИИ.** Основной ход выполняйте только при `ShouldRunAiAction(State.Month)`. При `ShouldRunAiBonusAction(State.Month)` Hard получает второе экономическое решение в месяцы 6/12/18/24. Каждое решение независимо проверяет легальность и полную стоимость; никаких скрытых ресурсов. Проверку уже выполненной миссии не повторяйте.
7. **Качество ИИ.** Сохраните аварийные приоритеты резерва, согласия и снабжения. Для остальных легальных экономических решений используйте независимый детерминированный бросок 1…100: при `UsePreferredAiAction(roll) == true` выбирайте текущий акт-зависимый приоритет, иначе — допустимую альтернативу существующего взвешенного выбора. Не используйте этот параметр для торговых ограничений, юридических событий или чтения будущего RNG.
8. **Кризисы.** `ScaleCrisisStatPenalty` применяйте только к отрицательным числовым штрафам к игровым индексам в кризисных решениях. Не применяйте к `country.treasury`, стоимости действий, requirements, весам и частоте событий, задержкам, положительным эффектам, флагам, юридическим исходам или арестам. Для диапазона масштабируйте оба отрицательных конца до броска и сразу показывайте пересчитанный preview. Обязательные события сохраняют исходные денежные требования и варианты прохождения.
9. **Подсказки.** Показывайте не более `HintCountPerDecision` рекомендательных строк. Цена, требования, диапазоны эффектов, надёжность и причины поражения обязаны оставаться видимыми на всех уровнях; подсказки не выбирают решение автоматически.
10. **Детерминизм.** Модуль не создаёт броски. Все новые броски качества ИИ должны получать стабильные ключи из существующего seed, страны, месяца, номера основного/бонусного решения и назначения `ai_quality`; порядок UI не должен влиять на результат.

## 5. Границы сложности

- Easy не даёт 100% надёжности, не отменяет долговой, внутренний и эскалационный провалы и не гарантирует выполнение страновых целей.
- Hard не увеличивает стоимость обязательных событий, сохраняет доход минимум 1 и одноразовый резерв 15, а надёжность ограничена диапазоном 5…95%.
- Ни один уровень не назначает случайные юридические исходы или аресты и не содержит API для их изменения.
- Сложность не заменяет страновые стартовые архетипы и не уравнивает их финальные требования.
- Все числа являются игровыми параметрами `GAME`, а не реальной статистикой или прогнозом.

## 6. Автономные self-tests

Файл: `Assets/Tests/Difficulty/DifficultySelfTests.cs`. Пространство имён: `SovereignVector.DifficultyTests`.

```csharp
public static class DifficultySelfTests
{
    public static void RunAll();
    public static void CatalogContainsThreeImmutableDefinitions();
    public static void NormalMatchesBaseline();
    public static void CountryStartingProfilesKeepTheirDistances();
    public static void TwentyFourMonthEconomyIsOrdered();
    public static void EasyDoesNotGuaranteeLunarSuccess();
    public static void HardRetainsFeasibleLunarAccess();
    public static void AiPaceAndQualityAreOrdered();
    public static void CrisisScalingIsOrderedAndBounded();
    public static void HintsRemainSupplemental();
    public static void InvalidArgumentsAreRejected();
}
```

`RunAll()` последовательно вызывает все проверки и возвращает `void` при успехе. Ошибка проверки выбрасывает `InvalidOperationException`; неверные аргументы в специальных проверках ожидаются как `ArgumentOutOfRangeException` или `NotSupportedException` для записи в каталог.

Для запуска достаточен чистый C# runner с исходниками `Assets/Scripts/Difficulty/*.cs` и `Assets/Tests/Difficulty/DifficultySelfTests.cs`. Unity, Unity Test Framework, NUnit, сцена и рендер не нужны. На текущем ПК компиляция и выполнение тестов не проводились.
