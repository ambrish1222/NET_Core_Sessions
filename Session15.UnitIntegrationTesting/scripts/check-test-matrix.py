#!/usr/bin/env python3
"""Session 15 | Exercise 3 | Checks docs/test-matrix.md against the real test code.

  1. Every `Backticked_Test_Name` in the matrix must exist as a test method (so the document cannot rot).
  2. Prints which tests are NOT mentioned in the matrix (a hint that the matrix needs a row).
  3. Prints the number of unit and integration tests.

Usage:  python3 scripts/check-test-matrix.py        Exit code 1 if the matrix names a test that does not exist.
"""
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
TESTS = os.path.join(ROOT, "tests")

METHOD = re.compile(r'^\s*\[(?:SqlServer)?(Fact|Theory)\]?.*$', re.M)
DECL = re.compile(r'public\s+(?:async\s+)?(?:Task|void)\s+(\w+)\s*\(')

found = {}   # name -> kind ("unit" / "integration")
for folder, _dirs, names in os.walk(TESTS):
    if any(part in ("bin", "obj") for part in folder.split(os.sep)):
        continue
    for name in names:
        if not name.endswith(".cs"):
            continue
        text = open(os.path.join(folder, name), encoding="utf-8").read()
        lines = text.splitlines()
        for i, line in enumerate(lines):
            attr = re.match(r'\s*\[(SqlServerFact|SqlServerTheory|Fact|Theory)\b', line)
            if not attr:
                continue
            for follow in lines[i + 1:i + 8]:
                decl = DECL.search(follow)
                if decl:
                    kind = "integration" if attr.group(1).startswith("SqlServer") else "unit"
                    found[decl.group(1)] = kind
                    break

matrix = open(os.path.join(ROOT, "docs", "test-matrix.md"), encoding="utf-8").read()
mentioned = set(re.findall(r'`([A-Za-z][A-Za-z0-9_]+)`', matrix))
referenced = {m for m in mentioned if "_" in m}          # test names contain an underscore; plain words do not

missing = sorted(referenced - set(found))
unlisted = sorted(set(found) - referenced)

units = sum(1 for k in found.values() if k == "unit")
integ = sum(1 for k in found.values() if k == "integration")
print(f"Test methods found: {len(found)}  (unit: {units}, integration: {integ}; [Theory] rows count once)")

if missing:
    print("\nNamed in docs/test-matrix.md but NOT found in the code:")
    for name in missing:
        print("  -", name)
if unlisted:
    print("\nNot mentioned in the matrix (fine for unit tests of helpers, otherwise add a cell):")
    for name in unlisted:
        print("  -", name)

print("\nResult:", "matrix and code agree." if not missing else f"{len(missing)} name(s) in the matrix do not exist.")
sys.exit(1 if missing else 0)
