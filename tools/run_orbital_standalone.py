"""Compile and run the pure C# orbital tests without opening Unity."""
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
PROJECT = ROOT / "SovereignVector"
CSC = Path(r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe")
FRAMEWORK = CSC.parent
BUILD = ROOT / ".build" / "orbital"


def main() -> int:
    if not CSC.is_file():
        print(f"Compiler not found: {CSC}", file=sys.stderr)
        return 2
    BUILD.mkdir(parents=True, exist_ok=True)
    executable = BUILD / "OrbitalSelfTests.exe"
    sources = sorted((PROJECT / "Assets" / "Scripts" / "Orbital").glob("*.cs"))
    sources += [
        PROJECT / "Assets" / "Tests" / "Orbital" / "OrbitalSelfTests.cs",
        PROJECT / "Assets" / "Tests" / "Orbital" / "OrbitalSelfTestProgram.cs",
    ]
    command = [
        str(CSC), "/nologo", "/target:exe", f"/out:{executable}",
        f"/reference:{FRAMEWORK / 'System.Runtime.Serialization.dll'}",
    ] + [str(path) for path in sources]
    print("Compiling", len(sources), "C# files")
    compiled = subprocess.run(command, cwd=str(ROOT), text=True, encoding="utf-8", errors="replace")
    if compiled.returncode:
        return compiled.returncode
    print("Running orbital self-tests")
    return subprocess.run([str(executable)], cwd=str(ROOT)).returncode


if __name__ == "__main__":
    raise SystemExit(main())
