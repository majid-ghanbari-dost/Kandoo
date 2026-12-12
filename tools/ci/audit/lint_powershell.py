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

# A call to a verb-noun command that nobody defined is a CommandNotFoundException at runtime —
# under Set-StrictMode this killed the full pack on its first checkpoint call. Only names that look
# like this repo's own functions are checked (Verb-Noun with an Audit/Evidence/... family prefix),
# because a linter that guesses about built-in modules is a linter people switch off.
FUNCTION_DEF = re.compile(r"^\s*function\s+([A-Za-z][\w-]*)", re.MULTILINE)
# Command position only: the FIRST word of a statement, or the first word after a pipeline /
# semicolon / brace. A screen key like 'Full-ProductForm-New' inside @(...) is an argument, not a
# call, and flagging it would be a false positive.
COMMAND_POSITION = re.compile(
    r"(?<![\w$.'\"-])([A-Z][a-z]+-(?:Audit|Evidence)[\w]*)\b(?!\s*:)(?!\.ps1\b)")


def check_file(path: Path, known: set[str] | None = None) -> list[tuple[int, str]]:
    findings: list[tuple[int, str]] = []
    text = path.read_text(encoding="utf-8-sig")
    defined = set(FUNCTION_DEF.findall(text)) | (known or set())
    reported: set[str] = set()
    for number, line in enumerate(path.read_text(encoding="utf-8-sig").split("\n"), start=1):
        stripped = line.rstrip("\r")
        # A whole-line comment is not code: "$name:" in prose is harmless and the doc comment for
        # this very rule mentions the pattern.
        if stripped.lstrip().startswith("#") or stripped.lstrip().startswith("*"):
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
        for call in COMMAND_POSITION.findall(stripped):
            if call in defined or call in reported:
                continue
            # A call can appear inside a double-quoted string; only flag the command position.
            reported.add(call)
            findings.append((number, "%s is called but never defined (CommandNotFoundException)" % call))
    return findings


def collect_known(paths=None) -> set[str]:
    """Every function defined anywhere in scripts/*.ps1.

    The capture driver dot-sources its helpers, and other scripts define functions for each other,
    so a name is not undefined just because THIS file does not define it.
    """
    known: set[str] = set()
    for candidate in (paths or sorted(Path("scripts").glob("*.ps1"))):
        known |= set(FUNCTION_DEF.findall(Path(candidate).read_text(encoding="utf-8-sig")))
    return known


def main(argv: list[str]) -> int:
    paths = [Path(p) for p in argv[1:]] or sorted(Path("scripts").glob("*.ps1"))
    known = collect_known()
    total = 0
    for path in paths:
        for number, message in check_file(path, known):
            print("::error file=%s,line=%d::PS_LOAD %s" % (path.as_posix(), number, message))
            total += 1
    if total:
        print("PS_LINT_FAILED %d" % total)
        return 1
    print("PS_LINT_OK %d file(s)" % len(paths))
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
