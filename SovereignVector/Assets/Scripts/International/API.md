# International module API

**Статус данных:** всё содержимое — `GAME`. Членства, роли, числовые значения и правовые факты взяты из закрытой сценарной спецификации и не являются свежей справкой о реальном мире. Все кризисы, обвинения и персоны вымышлены.

Namespace: `SovereignVector.International`. Модуль использует только `System`, `System.Collections.Generic`, `System.Globalization`, `System.Security.Cryptography` и `System.Text`. Ссылки на Core, GameApp, UI, Editor, Map, Effects и UnityEngine отсутствуют.

## 1. Основной класс

```csharp
public sealed partial class InternationalEngine
{
    public InternationalState State { get; private set; }

    public InternationalEngine();
    public InternationalEngine(InternationalState loadedState);

    public bool TryLoad(InternationalState loadedState, out string reason);
    public ActionResult StartNew(string playerIso3, int seed);
    public ActionResult AdvanceMonth();
    public List<OrganizationDto> GetOrganizations();
    public List<AvailableActionDto> GetAvailableActions();
    public ActionResult ExecuteAction(string actionId, string targetId, out string reason);
    public ActionResult ExecuteCommand(CommandEnvelope command);
    public string GetStateHash();
}
```

### Жизненный цикл

1. Создать `new InternationalEngine()`.
2. Вызвать `StartNew(playerIso3, seed)`. Допустимые коды: `RUS`, `USA`, `CHN`, `IND`, `DEU`, `FRA`, `BRA`, `JPN`.
3. Отображать `GetOrganizations()` и `GetAvailableActions()`.
4. Вызывать `ExecuteAction(action.actionId, action.targetId, out reason)` только для элементов текущего списка доступных действий.
5. `AdvanceMonth()` — бесплатная обёртка над `ExecuteAction("ADVANCE_MONTH", State.gameId, ...)`. Она доступна при 0 AP и при недоступных органах.
6. После закрытия месяца 24 `State.isCompleted == true`; рассчитаны `State.objectives`, `completedObjectives` и `victory`.

`StartNew` возвращает `ActionResult` с ревизией 0. Каждая принятая внешняя команда увеличивает ревизию. Во время закрытия месяца внутренние безопасные ответы также увеличивают ревизию. Ошибка предусловия не списывает AP. `EXPIRED_NO_QUORUM` возвращает `accepted == false`, но увеличивает ревизию, поскольку создаёт запись черновика и событие журнала.

`InternationalEngine(loadedState)` вызывает `TryLoad`; при ошибке оставляет неинициализированное состояние. Если нужна причина отказа, следует вызывать `TryLoad` явно. Загрузка `null`, неизвестной версии или состояния без корректной `gameId`/`selectedCountry` не заменяет текущую игру. Списки и вложенные коллекции нормализуются; отсутствующие страны, организации и кризисные записи восстанавливаются по стабильным ID.

## 2. Простые команды

`targetId` — стабильный ID объекта или один из контролируемых ключей ниже. Отдельные действия ответа заменяют дополнительный payload: например, `POSTPONE_VISIT` вместо `RESPOND_VISIT_REQUEST + option`.

| actionId | targetId | AP |
|---|---|---:|
| `PROPOSE_RESOLUTION` | `UNGA`, `G7`, `G20`, `BRICS`, `EU`, `NATO`, `UNSC:EMBARGO`, `UNSC:ICC_REFERRAL` | 1 |
| `VOTE_YES`, `VOTE_NO`, `VOTE_ABSTAIN`, `VETO_RESOLUTION` | `resolutionId` | 0 |
| `ENACT_SANCTIONS` | `NATIONAL:TARSIA`, принятый `resolutionId` СБ ООН или `coalitionId` | 1 |
| `REVIEW_SANCTIONS` | `sanctionsId` | 1 |
| `FORM_COALITION` | `G7`, `G20`, `BRICS`, `EU` или `NATO` | 1 |
| `REQUEST_ASSISTANCE` | `IMF`, `WORLD_BANK`, `G20`, `BRICS` | 1 |
| `NEGOTIATE_ASSISTANCE` | `assistanceId` | 1 |
| `INITIATE_TRADE_DISPUTE` | `SILVER_STRAIT` | 1 |
| `ADVANCE_TRADE_DISPUTE` | `disputeId` | 1 |
| `ISSUE_SUMMIT_INVITATION` | `<organizationId>:<countryIso3>` | 1 |
| `ACCEPT_INVITATION`, `REFUSE_INVITATION`, `POSTPONE_INVITATION` | `invitationId` | **0** |
| `PLAN_VISIT` | ISO3 государства назначения | 1 |
| `ACCEPT_VISIT`, `REFUSE_VISIT`, `POSTPONE_VISIT` | `visitId` | **0** |
| `CANCEL_VISIT` | `visitId` | 0 |
| `REROUTE_VISIT` | `visitId` | 1 |
| `REQUEST_ICC_WARRANT` | `caseId` дела МУС | 1 |
| `CHALLENGE_ICC_ADMISSIBILITY` | `caseId` дела МУС | **0** |
| `REQUEST_ARREST_SURRENDER` | `visitId`; запрос создаётся только для текущего сегмента | 0 |
| `AUTHORIZE_SURRENDER`, `REFUSE_SURRENDER`, `DEFER_SURRENDER` | `requestId` | **0** |
| `FILE_ICJ_CASE` | `VELORIA:TARSIA:NONE` или `VELORIA:TARSIA:SPECIAL_AGREEMENT` | 1 |
| `REQUEST_ICJ_PROVISIONAL_MEASURES` | `caseId` дела МС | 1 |
| `COMPLY_ICJ`, `CLARIFY_ICJ`, `NONCOMPLY_ICJ`, `REFER_ICJ_UNSC` | `caseId` дела МС | **0** |
| `DIPLOMATIC_NOTE` | `crisisId` или безопасный свободный адресат | 0 |
| `ADVANCE_MONTH` | `State.gameId` | 0 |

Константы действий находятся в `public static class InternationalActions`. Константы восьми стран и пятнадцати организаций — в `InternationalIds`.

Неизвестная организация при `PROPOSE_RESOLUTION` возвращает `ORG_UNAVAILABLE`; недоступное в текущем состоянии действие — `ACTION_NOT_AVAILABLE`. В обоих случаях результат содержит fallback-действия. Пустой список голосующих даёт `EXPIRED_NO_QUORUM` без расхода AP. Пустая коалиция даёт `EMPTY_COALITION` без расхода AP или ресурсов.

## 3. Идемпотентный вариант

```csharp
[Serializable]
public sealed class CommandEnvelope
{
    public string commandId;
    public string gameId;
    public int month;
    public string actorId;
    public string type;       // actionId
    public string payload;    // targetId из таблицы
    public int expectedRevision;
}
```

`ExecuteCommand` проверяет игру, месяц, актёра и ревизию. Повтор уже обработанного `commandId` возвращает сохранённый объект прежнего `ActionResult`, не применяя эффекты повторно. Устаревшая ревизия возвращает `REVISION_CONFLICT`. `ExecuteAction` создаёт собственный последовательный `auto:<n>` commandId.

## 4. Результаты и эффекты для адаптера

```csharp
[Serializable]
public sealed class ActionResult
{
    public bool accepted;
    public string code;          // стабильный машинный reasonCode
    public string title;         // русский заголовок
    public string description;   // русское объяснение; также возвращается через out reason
    public string subjectId;
    public List<EventRecord> events;
    public List<Consequence> consequences;
    public List<GameplayEffect> effects;
    public int nextRevision;
    public List<string> availableFallbacks;
}

[Serializable]
public sealed class GameplayEffect
{
    public string targetId;       // партнёр для RELATIONS/TRADE или тематический ID
    public string recipientId;    // кто получает эффект; null либо выбранная страна применяется внутри модуля
    public string description;    // русское причинное объяснение
    public int DeltaTreasury;
    public int DeltaLegitimacyDomestic;
    public int DeltaLegitimacyInternational;
    public int DeltaRelations;
    public int DeltaTrade;
    public int DeltaDiplomaticRisk;
    public int DeltaPoliticalCapital;
    public int DeltaReserveStress;
    public int DeltaLegalExposure;
}
```

Модуль применяет эффекты выбранной страны к собственному GAME-состоянию и возвращает те же намерения главному адаптеру. Эффекты с другим `recipientId` только возвращаются адаптеру. Адаптер должен сам решить, какие поля отображаются на Core; модуль Core не вызывает.

Для легитимности действует месячный предел ±12, для отношений ±20, для торговли ±25. Превышение сохраняется в `State.pendingConsequences` и переносится на следующий месяц. Каждое непосредственное и отложенное изменение имеет `Consequence` с ID, событием-источником и русским объяснением. Все события также сохраняются в `State.eventLog`.

## 5. Сохранение через JsonUtility

Все классы состояния имеют `[Serializable]`, публичные поля и `List<T>` вместо словарей. Модуль не содержит вызовов Unity; адаптер может использовать:

```csharp
string json = JsonUtility.ToJson(engine.State);
InternationalState restored = JsonUtility.FromJson<InternationalState>(json);
string loadReason;
if (!engine.TryLoad(restored, out loadReason))
{
    // Сохранить текущую игру и показать loadReason.
}
```

`GetStateHash()` возвращает SHA-256 детерминированного length-prefixed снимка игрового состояния, включая очереди, журнал и обработанные команды. Метаданные времени записи в состояние не входят. Порядок списков стабилен и является частью снимка.

ID генерируются последовательно и сохраняются: `resolution:00001`, `visit:00002`, `warrant:00003`, `evt:000001` и аналогичные. После загрузки счётчики сохраняют следующие значения, поэтому ордер или команда не дублируются.

## 6. Правовой резолвер

```csharp
public static class InternationalLegalRules
{
    public static LegalDecision EvaluateIccJurisdiction(
        InternationalState state, LegalCaseState legalCase);

    public static LegalDecision EvaluateIccAdmissibility(
        LegalCaseState legalCase);

    public static LegalDecision DecideArrestSurrender(
        InternationalState state,
        LegalCaseState legalCase,
        ArrestSurrenderRequestState request,
        string decisionAction);

    public static bool HasIcjJurisdiction(LegalCaseState legalCase);
}
```

- МУС: вымышленное физическое лицо, предмет и время, территориальная/национальная/ad-hoc/принятая СБ связь, затем отдельно complementarity и gravity.
- Обязанность проверяется для `request.requestedState`, а не для гражданства обвиняемого или всех стран маршрута.
- `NONE` не создаёт автоматической обязанности. Добровольная сдача требует `domesticLawBasis`.
- `PENDING` иммунитета и внутренний контроль дают `DEFERRED`; `BAR_APPLIES` — `SURRENDER_BLOCKED`.
- Отказ при отсутствии обязанности — законный `REFUSED`; отказ при обязанности фиксирует `LEGAL_DUTY_REFUSED` и отдельные политические последствия.
- `POSTPONE_VISIT` и `DEFER_SURRENDER` никогда не означают сдачу или окончательный отказ.
- МС принимает ровно две стороны `STATE:*`, `accusedPersonId == null` и одно из согласованных оснований. Временные меры МС не создают ордеров.
- Seed, отношения и `diplomaticRisk` не участвуют в юрисдикции, ордере, аресте, сдаче или подсчёте зафиксированных голосов.

## 7. Автономные self-tests

Файл: `Assets/Tests/International/InternationalSelfTests.cs`.

```csharp
namespace SovereignVector.International.Tests
{
    public static class InternationalSelfTests
    {
        public static List<InternationalSelfTestResult> RunAll();
    }

    [Serializable]
    public sealed class InternationalSelfTestResult
    {
        public string id;
        public bool passed;
        public string message;
    }
}
```

`RunAll()` охватывает 15 идентификаторов `T01`–`T15` из спецификации и два дополнительных теста `A01`–`A02`. Unity, NUnit и Core не нужны. Проверка загрузки в self-tests выполняется на том же сериализуемом графе состояния с повторной нормализацией; фактический JSON round-trip должен дополнительно выполнить Unity-адаптер. Тесты в этой поставке не запускались.

## 8. Намеренные пределы вертикального среза

- Шаблоны резолюций, один прямой маршрут `HOME → HOST → HOME`, фиксированные условия помощи и детерминированные позиции AI; произвольный естественный текст и полноценный редактор маршрутов не входят.
- Отложенный визит не занимает активный слот. Активных кризисов не более двух, активного визита не более одного, нового правового дела не более одного в месяц.
- Недоступный орган переносит голосование или отклоняет команду без ошибки; `ADVANCE_MONTH` и `DIPLOMATIC_NOTE` остаются выходами.
- Это не симуляция мировой экономики, полного внутреннего права или реальных международных отношений.
