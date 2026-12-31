#!/usr/bin/env python3
"""Read-only validator for TimeMachine ('Машина времени') game data.

Checks UTF-8 BOM consistency, JSON/CSV structure, duplicate IDs,
cross-references across tasks.json, templates.json, lore.json, quests.json,
strings_ru.csv, and audio_shotlist.csv, answer-type invariants, and 1950
orthography (no letter 'ё'/'Ё' in 1950/blueprint/zubov strings).

Usage:
    python3 validate_gamedata.py [path/to/Game-main]
"""
from __future__ import annotations

import csv
import json
import os
import re
import sys
from collections import Counter
from pathlib import Path
from typing import Any, Dict, List, Tuple
from urllib.parse import urlparse


UTF8_BOM = b"\xef\xbb\xbf"
EXPECTED_COUNTS = {
    "tasks": 47,
    "templates": 20,
    "loreCards": 25,
    "quests": 24,
    "strings_ru": 468,
    "audio_shotlist": 80,
}
EXPECTED_TOTAL_XP = 2220
VALID_ANSWER_TYPES = {
    "text",
    "numberWithUnit",
    "choice",
    "sequence",
    "wordAssembly",
    "stress",
}
VALID_FORMULAS = {
    "S / t",
    "v * t",
    "a * b",
    "(a + b) * 2",
    "total / denom",
    "{q} (ост. {r})",
    "kg * 1000 + g",
    "h * 60 + m",
    "y2 - y1",
    "a * b + c",
}
PLACEHOLDER_RE = re.compile(r"\{([A-Za-z0-9_]+)\}")
SUPPORTED_PLACEHOLDERS = {
    "S", "t", "v", "a", "b", "c", "denom", "total", "part", "kg", "g", "h", "m", "y1", "y2"
}
KNOWN_CHARACTER_LOC_PREFIXES = ("1950", "blueprint", "zubov")


def has_bom(path: Path) -> bool:
    return path.read_bytes().startswith(UTF8_BOM)


def load_json(path: Path) -> Dict[str, Any]:
    with path.open("r", encoding="utf-8-sig") as f:
        return json.load(f)


def load_csv(path: Path) -> Tuple[List[str], List[List[str]]]:
    with path.open("r", encoding="utf-8-sig", newline="") as f:
        reader = csv.reader(f, delimiter=";")
        rows = [r for r in reader if any(cell.strip() for cell in r)]
    if not rows:
        return [], []
    return rows[0], rows[1:]


def check_url(url: str) -> bool:
    if not url or not isinstance(url, str):
        return False
    parsed = urlparse(url.strip())
    return parsed.scheme in ("http", "https") and bool(parsed.netloc)


def main() -> int:
    repo_root = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(".")
    res_dir = repo_root / "Assets" / "_Project" / "Resources"
    data_dir = res_dir / "GameData"
    loc_csv = res_dir / "Localization" / "strings_ru.csv"
    audio_csv = res_dir / "Audio" / "audio_shotlist.csv"

    errors: List[str] = []
    warnings: List[str] = []

    required_files = [
        data_dir / "tasks.json",
        data_dir / "templates.json",
        data_dir / "lore.json",
        data_dir / "quests.json",
        loc_csv,
        audio_csv,
    ]
    for f in required_files:
        if not f.is_file():
            errors.append(f"MISSING FILE: {f}")
    if errors:
        for e in errors:
            print(f"[ERROR] {e}")
        return 1

    print("=== 1. ENCODING & BOM CHECK ===")
    bom_status: Dict[str, bool] = {}
    for f in required_files:
        b = has_bom(f)
        rel = f.relative_to(repo_root)
        bom_status[str(rel)] = b
        print(f"  {rel}: {'UTF-8 BOM' if b else 'UTF-8 (no BOM)'}")
    if len(set(bom_status.values())) > 1:
        warnings.append("Inconsistent UTF-8 BOM across data/CSV files.")

    tasks_doc = load_json(data_dir / "tasks.json")
    templates_doc = load_json(data_dir / "templates.json")
    lore_doc = load_json(data_dir / "lore.json")
    quests_doc = load_json(data_dir / "quests.json")
    loc_header, loc_rows = load_csv(loc_csv)
    audio_header, audio_rows = load_csv(audio_csv)

    tasks = tasks_doc.get("tasks", [])
    templates = templates_doc.get("templates", [])
    lore_cards = lore_doc.get("loreCards", [])
    quests = quests_doc.get("quests", [])

    print("\n=== 2. RECORD COUNTS ===")
    counts = {
        "tasks": len(tasks),
        "templates": len(templates),
        "loreCards": len(lore_cards),
        "quests": len(quests),
        "strings_ru": len(loc_rows),
        "audio_shotlist": len(audio_rows),
    }
    for k, expected in EXPECTED_COUNTS.items():
        actual = counts[k]
        status = "OK" if actual == expected else "MISMATCH"
        print(f"  {k}: {actual} (expected {expected}) [{status}]")
        if actual != expected:
            errors.append(f"Count mismatch for {k}: got {actual}, expected {expected}")

    print("\n=== 3. DUPLICATE ID CHECKS ===")
    def check_dups(name: str, items: List[Dict[str, Any]], key: str = "id") -> set:
        ids = [it.get(key, "") for it in items]
        dups = [i for i, c in Counter(ids).items() if c > 1]
        empty = sum(1 for i in ids if not i or not str(i).strip())
        print(f"  {name}: {len(ids)} items, {len(dups)} duplicates, {empty} empty IDs")
        if dups:
            errors.append(f"Duplicate IDs in {name}: {dups}")
        if empty:
            errors.append(f"Empty IDs in {name}: {empty}")
        return set(i for i in ids if i)

    task_ids = check_dups("tasks.json", tasks)
    tpl_ids = check_dups("templates.json", templates)
    lore_ids = check_dups("lore.json", lore_cards)
    quest_ids = check_dups("quests.json", quests)

    loc_keys = [r[0].strip() for r in loc_rows if len(r) >= 1]
    loc_dups = [k for k, c in Counter(loc_keys).items() if c > 1]
    print(f"  strings_ru.csv: {len(loc_keys)} keys, {len(loc_dups)} duplicates")
    if loc_dups:
        errors.append(f"Duplicate keys in strings_ru.csv: {loc_dups[:10]}")

    audio_ids = [r[0].strip() for r in audio_rows if len(r) >= 1]
    audio_dups = [k for k, c in Counter(audio_ids).items() if c > 1]
    print(f"  audio_shotlist.csv: {len(audio_ids)} IDs, {len(audio_dups)} duplicates")
    if audio_dups:
        errors.append(f"Duplicate IDs in audio_shotlist.csv: {audio_dups[:10]}")

    print("\n=== 4. TASKS.JSON VALIDATION ===")
    answer_type_counts = Counter()
    tasks_missing_quest = []
    tasks_bad_type = []
    tasks_missing_hints = []
    tasks_missing_answer = []
    tasks_empty_options_for_choice = []
    tasks_duplicate_options = []
    tasks_bad_correct_in_choice = []
    tasks_by_quest = Counter()
    tasks_non_choice_with_options = []

    for t in tasks:
        tid = t.get("id", "<missing>")
        qid = t.get("questId", "")
        if qid:
            tasks_by_quest[qid] += 1
            if qid not in quest_ids:
                tasks_missing_quest.append((tid, qid))
        else:
            tasks_missing_quest.append((tid, "<empty>"))

        atype = t.get("answerType", "")
        answer_type_counts[atype] += 1
        if atype not in VALID_ANSWER_TYPES:
            tasks_bad_type.append((tid, atype))

        if not str(t.get("correctAnswer", "")).strip():
            tasks_missing_answer.append(tid)

        for hk in ("hint1Friend", "hint2Rule", "hint3Sonya2040"):
            if not str(t.get(hk, "")).strip():
                tasks_missing_hints.append((tid, hk))

        opts = t.get("options") or []
        if atype == "choice":
            if not opts:
                tasks_empty_options_for_choice.append(tid)
            elif len(opts) != len(set(opts)):
                tasks_duplicate_options.append((tid, opts))
        elif atype in ("wordAssembly", "sequence") and not opts:
            warnings.append(f"{tid} ({atype}) has empty options array.")

        if atype not in ("choice", "wordAssembly", "sequence") and opts:
            tasks_non_choice_with_options.append((tid, atype, len(opts)))

        if atype == "choice" and opts:
            ca = str(t.get("correctAnswer", "")).strip()
            if ca not in opts and not any(o.startswith(ca) for o in opts):
                tasks_bad_correct_in_choice.append((tid, ca, opts))

    print(f"  Answer types: {dict(answer_type_counts)}")
    print(f"  Tasks with invalid/missing questId: {len(tasks_missing_quest)}")
    print(f"  Tasks with invalid answerType: {len(tasks_bad_type)}")
    print(f"  Tasks with empty correctAnswer: {len(tasks_missing_answer)}")
    print(f"  Tasks with missing hint fields: {len(tasks_missing_hints)}")
    print(f"  Choice tasks missing options: {len(tasks_empty_options_for_choice)}")
    print(f"  Choice tasks with duplicate options: {len(tasks_duplicate_options)}")
    print(f"  Choice tasks where correctAnswer not in options: {len(tasks_bad_correct_in_choice)}")
    print(f"  Non-option answerTypes with non-empty options: {len(tasks_non_choice_with_options)}")
    if tasks_missing_quest:
        errors.append(f"Tasks with invalid questId: {tasks_missing_quest}")
    if tasks_bad_type:
        errors.append(f"Tasks with invalid answerType: {tasks_bad_type}")
    if tasks_missing_answer:
        errors.append(f"Tasks missing correctAnswer: {tasks_missing_answer}")
    if tasks_missing_hints:
        errors.append(f"Tasks missing hints: {tasks_missing_hints}")
    if tasks_empty_options_for_choice:
        errors.append(f"Choice tasks without options: {tasks_empty_options_for_choice}")
    if tasks_duplicate_options:
        errors.append(f"Choice tasks with duplicate options: {tasks_duplicate_options}")
    if tasks_bad_correct_in_choice:
        warnings.append(f"Choice tasks where correctAnswer not exact match in options: {tasks_bad_correct_in_choice}")

    multi_task_quests = {q: c for q, c in tasks_by_quest.items() if c > 1}
    print(f"  Quests with >1 task (TaskCompleted single-task completion hazard!): {len(multi_task_quests)}")
    for q, c in sorted(multi_task_quests.items()):
        tlist = [t["id"] for t in tasks if t.get("questId") == q]
        print(f"    {q}: {c} tasks -> {tlist}")

    print("\n=== 5. TEMPLATES.JSON VALIDATION (ComputeAnswer compatibility) ===")
    bad_formulas = []
    bad_placeholders = []
    for tpl in templates:
        tid = tpl.get("id", "<missing>")
        formula = str(tpl.get("formula", "")).strip()
        if formula not in VALID_FORMULAS:
            if str(tpl.get("correctAnswer", "")).strip():
                continue
            bad_formulas.append((tid, tpl.get("subject", ""), formula))
        for ctx in tpl.get("contexts") or []:
            for ph in PLACEHOLDER_RE.findall(ctx):
                if ph not in SUPPORTED_PLACEHOLDERS:
                    bad_placeholders.append((tid, ph, ctx[:60]))

    print(f"  Total templates: {len(templates)}")
    print(f"  Templates with formula NOT handled by TaskGenerator.ComputeAnswer(): {len(bad_formulas)}")
    for tid, subj, formula in bad_formulas:
        print(f"    [{subj}] {tid}: formula={formula!r}")
    if bad_formulas:
        errors.append(
            f"{len(bad_formulas)} templates have formulas not handled by TaskGenerator.ComputeAnswer() "
            f"(returns literal formula string as correctAnswer!)"
        )
    print(f"  Templates with unsupported placeholders in contexts: {len(bad_placeholders)}")
    if bad_placeholders:
        errors.append(f"Unsupported placeholders: {bad_placeholders}")

    print("\n=== 6. LORE.JSON VALIDATION ===")
    bad_urls = []
    http_urls = []
    empty_lore_text = []
    for card in lore_cards:
        cid = card.get("id", "<missing>")
        url = str(card.get("sourceUrl", "")).strip()
        if not check_url(url):
            bad_urls.append((cid, url))
        elif url.lower().startswith("http://"):
            http_urls.append((cid, url))
        if not str(card.get("historicalText", "")).strip():
            empty_lore_text.append(cid)
    print(f"  Invalid/empty sourceUrl: {len(bad_urls)}")
    print(f"  Insecure http:// sourceUrl: {len(http_urls)}")
    print(f"  Empty historicalText: {len(empty_lore_text)}")
    if bad_urls:
        errors.append(f"Invalid lore sourceUrls: {bad_urls}")
    if http_urls:
        warnings.append(f"Insecure http:// lore URLs: {http_urls}")
    if empty_lore_text:
        errors.append(f"Lore cards with empty historicalText: {empty_lore_text}")

    print("\n=== 7. QUESTS.JSON CROSS-REFERENCE & CHAIN CHECK ===")
    total_xp = sum(int(q.get("xpReward", 0)) for q in quests)
    print(f"  Total XP sum: {total_xp} (expected {EXPECTED_TOTAL_XP})")
    if total_xp != EXPECTED_TOTAL_XP:
        errors.append(f"Total XP mismatch: {total_xp} != {EXPECTED_TOTAL_XP}")

    missing_primary = []
    missing_reward_lore = []
    missing_bonus_lore = []
    missing_next = []
    referenced_lore = set()

    for q in quests:
        qid = q.get("id", "<missing>")
        pt = str(q.get("primaryTaskId", "")).strip()
        if pt and pt not in task_ids:
            missing_primary.append((qid, pt))
        rl = str(q.get("rewardLoreId", "")).strip()
        if rl:
            referenced_lore.add(rl)
            if rl not in lore_ids:
                missing_reward_lore.append((qid, rl))
        for bl in q.get("bonusLoreIds") or []:
            bl_s = str(bl).strip()
            if bl_s:
                referenced_lore.add(bl_s)
                if bl_s not in lore_ids:
                    missing_bonus_lore.append((qid, bl_s))
        nq = str(q.get("nextQuestId", "")).strip()
        if nq and nq not in quest_ids:
            missing_next.append((qid, nq))

    unreferenced_lore = sorted(lore_ids - referenced_lore)
    print(f"  Missing primaryTaskId refs: {len(missing_primary)}")
    print(f"  Missing rewardLoreId refs: {len(missing_reward_lore)}")
    print(f"  Missing bonusLoreIds refs: {len(missing_bonus_lore)}")
    print(f"  Missing nextQuestId refs: {len(missing_next)}")
    print(f"  Unreferenced lore cards: {len(unreferenced_lore)} -> {unreferenced_lore}")

    # Check quest chain reachability from Q-01
    q_map = {q["id"]: q for q in quests if "id" in q}
    visited = []
    cur = "Q-01"
    while cur and cur not in visited and cur in q_map:
        visited.append(cur)
        cur = str(q_map[cur].get("nextQuestId", "")).strip()
    unreachable = sorted(quest_ids - set(visited))
    print(f"  Chain reachable from Q-01: {len(visited)}/{len(quests)} (unreachable: {unreachable})")
    if unreachable:
        errors.append(f"Unreachable quests from Q-01: {unreachable}")
    if missing_primary:
        errors.append(f"Missing primaryTaskId refs: {missing_primary}")
    if missing_reward_lore:
        errors.append(f"Missing rewardLoreId refs: {missing_reward_lore}")
    if missing_bonus_lore:
        errors.append(f"Missing bonusLoreIds refs: {missing_bonus_lore}")
    if missing_next:
        errors.append(f"Missing nextQuestId refs: {missing_next}")

    print("\n=== 8. STRINGS_RU.CSV & AUDIO_SHOTLIST.CSV CHECK ===")
    short_loc_rows = [i + 2 for i, r in enumerate(loc_rows) if len(r) < 5]
    yo_1950 = []
    empty_loc_text = 0
    for i, r in enumerate(loc_rows):
        if len(r) >= 5:
            k, text = r[0].strip(), r[4]
            if not text.strip():
                empty_loc_text += 1
            if any(p in k for p in KNOWN_CHARACTER_LOC_PREFIXES) and ("ё" in text or "Ё" in text):
                yo_1950.append((i + 2, k, text[:60]))
    print(f"  strings_ru.csv header cols: {len(loc_header)}, short rows (<5 cols): {len(short_loc_rows)}, empty text_ru: {empty_loc_text}")
    print(f"  strings_ru.csv 1950 'ё'/'Ё' violations: {len(yo_1950)}")
    if short_loc_rows:
        errors.append(f"strings_ru.csv rows with <5 columns: {short_loc_rows[:10]}")
    if yo_1950:
        errors.append(f"1950 orthography 'ё' violations: {yo_1950[:10]}")

    short_audio_rows = [i + 2 for i, r in enumerate(audio_rows) if len(r) < 3]
    print(f"  audio_shotlist.csv header cols: {len(audio_header)}, short rows (<3 cols): {len(short_audio_rows)}")
    if short_audio_rows:
        errors.append(f"audio_shotlist.csv rows with <3 columns: {short_audio_rows[:10]}")

    # Check SFX/MUS references in C# against audio_shotlist.csv
    cs_dir = repo_root / "Assets" / "_Project" / "Scripts"
    audio_id_set = set(audio_ids)
    missing_audio_refs = []
    if cs_dir.is_dir():
        ref_re = re.compile(r'"((?:SFX|MUS)-\d+)"')
        for cs_file in sorted(cs_dir.rglob("*.cs")):
            content = cs_file.read_text(encoding="utf-8-sig", errors="replace")
            for m in ref_re.finditer(content):
                aid = m.group(1)
                if aid not in audio_id_set:
                    missing_audio_refs.append((str(cs_file.relative_to(repo_root)), aid))
    print(f"  C# SFX/MUS IDs missing from audio_shotlist.csv: {len(missing_audio_refs)}")
    if missing_audio_refs:
        errors.append(f"Missing audio IDs referenced in C#: {missing_audio_refs}")

    print("\n=== SUMMARY ===")
    print(f"  Errors: {len(errors)}")
    print(f"  Warnings: {len(warnings)}")
    for e in errors:
        print(f"  [ERROR] {e}")
    for w in warnings:
        print(f"  [WARN]  {w}")

    return 1 if errors else 0


if __name__ == "__main__":
    raise SystemExit(main())
