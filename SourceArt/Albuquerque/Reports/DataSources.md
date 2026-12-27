# Источники района

| Набор | Состояние | Что использовано |
|---|---|---|
| [OpenStreetMap](https://api.openstreetmap.org/api/0.6/map.json?bbox=-106.541,35.122,-106.532,35.13) и [Overpass](https://overpass-api.de/api/interpreter) | Локальный снимок 26.12.2026. Даты конкретных правок в реестрах. | Узлы, пути, контуры и теги. Снимок современный. Принадлежность каждого объекта эпохе отдельно не доказана. |
| [USGS 3DEP, NM Albuquerque 2010](https://usgs-lidar-public.s3.us-west-2.amazonaws.com/NM_Albuquerque_2010/ept.json) | [Весенняя съёмка 2010, MRCOG](https://www.mrcog-nm.gov/201/LiDAR). Серия NM_Albuquerque_2010, участки 002399, 002400, 002432 и 002433. | Земля, доминирующие скаты, высоты, интенсивности, кандидаты крон. Участки застройки сверяются с контурами OSM. Интенсивность лазерного отражения сама по себе не даёт цвет или тип материала. |
| [Bernalillo County Assessor, CABQ AGIS](https://www.arcgis.com/home/item.html?id=faccc9a1fe1643399e9f5959869ed78a) | Современные границы, отдельная локальная проверка. | Запрос геометрии и полей OBJECTID и TAXYR. Кадастр не встроен в игровые пакеты. |
| [Исторический указатель](HistoricalResearch.md) и [объекты](ReferenceDatabase.md) | Кадры и сведения 2008–2010 годов, более поздние описания для проверки изменений. | Силуэты, расположение и признаки уличной части домов. Состояние 2009 года за пределами наблюдаемой улицы не подтверждено. |

В Google Street View был доступен участок у северного поворота Presley Pl, ноябрь 2018 года. Проверить через него нужный перекрёсток и все фасады не удалось. Текстуры, модели и пиксели панорам не извлекались. Источники других лет не объединялись в якобы единую съёмку 2009 года.

## Отделка и дворы

[Ортофото USDA NAIP 2011 года](https://planetarycomputer.microsoft.com/api/stac/v1/collections/naip/items/nm_m_3510652_se_13_1_20110522_20110823) использовано для классификации оттенков крыш и дворов. [Точки USDOT NAD](https://services.arcgis.com/xOi1kZaI0eWDREZv/ArcGIS/rest/services/Address_Points_from_National_Address_Database_view/FeatureServer/0) помогли сопоставить поздние описания стен с контурами. Включены собственные оценки и ссылки. Ортофото, адресная база, объявления и снимки недвижимости в архивы не вошли. См. [метод определения отделки](FinishEvidence.md) и [дворов](Yards.md).

В комплекте шесть файлов из трёх наборов Poly Haven по [CC0](https://polyhaven.com/license). Для [Gravel Floor](https://polyhaven.com/a/gravel_floor), [Gravelly Sand](https://polyhaven.com/a/gravelly_sand) и [Sparse Grass](https://polyhaven.com/a/sparse_grass) использованы пары 2K JPG с цветом и нормалями OpenGL.
