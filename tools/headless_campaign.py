#!/usr/bin/env python3
"""REFERENCE_NOT_UNITY: независимое исполнение scenario-draft.json без Unity.

Это проверка данных и отдельной Python reference-модели, а не запуск C# Core.
Используются только стандартная библиотека и детерминированные хеш-броски.
"""
from __future__ import annotations

import argparse
import copy
import hashlib
import json
import math
import sys
from collections import Counter, defaultdict
from pathlib import Path
from typing import Any, Iterable

MARKER = "REFERENCE_NOT_UNITY"
COUNTRIES = ("RUS", "USA", "CHN", "IND", "DEU", "FRA", "BRA", "JPN")
STRATEGIES = (
    "first_available", "economy", "diplomacy", "conflict",
    "science_space", "zero_spend", "bad_choices",
)
DEFAULT_SEEDS = (20261226, 20261227)
MAX_STEPS = 256
MAX_PENDING = 128
MAX_SCHEDULED = 512


class HarnessError(RuntimeError):
    """Внутренняя ошибка модели, а не содержательный проигрыш кампании."""


def reject_duplicate_keys(pairs: list[tuple[str, Any]]) -> dict[str, Any]:
    result: dict[str, Any] = {}
    for key, value in pairs:
        if key in result:
            raise ValueError(f"повторный ключ JSON: {key}")
        result[key] = value
    return result


def reject_constant(value: str) -> None:
    raise ValueError(f"неконечное число JSON: {value}")


def assert_finite_tree(node: Any, path: str = "$") -> None:
    if isinstance(node, float) and not math.isfinite(node):
        raise ValueError(f"неконечное число: {path}")
    if isinstance(node, dict):
        for key, value in node.items():
            assert_finite_tree(value, f"{path}.{key}")
    elif isinstance(node, list):
        for index, value in enumerate(node):
            assert_finite_tree(value, f"{path}[{index}]")


def finite(value: Any, context: str) -> float:
    if isinstance(value, bool) or not isinstance(value, (int, float)):
        raise HarnessError(f"{context}: ожидалось число, получено {value!r}")
    result = float(value)
    if not math.isfinite(result):
        raise HarnessError(f"{context}: NaN/Infinity")
    return result


def canonical_hash(value: Any) -> str:
    payload = json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(",", ":"), allow_nan=False)
    return hashlib.sha256(payload.encode("utf-8")).hexdigest()


def localized(value: Any) -> str:
    if isinstance(value, dict):
        return str(value.get("ru-RU", ""))
    return str(value or "")


def compare(left: Any, operator: str, right: Any) -> bool:
    if isinstance(left, float) or isinstance(right, float):
        left, right = finite(left, "compare.left"), finite(right, "compare.right")
    if operator == "==":
        return left == right
    if operator == "!=":
        return left != right
    if operator == ">":
        return left > right
    if operator == ">=":
        return left >= right
    if operator == "<":
        return left < right
    if operator == "<=":
        return left <= right
    raise HarnessError(f"неизвестный оператор: {operator!r}")


def round_step(value: float, step: float) -> float:
    """Детерминированное округление до шага; ровная половина идёт к +Infinity."""
    step = finite(step, "round_to")
    if step <= 0:
        raise HarnessError("round_to должен быть больше нуля")
    result = math.floor(value / step + 0.5) * step
    result = round(result, 12)
    if not math.isfinite(result):
        raise HarnessError("переполнение при округлении")
    return 0.0 if result == 0 else result


class Content:
    def __init__(self, data: dict[str, Any]) -> None:
        self.data = data
        self.events = {event["id"]: event for event in data["events"]}
        self.acts = {act["id"]: act for act in data["acts"]}
        self.act_order = sorted(self.acts.values(), key=lambda act: act["order"])
        self.coalitions = {item["id"]: item for item in data["coalitions"]}
        self.endings = sorted(data["endings"], key=lambda item: (-item["priority"], item["id"]))
        self.variable_ranges = {
            item["path"]: (finite(item["minimum"], "minimum"), finite(item["maximum"], "maximum"))
            for item in data["country_stats"] + data["run_variables"]
        }
        if len(self.events) != len(data["events"]):
            raise HarnessError("дублируются event id")
        if set(data["countries"]) != set(COUNTRIES):
            raise HarnessError("ожидались ровно 8 поддержанных стран")

    def stats(self) -> dict[str, int]:
        return {
            "countries": len(self.data["countries"]),
            "acts": len(self.acts),
            "months": sum(len(act.get("months", [])) for act in self.acts.values()),
            "events": len(self.events),
            "choices": sum(len(event["choices"]) for event in self.events.values()),
            "outcomes": sum(len(choice["outcomes"]) for event in self.events.values() for choice in event["choices"]),
            "effects": sum(len(outcome["effects"]) for event in self.events.values() for choice in event["choices"] for outcome in choice["outcomes"]),
            "schedules": sum(effect["kind"] == "schedule" for event in self.events.values() for choice in event["choices"] for outcome in choice["outcomes"] for effect in outcome["effects"]),
            "coalitions": len(self.coalitions),
            "endings": len(self.data["endings"]),
        }


class Campaign:
    """Изменяемое состояние reference-прогона; content разделяется между клонами."""

    def __init__(self, content: Content, country: str, seed: int, strategy: str) -> None:
        if country not in COUNTRIES:
            raise HarnessError(f"неизвестная страна {country}")
        self.content = content
        self.country = country
        self.seed = int(seed)
        self.strategy = strategy
        self.country_data = content.data["countries"][country]
        self.variables = {f"country.{key}": finite(value, key) for key, value in self.country_data["initial_state"].items()}
        self.variables.update({item["path"]: finite(item["initial"], item["path"]) for item in content.data["run_variables"]})
        self.relations: dict[tuple[str, str], float] = {}
        for code, definition in content.data["countries"].items():
            for other, value in definition.get("initial_relations", {}).items():
                self.relations[tuple(sorted((code, other)))] = finite(value, "initial relation")
        self.flags: set[str] = set()
        self.completed_events: list[str] = []
        self.presented_counts: Counter[str] = Counter()
        self.selected_choices: dict[str, list[str]] = defaultdict(list)
        self.pending: list[str] = []
        self.scheduled: list[dict[str, Any]] = []
        self.cancelled: set[str] = set()
        self.objectives = {item["id"]: "active" for item in self.country_data["starting_objectives"]}
        self.objective_targets = {item["id"]: item["target"] for item in self.country_data["starting_objectives"]}
        self.coalition_id: str | None = None
        self.coalition_members: list[str] = []
        self.coalition_benefits_applied: set[str] = set()
        self.coalition_obligations_applied = 0
        self.history: list[dict[str, Any]] = []
        self.issues: list[dict[str, Any]] = []
        self.logs: list[dict[str, Any]] = []
        self.clamp_count = 0
        self.roll_count = 0
        self.schedule_coalesced = 0
        self.act_index = 0
        self.month = 1
        self.act_decision_count = 0
        self.act_started = False
        self.act_completed = False
        self.finished = False
        self.ending: dict[str, Any] | None = None
        self.country_victory = False
        self.steps = 0

    def clone(self) -> "Campaign":
        other = copy.copy(self)
        other.variables = dict(self.variables)
        other.relations = dict(self.relations)
        other.flags = set(self.flags)
        other.completed_events = list(self.completed_events)
        other.presented_counts = Counter(self.presented_counts)
        other.selected_choices = defaultdict(list, {key: list(value) for key, value in self.selected_choices.items()})
        other.pending = list(self.pending)
        other.scheduled = copy.deepcopy(self.scheduled)
        other.cancelled = set(self.cancelled)
        other.objectives = dict(self.objectives)
        other.objective_targets = self.objective_targets
        other.coalition_members = list(self.coalition_members)
        other.coalition_benefits_applied = set(self.coalition_benefits_applied)
        other.history = copy.deepcopy(self.history)
        other.issues = copy.deepcopy(self.issues)
        other.logs = copy.deepcopy(self.logs)
        other.ending = copy.deepcopy(self.ending)
        return other

    @property
    def act(self) -> dict[str, Any]:
        return self.content.act_order[self.act_index]

    def random_unit(self, key: str) -> float:
        digest = hashlib.blake2b(f"{self.seed}|{self.country}|{key}".encode("utf-8"), digest_size=8).digest()
        self.roll_count += 1
        return int.from_bytes(digest, "big") / 18446744073709551616.0

    def numeric(self, value: Any, key: str) -> float:
        if isinstance(value, (int, float)) and not isinstance(value, bool):
            return finite(value, key)
        if not isinstance(value, dict):
            raise HarnessError(f"{key}: ожидалось число или uncertainty")
        low = finite(value.get("min"), key + ".min")
        high = finite(value.get("max"), key + ".max")
        if low > high:
            raise HarnessError(f"{key}: min > max")
        if low == high:
            return round_step(low, finite(value.get("round_to", 1), key + ".round_to"))
        distribution = value.get("distribution")
        u = self.random_unit(key)
        if distribution == "uniform":
            raw = low + (high - low) * u
        elif distribution == "triangular":
            mode = finite(value.get("mode"), key + ".mode")
            if not low <= mode <= high:
                raise HarnessError(f"{key}: mode вне диапазона")
            split = (mode - low) / (high - low)
            if u < split:
                raw = low + math.sqrt(u * (high - low) * (mode - low))
            else:
                raw = high - math.sqrt((1.0 - u) * (high - low) * (high - mode))
        else:
            raise HarnessError(f"{key}: неизвестное распределение {distribution!r}")
        return round_step(raw, finite(value.get("round_to"), key + ".round_to"))

    def relation(self, a: str, b: str) -> float:
        a = self.country if a == "self" else a
        b = self.country if b == "self" else b
        if a not in COUNTRIES or b not in COUNTRIES:
            raise HarnessError(f"неизвестная страна отношения: {a}/{b}")
        if a == b:
            return 0.0
        return self.relations.get(tuple(sorted((a, b))), 0.0)

    def condition(self, condition: Any) -> bool:
        if condition is None:
            return True
        if not isinstance(condition, dict):
            raise HarnessError(f"условие не объект: {condition!r}")
        kind = condition.get("kind")
        if kind == "all":
            return all(self.condition(item) for item in condition["conditions"])
        if kind == "any":
            return any(self.condition(item) for item in condition["conditions"])
        if kind == "not":
            return not self.condition(condition["condition"])
        if kind == "compare":
            def operand(item: dict[str, Any]) -> Any:
                if "path" in item:
                    path = item["path"]
                    if path not in self.variables:
                        raise HarnessError(f"неизвестная переменная {path}")
                    return self.variables[path]
                return item.get("value")
            return compare(operand(condition["left"]), condition["operator"], operand(condition["right"]))
        if kind == "flag":
            return ((condition["path"][6:] in self.flags) == condition["equals"])
        if kind == "country":
            present = self.country in condition["countries"]
            return present if condition["operator"] == "in" else not present
        if kind == "relation":
            actual = self.relation(condition["country_a"], condition["country_b"])
            return compare(actual, condition["operator"], finite(condition["value"], "relation condition"))
        if kind == "coalition":
            cid = condition["coalition_id"]
            if cid not in self.content.coalitions:
                raise HarnessError(f"неизвестная коалиция {cid}")
            exists = self.coalition_id == cid and "coalition_withdrawn" not in self.flags
            test = condition["test"]
            if test == "exists":
                return exists
            if test == "not_exists":
                return not exists
            if test == "includes_current":
                return exists and self.country in self.coalition_members
            if test == "member_count_at_least":
                return exists and len(self.coalition_members) >= condition["value"]
            raise HarnessError(f"неизвестный coalition test {test}")
        if kind == "event":
            eid = condition["event_id"]
            if eid not in self.content.events:
                raise HarnessError(f"неизвестное событие {eid}")
            test = condition["test"]
            if test == "resolved":
                return eid in self.completed_events
            if test == "not_resolved":
                return eid not in self.completed_events
            if test == "choice_selected":
                return condition["choice_id"] in self.selected_choices.get(eid, [])
            if test == "scheduled":
                return any(item["event_id"] == eid for item in self.scheduled) or eid in self.pending
            raise HarnessError(f"неизвестный event test {test}")
        if kind == "objective":
            statuses = [self.objectives.get(oid, "active") for oid in condition["objective_ids"]]
            test = condition["test"]
            if test == "completed":
                return all(status == "completed" for status in statuses)
            if test == "failed":
                return all(status == "failed" for status in statuses)
            if test == "min_completed":
                return statuses.count("completed") >= condition["min_completed"]
            raise HarnessError(f"неизвестный objective test {test}")
        raise HarnessError(f"неизвестный kind условия {kind!r}")

    def issue(self, code: str, message: str, event_id: str | None = None, choice_id: str | None = None) -> None:
        item = {
            "marker": MARKER, "severity": "failure", "code": code, "message": message,
            "country": self.country, "strategy": self.strategy, "seed": self.seed,
            "act": self.act_index + 1, "month": self.month,
        }
        if event_id is not None:
            item["event_id"] = event_id
        if choice_id is not None:
            item["choice_id"] = choice_id
        self.issues.append(item)

    def apply_effects(self, effects: Iterable[dict[str, Any]], source: str) -> None:
        for index, effect in enumerate(effects):
            kind = effect.get("kind")
            key = f"{source}|effect|{index}|{kind}"
            if kind == "variable":
                path = effect["target"]
                if path not in self.variables:
                    raise HarnessError(f"{key}: неизвестная переменная {path}")
                value = self.numeric(effect["value"], key)
                old = self.variables[path]
                operation = effect["operation"]
                if operation == "add":
                    new = old + value
                elif operation == "set":
                    new = value
                elif operation == "multiply":
                    new = old * value
                else:
                    raise HarnessError(f"{key}: неизвестная операция {operation}")
                if not math.isfinite(new):
                    raise HarnessError(f"{key}: не конечный результат")
                if effect.get("clamp") is not True:
                    raise HarnessError(f"{key}: variable.clamp должен быть true")
                low, high = self.content.variable_ranges[path]
                clamped = min(high, max(low, new))
                if clamped != new:
                    self.clamp_count += 1
                self.variables[path] = clamped
            elif kind == "flag":
                flag = effect["path"][6:]
                if effect["operation"] == "set":
                    self.flags.add(flag)
                elif effect["operation"] == "clear":
                    self.flags.discard(flag)
                else:
                    raise HarnessError(f"{key}: неверная flag operation")
            elif kind == "relation":
                a = self.country if effect["country_a"] == "self" else effect["country_a"]
                b = self.country if effect["country_b"] == "self" else effect["country_b"]
                if a not in COUNTRIES or b not in COUNTRIES or a == b:
                    raise HarnessError(f"{key}: неверные страны {a}/{b}")
                relation_key = tuple(sorted((a, b)))
                old = self.relations.get(relation_key, 0.0)
                value = self.numeric(effect["value"], key)
                operation = effect["operation"]
                new = old + value if operation == "add" else value if operation == "set" else old * value
                if not math.isfinite(new):
                    raise HarnessError(f"{key}: не конечное отношение")
                clamped = min(100.0, max(-100.0, new))
                if clamped != new:
                    self.clamp_count += 1
                self.relations[relation_key] = clamped
            elif kind == "schedule":
                if "when" in effect and not self.condition(effect["when"]):
                    continue
                self.schedule(effect["event_id"], self.act_index + 1 + effect["delay_acts"], source)
            elif kind == "cancel_event":
                eid = effect["event_id"]
                if eid not in self.content.events:
                    raise HarnessError(f"{key}: неизвестное событие {eid}")
                self.cancelled.add(eid)
                self.pending = [item for item in self.pending if item != eid]
                self.scheduled = [item for item in self.scheduled if item["event_id"] != eid]
            elif kind == "objective":
                oid = effect["objective_id"]
                if oid not in self.objectives:
                    raise HarnessError(f"{key}: неизвестная цель {oid}")
                self.objectives[oid] = effect["status"]
            elif kind == "log":
                self.logs.append({"act": self.act_index + 1, "month": self.month, "tone": effect["tone"], "text": localized(effect["text"])})
            else:
                raise HarnessError(f"{key}: неизвестный kind {kind!r}")

    def schedule(self, event_id: str, due_act: int, source: str) -> None:
        if event_id not in self.content.events:
            raise HarnessError(f"schedule: неизвестное событие {event_id}")
        if event_id in self.cancelled:
            return
        due_act = min(8, max(self.act_index + 1, due_act))
        for item in self.scheduled:
            if item["event_id"] == event_id:
                item["due_act"] = min(item["due_act"], due_act)
                item["sources"].append(source)
                self.schedule_coalesced += 1
                return
        if len(self.scheduled) >= MAX_SCHEDULED:
            raise HarnessError("превышен лимит расписания")
        self.scheduled.append({"event_id": event_id, "due_act": due_act, "sources": [source]})

    def can_present(self, event: dict[str, Any]) -> bool:
        eid = event["id"]
        maximum = event.get("max_occurrences", 1 if event.get("once") else 3)
        if eid in self.cancelled or self.presented_counts[eid] >= maximum:
            return False
        return self.condition(event["trigger"].get("when")) and self.condition(event.get("conditions"))

    def present(self, event_id: str) -> bool:
        event = self.content.events[event_id]
        if event_id in self.pending or not self.can_present(event):
            return False
        if len(self.pending) >= MAX_PENDING:
            raise HarnessError("превышен лимит pending events")
        self.pending.append(event_id)
        self.presented_counts[event_id] += 1
        if event.get("on_enter"):
            self.apply_effects(event["on_enter"], f"on_enter|{event_id}")
        return True

    def start_act(self) -> None:
        if self.finished or self.act_completed:
            return
        self.act_started = True
        self.month = self.act.get("months", [self.act_index * 3 + 1])[0]
        self.act_decision_count = 0
        self.apply_effects(self.act.get("entry_effects", []), f"act_enter|{self.act['id']}")
        due = [item for item in self.scheduled if item["due_act"] <= self.act_index + 1]
        self.scheduled = [item for item in self.scheduled if item["due_act"] > self.act_index + 1]
        for item in sorted(due, key=lambda item: item["event_id"]):
            event = self.content.events[item["event_id"]]
            if event["act_id"] == self.act["id"]:
                self.present(item["event_id"])
            else:
                self.schedule(item["event_id"], self.content.acts[event["act_id"]]["order"], "deferred_wrong_act")
        for event in sorted(self.content.events.values(), key=lambda item: (-item["weight"], item["id"])):
            trigger = event["trigger"]
            on = trigger["on"]
            matches = (
                event["act_id"] == self.act["id"] and event["id"] in self.act["event_pool"] and
                (on == "act_enter" or (on == "run_start" and self.act_index == 0))
            )
            if matches:
                self.present(event["id"])
        if not self.pending:
            fallback = self.content.events[self.act["fallback_event_id"]]
            if not self.present(fallback["id"]):
                self.issue("no_eligible_event", "Нет доступного события и fallback не может быть показан.", fallback["id"])

    def current_event(self) -> dict[str, Any] | None:
        if not self.pending:
            return None
        eid = self.pending[0]
        if eid not in self.content.events:
            raise HarnessError(f"pending содержит неизвестное событие {eid}")
        return self.content.events[eid]

    def available_choices(self, event: dict[str, Any]) -> list[dict[str, Any]]:
        return [choice for choice in event["choices"] if self.condition(choice.get("available_when"))]

    def choose_outcome(self, event: dict[str, Any], choice: dict[str, Any]) -> dict[str, Any]:
        eligible = [outcome for outcome in choice["outcomes"] if self.condition(outcome.get("when"))]
        if not eligible:
            self.issue("no_available_outcome", "Для выбора нет доступного исхода.", event["id"], choice["id"])
            self.finished = True
            raise StopIteration
        if len(eligible) == 1:
            return eligible[0]
        weights = [finite(outcome["weight"], "outcome.weight") for outcome in eligible]
        if any(weight <= 0 for weight in weights):
            raise HarnessError("outcome weight должен быть больше нуля")
        roll = self.random_unit(f"outcome|{event['id']}|{choice['id']}") * sum(weights)
        for outcome, weight in zip(eligible, weights):
            roll -= weight
            if roll < 0:
                return outcome
        return eligible[-1]

    def step(self, choice_id: str) -> None:
        if self.finished:
            return
        event = self.current_event()
        if event is None:
            raise HarnessError("step вызван без pending event")
        available = self.available_choices(event)
        choice = next((item for item in available if item["id"] == choice_id), None)
        if choice is None:
            raise HarnessError(f"недоступный choice {choice_id} для {event['id']}")
        if self.steps >= MAX_STEPS:
            self.issue("step_limit", "Превышен лимит шагов; возможен цикл событий.", event["id"], choice_id)
            self.finished = True
            return
        self.steps += 1
        self.pending.pop(0)
        outcome = self.choose_outcome(event, choice)
        before = dict(self.variables)
        source = f"choice|{event['id']}|{choice['id']}|{outcome['id']}"
        self.apply_effects(outcome["effects"], source)
        self.completed_events.append(event["id"])
        self.selected_choices[event["id"]].append(choice["id"])
        self.adapt_coalition(choice)
        self.act_decision_count += 1
        self.month = min(self.act.get("months", [self.month])[-1], self.act.get("months", [self.month])[0] + min(self.act_decision_count, 2))
        record = {
            "act": self.act_index + 1, "month": self.month, "event_id": event["id"],
            "choice_id": choice["id"], "outcome_id": outcome["id"],
            "variables_before": before, "variables_after": dict(self.variables),
            "flags_after": sorted(self.flags), "roll_count": self.roll_count,
        }
        self.history.append(record)
        self.after_choice_events(event, choice)
        self.check_immediate_defeat()

    def after_choice_events(self, source_event: dict[str, Any], choice: dict[str, Any]) -> None:
        for event in sorted(self.content.events.values(), key=lambda item: item["id"]):
            trigger = event["trigger"]
            if trigger["on"] != "choice_resolved":
                continue
            if trigger.get("source_event_id") not in (None, source_event["id"]):
                continue
            if trigger.get("source_choice_id") not in (None, choice["id"]):
                continue
            delay = trigger.get("delay_acts", 0)
            if delay:
                self.schedule(event["id"], self.act_index + 1 + delay, f"trigger|{choice['id']}")
            else:
                self.present(event["id"])

    def adapt_coalition(self, choice: dict[str, Any]) -> None:
        # Адаптация reference: в JSON нет effect kind=coalition. Формирование
        # выводится только из выбора с tag=coalition и flag=coalition_committed.
        if "coalition" in choice.get("tags", []) and "coalition_committed" in self.flags and self.coalition_id is None:
            preferred = self.country_data.get("preferred_coalition_ids", [])
            blocked = set(self.country_data.get("blocked_coalition_ids", []))
            ordered = sorted(self.content.coalitions.values(), key=lambda item: (preferred.index(item["id"]) if item["id"] in preferred else 999, item["id"]))
            for coalition in ordered:
                members = coalition["allowed_members"]
                if coalition["id"] in blocked or self.country not in members or len(members) < coalition["min_members"]:
                    continue
                if self.condition(coalition["formation_when"]):
                    self.coalition_id = coalition["id"]
                    self.coalition_members = list(members)
                    if coalition["id"] not in self.coalition_benefits_applied:
                        self.apply_effects(coalition.get("benefits", []), f"coalition_benefits|{coalition['id']}")
                        self.coalition_benefits_applied.add(coalition["id"])
                    break
            if self.coalition_id is None:
                self.issue("coalition_not_formed", "Выбрана коалиция, но ни одна formation_when не выполнена.", choice_id=choice["id"])
        if choice["id"] == "coalition_fulfill" and self.coalition_id is not None:
            coalition = self.content.coalitions[self.coalition_id]
            self.apply_effects(coalition.get("obligations", []), f"coalition_obligations|{self.coalition_id}")
            self.coalition_obligations_applied += 1
        if "coalition_withdrawn" in self.flags:
            self.coalition_id = None
            self.coalition_members = []

    def evaluate_objectives(self) -> None:
        for objective in self.country_data["starting_objectives"]:
            oid = objective["id"]
            if self.objectives[oid] == "active":
                self.objectives[oid] = "completed" if self.condition(objective["target"]) else "failed"
            group = "reward" if self.objectives[oid] == "completed" else "failure_effects"
            self.apply_effects(objective.get(group, []), f"objective|{oid}|{self.objectives[oid]}")
        self.country_victory = self.condition(self.country_data["victory_when"])

    def check_immediate_defeat(self) -> None:
        for ending in self.content.endings:
            if ending["type"] != "defeat" or not self.condition(ending["base_when"]):
                continue
            if ending["id"] == "ending_failed_launch" and "mission_attempted" not in self.flags:
                continue
            self.ending = {"id": ending["id"], "type": ending["type"], "priority": ending["priority"]}
            self.finished = True
            self.pending.clear()
            return

    def select_ending(self) -> None:
        self.country_victory = self.condition(self.country_data["victory_when"])
        for ending in self.content.endings:
            if not self.condition(ending["base_when"]):
                continue
            if ending.get("require_country_victory") and not self.country_victory:
                continue
            country_condition = ending.get("country_when", {}).get(self.country)
            if country_condition is not None and not self.condition(country_condition):
                continue
            self.ending = {"id": ending["id"], "type": ending["type"], "priority": ending["priority"]}
            self.finished = True
            self.pending.clear()
            return
        self.issue("no_ending", "Ни один финал не удовлетворяет условиям.")

    def complete_act(self) -> None:
        if self.act_completed:
            return
        if self.pending:
            self.issue("pending_at_act_exit", f"На выходе акта осталось {len(self.pending)} событий.")
            return
        expected = self.act["decision_count"]
        if not expected["min"] <= self.act_decision_count <= expected["max"]:
            self.issue("decision_count_mismatch", f"Решений {self.act_decision_count}, ожидалось {expected['min']}…{expected['max']}.")
        self.apply_effects(self.act.get("exit_effects", []), f"act_exit|{self.act['id']}")
        if self.act_index == 7:
            self.evaluate_objectives()
            self.select_ending()
        else:
            self.check_immediate_defeat()
        self.act_completed = True

    def run(self) -> "Campaign":
        try:
            while not self.finished and self.act_index < 8:
                if not self.act_started:
                    self.start_act()
                while not self.finished and self.pending:
                    event = self.current_event()
                    assert event is not None
                    available = self.available_choices(event)
                    if not available:
                        self.issue("all_choices_disabled", "Все варианты события недоступны.", event["id"])
                        self.finished = True
                        break
                    self.step(select_choice(self, event, available, self.strategy))
                if not self.pending and (not self.finished or self.act_index == 7):
                    self.complete_act()
                if not self.finished:
                    self.act_index += 1
                    self.act_started = False
                    self.act_completed = False
                if self.steps > MAX_STEPS:
                    raise HarnessError("внешний лимит шагов")
            if not self.finished and self.act_index >= 8:
                self.issue("campaign_not_finished", "После акта 8 финал не установлен.")
        except StopIteration:
            pass
        return self

    def snapshot(self) -> dict[str, Any]:
        return {
            "country": self.country, "seed": self.seed, "act": self.act_index + 1, "month": self.month,
            "variables": self.variables, "relations": {"|".join(key): value for key, value in sorted(self.relations.items())},
            "flags": sorted(self.flags), "completed_events": self.completed_events,
            "selected_choices": {key: value for key, value in sorted(self.selected_choices.items())},
            "pending": self.pending, "scheduled": self.scheduled, "cancelled": sorted(self.cancelled),
            "objectives": self.objectives, "coalition_id": self.coalition_id, "coalition_members": self.coalition_members,
            "ending": self.ending, "country_victory": self.country_victory, "finished": self.finished,
            "history": [{key: item[key] for key in ("act", "month", "event_id", "choice_id", "outcome_id", "variables_after", "roll_count")} for item in self.history],
            "clamp_count": self.clamp_count, "roll_count": self.roll_count,
        }

    def result(self) -> dict[str, Any]:
        snapshot = self.snapshot()
        return {
            "marker": MARKER, "country": self.country, "strategy": self.strategy, "seed": self.seed,
            "status": "FAIL" if self.issues or not self.finished or self.ending is None else "PASS",
            "ending_id": self.ending["id"] if self.ending else None,
            "ending_type": self.ending["type"] if self.ending else None,
            "country_victory": self.country_victory,
            "decisions": len(self.history), "clamps": self.clamp_count,
            "scheduled_remaining": len(self.scheduled), "pending_remaining": len(self.pending),
            "final_variables": self.variables, "objectives": self.objectives,
            "flags": sorted(self.flags), "coalition_id": self.coalition_id,
            "coalition_members": self.coalition_members, "issues": self.issues,
            "history": self.history, "state_hash": canonical_hash(snapshot),
        }


def effect_values(choice: dict[str, Any]) -> Iterable[dict[str, Any]]:
    for outcome in choice["outcomes"]:
        yield from outcome["effects"]


def select_choice(campaign: Campaign, event: dict[str, Any], choices: list[dict[str, Any]], strategy: str) -> str:
    if strategy == "first_available":
        return choices[0]["id"]
    signature = set(campaign.country_data.get("signature_choice_ids", []))

    def score(choice: dict[str, Any]) -> float:
        tags = set(choice.get("tags", []))
        effects = list(effect_values(choice))
        total = 0.0
        treasury_cost = 0.0
        for effect in effects:
            if effect["kind"] == "variable":
                raw = effect["value"]
                value = raw if isinstance(raw, (int, float)) else (raw["min"] + raw["max"]) / 2
                target, operation = effect["target"], effect["operation"]
                signed = value if operation != "multiply" else value - 1
                if target == "country.treasury" and operation == "add" and value < 0:
                    treasury_cost -= value
                if strategy == "economy":
                    weights = {"country.treasury": 2.0, "country.industry": 1.5, "country.energy": 1.3, "country.cohesion": 0.6, "country.legitimacy": 0.5}
                    total += weights.get(target, 0.0) * signed
                elif strategy == "diplomacy":
                    weights = {"country.influence": 2.0, "country.treasury": 0.2, "run.global_tension": -1.8, "country.legitimacy": 0.4}
                    total += weights.get(target, 0.0) * signed
                elif strategy == "conflict":
                    weights = {"country.defense": 2.0, "run.global_tension": 1.3, "country.influence": 0.5, "country.cohesion": -0.3}
                    total += weights.get(target, 0.0) * signed
                elif strategy == "science_space":
                    weights = {"country.research": 2.4, "run.lunar_readiness": 2.8, "country.industry": 0.7, "country.treasury": 0.2, "run.global_tension": -0.3}
                    total += weights.get(target, 0.0) * signed
                elif strategy == "bad_choices":
                    weights = {"country.cohesion": -1.4, "country.legitimacy": -1.2, "country.energy": -0.8, "country.treasury": -0.7, "run.global_tension": 1.2, "run.lunar_readiness": -0.6}
                    total += weights.get(target, 0.0) * signed
            elif effect["kind"] == "relation" and strategy == "diplomacy":
                raw = effect["value"]
                value = raw if isinstance(raw, (int, float)) else (raw["min"] + raw["max"]) / 2
                total += value * 0.3
            elif effect["kind"] == "flag":
                flag = effect["path"][6:]
                if strategy == "science_space" and any(word in flag for word in ("lunar", "research", "science", "ai_governance", "ai_safety_verified")):
                    total += 4
                if strategy == "diplomacy" and any(word in flag for word in ("coalition", "bilateral", "compact", "autonomy")):
                    total += 5
                if strategy == "conflict" and any(word in flag for word in ("escalat", "unilateral", "retaliation")):
                    total += 8
                if strategy == "bad_choices" and any(word in flag for word in ("debt", "failed", "dependent", "withdrawn", "escalat")):
                    total += 8
        if strategy == "diplomacy":
            total += 12 * len(tags & {"diplomacy", "coalition", "bilateral"})
        if strategy == "conflict":
            total += 12 * len(tags & {"escalation", "retaliation", "military", "control"})
        if strategy == "science_space":
            total += 10 * len(tags & {"research", "science", "lunar", "ai", "space", "finale"})
            if choice["id"] in signature:
                total += 3
        if strategy == "zero_spend":
            total = -100 * treasury_cost + (0.001 if "mission_success" in str(choice) else 0)
        if strategy == "bad_choices":
            total += treasury_cost * 0.1
        # Стабильный малый tie-break не зависит от расположения в JSON.
        total -= choices.index(choice) * 1e-7
        return total

    return max(choices, key=score)["id"]


def heuristic(campaign: Campaign) -> float:
    if campaign.ending and campaign.ending["type"] == "victory":
        return 1_000_000.0 + sum(campaign.variables.values())
    if campaign.finished and (not campaign.ending or campaign.ending["type"] == "defeat"):
        return -1_000_000.0
    score = sum(campaign.variables.values()) * 0.15
    score += campaign.variables["run.lunar_readiness"] * 3.0
    score += campaign.variables["country.research"] * 1.2 + campaign.variables["country.industry"] * 1.0
    score -= max(0, campaign.variables["run.global_tension"] - 55) * 5
    for objective in campaign.country_data["starting_objectives"]:
        try:
            if campaign.condition(objective["target"]):
                score += 120
        except HarnessError:
            pass
    good_flags = {
        "coalition_committed", "trade_compact", "trade_diversification", "strategic_autonomy",
        "own_lunar_module", "own_lunar_architecture", "own_robotic_component", "ai_governance",
        "ai_safety_verified", "scientific_credit", "equal_scientific_contribution", "mission_success",
        "lunar_shared_architecture", "lunar_sovereign_architecture", "lunar_open_architecture",
    }
    score += 25 * len(campaign.flags & good_flags)
    score -= 70 * len(campaign.flags & {"critical_ai_debt", "dependent_partner", "coalition_withdrawn", "mission_failed"})
    score -= 20 * len(campaign.flags & {"ai_safety_debt"})
    if campaign.country_data.get("crisis_event_id") in campaign.selected_choices:
        score += 25
    return score


def search_victory(content: Content, country: str, seed: int, beam_width: int) -> dict[str, Any]:
    initial = Campaign(content, country, seed, "victory_beam")
    initial.start_act()
    beam = [initial]
    expanded = 0
    generated = 0
    best: Campaign | None = None
    for act_index in range(8):
        frontier: list[Campaign] = []
        for node in beam:
            if node.act_index != act_index:
                raise HarnessError("beam: неверный акт")
            local = [node]
            completed: list[Campaign] = []
            guard = 0
            while local and guard < MAX_STEPS:
                guard += 1
                current = local.pop()
                if current.finished:
                    if act_index == 7 and not current.pending and not current.act_completed:
                        current.complete_act()
                    completed.append(current)
                    continue
                if not current.pending:
                    current.complete_act()
                    completed.append(current)
                    continue
                event = current.current_event()
                assert event is not None
                available = current.available_choices(event)
                expanded += 1
                if not available:
                    current.issue("all_choices_disabled", "Все варианты события недоступны.", event["id"])
                    current.finished = True
                    completed.append(current)
                    continue
                for choice in available:
                    child = current.clone()
                    try:
                        child.step(choice["id"])
                    except StopIteration:
                        pass
                    generated += 1
                    local.append(child)
            if guard >= MAX_STEPS:
                raise HarnessError("beam: превышен лимит внутри акта")
            frontier.extend(completed)
        if not frontier:
            break
        unique: dict[str, Campaign] = {}
        for node in frontier:
            if node.ending and node.ending["type"] == "victory":
                return {
                    "marker": MARKER, "country": country, "seed": seed, "status": "VICTORY_FOUND",
                    "proof_scope": "найден конкретный путь в reference-модели; невозможность Unity Core не проверялась",
                    "expanded_states": expanded, "generated_states": generated, "beam_width": beam_width,
                    "result": node.result(),
                }
            key = canonical_hash(node.snapshot())
            if key not in unique or heuristic(node) > heuristic(unique[key]):
                unique[key] = node
        ranked = sorted(unique.values(), key=lambda node: (-heuristic(node), canonical_hash(node.history)))
        best = ranked[0]
        beam = ranked[:beam_width]
        if act_index < 7:
            for node in beam:
                if not node.finished:
                    node.act_index += 1
                    node.act_started = False
                    node.act_completed = False
                    node.start_act()
            beam = [node for node in beam if not node.finished or (node.ending and node.ending["type"] == "victory")]
    return {
        "marker": MARKER, "country": country, "seed": seed, "status": "NOT_FOUND_WITHIN_BUDGET",
        "proof_scope": "не найдено в исследованном beam-бюджете; это не доказательство невозможности",
        "expanded_states": expanded, "generated_states": generated, "beam_width": beam_width,
        "result": best.result() if best else None,
    }


def readiness_upper_bound(content: Content) -> dict[str, Any]:
    """Консервативная верхняя граница ДО лунного выбора для текущего draft.

    Учитываются все не-лунные события, даже потенциально недостижимые; поэтому
    граница не занижает возможности. Отрицательные add отбрасываются вверх.
    """
    initial = next(item["initial"] for item in content.data["run_variables"] if item["path"] == "run.lunar_readiness")
    contributions: list[dict[str, Any]] = []
    for event in content.events.values():
        if event["id"] == "evt_lunar_point_dawn":
            continue
        best = 0.0
        best_outcome = None
        for choice in event["choices"]:
            for outcome in choice["outcomes"]:
                value = 0.0
                supported = True
                for effect in outcome["effects"]:
                    if effect["kind"] != "variable" or effect["target"] != "run.lunar_readiness":
                        continue
                    if effect["operation"] != "add":
                        supported = False
                        break
                    raw = effect["value"]
                    value += max(0.0, finite(raw if isinstance(raw, (int, float)) else raw["max"], "readiness upper bound"))
                if supported and value > best:
                    best, best_outcome = value, outcome["id"]
        if best > 0:
            contributions.append({"source": event["id"], "outcome_id": best_outcome, "maximum_add": best})
    coalition_best = 0.0
    coalition_id = None
    for coalition in content.coalitions.values():
        value = 0.0
        supported = True
        for effect in coalition.get("benefits", []):
            if effect["kind"] != "variable" or effect["target"] != "run.lunar_readiness":
                continue
            if effect["operation"] != "add":
                supported = False
                break
            raw = effect["value"]
            value += max(0.0, finite(raw if isinstance(raw, (int, float)) else raw["max"], "coalition readiness bound"))
        if supported and value > coalition_best:
            coalition_best, coalition_id = value, coalition["id"]
    if coalition_best > 0:
        contributions.append({"source": coalition_id, "maximum_add": coalition_best, "note": "benefits применяются не более одного раза в reference"})
    maximum = finite(initial, "initial readiness") + sum(item["maximum_add"] for item in contributions)
    thresholds = {}
    lunar = content.events["evt_lunar_point_dawn"]
    for choice in lunar["choices"]:
        success_thresholds = []
        for outcome in choice["outcomes"]:
            if any(effect["kind"] == "flag" and effect["path"] == "flags.mission_success" and effect["operation"] == "set" for effect in outcome["effects"]):
                condition = outcome.get("when", {})
                if condition.get("kind") == "compare" and condition.get("left", {}).get("path") == "run.lunar_readiness" and condition.get("operator") == ">=":
                    success_thresholds.append(condition["right"]["value"])
        if success_thresholds:
            thresholds[choice["id"]] = min(success_thresholds)
    return {
        "marker": MARKER, "scope": "консервативная граница до выбора evt_lunar_point_dawn для всех стран и seed",
        "initial": initial, "contributions": contributions, "maximum_before_lunar_choice": maximum,
        "success_thresholds": thresholds,
        "all_success_thresholds_exceed_bound": bool(thresholds) and all(maximum < threshold for threshold in thresholds.values()),
    }


def collect_deadline_warnings(content: Content) -> list[dict[str, str]]:
    import re
    warnings = []
    for code in COUNTRIES:
        for objective in content.data["countries"][code]["starting_objectives"]:
            text = localized(objective["text"])
            match = re.search(r"акт[ау]?\s+(\d+)", text, re.IGNORECASE)
            warnings.append({
                "marker": MARKER, "country": code, "objective_id": objective["id"],
                "deadline_act_from_text": match.group(1) if match else "not_machine_readable",
                "text": text,
            })
    return warnings


def write_json(path: Path, value: Any) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, sort_keys=True, indent=2, allow_nan=False) + "\n", encoding="utf-8", newline="\n")


def main() -> int:
    game_root = Path(__file__).resolve().parents[1]
    parser = argparse.ArgumentParser(description="REFERENCE_NOT_UNITY: прогнать scenario-draft.json без Unity")
    parser.add_argument("scenario", nargs="?", type=Path, default=game_root / "content" / "scenario-draft.json")
    parser.add_argument("--output", type=Path, default=game_root / "QA" / "headless-campaign-report.json")
    parser.add_argument("--seeds", type=int, nargs="+", default=list(DEFAULT_SEEDS))
    parser.add_argument("--beam-width", type=int, default=64)
    args = parser.parse_args()
    if not args.seeds or len(set(args.seeds)) != len(args.seeds) or args.beam_width < 1:
        print("ОШИБКА: seeds должны быть уникальны, beam-width >= 1", file=sys.stderr)
        return 2
    try:
        raw = args.scenario.read_bytes()
        data = json.loads(raw.decode("utf-8"), object_pairs_hook=reject_duplicate_keys, parse_constant=reject_constant)
        if not isinstance(data, dict):
            raise ValueError("корень JSON не объект")
        assert_finite_tree(data)
        content = Content(data)
        runs: list[dict[str, Any]] = []
        failures: list[dict[str, Any]] = []
        nondeterministic: list[dict[str, Any]] = []
        for country in COUNTRIES:
            for strategy in STRATEGIES:
                for seed in args.seeds:
                    first = Campaign(content, country, seed, strategy).run().result()
                    second = Campaign(content, country, seed, strategy).run().result()
                    first["deterministic_replay"] = first["state_hash"] == second["state_hash"]
                    first["replay_state_hash"] = second["state_hash"]
                    if not first["deterministic_replay"]:
                        nondeterministic.append({"marker": MARKER, "country": country, "strategy": strategy, "seed": seed, "first": first["state_hash"], "second": second["state_hash"]})
                    runs.append(first)
                    failures.extend(first["issues"])
        victories = {(run["country"], run["seed"]) for run in runs if run["ending_type"] == "victory"}
        readiness_bound = readiness_upper_bound(content)
        searches = []
        for country in COUNTRIES:
            for seed in args.seeds:
                if (country, seed) in victories:
                    searches.append({
                        "marker": MARKER, "country": country, "seed": seed, "status": "VICTORY_FOUND_BY_STRATEGY",
                        "proof_scope": "обычная стратегия уже нашла победу; дополнительный поиск не требовался",
                        "expanded_states": 0, "generated_states": 0, "beam_width": 0,
                    })
                else:
                    search = search_victory(content, country, seed, args.beam_width)
                    if search["status"] == "NOT_FOUND_WITHIN_BUDGET" and readiness_bound["all_success_thresholds_exceed_bound"]:
                        search["status"] = "PROVEN_UNREACHABLE_IN_REFERENCE"
                        search["proof_scope"] = "статическая верхняя граница готовности ниже всех порогов успеха; доказательство относится только к этой reference-модели"
                        search["readiness_upper_bound"] = readiness_bound["maximum_before_lunar_choice"]
                    searches.append(search)
                    if search.get("result"):
                        failures.extend(search["result"]["issues"])
        no_victory = [item for item in searches if item["status"] == "NOT_FOUND_WITHIN_BUDGET"]
        warnings = collect_deadline_warnings(content)
        summary_by_country = {}
        for country in COUNTRIES:
            owned = [run for run in runs if run["country"] == country]
            summary_by_country[country] = {
                "runs": len(owned), "passed": sum(run["status"] == "PASS" for run in owned),
                "victories": sum(run["ending_type"] == "victory" for run in owned),
                "endings": dict(sorted(Counter(run["ending_id"] for run in owned).items())),
                "issues": sum(len(run["issues"]) for run in owned),
            }
        status = "FAIL" if failures or nondeterministic else "PASS_WITH_WARNINGS" if no_victory or warnings else "PASS"
        report = {
            "marker": MARKER,
            "disclaimer": "Независимая Python reference-модель scenario-draft.json. C# Core, Unity Editor и Unity player не выполнялись; поведение Unity этим отчётом не доказано.",
            "status": status,
            "scenario": {"path": str(args.scenario.resolve()), "sha256": hashlib.sha256(raw).hexdigest(), "stats": content.stats()},
            "configuration": {
                "countries": list(COUNTRIES), "strategies": list(STRATEGIES), "seeds": args.seeds,
                "runs": len(runs), "deterministic_replays": len(runs), "max_steps": MAX_STEPS,
                "max_pending": MAX_PENDING, "max_scheduled": MAX_SCHEDULED,
                "victory_search": {"type": "deterministic_beam", "beam_width": args.beam_width, "runs": sum("expanded_states" in item and item["expanded_states"] > 0 for item in searches)},
            },
            "policies": {
                "event_order": "scheduled due, затем act_enter/run_start; вес по убыванию, id как tie-break; все eligible события разрешаются",
                "objectives": "основная оценка целей только после акта 8; сроки из текста не являются машинным контрактом и перечислены отдельными warnings",
                "coalitions": "адаптер: choice tag coalition + coalition_committed выбирает первую подходящую preferred коалицию, formation_when обязателен; benefits применяются один раз; obligations только coalition_fulfill",
                "rng": "BLAKE2b(seed|country|event|choice|outcome|effect index), uniform/triangular inverse CDF, round_to с половиной к +Infinity",
                "time": "акт-модель; month показывает одну из трех позиций акта; месячная экономика C# не импортируется",
                "clamp": "явные границы scenario; каждое срабатывание подсчитывается; NaN/Infinity являются harness errors",
                "schedule": "due_act = source_act + delay_acts; дубликаты одного события объединяются с ранним сроком; перенос в act_id цели",
                "ending": "priority по убыванию, id tie-break; base_when, require_country_victory и country_when проверяются после финальной оценки целей",
            },
            "summary": {"runs": len(runs), "passed": sum(run["status"] == "PASS" for run in runs), "victories": sum(run["ending_type"] == "victory" for run in runs), "failures": len(failures), "nondeterministic": len(nondeterministic), "by_country": summary_by_country},
            "runs": runs,
            "victory_search": searches,
            "readiness_upper_bound": readiness_bound,
            "objective_deadline_warnings": warnings,
            "nondeterministic": nondeterministic,
            "failures": failures,
        }
        write_json(args.output, report)
        print(f"{MARKER}: {len(runs)} прогонов, {len(COUNTRIES)} стран, {len(STRATEGIES)} стратегий, {len(args.seeds)} seed.")
        print(f"Итог: {status}; побед {report['summary']['victories']}; failures {len(failures)}; не найдено побед в beam {len(no_victory)}; статически недостижимо {sum(item['status'] == 'PROVEN_UNREACHABLE_IN_REFERENCE' for item in searches)}.")
        print(f"Отчёт: {args.output.resolve()}")
        return 1 if status == "FAIL" else 0
    except (OSError, UnicodeError, json.JSONDecodeError, ValueError, HarnessError, KeyError, TypeError, AttributeError, OverflowError) as exc:
        print(f"HARNESS ERROR ({MARKER}): {type(exc).__name__}: {exc}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
