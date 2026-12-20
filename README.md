# Breaking Theft • Альбукерке

**Для друга и GPT-6.3 Astra** — работайте в [astra/dev](https://github.com/maakeeuu/Breaking-Theft/tree/astra/dev). Ветка `main` остаётся у владельца.

[Начало работы](Handoff.md) · [Прогресс](Progress.md) · [Проверка сборки](Testing.md) · [Правила для агента](AGENTS.md)

Прототип прогулки по гостиной дома Уайтов. Проект в папке Albuquerque рассчитан на Unity 6000.7.1f1, HDRP 17.7 и Windows x64. Исходные сцены Blender хранятся отдельно в SourceArt.

## Запуск

В локальной сборке откройте `Windows/Breaking Theft.exe`. Файлы рядом с программой нужны для запуска. Столовая видна за ступенькой, ходьба ограничена гостиной.

- **В игре** ходите клавишами WASD, вращайте камеру мышью и меняйте дистанцию колёсиком. H скрывает и возвращает мини-карту и подсказки.
- **Пауза** открывается на вкладке «Карта» по Esc или M. Колёсико меняет масштаб, Enter или щелчок по плану переключает между приближением и общим видом.
- **Вкладки** «Карта», «Настройки», «Управление» и «Игра» переключайте мышью, клавишами Q/E или Tab и Shift+Tab. В настройках выбирайте строку клавишами W/S и меняйте значение клавишами A/D.
- **Возврат в игру** по Esc сохраняет настройки. Для выхода выберите «Игра» → «Выйти из игры» и подтвердите выбор. В окне подтверждения Esc отменяет выход.

В Unity откройте Albuquerque/Assets/WhiteResidence.unity и нажмите Play. Команда ABQ → Build for Windows собирает игру. Для воспроизведения проверки запустите готовую игру с аргументом -abqTest в видимом окне. На RX 580 используется D3D11. На RTX 2060 SUPER доступность DXR зависит от D3D12 и драйвера. Прогон astra/dev на этой карте пока не проводился. Генерации кадров FSR нет.

## Исходники

Проект Unity содержит все готовые игровые ресурсы. Модель персонажа хранится также в SourceArt/Walter.blend. Чтобы получить редактируемые сцены мебели и комнаты, запустите в Blender 5.3 через --background --factory-startup --python по очереди SourceArt/Recipes/furniture.py, rocker.py, dining.py, house.py. При повторном запуске они перезапишут результаты. Файлы текстур уже включены, surfaces.py с NumPy, Pillow и SciPy нужен только для их повторного создания. После изменений в геометрии ABQ → Recreate test room пересоберёт сцену Unity и заменит ручные правки сцены.

Интерьер восстановлен приблизительно по [кадрам второго сезона](https://studyingbreakingbadcourse.wordpress.com/course-items/scene-analyses/scene-analyses-from-season-2-coming-soon/), [снимкам дома](https://www.fancypantshomes.com/movie-homes/walter-white-house-in-breaking-bad/) и [плану](https://www.reddit.com/r/breakingbad/comments/17rgk8x/floorplan_of_walter_whites_house/). Кресло сделано в Blender по превью Tripo Studio. Для модели Уолтера использован предоставленный пользователем референс.

![Кадр из сборки](Gameplay.png)
