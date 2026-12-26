# Независимый визуальный QA: Phase III

Проверена одна конкретная версия R12. Сопоставлены кадры самого Windows Player, исходные положения суставов после IK и показания физических контактов. Затем отдельно декодированы конечные MP4. Это разные проверки: прохождение маршрута не подтверждает качество позы, а выбранный ракурс не показывает скрытую ногу.

### Что видно в игре

- **Стойка, ходьба и торможение (01–04, 07, 21–24).** Обувь остаётся на месте во время спокойной стойки. В боковом ракурсе заметны вынос стопы и перенос веса; замедление завершается опорой, а не мгновенным распрямлением колена. Ранее у Джесси на первом контакте уходил таз, а при почти прямом колене менялся силуэт за один игровой кадр. На том же полном маршруте и в 24 отдельных остановках старый дефект не воспроизвёлся. Это не обещание, что колено всегда неподвижно: настоящая фаза приёма веса сгибает его. Спокойный верх корпуса остаётся довольно сдержанным, особенно со спины; широкие брюки Джесси скрывают часть движения.
- **Бег, спринт, разворот и обычный прыжок (05–07, 11, 25–27, 29–30).** Различимы мах рук, удлинение и смена опорного шага, тормозящий шаг, сгибание при приземлении и последующий выход. Уолтер держится собраннее, у Джесси заметнее раскачивание рук и шире силуэт. В спринте поза всё ещё читается как повторяемый авторский цикл. В некоторых боковых планах полигона край соседней рампы ненадолго заслоняет нижнюю часть обуви: такие кадры сами по себе не доказывают контакт.
- **Лестницы (08–10, 28).** Сбоку видны раздельные опоры на проступи, разворот и спуск; в доме показаны обе модели на реальной лестничной геометрии, а не только на рампе. В узких местах камера иногда перекрывается стеной или обрезает верх фигуры. На некоторых резких переходах вниз при 30 Гц у Джесси остаётся заметно глубокий выпад. Соседние кадры и геометрия показали последовательное нагружение обеих подошв, а не прежний скачок таза на 15 см при неподвижном корне. Отмечаем как ограничение естественности, а не отсутствие ошибки по умолчанию.
- **Кресло, дверь, телефон, машина (13–16, 33).** В кресле видны разворот, перенос веса на подушку, использование устройства и вставание. У телефона кисть доходит до уха и удерживается; в реальном звонке измерена ошибка цели у уха около 17 мм у обоих. Вход и выход из Mesa показаны через открытую дверь. В коротком кадре у дома (14) при открывании двери герой ненадолго скрывается, поэтому не все фазы касания ручки хорошо видны; контакт проверен дополнительно по движущейся ручке, а не по одному стоп-кадру.
- **Физика (17–18, 31–32).** Лёгкий/сильный контакт, отклонение, восстановительный шаг, полное падение и подъём разделены. Быстрого разворота голеней и стоп назад, виденного на ранних кандидатах в момент включения физики, на окончательной сборке в этом падении нет. Но рисунок *самого падения* пока не универсально человеческий: Уолтер чрезмерно выгибается назад «мостиком», а Джесси может глубоко сложиться вперёд и удариться головой. Продемонстрирован физический контакт, а не гарантированная удачная страховка руками. На старом контрольном R09 под очень тяжёлой внешней нагрузкой движущиеся коллайдеры иногда не успевали вызвать ответ; к запуску R12 под обычной нагрузкой это не приписывается.
- **Порог и непрерывный маршрут (20, 33, 36).** В основном виде от третьего лица Джесси проходит мимо мебели к террасе, выходит к бассейну и возвращается через раздвижную дверь. Отдельно проверены проход из дома, обратный и медленный. Камера в отдельных местах упирается в стену или подходит к плечу, но не подменяет источник кадрами из редактора.
- **Сравнение (19, 34–35).** В 19/35 старый и новый игровой кадр поставлены рядом для одной команды движения; фаза походки между версиями не синхронизирована. Внизу показана реконструкция маркеров научной записи шага, а не видео человека, выполняющего спринт, прыжок или поворот. В главе 34 измерены реальные интервалы кадров для шести ограничений в двух сериях A/B. Вопреки запланированной «Walter» первой серии, в **обеих сериях на экране Джесси**. Подпись исправлена по фактической картинке; отдельный такой же графический прогон Уолтера не подтверждён. Это не меняет его независимых проверок ходьбы, лестниц, падений и общего измерения CPU.

**Вердикт.** Старые воспроизводимые дискретные рывки при переносе опоры, резком торможении, выходе с последнего подступенка и начале физического падения на проработанных маршрутах не повторились. Новая версия пригодна для игры; сравнение с GTA V здесь качественный ориентир, не измеренная эквивалентность. Различайте 539 формальных проверок и визуальные оговорки выше. Наиболее информативны 04, 22, 28, 30 и 36; ограничения полной физики легче всего увидеть в 18 и 31.

Снимок `independent-34-header-check.jpg` в материалах проверки сохранён как свидетельство **до** исправления ошибочного титра, не как титр окончательного видео. В исходной телеметрии поле `actor` у фазового прохода #34 означает запрошенный тестом счётчик, а не идентифицированную по изображению модель.

Проверен настоящий Standalone Windows Player R12; SHA-256 Assembly-CSharp.dll: `0ff79b5b959a32315af49fab87656350162521f1953d345d2e4c1dad86aead01`. Кадры и телеметрия не взяты из редактора. Материалы старых сборок явно подписаны и используются только для сравнения.

## Что проверено

В 35 роликах независимо декодировано 20,183 кадров (651.6 с с учётом замедления и сравнений). Каждый ролик имеет проверенную длительность и монотонные PTS. Из независимого обзора: 35,806 физических снимков финальной позы, 17 суставов. Номинальные 60 Гц записи не выдаются за достигнутые 60 кадров/с; длительность каждого участка задана исходными часами захвата. Декодированные интервалы каждого ролика доступны в Verification/decoded-manifest.json.

В сравнении №19/35 сохранены CG-кадры трёх отдельных исполняемых файлов, сопоставленные по одинаковой деятельности (не синхронные фазы ног); нижний блок — измеренный человеческий референс, не источник поз для бега или разворота. №24/25 воспроизводят оригинальные кадры с половинной скоростью. Видео без звука. Маршрут №12 и тесты паркура исключены по требованию владельца; обычный прыжок сохранён.

### Нативные проверки

| Маршрут | Проверки PASS | FAIL | Неперехваченные ошибки, отмеченные в логе |
|---|---:|---:|---:|
| R12-Acting | 46 | 0 | 0 |
| R12-BodyJesse | 11 | 0 | 0 |
| R12-BodyWalter | 10 | 0 | 0 |
| R12-CostA | 9 | 0 | 0 |
| R12-CostB | 9 | 0 | 0 |
| R12-Ejection | 62 | 0 | 0 |
| R12-F6 | 25 | 0 | 0 |
| R12-Matched | 9 | 0 | 0 |
| R12-Movement | 76 | 0 | 0 |
| R12-NativeJesse | 54 | 0 | 0 |
| R12-NativeWalter | 52 | 0 | 0 |
| R12-NearStop | 3 | 0 | 0 |
| R12-Review | 14 | 0 | 0 |
| R12-Showcase | 109 | 0 | 0 |
| R12-StairContact | 3 | 0 | 0 |
| R12-WorldJesse | 24 | 0 | 0 |
| R12-WorldWalter | 23 | 0 | 0 |

### Натурные лестницы и порог

- R12-Movement: ABQ TEST PASS slide 1 quiet=False reach=1.00 speed=1.38
- R12-Movement: ABQ TEST PASS slide -1 quiet=False reach=1.00 speed=1.38
- R12-Movement: ABQ TEST PASS slide 1 quiet=True reach=1.00 speed=0.76
- R12-NativeJesse: ABQ TEST PASS GAIT SunkenLiving up live skinned-sole vs independent visual tread |gap| p95=0.00135 n=466
- R12-NativeJesse: ABQ TEST PASS GAIT SunkenLiving up individual rendered treads 3/3 fresh=11 >one tread forward jumps=0 missing=
- R12-NativeJesse: ABQ TEST PASS GAIT SunkenLiving down live skinned-sole vs independent visual tread |gap| p95=0.00138 n=455
- R12-NativeJesse: ABQ TEST PASS GAIT SunkenLiving down individual rendered treads 3/3 fresh=7 >one tread forward jumps=0 missing=
- R12-NativeJesse: ABQ TEST PASS GAIT FamilyStep up live skinned-sole vs independent visual tread |gap| p95=0.00244 n=479
- R12-NativeJesse: ABQ TEST PASS GAIT FamilyStep up individual rendered treads 3/3 fresh=5 >one tread forward jumps=0 missing=
- R12-NativeJesse: ABQ TEST PASS GAIT FamilyStep down live skinned-sole vs independent visual tread |gap| p95=0.00129 n=574
- R12-NativeJesse: ABQ TEST PASS GAIT FamilyStep down individual rendered treads 3/3 fresh=4 >one tread forward jumps=0 missing=
- R12-NativeJesse: ABQ TEST PASS GAIT Upper up live skinned-sole vs independent visual tread |gap| p95=0.00114 n=2269
- R12-NativeJesse: ABQ TEST PASS GAIT Upper up individual rendered treads 18/18 fresh=19 >one tread forward jumps=0 missing=
- R12-NativeJesse: ABQ TEST PASS GAIT Upper down live skinned-sole vs independent visual tread |gap| p95=0.00135 n=2345
- R12-NativeJesse: ABQ TEST PASS GAIT Upper down individual rendered treads 18/18 fresh=19 >one tread forward jumps=0 missing=
- R12-NativeJesse: ABQ TEST PASS GAIT Basement up live skinned-sole vs independent visual tread |gap| p95=0.00114 n=2361
- R12-NativeJesse: ABQ TEST PASS GAIT Basement up individual rendered treads 17/17 fresh=19 >one tread forward jumps=0 missing=
- R12-NativeJesse: ABQ TEST PASS GAIT Basement down live skinned-sole vs independent visual tread |gap| p95=0.00135 n=2226
- R12-NativeJesse: ABQ TEST PASS GAIT Basement down individual rendered treads 17/17 fresh=19 >one tread forward jumps=0 missing=
- R12-NativeWalter: ABQ TEST PASS GAIT SunkenLiving up live skinned-sole vs independent visual tread |gap| p95=0.00058 n=204
- R12-NativeWalter: ABQ TEST PASS GAIT SunkenLiving up individual rendered treads 3/3 fresh=5 >one tread forward jumps=0 missing=
- R12-NativeWalter: ABQ TEST PASS GAIT SunkenLiving down live skinned-sole vs independent visual tread |gap| p95=0.00493 n=185
- R12-NativeWalter: ABQ TEST PASS GAIT SunkenLiving down individual rendered treads 3/3 fresh=5 >one tread forward jumps=0 missing=
- R12-NativeWalter: ABQ TEST PASS GAIT FamilyStep up live skinned-sole vs independent visual tread |gap| p95=0.00062 n=179
- R12-NativeWalter: ABQ TEST PASS GAIT FamilyStep up individual rendered treads 3/3 fresh=4 >one tread forward jumps=0 missing=
- R12-NativeWalter: ABQ TEST PASS GAIT FamilyStep down live skinned-sole vs independent visual tread |gap| p95=0.00001 n=184
- R12-NativeWalter: ABQ TEST PASS GAIT FamilyStep down individual rendered treads 3/3 fresh=5 >one tread forward jumps=0 missing=
- R12-NativeWalter: ABQ TEST PASS GAIT Upper up live skinned-sole vs independent visual tread |gap| p95=0.00054 n=901
- R12-NativeWalter: ABQ TEST PASS GAIT Upper up individual rendered treads 18/18 fresh=20 >one tread forward jumps=0 missing=
- R12-NativeWalter: ABQ TEST PASS GAIT Upper down live skinned-sole vs independent visual tread |gap| p95=0.00001 n=862
- R12-NativeWalter: ABQ TEST PASS GAIT Upper down individual rendered treads 18/18 fresh=20 >one tread forward jumps=0 missing=
- R12-NativeWalter: ABQ TEST PASS GAIT Basement up live skinned-sole vs independent visual tread |gap| p95=0.00055 n=825
- R12-NativeWalter: ABQ TEST PASS GAIT Basement up individual rendered treads 17/17 fresh=18 >one tread forward jumps=0 missing=
- R12-NativeWalter: ABQ TEST PASS GAIT Basement down live skinned-sole vs independent visual tread |gap| p95=0.00002 n=837
- R12-NativeWalter: ABQ TEST PASS GAIT Basement down individual rendered treads 17/17 fresh=19 >one tread forward jumps=0 missing=

### Чувствительность к частоте кадров

| Актёр | Ограничение | Достигнуто игровым циклом, Гц | Фактическое время кадра P50/P95, мс | м/с |
|---|---:|---:|---|---:|
| Серия A, на экране Джесси | 30 | 29.9 | 33.41 / 34.39 | 1.321 |
| Серия A, на экране Джесси | 45 | 44.8 | 22.26 / 23.61 | 1.318 |
| Серия A, на экране Джесси | 60 | 59.7 | 16.71 / 17.73 | 1.317 |
| Серия A, на экране Джесси | 90 | 89.4 | 11.22 / 12.29 | 1.315 |
| Серия A, на экране Джесси | 120 | 118.6 | 8.38 / 9.85 | 1.315 |
| Серия A, на экране Джесси | -1 | 231.4 | 4.14 / 5.62 | 1.314 |
| Серия B, на экране Джесси | 30 | 29.9 | 33.32 / 34.61 | 1.321 |
| Серия B, на экране Джесси | 45 | 44.8 | 22.24 / 23.59 | 1.318 |
| Серия B, на экране Джесси | 60 | 59.7 | 16.76 / 17.83 | 1.317 |
| Серия B, на экране Джесси | 90 | 89.3 | 11.20 / 12.32 | 1.315 |
| Серия B, на экране Джесси | 120 | 118.5 | 8.45 / 9.56 | 1.315 |
| Серия B, на экране Джесси | -1 | 218.3 | 4.42 / 5.98 | 1.313 |

Перцентили времени кадра и бюджеты CPU при одинаковых настройках см. в PerformanceReport.md/Performance.json. Показания частоты окна захвата, интервалы Unity и проценты занятости GPU принципиально различны.

### Воспроизводимость

Исходный поток нормализованных фактических кватернионов и поз: `01c306e21f9f559cc75185234f8c5775970ecdf3ae8207a6afa35022cc33819f`. Контекст фазы шага, фиксация стопы, интервал между соседними позами, геометрически вырожденные околопрямые колени и статистика производных приведены в Verification/joints.json. Крупные числа при ударах и остановках не считались доказательством выворачивания без просмотра. В отчёте не гарантируется качество уровня GTA V и не заявляется отсутствие всех возможных ошибок. Билд игры не включён в архивы.
