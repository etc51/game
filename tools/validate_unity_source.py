#!/usr/bin/env python3
"""REFERENCE_NOT_UNITY: статический анализ C# SOVEREIGN VECTOR без Unity.

Сканер не компилирует проект, не разрешает overloads и не доказывает runtime.
Проверяются лишь явно перечисленные синтаксические балансы и source-level связи.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import sys
from collections import Counter
from dataclasses import dataclass
from pathlib import Path
from typing import Any, Iterable

MARKER = "REFERENCE_NOT_UNITY"
MODE = "STATIC_SOURCE_ANALYSIS"
PAIRS = {"}": "{", ")": "(", "]": "["}
RESOURCE_EXTENSIONS = {
    ".asset", ".anim", ".bytes", ".controller", ".csv", ".cubemap", ".exr", ".fbx",
    ".hdr", ".jpeg", ".jpg", ".json", ".mat", ".mp3", ".obj", ".ogg", ".png",
    ".prefab", ".psd", ".shader", ".tga", ".txt", ".wav", ".xml",
}


@dataclass
class Literal:
    value: str
    line: int
    start: int
    end: int
    kind: str


@dataclass
class Source:
    path: Path
    relative: str
    text: str
    code: str
    masked: str
    literals: list[Literal]


def line_at(text: str, offset: int) -> int:
    return text.count("\n", 0, offset) + 1


def unescape_regular(raw: str) -> str:
    result: list[str] = []
    index = 0
    escapes = {"n": "\n", "r": "\r", "t": "\t", "0": "\0", "\\": "\\", '"': '"', "'": "'"}
    while index < len(raw):
        if raw[index] != "\\" or index + 1 >= len(raw):
            result.append(raw[index])
            index += 1
            continue
        nxt = raw[index + 1]
        result.append(escapes.get(nxt, nxt))
        index += 2
    return "".join(result)


def scan_csharp(text: str, relative: str) -> tuple[str, str, list[Literal], list[dict[str, Any]]]:
    """Маскирует комментарии/строки, сохраняя offsets и переводы строк.

    code сохраняет строковые литералы для regex связей; masked заменяет их
    пробелами для баланса скобок. Интерполированные строки обрабатываются как
    единый литерал: код внутри holes намеренно не анализируется.
    """
    chars = list(text)
    masked = list(text)
    literals: list[Literal] = []
    errors: list[dict[str, Any]] = []
    stack: list[tuple[str, int, int]] = []
    state = "normal"
    index = 0
    line = 1
    start = 0
    start_line = 1
    verbatim = False
    raw_quotes = 0

    def blank(position: int, keep_newline: bool = True) -> None:
        if not keep_newline or chars[position] != "\n":
            masked[position] = " "

    def error(code: str, message: str, at_line: int) -> None:
        errors.append({"marker": MARKER, "severity": "failure", "code": code, "file": relative, "line": at_line, "message": message})

    while index < len(text):
        char = text[index]
        nxt = text[index + 1] if index + 1 < len(text) else ""
        if char == "\n":
            line += 1
        if state == "normal":
            if char == "/" and nxt == "/":
                state = "line_comment"
                blank(index)
                if index + 1 < len(text):
                    blank(index + 1)
                index += 2
                continue
            if char == "/" and nxt == "*":
                state = "block_comment"
                start_line = line
                blank(index)
                if index + 1 < len(text):
                    blank(index + 1)
                index += 2
                continue
            # Префиксы обычных, verbatim, interpolated и raw strings.
            prefix_length = 0
            kind = "regular"
            is_verbatim = False
            if text.startswith('"""', index):
                prefix_length = 0
                kind = "raw"
                raw_quotes = 3
                while index + prefix_length + raw_quotes < len(text) and text[index + prefix_length + raw_quotes] == '"':
                    raw_quotes += 1
            else:
                cursor = index
                while cursor < len(text) and text[cursor] in "$@":
                    cursor += 1
                if cursor < len(text) and text[cursor] == '"' and cursor > index:
                    prefix_length = cursor - index
                    prefix = text[index:cursor]
                    is_verbatim = "@" in prefix
                    kind = "interpolated_verbatim" if "$" in prefix and is_verbatim else "interpolated" if "$" in prefix else "verbatim"
                elif char == '"':
                    kind = "regular"
                elif char == "'":
                    kind = "char"
                else:
                    prefix_length = -1
                if prefix_length >= 0:
                    start = index
                    start_line = line
                    if kind == "raw":
                        pass
                    state = "raw_string" if kind == "raw" else "char" if kind == "char" else "string"
                    verbatim = is_verbatim
                    delimiter = index + prefix_length
                    for position in range(index, min(delimiter + 1, len(text))):
                        blank(position)
                    index = delimiter + 1
                    continue
            if char in "{([":
                stack.append((char, line, index))
            elif char in "})]":
                if not stack or stack[-1][0] != PAIRS[char]:
                    error("delimiter_mismatch", f"Непарный закрывающий {char}", line)
                else:
                    stack.pop()
            index += 1
            continue
        if state == "line_comment":
            blank(index)
            if char == "\n":
                state = "normal"
            index += 1
            continue
        if state == "block_comment":
            blank(index)
            if char == "*" and nxt == "/":
                blank(index + 1)
                index += 2
                state = "normal"
                continue
            index += 1
            continue
        if state == "raw_string":
            blank(index)
            if text.startswith('"' * raw_quotes, index):
                end = index + raw_quotes
                for position in range(index, end):
                    blank(position)
                literals.append(Literal(text[start + 3:index], start_line, start, end, "raw"))
                index = end
                state = "normal"
                continue
            index += 1
            continue
        if state == "string":
            blank(index)
            if verbatim:
                if char == '"':
                    if nxt == '"':
                        blank(index + 1)
                        index += 2
                        continue
                    literals.append(Literal(text[start:index + 1], start_line, start, index + 1, kind))
                    # Удаляем кавычки/префикс из значения verbatim литерала.
                    opening = text.index('"', start)
                    literals[-1].value = text[opening + 1:index].replace('""', '"')
                    state = "normal"
                    index += 1
                    continue
                index += 1
                continue
            if char == "\\":
                blank(index)
                if index + 1 < len(text):
                    blank(index + 1)
                index += 2
                continue
            if char == '"':
                opening = text.index('"', start)
                literals.append(Literal(unescape_regular(text[opening + 1:index]), start_line, start, index + 1, kind))
                state = "normal"
                index += 1
                continue
            if char == "\n":
                error("unterminated_string", "Обычная строка не закрыта до перевода строки", start_line)
                state = "normal"
                index += 1
                continue
            index += 1
            continue
        if state == "char":
            blank(index)
            if char == "\\":
                if index + 1 < len(text):
                    blank(index + 1)
                index += 2
                continue
            if char == "'":
                state = "normal"
                index += 1
                continue
            if char == "\n":
                error("unterminated_char", "Символьный литерал не закрыт", start_line)
                state = "normal"
            index += 1
            continue
    if state == "block_comment":
        error("unterminated_comment", "Блочный комментарий не закрыт", start_line)
    elif state in {"string", "raw_string"}:
        error("unterminated_string", "Строковый литерал не закрыт", start_line)
    elif state == "char":
        error("unterminated_char", "Символьный литерал не закрыт", start_line)
    for opening, at_line, _ in stack:
        error("delimiter_unclosed", f"Не закрыт {opening}", at_line)
    return "".join(chars), "".join(masked), literals, errors


def unique_matches(code: str, pattern: str, group: int = 1) -> list[str]:
    return sorted({match.group(group) for match in re.finditer(pattern, code, re.MULTILINE)})


def class_fields(source: Source, class_name: str) -> set[str]:
    match = re.search(r"\bclass\s+" + re.escape(class_name) + r"\b", source.masked)
    if not match:
        return set()
    opening = source.masked.find("{", match.end())
    if opening < 0:
        return set()
    depth = 0
    end = len(source.masked)
    for index in range(opening, len(source.masked)):
        if source.masked[index] == "{":
            depth += 1
        elif source.masked[index] == "}":
            depth -= 1
            if depth == 0:
                end = index + 1
                break
    body = source.code[opening:end]
    fields = set(re.findall(r"\bpublic\s+(?:const\s+)?[\w<>,\[\]\.]+\s+(\w+)\s*(?:=|;|\{)", body))
    methods = set(re.findall(r"\bpublic\s+(?:static\s+)?[\w<>,\[\]\.]+\s+(\w+)\s*\(", body))
    return fields | methods


def method_names(sources: Iterable[Source], class_name: str) -> set[str]:
    result: set[str] = set()
    for source in sources:
        if not re.search(r"\bclass\s+" + re.escape(class_name) + r"\b", source.masked):
            continue
        result.update(re.findall(r"\bpublic\s+(?:static\s+)?[\w<>,\[\]\.]+\s+(\w+)\s*\(", source.code))
    return result


def finding(severity: str, code: str, message: str, file: str | None = None, line: int | None = None, **extra: Any) -> dict[str, Any]:
    item: dict[str, Any] = {"marker": MARKER, "mode": MODE, "severity": severity, "code": code, "message": message}
    if file is not None:
        item["file"] = file
    if line is not None:
        item["line"] = line
    item.update(extra)
    return item


def resource_index(resources_root: Path) -> tuple[dict[str, str], dict[str, list[str]]]:
    exact: dict[str, str] = {}
    without_extension: dict[str, list[str]] = {}
    if not resources_root.is_dir():
        return exact, without_extension
    for path in sorted(resources_root.rglob("*")):
        if not path.is_file():
            continue
        relative = path.relative_to(resources_root).as_posix()
        exact[relative.lower()] = relative
        without_extension.setdefault(str(Path(relative).with_suffix("")).replace("\\", "/").lower(), []).append(relative)
    return exact, without_extension


def write_json(path: Path, value: Any) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False) + "\n", encoding="utf-8", newline="\n")


def main() -> int:
    script = Path(__file__).resolve()
    game_root = script.parents[1]
    parser = argparse.ArgumentParser(description="REFERENCE_NOT_UNITY: статически проверить C# без Unity")
    parser.add_argument("--assets", type=Path, default=game_root / "SovereignVector" / "Assets")
    parser.add_argument("--output", type=Path, default=game_root / "QA" / "unity-source-static-report.json")
    parser.add_argument("--legacy-input", choices=("warning", "failure"), default="warning")
    args = parser.parse_args()
    try:
        assets = args.assets.resolve()
        if not assets.is_dir():
            raise ValueError(f"Assets не найден: {assets}")
        sources: list[Source] = []
        findings: list[dict[str, Any]] = []
        files_meta = []
        for path in sorted(assets.rglob("*.cs")):
            relative = path.relative_to(assets).as_posix()
            raw = path.read_bytes()
            text = raw.decode("utf-8-sig")
            code, masked, literals, errors = scan_csharp(text, relative)
            sources.append(Source(path, relative, text, code, masked, literals))
            findings.extend(errors)
            files_meta.append({"path": relative, "sha256": hashlib.sha256(raw).hexdigest(), "lines": text.count("\n") + 1, "bytes": len(raw)})
        by_name = {source.path.name: source for source in sources}
        all_code = "\n".join(source.code for source in sources)

        # Legacy input отделён от UnityEngine.InputSystem.
        legacy_input = []
        for source in sources:
            for match in re.finditer(r"\bUnityEngine\.Input\s*\.\s*Get|\bInput\s*\.\s*Get(?:Key|KeyDown|KeyUp|Axis|AxisRaw|Mouse|Button)|\bvoid\s+OnGUI\s*\(", source.code):
                severity = args.legacy_input
                item = finding(severity, "legacy_input", match.group(0), source.relative, line_at(source.text, match.start()))
                findings.append(item)
                legacy_input.append(item)

        # Resources.Load<T>("path") и LoadAsync: значения берутся из литералов,
        # а sanitized prefix исключает совпадения внутри комментариев.
        exact_resources, extensionless_resources = resource_index(assets / "Resources")
        resource_checks = []
        for source in sources:
            for literal in source.literals:
                prefix = source.masked[max(0, literal.start - 160):literal.start]
                match = re.search(r"Resources\s*\.\s*Load(?:Async)?(?:\s*<[^()<>]+>)?\s*\(\s*$", prefix)
                if not match:
                    continue
                key = literal.value.replace("\\", "/").strip("/")
                normalized = key.lower()
                suffix = source.masked[literal.end:literal.end + 40]
                dynamic = bool(re.match(r"\s*\+", suffix))
                candidates: list[str] = []
                if dynamic:
                    candidates = [matches[0] for base, matches in sorted(extensionless_resources.items()) if base.startswith(normalized) and matches]
                elif Path(key).suffix:
                    if normalized in exact_resources:
                        candidates = [exact_resources[normalized]]
                else:
                    candidates = extensionless_resources.get(normalized, [])
                    candidates = [item for item in candidates if Path(item).suffix.lower() in RESOURCE_EXTENSIONS]
                ok = bool(candidates)
                check = {"resource": key, "file": source.relative, "line": literal.line, "kind": "dynamic_prefix" if dynamic else "static", "exists": ok if not dynamic else None, "prefix_matches": candidates if dynamic else [], "matches": [] if dynamic else candidates}
                resource_checks.append(check)
                if dynamic:
                    continue
                if not ok:
                    findings.append(finding("failure", "missing_resource", f"Resources.Load не находит {key!r} под Assets/Resources", source.relative, literal.line, resource=key))
                elif len(candidates) > 1:
                    findings.append(finding("warning", "ambiguous_resource_extension", f"Для {key!r} найдено несколько файлов: {candidates}", source.relative, literal.line, resource=key))

        event_catalog = by_name.get("EventCatalog.cs")
        action_catalog = by_name.get("ActionCatalog.cs")
        country_catalog = by_name.get("CountryCatalog.cs")
        engine_sources = [source for source in sources if source.path.name.startswith("CampaignEngine") and source.path.suffix == ".cs"]
        game_app = by_name.get("GameApp.cs")
        core_dto = by_name.get("CoreDTO.cs")
        tests = by_name.get("CoreSelfTests.cs")
        for required, source in (("EventCatalog.cs", event_catalog), ("ActionCatalog.cs", action_catalog), ("CountryCatalog.cs", country_catalog), ("GameApp.cs", game_app), ("CoreDTO.cs", core_dto), ("CoreSelfTests.cs", tests)):
            if source is None:
                findings.append(finding("failure", "required_source_missing", f"Не найден {required}"))
        if not engine_sources:
            findings.append(finding("failure", "required_source_missing", "Не найдены CampaignEngine*.cs"))

        event_definitions: set[str] = set()
        event_references: list[dict[str, Any]] = []
        choice_ids: set[str] = set()
        economic_ids: set[str] = set()
        coalition_ids: set[str] = set()
        supported_countries: set[str] = set()
        effect_targets: set[str] = set()
        relation_targets: list[dict[str, Any]] = []
        if event_catalog:
            event_definitions.update(unique_matches(event_catalog.code, r"\b(?:EventDefinition|CountryEvent)\s*\(\s*\"([^\"]+)\""))
            choice_ids.update(unique_matches(event_catalog.code, r"\bChoice\s*\(\s*\"([^\"]+)\""))
            for source in [event_catalog] + engine_sources:
                for match in re.finditer(r"\b(?:Event|QueueEvent)\s*\(\s*\"([^\"]+)\"", source.code):
                    event_references.append({"event_id": match.group(1), "file": source.relative, "line": line_at(source.text, match.start())})
                effect_targets.update(unique_matches(source.code, r"\b(?:Fixed|Range)\s*\(\s*\"([^\"]+)\""))
                effect_targets.update(unique_matches(source.code, r"\bTarget\s*=\s*\"([^\"]+)\""))
                for match in re.finditer(r"\bRelation\s*\(\s*\"([A-Z]{3})\"", source.code):
                    relation_targets.append({"country": match.group(1), "file": source.relative, "line": line_at(source.text, match.start())})
        if action_catalog:
            economic_ids.update(unique_matches(action_catalog.code, r"\bId\s*=\s*\"([a-z][a-z0-9_]*)\""))
            coalition_ids.update(unique_matches(action_catalog.code, r"\bCoalition\s*\(\s*\"([^\"]+)\""))
            effect_targets.update(unique_matches(action_catalog.code, r"\b(?:Fixed|Range)\s*\(\s*\"([^\"]+)\""))
        if country_catalog:
            supported_countries.update(unique_matches(country_catalog.code, r"\bDefinition\s*\(\s*\"([A-Z]{3})\""))
        coalition_references = []
        for source in sources:
            if source == action_catalog:
                continue
            for match in re.finditer(r"\bCoalition\s*\(\s*\"([^\"]+)\"", source.code):
                coalition_references.append({"coalition_id": match.group(1), "file": source.relative, "line": line_at(source.text, match.start())})
        for reference in event_references:
            if reference["event_id"] not in event_definitions:
                findings.append(finding("failure", "unknown_event_reference", f"Неизвестное событие {reference['event_id']}", reference["file"], reference["line"], **reference))
        for reference in coalition_references:
            if reference["coalition_id"] not in coalition_ids:
                findings.append(finding("failure", "unknown_coalition_reference", f"Неизвестная коалиция {reference['coalition_id']}", reference["file"], reference["line"], **reference))
        for reference in relation_targets:
            if reference["country"] not in supported_countries:
                findings.append(finding("failure", "unknown_relation_country", f"Неизвестная страна {reference['country']}", reference["file"], reference["line"], **reference))

        allowed_targets = set()
        for source in engine_sources:
            allowed_targets.update(unique_matches(source.code, r"\bcase\s+\"((?:country|run)\.[^\"]+)\""))
        for target in sorted(effect_targets):
            if target.startswith(("country.", "run.")) and target not in allowed_targets:
                findings.append(finding("failure", "unknown_effect_target", f"Цель {target!r} отсутствует в API CampaignEngine", target=target))

        game_routes = {"route_action_ids": [], "core_choice_literals": [], "economic_choice_literals": [], "diplomacy_choice_ids": [], "space_choice_ids": []}
        if game_app:
            route_match = re.search(r"private\s+void\s+RouteAction\s*\([^)]*\)(.*?)(?=\n\s*private\s+void\s+StartCountry\s*\()", game_app.code, re.DOTALL)
            if route_match:
                game_routes["route_action_ids"] = unique_matches(route_match.group(1), r"\bcase\s+\"([^\"]+)\"")
            game_routes["core_choice_literals"] = unique_matches(game_app.code, r"\bApplyChoice\s*\(\s*\"([^\"]+)\"")
            game_routes["economic_choice_literals"] = unique_matches(game_app.code, r"\bPerformEconomicAction\s*\(\s*\"([^\"]+)\"")
            game_routes["diplomacy_choice_ids"] = unique_matches(game_app.code, r"\bchoiceId\s*==\s*\"((?:negotiate|trade_on|trade_off))\"")
            game_routes["space_choice_ids"] = unique_matches(game_app.code, r"\bchoiceId\s*==\s*\"((?:launch|space))\"")
            for cid in game_routes["core_choice_literals"]:
                if cid not in choice_ids:
                    findings.append(finding("failure", "unknown_core_choice_route", f"GameApp направляет неизвестный Core choice {cid}", game_app.relative, choice_id=cid))
            for aid in game_routes["economic_choice_literals"]:
                if aid not in economic_ids:
                    findings.append(finding("failure", "unknown_economic_choice_route", f"GameApp направляет неизвестное economic action {aid}", game_app.relative, action_id=aid))

        required_api = (
            "StartNew", "ApplyChoice", "AdvanceMonth", "PerformEconomicAction", "Negotiate",
            "SetTradeRestriction", "LaunchLunarMission", "CanLaunchLunarMission",
            "GetLunarMissionPreview", "Save", "Load", "GetChoiceUnavailableReason",
            "TryGetCurrentEvent", "GetEconomicActions", "CanAfford",
        )
        engine_methods = method_names(engine_sources, "CampaignEngine")
        api_checks = []
        for name in required_api:
            declared = name in engine_methods
            called = bool(game_app and re.search(r"\bengine\s*\.\s*" + re.escape(name) + r"\s*\(", game_app.masked))
            api_checks.append({"member": name, "declared": declared, "called_by_GameApp": called})
            if not declared:
                findings.append(finding("failure", "missing_engine_api", f"CampaignEngine не объявляет {name}"))
            if game_app and not called:
                findings.append(finding("warning", "api_not_called_by_GameApp", f"GameApp не вызывает {name}; это не обязательно дефект"))
        game_engine_calls = unique_matches(game_app.masked, r"\bengine\s*\.\s*(\w+)\s*\(") if game_app else []
        for name in game_engine_calls:
            if name not in engine_methods:
                findings.append(finding("failure", "unknown_engine_call", f"GameApp вызывает необъявленный CampaignEngine.{name}", game_app.relative, method=name))
            if name not in required_api:
                api_checks.append({"member": name, "declared": name in engine_methods, "called_by_GameApp": True})

        dto_checks = []
        if game_app and core_dto:
            class_variables = {
                "state": "CampaignState", "player": "CountryState", "target": "CountryState",
                "country": "CountryState", "current": "EventDefinition", "choice": "ChoiceDefinition",
                # 'action' is deliberately not inferred globally: Economy uses ActionDefinition while
                # International uses AvailableActionDto in a different method with the same local name.
                "preview": "MissionResult", "goal": "GoalResult",
                "entry": "LogEntry",
                # 'operation' также не выводится глобально: Core и Intelligence используют
                # одно имя локальной переменной с разными DTO. Ниже тип определяется
                # по ближайшему предшествующему объявлению OperationState/IntelOperation.
            }
            fields_cache: dict[str, set[str]] = {}
            for variable, class_name in class_variables.items():
                fields = fields_cache.setdefault(class_name, class_fields(core_dto, class_name))
                for match in re.finditer(r"(?<![\w.])" + variable + r"\s*\.\s*(\w+)", game_app.masked):
                    member = match.group(1)
                    if member in {"GetPlayer", "GetCountry", "GetRelation", "HasTradeRestriction", "CompletedGoalCount", "SetNightMode"}:
                        continue
                    check = {"expression": f"{variable}.{member}", "expected_class": class_name, "exists": member in fields, "file": game_app.relative, "line": line_at(game_app.text, match.start())}
                    dto_checks.append(check)
                    if not fields:
                        findings.append(finding("failure", "missing_dto_class", f"Не удалось извлечь поля {class_name}", game_app.relative, check["line"]))
                    elif member not in fields:
                        findings.append(finding("failure", "unknown_dto_member", f"{class_name} не содержит поле {member}", game_app.relative, check["line"], expression=check["expression"]))

            # Локальная типизация одноимённых operation: параметр OnOperationStarted
            # относится к Core, а переменная ShowIntelligence — к Intelligence.
            # Использование вне известного объявления остаётся failure, а не пропускается.
            intelligence_dto = by_name.get("IntelligenceDTO.cs")
            operation_declarations = list(re.finditer(r"\b(OperationState|IntelOperation)\s+operation\b", game_app.masked))
            for match in re.finditer(r"(?<![\w.])operation\s*\.\s*(\w+)", game_app.masked):
                declaration = None
                for candidate in operation_declarations:
                    if candidate.start() < match.start():
                        declaration = candidate
                    else:
                        break
                member = match.group(1)
                line = line_at(game_app.text, match.start())
                if declaration is None:
                    findings.append(finding("failure", "untyped_dto_variable", "operation используется без предшествующего объявления OperationState/IntelOperation", game_app.relative, line, expression="operation." + member))
                    continue
                class_name = declaration.group(1)
                dto_source = core_dto if class_name == "OperationState" else intelligence_dto
                fields = class_fields(dto_source, class_name) if dto_source else set()
                check = {"expression": "operation." + member, "expected_class": class_name, "exists": member in fields, "file": game_app.relative, "line": line}
                dto_checks.append(check)
                if not fields:
                    findings.append(finding("failure", "missing_dto_class", f"Не удалось извлечь поля {class_name}", game_app.relative, line))
                elif member not in fields:
                    findings.append(finding("failure", "unknown_dto_member", f"{class_name} не содержит член {member}", game_app.relative, line, expression=check["expression"]))

            state_fields = class_fields(core_dto, "CampaignState")
            for match in re.finditer(r"\bengine\s*\.\s*State\s*\.\s*(\w+)", game_app.masked):
                member = match.group(1)
                if member in {"GetPlayer", "GetCountry", "CompletedGoalCount"}:
                    continue
                if member not in state_fields:
                    findings.append(finding("failure", "unknown_dto_member", f"CampaignState не содержит поле {member}", game_app.relative, line_at(game_app.text, match.start()), expression=f"engine.State.{member}"))

        test_methods = []
        uncalled_tests = []
        if tests:
            declared = re.findall(r"\bpublic\s+static\s+void\s+(\w+)\s*\(", tests.code)
            run_all = re.search(r"public\s+static\s+void\s+RunAll\s*\(\s*\)(.*?)(?=\n\s*public\s+static\s+void|\Z)", tests.code, re.DOTALL)
            calls = set(re.findall(r"\b(\w+)\s*\(\s*\)\s*;", run_all.group(1) if run_all else ""))
            for name in declared:
                called = name == "RunAll" or name in calls
                test_methods.append({"name": name, "called_from_RunAll": called})
                if not called:
                    uncalled_tests.append(name)
                    findings.append(finding("warning", "self_test_not_called", f"CoreSelfTests.{name} не вызван из RunAll", tests.relative))

        counts = Counter(item["severity"] for item in findings)
        report = {
            "marker": MARKER, "mode": MODE,
            "disclaimer": "Только статический source-level анализ. C# не компилировался; Unity Editor/player не запускались. Regex и scanner не заменяют компилятор, overload resolution, semantic analysis или runtime tests.",
            "status": "FAIL" if counts["failure"] else "PASS_WITH_WARNINGS" if counts["warning"] else "PASS",
            "assets_root": str(assets), "files": files_meta,
            "summary": {"cs_files": len(sources), "lines": sum(item["lines"] for item in files_meta), "failures": counts["failure"], "warnings": counts["warning"], "resources_checked": len(resource_checks), "event_definitions": len(event_definitions), "core_choice_ids": len(choice_ids), "economic_action_ids": len(economic_ids), "coalition_ids": len(coalition_ids), "api_members_checked": len(api_checks), "dto_member_usages_checked": len(dto_checks), "self_tests_declared": len(test_methods)},
            "configuration": {"legacy_input_severity": args.legacy_input, "resource_extensions": sorted(RESOURCE_EXTENSIONS), "interpolated_string_policy": "holes не анализируются; литерал обрабатывается целиком", "scope": "delimiter/state-machine, Resources.Load, source IDs, явные GameApp↔Core API/DTO связи"},
            "resource_checks": resource_checks,
            "identifiers": {"event_definitions": sorted(event_definitions), "event_references": event_references, "core_choice_ids": sorted(choice_ids), "economic_action_ids": sorted(economic_ids), "coalition_ids": sorted(coalition_ids), "coalition_references": coalition_references, "supported_countries": sorted(supported_countries), "effect_targets": sorted(effect_targets), "allowed_effect_targets": sorted(allowed_targets), "game_routes": game_routes},
            "api_checks": api_checks, "dto_checks": dto_checks,
            "core_self_tests": {"methods": test_methods, "uncalled": uncalled_tests, "note": "Наличие и вызов метода не означает прохождение теста; фактический C# не выполнялся."},
            "findings": findings,
        }
        write_json(args.output, report)
        print(f"{MARKER} {MODE}: {len(sources)} C# файлов; failures {counts['failure']}; warnings {counts['warning']}.")
        print(f"Итог: {report['status']}. Отчёт: {args.output.resolve()}")
        return 1 if counts["failure"] else 0
    except (OSError, UnicodeError, ValueError, TypeError, re.error) as exc:
        print(f"HARNESS ERROR ({MARKER} {MODE}): {type(exc).__name__}: {exc}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
