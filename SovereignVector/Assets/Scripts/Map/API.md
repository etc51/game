# SOVEREIGN VECTOR — API карты

## Состав

- `WorldMapController.cs` — построение карты, выбор стран, режимы и навигация камеры.
- `WorldMapData.cs` — сериализуемые `JsonUtility` DTO.
- `WorldMapTriangulator.cs` — ear clipping без внешних пакетов, включая соединение отверстий мостами.
- `Assets/StreamingAssets/Data/world-map.json` — компактные исходные координаты.
- `Assets/StreamingAssets/Data/SOURCE-world-map.txt` — происхождение, правила и статистика преобразования.
- `game/tools/prepare_world_map.py` — воспроизводимый генератор на стандартной библиотеке Python.

Пространство имён: `SovereignVector.Map`.

## Подключение

```csharp
using SovereignVector.Map;
using UnityEngine;

public sealed class MapOwner : MonoBehaviour
{
    [SerializeField] private Camera mapCamera;
    [SerializeField] private TextAsset mapJson;
    [SerializeField] private Texture2D dayTexture;
    [SerializeField] private Texture2D nightTexture;
    [SerializeField] private WorldMapController worldMap;

    private void Awake()
    {
        worldMap.Initialize(mapCamera, mapJson, dayTexture, nightTexture);
        worldMap.CountryClicked += OnCountryClicked;
    }

    private void OnCountryClicked(string iso3)
    {
        // Подключение сценарной логики остаётся на вызывающем модуле.
    }

    private void OnDestroy()
    {
        worldMap.CountryClicked -= OnCountryClicked;
    }
}
```

`Initialize` вызывается один раз. Переданная камера переводится в ортографический режим; контроллер задаёт её положение и поворот над плоскостью XZ. Ночная текстура может быть `null`: тогда используется дневная.

Обязательные материалы загружаются во время инициализации:

- `Resources/Materials/MapBase`;
- `Resources/Materials/MapCountry`;
- `Resources/Materials/MapBorder`;
- `Resources/Materials/MapSelection`.

Контроллер не создаёт материалы и не пишет assets. Если материал отсутствует, инициализация завершается с понятным `InvalidOperationException`. Для совместимости с URP и Built-in через `MaterialPropertyBlock` задаются обе пары свойств: `_BaseColor`/`_Color` и `_BaseMap`/`_MainTex`.

## Публичный API

```csharp
void Initialize(Camera camera, TextAsset mapJson, Texture2D day, Texture2D night)
event Action<string> CountryClicked
void SetSelectedCountry(string iso3)
void SetNightMode(bool enabled)
void FocusCountry(string iso3)
Vector3 GeoToWorld(float longitude, float latitude, float height = 0f)
void SetOperationalMode(bool enabled)
```

Дополнительные свойства для интеграции:

```csharp
string SelectedCountryIso3 { get; }
bool IsNightMode { get; }
bool IsOperationalMode { get; }
float MapWidth { get; }
float MapHeight { get; }
```

### `CountryClicked`

Вызывается с трёхбуквенным ISO после клика по стране. Клик также вызывает `SetSelectedCountry`. Клик по воде не очищает текущий выбор и не вызывает событие.

### `SetSelectedCountry`

ISO нечувствителен к регистру. `null`, пустая строка или пробелы снимают выделение. Неизвестный ISO можно сохранить как состояние, но видимого выделения он не создаёт. Метод не перемещает камеру.

### `SetNightMode`

Переключает текстуру базы и палитру заливок/границ. Состояние можно задать до инициализации.

### `FocusCountry`

Центрирует камеру на самом большом внешнем кольце страны и подбирает ортографический размер по его bounds с запасом. Это исключает ложный фокус на весь мир у стран с удалёнными островами. Метод не меняет выбранную страну.

### `GeoToWorld`

Проекция equirectangular: долгота → X, широта → Z, `height` → Y. Результат — мировая позиция с учётом `Transform` контроллера. Долгота ограничивается `[-180, 180]`, широта — `[-90, 90]`.

По умолчанию один градус равен `0.1` world unit, поэтому база имеет размер `36 × 18`. Масштаб можно изменить через сериализованное поле `worldUnitsPerDegree` до инициализации.

### `SetOperationalMode`

`false` отключает выбор, pan и wheel zoom и сбрасывает незавершённый drag. Рендер, выделение и программные вызовы остаются доступными. Значение по умолчанию — `true`.

## Управление

Используется только Input System (`Mouse.current`), legacy `Input` и `OnGUI` не используются.

- ЛКМ без drag — выбрать страну.
- Drag ЛКМ после порога 6 px — перемещение карты; после него клик не срабатывает.
- Drag ПКМ или средней кнопкой — перемещение карты.
- Колесо — масштаб относительно позиции курсора.

Ортографический размер и центр камеры ограничены. При широком viewport карта центрируется по недоступной для pan оси вместо выхода за края.

## Формат JSON

```text
countries[] {
  iso3: string,
  nameRu: string,
  nameEn: string,
  labelLongitude: number,
  labelLatitude: number,
  polygons[] {
    points[] { x: number, y: number }
  }
}
```

`x`/`y` — долгота/широта в градусах. В JSON нет повторяющейся замыкающей точки: `LineRenderer.loop` и триангулятор замыкают кольца сами.

Каждое кольцо хранится отдельно. Ориентация сохраняет топологическую информацию без дополнительных полей:

- внешнее кольцо — против часовой стрелки (CCW, положительная signed area);
- отверстие — по часовой стрелке (CW, отрицательная signed area).

Runtime сопоставляет отверстие с наименьшим содержащим его внешним кольцом той же страны. Триангулятор соединяет отверстия видимыми мостами; если безопасный мост или ear clipping не удаётся, используется заливка только реального внешнего кольца. Граница отверстия остаётся видимой, а hit testing продолжает исключать его. Никакие новые границы не синтезируются.

## Антимеридиан

Координаты Natural Earth не разворачиваются в диапазон `0…360` и не сдвигаются. Неполярный сегмент длиннее 180° по долготе считается небезопасным: его заливка не строится, а линия разрезается, чтобы не проводить ложную границу через всю карту. Такое кольцо также исключается из hit testing.

Отдельно разрешено исходное замыкание Антарктиды между `-180` и `180` на одной широте возле полюса (`|lat| >= 89`). Оно является реальной частью исходного кольца, а не переходом через антимеридиан.

## Выбор и играбельные страны

Клик выполняет `Camera.ScreenPointToRay`, пересечение с плоскостью карты и point-in-polygon по исходным кольцам; сначала проверяются bounds. Отверстия исключаются из результата. MeshCollider не требуется.

Постоянно подсвечиваются восемь стартовых стран сценария:

`RUS`, `USA`, `CHN`, `IND`, `DEU`, `FRA`, `BRA`, `JPN`.

Остальные страны доступны для геометрического выбора, но визуально приглушены. Признак подсветки не изменяет сценарную доступность: это решает вызывающий модуль.

## Генерация и локальная проверка

Из каталога `game`:

```bash
python tools/prepare_world_map.py
python tools/prepare_world_map.py --check
```

Генератор использует `ISO_A3`, а при `null`/`-99` — `ADM0_A3`; округляет координаты до 6 знаков, удаляет повторные точки кольца, отсекает вырожденные кольца и проверяет диапазоны координат. JSON по умолчанию компактный, UTF-8, без NaN.
