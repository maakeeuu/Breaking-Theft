"""Assemble factual final independent QA appendix only after user-facing visual findings are signed.
One native package, integer source frames, documented missing scopes, no assumed perfection."""
import argparse, csv, json
from pathlib import Path
from phase3_evidence import QA, BASE, require
from qa_animation_films import digest
def doc(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def main():
 ap=argparse.ArgumentParser();ap.add_argument('package');a=ap.parse_args().package
 exe=require(a);sha=digest(exe.parent/'Breaking Theft_Data/Managed/Assembly-CSharp.dll')
 review=QA/(a+'-FinalReview');raw=QA/(a+'-Review');opt=review/'visual-verdict.ru.txt'
 if not opt.is_file():raise ValueError('independent optical disposition is required')
 d=doc(review/'decoded-manifest.json');g=doc(QA/(a+'-gate-summary.json'))['routes'];t=doc(raw/'metrics/phase3-integrity.json');perf=doc(QA/(a+'-Performance/Performance.json'))
 if len(d['videos'])!=35 or d['flags'] or {x['managed_sha256'] for x in d['videos']}!={sha}:raise ValueError('not final exact 35')
 files=d['videos'];n=sum(x['decoded_frames'] for x in files);seconds=sum(x['seconds'] for x in files)
 lines=['# Независимый визуальный QA: Phase III', '',opt.read_text(encoding='utf-8-sig').strip(),'',
 f'Проверен настоящий Standalone Windows Player {a}; SHA-256 Assembly-CSharp.dll: `{sha}`. Кадры и телеметрия не взяты из редактора. Материалы старых сборок явно подписаны и используются только для сравнения.', '',
 '## Что проверено','',f'В {len(files)} роликах независимо декодировано {n:,} кадров ({seconds:.1f} с с учётом замедления и сравнений). Каждый ролик имеет проверенную длительность и монотонные PTS. Из независимого обзора: {t["rendered_snapshots"]:,} физических снимков финальной позы, 17 суставов. Номинальные 60 Гц записи не выдаются за достигнутые 60 кадров/с; длительность каждого участка задана исходными часами захвата. Декодированные интервалы каждого ролика доступны в Verification/decoded-manifest.json.','',
 'В сравнении №19/35 сохранены CG-кадры трёх отдельных исполняемых файлов, сопоставленные по одинаковой деятельности (не синхронные фазы ног); нижний блок — измеренный человеческий референс, не источник поз для бега или разворота. №24/25 воспроизводят оригинальные кадры с половинной скоростью. Видео без звука. Маршрут №12 и тесты паркура исключены по требованию владельца; обычный прыжок сохранён.','','### Нативные проверки','', '| Маршрут | Проверки PASS | FAIL | Неперехваченные ошибки, отмеченные в логе |','|---|---:|---:|---:|']
 for key,row in g.items():
  if row['capture'].get('source')!=str(exe):raise ValueError('unmatched in '+key)
  lines.append(f"| {key} | {row['passes']} | {len(row['failures'])} | {len(row['exceptions'])} |")
  if row['failures'] or row['exceptions']:lines.extend(['']+['- '+v for v in row['failures']+row['exceptions']]+[''])
 lines+=['','### Натурные лестницы и порог','']
 for k,r in g.items():
  for s in r['physics_and_gait']:
   if any(x in s for x in ['individual rendered treads ','skinned-sole vs independent visual tread','ABQ TEST PASS slide ','ABQ TEST FAIL slide ']):lines.append('- '+k+': '+s)
 lines+=['','### Чувствительность к частоте кадров','', '| Актёр | Ограничение | Достигнуто игровым циклом, Гц | Фактическое время кадра P50/P95, мс | м/с |','|---|---:|---:|---|---:|']
 for r in t['target_rate']:
  lines.append(f"| {('Walter','Jesse')[int(r['actor'])]} | {r['target_Hz']} | {r['measured_Hz']:.1f} | {r['frame_ms']['p50']:.2f} / {r['frame_ms']['p95']:.2f} | {r['actual_mps']:.3f} |")
 lines+=['','Перцентили времени кадра и бюджеты CPU при одинаковых настройках см. в PerformanceReport.md/Performance.json. Показания частоты окна захвата, интервалы Unity и проценты занятости GPU принципиально различны.','',
 '### Воспроизводимость','',f'Исходный поток нормализованных фактических кватернионов и поз: `{t["binary_source_sha256"]}`. Контекст фазы шага, фиксация стопы, интервал между соседними позами, геометрически вырожденные околопрямые колени и статистика производных приведены в Verification/joints.json. Крупные числа при ударах и остановках не считались доказательством выворачивания без просмотра. В отчёте не гарантируется качество уровня GTA V и не заявляется отсутствие всех возможных ошибок. Билд игры не включён в архивы.','']
 target=BASE/'Source/SourceArt/CharacterAnimationPhaseIII/IndependentQA.ru.md';target.write_text('\n'.join(lines),encoding='utf-8');print(target)
if __name__=='__main__':main()
