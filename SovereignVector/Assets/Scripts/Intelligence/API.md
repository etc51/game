# Intelligence — pure-C# API

Пространство имён: `SovereignVector.Intelligence`.

Модуль не ссылается на `UnityEngine`, Core, International или UI. Все сохраняемые состояния — `[Serializable]`-классы с публичными полями и `List<T>` вместо `Dictionary<TKey,TValue>`, поэтому их структура предназначена для `JsonUtility`. Приватные resolver-данные и seed в `IntelligenceState` не сохраняются.

## 1. Точные публичные сигнатуры

```csharp
public sealed class IntelligenceEngine
{
    public IntelligenceState State { get; }

    public IntelligenceState StartNew(string playerIso3, int seed);

    public bool Load(
        IntelligenceState state,
        int seed,
        ResolverSnapshot resolver,
        out string reason);

    public void SynchronizeResolver(ResolverSnapshot resolver);

    public List<CountrySecurityState> GetCountryCapabilities();

    public List<Dossier> GetDossiers();

    public PlannerProjection GetPlannerProjection();

    public List<AvailableIntelligenceAction> GetAvailableActions(
        IntelligenceBudget budget);

    public ActionResult ExecuteAction(
        IntelligenceCommand command,
        IntelligenceBudget budget);

    public ActionResult AdvanceMonth(
        MonthAdvanceCommand command,
        IntelligenceBudget budget,
        ResolverSnapshot resolver);
}
```

Автономные тесты:

```csharp
public static class SovereignVector.IntelligenceTests.IntelligenceSelfTests
{
    public static void RunAll();
}
```

`RunAll()` ничего не запускает автоматически. Условный символ `INTELLIGENCE_SELF_TEST_MAIN` дополнительно включает console `Main()` в тестовом файле.

## 2. Общий бюджет: 3 AP на разведку и дипломатию

```csharp
[Serializable]
public sealed class IntelligenceBudget
{
    public int availableAP; // 0..3
    public int treasury;    // 0..100
}
```

Это **изменяемый адаптерный DTO**, а не внутренний бюджет модуля:

1. Перед вызовом адаптер копирует в него фактические общие AP International и выбранный авторитетный Treasury.
2. `ExecuteAction` резервирует стоимость, `CancelOperation` возвращает положенную резервацию, а отказ liaison возвращает Treasury.
3. После вызова адаптер записывает `availableAP` обратно в International и синхронизирует Treasury с авторитетным состоянием.
4. `AdvanceMonth` после завершения текущего месяца устанавливает базовые `availableAP = 3`, активирует свободные слоты и вычитает AP, всё ещё удерживаемые операциями QUEUED; Treasury не начисляет и не меняет, кроме явных возвратов резервации.
5. Повтор уже обработанного `commandId` не меняет переданный бюджет. Поля `ActionResult.availableAP/treasury` в таком ответе — исходный snapshot результата, а не замена текущему бюджету.

Движок не имеет второго AP- или Treasury-пула. Отрицательные значения, AP > 3 и Treasury > 100 отклоняются с `INVALID_BUDGET`. Возврат AP ограничен месячным максимумом 3, возврат Treasury — диапазоном 0..100.

Ошибка валидации не создаёт операцию, не меняет revision и не расходует ресурсы. Отклонённая команда также запоминается для идемпотентного повтора, если у неё есть допустимый `commandId`.

## 3. Команды

### Операция или немедленное действие

```csharp
[Serializable]
public sealed class IntelligenceCommand
{
    public string commandId;       // обязательный стабильный уникальный ID, 1..128 безопасных символов
    public string gameId;
    public int month;              // должен равняться State.month
    public string actorId;         // actor:RUS и т. п.
    public string type;
    public int expectedRevision;
    public string targetId;        // actor:<ISO3> для чужого dossier
    public string domain;          // ECONOMY/MILITARY/AI/SPACE/DIPLOMACY
    public string operationId;     // CANCEL_OPERATION
    public string incidentId;      // incident/disclosure/correction/optional verify review
    public string visitId;
    public string summitId;        // резерв; фактический summit берётся из доверенного VisitPlanSnapshot
    public string legalReviewStatus; // резерв; read-only статус берётся из VisitPlanSnapshot
    public string publicPosition;  // необязательная метка публичной позиции, без gameplay-эффекта
    public bool explicitDecision;  // обязательно true для DISCLOSE_INCIDENT
    public bool aiSafetyDebt;      // adapter-attested вход для REQUEST_PUBLIC_AUDIT
    public bool criticalAiDebt;    // adapter-attested вход для REQUEST_PUBLIC_AUDIT
}
```

### Переход месяца

```csharp
[Serializable]
public sealed class MonthAdvanceCommand
{
    public string commandId;
    public string gameId;
    public int month;
    public string actorId;         // только actor:<playerIso3>
    public int expectedRevision;
}
```

Экземпляр движка принимает команды только для `actor:<playerIso3>`; иначе возвращается `ONLY_SELECTED_ACTOR_COMMANDS`. Это исключает зачисление возвратов в чужой переданный бюджет. Для автономного AI-актёра адаптер создаёт отдельный player-scoped экземпляр с его собственным общим бюджетом.

`operationId`, `incidentId`, event ID и Core request ID образуются из сохраняемых монотонных serial-счётчиков. Seed и GUID-генератор для этого не используются.

## 4. Действия и стоимость

| `type` | AP | Treasury | Месяцы | Способ исполнения |
|---|---:|---:|---:|---|
| `OSINT_REVIEW` | 1 | 1 | 1 | очередь |
| `LIAISON_REQUEST` | 1 | 2 | 1 | очередь; отказ партнёра детерминирован |
| `AUTHORIZED_COLLECTION` | 2 | 4 | 2 | очередь; детерминированный `LEGAL_REVIEW_CLEAR`, `legalOversight >= 35` |
| `VERIFY_SOURCE` | 1 | 1 | 1 | очередь; может честно снизить confidence |
| `SECURITY_AUDIT` | 1 | 2 | 1 | очередь; только модульные posture/pressure |
| `PROTECT_PROGRAM` | 1 | 3 | 2 | очередь; только ECONOMY/AI/SPACE |
| `CONTAIN_COMPROMISE` | 0 | 0 | 1 | очередь с приоритетным bypass; domain можно не передавать |
| `ASSESS_VISIT` | 1 | 1 | 1 | очередь |
| `COORDINATE_PROTECTION` | 1 | 2 | 1 | очередь; +15/+8/0 к coordination |
| `REASSESS` | 0 | 0 | 1 | очередь; один раз на визит |
| `CONTINUE_PUBLIC_CHANNEL` | 0 | 0 | немедленно | один раз на actor/month; опционально coverage +2, confidence +1 с потолком 40 |
| `DISCLOSE_INCIDENT` | 1 | 0 | немедленно | только CORROBORATED/REVIEWED, attribution >= 70, actor-страна и explicitDecision |
| `ATTRIBUTION_CORRECTION` | 0 | 0 | немедленно | после отрицательной проверки публичной атрибуции; Relations не более +2 |
| `REQUEST_PUBLIC_AUDIT` | 0 | 0 | немедленно | месяцы 22–24, один раз, при safety debt |
| `CANCEL_OPERATION` | 0 | 0 | немедленно | QUEUED: полный возврат; ACTIVE: без возврата; RESOLVING: `ALREADY_RESOLVING` |

`POSTPONE_VISIT`, `RETURN_HOME` и `DEFER_LEGAL_REQUEST` возвращаются `GetAvailableActions` как бесплатные `externalPoliticsAction = true`. Их должен исполнить International; `ExecuteAction` намеренно не имитирует юридическое или маршрутное решение.

`ADVANCE_MONTH` также присутствует в списке доступных действий, но исполняется отдельным методом `AdvanceMonth`.

## 5. Resolver и отсутствие скрытых значений в выходных DTO

`ResolverSnapshot` — входной DTO доверенного simulation-адаптера:

- `globalTension`, `aiSafetyDebt`, `criticalAiDebt` — публичный/собственный контекст;
- `domainValues` — точные resolver-значения `iso3 + domain + value`;
- `relations` — детерминированный отказ liaison;
- `publicDisputePairs` — строки `RUS|USA` или `actor:RUS|actor:USA`;
- `visits` — минимальные `VisitPlanSnapshot` без маршрутов и тактических данных.

`SynchronizeResolver` обновляет только переданные значения и не расходует ресурсы. Перед `ASSESS_VISIT` в snapshot должен быть соответствующий визит. `AdvanceMonth` дополнительно принимает snapshot, чтобы разрешение и сверка использовали актуальное скрытое состояние.

При `Load` нужны исходный seed и актуальный resolver snapshot. Если snapshot равен null, загрузка безопасно использует начальный GAME-brief до следующей синхронизации; для продолжения изменённой кампании адаптер должен передать текущие значения.

`GetDossiers()` возвращает только досье наблюдателя-игрока. `Dossier` не содержит `trueValue`, seed, resolver roll или Core-state. Чужие значения представлены как `estimateLow..estimateHigh`, `confidence`, `coverage`, `uncertainty` и `sources`.

`GetCountryCapabilities()` возвращает копии восьми GAME-профилей индексов; это конфигурация возможностей, не чужие Treasury/Defense/Research/LunarProgram/Influence. AI planner должен использовать только `GetPlannerProjection()`, который содержит собственную страну, собственные досье/операции/инциденты/визиты и публичный контекст, но не `allCountries` или resolver-значения.

Домены соответствуют одному главному скалярному индексу досье: ECONOMY → Treasury, MILITARY → Defense, AI → Research, SPACE → LunarProgram, DIPLOMACY → Influence. Industry остаётся вне отдельного интервала этого вертикального среза.

## 6. Результат и отдельные Core-эффекты

Каждый `ActionResult` содержит:

- `accepted`, `reasonCodes`, `revision`, `processedCommandId`, `availableFallbacks`;
- `operationId` и snapshot `operation` для queue/cancel;
- `resolvedOperations` для месячного разрешения;
- `events`;
- `coreEffects: List<CoreEffectRequest>`;
- `publicAudit` для бесплатного аудита;
- snapshot `availableAP`, `treasury`.

`CoreEffectRequest` содержит `requestId`, `commandId`, `revision`, `month`, reason codes, целочисленные `deltas` и `flags`. Это **запрос**, а не применённый эффект. Адаптер обязан:

1. проверить `commandId`, revision и уникальность `requestId`;
2. применить допустимые целочисленные deltas/flags с clamp;
3. не применять один `requestId` повторно;
4. не превращать securityRisk или отношения в юрисдикцию, ордер, иммунитет или arrest decision.

Публичное раскрытие запрашивает не более Relations −4, Influence −2, GlobalTension +2 с месячными cap. Компрометация без публичного решения не создаёт Relations-эффект. Коррекция сохраняет факт прежнего disclosure и запрашивает не более Relations +2.

`REQUEST_PUBLIC_AUDIT` запрашивает только:

```text
ai_safety_debt = false
critical_ai_debt = false
ai_safety_verified = true
```

Он не выдаёт Research, LunarProgram, LunarReadiness, научный вклад, лунную роль или победу. Альтернативный sponsored `contribution_audit` должен выбираться адаптером вместо этих flags, не одновременно с ними.

## 7. Детерминизм и очередь

SHA-256 вычисляется от UTF-8:

```text
runSeed|intelligence-security/v1|operationId|channel
```

Используются первые 8 байт unsigned big-endian и каналы `QUALITY`, `EXPOSURE`, `COMPROMISE`, `ESTIMATE_ERROR`. Качество, exposure, compromise и estimate error воспроизводятся после save/load. Право, приглашение, mandatory response, отказ партнёра, визитный timeout и любые юридические решения не используют этот RNG.

Одновременно допускаются два обычных ACTIVE и четыре QUEUED/ACTIVE на актора. `CONTAIN_COMPROMISE` для собственного активного инцидента обходит оба лимита. Месяц 24 разрешает готовые операции и отменяет остаток с `CAMPAIGN_FINALIZED`, поэтому очередь не блокирует завершение.

## 8. Автономный запуск тестов

Тесты не требуют Unity и NUnit. Пример для установленного .NET Framework csc из корня workspace:

```bat
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" -nologo -define:INTELLIGENCE_SELF_TEST_MAIN -target:exe -r:System.Runtime.Serialization.dll -out:"game\SovereignVector\Assets\Tests\Intelligence\.build\IntelligenceSelfTests.exe" "game\SovereignVector\Assets\Scripts\Intelligence\IntelligenceDTO.cs" "game\SovereignVector\Assets\Scripts\Intelligence\IntelligenceCatalog.cs" "game\SovereignVector\Assets\Scripts\Intelligence\IntelligenceEngine.cs" "game\SovereignVector\Assets\Tests\Intelligence\IntelligenceSelfTests.cs"
"game\SovereignVector\Assets\Tests\Intelligence\.build\IntelligenceSelfTests.exe"
```

JSON round-trip тестов использует только BCL `DataContractJsonSerializer`, не Unity.

## 9. Ограничения

- Интеграционный адаптер, UI, локализация и автоматическая запись в International/Core не входят в модуль.
- Unity, renderer и build на этом ПК не запускались; заявляется только pure-C# компиляция и standalone self-tests.
- Полный playtest и балансировка не проводились.
- Визитный риск означает только срыв повестки/паузу. Нет физического урона, случайного ареста или выбора юридического результата.
- Нет реальных персон, обвинений против `leader:<ISO3>`, маршрутов охраны, уязвимостей или операционных инструкций.
- Доверенный адаптер отвечает за корректность resolver-входов и применение Core-запросов; модуль не проверяет внешнюю криптографическую подпись команд.
- Собственные exact-досье имеют точный диапазон и confidence 95; чужие exact-значения не возвращаются, кроме неизбежного расширения соответствующей границы при обязательной stale-сверке.
- Дополнительные GAME-калибровки интервала визита: полуширина 4/8/14 и confidence 75/55/30 для SUCCESS/PARTIAL/NO_RESULT. Несдержанный инцидент начиная со следующего месяца добавляет compromisePressure +3 и снижает confidence связанного досье на 2; containment останавливает эти эффекты для последующих месяцев.
