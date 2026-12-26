#!/usr/bin/env python3
"""Compile Sovereign Vector production C# against installed Unity managed DLLs.

This script never starts Unity Editor, a player, a scene, or a renderer.
Run from any directory:
    python game/tools/runtime_compile/compile_runtime.py
"""

from __future__ import annotations

import argparse
import datetime as dt
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
from typing import Iterable

DEFAULT_UNITY_EDITOR = Path(
    r"C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor"
)
TOOLS_DIR = Path(__file__).resolve().parent
GAME_ROOT = Path(__file__).resolve().parents[2]
PROJECT_ROOT = GAME_ROOT / "SovereignVector"
SCRIPTS_ROOT = PROJECT_ROOT / "Assets" / "Scripts"
REPORT_PATH = GAME_ROOT / "QA" / "runtime-compile-report.json"
ASSEMBLY_NAME = "SovereignVector.Runtime"
OUTPUT_PATH = TOOLS_DIR / f"{ASSEMBLY_NAME}.dll"
PENDING_OUTPUT_PATH = TOOLS_DIR / f"{ASSEMBLY_NAME}.pending.dll"
SOURCES_PATH = TOOLS_DIR / "sources.txt"
REFERENCES_PATH = TOOLS_DIR / "references.txt"
RESPONSE_PATH = TOOLS_DIR / "compile.rsp"
COMPILE_LOG_PATH = TOOLS_DIR / "compile.log"
DEFINES = (
    "UNITY_6000",
    "UNITY_6000_3",
    "UNITY_6000_3_29",
    "UNITY_64",
    "UNITY_STANDALONE",
    "UNITY_STANDALONE_WIN",
)
FRAMEWORK_REFERENCES = (
    "mscorlib.dll",
    "System.dll",
    "System.Core.dll",
    "System.Numerics.dll",
    "System.Numerics.Vectors.dll",
    "System.Runtime.Serialization.dll",
    "System.Xml.dll",
    "System.Xml.Linq.dll",
    "Facades/netstandard.dll",
)
PACKAGE_REFERENCES = (
    "Unity.InputSystem.dll",
    "Unity.InputSystem.ForUI.dll",
    "Unity.TextMeshPro.dll",
    "UnityEngine.UI.dll",
)
DIAGNOSTIC_WITH_LOCATION = re.compile(
    r"^(?P<file>.*?)\((?P<line>\d+),(?P<column>\d+)\):\s+"
    r"(?P<severity>error|warning)\s+(?P<code>[A-Za-z]+\d+):\s*"
    r"(?P<message>.*)$"
)
DIAGNOSTIC_WITHOUT_LOCATION = re.compile(
    r"^(?P<severity>error|warning)\s+(?P<code>[A-Za-z]+\d+):\s*"
    r"(?P<message>.*)$"
)


def relative_posix(path: Path, root: Path) -> str:
    return path.resolve().relative_to(root.resolve()).as_posix()


def quote_response_argument(argument: str) -> str:
    if not argument or any(character.isspace() for character in argument):
        return '"' + argument.replace('"', '\\"') + '"'
    return argument


def production_sources() -> list[Path]:
    sources = []
    for path in SCRIPTS_ROOT.rglob("*.cs"):
        relative = path.relative_to(SCRIPTS_ROOT)
        excluded_parts = {"Editor", "Tests"}
        if any(part in excluded_parts for part in relative.parts):
            continue
        sources.append(path.resolve())
    return sorted(sources, key=lambda path: relative_posix(path, PROJECT_ROOT).lower())


def unity_references(unity_editor: Path) -> list[Path]:
    framework_dir = (
        unity_editor
        / "Data"
        / "MonoBleedingEdge"
        / "lib"
        / "mono"
        / "4.7.1-api"
    )
    engine_dir = unity_editor / "Data" / "Managed" / "UnityEngine"
    script_assemblies_dir = PROJECT_ROOT / "Library" / "ScriptAssemblies"

    references = [framework_dir / name for name in FRAMEWORK_REFERENCES]
    references.extend(sorted(engine_dir.glob("UnityEngine*.dll")))
    references.extend(script_assemblies_dir / name for name in PACKAGE_REFERENCES)

    resolved = [path.resolve() for path in references]
    missing = [str(path) for path in resolved if not path.is_file()]
    if missing:
        raise FileNotFoundError(
            "Required managed references are missing:\n" + "\n".join(missing)
        )
    if any("UnityEditor" in path.name for path in resolved):
        raise RuntimeError("UnityEditor reference detected in the runtime library inputs")
    return resolved


def compiler_version(mono_host: Path, compiler: Path) -> str:
    result = subprocess.run(
        [str(mono_host), str(compiler), "-version"],
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        text=True,
        encoding="utf-8",
        errors="replace",
        check=False,
    )
    if result.returncode != 0:
        raise RuntimeError(
            f"Compiler version check exited {result.returncode}:\n{result.stdout}"
        )
    return result.stdout.strip()


def write_lines(path: Path, lines: Iterable[str]) -> None:
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def response_arguments(
    sources: list[Path], references: list[Path]
) -> list[str]:
    arguments = [
        "-nologo",
        "-preferreduilang:en-US",
        "-target:library",
        "-platform:anycpu",
        "-langversion:9.0",
        "-nullable:disable",
        "-nostdlib+",
        "-optimize+",
        "-warn:4",
        "-define:" + ";".join(DEFINES),
        f"-out:{PENDING_OUTPUT_PATH}",
    ]
    arguments.extend(f"-reference:{path}" for path in references)
    arguments.extend(str(path) for path in sources)
    return arguments


def parse_diagnostics(output: str) -> list[dict[str, object]]:
    diagnostics = []
    for raw_line in output.splitlines():
        line = raw_line.strip()
        match = DIAGNOSTIC_WITH_LOCATION.match(line)
        if match:
            item: dict[str, object] = match.groupdict()
            item["line"] = int(item["line"])
            item["column"] = int(item["column"])
            diagnostics.append(item)
            continue
        match = DIAGNOSTIC_WITHOUT_LOCATION.match(line)
        if match:
            item = match.groupdict()
            item.update({"file": None, "line": None, "column": None})
            diagnostics.append(item)
    return diagnostics


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--unity-editor",
        type=Path,
        default=DEFAULT_UNITY_EDITOR,
        help="Path to the installed Unity Editor directory (no Unity process is started).",
    )
    args = parser.parse_args()
    unity_editor = args.unity_editor.resolve()
    mono_host = unity_editor / "Data" / "MonoBleedingEdge" / "bin" / "mono.exe"
    compiler = (
        unity_editor
        / "Data"
        / "MonoBleedingEdge"
        / "lib"
        / "mono"
        / "msbuild"
        / "Current"
        / "bin"
        / "Roslyn"
        / "csc.exe"
    )
    for required in (mono_host, compiler, SCRIPTS_ROOT):
        if not required.exists():
            raise FileNotFoundError(f"Required compiler input does not exist: {required}")

    TOOLS_DIR.mkdir(parents=True, exist_ok=True)
    REPORT_PATH.parent.mkdir(parents=True, exist_ok=True)

    sources = production_sources()
    if not sources:
        raise RuntimeError(f"No production C# sources found under {SCRIPTS_ROOT}")
    references = unity_references(unity_editor)
    version = compiler_version(mono_host, compiler)

    source_names = [relative_posix(path, PROJECT_ROOT) for path in sources]
    reference_names = [str(path) for path in references]
    write_lines(SOURCES_PATH, source_names)
    write_lines(REFERENCES_PATH, reference_names)
    arguments = response_arguments(sources, references)
    write_lines(
        RESPONSE_PATH, (quote_response_argument(item) for item in arguments)
    )

    invocation = [str(mono_host), str(compiler), f"@{RESPONSE_PATH}"]
    started_utc = dt.datetime.now(dt.timezone.utc)
    completed = subprocess.run(
        invocation,
        cwd=PROJECT_ROOT,
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        text=True,
        encoding="utf-8",
        errors="replace",
        check=False,
        env={**os.environ, "LANG": "en_US.UTF-8", "LC_ALL": "en_US.UTF-8"},
    )
    finished_utc = dt.datetime.now(dt.timezone.utc)
    compiler_output = completed.stdout

    if completed.returncode == 0:
        os.replace(PENDING_OUTPUT_PATH, OUTPUT_PATH)
    elif PENDING_OUTPUT_PATH.exists():
        # A failed compiler run is never reported as a produced assembly.
        PENDING_OUTPUT_PATH.unlink()

    attempt_logs = sorted(TOOLS_DIR.glob("attempt-*.log"))
    attempt_log = TOOLS_DIR / f"attempt-{len(attempt_logs) + 1:03d}.log"
    log_text = "\n".join(
        [
            "Sovereign Vector production runtime compilation",
            f"Started (UTC): {started_utc.isoformat()}",
            f"Finished (UTC): {finished_utc.isoformat()}",
            f"Compiler version: {version}",
            "Invocation: " + subprocess.list2cmdline(invocation),
            f"Response file: {RESPONSE_PATH}",
            f"Sources: {len(sources)} (listed in {SOURCES_PATH})",
            f"References: {len(references)} (listed in {REFERENCES_PATH})",
            "Defines: " + ";".join(DEFINES),
            "UNITY_EDITOR is intentionally not defined.",
            "",
            "----- Compiler output -----",
            compiler_output.rstrip(),
            "",
            f"Exact compiler exit code: {completed.returncode}",
            "",
        ]
    )
    COMPILE_LOG_PATH.write_text(log_text, encoding="utf-8")
    attempt_log.write_text(log_text, encoding="utf-8")

    diagnostics = parse_diagnostics(compiler_output)
    errors = [item for item in diagnostics if item["severity"] == "error"]
    warnings = [item for item in diagnostics if item["severity"] == "warning"]
    produced = completed.returncode == 0 and OUTPUT_PATH.is_file()
    report = {
        "schema_version": 1,
        "status": "succeeded" if produced else "failed",
        "started_utc": started_utc.isoformat(),
        "finished_utc": finished_utc.isoformat(),
        "duration_seconds": (finished_utc - started_utc).total_seconds(),
        "project_root": str(PROJECT_ROOT),
        "unity_version": "6000.3.29f1",
        "unity_editor_directory_used_for_dlls_only": str(unity_editor),
        "compiler": {
            "host": str(mono_host),
            "csc": str(compiler),
            "version": version,
            "invocation": invocation,
            "response_file": str(RESPONSE_PATH),
            "exact_exit_code": completed.returncode,
        },
        "scope": {
            "included_root": str(SCRIPTS_ROOT),
            "source_count": len(sources),
            "sources": source_names,
            "source_list_file": str(SOURCES_PATH),
            "excluded": [
                "Assets/Editor (not compiled)",
                "Assets/Tests (not compiled)",
                "Editor and Tests subdirectories below Assets/Scripts, if present",
            ],
            "defines": list(DEFINES),
            "unity_editor_defined": False,
        },
        "references": {
            "count": len(references),
            "files": reference_names,
            "reference_list_file": str(REFERENCES_PATH),
            "unity_editor_references": 0,
        },
        "result": {
            "assembly": str(OUTPUT_PATH) if produced else None,
            "assembly_produced": produced,
            "assembly_size_bytes": OUTPUT_PATH.stat().st_size if produced else None,
            "assembly_sha256": sha256(OUTPUT_PATH) if produced else None,
            "error_count": len(errors),
            "warning_count": len(warnings),
            "diagnostics": diagnostics,
            "compile_log": str(COMPILE_LOG_PATH),
            "attempt_log": str(attempt_log),
        },
        "limitations": [
            "This is a standalone Roslyn compile against the installed Unity managed DLLs, not a Unity Editor import or asset-database compilation.",
            "No Unity Editor, Unity player, scene, play mode, or renderer was started.",
            "The result validates C# compilation for the listed sources, references, and defines only; it does not validate Unity serialization, asset references, scene wiring, runtime behavior, or tests.",
            "Package DLLs are taken from the project's existing Library/ScriptAssemblies; no SDK or package was downloaded.",
        ],
    }
    REPORT_PATH.write_text(
        json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )

    print(compiler_output, end="")
    print(f"Compiler exit code: {completed.returncode}")
    print(f"Errors: {len(errors)}; warnings: {len(warnings)}")
    print(f"Report: {REPORT_PATH}")
    if produced:
        print(f"Assembly: {OUTPUT_PATH}")
    return completed.returncode


if __name__ == "__main__":
    try:
        sys.exit(main())
    except Exception as exception:
        print(f"Runtime compile runner failed: {exception}", file=sys.stderr)
        sys.exit(2)
