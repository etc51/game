# Honors API и правила интеграции

Модуль `SovereignVector.Honors` — изолированная Pure C#-система для вымышленных героических поступков альтернативной истории. Он не ссылается на Core, GameApp, UI или UnityEngine и не изменяет их состояние.

## 1. Файлы

- `HonorsDTO.cs` — сериализуемое состояние, номинации, свидетельства, оценки, решения и строковые константы ID.
- `HonorsCatalog.cs` — пять вымышленных наград и допустимые категории/результаты.
- `HonorsEngine.cs` — детерминированная проверка, решения, журнал, эффекты и антиабуз.
- `../../Tests/Honors/HonorsSelfTests.cs` — self-tests без NUnit; автоматически ничего не запускают.
- `../../../../design/heroic-acts.md` и `heroic-acts-model.json` — нормативные правила и модель.

## 2. Быстрый старт

```csharp
using SovereignVector.Honors;

HonorsEngine honors = new HonorsEngine();
honors.StartNew("AURELIA", 1); // Вымышленная страна и текущий игровой месяц.

HeroicActNomination nomination = BuildFictionalNomination(); // Контент события.
string caseId;
string reason;
if (!honors.SubmitNomination(nomination, out caseId, out reason))
{
    // Показать reason; состояние дела не добавлено.
}

HonorsEvaluation evaluation = honors.Evaluate(caseId);
// UI показывает evaluation.Criteria и всегда предлагает defer для открытого дела.

HonorsDecisionRecord record;
if (honors.Decide(caseId, HonorsDecisions.Defer, string.Empty,
    "Нужно больше времени", out record, out reason))
{
    // record.Effects всегда нулевой для defer.
}

// После появления доказательств то же дело можно проверить повторно.
evaluation = honors.Evaluate(caseId);
if (evaluation.IsEligible &&
    honors.Decide(caseId, HonorsDecisions.Award, "star-of-protection",
    "За подтверждённое спасение", out record, out reason))
{
    ApplyHonorsEffectsOnce(record); // Будущий адаптер кампании.
}
```

`BuildFictionalNomination()` и `ApplyHonorsEffectsOnce()` в примере — функции потребителя, а не часть модуля. Полный образец допустимой номинации находится в `HonorsSelfTests.ValidNomination`; все его люди, источники и события вымышлены.

## 3. Жизненный цикл

### `HonorsState StartNew(string countryIso3, int currentMonth)`

Создаёт пустое состояние версии 1. `countryIso3` здесь означает стабильный ID игровой страны, включая полностью вымышленную; допустимы ASCII-буквы, цифры, `.`, `_`, `-`, максимум 64 символа. Месяц начинается с 1. Некорректные аргументы вызывают `ArgumentException` / `ArgumentOutOfRangeException`.

### `bool Load(HonorsState state, out string reason)`

Проверяет версию, обязательные счётчики и уникальность `CaseId` / `ActionId`, восстанавливает отсутствующие списки и ограничивает модификаторы. Не читает файлы. При неуспехе текущее `State` движка не заменяется.

### `bool SetCurrentMonth(int month, out string reason)`

Устанавливает текущий месяц для новых решений. Разрешён тот же или больший месяц; движение назад отклоняется. Метод не разрешает события и не даёт эффектов.

### `bool SubmitNomination(HeroicActNomination nomination, out string caseId, out string reason)`

Создаёт дело `HON-000001`, `HON-000002` и т. д. Требуются:

- стабильные `ActId`, `PersonId`, `SourceEventId`;
- `Category`: `war`, `disaster`, `intelligence` или `moon`;
- `1 <= OccurredMonth <= State.CurrentMonth`;
- отсутствие другой номинации с той же парой `ActId + PersonId`.

Неполные факты и доказательства разрешены на входе, чтобы дело можно было отправить на `verify`; они не позволяют наградить человека. Движок сохраняет ссылку на переданную номинацию. После `SubmitNomination` её следует менять только через контентный адаптер, который понимает, что прежние оценки не являются разрешением награды; каждый вызов `Evaluate` и `Decide` выполняет проверку заново.

### `HonorsEvaluation Evaluate(string caseId)`

Возвращает новый снимок оценки, не меняя состояние. Для неизвестного дела возвращает `null`.

Поля:

- `IsEligible` — `true`, только если все шесть критериев имеют `met`;
- `RecommendedDecision` — `award`, `verify` или `reject`;
- `DisqualificationCode` — пусто либо `rights-violation`, `aggression-is-not-heroism`, `fictional-context-required`, `criteria-unmet`;
- `Criteria` — оценки в фиксированном порядке.

Статусы критерия:

- `met` — факты и требуемые независимые доказательства подтверждают критерий;
- `unmet` — факты противоречат критерию либо подтверждено нарушение права;
- `unverified` — факты не опровергнуты, но независимая проверка отсутствует или не завершена.

`EvidenceIds` перечисляет учтённые свидетельства. Для `concrete-result` требуется минимум одно, а для `independent-corroboration` — минимум два свидетельства с разными `SourceId`.

### `bool Decide(...)`

```csharp
bool Decide(
    string caseId,
    string decision,
    string awardId,
    string rationale,
    out HonorsDecisionRecord record,
    out string reason)
```

| `decision` | `awardId` | Новый статус | Эффект |
|---|---|---|---|
| `award` | Обязателен, из `HonorsCatalog` | `awarded` | Ограниченный, после проверок и антиабуза |
| `defer` | Игнорируется | `deferred` | Нулевой |
| `verify` | Игнорируется | `verification` | Нулевой |
| `reject` | Игнорируется | `rejected` | Нулевой |

- `defer`, `verify` и `reject` доступны для любого открытого дела, включая полностью подтверждённое.
- `award` требует `IsEligible`, совместимую награду и неисчерпанный лимит уровня.
- При неуспехе возвращается `false`, `record == null`, журнал и счётчик действий не меняются.
- При успехе запись получает `HACT-000001`, `HACT-000002` и т. д., снимок оценки и фактически применённые `Effects`.
- `awarded` и `rejected` терминальны; повторное решение отклоняется и не может повторить эффект.
- `deferred` и `verification` остаются открытыми. Повторные проверки не создают ресурсов.

### Доступ к данным

- `HonorsState State { get; }` — текущее сериализуемое состояние; до `StartNew` / `Load` равно `null`.
- `HeroicActCase GetCase(string caseId)` — дело или `null`.
- `List<HeroicActCase> GetOpenCases()` — новый список открытых дел в порядке создания.
- `HonorsCatalog.All` — новый список определений наград.
- `HonorsCatalog.FindAward(string id)` — определение или `null`.
- `HonorsCatalog.IsKnownCategory`, `IsKnownOutcome`, `IsKnownRightsStatus` — проверка строковых ID.

События `StateChanged` и `DecisionRecorded` необязательны. Они не участвуют в расчёте; исключения обработчиков потребителя не перехватываются.

## 4. Обязательные поля номинации

### Человек и вымысел

`IsFictionalPerson` и `IsFictionalAct` должны быть `true`. Это контентный контракт, а не распознаватель реальных имён. Автор обязан не использовать реальных людей и не приписывать им деяний.

`IsLiving = false` разрешает посмертную награду без изменения эффекта. Движок создаёт нейтральную цитату без обстоятельств гибели.

### Добровольный риск

Одновременно нужны `Voluntary`, `UnderstoodRisk`, `AcceptedPersonalRisk`, `SafeAlternativeWasAvailable` и непустое `RiskSummary`. Каждое обязательное доказательство имеет:

```text
EvidenceId + SourceId + SourceKind + Summary
IsIndependent = true
IsVerified = true
SupportsCriterionIds содержит нужный criterion ID
```

### Защита и результат

`ProtectivePurpose = true`, `AggressionOnly = false`. Убийства и агрессия не имеют отдельного поля результата и не повышают награду.

| `OutcomeKind` | Дополнительные требования |
|---|---|
| `rescue`, `protection` | `BeneficiaryCount > 0` |
| `catastrophe-prevention` | `BeneficiaryCount > 0`, `PreventedSeverity` 1–3 |
| `crew-preservation` | `BeneficiaryCount > 0`, стабильный `MissionId` |
| `science-preservation` | `PreservedScienceUnitCount > 0`, стабильный `MissionId` |

Для всех нужны стабильный `ResultReferenceId` и непустой `ResultSummary`.

### Право

`RightsReviewStatus`:

- `cleared` — допустимо только с независимым проверенным свидетельством `rights-compliance`;
- `not-reviewed` / `alleged-unresolved` — `unverified`, награждение заблокировано;
- `confirmed-violation` — `unmet`, героический статус исключён.

## 5. Награды и эффекты

ID наград: `ribbon-of-care`, `order-of-shelter`, `lunar-merit`, `star-of-protection`, `guardian-of-life`. Названия и коэффициенты перечислены в `heroic-acts-model.json`.

`HonorsEffectDelta` содержит целые дельты:

- `PublicConsent`;
- `Legitimacy`;
- `ResearchSpace`;
- `InternationalTrust`.

Антиабуз: 100 % для первого награждения в скользящие три месяца, 50 % со округлением вниз для второго, 0 % для последующих; повторная награда того же человека всегда даёт 0. `guardian-of-life` — один раз за кампанию. Посмертность не меняет дельты.

`State.*Modifier` — накопленные значения с ограничением −20…+20. `record.Effects` — фактическая разница после затухания и ограничения. Для внешних систем использовать только `record.Effects`.

## 6. Правила интеграции с кампанией

1. **Не добавлять зависимость Honors → Core.** Модуль уже самодостаточен. Связь создаёт будущий отдельный адаптер поверх обоих модулей.
2. **Применять эффект один раз.** Адаптер атомарно запоминает обработанный `record.ActionId` в своём сохранении и затем применяет `record.Effects`. Повторная загрузка UI, подписка на событие или повторный вызов `Decide` не должны дублировать эффект.
3. **Не применять `State.*Modifier` повторно.** Это итоговые модификаторы модуля, а не месячные дельты.
4. **Синхронизировать месяц до решения.** Вызвать `SetCurrentMonth(campaignMonth)`. Не менять `CurrentMonth` вручную.
5. **Сохранять состояние явно.** Текущий `SaveService` сохраняет только `CampaignState` и автоматически не сохраняет Honors. До появления общего адаптера используйте отдельный JSON `HonorsState` либо добавьте его как сериализуемое поле нового адаптера с собственной миграцией версии.
6. **Не полагаться на порядок UI.** Сохранять `CaseId`, `ActionId`, `ActId`, `PersonId` и ID свидетельств, а не индексы списков.
7. **Показать причины.** UI получает `evaluation.Criteria`, а не только разрешение кнопки. Для открытого дела всегда показывать безопасный `defer`; нельзя блокировать завершение хода кампании этим делом.
8. **Ограничить последствия.** Предлагаемое будущее отображение: согласие → сплочение/согласие страны, легитимность → легитимность, исследования/космос → выбранный научный или лунный трек, доверие → отношения. Точное отображение и ограничения Core задаёт адаптер; текущий модуль его не реализует.
9. **Не использовать реальные персоналии.** Контентный review обязателен даже при установленных флагах вымысла.
10. **Не усиливать нарушения.** Нарративные описания не должны обходить `confirmed-violation` или превращать ущерб в основание награды.

## 7. Сохранение через JsonUtility

В адаптере, где доступен UnityEngine:

```csharp
string json = JsonUtility.ToJson(honors.State, true);
HonorsState restored = JsonUtility.FromJson<HonorsState>(json);

HonorsEngine loaded = new HonorsEngine();
string reason;
if (!loaded.Load(restored, out reason))
{
    // Не заменять активное состояние; показать reason.
}
```

Файловые операции, выбор слота и миграция между версиями принадлежат адаптеру. Модуль не выполняет I/O.

## 8. Self-tests

`SovereignVector.HonorsTests.HonorsSelfTests.RunAll()` покрывает:

- допустимое спасение и базовые эффекты;
- запрет награды за агрессию;
- нарушение права и незавершённую проверку;
- независимые источники;
- безопасные решения и терминальность;
- деликатное посмертное награждение;
- дубликаты, затухание и лимит высшей награды;
- войну, стихию, разведку, Луну и лунную награду;
- измеримый результат и обязательный вымысел;
- детерминизм и JSON round-trip.

Тесты не имеют автоинициализации и не требуют NUnit. На проверяющем ПК их можно вызвать из собственного Editor-скрипта. В рамках создания модуля Unity, рендер, сборка и выполнение тестов не запускались.
