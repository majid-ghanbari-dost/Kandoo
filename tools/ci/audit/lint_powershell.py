#!/usr/bin/env python3
"""Catch the PowerShell mistakes that make a script fail to LOAD.

A script that does not parse cannot report anything: no error line of its own, no marker, just
"Process completed with exit code 1" in under a second. That is exactly how this repo shipped a
capture driver that was never executed once: an expandable string contained `$index:`, which
PowerShell reads as a SCOPE qualifier (`$index:` is not a variable followed by a colon), and the
whole file refused to parse.

This linter checks the small set of things that are decidable without a PowerShell engine:

  * an expandable string containing `$name:` where `name` is not a real scope/drive prefix and is
    not braced (`${name}`) — a parse error;
  * a backtick line-continuation followed by trailing whitespace — the continuation is swallowed,
    so the next line is parsed as a new statement;
  * CRLF/BOM surprises are NOT checked (both are legal and the repo uses both).

It is deliberately narrow: a heuristic linter that is wrong teaches people to ignore it. Every
check in here is one that has bitten this repository.

    python3 tools/ci/audit/lint_powershell.py scripts/*.ps1

Exit code 1 when any finding is present; every finding is printed as
`::error file=<path>,line=<n>::PS_LOAD <what>`, which CI turns into a review annotation.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

# Real scope prefixes and well-known automatic/drive variables: "$env:PATH" is legal.
SCOPES = {
    "env", "script", "global", "local", "using", "private", "variable", "function", "alias",
    "drive", "psscriptroot", "psitem", "this", "args", "input", "pwd", "home", "true", "false",
    "null", "?", "_", "error",
}

DOLLAR_COLON = re.compile(r"\$([A-Za-z_][A-Za-z0-9_]*):(?!:)")


def check_file(path: Path) -> list[tuple[int, str]]:
    findings: list[tuple[int, str]] = []
    for number, line in enumerate(path.read_text(encoding="utf-8-sig").split("\n"), start=1):
        stripped = line.rstrip("\r")
        # A whole-line comment is not code: "$name:" in prose is harmless and the doc comment for
        # this very rule mentions the pattern.
        if stripped.lstrip().startswith("#"):
            continue
        for match in DOLLAR_COLON.finditer(stripped):
            name = match.group(1)
            if name.lower() in SCOPES:
                continue
            findings.append((
                number,
                "a \"$%s:\" inside a string is read as a scope qualifier and does not parse; "
                "write ${%s} to end the variable name" % (name, name),
            ))
        # A backtick followed by spaces does not continue the line, so the next line becomes a new
        # statement (usually "Unexpected token" much later, on the wrong line).
        if stripped.rstrip().endswith("`") and stripped != stripped.rstrip():
            findings.append((number, "line continuation with trailing whitespace after the backtick"))
    return findings


def main(argv: list[str]) -> int:
    paths = [Path(p) for p in argv[1:]] or sorted(Path("scripts").glob("*.ps1"))
    total = 0
    for path in paths:
        for number, message in check_file(path):
            print("::error file=%s,line=%d::PS_LOAD %s" % (path.as_posix(), number, message))
            total += 1
    if total:
        print("PS_LINT_FAILED %d" % total)
        return 1
    print("PS_LINT_OK %d file(s)" % len(paths))
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
