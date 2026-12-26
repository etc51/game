# Orbital Frontier — pure-C# API

**Пространство имён:** `SovereignVector.Orbital`
**Ruleset:** `orbital-frontier-pure-csharp-1.0.0`
**Сохранение:** `SaveVersion = 1`, `SchemaVersion = "1.0.0"`
**Зависимости кода:** только BCL (`System`, коллекции, IO, SHA-256). `UnityEngine`, Core, GameApp, UI, Map и Editor не используются.

Все значения стартовых наборов — **GAME**, а не утверждения о реальных текущих спутниковых парках. `SV-26A` полностью вымышлен. Слои являются административными игровыми группами, не координатами и не эфемеридами.

## 1. Основной цикл

```csharp
OrbitalEngine engine = new OrbitalEngine();
OrbitalState state = engine.StartNew("RUS", seed: 42);

engine.ExecuteAction("develop_program");
engine.ExecuteAction("research_track", "reliability");
engine.ExecuteAction("pass");

OrbitalMonthReport report = engine.AdvanceMonth();
OrbitalLaunchPreview preview = engine.LaunchPreview();
```

1. `StartNew` создаёт месяц 1, акт 1, фазу `planning`, стороны `playerIso3.ToUpperInvariant()` и `AI`.
2. `ExecuteAction` проверяет и добавляет команду в `PendingCommands`. CU резервируются проверкой, но списываются только при разрешении.
3. `AdvanceMonth` синхронно выполняет lock → сортировку → resolution → отчёт → переход. Пустой план всегда легален.
4. После обычного тика состояние возвращается в `planning`; после немедленного поражения или месяца 24 — `completed`.
5. При месяце 22 готовая лунная миссия игнорирует закрытие LEO/cislunar благодаря международному коридору. Это не меняет `P_launch/P_transit/P_arrival` и не гарантирует успех.
6. На месяце 24 arrival обрабатывается до оценки исхода. Победа использует только базовые условия: лунная наука, суверенитет ≥ 0,35, стабильность ≥ 0,30, напряжение < 80, legacy ≥ 50. Ровер, обсерватории, астероид, новые спутники и ASAT не являются дополнительными условиями.

`Act` соответствует четырём актам Orbital Frontier: месяцы 1–6, 7–12, 13–18, 19–24.

## 2. Публичные сигнатуры `OrbitalEngine`

```csharp
public OrbitalState State { get; private set; }

public OrbitalState StartNew(string playerIso3, int seed);
public bool Load(OrbitalState loaded, out string reason);

public IReadOnlyList<OrbitalActionDefinition> GetActions();
public IReadOnlyList<OrbitalActionDefinition> GetActions(string factionId);

public OrbitalActionResult ExecuteAction(
    string actionId, string targetId = null, string option = null);
public OrbitalActionResult ExecuteAction(OrbitalActionRequest request);

public bool CancelAction(string commandId, out string reason);

public OrbitalLaunchPreview LaunchPreview();
public OrbitalLaunchPreview LaunchPreview(string factionId);

public OrbitalMonthReport AdvanceMonth();
```

### Семантика вызовов

- `StartNew` принимает ровно три латинские буквы ISO3; неверное значение вызывает `ArgumentException`. Список стран не берётся из Core.
- `Load` сначала проверяет версию, ruleset, месяц/акт, стороны, уникальные слои, обязательные объекты, очереди, вложенные `null`-элементы и конечность ключевых чисел. При ошибке текущее `State` не заменяется, а входной snapshot не нормализуется. Загрузка не делает роллов, не разрешает команды повторно и не меняет `Revision`.
- `GetActions` возвращает копии всего каталога. `IsAvailable` и `BlockingReason` учитывают общие условия: фазу, CU, директивы и одноразовые бесплатные действия. Окончательная проверка конкретного `TargetId` выполняется в `ExecuteAction`.
- `ExecuteAction(string …)` использует игрока, текущий месяц и текущий `Revision`, а `CommandId` создаёт автоматически.
- В `OrbitalActionRequest`: `Month = 0` означает текущий месяц; пустой `FactionId` — игрок; `ExpectedRevision = -1` — текущий revision. Явно переданные значения проверяются строго.
- Повтор существующего `CommandId` возвращает `Duplicate = true` и не меняет состояние, включая сохранённую историю.
- `CancelAction` удаляет только неподтверждённую команду из `PendingCommands`.
- `LaunchPreview` не создаёт RNG-записей и не меняет состояние.
- `AdvanceMonth` при неверной фазе/завершённой партии вызывает `InvalidOperationException`.
- Вторая сторона использует тот же валидатор через `OrbitalActionRequest.FactionId = "AI"`. Автономная AI-политика в этом срезе не включена.

## 3. Действия

Все действия, если не указано иначе, стоят **1 директиву**. `TargetId` и `Option` чувствительны к перечисленным значениям; `ActionId` нормализуется в нижний регистр.

| ActionId | CU | TargetId | Option / эффект |
|---|---:|---|---|
| `develop_program` | 4 | пусто или `moon` | +12 RP, до 48. |
| `research_track` | 3 | `propulsion`, `reliability`, `autonomy`, `science_instruments`, `environmental_protection` | +12 RP; модификаторы science/высокой напряжённости. |
| `independent_test` | 4 | пусто | +1 тест, максимум 3; требует разработку 48. |
| `produce_launch_vehicle` | 5 | пусто | +0,5 производства; максимум 2 носителя. |
| `launch_mission` | 12 | пусто | Окно 6/10/14/18/22; один носитель и общий range slot. |
| `intelligence_analysis` | 2 | пусто | Базовая разведка +0,15 до 0,85. |
| `diplomatic_channel` | 2 | пусто | Напряжение −(6…12) по легитимности. |
| `emergency_funding` | 0, **0 директив** | пусто | Раз за акт: +12 CU, stability −0,04, legitimacy −0,02. |
| `survey_layer` | 2 | `leo`, `meo`, `heo`, `geo`, `cislunar` | `SurveyBonusPending = 0,18` на текущий тик. |
| `uav_reconnaissance` | 1 | Непустой абстрактный театр | Два тика; низкая связь оставляет половину бонуса; без оружия. |
| `build_space_asset` | 5 | Гражданский класс ниже | `Option` — слой; `ready` со следующего тика. |
| `launch_space_asset` | 6 | ID своего `ready` актива | Чётный месяц 2–22; носитель, слот, открытые коридоры. |
| `maintain_asset` | 4; 3 при `operations` | ID своего актива | Readiness +0,15, integrity +0,25; окно не нужно. |
| `dispose_asset` | 2; 1 при `operations` | ID своего актива | `retired`, слот свободен, debris −1 в debris-слое. |
| `debris_remediation` | 6 | Debris-слой | Tracking ≥ 0,45; −8 или −12 при `safety`; cooldown 3. |
| `coordinate_catalog` | 3 | пусто | Tracking +0,08, coordination +0,15; cooldown 2. |
| `open_catalog` | 0, **0 директив** | пусто | Раз за акт: tracking/coordination +0,10. |
| `set_agency_mandate` | 3 | `science`, `safety`, `operations` | Четыре тика; замена без возврата. |
| `request_observatory_time` | 2 | `hubble`, `jwst` или ID своей `ground_observatory` | Раз за акт на актив, cooldown 6, пакет 4 science + 6 RP. |
| `build_ground_observatory` | 6 | пусто | `Option = tracking` (+0,15 покрытия) или `astronomy` (прогресс ×1,2). |
| `plan_rover_task` | 1 | Пусто или ID своего ровера | `Option = polar_environment`, `geological_profile`, `engineering_regolith`; два тика. |
| `survey_asteroids` | 2 | Пусто или `SV-26A` | Detection: +(40 + 20 × observation), без потери прогресса. |
| `characterize_asteroid` | 2 | Пусто или `SV-26A` | Tracking: +50; при 100 раскрывается риск и даётся 5 science. |
| `decide_asteroid` | **0 директив** | Пусто или `SV-26A` | `Option = coordinate` стоит 2 CU; `decline` стоит 0 CU и всегда безопасен на этапе decision. |
| `counterspace_posture` | 4 | Пусто | Напряжение 20–59; readiness −0,03, напряжение +4, без цели/мусора. |
| `destructive_counterspace` | 8 | **Только** `leo`, `meo`, `heo`, `geo`, `cislunar` | Напряжение 60–79, мандат/самооборона, cooldown; абстрактный результат и мусор. |
| `pass` | 0, **0 директив** | пусто | Никаких эффектов. |

Допустимые пары `build_space_asset`:

- `earth_observation`: `leo`, `heo`;
- `communications`: `leo`, `heo`, `geo`, `cislunar`;
- `navigation`: `meo`;
- `weather_economic`: `leo`, `geo`;
- `science_telescope`: `leo`;
- `tracking`: `leo`, `heo`, `geo`, `cislunar`;
- `servicer`: `leo`, `meo`, `heo`, `geo`, `cislunar`.

Новые построенные активы имеют `IsMilitarySupport = false`. Начальные GAME-активы наблюдения/связи/навигации являются абстрактной военной поддержкой. Hubble, JWST, наземная наука, роверы, астероид и новые гражданские активы не могут быть целями ASAT. Конкретный asset ID как `TargetId` для `destructive_counterspace` отклоняется.

Для ASAT хост сценария заранее задаёт `HasCounterspaceMandate` или `HasSelfDefenseAuthorization`; команды самоназначения мандата нет. В коде отсутствуют баллистика, наведение, дальность, боекомплект, уязвимости и физические перехваты.

## 4. Точные DTO

Все перечисленные классы помечены `[Serializable]`, являются `sealed` и имеют публичный неявный конструктор без параметров. Поля публичные; списки инициализируются. Ниже порядок соответствует `OrbitalState.cs`.

### `OrbitalState`

```csharp
const int CurrentSaveVersion = 1;
const int TotalMonths = 24;
int SaveVersion; string SchemaVersion; string RulesetVersion; string RulesetHash;
string PlayerIso3; string OpponentId; int Seed; int Month; int Act; string Phase;
int Revision; int Tension; int CriticalEscalationStreak;
bool IsFinished; bool IsVictory; string EndingReason;
int NextAssetSequence; int NextCommandSequence; int NextPacketSequence;
List<OrbitalLayerState> Layers; List<OrbitalAssetState> Assets;
List<OrbitalFactionState> Factions; List<OrbitalAsteroidState> Asteroids;
List<OrbitalCommand> PendingCommands; List<OrbitalCommand> LockedCommands;
List<OrbitalActionResult> CommandHistory; List<OrbitalRngRecord> RngJournal;
List<OrbitalLogEntry> Log; List<OrbitalMonthReport> Reports;
List<OrbitalDataPacket> PendingDownlinks; List<OrbitalDataPacket> DeliveredPackets;
OrbitalFactionState GetFaction(string id);
OrbitalLayerState GetLayer(string id);
OrbitalAssetState GetAsset(string id);
OrbitalAsteroidState GetAsteroid(string id);
```

### `OrbitalFactionState`

```csharp
string Id; double TreasuryCu; int DirectivesRemaining;
double Stability; double Legitimacy; double Sovereignty; double Intelligence;
double Science; double Prestige; double LegacyScore; int NegativeTreasuryStreak;
double CommunicationQuality; double NavigationQuality; double ObservationQuality;
double EffectiveIntelligence; double BaseLogisticsCapacity; double EffectiveLogisticsCapacity;
int PlanetaryHeritage; bool HasCounterspaceMandate; bool HasSelfDefenseAuthorization;
OrbitalMoonProgramState Moon; OrbitalAgencyState Agency;
List<OrbitalResearchState> ResearchTracks; List<OrbitalRoverState> Rovers;
List<OrbitalUavBonusState> UavBonuses; List<OrbitalCooldownState> Cooldowns;
List<OrbitalObservatoryUseState> ObservatoryUses; List<int> EmergencyFundingActsUsed;
OrbitalResearchState GetResearch(string id);
OrbitalRoverState GetRover(string id); // null/empty id -> первый ровер
```

### Остальные state-DTO

```csharp
// OrbitalResearchState
string Id; double Rp;

// OrbitalAgencyState
int Level; double Reputation; string ActiveMandate; int MandateTicksRemaining;
List<int> OpenCatalogActsUsed;

// OrbitalMoonProgramState
string Destination; string Phase; double DevelopmentRp; double DevelopmentRequiredRp;
int Tests; int Heritage; int Rush; double VehicleBuildFraction;
int LaunchVehicleInventory; int Attempts; int LaunchTick; int ArrivalTick;
string ActiveMissionId; string FailedPhase; double ScienceAwarded; bool ScienceComplete;

// OrbitalLayerState
string Id; int CapacityPerFaction; int NeutralCapacity;
bool UsesOrbitalSlot; bool DebrisModel; double DebrisLoad; double Congestion;
double Tracking; double Coordination; double KesslerRisk; double Access; string Status;
bool IsClosed; int ClosureTicksRemaining; int ClosureStartedTick; int ClosureMaximumEndTick;
int EmergencyCorridorUntilTick; bool InternationalCorridorUsed;
double NaturalDebrisDecay; double SurveyBonusPending;
List<string> OccupantAssetIds; List<string> TransitReservationIds;

// OrbitalAssetState
string Id; string OwnerId; string ClassId; string LayerId; string SlotId;
double Readiness; double Integrity; double Autonomy; double ServiceOutput;
string Status; string CurrentTask; int TaskTicksRemaining; int AvailableTick;
int CooldownUntilTick; int NextMaintenanceTick; bool UsesNationalSlot;
bool ProtectedScienceAsset; bool IsMilitarySupport;
double TrackingCoverageGain; double AsteroidProgressMultiplier;

// OrbitalRoverState
string Id; string OwnerId; string ProgramId; string Destination; string Status;
double Energy; double InstrumentIntegrity; int AutonomyLevel; int TestsInherited;
string CurrentTask; int TaskTicksRemaining; int ProfileHeritage;
List<string> CompletedTaskIds; List<OrbitalDataPacket> DataBuffer;

// OrbitalAsteroidState
string Id; bool IsFictional; string Status;
double DetectionProgress; double TrackingProgress;
double HazardScore; double ResourceScore; double ScienceValue;
bool HazardRevealed; string Resolution; int ResolvedTick;

// OrbitalDataPacket
string Id; string OwnerId; string SourceId; double Science; double ResearchRp;
int CreatedTick; bool Awarded; int AwardedTick;

// OrbitalUavBonusState
string Theater; double ObservationBonus; double IntelligenceBonus; int TicksRemaining;

// OrbitalCooldownState
string Key; int ReadyTick;

// OrbitalObservatoryUseState
string AssetId; int Act;
```

`OrbitalAsteroidState.HazardScore/ResourceScore` — истинное состояние для симуляции. UI должен скрывать их до `HazardRevealed = true`. Статусы строго: `detection → tracking → decision → resolved`; `Resolution = safely_declined` или `international_coordination`. Нет столкновения с Землёй, внезапного поражения, weaponize/redirect и добычи.

### Команды и результаты

```csharp
// OrbitalActionRequest
string CommandId; int Month; string FactionId; string ActionId;
string TargetId; string Option; int ExpectedRevision;

// OrbitalCommand
string CommandId; int Month; string FactionId; string ActionId;
string TargetId; string Option; int ExpectedRevision;

// OrbitalActionResult
bool Accepted; bool Duplicate; string CommandId; string ActionId;
string Reason; double CuCharged; int Revision;

// OrbitalActionDefinition
string ActionId; string Category; string Description; int DirectiveCost;
double CuCost; bool RequiresTarget; bool IsAvailable; string BlockingReason;
```

`CuCharged` заполняется фактическим списанием при resolution. У pending/rejected/duplicate-результата нового списания нет. Команды сортируются по `Month`, затем ordinal `FactionId`, затем ordinal `CommandId`. Если ранняя команда изменила условия поздней, поздняя отклоняется без списания; это записывается в отчёт.

### Forecast, журналы и отчёты

```csharp
// OrbitalLayerForecast
string LayerId; double Risk; double Access; string Status; bool LaunchBlocked;

// OrbitalLaunchPreview
string FactionId; int Month; bool CanLaunch; double CuCost;
int NextAlternativeWindow; bool ProtectedLastWindow;
double LaunchProbability; double TransitProbability;
double ArrivalProbability; double MissionProbability;
List<string> BlockingReasons; List<OrbitalLayerForecast> LayerRisks;
List<string> PrimaryRisks; // не более трёх

// OrbitalNamedValue
string Key; string Value; // Value использует invariant/R формат

// OrbitalRngRecord
string Key; int Month; string Phase; string FactionId; string EntityId;
string RollKind; int RollIndex; double Value; double Threshold; bool Succeeded;
List<OrbitalNamedValue> FormulaInputs;

// OrbitalLogEntry
int Month; string Category; string FactionId; string Text;

// OrbitalMonthReport
int Month; List<OrbitalActionResult> ActionResults; List<string> Warnings;
int DebrisEventCount; bool IsFinished; bool IsVictory; string EndingReason;
List<string> OptionalBadges;
```

## 5. RNG и формулы

```csharp
// OrbitalKeyedRoll
public static double Roll(string rulesetVersion, int seed, int tick, string phase,
    string factionId, string entityId, string rollKind, int rollIndex);
public static string RulesetHash(string rulesetVersion);
public static string JournalKey(int tick, string phase, string factionId,
    string entityId, string rollKind, int rollIndex);
public static string Number(double value);
```

Канонический вход SHA-256: string-поля в UTF-8 с 32-bit big-endian длиной; `seed`, `tick`, `rollIndex` — 32-bit big-endian. Порядок: ruleset, seed, tick, phase, faction, entity, kind, index. Первые 8 байт digest образуют big-endian `uint64`; результат делится на 2^64. Визуализация, FPS и Load роллов не создают.

`OrbitalRules` предоставляет публичные игровые формулы и каталог:

```csharp
public const string RulesetVersion;
public const string AsteroidId; // SV-26A
public static readonly int[] MoonWindows;
public static readonly string[] LayerIds;
public static readonly string[] ResearchIds;

public static OrbitalActionDefinition GetDefinition(string actionId);
public static List<OrbitalActionDefinition> CopyCatalog();
public static OrbitalActionDefinition CopyDefinition(OrbitalActionDefinition source);
public static double ActionCost(OrbitalFactionState faction, string actionId, string option);
public static List<OrbitalLayerState> CreateLayers();
public static OrbitalFactionState CreateFaction(string id);
public static void AddStartingAssets(OrbitalState state, string factionId);
public static void AddNeutralScience(OrbitalState state);
public static OrbitalAssetState CreateBuiltAsset(string id, string ownerId,
    string classId, string layerId, int availableTick);
public static bool IsAllowedBuild(string classId, string layerId);
public static bool IsMoonWindow(int month);
public static int NextMoonWindow(int month);
public static int ResearchLevel(OrbitalFactionState faction, string id);
public static double LaunchProbability(OrbitalFactionState faction);
public static double TransitProbability(OrbitalFactionState faction);
public static double ArrivalProbability(OrbitalFactionState faction);
public static double Risk(OrbitalLayerState layer);
public static double Access(double risk);
public static string RiskStatus(double risk, bool closed);
public static double Clamp(double value, double min, double max);
public static int ClampInt(int value, int min, int max);
```

Эталон r2/a1/e0/x2/h0/c1/q0: `P_launch = 0,915`, `P_transit = 0,910`, `P_arrival = 0,805`, `P_mission ≈ 0,6703`. Мусор влияет на доступ/закрытие и отдельный minor-инцидент, но не добавляет скрытый второй ролл носителя.

## 6. Автономные self-tests

Файлы `Assets/Tests/Orbital` образуют отдельный `net8.0` console project без Unity и внешних пакетов:

```csharp
public static int OrbitalSelfTests.RunAll(); // число пройденных групп или исключение
public static int OrbitalSelfTestProgram.Main(); // 0 = успех, 1 = исключение
```

На другом ПК из `game/SovereignVector`:

```bash
dotnet run --project Assets/Tests/Orbital/OrbitalSelfTests.csproj
```

Покрытие: 14 групп, включая 1000 seeded-прогонов по 24 тика; эталонные 58 CU; последнее окно; слоты; cooldown; временные закрытия; экономические минимумы; JSON round-trip; отклонение malformed/null snapshot без замены текущего `State`; ровер; Hubble/JWST; SV-26A; ASAT-запреты. **На текущем ПК тесты, Unity и build не запускались.**

## 7. Ограничения среза

- Нет интеграции с Core/GameApp/UI/Map/Editor и нет автоматической AI-политики; сторона `AI` управляется теми же командами.
- Нет сетевого транспорта, lobby, matchmaking и удалённой модели доверия.
- Нет файлового SaveService: сериализацию, атомарную запись и выбор каталога выполняет хост. DTO и `Load` сохраняют snapshot без повторного resolution.
- Нет реальной орбитальной механики, эфемерид, координат, манёвров, физического мусора или операционного оружейного моделирования.
- `deep_space` присутствует как слой, но дальние экспедиции, добыча, ресурсные узлы и полноценные Mars/Titan/Europa не реализованы.
- Нет HUD/рендера и визуальных vignette. `LaunchPreview` и журналы являются данными для будущего HUD.
- Случайный debris incident ограничен одним глобально за тик; Hubble получает только временный `degraded`, JWST не наследует LEO-мусор.
