#!/usr/bin/env python3
"""Self-test for lint_powershell.py: it must catch the bug that broke the real driver, and must
not flag the legal forms around it."""
from __future__ import annotations

import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import lint_powershell  # noqa: E402

CASES = [
    # (name, source, expected finding count)
    ("scope-qualifier trap", 'Write-Host "invoice $index: done"\n', 1),
    ("braced is legal", 'Write-Host "invoice ${index}: done"\n', 0),
    ("real scope is legal", 'Write-Host "path $env:PATH"\n', 0),
    ("drive is legal", 'Get-ChildItem Env:KANDOO_THEME\n', 0),
    ("script scope is legal", 'Write-Host "$script:AuditTheme"\n', 0),
    ("double colon is legal", 'Write-Host "$using:thing"\n', 0),
    ("trailing space after backtick", "Invoke-Thing -A 1 ` \n  -B 2\n", 1),
    ("clean continuation", "Invoke-Thing -A 1 `\n  -B 2\n", 0),
    ("plain strings", 'Write-Host "no variables here"\n', 0),
    # A call to an Audit*/Evidence* command nobody defined is a CommandNotFoundException at
    # runtime; with Set-StrictMode it killed the full pack on the first checkpoint call.
    ("undefined own function", 'Set-AuditStepDone -Step "x"\n', 1),
    ("defined own function", 'function Set-AuditStepDone { }\nSet-AuditStepDone -Step "x"\n', 0),
    ("property access is not a call", 'Write-Host $page.Key\n', 0),
]


def main() -> int:
    failures = 0
    with tempfile.TemporaryDirectory() as tmp:
        for name, source, expected in CASES:
            path = Path(tmp) / "case.ps1"
            path.write_text(source, encoding="utf-8")
            # known = what this snippet defines itself, so 'defined own function' is legal.
            known = set(lint_powershell.FUNCTION_DEF.findall(source))
            found = lint_powershell.check_file(path, known)
            if len(found) != expected:
                print("FAIL %-32s expected %d, got %d %s" % (name, expected, len(found), found))
                failures += 1
            else:
                print("ok   %s" % name)
    # The real driver must be clean: this is the regression that cost three CI runs.
    real = list(Path(__file__).resolve().parents[3].glob("scripts/*.ps1"))
    known = lint_powershell.collect_known(real)
    bad = [(p.name, lint_powershell.check_file(p, known)) for p in real]
    bad = [(n, f) for n, f in bad if f]
    if bad:
        print("FAIL repo scripts are not clean: %s" % bad)
        failures += 1
    else:
        print("ok   every scripts/*.ps1 is clean (%d files)" % len(real))
    print("" if failures else "\nPS_LINT_SELFTEST_OK %d scenarios" % (len(CASES) + 1))
    return 1 if failures else 0


if __name__ == "__main__":
    raise SystemExit(main())
