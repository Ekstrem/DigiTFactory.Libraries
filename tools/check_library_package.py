#!/usr/bin/env python
"""QG-617: библиотечный пакет не должен нести чужие analyzers/**."""
import glob
import io
import sys
import zipfile


def embedded_analyzers(path):
    with zipfile.ZipFile(path) as package:
        return [name for name in package.namelist()
                if name.replace("\\", "/").startswith("analyzers/")]


def selftest():
    buffer = io.BytesIO()
    with zipfile.ZipFile(buffer, "w") as package:
        package.writestr("lib/net8.0/SeedWorks.dll", b"library")
    with zipfile.ZipFile(io.BytesIO(buffer.getvalue())) as package:
        assert not any(name.startswith("analyzers/") for name in package.namelist())
    with zipfile.ZipFile(buffer, "a") as package:
        package.writestr("analyzers/dotnet/cs/Analyzers.Domain.dll", b"analyzer")
    with zipfile.ZipFile(io.BytesIO(buffer.getvalue())) as package:
        assert any(name.startswith("analyzers/") for name in package.namelist())
    print("selftest: clean package accepted, embedded analyzer detected")
    return 0


def main():
    args = sys.argv[1:]
    if args == ["--selftest"]:
        return selftest()
    paths = []
    for pattern in args:
        paths.extend(glob.glob(pattern))
    if not paths:
        print("no packages found", file=sys.stderr)
        return 2
    failed = False
    for path in paths:
        entries = embedded_analyzers(path)
        print(f"{path}: embedded analyzers={len(entries)}")
        if entries:
            failed = True
            for entry in entries:
                print(f"  forbidden: {entry}", file=sys.stderr)
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
