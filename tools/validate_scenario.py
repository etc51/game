#!/usr/bin/env python3
"""Проверка draft-контента SOVEREIGN VECTOR без Unity и сторонних обязательных зависимостей.

Draft-расширения исходной схемы: timing.total_months, acts[*].months,
countries[*].gameplayOnly и run_variables[*].gameplayOnly. Для проверки через
jsonschema они удаляются из временной копии; исходные файлы не изменяются.
"""
from __future__ import annotations

import argparse
import copy
import json
import math
import re
import sys
from pathlib import Path
from typing import Any

CODES = {"RUS", "USA", "CHN", "IND", "DEU", "FRA", "BRA", "JPN"}
STATS = ("treasury", "legitimacy", "cohesion", "industry", "energy", "research", "defense", "influence")
EXPECTED_INITIAL = {
    "RUS": (55, 55, 60, 58, 72, 52, 68, 48),
    "USA": (65, 55, 52, 70, 65, 72, 72, 70),
    "CHN": (68, 58, 65, 78, 62, 68, 66, 58),
    "IND": (52, 62, 58, 55, 52, 58, 48, 55),
    "DEU": (60, 58, 56, 70, 48, 64, 45, 62),
    "FRA": (58, 54, 55, 64, 60, 64, 62, 60),
    "BRA": (48, 60, 57, 50, 65, 46, 42, 50),
    "JPN": (62, 60, 62, 72, 46, 74, 50, 60),
}
EXPECTED_RUN = {"run.global_tension": 20, "run.ai_race": 10, "run.lunar_readiness": 10}
PHASES = (
    "onboarding", "internal_crisis", "budget_election", "trade_war",
    "diplomacy", "military_incident", "ai_race", "lunar_finale",
)
ID_RE = re.compile(r"^[a-z][a-z0-9_]*$")
FLAG_RE = re.compile(r"^flags\.[a-z][a-z0-9_.]*$")
PATH_RE = re.compile(r"^(country|run)\.[a-z][a-z0-9_]*$")
ROOT_KEYS = {
    "schema_version", "scenario_id", "scenario_title", "alternate_history",
    "default_locale", "supported_locales", "timing", "country_stats",
    "run_variables", "countries", "acts", "events", "coalitions", "endings",
    "content_budget",
}
TEXT_KEYS = {
    "name", "title", "body", "disclaimer", "fantasy", "text", "summary",
    "risk_text", "result_text", "trade_role", "military_approach", "ai_approach",
    "intro", "internal", "budget", "trade", "diplomacy", "military", "ai",
    "moon", "victory", "defeat", "formation", "demand", "exit",
}


def reject_duplicate_keys(pairs: list[tuple[str, Any]]) -> dict[str, Any]:
    result: dict[str, Any] = {}
    for key, value in pairs:
        if key in result:
            raise ValueError(f"повторный ключ JSON: {key}")
        result[key] = value
    return result


def is_number(value: Any) -> bool:
    return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(value)


class ScenarioValidator:
    def __init__(self, data: dict[str, Any]) -> None:
        self.data = data
        self.errors: list[str] = []
        self.events = {e.get("id"): e for e in data.get("events", []) if isinstance(e, dict)}
        self.acts = {a.get("id"): a for a in data.get("acts", []) if isinstance(a, dict)}
        self.coalitions = {c.get("id"): c for c in data.get("coalitions", []) if isinstance(c, dict)}
        self.endings = {e.get("id"): e for e in data.get("endings", []) if isinstance(e, dict)}
        self.choices: dict[str, tuple[str, dict[str, Any]]] = {}
        self.objectives: set[str] = set()
        self.variable_ranges: dict[str, tuple[float, float]] = {}
        for definition in data.get("country_stats", []) + data.get("run_variables", []):
            if isinstance(definition, dict) and "path" in definition:
                self.variable_ranges[definition["path"]] = (definition.get("minimum", 0), definition.get("maximum", 100))
        for country in data.get("countries", {}).values():
            for objective in country.get("starting_objectives", []):
                self.objectives.add(objective.get("id"))
        for event in data.get("events", []):
            for choice in event.get("choices", []):
                choice_id = choice.get("id")
                if choice_id in self.choices:
                    self.error(f"дублируется choice id: {choice_id}")
                self.choices[choice_id] = (event.get("id", ""), choice)

    def error(self, message: str) -> None:
        self.errors.append(message)

    def check_id(self, value: Any, context: str) -> None:
        if not isinstance(value, str) or not ID_RE.fullmatch(value) or len(value) > 96:
            self.error(f"{context}: ожидался стабильный id snake_case, получено {value!r}")

    def check_localized(self, value: Any, context: str) -> None:
        if not isinstance(value, dict) or not isinstance(value.get("ru-RU"), str) or not value["ru-RU"].strip():
            self.error(f"{context}: отсутствует непустой текст ru-RU")

    def walk_text(self, node: Any, path: str = "$") -> int:
        count = 0
        if isinstance(node, dict):
            if "ru-RU" in node:
                count += 1
                if not isinstance(node["ru-RU"], str) or not node["ru-RU"].strip():
                    self.error(f"{path}: пустой ru-RU")
            for key, value in node.items():
                child = f"{path}.{key}"
                if key in TEXT_KEYS:
                    self.check_localized(value, child)
                count += self.walk_text(value, child)
        elif isinstance(node, list):
            for index, value in enumerate(node):
                count += self.walk_text(value, f"{path}[{index}]")
        return count

    def check_country_ref(self, value: Any, context: str) -> None:
        if value != "self" and value not in CODES:
            self.error(f"{context}: неизвестная страна {value!r}")

    def check_operand(self, value: Any, context: str) -> None:
        if not isinstance(value, dict):
            self.error(f"{context}: operand должен быть объектом")
        elif set(value) == {"path"}:
            if not isinstance(value["path"], str) or not PATH_RE.fullmatch(value["path"]):
                self.error(f"{context}: неверный путь {value['path']!r}")
            elif value["path"] not in self.variable_ranges:
                self.error(f"{context}: неизвестная переменная {value['path']}")
        elif set(value) == {"value"}:
            if not isinstance(value["value"], (str, int, float, bool)):
                self.error(f"{context}: недопустимый литерал")
        else:
            self.error(f"{context}: operand должен содержать только path или только value")

    def check_condition(self, condition: Any, context: str) -> None:
        if not isinstance(condition, dict):
            self.error(f"{context}: условие должно быть объектом")
            return
        kind = condition.get("kind")
        if kind in {"all", "any"}:
            children = condition.get("conditions")
            if not isinstance(children, list) or not children:
                self.error(f"{context}: {kind} требует непустой conditions")
            else:
                for index, child in enumerate(children):
                    self.check_condition(child, f"{context}.conditions[{index}]")
        elif kind == "not":
            self.check_condition(condition.get("condition"), context + ".condition")
        elif kind == "compare":
            if condition.get("operator") not in {"==", "!=", ">", ">=", "<", "<="}:
                self.error(f"{context}: неверный оператор")
            self.check_operand(condition.get("left"), context + ".left")
            self.check_operand(condition.get("right"), context + ".right")
        elif kind == "flag":
            if not isinstance(condition.get("path"), str) or not FLAG_RE.fullmatch(condition["path"]):
                self.error(f"{context}: неверный flag path")
            if not isinstance(condition.get("equals"), bool):
                self.error(f"{context}: equals должен быть boolean")
        elif kind == "country":
            countries = condition.get("countries")
            if condition.get("operator") not in {"in", "not_in"} or not isinstance(countries, list) or not countries:
                self.error(f"{context}: неверное country-условие")
            elif set(countries) - CODES or len(countries) != len(set(countries)):
                self.error(f"{context}: неизвестные или повторные страны")
        elif kind == "relation":
            self.check_country_ref(condition.get("country_a"), context + ".country_a")
            self.check_country_ref(condition.get("country_b"), context + ".country_b")
            if not is_number(condition.get("value")) or not -100 <= condition["value"] <= 100:
                self.error(f"{context}: relation value вне −100…100")
        elif kind == "coalition":
            if condition.get("coalition_id") not in self.coalitions:
                self.error(f"{context}: неизвестная коалиция {condition.get('coalition_id')}")
            if condition.get("test") == "member_count_at_least" and not 2 <= condition.get("value", 0) <= 8:
                self.error(f"{context}: неверный размер коалиции")
        elif kind == "event":
            event_id = condition.get("event_id")
            if event_id not in self.events:
                self.error(f"{context}: неизвестное событие {event_id}")
            choice_id = condition.get("choice_id")
            if choice_id is not None and (choice_id not in self.choices or self.choices[choice_id][0] != event_id):
                self.error(f"{context}: choice {choice_id} не принадлежит {event_id}")
            if condition.get("test") == "choice_selected" and choice_id is None:
                self.error(f"{context}: choice_selected требует choice_id")
        elif kind == "objective":
            ids = condition.get("objective_ids")
            if not isinstance(ids, list) or not ids or set(ids) - self.objectives:
                self.error(f"{context}: неизвестные objective ids")
            if condition.get("test") == "min_completed" and not 1 <= condition.get("min_completed", 0) <= 3:
                self.error(f"{context}: неверный min_completed")
        else:
            self.error(f"{context}: неизвестный kind условия {kind!r}")

    def check_numeric(self, value: Any, context: str) -> None:
        if is_number(value):
            return
        if not isinstance(value, dict):
            self.error(f"{context}: ожидалось число или uncertainty")
            return
        low, high = value.get("min"), value.get("max")
        if not is_number(low) or not is_number(high) or low > high:
            self.error(f"{context}: требуется min <= max")
            return
        distribution = value.get("distribution")
        if distribution not in {"uniform", "triangular"}:
            self.error(f"{context}: неверное distribution")
        if distribution == "triangular" and (not is_number(value.get("mode")) or not low <= value["mode"] <= high):
            self.error(f"{context}: triangular mode вне диапазона")
        if value.get("visibility") not in {"range", "range_with_risk"}:
            self.error(f"{context}: неверная visibility")
        if value.get("reveal") not in {"commit", "resolution", "act_end"}:
            self.error(f"{context}: неверный reveal")
        if not is_number(value.get("round_to")) or value["round_to"] <= 0:
            self.error(f"{context}: round_to должен быть > 0")

    def check_effect(self, effect: Any, context: str, source_act: str | None = None) -> None:
        if not isinstance(effect, dict):
            self.error(f"{context}: эффект должен быть объектом")
            return
        kind = effect.get("kind")
        if kind == "variable":
            target = effect.get("target")
            if target not in self.variable_ranges:
                self.error(f"{context}: неизвестная переменная {target}")
            if effect.get("operation") not in {"add", "set", "multiply"}:
                self.error(f"{context}: неверная variable operation")
            self.check_numeric(effect.get("value"), context + ".value")
            if effect.get("operation") == "set" and is_number(effect.get("value")) and target in self.variable_ranges:
                low, high = self.variable_ranges[target]
                if not low <= effect["value"] <= high:
                    self.error(f"{context}: set вне диапазона {low}…{high}")
            if effect.get("clamp") is not True:
                self.error(f"{context}: variable effect должен явно включать clamp")
        elif kind == "flag":
            if not isinstance(effect.get("path"), str) or not FLAG_RE.fullmatch(effect["path"]):
                self.error(f"{context}: неверный flag path")
            if effect.get("operation") not in {"set", "clear"}:
                self.error(f"{context}: неверная flag operation")
        elif kind == "relation":
            self.check_country_ref(effect.get("country_a"), context + ".country_a")
            self.check_country_ref(effect.get("country_b"), context + ".country_b")
            self.check_numeric(effect.get("value"), context + ".value")
        elif kind in {"schedule", "cancel_event"}:
            event_id = effect.get("event_id")
            if event_id not in self.events:
                self.error(f"{context}: неизвестная ссылка на событие {event_id}")
            if kind == "schedule":
                delay = effect.get("delay_acts")
                if not isinstance(delay, int) or isinstance(delay, bool) or not 0 <= delay <= 3:
                    self.error(f"{context}: delay_acts вне 0…3")
                if "when" in effect:
                    self.check_condition(effect["when"], context + ".when")
                if source_act is not None and event_id in self.events and isinstance(delay, int):
                    source_order = self.acts[source_act]["order"]
                    target = self.events[event_id]
                    target_order = self.acts[target["act_id"]]["order"]
                    if target_order != source_order + delay:
                        self.error(f"{context}: акт цели {target_order} != акт источника {source_order} + delay {delay}")
                    if target.get("trigger", {}).get("on") != "scheduled":
                        self.error(f"{context}: цель {event_id} не имеет trigger scheduled")
        elif kind == "objective":
            if effect.get("objective_id") not in self.objectives:
                self.error(f"{context}: неизвестная цель {effect.get('objective_id')}")
            if effect.get("status") not in {"completed", "failed", "active"}:
                self.error(f"{context}: неверный objective status")
        elif kind == "log":
            self.check_localized(effect.get("text"), context + ".text")
            if effect.get("tone") not in {"neutral", "positive", "warning", "critical"}:
                self.error(f"{context}: неверный tone")
        else:
            self.error(f"{context}: неизвестный kind эффекта {kind!r}")

    def run(self) -> dict[str, int]:
        missing = ROOT_KEYS - set(self.data)
        if missing:
            self.error("отсутствуют корневые поля: " + ", ".join(sorted(missing)))
        self.check_id(self.data.get("scenario_id"), "scenario_id")
        if self.data.get("default_locale") != "ru-RU" or self.data.get("supported_locales") != ["ru-RU"]:
            self.error("вертикальный срез должен явно поддерживать только ru-RU")
        alternate = self.data.get("alternate_history", {})
        if alternate.get("enabled") is not True or alternate.get("no_real_persons") is not True:
            self.error("alternate_history.enabled и no_real_persons должны быть true")

        timing = self.data.get("timing", {})
        if timing.get("total_months") != 24:
            self.error("timing.total_months должен быть 24")
        if timing.get("hard_timer") is not False:
            self.error("hard_timer должен быть false")
        if not 90 <= timing.get("minimum_minutes", 0) <= timing.get("target_minutes", 0) <= timing.get("maximum_minutes", 0) <= 150:
            self.error("неверный общий бюджет минут")

        stat_defs = self.data.get("country_stats", [])
        if len(stat_defs) != 8 or {d.get("path") for d in stat_defs} != {"country." + s for s in STATS}:
            self.error("country_stats должен содержать ровно 8 заданных показателей")
        for definition in stat_defs + self.data.get("run_variables", []):
            path = definition.get("path", "?")
            low, high, initial = definition.get("minimum"), definition.get("maximum"), definition.get("initial")
            if not is_number(low) or not is_number(high) or not is_number(initial) or not low <= initial <= high:
                self.error(f"{path}: initial или диапазон некорректны")
            if path.startswith("country.") and (low, high) != (0, 100):
                self.error(f"{path}: диапазон страны должен быть 0…100")
        for run in self.data.get("run_variables", []):
            if run.get("gameplayOnly") is not True:
                self.error(f"{run.get('path')}: отсутствует gameplayOnly=true")
            if EXPECTED_RUN.get(run.get("path")) != run.get("initial"):
                self.error(f"{run.get('path')}: старт не совпадает с scenarios.md")

        countries = self.data.get("countries", {})
        if set(countries) != CODES or len(countries) != 8:
            self.error("countries должен содержать ровно RUS, USA, CHN, IND, DEU, FRA, BRA, JPN")
        for code, country in countries.items():
            context = f"countries.{code}"
            if country.get("code") != code or country.get("gameplayOnly") is not True:
                self.error(f"{context}: code или gameplayOnly неверен")
            initial = country.get("initial_state", {})
            if set(initial) != set(STATS):
                self.error(f"{context}: неверный набор initial_state")
            expected = dict(zip(STATS, EXPECTED_INITIAL[code]))
            for stat, value in initial.items():
                if not is_number(value) or not 0 <= value <= 100:
                    self.error(f"{context}.{stat}: вне 0…100")
                if value != expected.get(stat):
                    self.error(f"{context}.{stat}: {value} != scenarios.md {expected.get(stat)}")
            for other, value in country.get("initial_relations", {}).items():
                if other not in CODES or other == code or not is_number(value) or not -100 <= value <= 100:
                    self.error(f"{context}.initial_relations: неверная запись {other}")
            objectives = country.get("starting_objectives", [])
            if len(objectives) != 3 or len({o.get("id") for o in objectives}) != 3:
                self.error(f"{context}: требуется ровно 3 уникальные цели")
            for objective in objectives:
                self.check_id(objective.get("id"), context + ".objective")
                self.check_condition(objective.get("target"), context + "." + str(objective.get("id")) + ".target")
                for group in ("reward", "failure_effects"):
                    for index, effect in enumerate(objective.get(group, [])):
                        self.check_effect(effect, f"{context}.{group}[{index}]")
            for field in ("crisis_event_id", "mandate_event_id"):
                if country.get(field) not in self.events:
                    self.error(f"{context}: битая ссылка {field}")
            for choice_id in country.get("signature_choice_ids", []):
                if choice_id not in self.choices:
                    self.error(f"{context}: неизвестный signature choice {choice_id}")
            if len(country.get("signature_choice_ids", [])) < 3:
                self.error(f"{context}: меньше трёх signature choices")
            for group in ("preferred_coalition_ids", "blocked_coalition_ids"):
                for coalition_id in country.get(group, []):
                    if coalition_id not in self.coalitions:
                        self.error(f"{context}: неизвестная коалиция {coalition_id}")
            for event_id, weight in country.get("event_weights", {}).items():
                if event_id not in self.events or not is_number(weight) or weight <= 0:
                    self.error(f"{context}: неверный event weight {event_id}")
            if country.get("minimum_completed_objectives") != 2:
                self.error(f"{context}: minimum_completed_objectives должен быть 2")
            self.check_condition(country.get("victory_when"), context + ".victory_when")

        acts = self.data.get("acts", [])
        if len(acts) != 8 or {a.get("order") for a in acts} != set(range(1, 9)):
            self.error("acts должен содержать 8 актов с order 1…8")
        months: list[int] = []
        for act in sorted(acts, key=lambda item: item.get("order", 0)):
            aid = act.get("id", "?")
            order = act.get("order", 0)
            self.check_id(aid, "act.id")
            if order and act.get("phase") != PHASES[order - 1]:
                self.error(f"{aid}: phase не совпадает с порядком")
            act_months = act.get("months")
            if not isinstance(act_months, list) or len(act_months) != 3 or any(not isinstance(m, int) or isinstance(m, bool) for m in act_months):
                self.error(f"{aid}: months должен содержать ровно 3 целых месяца")
            else:
                months.extend(act_months)
            for group in ("minutes", "decision_count"):
                interval = act.get(group, {})
                if not isinstance(interval.get("min"), int) or not isinstance(interval.get("max"), int) or interval["min"] < 1 or interval["min"] > interval["max"]:
                    self.error(f"{aid}: неверный {group}")
            pool = act.get("event_pool", [])
            expected_pool = {e.get("id") for e in self.data.get("events", []) if e.get("act_id") == aid}
            if set(pool) != expected_pool or len(pool) != len(set(pool)):
                self.error(f"{aid}: event_pool не совпадает с событиями акта")
            if act.get("fallback_event_id") not in pool:
                self.error(f"{aid}: fallback отсутствует в event_pool")
            for group in ("entry_effects", "exit_effects"):
                for index, effect in enumerate(act.get(group, [])):
                    self.check_effect(effect, f"{aid}.{group}[{index}]")
        if months != list(range(1, 25)):
            self.error("acts[*].months должны непрерывно покрывать месяцы 1…24 без повторов")

        event_ids = [e.get("id") for e in self.data.get("events", [])]
        if len(event_ids) != len(set(event_ids)):
            self.error("event ids не уникальны")
        outcome_ids: set[str] = set()
        choice_count = outcome_count = effect_count = scheduled_count = 0
        for event in self.data.get("events", []):
            eid = event.get("id", "?")
            context = f"events.{eid}"
            self.check_id(eid, context + ".id")
            if event.get("act_id") not in self.acts:
                self.error(f"{context}: неизвестный act_id")
            if event.get("alternate_history") is not True:
                self.error(f"{context}: alternate_history должен быть true")
            if not is_number(event.get("weight")) or event["weight"] <= 0 or not isinstance(event.get("once"), bool):
                self.error(f"{context}: неверные weight/once")
            trigger = event.get("trigger", {})
            if trigger.get("on") not in {"run_start", "act_enter", "act_exit", "choice_resolved", "scheduled", "ending_evaluation", "fallback"}:
                self.error(f"{context}: неверный trigger")
            if trigger.get("act_id") != event.get("act_id"):
                self.error(f"{context}: trigger.act_id не совпадает с событием")
            self.check_condition(trigger.get("when"), context + ".trigger.when")
            if "conditions" in event:
                self.check_condition(event["conditions"], context + ".conditions")
            choices = event.get("choices", [])
            if len(choices) != 3:
                self.error(f"{context}: требуется ровно 3 решения")
            for choice in choices:
                cid = choice.get("id", "?")
                ccontext = f"{context}.{cid}"
                self.check_id(cid, ccontext + ".id")
                self.check_condition(choice.get("available_when"), ccontext + ".available_when")
                outcomes = choice.get("outcomes", [])
                choice_count += 1
                if not 1 <= len(outcomes) <= 4:
                    self.error(f"{ccontext}: outcomes вне 1…4")
                for outcome in outcomes:
                    oid = outcome.get("id", "?")
                    outcome_count += 1
                    self.check_id(oid, ccontext + ".outcome.id")
                    if oid in outcome_ids:
                        self.error(f"дублируется outcome id: {oid}")
                    outcome_ids.add(oid)
                    if not is_number(outcome.get("weight")) or outcome["weight"] <= 0:
                        self.error(f"{ccontext}.{oid}: weight должен быть > 0")
                    if "when" in outcome:
                        self.check_condition(outcome["when"], ccontext + "." + oid + ".when")
                    effects = outcome.get("effects", [])
                    if not effects:
                        self.error(f"{ccontext}.{oid}: пустые effects")
                    effect_count += len(effects)
                    schedules = 0
                    for index, effect in enumerate(effects):
                        self.check_effect(effect, f"{ccontext}.{oid}.effects[{index}]", event.get("act_id"))
                        if isinstance(effect, dict) and effect.get("kind") == "schedule":
                            schedules += 1
                            scheduled_count += 1
                    act_order = self.acts.get(event.get("act_id"), {}).get("order", 0)
                    if 2 <= act_order <= 7 and schedules == 0:
                        self.error(f"{ccontext}.{oid}: ключевое решение акта 2–7 без L2 schedule")

        for coalition_id, coalition in self.coalitions.items():
            self.check_id(coalition_id, "coalition.id")
            members = coalition.get("allowed_members", [])
            if len(members) < 2 or set(members) - CODES or len(members) != len(set(members)):
                self.error(f"{coalition_id}: неверный состав")
            if not 2 <= coalition.get("min_members", 0) <= len(members):
                self.error(f"{coalition_id}: неверный min_members")
            for field in ("formation_when", "exit_when"):
                self.check_condition(coalition.get(field), f"{coalition_id}.{field}")
            for group in ("benefits", "obligations"):
                for index, effect in enumerate(coalition.get(group, [])):
                    self.check_effect(effect, f"{coalition_id}.{group}[{index}]")

        for ending_id, ending in self.endings.items():
            self.check_id(ending_id, "ending.id")
            if ending.get("type") not in {"victory", "defeat", "survival"} or not isinstance(ending.get("priority"), int):
                self.error(f"{ending_id}: неверный type/priority")
            self.check_condition(ending.get("base_when"), f"{ending_id}.base_when")
            if set(ending.get("country_epilogues", {})) != CODES:
                self.error(f"{ending_id}: country_epilogues должны покрывать 8 стран")
            for code, text in ending.get("country_epilogues", {}).items():
                self.check_localized(text, f"{ending_id}.country_epilogues.{code}")
            for code, condition in ending.get("country_when", {}).items():
                if code not in CODES:
                    self.error(f"{ending_id}: неизвестная страна {code}")
                self.check_condition(condition, f"{ending_id}.country_when.{code}")

        budget = self.data.get("content_budget", {})
        actual = {
            "scene_templates": len(self.events),
            "country_event_templates": sum("country_specific" in e.get("tags", []) for e in self.events.values()),
            "returning_event_templates": sum("returning" in e.get("tags", []) for e in self.events.values()),
        }
        for field, value in actual.items():
            if budget.get(field) != value:
                self.error(f"content_budget.{field}: {budget.get(field)} != фактическому {value}")
        for field in ("victory_ending_ids", "defeat_ending_ids"):
            for ending_id in budget.get(field, []):
                if ending_id not in self.endings:
                    self.error(f"content_budget: неизвестный финал {ending_id}")
        if budget.get("min_decisions_per_run", 0) > budget.get("max_decisions_per_run", 0):
            self.error("content_budget: min_decisions_per_run > max")

        for code in CODES:
            owned = [e for e in self.events.values() if e.get("trigger", {}).get("when", {}).get("kind") == "country" and code in e["trigger"]["when"].get("countries", [])]
            required_tags = {"internal", "mandate", "trade", "ai"}
            if len(owned) != 4 or {next(iter(set(e["tags"]) & required_tags), "") for e in owned} != required_tags:
                self.error(f"{code}: нужны отдельные internal, mandate, trade и ai события")

        ru_count = self.walk_text(self.data)
        return {
            "countries": len(countries), "months": len(months), "acts": len(acts),
            "events": len(self.events), "country_events": actual["country_event_templates"],
            "common_events": len(self.events) - actual["country_event_templates"] - actual["returning_event_templates"],
            "returning_events": actual["returning_event_templates"], "choices": choice_count,
            "outcomes": outcome_count, "effects": effect_count, "scheduled_effects": scheduled_count,
            "coalitions": len(self.coalitions), "endings": len(self.endings), "ru_blocks": ru_count,
        }


def schema_check(data: dict[str, Any], schema_path: Path) -> tuple[str, list[str]]:
    try:
        import jsonschema  # type: ignore
    except ImportError:
        return "пропущена: пакет jsonschema не установлен", []
    if not schema_path.is_file():
        return "пропущена: scenario-schema.json не найден", []
    clean = copy.deepcopy(data)
    clean.get("timing", {}).pop("total_months", None)
    for act in clean.get("acts", []):
        act.pop("months", None)
    for country in clean.get("countries", {}).values():
        country.pop("gameplayOnly", None)
    for variable in clean.get("run_variables", []):
        variable.pop("gameplayOnly", None)
    schema = json.loads(schema_path.read_text(encoding="utf-8"), object_pairs_hook=reject_duplicate_keys)
    validator = jsonschema.Draft202012Validator(schema)
    errors = []
    for error in sorted(validator.iter_errors(clean), key=lambda item: list(item.absolute_path)):
        location = "$" + "".join(f"[{p}]" if isinstance(p, int) else f".{p}" for p in error.absolute_path)
        errors.append(f"JSON Schema {location}: {error.message}")
    return ("совместимо после исключения документированных draft-расширений" if not errors else "ошибки"), errors


def main() -> int:
    game_root = Path(__file__).resolve().parents[1]
    parser = argparse.ArgumentParser(description="Проверить scenario-draft.json SOVEREIGN VECTOR")
    parser.add_argument("scenario", nargs="?", type=Path, default=game_root / "content" / "scenario-draft.json")
    parser.add_argument("--schema", type=Path, default=game_root / "design" / "scenario-schema.json")
    args = parser.parse_args()
    try:
        data = json.loads(args.scenario.read_text(encoding="utf-8"), object_pairs_hook=reject_duplicate_keys)
    except (OSError, UnicodeError, json.JSONDecodeError, ValueError) as exc:
        print(f"ОШИБКА чтения JSON: {exc}", file=sys.stderr)
        return 2
    if not isinstance(data, dict):
        print("ОШИБКА: корень JSON должен быть объектом", file=sys.stderr)
        return 2

    validator = ScenarioValidator(data)
    stats = validator.run()
    schema_status, schema_errors = schema_check(data, args.schema)
    errors = validator.errors + schema_errors
    if errors:
        print(f"НЕ ПРОЙДЕНО: {len(errors)} ошибок", file=sys.stderr)
        for error in errors:
            print(" - " + error, file=sys.stderr)
        return 1

    print("OK: scenario-draft.json прошёл все проверки")
    print("JSON Schema: " + schema_status)
    print(
        "Контент: {countries} стран; {months} месяцев; {acts} актов; {events} событий "
        "({country_events} страновых, {common_events} общих, {returning_events} возвращающихся)".format(**stats)
    )
    print(
        "Решения: {choices}; исходы: {outcomes}; эффекты: {effects}; "
        "отложенные schedule: {scheduled_effects}".format(**stats)
    )
    print("Коалиции: {coalitions}; финалы: {endings}; текстовых объектов ru-RU: {ru_blocks}".format(**stats))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
