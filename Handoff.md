# Передача проекта другу и GPT-6.3 Astra

**Рабочая ветка друга — [astra/dev](https://github.com/maakeeuu/Breaking-Theft/tree/astra/dev).** Ветка `main` принадлежит владельцу и его основной команде. Все изменения друга, включая изменения от Unity и агента, должны оставаться в отдельной ветке. Решение о слиянии принимает владелец.

## Первое сообщение агенту

> Открой AGENTS.md, Progress.md и Testing.md. Проверь текущую ветку и состояние Git до запуска Unity. Работай только в astra/dev. Начни с воспроизведения теста гостиной и проверь проход справа от дивана до порога. Сохрани текущие игровые механики. Делай небольшие коммиты и отправляй их в свою ветку. В каждом коммите обновляй Astra-Handoff.md в своей ветке. Передай владельцу ссылку на отчёт, SHA и список оставшихся проверок. Не меняй main и не выполняй слияние.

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
| [PauseView.cs](Albuquerque/Assets/Interface/PauseView.cs) | Отрисовка HUD, трёх вкладок паузы и подтверждения выхода. |
| [ResidenceMap.cs](Albuquerque/Assets/Interface/ResidenceMap.cs) | Общий план для паузы и мини-карты. При изменениях группы Collision сверьте имена коллайдеров и положение мебели. |
| [RoomSound.cs](Albuquerque/Assets/Audio/RoomSound.cs) | Пространственный звук, шаги и загрузка клипов. |
| [Probe.cs](Albuquerque/Assets/Game/Probe.cs) | Автоматический прогон собранной игры по ключу -abqTest. |

## Что можно перезаписать случайно

**ABQ → Recreate test room** и `Residence.Ship()` заново создают сцену. Сначала сохраните ручные правки отдельным коммитом. Если изменение должно переживать повторную генерацию, перенесите его и в `Residence.cs`. Обычная сборка через меню **Build for Windows** использует сохранённую сцену.

В Git есть [Walter.blend](SourceArt/Walter.blend), готовая геометрия комнаты в `Albuquerque/Assets/Art/WhiteHouse.abq` и [скрипты Blender](SourceArt/Recipes). Отдельные файлы мебели и комнаты восстанавливаются по [инструкции](README.md#исходники). Генератор комнаты заменяет геометрию и House.json. Качалка сделана в Blender по превью Tripo, экспорт GLB был недоступен. Повторно заказывать модель не нужно.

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
