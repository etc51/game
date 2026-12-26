#!/usr/bin/env python3
"""Standalone C# Core compile/run driver. Never starts Unity or a player build."""

from __future__ import annotations

import datetime
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
from typing import Dict, List, Optional, Tuple


TOOL_DIR = Path(__file__).resolve().parent
GAME_DIR = TOOL_DIR.parent.parent
PROJECT_DIR = GAME_DIR / "SovereignVector"
CORE_DIR = PROJECT_DIR / "Assets" / "Scripts" / "Core"
DIFFICULTY_DIR = PROJECT_DIR / "Assets" / "Scripts" / "Difficulty"
TEST_FILE = PROJECT_DIR / "Assets" / "Tests" / "Core" / "CoreSelfTests.cs"
STUB_FILE = TOOL_DIR / "UnityEngineStubs.cs"
HARNESS_FILE = TOOL_DIR / "CoreStandaloneHarness.cs"
UNITY_DATA_DIR = Path(r"C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Data")
UNITY_ROSLYN_CSC = UNITY_DATA_DIR / "MonoBleedingEdge" / "lib" / "mono" / "msbuild" / "Current" / "bin" / "Roslyn" / "csc.exe"
UNITY_MONO_45_CSC = UNITY_DATA_DIR / "MonoBleedingEdge" / "lib" / "mono" / "4.5" / "csc.exe"
LEGACY_CSC = Path(r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe")
COMPILER_CANDIDATES = [UNITY_ROSLYN_CSC, UNITY_MONO_45_CSC, LEGACY_CSC]
COMPILER_OVERRIDE = os.environ.get("SOVEREIGN_CORE_CSC", "").strip()
COMPILER = Path(COMPILER_OVERRIDE) if COMPILER_OVERRIDE else next(
    (path for path in COMPILER_CANDIDATES if path.is_file()), LEGACY_CSC)
MONO_OVERRIDE = os.environ.get("SOVEREIGN_CORE_MONO_HOST", "").strip()
UNITY_MONO_HOST = UNITY_DATA_DIR / "MonoBleedingEdge" / "bin" / "mono.exe"
MONO_HOST = Path(MONO_OVERRIDE) if MONO_OVERRIDE else UNITY_MONO_HOST
FORCE_MONO = os.environ.get("SOVEREIGN_CORE_USE_MONO", "").strip().lower() in ("1", "true", "yes")
PRIMARY_EXE = TOOL_DIR / "CoreStandalone.exe"
FALLBACK_EXE = TOOL_DIR / "CoreStandalone.MatrixOnly.exe"
HARNESS_REPORT = TOOL_DIR / "harness-result.json"
SAVE_SANDBOX = TOOL_DIR / "save_sandbox"
FINAL_REPORT = GAME_DIR / "QA" / "core-standalone-report.json"
REFERENCES = ["System.dll", "System.Core.dll", "System.Runtime.Serialization.dll"]
ERROR_RE = re.compile(r":\s*error\s+CS\d+\s*:", re.IGNORECASE)
WARNING_RE = re.compile(r":\s*warning\s+CS\d+\s*:", re.IGNORECASE)


def utc_now() -> str:
    return datetime.datetime.now(datetime.timezone.utc).isoformat()


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def source_record(path: Path, role: str) -> Dict[str, object]:
    return {
        "path": str(path.resolve()),
        "role": role,
        "bytes": path.stat().st_size,
        "sha256_before": sha256(path),
        "sha256_after": "",
    }


def decode_process_output(data: object) -> str:
    if data is None:
        return ""
    if isinstance(data, str):
        return data
    raw = bytes(data)
    try:
        return raw.decode("utf-8")
    except UnicodeDecodeError:
        # Localized legacy csc.exe writes the console OEM code page (cp866 here).
        try:
            return raw.decode("cp866")
        except UnicodeDecodeError:
            return raw.decode("cp1251", errors="replace")


def run_process(command: List[str], log_path: Path, timeout: Optional[int] = None) -> Dict[str, object]:
    try:
        completed = subprocess.run(
            [str(item) for item in command],
            stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,
            stdin=subprocess.DEVNULL,
            timeout=timeout,
            check=False,
            cwd=str(TOOL_DIR),
        )
        output = decode_process_output(completed.stdout)
        exit_code = completed.returncode
        timed_out = False
    except subprocess.TimeoutExpired as exception:
        output = decode_process_output(exception.stdout)
        output += "\nTIMEOUT: process exceeded %s seconds." % timeout
        exit_code = 124
        timed_out = True
    log_path.write_text(output, encoding="utf-8")
    return {
        "command": [str(item) for item in command],
        "command_line": subprocess.list2cmdline([str(item) for item in command]),
        "exit_code": exit_code,
        "timed_out": timed_out,
        "output": output,
        "log_path": str(log_path.resolve()),
        "compile_errors": len(ERROR_RE.findall(output)),
        "compile_warnings": len(WARNING_RE.findall(output)),
    }


def compile_sources(sources: List[Path], output_exe: Path, log_name: str) -> Dict[str, object]:
    arguments = ["/nologo", "/target:exe", "/out:" + str(output_exe)]
    arguments.extend("/reference:" + reference for reference in REFERENCES)
    arguments.extend(str(path.resolve()) for path in sources)
    if FORCE_MONO:
        result = run_process([str(MONO_HOST), str(COMPILER)] + arguments, TOOL_DIR / log_name)
        result["host_mode"] = "unity_mono_forced"
        result["direct_attempt"] = None
        return result

    result = run_process([str(COMPILER)] + arguments, TOOL_DIR / log_name)
    result["host_mode"] = "direct"
    result["direct_attempt"] = None
    # Retry only host/startup failures; real C# diagnostics must remain authoritative.
    if result["exit_code"] != 0 and result["compile_errors"] == 0 and MONO_HOST.is_file():
        mono_log = str(Path(log_name).with_suffix("")) + "-mono.log"
        mono_result = run_process([str(MONO_HOST), str(COMPILER)] + arguments, TOOL_DIR / mono_log)
        mono_result["host_mode"] = "unity_mono_after_direct_host_failure"
        mono_result["direct_attempt"] = result
        return mono_result
    return result


def empty_results() -> Dict[str, object]:
    return {
        "schema_version": "core-standalone-harness-v1",
        "python_reference_used": False,
        "self_tests_available": False,
        "self_tests_unavailable_reason": "Harness did not produce a readable result.",
        "run_all": {"name": "CoreSelfTests.RunAll", "passed": False},
        "self_tests_total": 0,
        "self_tests_passed": 0,
        "self_tests_failed": 0,
        "self_tests": [],
        "regression_total": 0,
        "regression_passed": 0,
        "regression_failed": 0,
        "regression_tests": [],
        "matrix": {
            "campaigns_total": 0,
            "campaigns_passed": 0,
            "campaigns_failed": 0,
            "replays_total": 0,
            "replays_passed": 0,
            "replays_failed": 0,
            "save_load_total": 0,
            "save_load_passed": 0,
            "save_load_failed": 0,
            "pairs_total": 0,
            "pairs_passed": 0,
            "pairs_failed": 0,
            "passed": False,
            "cases": [],
            "endings": [],
        },
        "core_execution_passed": False,
        "limitations": [],
    }


def main() -> int:
    started = utc_now()
    core_sources = sorted(CORE_DIR.glob("*.cs"), key=lambda path: path.name.lower())
    difficulty_sources = sorted(DIFFICULTY_DIR.glob("*.cs"), key=lambda path: path.name.lower())
    required = core_sources + difficulty_sources + [TEST_FILE, STUB_FILE, HARNESS_FILE, Path(__file__).resolve()]
    missing = [str(path) for path in required if not path.is_file()]
    if not COMPILER.is_file():
        missing.append(str(COMPILER))
    if missing:
        report = empty_results()
        report.update({
            "schema_version": "core-standalone-report-v1",
            "started_utc": started,
            "finished_utc": utc_now(),
            "status": "failed",
            "verification_passed": False,
            "missing_required_files": missing,
            "python_reference_used": False,
        })
        FINAL_REPORT.parent.mkdir(parents=True, exist_ok=True)
        FINAL_REPORT.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
        print("Missing required files: " + "; ".join(missing), file=sys.stderr)
        return 1

    records: List[Dict[str, object]] = []
    for path in core_sources:
        records.append(source_record(path, "Core"))
    for path in difficulty_sources:
        records.append(source_record(path, "Difficulty"))
    records.append(source_record(TEST_FILE, "CoreSelfTests"))
    records.append(source_record(STUB_FILE, "StandaloneStub"))
    records.append(source_record(HARNESS_FILE, "StandaloneHarness"))
    records.append(source_record(Path(__file__).resolve(), "PythonRunner"))

    primary_sources = core_sources + difficulty_sources + [TEST_FILE, STUB_FILE, HARNESS_FILE]
    primary = compile_sources(primary_sources, PRIMARY_EXE, "compile-primary.log")
    fallback: Optional[Dict[str, object]] = None
    selected_exe = PRIMARY_EXE
    execution: Optional[Dict[str, object]] = None

    if primary["exit_code"] == 0:
        execution = run_process(
            [str(PRIMARY_EXE.resolve()), str(HARNESS_REPORT.resolve()), str(SAVE_SANDBOX.resolve())],
            TOOL_DIR / "execution.log",
            timeout=600,
        )
    else:
        # Preserve the real self-test compile failure, but still execute the unchanged Core matrix.
        fallback_sources = core_sources + difficulty_sources + [STUB_FILE, HARNESS_FILE]
        fallback = compile_sources(fallback_sources, FALLBACK_EXE, "compile-matrix-only.log")
        selected_exe = FALLBACK_EXE
        if fallback["exit_code"] == 0:
            execution = run_process(
                [str(FALLBACK_EXE.resolve()), str(HARNESS_REPORT.resolve()), str(SAVE_SANDBOX.resolve())],
                TOOL_DIR / "execution-matrix-only.log",
                timeout=600,
            )

    results = empty_results()
    harness_read_error = ""
    if HARNESS_REPORT.is_file():
        try:
            results = json.loads(HARNESS_REPORT.read_text(encoding="utf-8-sig"))
        except Exception as exception:  # Preserve an actual malformed/unreadable harness result.
            harness_read_error = repr(exception)
    else:
        harness_read_error = "Harness result file does not exist."

    declared_self_tests = re.findall(
        r"(?m)^\s*public\s+static\s+void\s+(\w+)\s*\(\s*\)",
        TEST_FILE.read_text(encoding="utf-8-sig"),
    )
    declared_self_tests = [name for name in declared_self_tests if name != "RunAll"]

    source_snapshot_stable = True
    for record, path in zip(records, required):
        after = sha256(path)
        record["sha256_after"] = after
        if after != record["sha256_before"]:
            source_snapshot_stable = False
        record["compiled_primary"] = path in primary_sources
        record["compiled_matrix_fallback"] = bool(fallback is not None and path in (core_sources + difficulty_sources + [STUB_FILE, HARNESS_FILE]))

    limitations = list(results.get("limitations", []))
    for limitation in [
        "Python reference не использовался и не был источником результатов.",
        "Standalone-запуск не подтверждает Unity/JsonUtility parity.",
        "Unity Editor, Unity player, render и player-сборки не запускались.",
    ]:
        if limitation not in limitations:
            limitations.append(limitation)

    primary_compile_ok = primary["exit_code"] == 0
    execution_ok = bool(execution is not None and execution["exit_code"] == 0)
    harness_ok = bool(results.get("core_execution_passed", False))
    verification_passed = primary_compile_ok and execution_ok and harness_ok and source_snapshot_stable and not harness_read_error
    if not source_snapshot_stable:
        status = "source_changed_requires_rerun"
    elif verification_passed:
        status = "passed"
    else:
        status = "failed"

    observed_defects: List[Dict[str, str]] = []
    if not primary_compile_ok:
        observed_defects.append({
            "kind": "compile",
            "summary": "Primary compilation including actual CoreSelfTests.cs failed.",
            "evidence": str((TOOL_DIR / "compile-primary.log").resolve()),
        })
    for test in results.get("self_tests", []):
        if not test.get("passed", False):
            observed_defects.append({
                "kind": "self_test",
                "summary": str(test.get("name", "unnamed")) + ": " + str(test.get("message", "")),
                "evidence": str(test.get("stack_trace", "")),
            })
    for test in results.get("regression_tests", []):
        if not test.get("passed", False):
            observed_defects.append({
                "kind": "standalone_regression",
                "summary": str(test.get("name", "unnamed")) + ": " + str(test.get("message", "")),
                "evidence": str(test.get("stack_trace", "")),
            })
    matrix = results.get("matrix", {})
    for pair in matrix.get("cases", []):
        if not pair.get("passed", False):
            observed_defects.append({
                "kind": "matrix",
                "summary": "%s/%s/%s: %s" % (
                    pair.get("iso3", ""), pair.get("difficulty", ""), pair.get("strategy", ""),
                    pair.get("comparison_error", ""),
                ),
                "evidence": str(pair.get("baseline", {}).get("stack_trace", "")),
            })

    final = dict(results)
    final.update({
        "schema_version": "core-standalone-report-v1",
        "started_utc": started,
        "finished_utc": utc_now(),
        "status": status,
        "verification_passed": verification_passed,
        "core_matrix_execution_passed": bool(matrix.get("passed", False)),
        "blocked_reason": (
            "Компиляция не создала EXE; self-tests и matrix/replay/save-load не запускались. См. полные compiler diagnostics."
            if not primary_compile_ok and not execution else ""
        ),
        "compiler_path": str(COMPILER),
        "compiler_exists": COMPILER.is_file(),
        "compiler_candidates": [str(path) for path in COMPILER_CANDIDATES],
        "compiler_env_override": COMPILER_OVERRIDE,
        "mono_host_path": str(MONO_HOST),
        "mono_host_env_override": MONO_OVERRIDE,
        "mono_host_forced": FORCE_MONO,
        "runner_path": str(Path(__file__).resolve()),
        "runner_command": subprocess.list2cmdline([str(Path(sys.executable).resolve()), str(Path(__file__).resolve())]),
        "selected_executable": str(selected_exe.resolve()) if execution is not None else "",
        "compilation": {
            "primary": primary,
            "matrix_only_fallback": fallback,
            "primary_includes_actual_core_self_tests": True,
            "fallback_reason": "Primary failed; fallback excludes only CoreSelfTests.cs to execute unchanged Core." if fallback is not None else "",
        },
        "execution": execution,
        "harness_result_path": str(HARNESS_REPORT.resolve()),
        "harness_read_error": harness_read_error,
        "source_snapshot_stable": source_snapshot_stable,
        "self_tests_declared_total": len(declared_self_tests),
        "self_tests_declared_names": declared_self_tests,
        "self_tests_executed_total": int(results.get("self_tests_total", 0)),
        "sources": records,
        "observed_defects": observed_defects,
        "python_reference_used": False,
        "limitations": limitations,
    })
    FINAL_REPORT.parent.mkdir(parents=True, exist_ok=True)
    FINAL_REPORT.write_text(json.dumps(final, ensure_ascii=False, indent=2), encoding="utf-8")

    print("PRIMARY_COMPILE_EXIT=%s ERRORS=%s WARNINGS=%s" % (
        primary["exit_code"], primary["compile_errors"], primary["compile_warnings"]))
    if fallback is not None:
        print("MATRIX_FALLBACK_COMPILE_EXIT=%s ERRORS=%s WARNINGS=%s" % (
            fallback["exit_code"], fallback["compile_errors"], fallback["compile_warnings"]))
    if execution is not None:
        print("EXECUTION_EXIT=%s LOG=%s" % (execution["exit_code"], execution["log_path"]))
        print(execution["output"])
    print("SELF_TESTS=%s/%s" % (results.get("self_tests_passed", 0), results.get("self_tests_total", 0)))
    print("MATRIX_PAIRS=%s/%s REPLAYS=%s/%s SAVE_LOAD=%s/%s" % (
        matrix.get("pairs_passed", 0), matrix.get("pairs_total", 0),
        matrix.get("replays_passed", 0), matrix.get("replays_total", 0),
        matrix.get("save_load_passed", 0), matrix.get("save_load_total", 0)))
    print("SOURCE_SNAPSHOT_STABLE=%s" % source_snapshot_stable)
    print("VERIFICATION_PASSED=%s" % verification_passed)
    print("REPORT=%s" % FINAL_REPORT.resolve())
    if not source_snapshot_stable:
        return 3
    return 0 if verification_passed else 1


if __name__ == "__main__":
    sys.exit(main())
