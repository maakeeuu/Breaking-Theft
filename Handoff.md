# Передача проекта другу и GPT-6.3 Astra

**Рабочая ветка друга — [astra/dev](https://github.com/maakeeuu/Breaking-Theft/tree/astra/dev).** Ветка `main` принадлежит владельцу и его основной команде. Все изменения друга, включая изменения от Unity и агента, должны оставаться в отдельной ветке. Решение о слиянии принимает владелец.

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

## Общие часы

[GameClock.cs](Albuquerque/Assets/Game/GameClock.cs) отсчитывает активные секунды от старта сессии. Один экземпляр хранится в PauseMenu. Оба телефона читают Clock.Now. Пауза, выбор героя и колесо инвентаря останавливают отсчёт. Новый запуск возвращает 9 июня 2009 года, 17:04. Дата меняется в полночь. День с 06:00 до 22:00 занимает 96 реальных минут, ночь до 06:00 занимает 24 минуты. За минуту до границы и минуту после неё скорость плавно меняется, сохраняя длительность обоих периодов. Сохранение времени между запусками, рабочие смены и управление светом пока не реализованы.

[PhoneDisplay.cs](Albuquerque/Assets/Interface/PhoneDisplay.cs) копирует фон при смене страницы. Цифры обновляются при смене минуты, календарь при смене даты. HUD и обе карты HDRP на дисплее получают одну текстуру устройства. Для Windows у Lcd.png, StarLcd.png и ClockFaces.png оставьте RGBA32 без mip-уровней. Для StarLcd нужен лимит 4096. Не забудьте файлы .meta. Для пересборки цифр используйте `python -B .\SourceArt\Recipes\clock_faces.py` из корня репозитория с Pillow, NumPy и шрифтами Windows. Проверка только часов описана в [Testing.md](Testing.md).

## Контакты, SMS и вызовы

В [PhoneBook.cs](Albuquerque/Assets/Game/PhoneBook.cs) хранятся имена, вымышленные номера, реплики и три варианта ответа каждому контакту. Первая запись каждой книжки ведёт ко второму герою. [Mobile.cs](Albuquerque/Assets/Interface/Mobile.cs) хранит два набора переписок и журналов до выхода из игры. При изменении порядка контактов обновите индексы событий в Events, начальную переписку и [сценарий связи](Testing.md#связь-на-обоих-телефонах). Время поступает из GameClock. В 08:05, 17:07 и 20:20 приходят сообщения, в 17:14 и 01:15 звонит телефон активного героя. При пропуске времени старые вызовы отмечаются пропущенными. Звонок длится до 16 секунд, соединение до 20 секунд, затем следует отбой. Звук и вибрацию имитирует PhoneAudio. Голосовых записей и доступа к реальным телефонным службам нет.

Handset открывает верхний ряд приложений. PhoneCanvas рисует строки и общий силуэт в размерах LCD, PhoneDisplay переносит экран на материал в руке и в HUD. После замены Sans.ttf или добавления символов запустите `python SourceArt/Recipes/phone_type.py` из корня репозитория с установленным Pillow. Скрипт перезапишет только PhoneType.bytes. В Git передавайте эти данные вместе с .meta и исходным скриптом. При обновлении диалогов на русском регенерация не нужна.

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
