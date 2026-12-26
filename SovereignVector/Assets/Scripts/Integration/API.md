# IntelligenceCampaignAdapter — Integration API

Пространство имён: `SovereignVector.Integration`.

Адаптер связывает уже готовый `IntelligenceEngine` с авторитетным `Core.CampaignEngine`, `InternationalEngine` и `CampaignExtensionSaveData`. Production-файлы адаптера не используют `UnityEngine` напрямую и не меняют существующие Core, International, Intelligence, UI или save-файлы.

## 1. Точные публичные сигнатуры

```csharp
public sealed class IntelligenceCampaignAdapter
{
    public const string ModuleId = "intelligence";
    public const string PublicAuditUnavailable =
        "PUBLIC_AUDIT_REQUIRES_CHECKED_CORE_FLAG_API";

    public IntelligenceCampaignAdapter();
    public IntelligenceCampaignAdapter(Core.CampaignEngine core);
    public IntelligenceCampaignAdapter(
        Core.CampaignEngine core,
        InternationalEngine international);

    public IntelligenceState State { get; }
    public IntelligenceEngine Engine { get; }
    public string LastError { get; }

    public IntelligenceState StartNew(string playerIso3, int seed);
    public IntelligenceState StartNew(
        string playerIso3,
        int seed,
        InternationalEngine international);

    public List<AvailableIntelligenceAction> GetAvailableActions(
        CampaignExtensionSaveData shared);
    public List<AvailableIntelligenceAction> GetAvailableActions(
        CampaignExtensionSaveData shared,
        InternationalEngine international);

    public Intelligence.ActionResult Execute(
        AvailableIntelligenceAction action,
        CampaignExtensionSaveData shared,
        InternationalEngine international);
    public Intelligence.ActionResult Execute(
        IntelligenceActionSelection selection,
        CampaignExtensionSaveData shared,
        InternationalEngine international);

    public Intelligence.ActionResult AdvanceMonth(
        CampaignExtensionSaveData shared,
        InternationalEngine international);
    public Intelligence.ActionResult AdvanceMonth(
        string commandId,
        CampaignExtensionSaveData shared,
        InternationalEngine international);

    public bool Load(
        IntelligenceState state,
        int seed,
        InternationalEngine international,
        out string reason);

    public IntelligenceState Recover(
        string playerIso3,
        int seed,
        int targetMonth,
        InternationalEngine international);
}
```

Здесь `Core.CampaignEngine` означает `SovereignVector.Core.CampaignEngine`, а `Intelligence.ActionResult` — `SovereignVector.Intelligence.ActionResult`. В исходнике используется alias, чтобы не смешивать его с `International.ActionResult`.

### DTO выбора действия

```csharp
[Serializable]
public sealed class IntelligenceActionSelection
{
    public AvailableIntelligenceAction action;
    public string commandId;
    public int month;                 // 0 = текущий при первом Execute
    public int expectedRevision = -1; // <0 = текущая при первом Execute
    public string targetId;
    public string domain;
    public string operationId;
    public string incidentId;
    public string visitId;
    public string publicPosition;
    public bool explicitDecision;
}
```

`AvailableIntelligenceAction` не содержит target/domain/operation/incident/visit. Поэтому основной вход — `IntelligenceActionSelection`; параметры не упаковываются в служебные поля availability DTO.

Overload `Execute(AvailableIntelligenceAction, ...)` поддерживает только действительно targetless `CONTINUE_PUBLIC_CHANNEL`. Для остальных действий он возвращает `ACTION_SELECTION_REQUIRED`, не меняя состояние или бюджет.

## 2. Инициализация и загрузка

- `StartNew` создаёт локальный Core при parameterless constructor либо перезапускает Core, переданный в constructor. Затем создаёт Intelligence с теми же `playerIso3/seed`. International не создаётся и не перезапускается; его можно передать отдельно.
- Для продолжения авторитетной кампании сначала создайте adapter через `new IntelligenceCampaignAdapter(core, international)`, где Core уже загружен. `Load` требует совпадения Core player/seed с загружаемым Intelligence.
- `Load` только вызывает `IntelligenceEngine.Load` с актуальным resolver. Он не продвигает месяцы, не вызывает Core/International month closing и не применяет `CoreEffectRequest`.
- `GetAvailableActions(shared)` использует International, запомненный constructor/StartNew/Load/предыдущим вызовом. Overload с явным International обновляет этот read-only контекст.

## 3. Resolver и скрытые значения

Перед query/execute/load адаптер создаёт `ResolverSnapshot` из:

1. восьми Core-стран и пяти доменов на страну: ECONOMY ← Treasury, MILITARY ← Defense, AI ← Research, SPACE ← LunarProgram, DIPLOMACY ← Influence;
2. `CampaignState.GlobalTension`;
3. направленных Core relations;
4. публичных Core `TradeRestrictions`, преобразованных в canonical `AAA|BBB`;
5. Core flags `ai_safety_debt` и `critical_ai_debt`;
6. International visits: traveler/home/host/status/month, read-only legal status текущего route leg и summit.

Summit определяется только из публичного контекста: прямой organization ID в `purposeAgendaIds` либо совпадение agenda с `SummitInvitationState` и участника визита, после чего берётся `invitation.organizationId`. Неизвестный summit остаётся пустым. Legal status не вычисляется заново и не изменяется: читается текущий route leg, при его отсутствии — ENTRY.

Resolver builder является `internal`, а не публичным query API. Наружу адаптер возвращает только исходные безопасные Intelligence DTO; exact-значения чужих Core-доменов, seed и resolver rolls в них не добавляются.

## 4. Доступные действия и бюджет

Из adapter availability исключаются:

- `ADVANCE_MONTH` — вызывается отдельным `AdvanceMonth`;
- все `externalPoliticsAction` (`POSTPONE_VISIT`, `RETURN_HOME`, `DEFER_LEGAL_REQUEST`) — их выполняет International;
- `REQUEST_PUBLIC_AUDIT` — см. ограничение flags ниже.

Те же делегированные/недоступные ID удаляются из `ActionResult.availableFallbacks` на выходе адаптера.

AP читаются только из `shared.SharedActionPointsRemaining`; Treasury — только из `Core.State.GetPlayer().Treasury`. После нового Execute/AdvanceMonth AP записываются в:

```text
shared.SharedActionPointsRemaining
international.State.actionPointsRemaining
```

Изменение Treasury после резервирования/возврата выполняется только через:

```csharp
Core.CampaignEngine.ApplyModuleDelta(
    "intelligence",
    commandId + ":treasury",
    "country.treasury",
    delta,
    out reason);
```

Его idempotency-ID также заносится в `shared.AppliedModuleActionIds`. Прямого присваивания Core Treasury в production-адаптере нет. При повторе уже обработанной Intelligence-команды AP/Treasury повторно не списываются; исторические `ActionResult.availableAP/treasury` не заменяют текущий общий бюджет.

## 5. Стабильные commandId и повторы

Если `selection.commandId` пуст, адаптер записывает в selection:

- текущие `month` и `expectedRevision`, если они не заданы;
- `commandId = "intel-" + 64 lowercase hex`, где SHA-256 вычислен от length-prefixed UTF-8 полей gameId/month/revision/action и всех параметров selection.

Автоматический ID имеет длину 70. Caller-provided ID должен содержать 1..80 символов `A-Z/a-z/0-9/-/_/:/.`; ограничение оставляет место для `:treasury` в пределах Core limit 96.

Для идемпотентного retry нужно повторно передать **тот же selection** с уже записанным `commandId` либо сохранить и повторно использовать caller-provided ID. Intelligence processed-command replay выполняется до envelope validation, поэтому исходный результат возвращается без новой операции или расхода.

`AdvanceMonth(shared, international)` создаёт детерминированный ID для текущего month/revision. Для crash/retry-safe вызова предпочтителен `AdvanceMonth(commandId, shared, international)` с сохранённым ID: его повтор не откроет следующий месяц.

## 6. Проверяемые Core-эффекты

Разрешены только фактически используемые Intelligence-дельты:

| Scope | Metric | Условия | Core target |
|---|---|---|---|
| `COUNTRY` | `Influence` | `targetId == actor:<player>` | `country.influence` |
| `RUN` | `GlobalTension` | пустой `targetId` | `run.global_tension` |
| `RELATIONS` | `Relations` | собственный actor и другой существующий Core actor | `relations.<ISO3>` |

Также проверяются request context (`commandId`, `revision`), `delta.month == request.month`, диапазон `-20..+20`, безопасные ID и длины. Любой другой scope/metric/target отклоняется как `CORE_DELTA_NOT_ALLOWED` или `INVALID_CORE_DELTA` до первой дельты этого запроса.

Идемпотентность двух уровней:

```text
<requestId>                // только после полного успеха запроса
<requestId>:delta:<index>  // после каждой отдельной дельты
```

Все маркеры хранятся в `shared.AppliedModuleActionIds`. При частичном сбое уже записанные delta-ID остаются; общий requestId ещё не отмечен. Retry processed Intelligence-команды пропускает применённые дельты и пытается завершить только остальные.

Ошибки интеграционного применения добавляют в `ActionResult.reasonCodes` код `TREASURY_SYNC_FAILED` или `CORE_EFFECT_APPLICATION_FAILED`; подробность доступна в `LastError`. `accepted` остаётся результатом самой Intelligence-команды: она уже могла быть сохранена движком. Поэтому caller должен проверять эти коды. После `CORE_EFFECT_APPLICATION_FAILED` нужно повторить тот же commandId: незавершённые Core-дельты будут продолжены по маркерам. `TREASURY_SYNC_FAILED` автоматически на replay не повторяется, чтобы исторический snapshot Treasury не перезаписал более поздние внешние изменения; такой случай требует восстановления согласованного транзакционного save/orchestrator-компенсации. Core и Intelligence не откатываются неатомарно задним числом; атомарность всего save обеспечивает внешний `CampaignExtensionSaveService`.

## 7. Почему public audit отключён

`REQUEST_PUBLIC_AUDIT` требует изменить Core flags, но `CampaignEngine.ApplyModuleDelta` принимает только числовые targets и не предоставляет checked flag API. Адаптер:

- исключает audit из `GetAvailableActions`;
- отклоняет его Execute с `PUBLIC_AUDIT_REQUIRES_CHECKED_CORE_FLAG_API`;
- отклоняет любой `CoreEffectRequest` с непустым `flags`;
- никогда не вызывает `CampaignState.SetFlag` и не редактирует `Flags` напрямую.

Это намеренное ограничение Integration, а не изменение Intelligence-модуля. Соответствующие Core события/выборы остаются ответственностью Core.

## 8. Месяц и восстановление

`AdvanceMonth` вызывает только `IntelligenceEngine.AdvanceMonth`, синхронизирует AP/Treasury и применяет разрешённые Core effects. Он **не вызывает** `Core.CampaignEngine.AdvanceMonth` или `InternationalEngine.AdvanceMonth`. Внешний orchestrator должен отдельно закрыть их месяцы и сохранить согласованный snapshot.

`Recover(playerIso3, seed, targetMonth, international)`:

- создаёт новый Intelligence и scratch Core;
- поддерживает только `targetMonth` 1..24; для 1 не выполняется ни одного advance;
- последовательно вызывает Intelligence month advance с локальными AP/Treasury;
- использует International только для read-only visits;
- игнорирует все возвращённые `CoreEffectRequest`;
- не получает основной shared и, следовательно, не пишет в его AP или `AppliedModuleActionIds`;
- не меняет International month/AP/revision;
- возвращает `null` и заполняет `LastError` при ошибке.

Scratch Treasury reconciliation также проходит через checked `ApplyModuleDelta`, но не применяет effect requests. После Recover adapter указывает на восстановленный Intelligence и scratch Core. Чтобы продолжить с реальной авторитетной Core-кампанией, создайте adapter с этим Core и вызовите `Load(recoveredState, seed, international, out reason)`.

## 9. Standalone-тесты

Тесты находятся в `Assets/Tests/Integration` и фактически запускаются без Unity/NUnit. Они покрывают budget synchronization, stable command replay, resolver mapping, disclosure Core effects, request/delta idempotency, partial recovery, Load, AdvanceMonth и Recover.

Среда имеет старый standalone `csc`; полный production Core и save service используют более новый C#-синтаксис. Поэтому тестовая сборка использует:

- реальные `CoreDTO.cs`, `CountryCatalog.cs` и, важно, checked `CampaignEngine.Modules.cs`;
- реальные International и Intelligence исходники;
- `StandaloneCoreHost.cs` только для StartNew и внутренних зависимостей partial Core;
- `StandaloneSaveData.cs` с точной используемой частью save DTO.

Это проверка адаптерного контракта и настоящего checked Core delta gate, не полный Core regression suite и не Unity verification.

Запуск из корня workspace:

```bat
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" -nologo -define:INTEGRATION_SELF_TEST_MAIN -target:exe -r:System.Runtime.Serialization.dll -out:"game\SovereignVector\Assets\Tests\Integration\.build\IntelligenceCampaignAdapterSelfTests.exe" "game\SovereignVector\Assets\Scripts\Core\CoreDTO.cs" "game\SovereignVector\Assets\Scripts\Core\CountryCatalog.cs" "game\SovereignVector\Assets\Scripts\Core\CampaignEngine.Modules.cs" "game\SovereignVector\Assets\Scripts\International\InternationalState.cs" "game\SovereignVector\Assets\Scripts\International\InternationalCatalog.cs" "game\SovereignVector\Assets\Scripts\International\InternationalLegalRules.cs" "game\SovereignVector\Assets\Scripts\International\InternationalEngine.cs" "game\SovereignVector\Assets\Scripts\International\InternationalEngine.Actions.cs" "game\SovereignVector\Assets\Scripts\International\InternationalEngine.Diplomacy.cs" "game\SovereignVector\Assets\Scripts\International\InternationalEngine.Legal.cs" "game\SovereignVector\Assets\Scripts\International\InternationalEngine.Month.cs" "game\SovereignVector\Assets\Scripts\International\InternationalStateHash.cs" "game\SovereignVector\Assets\Scripts\Intelligence\IntelligenceDTO.cs" "game\SovereignVector\Assets\Scripts\Intelligence\IntelligenceCatalog.cs" "game\SovereignVector\Assets\Scripts\Intelligence\IntelligenceEngine.cs" "game\SovereignVector\Assets\Scripts\Integration\IntelligenceActionSelection.cs" "game\SovereignVector\Assets\Scripts\Integration\IntelligenceCampaignAdapter.cs" "game\SovereignVector\Assets\Tests\Integration\StandaloneCoreHost.cs" "game\SovereignVector\Assets\Tests\Integration\StandaloneSaveData.cs" "game\SovereignVector\Assets\Tests\Integration\IntelligenceCampaignAdapterSelfTests.cs"
"game\SovereignVector\Assets\Tests\Integration\.build\IntelligenceCampaignAdapterSelfTests.exe"
```

Последний фактический результат: `IntelligenceCampaignAdapterSelfTests: 8/8 PASS (pure C#, no Unity)`.

Unity Editor, renderer, игровой build, UI wiring и полный playtest не запускались.
