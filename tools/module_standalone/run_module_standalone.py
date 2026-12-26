"""Compile and execute Difficulty, International and Honors without Unity."""
from __future__ import annotations

import hashlib
import json
from datetime import datetime, timezone
from pathlib import Path
import subprocess
import time

TOOL_DIR = Path(__file__).resolve().parent
ROOT = TOOL_DIR.parents[1]
PROJECT = ROOT / "SovereignVector"
BUILD = TOOL_DIR / "build"
REPORT = ROOT / "QA" / "module-standalone-report.json"
CSC = Path(r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe")
FRAMEWORK = CSC.parent
HARNESS = TOOL_DIR / "StandaloneTestHarness.cs"

MODULES = (
    {
        "name": "Difficulty",
        "program": TOOL_DIR / "DifficultyProgram.cs",
        "sources": sorted((PROJECT / "Assets" / "Scripts" / "Difficulty").glob("*.cs")),
        "tests": [PROJECT / "Assets" / "Tests" / "Difficulty" / "DifficultySelfTests.cs"],
        "json_stub": False,
    },
    {
        "name": "International",
        "program": TOOL_DIR / "InternationalProgram.cs",
        "sources": sorted((PROJECT / "Assets" / "Scripts" / "International").glob("*.cs")),
        "tests": [PROJECT / "Assets" / "Tests" / "International" / "InternationalSelfTests.cs"],
        "json_stub": False,
    },
    {
        "name": "Honors",
        "program": TOOL_DIR / "HonorsProgram.cs",
        "sources": sorted((PROJECT / "Assets" / "Scripts" / "Honors").glob("*.cs")),
        "tests": [PROJECT / "Assets" / "Tests" / "Honors" / "HonorsSelfTests.cs"],
        "json_stub": True,
    },
)


def digest(path: Path) -> str:
    value = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            value.update(chunk)
    return value.hexdigest()


def invoke(command: list[str]) -> dict:
    started = time.perf_counter()
    completed = subprocess.run(
        command,
        cwd=str(ROOT),
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
        check=False,
    )
    return {
        "command": command,
        "returncode": completed.returncode,
        "stdout": completed.stdout,
        "stderr": completed.stderr,
        "durationMs": round((time.perf_counter() - started) * 1000, 3),
    }


def main() -> int:
    if not CSC.is_file():
        raise FileNotFoundError(str(CSC))
    BUILD.mkdir(parents=True, exist_ok=True)
    REPORT.parent.mkdir(parents=True, exist_ok=True)
    report = {
        "schemaVersion": 1,
        "generatedUtc": datetime.now(timezone.utc).isoformat(),
        "scope": "Standalone C# compile and self-tests; no Unity Editor, player or rendering",
        "root": str(ROOT),
        "compiler": str(CSC),
        "pythonRunner": str(TOOL_DIR / "run_module_standalone.py"),
        "unityExecution": {
            "editorStarted": False,
            "playerStarted": False,
            "renderingUsed": False,
        },
        "honorsJson": {
            "apiUsedByTests": "UnityEngine.JsonUtility",
            "implementation": "Standalone shim backed by DataContractJsonSerializer",
            "stubPath": str(TOOL_DIR / "JsonUtilityStub.cs"),
            "outsideAssets": True,
            "isUnityJsonUtility": False,
            "roundTripCoverage": "Public fields, nested DTOs, ordered lists, null, Unicode, exact re-serialization, plus Honors DeterminismAndJsonRoundTrip",
            "limitations": [
                "Not a Unity runtime and not evidence of Unity Editor/player compatibility",
                "prettyPrint is accepted but formatting is DataContractJsonSerializer formatting",
                "Only the DTO subset used by these tests is covered; no general Unity serialization semantics are claimed",
            ],
        },
        "method": "Each module's actual RunAll is invoked. Public/private test methods are then rerun independently for complete counts and exception stack traces; this diagnostic rerun does not replace RunAll.",
        "modules": [],
    }

    for module in MODULES:
        name = module["name"]
        executable = BUILD / f"{name}SelfTests.exe"
        raw_result = BUILD / f"{name}Result.json"
        sources = module["sources"] + module["tests"]
        if module["json_stub"]:
            sources.append(TOOL_DIR / "JsonUtilityStub.cs")
        sources.extend([HARNESS, module["program"]])
        sources = [path.resolve() for path in sources]
        before = {str(path): digest(path) for path in sources}
        entry = {
            "name": name,
            "sourceFiles": [str(path) for path in sources],
            "sourceHashesBefore": before,
            "executable": str(executable.resolve()),
            "rawResult": str(raw_result.resolve()),
        }
        compile_command = [
            str(CSC),
            "/nologo",
            "/target:exe",
            "/debug+",
            f"/out:{executable.resolve()}",
            f"/reference:{(FRAMEWORK / 'System.Runtime.Serialization.dll').resolve()}",
        ] + [str(path) for path in sources]
        entry["compile"] = invoke(compile_command)
        if entry["compile"]["returncode"] == 0:
            entry["run"] = invoke([str(executable.resolve()), str(raw_result.resolve())])
            if raw_result.is_file():
                entry["results"] = json.loads(raw_result.read_text(encoding="utf-8"))
            else:
                entry["results"] = None
        else:
            entry["run"] = None
            entry["results"] = None
        entry["sourceHashesAfter"] = {str(path): digest(path) for path in sources}
        entry["sourceFilesUnchanged"] = entry["sourceHashesAfter"] == before
        report["modules"].append(entry)

    compiled = [item for item in report["modules"] if item["compile"]["returncode"] == 0]
    executed = [item for item in compiled if item.get("results")]
    completed = [item for item in executed if item["results"]["RunAllCompleted"]]
    diagnostic_total = sum(item["results"]["DiagnosticTotal"] for item in executed)
    diagnostic_passed = sum(item["results"]["DiagnosticPassed"] for item in executed)
    diagnostic_failed = sum(item["results"]["DiagnosticFailed"] for item in executed)
    run_all_failures = []
    failures = []
    for item in executed:
        result = item["results"]
        if not result["RunAllCompleted"]:
            run_all_failures.append({
                "module": item["name"],
                "test": "RunAll",
                "exceptionType": result["RunAllExceptionType"],
                "message": result["RunAllMessage"],
                "stackTrace": result["RunAllStackTrace"],
            })
        for test in result["RunAllTests"]:
            if not test["Passed"]:
                run_all_failures.append({
                    "module": item["name"],
                    "test": test["Id"],
                    "exceptionType": test["ExceptionType"],
                    "message": test["Message"],
                    "stackTrace": test["StackTrace"],
                })
        for test in result["DiagnosticTests"]:
            if not test["Passed"]:
                failure = {
                    "module": item["name"],
                    "test": test["Id"],
                    "exceptionType": test["ExceptionType"],
                    "message": test["Message"],
                    "stackTrace": test["StackTrace"],
                }
                if item["name"] == "Difficulty" and test["Id"] == "EasyDoesNotGuaranteeLunarSuccess":
                    failure["minimalRecommendation"] = (
                        "Сверить ожидание с design/difficulty.md: clamp(base + 8, 5, 95) "
                        "для Easy.ApplyLunarReliability(0) даёт 8. Не менять production-формулу под устаревший тест."
                    )
                failures.append(failure)
        probe = result.get("ContractProbe")
        if probe and not probe["Passed"]:
            failures.append({
                "module": item["name"],
                "test": probe["Id"],
                "exceptionType": probe["ExceptionType"],
                "message": probe["Message"],
                "stackTrace": probe["StackTrace"],
            })
    report["summary"] = {
        "moduleCount": len(MODULES),
        "compileSucceeded": len(compiled),
        "compileFailed": len(MODULES) - len(compiled),
        "runAllCompleted": len(completed),
        "runAllFailed": len(executed) - len(completed),
        "diagnosticTotal": diagnostic_total,
        "diagnosticPassed": diagnostic_passed,
        "diagnosticFailed": diagnostic_failed,
        "allSourceFilesUnchanged": all(item["sourceFilesUnchanged"] for item in report["modules"]),
        "runAllFailures": run_all_failures,
        "failures": failures,
    }
    REPORT.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(report["summary"], ensure_ascii=False, indent=2))
    print(f"Report: {REPORT}")
    return 0 if len(completed) == len(MODULES) and not run_all_failures and not failures else 1


if __name__ == "__main__":
    raise SystemExit(main())
