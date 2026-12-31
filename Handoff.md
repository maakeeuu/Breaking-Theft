# Передача проекта другу и GPT-6.3 Astra

## Canyon Outfitters · покупки и домашние гардеробы

Запустить Blender 5.3 в фоне с `--factory-startup --python SourceArt/StreetLife/tailor.py -- <путь.blend>`. Программа считывает исходную футболку и скелет из CharacterAnimationPhaseII, кроит жилет по поверхности и экспортирует FieldVest.fbx, Fabrics.abqset и текстуры Cut*. Для головных уборов аналогично вызвать streetwear.py. Плетение полевой шляпы, стёжка и вышивка запечены в цвете, нормалях и масках. Unity импортирует FBX с OutfitImport, перепривязывает к 10 суставам рубашки. Для принудительного импорта вызвать `ABQ.OutfitImport.Refresh`. Порядок вещей в Wardrobe.cs хранится в сохранениях, новые вещи добавлять только в конец своего списка.

## 31 декабря · Canyon Outfitters и торговый зал

Из корня репозитория запустить `py SourceArt/StreetLife/canyon_textures.py <директория кэша>`, затем Blender 5.3 `-b --factory-startup --python-exit-code 1 --python SourceArt/StreetLife/canyon.py -- <путь к сцене.blend>`, после импорта в Unity выполнить `ABQ.StreetAtlasBake.Canyon`. Этот вызов обновляет подложку и обе версии горизонта без изменения общей палитры. Проверенные текстуры и Canyon.abqset уже включены, сети в игре не требуется.

Фактура и исходные карты нормалей с [Poly Haven](https://polyhaven.com/license), CC0. Материалы american_walnut_veneer и walnut_veneer от Jenelle van Heerden, wood_table_worn от Dimitrios Savva и Rico Cilliers, wood_floor_worn и ceiling_interior от Dimitrios Savva, brown_leather от Rob Tuytel, denim_fabric_04 от colormass и Rico Cilliers, tiled_floor_001 от Rob Tuytel и Dimitrios Savva, asphalt_04 от Jenelle van Heerden и Sergej Majboroda. Маски HDRP собраны в canyon_textures.py. Печать, шнуровка, постер и узоры ткани рисуются локально в canyon_textures.py и yardage.py.

## Цельный козырёк и ткань · 31 декабря 2026 года

В Blender 5.3 `SourceArt/StreetLife/streetwear.py` вызывает `mill.py` для единого атласа деталей головных уборов. При экспорте у всех трёх кепок проверяется замкнутость сетки и согласованность направления полигонов. Мелкий рисунок ткани, вышивка, прострочка и рельеф одежды проектируются в альбедо, нормали и маске. Геометрия отвечает за силуэт и форму.

## Пешеходы · 31 декабря 2026 года

`SourceArt/StreetLife/streetwear.py` запускается фоновым Blender 5.3 через `--factory-startup -b --python ... -- <путь к .blend>`. Аксессуары сохраняются в `Streetwear.abqset`, геометрия щетины учитывает базовую сетку NPCMale. `Pavement` строит дорожки с учётом маски Пирмонта и габарита капсулы. `Passers` по одному готовит до 16 ригов из `NM/NPCMale` и `NM/NPCFemale`, `NeighbourLook` ставит вещи и анимирует позы. Удалённые персонажи реже обновляют скелет.

## Уличный транспорт · 31 декабря 2026 года

Сначала запустить `pwsh -File SourceArt/StreetLife/PrintShop.ps1`. Затем `blender -b --factory-startup --python-exit-code 1 -P SourceArt/StreetLife/fleet.py -- <путь к Fleet.blend>`. Без дополнительных аргументов создаются три уровня детализации в Fleet.abqset, карты материалов и редактируемая сцена. Если добавить имя кузова и driver, сохраняется только сцена для осмотра. StreetSetImporter распаковывает меши и карты HDRP в редакторе. Контактные объёмы и оси берутся из той же выгрузки.

За основу взяты размеры и фотографии [Ford F-150 SuperCab](https://en.wikipedia.org/wiki/Ford_F-Series_(eleventh_generation)), [Chevrolet Tahoe GMT900](https://en.wikipedia.org/wiki/Chevrolet_Tahoe), [Camry XV40](https://en.wikipedia.org/wiki/Toyota_Camry_(XV40)), [Civic Coupé](https://en.wikipedia.org/wiki/Honda_Civic_(eighth_generation)) и [Grand Caravan 2008](https://en.wikipedia.org/wiki/Dodge_Caravan). Марки, отделка и мелкие детали адаптированы для игры. Фотографии и чужие модели в набор не входят.

## Кроны и локальные тени

Для пересборки четырёх ветвей в Blender 5.3 запустите `blender -b --factory-startup --python-exit-code 1 -P SourceArt/Albuquerque/Modules/canopy.py -- Albuquerque/Assets/World/Piermont/PiermontBoughs.png 2048 <путь.blend>`. Последний аргумент необязателен. Сохраняйте совпадение порога импорта и альфа-теста 0,48. Не уменьшайте атлас кэшированных точечных теней до 4096 без пересмотра раскладки. Три источника по шесть граней требуют 18 мест, при стороне 4096 помещается 16.

**Рабочая ветка друга — [astra/dev](https://github.com/maakeeuu/Breaking-Theft/tree/astra/dev).** Ветка `main` принадлежит владельцу и его основной команде. Все изменения друга, включая изменения от Unity и агента, должны оставаться в отдельной ветке. Решение о слиянии принимает владелец.

## Улицы, карта, телевизоры и освещение · 31 декабря 2026 года

При изменении геометрии Пирмонта сначала обновите `Piermont.bytes` по инструкции района. Затем из корня репозитория запустите в отдельном процессе Blender 5.3 `blender --background --factory-startup --python-exit-code 1 --python SourceArt/Albuquerque/street_damage.py`. Для сохранения редактируемой сцены добавьте `-- --save-blend <путь.blend>`. Скрипт проверяет исходные грани, экспортирует модели и привязки в `PiermontDamage.bytes`. Публикуйте оба ресурса совместно. При несовпадении контрольных сумм игра оставит исходную ограду и сообщит об ошибке. Если меняете рамы витрин, обновите разбиение в `StreetDamage.Motion.cs` и проверку магазина.

После изменения зданий, участков или дорог пересоберите слои карты командой `unity run Albuquerque --editor-path 'E:/unty/6000.7.1f1/Editor/Unity.exe' --no-tail -- -executeMethod ABQ.StreetAtlasBake.Run`. Редактор читает геометрию в метрах и обновляет `Assets/Interface/Resources/StreetAtlas`. Проверьте соответствие поворота, точки въезда и подписи в игре. Команды для проверки приведены в [Testing.md](Testing.md).

Для старых объектов используйте меню **ABQ → City → Rebuild breakable fixtures** либо тот же запуск с `-executeMethod ABQ.StreetFixturesBake.All`. Экспортёр отделяет от исходных моделей Blender детали мойки, офиса, ресторана, спортмагазина, свалки и гаража. Сохраните изменения `StreetFixtures.asset`, `SalvageFixtures.asset`, `HomeProps.asset` и их метаданных. Во время сборки редактор дополнительно проверяет 14 предметов из `WhiteHouse.abq`. Изменения в `Station.blend` требуют отдельного вызова `blender --background --factory-startup --disable-autoexec --python-exit-code 1 --python SourceArt/SolMesa/station_damage.py`, который обновляет `SolMesaDamage.bytes`. При переносе объектов меняйте границы выделения в соответствующем экспортёре и точки автотестов.

Геометрию экранов обновляет `blender --background --factory-startup --python-exit-code 1 --python SourceArt/Television/Phosphor.py`. При перемещении телевизоров сверьте центры и нормали в `HouseTelevisions`. Для обновления графики передач скомпилируйте `SourceArt/Television/Broadcast.cs` с System.Drawing и передайте программе путь к `Albuquerque/Assets/Game/Resources/ABQ/Broadcast.png`. Анимацией управляет `TubeSignal.shader`. Состояние питания и канал каждого прибора входят в сохранение. В старых сохранениях все экраны выключены.

За адаптацию экспозиции и яркость светильников отвечает `DayNight.Lighting.cs`. Окна соседних домов используют слои района и ограниченный набор переиспользуемых источников. При изменении кадровых настроек HDRP перепроверьте объёмный свет в игре.

## Кровный товар · 30 декабря 2026 года

В основной ветке третья глава открывается за Джесси после школы. Оба звонка Пита проходят через телефон, диалоги идут с субтитрами. Параметр гордыни общий и хранится в сохранении. В игре нет окна выбора исхода. Схема прохождения и запуска проверки описана в [Testing.md](Testing.md).

Участки магазина и свалки привязаны к `BloodCargoProps`. Координаты внутри площадок указаны в метрах относительно корня. Перед изменением сцены в Blender учитывайте подходы к прилавку, кассе, укрытиям из машин, столу и траекторию патруля. Исходники и готовые к импорту пакеты лежат в `SourceArt/BloodCargo`. После редактирования геометрии пересоберите соответствующий пакет в Blender 5.3 и выполните `ABQ.BloodCargoBake.Locations` в Unity. Для одной свалки достаточно `ABQ.SalvageBake.Run`.

Для верстака запустите `SourceArt/BloodCargo/WallKit.py` в Blender 5.3 из отдельного фонового процесса с флагами `--background --factory-startup --python-exit-code 1 --python`. Скрипт сбрасывает сцену и экспортирует FBX в `Assets/Art/BloodCargo/WallKit`. В Unity 6000.7.1f1 вызовите `ABQ.WallKitBake.Run`. Редактор проверяет габариты, назначает материалы и добавляет рабочий свет. Начало координат находится на столешнице в `BloodCargoProps.Bench`. При пересборке дома `JesseHouseBake.Bake` пропускает старую группу `Detail_GarageTools`. Коллайдеры мебели остаются в доме.

## 30 декабря 2026 года · интеграция в main

Владелец свёл `a8e1d83` и `5adb5d6`. Последний включает опубликованные на момент сборки изменения `astra/dev`, `dev-optimization-alpha-test` и `agent/carwash-materials-palette`. Для продолжения берите актуальную `main`. Камера автомобилей и автодома осталась из основной ветки. Мотоцикл использует тот же `DriveCamera`. Старые инструкции по отдельной камере VEX к этой версии не относятся.

У дома появился Ducati 848. Заправка Sol Mesa стоит на северном выезде из Пирмонта, школа дальше по той же дороге за офисом Сола. В старых сохранениях при загрузке переносятся точки внутри прежних участков заправки, школы и трамплина. Для припаркованного мотоцикла сохраняются положение, блокировка, бензин, уровни улучшений и турбина. Перед сохранением сойдите с него.

Чистая копия проекта открывается в Unity 6000.7.1f1. По умолчанию двигатель использует записи Engine Simulator R6 в Unity Audio. Исходный проект, банки и код для лицензированной интеграции FMOD сохранены. Порядок локального подключения описан в [LocalPackages](Albuquerque/LocalPackages/README.md).

## Пирмонт · кровля, ограды, растительность и материалы · 29.12.2026, 20:24

Локальная `astra/dev` от `a94142b732097946f6bc14e25cc61f4e41b1c155`. Слияний и отправки на GitHub не было. Windows x64 1.0, `Windows/Breaking Theft.exe`, GUID `33491b94c2284e8a992c0f606b266fcc`. Сборка и запуск успешны. [Отчёт](SourceArt/Albuquerque/Reports/FinalReport.ru.md) · [Проверки](Testing.md) · [16 пар снимков](<C:/Users/Walter/Documents/Codex/2026-12-18/https-github-com-maakeeuu-breaking-theft/outputs/Piermont/Seams/Release/Review/Compare.html>) · [60 ракурсов и производительность](<C:/Users/Walter/Documents/Codex/2026-12-18/https-github-com-maakeeuu-breaking-theft/outputs/Piermont/Seams/Release/Review/index.html>).

Устранены отдельные скаты трёх гаражей. Высота навесов учитывает свес дома. 4 793 окна на каждом уровне, троек близких проёмов одного размера и высоты по геометрии стекла стало 9 вместо 633. Ограды с боковыми стенками достигли 8 939,8 м. В 229 дворах 6 069 растений, помимо растительности по съёмке. У листвы обновлены ветви и рассеивание света. Пять комплектов карт Poly Haven подключены через PiermontFinishes. Непрозрачные сетки теней объединены для совместимых материалов без изменения глобальных настроек.

30 декабря пройдены 46 автономных тестов и 103 проверки Player с записью, сверены 726 секций. В скрытом окне на RX 580 в 1080p при работающей Dying Light среднее в движении 50,44 FPS, p95 31,28 мс. По пяти наружным точкам за две серии прежний билд дал 52,30 FPS, новый 52,97. Цель 60 FPS остаётся открытой. У 14 концов оград нет очевидного продолжения, вблизи в листве видны плоскости. Внешность большинства соседних домов и дворов в 2009 году известна частично.

При переносе сохранить все карты с метаданными, атлас PiermontBoughs, ресурсы PiermontFinishes, пакет района, скрипты Unity, редакторские инструменты и исходники SourceArt/Albuquerque. [Изменённые файлы](<C:/Users/Walter/Documents/Codex/2026-12-18/https-github-com-maakeeuu-breaking-theft/outputs/Piermont/Seams/Release/Review/ChangedFiles.txt>) · [Контрольные суммы](<C:/Users/Walter/Documents/Codex/2026-12-18/https-github-com-maakeeuu-breaking-theft/outputs/Piermont/Seams/Release/Review/Build.json>) · [Исходники района](<C:/Users/Walter/Documents/Codex/2026-12-18/https-github-com-maakeeuu-breaking-theft/outputs/Piermont/Seams/Release/Piermont-Sources.zip>) · [Отчёты](<C:/Users/Walter/Documents/Codex/2026-12-18/https-github-com-maakeeuu-breaking-theft/outputs/Piermont/Seams/Release/Piermont-Reports.zip>) · [Запись](<C:/Users/Walter/Documents/Codex/2026-12-18/https-github-com-maakeeuu-breaking-theft/outputs/Piermont/Seams/Release/Piermont-Videos.zip>).

## Пирмонт · локальная astra/dev · 29.12.2026, 14:38

Windows x64 1.0, `Windows/Breaking Theft.exe`, GUID `a180674bc2604bfe93f770571e36742d`. Сборка и запуск успешны. [Отчёт](SourceArt/Albuquerque/Reports/FinalReport.ru.md) · [Проверки](Testing.md) · [Сравнение с 8bfaec0b](<C:/Users/Walter/Documents/Codex/2026-12-18/https-github-com-maakeeuu-breaking-theft/outputs/Piermont/Canopy/Release/Review/Compare.html>) · [Материалы](SourceArt/Albuquerque/Reports/CaptureGuide.md). Каталог `outputs/Piermont/Canopy/Release`.

405 деревьев получили группы листьев с четырьмя вариантами ветвей из Blender. Уточнены развилки, добавлены стебли кустарников и продольные посадки в 144 местах у оград. На 229 дворах 5 050 растений в 989 группах. На 24 фасадах уточнено место входа, изменены 92 гаражных проёма без переноса въездов. Восемь вариантов окон. Крупные сетки ближних деталей разделены для отсечения. Две лампы сохраняют тени в пустой комнате. Новая геометрия, материалы, поведение при сборке и проверки входят в ветку.

Пройдены 34 автономных теста и 97 проверок в игре с записью. Проверены 726 секций и 4 791 окно на каждом уровне. На RX 580 в 1080p в движении 49,98 FPS. По двум сериям снаружи 50,28 FPS у старой сборки и 46,97 у новой при работающей Dying Light. Требование 60 FPS не выполнено. Остались тёмные плоскости внутри крон, редкие посадки у части стен и повторы окон. Для неподтверждённых дворов использована оценка по местным ориентирам и замерам.

[Передача ветки](Astra-Handoff.md). Исторические записи ниже описывают предыдущие сборки.

## Дворы на Piermont · локальная astra/dev · 28.12.2026, 20:39

Windows `8bfaec0be5b64bf5b0849bebde7f4b4e`. [Отчёт](SourceArt/Albuquerque/Reports/FinalReport.ru.md) и [результаты замеров](SourceArt/Albuquerque/Reports/PerformanceReport.md). При переносе использовать согласованные Piermont.bytes, PiermontFinishes, PiermontDistrict и исходные материалы листьев JesseHouse. Версия ABQ1 сохранена. Данные и журнал съёмки находятся в `outputs/Piermont/Gardens/Release`. Порядок запуска в [Testing.md](Testing.md).

На 229 дворах размещены 1 000 групп посадок, 619 бордюров и 87 дополнительных патио. 382 линии оград шести видов с боковыми стенками образуют 7,49 км. 121 калитка открыта и неподвижна. Фасады 253 оболочек используют шесть вариантов оформления окон, разные ворота, решётки и козырьки. В четырёх случаях сверены отдельные признаки по фотографиям. Оценочные участки не подтверждены на июнь 2009 года.

27 автономных тестов и 94 игровые проверки прошли, журнал движения содержит 5 265 отрисованных кадров. На RX 580 в 1080p в движении среднее 43,72 FPS. В пяти уличных видах в последовательном замере 31,20 → 31,96 FPS. Параллельно работала Dying Light. Стабильных 60 FPS нет. Местами повторяются фасады, видны резкие края грунта, пустые зоны, угловатые кроны и открытые края застройки.

## Piermont Drive NE · локальная astra/dev · 28.12.2026

Сборка Windows `a5b8daa600434111b7b79c8c501e3200` использует проёмы с откосами, обновлённые покрытия, ограды, растительность и новую раскладку неподвижных групп у ламп. [Отчёт](SourceArt/Albuquerque/Reports/FinalReport.ru.md) и [порядок экспорта](SourceArt/Albuquerque/Reports/GeospatialArchitecture.md). При переносе использовать согласованные версии Piermont.bytes, PiermontFinishes и WorldCells. Контрольные материалы `Courts/Matched` и `Courts/Paired`. Проверены 83 пункта маршрута. Точность всех дворов на 2009 год и стабильные 60 FPS остаются открытыми.

## Piermont Drive NE · локальная astra/dev · 27.12.2026

Сборка с уточнёнными крышами, окнами и дворами имеет GUID `acc2946f643449d6afa9a3ea4901bfc7`. [Отчёт по Пирмонту](SourceArt/Albuquerque/Reports/FinalReport.ru.md) содержит данные контрольного запуска. Хранить ресурсы PiermontFinishes вместе с .meta и обновлять реестр после bake.py. Новые покрытия и расчётные границы не указывают на подтверждённый облик каждого двора 2009 года. В Windows разбиение растительности и кэш ламп применяются к копии сцены на этапе сборки.

Окружение загружается в WhiteResidence через Street. Не дублировать дом Уайтов и его навес при повторном экспорте. Исходники и конфигурация в [SourceArt/Albuquerque](SourceArt/Albuquerque). Перед изменением исходных данных сверить [систему координат](SourceArt/Albuquerque/Reports/GeospatialArchitecture.md), [профили](SourceArt/Albuquerque/Reports/BuildingRegistry.md), [условия передачи](SourceArt/Albuquerque/Reports/DataLicenses.md) и [границы проверки](SourceArt/Albuquerque/Reports/KnownLimitations.md). Инструмент редактора доступен через ABQ → Geography → District inspector. В игре управление и пять пунктов F6 сохранены.

## Cernado Mesa

У машины своя [сцена Blender](SourceArt/Mesa.blend). Для повторной генерации запустите из корня репозитория в PowerShell

```powershell
& 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe' --background --factory-startup --python-exit-code 1 --python .\SourceArt\Recipes\aztek.py
```

[Рецепт кузова](SourceArt/Recipes/aztek.py) вызывает [сборку салона](SourceArt/Recipes/aztek_cabin.py). Команда перезаписывает Mesa.blend, Mesa.abq и MesaFinish.json. Сохраните ручные правки перед запуском. Unity импортирует геометрию через HouseImporter. Для работы с машиной пересобирать дом не требуется.

- `Walk` создаёт `Car` после DayNight. При входе управление передаётся машине, CharacterController выключен до выхода. `HouseKeys.Owned` проверяет владельца единственной связки. Управление руками блокирует выбор героя, телефон и инвентарь. Обновление времени и пауза остаются общими.
- `Mesa.cs` собирает узлы по именам группа__материал и применяет палитру к копиям HDRP-материалов Woven и Outside__WindowFilm. Поворот двери, стрелок и руля зависит от центров в конце aztek.py. В `WalterMotion.Motorist` задана посадка на общей арматуре. При изменении кресла проверьте высоту головы, опору ног и хват руля.
- Для повторной генерации хвата запустите той же командой [aztek_grip.py](SourceArt/Recipes/aztek_grip.py) вместо aztek.py. Скрипт читает обе сцены персонажей и формы кистей HandsetGrip.bytes и JesseGrip.bytes. Перезаписывает только WalterWheel.bytes и JesseWheel.bytes. При импорте FBX скрипт HandsetGrip.cs добавляет форму MesaWheel для двух кистей. В журнале импорта ожидаются 4124 вершины Tailoring и 7260 вершин JP_Hands.
- `CarDynamics.cs` моделирует велосипедную схему с базой 2,75 м, четырьмя высотами контакта и пружинами кузова. Максимальный подшаг 1/120 с. Угол руля зависит от скорости, ручник уменьшает поперечное сцепление. `CarAudio.cs` синтезирует двигатель, качение, скольжение и звуки органов управления.
- Границы заданы в `Street.cs` для существующей дороги от x = −45 до 50 и выезда на z = −17,5. На время игры выключается исходная стенка Overhead Plot front. Взамен добавляются опора под асфальтом и внешний периметр. Слой 9 используется для машины и пешей камеры. При расширении улицы синхронизируйте Street, отдельную группу Course в aztek.py и карту в `Interface/CarView.cs`. Замените ограничение контура на столкновения со сценой до добавления другого транспорта.
- После правок запустите [проверку машины](Testing.md#cernado-mesa). В своей ветке запишите изменения, результаты и выявленные ограничения в Progress.md, а новые зависимости и порядок передачи в Handoff.md.

## Джесси в ветке владельца

Игровые ресурсы уже собраны. В [Jesse.blend](SourceArt/Jesse.blend) редактируется полная сетка. Для её текстур оставьте относительное расположение папок SourceArt и Albuquerque. В игре используется упрощённый FBX. Исходная геометрия Tripo недоступна, имеющаяся развёртка сделана вручную под отдельные участки предоставленных карт. Лицо, волосы, одежда и кисти созданы заново. Волосы и складки одежды закреплены весами на скелете. В Cast.cs подключены моргание и горизонтальное движение глаз. Формы JPFocus и JPBreath управляют лицом и волосками синхронно. WalterMotion передаёт в Cast.DriveFace дыхание грудной клетки, скорость поворота, подъём телефона и интенсивность шага. При замене FBX сохраните обе формы на двух сетках, а также JPBlink, JPLookLeft и JPLookRight на глазах. Симуляции ткани пока нет.

**После изменения модели** запустите ABQ → Rebuild Jesse, затем ABQ → Build for Windows и проверьте `-abqTest -abqHouse` в одном разрешении 1920×1080. Сравните JesseRest и JesseFocus и обновите снимки из игры после проверки. Скрипт jesse_face.py сам вызывает jesse_eyes.py.

Для полной повторной генерации в Blender 5.3 из корня репозитория запустите в указанном порядке команды ниже. Сохраните ручные правки отдельно, скрипты заменяют результаты. Рабочие файлы создаются в `../work/jesse`. Для повторного запекания лица сохраните [студийный портрет второго сезона](https://static.wikia.nocookie.net/breakingbad/images/0/05/Season_2_-_Jesse.jpg/revision/latest?cb=20090617154632) из [галереи Джесси](https://breakingbad.fandom.com/wiki/Jesse_Pinkman) в `../work/jesse/studio.webp` (405 × 540). Он нужен только для jesse_face.py. Для игры и просмотра готовой сцены все карты идут с проектом. Скрипт сборки сам вызывает `jesse_groom.py` и читает из Walter.blend только арматуру WalterRig. Не запускайте генератор поверх вручную отредактированного FBX.

```powershell
$blender = 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe'
foreach ($file in 'jesse_face','jesse_ears','jesse_jeans','jesse_hands','jesse') {
    & $blender --background --factory-startup --python-exit-code 1 --python ".\SourceArt\Recipes\$file.py" -- --mask --fibres
    if ($LASTEXITCODE -ne 0) { throw $file }
}
```

После импорта в Unity выполните **ABQ → Rebuild Jesse**, затем **ABQ → Build for Windows**. В журнале проверьте `ABQ handset grip: 3630` для JP_Hands и строку `ABQ Jesse`. Префаб содержит 13 сеток. В журнале `ABQ face layers` должны быть `JP • Expression` и `JP • Face`. Скрипт `Editor/JesseFaceImport.cs` пересчитывает изменения нормалей и касательных кожи относительно исходной формы. Сетку `JP • Expression` экспортируйте без упрощения, иначе отдельные волоски около губ могут стать широкими тёмными гранями. Для причёски у JPGroom.png должен сохраняться альфа-канал при генерации mip-уровней. Для кисти Джесси используется отдельный JesseGrip.bytes. При смене топологии заново проверьте хват и число вершин. Готовый префаб лежит в `Resources/NM/Jesse`. Не запускайте пересоздание комнаты ради смены одежды.

## Первое сообщение агенту

> Открой AGENTS.md, Progress.md и Testing.md. Проверь текущую ветку и состояние Git до запуска Unity. Работай только в astra/dev. Начни с воспроизведения теста гостиной и проверь проход справа от дивана через порог в столовую. Сохрани текущие игровые механики. Делай небольшие коммиты и отправляй их в свою ветку. В каждом коммите обновляй Astra-Handoff.md в своей ветке. Передай владельцу ссылку на отчёт, SHA и список оставшихся проверок. Не меняй main и не выполняй слияние.

## Начало работы в PowerShell

Для отдельной рабочей копии выполните команды из папки, где хотите хранить репозиторий.

```powershell
git clone --branch astra/dev https://github.com/maakeeuu/Breaking-Theft.git Breaking-Theft-Astra
Set-Location Breaking-Theft-Astra
git branch --show-current
git status --short --branch
```

В существующей чистой копии выполните `git fetch origin`, затем `git switch astra/dev`. Если локальной ветки ещё нет, используйте `git switch --track origin/astra/dev`. Перед открытием Unity убедитесь, что текущая ветка — `astra/dev`. При наличии чужих незакоммиченных изменений используйте отдельную копию.

Для отправки коммитов в исходный репозиторий нужен доступ на запись. Если его нет, создайте форк под своим аккаунтом, добавьте его локально как `fork` и отправляйте изменения командой `git push -u fork HEAD:astra/dev`. Учётные данные владельца не нужны.

## Запуск

1. В Unity Hub добавьте папку **Albuquerque**. Откройте её в Unity **6000.7.1f1** с поддержкой сборки Windows x64. Дождитесь импорта и проверьте Console.
2. Откройте [WhiteResidence.unity](Albuquerque/Assets/WhiteResidence.unity) и нажмите Play. Для обычной игры Blender и доступ к Tripo не требуются.
3. Для сборки сохраните сцену и выберите **ABQ → Build for Windows**. В корне рабочей копии появится `Windows/Breaking Theft.exe`. В GitHub хранится проект. Локальная сборка исключена из Git вместе с кэшем.
4. Выполните [проверки](Testing.md). Сравните результат с [кадром игры](Gameplay.png) и [меню](Menu.png).

## Где что менять

| Файл | Назначение |
|---|---|
| [Walk.cs](Albuquerque/Assets/Game/Walk.cs) | Ввод, скорость 1,39 м/с, камера, применение качества и DXR. Мир на слое 0, герой на слое 8. |
| [WalterMotion.cs](Albuquerque/Assets/Actor/WalterMotion.cs) | Поза, шаг 0,68 м, событие OnStep. Сохраняйте доступность костей WW_ и отключённую оптимизацию иерархии FBX. |
| [Residence.cs](Albuquerque/Assets/Editor/Residence.cs) | Сборка сцены, расположение и размеры коллайдеров, точка старта, материалы, источники света и профиль HDRP. |
| [Production.cs](Albuquerque/Assets/Editor/Production.cs) | Настройка HDRP и сборка Windows. Для сохранённой сцены используйте Production.Build. |
| [HouseImporter.cs](Albuquerque/Assets/Editor/HouseImporter.cs) | Импорт WhiteHouse.abq и подготовка текстур и модели. |
| [PauseMenu.cs](Albuquerque/Assets/Interface/PauseMenu.cs) | Навигация, стартовое качество, настройки экрана и PlayerPrefs. |
| [MenuAudio.cs](Albuquerque/Assets/Interface/MenuAudio.cs) | Звуки меню паузы. План, вкладки, HUD и ввод находятся в PauseMenu.cs. |
| [Handset.cs](Albuquerque/Assets/Interface/Handset.cs) | Vela у Уолтера и Somsoung Star у Джесси. Владелец объекта — PauseMenu. PhoneDisplay собирает одну текстуру для LCD в руке и в HUD. Поза и хват в WalterMotion. Обычная камера Walk не зависит от состояния телефона. Проверка полного цикла подъёма и опускания — в Probe.CheckPhoneCamera. |
| [HousePlan.cs](Albuquerque/Assets/Interface/HousePlan.cs) | Карта и мини-карта. Границы помещений берутся из Collision при загрузке сцены. Интерьер и источники собраны в [Interiors.md](Interiors.md). |
| [RoomSound.cs](Albuquerque/Assets/Audio/RoomSound.cs) | Пространственный звук, шаги и загрузка клипов. |
| [Probe.cs](Albuquerque/Assets/Game/Probe.cs) | Автоматический прогон собранной игры по ключу -abqTest. |

## Что можно перезаписать случайно

**ABQ → Recreate test room** и `Residence.Ship()` заново создают сцену. Сначала сохраните ручные правки отдельным коммитом. Если изменение должно переживать повторную генерацию, перенесите его и в `Residence.cs`. Обычная сборка через меню **Build for Windows** использует сохранённую сцену.

В Git есть [Walter.blend](SourceArt/Walter.blend), готовая геометрия комнаты в `Albuquerque/Assets/Art/WhiteHouse.abq` и [скрипты Blender](SourceArt/Recipes). Отдельные файлы мебели и комнаты восстанавливаются по [инструкции](README.md#исходники). Генератор комнаты заменяет геометрию и House.json. Качалка сделана в Blender по превью Tripo, экспорт GLB был недоступен. Повторно заказывать модель не нужно.

## Двор и подпол

Версия [astra/dev до 8eecdb8](https://github.com/maakeeuu/Breaking-Theft/tree/8eecdb8565a905cbbe650123dffb09150786acce) вошла в main. В следующей передаче ориентируйтесь на историю слияний, чтобы не переносить эти изменения повторно. Продолжайте работу и отчёт в своей ветке. Сцену, WhiteHouse.abq и House.json из этой передачи сохранили вместе. [Описание участка](Interiors.md) и [отчёт друга](Astra-Handoff.md) содержат детали реконструкции.

Walk объединяет движение во дворе, положение камеры при прицеливании и автоматическое освобождение рук. При замене движений сохраните проверку RightHandBusy в WalterMotion и Passage. Сценарий `-abqTest -abqMovement` проверяет взаимодействие новых движений с экипировкой, включая спуск через люк и открытие дверей.

## Здоровье и травмы

[Walk.cs](Albuquerque/Assets/Game/Walk.cs) создаёт [VitalSigns](Albuquerque/Assets/Game/VitalSigns.cs) для обоих героев. Храните здоровье, время отдыха и лечения, запасы и следы на одежде отдельно для каждого героя. Пока всё действует в пределах текущей сессии. Ввод лечения идёт через секторы 3 и 5 в ITEMS. В [HealthView.cs](Albuquerque/Assets/Interface/HealthView.cs) находятся шкалы и экран гибели. Звук и следы удара реализованы в HealthAudio и InjuryMarks.

Вход в воду обрабатывается до проверки скорости приземления. Для новых высот учитывайте порог 7 м/с и предел скорости падения 13 м/с. При возрождении Walk.Revive возвращает контроллер в стартовую позу и сбрасывает состояние бассейна. При добавлении точек возрождения меняйте эту позу. Штраф проводится один раз через Finances.SpendCash. Команда для [проверки здоровья](Testing.md#здоровье-и-травмы) обходит остальные сценарии.

## Кошелёк и деньги

[Finances.cs](Albuquerque/Assets/Game/Finances.cs) хранит наличные, банковский остаток, долг и последние 64 операции отдельно для каждого героя. Стартовые суммы и [расписание](README.md#деньги) заданы в целых долларах. Advance обрабатывает часы между предыдущей и новой датой GameClock. Если позже школьная мини-игра начнёт платить за смену, согласуйте её с автоматической выплатой по пятницам, чтобы избежать двойной зарплаты. Earn зачисляет доход на счёт и гасит долг. AddCash и SpendCash меняют только наличные. Transfer меняет оба баланса до отправки событий Changed.

[WalletView.cs](Albuquerque/Assets/Interface/WalletView.cs) использует фон и блокировку ввода колеса. При выборе правого сектора ITEMS InventoryWheel оставляет фокус до подтверждения или отмены. За жесты и размещение отвечает [CashCarry.cs](Albuquerque/Assets/Game/CashCarry.cs). Деньги в руке входят в баланс до момента отпускания. С началом падения или при размещении на поверхности сумма переходит из кошелька в отдельный объект. Подбор зачисляет её текущему герою. Ключи и пачки делят проверку опоры, досягаемости и правую руку. Реквизит рисует [CashArt.cs](Albuquerque/Assets/Game/CashArt.cs) с общим материалом и двумя сетками на 12 и 20 треугольников.

При добавлении сохранений запишите оба счёта вместе с долгами, историей, последним обработанным игровым часом и оставленными пачками. Не прибавляйте к сохранённому балансу сумму в руке. Для проверки используйте [сценарий кошелька](Testing.md#кошелёк-и-наличные).

## Ключи от дома

В [HouseKeys.cs](Albuquerque/Assets/Game/HouseKeys.cs) хранится одна связка. Владелец определяется при подборе. Вкладка ITEMS получает ключи только у текущего владельца при открытии колеса. При смене героя ключи уходят в карман прежнего владельца. Состояние хранится до выхода из игры. Связка не отпирает двери. Подсказки появляются только для самой связки и подходящих мест для неё.

Координаты Home соответствуют краю дорожки на журнальном столике из furniture.py. Если стол передвинут, обновите точку и ориентацию. Walk передаёт цель в WalterMotion и после расчёта позы берёт положение пальцев. В полёте связка использует гравитацию и проверяет отрезки движения через SphereCast на том же слое 30, что и попадания. При попадании в воду или вылете за границу участка ключи возвращаются на стол. В KeyAudio.cs синтезируется звук подбора и столкновений.

[HouseKeys.blend](SourceArt/HouseKeys.blend) и HouseKeys.abq создаёт [house_keys.py](SourceArt/Recipes/house_keys.py) в Blender 5.3. Скрипт перезапишет оба файла. После изменения модели или материалов выполните **ABQ → Rebuild house keys**, затем соберите игру. Готовый префаб хранится в Resources/NM. Модель не требует правок WhiteResidence.unity.

## Инвентарь и стрельба в ветке владельца

[InventoryWheel.cs](Albuquerque/Assets/Interface/InventoryWheel.cs) хранит отдельные наборы Уолтера и Джесси. На каждой вкладке восемь секторов по часовой стрелке, начиная сверху. Оружие добавляйте в Weapons, остальные вещи в Items. Описание и отрисовка находятся в [InventoryView.cs](Albuquerque/Assets/Interface/InventoryView.cs). Управление описано в [README](README.md#запуск). Пока открыт телефон, колесо недоступно.

[Revolver.cs](Albuquerque/Assets/Game/Revolver.cs) хранит боезапас Уолтера до выхода из игры. Walk определяет попадание после обновления позы и камеры. При смене героя и подъёме телефона револьвер скрывается. WalterMotion управляет хватом LCRGrip, подъёмом руки и отдачей. За следы попаданий и вспышку отвечает ShotEffects, за звуки отвечает RevolverAudio. Движение внутренних деталей, урон персонажам и разрушение мебели пока не реализованы.

**При изменении дома** учтите, что попадания используют отдельный префаб `Resources/NM/ShotTargets` на слое 30. После изменения геометрии пересоберите его из WhiteHouse.abq через **ABQ → Rebuild impact surfaces only** (`Residence.PrepareShotTargets`). Эта команда обновляет только поверхности для попаданий. При старте Revolver привязывает их к шести подвижным объектам сцены по именам дочерних сеток. При переименовании дверей, люка или трамплина обновите привязку в Revolver.cs и проверку в MovementProbe.cs. Сохраните исходную модель [LCR.blend](SourceArt/LCR.blend) без изменений. Для новых мелких предметов, которые видны только издалека, подбирайте минимальную детализацию, при которой сохраняется силуэт с игровой камеры.

Для точечной проверки в видимом окне используйте `-abqTest -abqInventory` в 1920×1080. Друг и его агент фиксируют изменения и результаты проверок в `Astra-Handoff.md` с каждым коммитом своей ветки `astra/dev`.

## Сон и будильники

[SleepView.cs](Albuquerque/Assets/Interface/SleepView.cs) обрабатывает выбор часов, переходы и итог сна. Точки взаимодействия привязаны к доступным краям Master bed и South sofa. Если переносите мебель, обновите BesideBed, RestNearby, опорные точки таза в WalterMotion.Recline и расположение камеры сна в Walk.LateUpdate. Коллайдер героя остаётся на месте, чтобы избежать попадания внутрь мебели при подъёме.

Разовый [PhoneAlarm](Albuquerque/Assets/Interface/PhoneAlarm.cs) привязан к телефону. На Vela это страница 7, на Star страница 11. При сохранении прогресса в будущем храните абсолютный срок сигнала каждого героя вместе с общими часами.

Во время перехода обычный ход часов и обработка входящих остановлены. На втором затемнении GameClock.SkipTo переводит время по общей кривой суток. Затем один раз вызываются Ledger.Advance, Mobile.SleepThrough, VitalSigns.Recover и Handset.CheckAlarm. Время на экране до этого момента служит только для анимации. При добавлении новых событий учитывайте всё время до минуты подъёма включительно. [Точечная проверка сна](Testing.md#сон-и-будильники) запускается отдельно.

## Общие часы

[GameClock.cs](Albuquerque/Assets/Game/GameClock.cs) отсчитывает активные секунды от старта сессии. Один экземпляр хранится в PauseMenu. Оба телефона читают Clock.Now. Пауза, выбор героя и колесо инвентаря останавливают отсчёт. Новый запуск возвращает 9 июня 2009 года, 17:04. Дата меняется в полночь. День с 06:00 до 22:00 занимает 96 реальных минут, ночь до 06:00 занимает 24 минуты. За минуту до границы и минуту после неё скорость плавно меняется, сохраняя длительность обоих периодов. Сохранение времени между запусками и рабочие смены пока не реализованы.

[PhoneDisplay.cs](Albuquerque/Assets/Interface/PhoneDisplay.cs) копирует фон при смене страницы. Цифры обновляются при смене минуты, календарь при смене даты. HUD и обе карты HDRP на дисплее получают одну текстуру устройства. Для Windows у Lcd.png, StarLcd.png и ClockFaces.png оставьте RGBA32 без mip-уровней. Для StarLcd нужен лимит 4096. Не забудьте файлы .meta. Для пересборки цифр используйте `python -B .\SourceArt\Recipes\clock_faces.py` из корня репозитория с Pillow, NumPy и шрифтами Windows. Проверка только часов описана в [Testing.md](Testing.md).

## Смена дня и ночи

[GameClock.cs](Albuquerque/Assets/Game/GameClock.cs) рассчитывает дробные минуты для освещения и целые для телефона. Во время сна PauseMenu.SkyMinutes использует долю перехода до подъёма. Игровые события по-прежнему обрабатываются один раз. В [DayNight.cs](Albuquerque/Assets/Game/DayNight.cs) настроены траектории, цвет, мощность света, адаптация камеры при входе в дом и плавное включение уличных фонарей. Начало и конец дня фиксированы круглый год. Один направленный источник отбрасывает тени и от солнца, и от луны. Направление меняется на горизонте при нулевой яркости.

[SandiaSky.cs](Albuquerque/Assets/Game/SandiaSky.cs) и [шейдер](Albuquerque/Assets/Interface/Resources/NM/SandiaSky.shader) рисуют небо HDRP и формируют окружение для отражений. Небо отрисовывается при каждом обновлении кадра. Окружение обновляется отдельно, раз в две секунды и дополнительно при скачках времени. В Windows перечень типов задаёт глобальный DefaultSettingsVolumeProfile. Сохраняйте его компонент SandiaSky вместе с исходником и .meta. Production.Build восстанавливает регистрацию после пересоздания профиля.

При изменениях дома сверяйте имена окон, излучающих материалов и источников дневного света в DayNight, а также координаты ламп у крыльца, террасы и дорожки. Ночной рассеянный свет настраивается в проходе Cube шейдера и через nightFill в DayNight. Эти параметры позволяют осветить тени, сохранив тёмное небо. Материалы сцены на диске не меняются. [Проверка смены суток](Testing.md#смена-дня-и-ночи) запускается отдельно.

## Контакты, SMS и вызовы

В [PhoneBook.cs](Albuquerque/Assets/Game/PhoneBook.cs) хранятся имена, вымышленные номера, реплики и три варианта ответа каждому контакту. Первая запись каждой книжки ведёт ко второму герою. [Mobile.cs](Albuquerque/Assets/Interface/Mobile.cs) хранит два набора переписок и журналов до выхода из игры. При изменении порядка контактов обновите индексы событий в Events, начальную переписку и [сценарий связи](Testing.md#связь-на-обоих-телефонах). Время поступает из GameClock. В 08:05, 17:07 и 20:20 приходят сообщения, в 17:14 и 01:15 звонит телефон активного героя. При пропуске времени старые вызовы отмечаются пропущенными. Звонок длится до 16 секунд, соединение до 20 секунд, затем следует отбой. Звук и вибрацию имитирует PhoneAudio. Голосовых записей и доступа к реальным телефонным службам нет.

Handset открывает верхний ряд приложений и будильник. PhoneCanvas рисует строки и общий силуэт в размерах LCD, PhoneDisplay переносит экран на материал в руке и в HUD. После замены Sans.ttf или добавления символов запустите `python SourceArt/Recipes/phone_type.py` из корня репозитория с установленным Pillow. Скрипт перезапишет только PhoneType.bytes. В Git передавайте эти данные вместе с .meta и исходным скриптом. При обновлении диалогов на русском регенерация не нужна.

## Телефон Джесси

Готовая модель находится в [Star.blend](SourceArt/Star.blend), префаб в `Resources/NM/StarHandset`. Скрипт Handset выбирает устройство при открытии по Cast.IsJesse. Пока оно поднято, выбор героя заблокирован. Для фона страницы используется участок StarLcd.png. В атласе 4 × 4 плитки по 480 × 800. Номер 0 соответствует заставке Hello Kitty, 1–12 меню из star_menu.py, 13 и 14 часам и погоде. Картинка экрана занимает 468 × 780 от (91, 238) на проекции корпуса 650 × 1250.

Сохраните ручные изменения перед повторной генерацией. Нужны Blender 5.3 и Python с Pillow, NumPy и шрифтами Windows Arial и Tahoma. Для обновления только хвата достаточно третьей и четвёртой команд после задания пути Blender.

```powershell
$blender = 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe'
python -B .\SourceArt\Recipes\star_art.py
& $blender --background --factory-startup --python-exit-code 1 --python .\SourceArt\Recipes\star.py
& $blender --background --factory-startup --python-exit-code 1 --python .\SourceArt\Recipes\jesse_hands.py -- --grip-only
& $blender --background --factory-startup --python-exit-code 1 --python .\SourceArt\Recipes\test_star.py
```

Команда **ABQ → Rebuild Somsoung Star** пересобирает материалы и префаб телефона из Star.abq. Обновление JesseGrip.bytes вызывает повторный импорт кисти из Jesse.fbx. Ожидается 3 630 точек. При правке телефона проверяйте только его через `-abqTest -abqPhone` в 1920×1080. Подробности в [Testing.md](Testing.md). Для студийного кадра обеих сторон запустите в Blender скрипт star_studio.py после star.py.

## Телефон Уолтера

Готовый префаб загружается из `Resources/NM/Handset`. Для запуска генерация не нужна. Форма кисти W175Grip добавляется при импорте Walter.fbx через [HandsetGrip.cs](Albuquerque/Assets/Editor/HandsetGrip.cs). В журнале ожидается 2062 совпавшие вершины. Для пересборки отдельных частей из корня репозитория в PowerShell используйте следующие команды. Они заменят соответствующие ресурсы.

```powershell
$blender = 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe'
& $blender --background --factory-startup --python-exit-code 1 --python .\SourceArt\Recipes\vela.py
python .\SourceArt\Recipes\lcd.py
& $blender --background --factory-startup .\SourceArt\Walter.blend --python-exit-code 1 --python .\SourceArt\Recipes\handset_grip.py
```

Первый скрипт создаёт Vela.blend, Vela.abq и Vela.png. Ему нужен Arial Bold из Windows. Второй требует Pillow. Третий обновляет HandsetGrip.bytes и не сохраняет Walter.blend. После изменения геометрии дождитесь импорта и выполните **ABQ → Rebuild Vela handset**. Если изменили кисть, проверьте сопоставление при повторном импорте Walter.fbx. Размеры корпуса в игре около 45 × 108 × 14 мм. Экран в проекции 480 × 1200 занимает квадрат 300 × 300 от (90, 225). Раскладка приложений соответствует порядку APPS в lcd.py.

## Как передать изменения владельцу

Сверьте `git diff` и `git status`, добавьте только нужные файлы и парные Unity .meta. Запишите каждое изменение и результаты проверок в [Astra-Handoff.md](Astra-Handoff.md) своей ветки. Включите этот отчёт в тот же коммит. Перед отправкой выполните из корня репозитория следующие команды.

```powershell
if ((git branch --show-current) -ne 'astra/dev') { throw 'Проверьте рабочую ветку' }
git add -- Astra-Handoff.md
git diff --cached --check
git diff --cached --stat
git commit -m "Verify the dining threshold beyond the sofa"
git push -u origin HEAD:astra/dev
```

Замените пример сообщения коммита описанием фактических изменений. При работе через форк замените `origin` в последней команде на `fork`. Передайте владельцу ссылку на коммит или pull request из своей ветки в `main`. Оставьте слияние владельцу.

## 2026-12-24 | Saul Goodman office | start here

Development branch: `dot-dev-optimization-vex`, post-merge baseline `e1b4539`. The owner's one-off approval for `781941f` in main applied **only** before office development. For office work, publish to VEX only. Keep the existing city, road layout, player, cars and rendering settings. The old Saul placeholder sits on the frontage road centerline (420, 0, 320). Proposed site (420, 0, 344) retains its approach and faces south; verify the exact final values at runtime. A1A, Jesse's house and Los Pollos are separate landmarks.

See [QA matrix and visual reference anchors](SourceArt/SaulOffice/QA.md) before signing off. The source of truth for runtime evidence will be the new player and its office-only log and screenshots, not the pre-office build. No live pass is claimed at this checkpoint.

### Office source handoff: assets and reproducible checks

- Editable scenes: `SourceArt/SaulOffice/{SaulArchitecture,SaulBranding,OfficeProps}.blend`. Blender outputs: `Albuquerque/Assets/Art/SaulOffice/{Architecture,SaulBranding,Environment,Interior}.fbx`. Sign plates, deterministic surface generator, source proof and licensing notes: `SourceArt/SaulOffice/Branding/`. Game texture import table: `Albuquerque/Assets/Art/SaulOffice/SaulMaterialCatalog.json`; texture files in `Textures/` next to it.
- Original architectural comparison: [References.md](SourceArt/SaulOffice/References.md). Active operating-office period from *Breaking Bad*, following the second-season introduction. Reported room and parking dimensions are game reconstructions; no licensed location survey is claimed. No reference still, bundled font binary or prebuilt office model is used as game art.
- Visual workstreams: the shell artist corrected the left-hand red kick panels and bevel errors found during review; the props artist completed both reception and executive office as well as an inflatable Liberty and the parking environment; the branding/material artist supplied original raster plates and the shared PBR catalog. See [QA.md](SourceArt/SaulOffice/QA.md) for counts, visual observations and known limitations.
- Unity integration is scoped to the existing landmark hook in `Assets/Game/CityBuildings.cs`, an editor importer/baker, prefab and office-specific player probe. A subsequent dated entry will record the actual build, results and evidence. Do not equate the Blender pass below with an in-player sign-off.

### 2026-12-24 | VEX office: final compiled source and visual sign-off

**Source:** `74a7762b4b4ca588810eac88d940984eff2040a6` authored the Blender models, art and catalog; `e5f63b29823bdede54eaef7a967fd2c3478f0534` integrates the playable location. Both follow `e1b4539` on `dot-dev-optimization-vex`. The latter integration commit is the exact compiled source, not a pre-fix build. The separate pre-office main merge did not contain the new office.

**Find it:** from the White residence, take the existing road east to the northbound spine (x≈330), then east on the office frontage (z≈320) for roughly 90 m. The single replacement is north of that road at **(420, 0, 344)**, facing local/world **-Z**, 24 m north of the old placeholder center. The parking apron reaches the north shoulder. The front opening and inner door are usable by the normal walker.

**Files:** Unity project `Albuquerque/`; runtime prefab `Albuquerque/Assets/Resources/Landmarks/SaulOffice.prefab`; location hook `Albuquerque/Assets/Game/CityBuildings.cs`; office-only QA hook `Game/Probe.cs` and `Game/SaulOfficeProbe.cs` under Assets; editor `Assets/Editor/SaulOffice{Bake,Importer}.cs`. Baked HDRP materials/meshes in `Albuquerque/Assets/Art/SaulOffice/Baked/{Materials,Meshes}/`; four original FBX and 37 textures under the same SaulOffice art folder. Editable .blend and authoring scripts are listed above and in [QA](SourceArt/SaulOffice/QA.md). [Complete compiled/source change inventory](SourceArt/SaulOffice/QA/CompiledFiles.txt).

**Acceptance:** build03 succeeded with zero errors; final RX 580/D3D11 test returned `Passed = True`. Ten distinct native 1920x1080 game-camera captures were independently viewed, including street, sign, roof, physical threshold, separate rooms and nighttime. The visible striped rooftop base and readable parchment behind the desk are verified fixes. [Four-view sheet](SourceArt/SaulOffice/QA/Evidence/SaulOffice_Review.jpg) and three unmodified captures are in `SourceArt/SaulOffice/QA/Evidence/`; full set on the owner PC: `C:\Users\Walter\Breaking-Theft-Vex\SaulOfficeQA\Player03`. Rerun only the office probe (`-abqTest -abqSaulOffice -saulOutput <folder>`) if this landmark changes.

**Limits:** footage of a driving player is not part of this test; the car-sized path and tire support were measured, and the player walked the interior. No FPS or runtime GPU memory benchmark was performed. The hero suite is accessible; adjoining retail units and rear doors are not additional playable interiors. No new quest, NPC or global graphics/upscaling change. Filename/hash details of the published Windows folder are handled by the build owner.

## Target branch QA handoff

The target branch keeps its existing A1A QA gate and evidence requirements from `dev-optimization-alpha-test`. The VEX landmark updates above are merged for review; Unity import/build remains subject to the target branch QA gates.


## 2026-12-25 | VEX character animation & physics overhaul

Final Candidate6 built locally and targeted real-player verification passed (StairLab06 18/18 including 64/64 stair levels, Body06 13/13). Previous world assets and F6 retained, no branch transfers. See [architecture](SourceArt/CharacterAnimation/Architecture.md), [progress](SourceArt/CharacterAnimation/Progress.md), [handoff](SourceArt/CharacterAnimation/Handoff.md), [Russian final report](SourceArt/CharacterAnimation/FinalReport.ru.md) and [QA](Tools/CharacterAnimationQA.md). Exact build commit is in the delivered Windows package VEX-build.json.

## 2026-12-25 | VEX Phase III R12 handoff
Dedicated Windows checkout, branch dot-dev-optimization-vex, runtime/source commit 5ff8646dac9c6addda6d1d7c832dec3cecc9c714. No merges or network transfers in this release. Owner amendment: parkour disabled only at gameplay entry, source retained; no parkour development/tests. Ordinary jump, 41-tread routes, existing interaction and vehicle mechanics retained. New curated native motion bank is Albuquerque/Assets/Resources/VEXMotionPhaseIII.bytes, Blender source SourceArt/CharacterAnimationPhaseIII/Motion/CharacterMotions-PhaseIII.blend. Detailed engineering and visual limitations in SourceArt/CharacterAnimationPhaseIII/*.md. Use F7 for opt-in runtime diagnostics (F12 toggles history); normal player does not continuously run explicit QA.
Verified R12 directory C:/Users/Walter/Breaking-Theft-Vex/Builds/20261225-214528Z-5ff8646/Breaking Theft.exe, 192 shipping files 982952777 bytes, managed SHA-256 0ff79b5b959a32315af49fab87656350162521f1953d345d2e4c1dad86aead01. All copied files match immutable native package. VEX-build.json lists SHA and file lengths. Full QA records and films in C:/Users/Walter/Breaking-Theft-Vex/QA/AnimationPhaseIII. Preserve historical rejected candidate evidence, loaded/stress caveats and remaining visual limitations. Do not equate programmatic checks with AAA-quality parity. User's subsequent request is to compare other branches for a later VEX-only integration; not part of this release, no transfer performed.

## 2026-12-26 | Universal pedestrian hinge
Future hinged pedestrian doors must use the existing ABQ.SaulOfficeDoor.Configure(id, alongClosed, leafWidth, halfThickness, authoredSwing) on the real hinge root before Player Awake. It attaches PhysicalSwingDoor/DoorSwingMath for two-sided body-contact movement and damped return; preserve solid child colliders and independent panes. Existing residence hinges use the same common solver. Leave sliding, overhead garage, and vehicle mechanisms separate. See Tools/DoorSwingPlan.md.

## 2026-12-24 | owner main: vehicle audio handoff

- Owner `main` contains merge commits `b585279` and `aa44bfc`, bringing in the latest VEX landmarks and the separate A1A material palette. Do not reset those merges when picking up audio work.
- `Albuquerque/Assets/Audio/Resources/Vehicle/` contains Sound AudioGen WAV clips plus matching `.dat` latents for `engine_idle`, `engine_cruise`, `engine_high` and `road_exterior`. `CarAudio.cs` loads them through `Resources` and crossfades the three engine ranges by smoothed RPM. Procedural clips remain as a missing-asset fallback.
- Only changed audio code and asset structure were inspected. No Unity Player run was made. On the next pass, listen to the car at one fixed resolution and adjust only the new audio layers if needed. Keep DLSS and FSR untouched unless the project fails to load.

## 26 декабря 2026 · Звук после слияния в main

Car передаёт флаг jesse в CarAudio. Mesa использует три диапазона Sound и дорожную петлю из Vehicle. El Camino сохраняет два процедурных слоя V8 из astra/dev. При очистке уничтожаются только созданные во время игры клипы. Проверена отдельная компиляция микшера, прослушивание отложено.

## 26 декабря 2026 · Звук и трамплин

Текущий CarAudio загружает общие WAV из Audio/Resources/Vehicle. Синтезатор двигателя заменён на три диапазона для каждого автомобиля. Исходные пары WAV и DAT для всех звуков находятся в [SourceArt/Sound](SourceArt/Sound), включая прежние записи Mesa. Игровые клипы можно восстановить командой `py SourceArt/Sound/bake.py` из корня с NumPy, SciPy и SoundFile. Данные DAT не нужны при запуске. За шаг отвечает Footsteps, за выбор отражений выстрела отвечает WorldInterior.

Профиль и геометрия трамплина заданы в LaunchRamp.cs. Для перемещения меняйте LaunchStart, LaunchEnd и LaunchZ в Street.cs вместе с разметкой и проверкой. Высоты опоры и выбор проезжаемых поверхностей находятся в Street, подвеска и вылет в CarDynamics. Добавляя проезжаемое покрытие в префаб, проверяйте высоту и имя коллайдера в CachePavement. [Маршрут и ограничения проверки](Testing.md#трамплин-и-звук).

## 26 декабря 2026 · Окна, топливо и Sol Mesa

Новые файлы `Assets/Game/WindowVault.cs`, `WindowVaultCheck.cs` и их `.meta` реализуют перелезание только через зарегистрированные разбитые окна. Переход поддерживает вход и возврат, двухручную опору, сгиб ног, движение камеры и отказ при занятой зоне приземления. `Walk.cs` и `Actor/WalterInteractionPose.cs` подключают анимационный путь. Рекомендуемая точечная проверка — `ABQ.WindowVaultCheck.Run`.

`CarFuel.cs`, `FuelTank.cs` и `FuelStations.cs` задают бак 50 л и расход 6–20 л на 30 реальных минут с интерполяцией по скорости. Пауза и time skip расход не считают. Заправка у колонки выполняется пешком на E. Цена и способ оплаты показаны в `Interface/CarView.cs`, в том числе при скрытом HUD через `PauseMenu.cs`. Не забудьте добавить `FuelTank.Litres` и `FuelCredit` в будущий save/load.

Sol Mesa редактируется в `SourceArt/SolMesa/Station.blend` и `station.py`. FBX и текстуры находятся в `Assets/Art/SolMesa/`. `FuelStations.cs` ожидает prefab `Resources/Landmarks/SolMesa`. Создание prefab, HDRP/Lit-материалов, прозрачного стекла, эмиссии вывесок и не заграждающих коллайдеров выполняется editor bake-скриптами `SolMesaBake.cs` и `SolMesaImporter.cs`. Не запускайте Player и не изменяйте GPS, DLSS/FSR или уже закоммиченный reload LCR без отдельного запроса.

## Обновление Sol Mesa, 26 декабря

Сначала из корня запустите py SourceArt/SolMesa/surfaces.py и py SourceArt/SolMesa/market_prints.py, затем station.py через Blender 5.3 в фоновом режиме. Сцену и FBX перезаписывает генератор. market.py вызывается автоматически. Метр Blender равен метру Unity. Ось Y плана соответствует Z в игре. Для запекания и проверки используйте метод редактора SolMesaBake.BakeAndCheck. Сохраните имена SlideL/R, Grip0–7, Loop0–7 и Fan0–5 для подвижных узлов. Файлы Sound в Resources/SolMesa содержат игровые моно-клипы.

### Взаимодействие с колонкой и ветер

`FuelInteraction` в Walk принимает E до посадки. С пистолетом остаются ходьба и обзор. `PumpRig` перемещает настоящую рукоятку FBX, заменяет статическую петлю динамическим шлангом и создаёт лючок на время заправки. `PumpMeter` перекрывает цифры на текстуре SM_Pump. Если поменяется развёртка панели, обновите привязку. Точки горловины обеих машин в CarFuel. При отмене, смерти или отдалении от колонки освобождайте руку и возвращайте рукоятку. Цену и округление платежей определяет FuelTank.

`DynamicEnvironment` использует общие часы и буфер DesertDust для пыли и газет. До трёх перекати-поле используют общую сетку без физических препятствий. `CanopyWindBuild` идёт после StreetFoliageBuild и освобождает подвижные секции крон от статического объединения. Фиксированные стволы и коллайдеры сохраняются. Вращение вентиляторов, управление створками и светом находятся в FuelStations.Market.

### Ходовая часть и тормозные полосы

`CarTraction` хранит вектор скорости и сигналы для звука и следов отдельно для каждой машины. На земле используйте `LocalVelocity`, при переносе машины сбрасывайте состояние шин. В `TireTracks` восемь повторно используемых сеток на машину. Песок и смешанный участок дома Джесси исключены из-за газона. Шейдер лежит в Game/Resources/ABQ. Для внешней камеры `Car.ClearBoom` проверяет физические препятствия и слой детальных коллайдеров.

### Звуковое окружение

`Audio/CityAmbience.cs` создаёт два источника на сцену. В `Resources/CityAudio` лежат только игровые WAV, продолжения Sound в проект не входят. События привязаны к текущей позиции в момент старта и не следуют за героем. Время суток берётся по высоте солнца. При перелёте и телепорте старое событие сбрасывается. Громкость и пауза общие с остальным звуком.

### Графика и производительность

- `RenderBudget` в обычном режиме читает выбранный профиль. Два независимых флага упрощений работают только при включённом `PauseMenu.HighFps`. Не меняйте сохранённый профиль при временном упрощении. Переключение этих флагов не требует повторного применения масштабирования.
- `Street.UpdateDistricts` вызывается после выставления камеры. `DistrictVisibility` отсеивает дальние адреса с запасом на угол обзора, тени и отражения. При перелёте видимость восстанавливается. У разрушенного стекла сохраняется собственное состояние через `Renderer.enabled`. Для магазина Sol Mesa учитываются глухие стены и открытая для обзора витрина.
- Участки остаются загруженными. Их коллайдеры нужны для проверки места появления, дверей и движения автомобиля после выхода. Для будущей фоновой подгрузки районов потребуется отделить графику от постоянных данных игровой геометрии, сохранить состояния стёкол, дверей, ламп и взаимодействий.
- `RoadNetwork` оставляет один слой асфальта и прежние прямоугольные коллайдеры. После загрузки на видеокарту статические сетки дорог и пустыни нельзя читать через Mesh.vertices. Для запросов высоты используйте Street и RoadNetwork.
- Выхлоп обновляет сетку перед отсечением HDRP. При изменении эффекта сохраняйте отписку от beginCameraRendering. `MenuTexture` асинхронно готовит портреты и атлас колеса. Заимствованный фон меню возвращается в пул при закрытии.

## 2026-12-27 | Los Pollos integration gate (VEX)

Authoring: `SourceArt/LosPollosHermanos/`, runtime art `Albuquerque/Assets/Art/LosPollos/`. `PollosBake.Bake` imports the three FBX files into a resource prefab with HDRP material mapping, original independent glazing, shared physical swing hinges, seats, local audio and fixtures. `CityBuildings.LosPollos` uses `PollosSite.Install`; retain world anchor and F6, no extra shallow collider across parking (continuous world support). Test-only `-abqTest -abqPollos -pollosPass <pass> -pollosOutput <fresh dir>` runs in separately identified QA build; use actual player captures and `SourceArt/LosPollosHermanos/QA/Acceptance.md`. All critical checks passed in QA02; ordinary Windows build and actual release smoke subsequently passed. No branch merges. Preexisting standalone map/road harnesses omit the current FuelStations/FuelTank dependencies and cannot compile at baseline; current native road regression remains the relevant physical test.
## 2026-12-27 | Sol Mesa single vending cabinet

VendingCycle owns the transaction state; DrinkVending owns interaction and grip; VendingMachine owns original cabinet retrofit and bounded discarded cans. FuelStations installs one machine, at the first right cabinet only. Wallet uses existing CashCarry, not bank; E and G integrate with existing Walk hand ownership. Opt-in QA: -abqTest -abqVending -abqOutput <fresh directory>. QA02 ran 48/48 actual checks; do not activate other cabinets without explicit scope change. Existing legal latch effect only; additional sound design deferred to Astra.


## 2026-12-27 | Automatic multi-cabinet vending

Supersedes single-cabinet scope: activate existing cabinets only. CityBuildings and FuelStations register the existing nine at their fitted fronts; Street exposes that read-only list. Each VendingMachine owns its own VendingCycle; DrinkVending selects the nearest reachable cabinet, locks input throughout a single transaction, then releases automatically. Paid interrupted products remain on their respective trays. No manual carry or drink key. Uses existing hand rig with local can/pull-tab grips only. QA03 actual 137/137, both protagonists at Sol Mesa and A1A, all eight station cabinets and A1A tested. Evidence in QA/VendingAuto03-player.log and twelve native frames under QA/VendingAuto03-player.

### 2026-12-26 | Service Bay

`CarService.cs` хранит сессионные уровни двигателя, тормозов и подвески. `WorkshopMenu.cs` рисует F1-меню через существующий IMGUI-путь `PauseMenu`. Ремонт возвращает двигатель, кузов, отдельные детали, шины и стёкла к исходной геометрии, сбрасывает развал и отключает накопленный пар из-под капота. Тюнинг доступен только при полном здоровье и стоит 0 $.

Следующий отдельный шаг после этой точки — разрешить добровольный выход из машины в воздухе. Не смешивать его с будущей системой сохранений уровней.

### 2026-12-26 | Airborne bailout

`Car.Leave()` now branches before the old airborne guard. It samples the current sprung pose, passes the car trajectory into `DriverFall.Start`, keeps `Airborne` and marks the car unattended. This is intentionally a small focused fix and does not change ordinary ground exits or the camera system.

### 27 декабря 2026 · Пробная партия

Вход за Уолтера через `PauseMenu.TryBeginBatch()` по F или K у стола внутри автодома. Обычная пауза останавливает мир и часы. Стол использует unscaledDeltaTime. `MixingSession` отвечает за ввод и точность, `FrozenSheet` за карту ударов. Чистота хранится целым числом десятых долей процента от 400 до 991. Только Cue.Seal вызывает InventoryWheel.RecordSample. Хранилище существует на время сеанса. В игре один вымышленный состав, без названий реальных веществ и физических параметров.

В свободной игре стол доступен в салоне. В миссии «Старый знакомый» засчитывается только новая партия на этапе автодома. Исходники изображений в SourceArt/MixingTable.py, MixingProps.py и Mallet.py. Для лотка у MixingTable.py есть флаг `-- --tray`.

### 27 декабря 2026 · Осколки и пакет

`SourceArt/MixingTable.py -- --shards` в фоновом Blender 5.3 создаёт Shards.jpg с той же камерой, что у FreezingTray.jpg. Отдельный скрипт SamplePouch.py рендерит только плёнку с альфа-каналом. В FrozenGlass.cginc координаты и время ударов задают фронт трещин, а значение Closure управляет появлением пакета, наполнением и застёжкой. Лоток и осколки используют одну проекцию, смена положения камеры требует обновить оба рендера.

### 27 декабря 2026 · 3D-стол после полировки

Сохранены объёмный процедурный рендер, запасная 2D-сборка и прежние звуки.

Важные файлы последнего прохода `Assets/Interface/BenchDraw.cs`, `TableScene.cs`, `TableSet.cs`, `TableLiquid.cs`, `Resources/NM/Bench.shader`. Исправление индексов цилиндрических крышек затрагивает весь процедурный рендер, поэтому при следующей смене профиля нужно проверить только кадры с цилиндрами, а не весь проект.

Для ручной проверки подойдите за Уолтера к столу в салоне и нажмите F. Пройдите Inspect, Zero, Powder, Pour, Stir, Warm, Freeze, Crack, Assay и Wrap. Проверьте палочку, стакан и регулятор крупным планом. Для сравнения сохранена отдельная 2D-сборка `Windows-2D-a277285/Breaking Theft.exe`.
Последняя Windows-сборка собрана после полировки материалов. Используйте `outputs/Windows/Breaking Theft.exe`. Player агентом не запускался. Для визуального сравнения оставлены кадры `mix-material-check-3/Stir.jpg`, `Warm.jpg`, `Pour.jpg` в рабочей папке проверки.
### Сбор осколков и визуальный ревью

Ручной пинцет, zip-пакет и отдельная стадия `Collect` отменены. `MixingSession` переводит стол напрямую из `Crack` в `Assay`. В `TableShards.Draw` осколки автоматически сходятся к центру лотка в течение `Assay`, затем открывается обычный `Wrap`. Ввод пользователя для сбора не нужен.

Нижние подсказки остаются компактными пиктограммами, длинные `TableTip` и `TableKeys` по-прежнему не рисуются в каждом кадре. При следующей правке стола не возвращайте `Tweezers`, `ZipBag`, `PickCrystal` или `Cue.Pickup` без отдельного согласования.

После отката ручного сбора выполнена только точечная проверка исходного маршрута смешивания. Player оставлен для ручной проверки владельцем.
### Ограничение поверхности после визуального ревью

`TableLiquid` жёстко ограничивает смесь внутренним радиусом стакана. `TableShards` оставляет эмалевый отступ у замороженного объёма, а плёнка раскола получила холодный полупрозрачный материал. Кадры повторной проверки находятся в `mix-collect-check-5` в рабочей папке сессии. Проверка выполнена только в 1920×1080 через D3D12. Серые кадры из отдельного прогона с `-nographics` не использовать как доказательство качества.

## Первая миссия в main

[«Старый знакомый»](OldFriend.md) начинается за Уолтера по F у счёта на кухне. При встрече у A1A и при передаче у торгового ряда разговор начинается по приближению. Автодом стоит в пустыне за Sol Mesa. E у двери ведёт в салон, второе E у кресла сажает за руль. После работы F берёт кейс со стола или возвращает его на место.

В `Albuquerque/Assets/Game` за вход и кресло отвечает `Motorhome.cs`, за езду `RvDrive.cs`, за интерьер `RvWorkshop.cs`. Геометрия из Blender создаётся в [Tools/rv_fixtures.py](Tools/rv_fixtures.py) и [Tools/rv_case.py](Tools/rv_case.py). Вместе с кодом переносите `Resources/Rv/Workshop.bytes`, `Resources/Rv/TransitCase.bytes`, остальные ресурсы RV, атлас OldFriendPrint и файлы .meta. Учитывайте привязку кейса к столу в движущемся автодоме, ладоням, багажнику и поддону.

Для этих изменений достаточно [маршрута первой миссии](Testing.md#первая-миссия). Друг и его агент ведут код и журнал `Astra-Handoff.md` в своей ветке `astra/dev`.

## Дальние виды Альбукерке

После правки геометрии или материалов зданий запустите в Unity **ABQ → Landmarks → Bake city horizon**. Сохраните изменения в `Assets/Resources/Horizon` вместе с их .meta. Источники — пять префабов Landmarks и WhiteHouse из основной сцены. Генератор читает только внешние группы. Перед добавлением новой локации сверьте фильтр Exterior и имя объекта в DistrictVisibility.

Порог смены сетки зависит от высоты кадра и угла обзора. Разные пороги на подъезде и отъезде защищают от мигания. Камера переключения героев сохраняет отдельное управление дальностью. Коллизии и состояние дверей, стёкол, заданий и транспорта остаются в исходных объектах. На расстоянии загружаются уровни текстур, сами игровые объекты остаются в памяти. Глобально отключать районы через SetActive нельзя без переноса их игровых зависимостей.

### Горизонт и материалы улицы

Файл `Sandia.abqridge` задаёт профиль стилизованного восточного хребта. Unity один раз при импорте рассчитывает наклоны и расстояния до склонов. Шейдер неба освещает рельеф по времени суток. Это часть фона. У гор нет коллизий или доступной дороги.

Для правок асфальта используйте `Assets/Art/Blacktop.abqroad`. Команда **ABQ → Landmarks → Refresh shared asphalt** связывает обе карты с FtTar. При пересборке дома это делает Residence. Изменения шейдеров эффектов можно перенести в общие материалы командой **Refresh shared street effects** в том же меню. Сохраняйте .meta у материалов и StreetVariants.

Для открытого грунта используется `Arroyo.abqroad`. Городские карты цвета и нормалей генерируются при импорте. Если поменяли сам алгоритм, увеличьте версию ScriptedImporter, затем запустите Bake city horizon для обновления палитры. Кадр Night снимается с игрового окна после обновления непрямого света. Дополнительный рендер в RenderTexture давал слишком яркое освещение на том же кадре.

## 28 декабря · Машины и дальность видимости

`CarDynamics` передаёт управление `CarRollover` при отрыве от трамплина или сильном боковом ударе. Пока машина вращается, положение задаётся относительно центра масс. После остановки на боку или крыше водитель может раскачать машину клавишами A и D. Выход по E и восстановление через F1 ищут свободное место независимо друг от друга. Режим `OnSide` также учитывается при заправке и в первой миссии.

Для бордюров у Mesa, El Camino и трейлера берите радиус соответствующего колеса. При вращении кузова `Street.BodyHeight` учитывает высоту точки относительно настила, чтобы колесо под краем трамплина не подняло машину наверх. Для настройки двигателя используйте `Car.MotorForces` и `Car.SpeedLimit`. Меню показывает скорость в км/ч, контроллер работает в м/с.

`DayNight` подключает проход HDRP `ValleyMist` к игровой камере перед отрисовкой стёкол. Его цвет и нижняя часть неба используют функцию `Valley` в `SandiaSky.shader`. При изменении порядка проходов проверьте индекс в `SandiaSky.cs`. Команды и результаты приведены в [Testing.md](Testing.md).

### Занос на бордюре

В `Suspend` разница высот колёс влияет только на подвеску. Переворот от столкновения возможен, когда `Impact` принял контакт кузова. Он возвращает относительную скорость в точке удара до остановки второй машины. `ImpactRoll` проверяет направление удара и его боковую составляющую. Порог для Mesa составляет 12 м/с, для El Camino 14 м/с. Прыжки с трамплина используют отдельный расчёт `DepartureRoll`. Для проверки заноса запускайте `-abqTest -abqDrift`.

### Раскачка и трение кузова

При скольжении на боку или крыше `ResolveGround` ограничивает импульс трения по нагрузке в точке контакта. `RockFromRest` ждёт нового нажатия после остановки, если водитель держал руль при аварии. `StepBody` добавляет вращение только при контакте с землёй и отдаёт управление подвеске при посадке на колёса. Ручная раскачка не вызывает `Repair` и не запускает двигатель.

## 28 декабря · Меню, сохранения и багажники

В `Interface/GameFlow.cs` живут переходы между запуском, игрой и выбором записи. `TitleMenu.cs` обрабатывает ввод и подтверждения. `TitleFilm.cs` рендерит `NM/TitleSmoke.shader` по времени без паузы и освобождает текстуры при входе в игру. Ролик нужен только для визуальной сверки. Графику букв и таблицы можно пересобрать из корня командой `./Tools/TitleArt.ps1`. При замене шрифта оставьте одинаковый кегль и ширину глифов у Br, Th и букв за плитками.

`Game/SaveBook.cs` хранит в `Application.persistentDataPath/Saves` файлы auto1, auto2 и slot1–slot5 с расширением json. Каждая запись проходит проверку формата и данных перед заменой. Временный файл имеет суффикс `.writing`. При ошибке чтения «Продолжить» пропускает запись. Класс GameState содержит данные без ссылок на объекты сцены. При изменении схемы учитывайте номер формата и совместимость уже записанных файлов. Загрузка из паузы пересоздаёт сцену, стартовое меню использует свежий мир. Изменения настроек по-прежнему хранятся отдельно.

В `Game/VehicleCargo.cs` находятся петли, укладка предметов и обработка команд у заднего борта. У Mesa остекление и нижний борт имеют свои оси в `SourceArt/Recipes/aztek.py`. При пересборке проверьте правильность имён узлов и креплений. Положение единственного сюжетного кейса задаётся этапом из `Interface/OldFriendSave.cs`. См. [миссию](OldFriend.md) и [проверку багажников](Tools/VehicleCargoQA.md).
## Школа после переноса от Дота

Исходный FBX лежит в `Assets/Art/School`. Для него важен `preserveHierarchy: 1`. При сборке `SchoolBake` оставляет корень участка в Y-up и поворачивает вложенный узел модели на −90° по X. `Resources/Landmarks/WalterSchool.prefab` содержит привязки материалов G15, коллизии, двери и ориентиры миссии. Не заменяйте этот prefab прямым экземпляром FBX. Исходная сцена Blender хранится в `SourceArt/WalterSchool`.

`SchoolProps` находит зоны вестибюля и класса, точки `SchoolPrepStand` и `SchoolBoardStand`. Вход определяется по положению игрока. В классе используется F. Этап `TeachLesson` хранится отдельно от `AtDesk`. При смене планировки обновите ориентиры, опорные поверхности и дальнюю модель вместе. Скрипты в `Tools/SchoolRepairGround` принимают путь к GLB.

## Инерция транспорта

Масса, момент инерции, высота центра масс, характеристики пружин, тормозов и двигателя заданы в `Game/VehicleMass.cs`. Массы с нагрузкой и высоты центра тяжести подобраны для игры. Штатные пределы скорости для Mesa, El Camino и автодома составляют 180, 250 и 132 км/ч. Уровни двигателя легковых машин заданы в `CarService`. `SpeedPercent` даёт 10/20/30% к пределу скорости, `AccelerationPercent` даёт 15/30/50% к ускорению. `TunePercent` относится только к шасси. В файле сохранения остаются уровни 0–3.

На земле `CarDynamics` и `RvDrive` сначала вызывают `CarTraction.ApplyForces`, затем `Step` с тем же подшагом. Торможение и разгон расходуют запас сцепления. Перенос нагрузки между осями меняет отклик руля. При расчёте крена используется поперечное ускорение траектории, а не только угловая скорость кузова.

`Walk.RoadImpact` учитывает скорость точки касания, вращение обоих кузовов и смещение осей автодома. Импульс хранится в `ChassisSlide` в мировых координатах. В начале кадра `AdvanceSlide` либо двигает скользящий кузов, либо передаёт скорость и вращение обратно шинам. Для машины без водителя действует стояночное торможение. При переносе машины в новое место сбросьте `Slide` вместе с состоянием шин.

### Руль и полёт

У `CarTraction` руль с критическим затуханием и ограничением угла по скорости. `VehicleMass.Grip` задаёт доступное боковое ускорение. Сначала обновляется угол увода, поэтому переносите локальную скорость шин в мир через новую ориентацию кузова. На невысокой скорости машина поворачивает вокруг задней оси.

В F1 пункт «Управляемость» записывает `SavedCar.handling` каждой машины. Допустимы уровни 0–3. При чтении прежнего формата поле получает ноль. `CarDynamics` передаёт `HandlingFactor` только в наземный `CarTraction.Step`. Усиливаются отклик рулевого механизма, боковая сила и скорость поворота. При парковке сохраняется механический предел. Во время контрруления быстрее восстанавливается сцепление.

После ухода с кромки трамплина `AirControls` в `CarRollover.cs` рассчитывает крутящий момент на локальных осях кузова. Оценка инерции учитывает массу, базу, ширину колеи и высоту центра масс. При вращении по нескольким осям интегратор переносит угловой момент в мировых координатах. Траектория центра масс считается отдельно. Контакт сбрасывает усилие водителя, сохраняя физическую реакцию на удар.

`ResolveGround` передаёт доступный ход каждого колеса в `Mesa.SetAirWheels`. Сильнейший недавний удар шин и распределение нагрузки определяют начальные скорости пружин после возвращения на дорогу. `FlightView` следует за траекторией, выравнивает горизонт и плавно возвращает камеру после посадки. Автодом в `RvDrive` сохраняет ограничение наклона по свесам кузова.

Раскладку клавиш сверяли по [таблице ввода Cfx.re](https://docs.fivem.net/docs/game-references/controls/) и [обсуждению прыжков в GTA V на ПК](https://steamcommunity.com/app/271590/discussions/0/352788917745883390/). Параметры поворота и углового ускорения подобраны для этого проекта.

### Контакт шин и подвеска

`Street.TyreSurface` определяет асфальт и бетон, гравий, песок и газон. Полоса гравия начинается за видимой кромкой асфальта. `GroundRide.Footprint` пересчитывает покрытие при смещении центра любой оси на 15 см. Сцепление меняется плавно. Доли нагрузки учитывают перенос веса при разгоне, торможении и повороте, а также потерю опоры. В `VehicleMass` заданы расчётные доли веса на передней оси и тип привода.

`CarDynamics` и `RvDrive` передают пятна контакта в `CarTraction` перед `ApplyForces`. Избыток тяги задаёт линейную скорость пробуксовки ведущих колёс и влияет на обороты. Под тягой El Camino охотнее уходит в занос, у Mesa при пробуксовке уводит переднюю ось. На разных покрытиях слева и справа продольная сила создаёт поворачивающий момент.

`GroundRide.Sample` получает четыре высоты через существующий `Street.WheelHeight`. Порядок компонент вектора — переднее левое, переднее правое, заднее левое, заднее правое. На спуске с уступа каждая ступица опускается со своей скоростью. Нагрузки пружин определяют вертикальное движение, тангаж и крен кузова. На автодоме наклон плоскости опоры учитывается отдельно для салона и дверей. В воздухе и на трамплине действуют прежние расчёты. Автомастерская, камера, повреждения, эффекты и физика персонажа остаются за рамками этого этапа.

## Последний этап · ДТП и камера

В проекте теперь один путь обработки контакта `CrashContact`. Он передаёт точку, внутреннюю нормаль, относительную скорость, приведённую массу и касательную скорость в модель машины. Царапины отделены от вмятин по порогу и частоте повторения. `CrashDebris` ограничивает общий пул искр и сколов. `MesaWindows` использует `WindshieldFilm.Stress` для трещин без пулевой дыры. `SavedCar.Dent` хранит направление скольжения и флаг царапины, а `SavedCoach.dents` хранит повреждения панелей автодома.

`DriveCamera` используется для обеих легковых машин и автодома. Обновлять камеру при ударе следует только через `Hit`, а при движении — через `Step` и `Follow`. Не возвращайте упреждающий поворот к препятствию.

Ручная проверка ожидается по ссылке из финального ответа. Падение персонажа, автомастерская и общий пакет VFX в этом этапе не менялись.

## Уточнение ДТП после ручной проверки

В `CrashContact` снижены пороги регистрации скользящего контакта. `ChassisSlide` оставляет только небольшой физический зазор вместо заметного отскока. `CrashDebris` и условие вызова эффектов допускают более обычные игровые скорости. Формула деформации даёт более заметную вмятину без изменения коллайдеров.

## Связь панелей кузова

MesaDents деформирует зарегистрированные внешние панели по одной мировой точке контакта. Радиус сильного удара расширен до соседней кузовной зоны. Материал Red добавлен к окрашенным панелям, чтобы полосы и основной кузов получали общую деформацию и царапины. Стёкла и светотехника не деформируются как металл.


## VEX — contextual traversal (2026-12-27 UTC)

Space-to-traversal re-enabled on explicit user approval: seven measured obstruction classes with one swept motor, original hero-specific runtime animation/IK, contact sounds, editable settings and F7 diagnostics. QA05 Windows player: 375/375 checks, 54 trials, both characters to 2.4 m, four real-world passes; 131 geometry checks. See [acceptance report](Tools/TraversalAcceptance.md) for proof, residual hand/sleeve contact and differences from the requested Animator/Blender workflow. No claim of GTA V parity. Existing walk/run, scene, doors, windows and graphics remain outside the requested change.

## VEX — traversal presentation polish (2026-12-27 UTC)

QA09 follows user feedback on abrupt camera and crest transfer. Reworked staggered lead/trailing limbs, continuity of exact IK candidates, coherent root descent, damped torso release, and traversal-only collision-aware camera inertia. 483/483 actual QA checks, 66 trials, all 18 gait/rate combinations, four actual map passages, 25 source regressions, 22 real film takes. H09 camera vertical spikes 26.38/23.08 to 3.17/3.17 m/s, H12 1.45/1.58 m/s. See [visual polish acceptance](Tools/TraversalPolishAcceptance.md) and [full metrics](Tools/TraversalPolishResults.csv). Remaining mesh witness up to ~4.2 cm (sleeve) and brief collision-induced close framing; not a claim of flawless motion or GTA V equivalence.

## Кровный товар · 30.12.2026

Новые файлы BloodCargo.cs и BloodCargoProps.cs хранят миссию и модульные точки Good Sport Dick и свалки. Состояние добавлено в GameState с обратной совместимостью. Головорез Custodian собран из совместимого NPCMale рига через SourceArt/BloodCargo/Enforcer.py и экспортирован в Assets/Art/NpcCharacters/Custodian, prefab находится в Interface/Resources/NM/Custodian.prefab. Перед ручным тестом проверить доступность Jesse после SchoolPhase.Completed и два исхода на свалке.
