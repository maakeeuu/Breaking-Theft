"""Export the checked-in Piermont JSON as two offline QA tables after bake.py.

The annotations below describe this reconstruction, not additional OSM tags.
© OpenStreetMap contributors, ODbL 1.0, https://www.openstreetmap.org/copyright
"""
import csv
import json
import math
from district_config import OUTPUT as DISTRICT, path as config_path
OSM = "https://www.openstreetmap.org/"

# Codes in Reports/HistoricalResearch.md. Confidence applies to this feature
# only. Preserve the survey's separate point-count and visual review fields.
OBSERVATIONS = {
    "Walter": ("P A Z B", "Cross-Referenced", "Вальмы передних объёмов", "Общая двускатная аппроксимация упрощает силуэт"),
    "WalterPatio": ("C", "Unverified", "", "Не виден полный контур навеса"),
    "NorthPine": ("P Z", "Cross-Referenced", "Красные ворота с северной стороны", "Трасса въезда отличается от w1546403974"),
    "SouthGable": ("K Z", "Cross-Referenced", "Светлый гараж с южной стороны", "Нет проверки заднего двора"),
    "OrlandoNW": ("N D1 D2 G", "Cross-Referenced", "Выступающий гараж и стена", "Цвет кровли до ремонта не установлен"),
    "OrlandoSW": ("G D2", "Confirmed", "Высокая изгородь", "За ней не видны фасад и сторона гаража"),
}


def read(name):
    return json.loads((DISTRICT / (name + ".json")).read_bytes())


def buildings():
    records = read("BuildingRegistry")
    world = read("WorldCells")
    models = {item["id"]: item for item in world["buildings"]}
    cells = {tuple(c["cell"]) for c in world["cells"]}
    roofs = read("SiteEvidence")["roofs"]
    overrides = json.loads((config_path.parent / "ManualOverrides.json").read_bytes())
    if len(models) != len(world["buildings"]) or models.keys() != {r["id"] for r in records}:
        raise ValueError("WorldCells and BuildingRegistry disagree on IDs")
    for r in sorted(records, key=lambda x: int(x["id"])):
        key = r["id"]
        m = models[key]
        profile = r["profile"]
        if (m["at"] != r["at"] or m["profile"] != profile or tuple(m["cell"]) not in cells
                or any(r.get(k) != v for k, v in overrides.get(key, {}).items())):
            raise ValueError("Re-export stale building " + key)
        codes, confidence, feature, issue = OBSERVATIONS.get(profile, ("", "Unverified", "", ""))
        roof = r["roof"]
        measured = roof.get("kind") in ("flat", "gable", "hip")
        authored = r["interaction"] == "existing"
        if authored == ("bay" in m):
            raise ValueError("Unexpected shell status for " + key)
        facing = m.get("facing")
        angle = round(math.degrees(math.atan2(facing[1], -facing[0])) % 360, 2) if facing else None
        yield {
            "ID": key, "Профиль": profile, "OSM building": r["use"],
            "Модель": "сохранена" if authored else "объём" if r["use"] == "business" else "экстерьер",
            "Ручной профиль": "да" if key in overrides else "нет",
            "Планы": codes, "Оценка признака": confidence, "Признак": feature,
            "Ограничение": issue, "Проверка всего здания": r["visualCheck"],
            "Крыша LiDAR": roof.get("kind"), "Крыша модели": m.get("bay", "").partition("-")[0],
            "Основа крыши": "existing" if authored else "override" if "kind" in overrides.get(key, {})
                           else "Estimated" if measured else "Inferred",
            "Карниз LiDAR м": roof.get("eave"), "Верх LiDAR м": roof.get("ridge"),
            "Высота модели м": m.get("height"), "Отделка": m.get("finish"), "Покрытие": m.get("covering"),
            "Вторая отделка": m.get("accent"), "Стены по источнику": m.get("wallEvidence"),
            "Тон крыши по источнику": m.get("roofEvidence"), "Рама (оценка)": m.get("trim"),
            "Ворота (оценка)": m.get("doorColour") if m.get("garage") else "",
            "Этажи по LiDAR (оценка)": m.get("levels"), "Низкое крыло": m.get("splitRoof"),
            "Поперечные коньки по LiDAR": m.get("crossGables",0) if not authored else "",
            "Образцы въезда": m.get("apronEvidence",{}).get("hits"),
            "Преимущество кандидата въезда": m.get("apronEvidence",{}).get("margin"),
            "Окна внизу": m.get("windows", ["",""])[0], "Окна наверху": m.get("windows", ["",""])[1],
            "Фасад по фотографии (ID)": m.get("streetPhoto"),
            "Коньки по фото": m.get("photoGables"),
            "Оформление окна": m.get("streetLight"), "Переплёт": m.get("casing"),
            "Вид ворот": m.get("garageLeaf") if m.get("garage") else "",
            "Калитка (оценка)": m.get("sideGate", {}).get("kind"),
            "Двор": m.get("garden", {}).get("status"),
            "Покрытие перед домом": m.get("garden", {}).get("frontSurface"),
            "Клумбы спереди": m.get("garden", {}).get("front"),
            "Клумбы сзади": m.get("garden", {}).get("rear"),
            "Новые посадки": m.get("garden", {}).get("plants"),
            "Мощение открытого патио": m.get("garden", {}).get("patio"),
            "Патио по LiDAR": m.get("patio", {}).get("confidence"),
            "Патио, глубина м": m.get("patio", {}).get("depth"),
            "Гараж": "existing" if authored and profile == "Walter" else "Inferred" if m.get("garage") else "",
            "Въезд генератора": "Estimated" if m.get("apronEvidence") else "Inferred" if m.get("driveway") else "",
            "Ориентир фасада град": angle, "Площадь м²": r["area"], "Этажи OSM": r.get("levels"),
            "X м": r["at"][0], "Z м": r["at"][1], "Ячейка X": m["cell"][0], "Ячейка Z": m["cell"][1],
            "Широта": round(r["lonLat"][1], 8), "Долгота": round(r["lonLat"][0], 8),
            "LOD": r["lod"], "Взаимодействие": r["interaction"],
            "Точки LiDAR": roof.get("points"), "Доля до 0.3 м": roof.get("quality"),
            "Медиана сигнала": roofs.get(key, {}).get("median"), "Версия OSM": r["version"],
            "Правка OSM": r["date"], "Источник": OSM + "way/" + key,
        }


def infrastructure():
    for item in sorted(read("InfrastructureRegistry"), key=lambda x: (x["type"], x["id"])):
        key, kind = item["id"], item["type"]
        source_id = key.split("-")[0]
        path = item.get("line")
        point = path[0] if path else item["at"]
        length = sum(map(math.dist, path, path[1:])) if path else None
        state, codes, note = "только реестр", "", ""
        if key == "n14064947025":
            state, codes, note = "опора в точке OSM", "A D2", "Cross-Referenced для опоры. Размеры оценочные"
        elif key == "n11332939069":
            state, note = "знак рядом", "Положение и поворот приблизительные"
        elif kind == "sidewalk":
            state = "тротуар по оси дороги"
        elif source_id == "w533484207":
            state, note = "существующий бассейн", "Положение контура не проверено"
        elif source_id in {"w1546403971", "w1166161462", "w1546403972"}:
            codes, note = "A B", "Поздняя фасадная ограда исключена"
        elif source_id == "w1546403968":
            state, codes, note = "существующий въезд", "A", "Смещение гаража относительно OSM"
        elif source_id == "w1546403974":
            codes, note = "P Z", "Расчётный въезд NorthPine севернее"
        yield {
            "ID": key, "Тип OSM": kind, "В игре": state, "Планы": codes, "Ограничение": note,
            "Уверенность реестра": item["confidence"], "X начала м": point[0], "Z начала м": point[1],
            "Длина линии м": round(length, 3) if path else None, "Правка OSM": item.get("date"),
            "Источник": OSM + ("way/" if path else "node/") + source_id[1:],
        }


def main():
    for name, items in (("BuildingRegistry", buildings()), ("InfrastructureRegistry", infrastructure())):
        rows = list(items)
        if not rows or len({r["ID"] for r in rows}) != len(rows):
            raise ValueError("Empty or duplicate records in " + name)
        with (DISTRICT / (name + ".csv")).open("w", encoding="utf-8-sig", newline="") as stream:
            writer = csv.DictWriter(stream, fieldnames=rows[0].keys(), lineterminator="\n")
            writer.writeheader()
            writer.writerows(rows)
        print(name, len(rows), "records")


if __name__ == "__main__":
    main()
