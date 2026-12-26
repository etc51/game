# Интеграция Difficulty в Core

## Публичный контракт

```csharp
using SovereignVector.Difficulty;

public CampaignState CampaignEngine.StartNew(string iso3, int seed);
public CampaignState CampaignEngine.StartNew(string iso3, int seed, DifficultyId difficultyId);
public bool CampaignEngine.UseEmergencyReserve(out string reason);
```

`StartNew(iso3, seed)` делегирует в перегрузку с `DifficultyId.Normal`. Неизвестное значение enum отклоняется через `DifficultyCatalog.Get`.

В `CampaignState` добавлены сериализуемые поля:

```csharp
public string DifficultyId;
public int EmergencyReserveRemaining;
```

`DifficultyId` хранит канонические строки `Easy`, `Normal`, `Hard`. Значение выбирается до старта и не меняется командами движка во время кампании.

## Экономика игрока

- Стартовая казна игрока: `GetStartingTreasury(CountryDefinition.Treasury)`; остальные показатели архетипа и все стартовые казны ИИ не меняются.
- Месячный доход игрока: `GetMonthlyIncome(1 + Industry / 50)`; доход ИИ остаётся базовым.
- `UseEmergencyReserve` — единственная команда использования одноразового резерва. Она требует активную кампанию, положительный остаток и незаполненную казну. Весь остаток расходуется один раз; зачисление ограничено свободным местом казны до 100. Команда пишет журнал `Резерв`, вызывает `StateChanged`, не восстанавливает мандат/согласие и не гарантирует победу.

## Лунная миссия

`CanLaunchLunarMission` использует `MinimumLunarReadiness`, `MinimumLunarIndustry`, `MinimumLunarResearch` выбранного профиля. `GetLunarReliability` сначала вычисляет прежнюю базовую формулу игрока, затем вызывает `ApplyLunarReliability`; тот же результат используется в preview и ключе запуска. Стоимости, страновые финальные требования и лунный ИИ не изменены.

## ИИ

- Основной ход: `ShouldRunAiAction(State.Month)`.
- Дополнительное экономическое решение: `ShouldRunAiBonusAction(State.Month)`; у Hard это месяцы 6, 12, 18 и 24.
- Аварийные приоритеты `reserve`, `welfare`, `energy` выполняются до проверки качества.
- Остальные решения получают независимый бросок `DeterministicRandom.PercentRoll` и `UsePreferredAiAction`.
- Ключ качества: `ai_quality:<ISO3>:<месяц>:<0 для основного / 1 для бонусного>`; seed передаётся отдельно в `PercentRoll`.
- Каждое решение проверяет допустимость и полную стоимость до применения. Бонус не повторяет торговлю, дипломатию или проверку лунной миссии.
- Взвешенный бросок и правила торговли/отношений основного хода не связаны с проверкой качества.

## Кризисные штрафы

`ApplyChoice` создаёт копию эффекта и вызывает `ScaleCrisisStatPenalty` отдельно для каждого отрицательного конца до `RollEffect`. Поэтому отложенный эффект сохраняет уже масштабированный выпавший результат.

Масштабируются только отрицательные `add`-эффекты игрока:

- `country.*`, кроме `country.treasury`;
- `run.global_tension`;
- `run.ai_race`;
- `run.lunar_readiness`.

Положительные эффекты, деньги, стоимость, requirements, отношения, флаги, коалиции, события и задержки не меняются. Исходные определения каталога не мутируются. Журнал броска показывает пересчитанный диапазон; отдельный UI preview остаётся задачей UI-интеграции.

## Save v1

`CampaignState.CurrentSaveVersion` остаётся `1`.

При `CampaignEngine.Load`:

- отсутствующее или неизвестное `DifficultyId` означает legacy/ненормализованную запись: назначаются `Normal` и полный резерв Normal (`18`);
- известное значение приводится к каноническому регистру;
- остаток известного профиля ограничивается диапазоном `0…EmergencyReserveAmount`;
- сохранённый нулевой остаток новой партии остаётся нулём и не восполняется.

## Автономные проверки

`SovereignVector.CoreTests.CoreSelfTests.RunAll()` дополнительно вызывает:

- `DifficultyStartAndMonthlyIncome()`;
- `EmergencyReserveIsExplicitAndSingleUse()`;
- `DifficultyLunarModifiers()`;
- `DifficultyAiPaceAndDeterminism()`;
- `CrisisPenaltiesAreScaledBeforeRollAndScheduling()`;
- `LegacyAndDifficultyJsonRoundTrip()`.

На текущем ПК Unity Editor, player, build и C#-тесты не запускались; проверка ограничена статическим анализом исходников.
