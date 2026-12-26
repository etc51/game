# LivingWorldController — presentation API

Namespace: `SovereignVector.Environment`.

Модуль создаёт только собственные дочерние объекты `LivingWorld_Generated` и собственные runtime mesh/material/texture. Он не меняет `WorldMapController`, simulation, маршруты, запуски, экономику, RNG или save-state.

## Подключение

`Initialize` вызывать после `WorldMapController.Initialize`, на главном потоке Unity:

```csharp
using SovereignVector.Environment;

// livingWorld — LivingWorldController; map — уже инициализированный WorldMapController.
livingWorld.Initialize(map);
livingWorld.SetMonth(1);
livingWorld.SetNightMode(map.IsNightMode);
livingWorld.SetReducedMotion(false);
livingWorld.SetVisible(true);
```

`Dispose()` идемпотентен; `OnDestroy()` вызывает его автоматически. После `Dispose()` повторная инициализация того же компонента запрещена. Не уничтожает карту или чужие ресурсы.

## Публичные методы

| Метод | Поведение |
|---|---|
| `Initialize(WorldMapController map)` | Один раз создаёт шесть current meshes, один cloud quad, штормовой quad/контур и forecast line. Все позиции проходят через `map.GeoToWorld`. |
| `SetMonth(int value)` | Зажимает месяц в `1..24`, сбрасывает presentation clock и применяет авторский кадр. |
| `SetNightMode(bool enabled)` | Меняет только цвета environment-слоёв; базовой картой продолжает управлять существующий интегратор. |
| `SetReducedMotion(bool enabled)` | Немедленно останавливает cloud drift, current strokes и storm spin. Статические стрелки, контуры и фазы сохраняются. |
| `SetVisible(bool enabled)` | Включает/выключает весь environment root; не влияет на игровое состояние. |
| `Dispose()` | Освобождает только собственные объекты и ресурсы. |

Свойства: `CurrentMonth`, `IsNightMode`, `IsReducedMotion`, `IsVisible`, `CurrentFrame`. `CurrentFrame` предоставляет внешнему UI фазу шторма, severity range, confidence, forecast track и `AffectedRouteIds`; модуль сам не создаёт UI.

## Авторский сценарий

- 24 стабильных месячных кадра `LivingWorldScenario.GetFrame(month)`.
- Шторм `storm_north_atlantic_04`: месяц 3 — forecast с пунктирным треком; 4 — active; 5 — decaying; 6 — resolved; затем скрыт.
- Шесть магистральных течений; статические стрелки присутствуют всегда. Движение светлых штрихов декоративно.
- Один облачный XZ quad; coverage/opacity/drift берутся из месячного кадра. Маска 512 × 256 генерируется детерминированными формулами один раз, без RNG и внешних данных.
- Данные стилизованы для альтернативной истории и не являются реальным прогнозом погоды.

## Рендеринг и отказоустойчивость

- Четыре URP Unlit transparent shader’а: `EnvironmentCurrent`, `EnvironmentLine`, `EnvironmentCloud`, `EnvironmentStorm`; один общий material на класс, параметры через `MaterialPropertyBlock`.
- Нет `OnGUI`, legacy Input, Compute, volumetrics, Scene Color, тесселяции, частиц, молний, pulsing или полноэкранных вспышек.
- Порядок sorting: currents `-60`, clouds `-50`, storm `-40`. Отрицательный offset оставляет существующие границы/выбор с порядком `0` выше погоды. Высоты XZ согласованы с картой.
- Если shader недоступен или не поддерживается, отключается только его слой с warning; magenta fallback специально не создаётся.
- Один effect shader использует не более одной texture sample; current/line/storm не используют текстуры.

## Self-tests

```csharp
LivingWorldSelfTests.RunAll();
```

Тесты не требуют NUnit, не запускаются сами и проверяют только чистую state-модель: 24 кадра, диапазоны/finite, шесть течений, стабильные ID, dateline fixture, storm timeline и повторяемость чтения. Они не являются compile-test или render-test.

## Ограничения и необходимая приёмка

- На текущем ПК Unity Editor/player/build не запускались. Компиляция Unity, импорт shader’ов, кадр, сортировка и производительность **не проверены**.
- Для player-сборки четыре shader’а, загружаемые через `Shader.Find`, должны быть явно включены через существующий asset reference или Always Included Shaders. Project Settings не изменялись; без включения соответствующий слой безопасно отключится.
- Стрелки размещены по world-space расстоянию; требуемые 48–72 screen px необходимо проверить на целевых камерах и разрешениях.
- Нет локального ослабления облаков над выбранной страной/столицей: для этого нужен отдельный безопасный mask/selection contract. Облачность пока имеет низкую общую alpha и находится ниже существующего выбора.
- Нет текстовых меток и числового UI; внешний UI может читать `CurrentFrame` без записи в simulation.
- Нет автоматического quality detection, адаптивного render scale или low/high переключателя. Нормальный режим добавляет только слабое декоративное движение; reduced motion полностью статичен.
- Нет реализации route/economy/launch modifiers, snapshot hashing, save/load, астероида или космических сцен.
- Изменение `worldUnitsPerDegree` после инициализации не поддерживается; при таком изменении пересоздать компонент.
