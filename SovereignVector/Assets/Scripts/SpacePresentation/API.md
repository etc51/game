# LunarPresentationController API

Namespace: `SovereignVector.SpacePresentation`.

Модуль предназначен только для показа уже рассчитанного лунного исхода. Он не содержит ссылок на `GameApp`, `Core`, `Map`, существующий `UI` или `Effects`; интегратор передаёт данные и вызывает методы, но сам модуль не выполняет gameplay-операций и не использует RNG.

## Публичный контракт

```csharp
void Initialize(Camera camera)
void Play(MissionPresentationData resolvedOutcome)
void Skip()
void SetReducedMotion(bool enabled)
void ReturnToMap()
```

Свойства:

- `LunarPresentationPhase CurrentPhase`;
- `bool IsPlaying` — активны departure/transfer/orbit/landing;
- `bool IsTelemetryVisible`;
- `bool ReducedMotion`;
- `bool WasLastPresentationSkipped`.

События:

- `Action<LunarPresentationPhase> PhaseChanged`;
- `Action<MissionPresentationData> TelemetryReady` — получает защитную копию snapshot;
- `Action ReturnedToMap`.

## Подключение

`Initialize(Camera)` вызывается один раз. Метод загружает shared materials и NASA-текстуры, создаёт повторно используемые meshes/renderers и отдельную выключенную presentation camera. Повторная инициализация отклоняется.

```csharp
var presentation = gameObject.AddComponent<LunarPresentationController>();
presentation.Initialize(mapCamera);

var resolved = new MissionPresentationData
{
    MissionId = "lunar-2026-01",
    Success = true,
    FailurePhase = LunarFailurePhase.None,
    Title = "Лунная миссия успешна",
    Description = "Посадка подтверждена; результат уже записан simulation resolver.",
    Architecture = "Независимый запуск",
    ScienceZone = "Выбранная сценарием зона",
    LaunchMonth = 22,
    RemainingTicks = 2,
    Reliability = 73,
    Roll = 41,
    Science = 12,
    Prestige = 4,
    Legacy = 2,
    Reasons = new[] { "Прибытие подтверждено.", "Научный пакет передан." }
};
presentation.Play(resolved);
```

Для неудачи задайте `Success = false` и фазу `FailurePhase`. `None` для неудачи нормализуется в `Landing`. Неудачная фаза использует схему потери сигнала и пунктирный coral-вектор; последующие недостигнутые фазы не проигрываются. Взрыва, обломков и нового расчёта исхода нет.

`Play` делает глубокую копию DTO, включая массив причин. Последующие изменения исходного объекта не меняют показ. Вызов `Play` во время другого показа сначала выполняет `ReturnToMap()`.

## Состояния и время

```text
Inactive → Departure → Transfer → LunarOrbit → Landing → Telemetry
```

- Длительности: 2,4 / 1,9 / 1,9 / 2,4 секунды, с использованием `Time.unscaledDeltaTime`.
- При ранней неудаче следующим состоянием после заданной failure phase становится `Telemetry`.
- `Telemetry` не имеет принудительного таймера и завершается только внешним `ReturnToMap()`.
- `Skip()` идемпотентен: из любой активной фазы он показывает итоговую статичную композицию и полную телеметрию; повторный вызов ничего не делает.
- `SetReducedMotion(true)` мгновенно приводит текущую фазу к статичной композиции, отключает перемещение аппарата и star parallax. Статичные фазы сохраняют тот же текст и исход; обязательной анимации нет.
- `ReturnToMap()` идемпотентен, скрывает root и восстанавливает только исходное значение `sourceCamera.enabled`.

## Камера и существующая карта

Модуль не меняет transform, orthographic size, clear flags или culling mask исходной камеры. Отдельная ортографическая камера видит только автоматически выбранный свободный пользовательский layer. Во время показа исходная камера временно выключается; при возврате восстанавливается её прежнее enabled-состояние. Поэтому прежний map view не требуется вычислять или восстанавливать повторно.

Overlay модуля использует uGUI `LegacyRuntime.ttf`, не содержит `GraphicRaycaster`, не обрабатывает ввод и не подменяет существующий HUD. Кнопки Skip/Return остаются ответственностью внешнего интегратора.

## Ресурсы и графические границы

- `Resources/Space/moon-lroc-color-2k.jpg` — официальный NASA CGI Moon Kit; происхождение и SHA-256 находятся в `Assets/Resources/Space/SOURCES.md`.
- Существующие `Resources/World/earth-day.jpg` и `earth-night.jpg` используются без копирования.
- `SpaceBody`, `SpaceTrail`, `SpaceStarfield`, `SpaceSurface` — четыре shared material, параметры меняются через `MaterialPropertyBlock`.
- Четыре статических starfield mesh, всего 576 звёзд; при отсутствии reduced motion смещение остаётся в пределах небольшого авторского parallax.
- Один авторский mesh-силуэт аппарата, ограниченные LineRenderer-трассы, три текстурированных XZ ridge mesh и мягкая mesh blob-тень.
- Нет volumetrics, realtime shadows, particles, physics, post-processing, `new Material` после импорта, покадрового создания GameObject или material instances.
- Отсутствующий обязательный ресурс или unsupported shader отклоняется в `Initialize` до отключения исходной камеры; magenta fallback не показывается.

## Статические проверки

Из корня Unity-проекта:

```bash
python Assets/Scripts/SpacePresentation/validate_space_presentation.py
```

Проверяются публичные сигнатуры, запрещённые gameplay/RNG API, тяжёлые shader-конструкции, ссылки shader GUID, бюджеты длительностей и звёзд, размеры/хеш NASA JPEG и provenance. Это не заменяет Unity compilation, кадровую приёмку или профилирование built player; такие запуски в рамках данной задачи не выполнялись.
