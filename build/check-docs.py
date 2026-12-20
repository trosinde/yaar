#!/usr/bin/env python3
"""Docs follow the change (change-docs-automation).

A pull request that changes what users see - the manager, the command line, the skills or the pipeline template -
also updates README.md or the user manual (docs/manual/*.md). If a change really does not touch the docs, its
OpenSpec change says so in proposal.md or tasks.md with a line starting "Docs: not affected" and a reason.

Pictures are not text: the workflow "Screenshots" renders them again after the merge, so a pull request that only
changes pictures counts as no docs update.

Usage: python3 build/check-docs.py <base commit>   (run in the repository root; exit code 1 when the docs are missing)
"""

import re
import subprocess
import sys

USER_VISIBLE = ("src/Yaar.Manager/", "src/Yaar.Manager.Core/", "src/Yaar.Cli/", "skills/", "templates/")
NOT_AFFECTED = re.compile(r"^\s*(?:[-*]\s*(?:\[[ x]\]\s*)?)?Docs:\s*not affected\b", re.IGNORECASE | re.MULTILINE)


def changed_files(base: str) -> list[str]:
    out = subprocess.run(["git", "diff", "--name-only", f"{base}...HEAD"], check=True, capture_output=True, text=True)
    return [line for line in out.stdout.splitlines() if line]


def is_docs(path: str) -> bool:
    return path == "README.md" or (path.startswith("docs/manual/") and path.endswith(".md"))


def declared_not_affected(files: list[str]) -> str | None:
    for path in files:
        if re.fullmatch(r"openspec/changes/[^/]+/(proposal|tasks)\.md", path):
            try:
                with open(path, encoding="utf-8") as handle:
                    match = NOT_AFFECTED.search(handle.read())
            except FileNotFoundError:
                continue
            if match:
                return path
    return None


def main() -> int:
    if len(sys.argv) != 2:
        print(__doc__)
        return 2

    files = changed_files(sys.argv[1])
    visible = [f for f in files if f.startswith(USER_VISIBLE)]
    if not visible:
        print("Docs check: nothing users see changed.")
        return 0

    docs = [f for f in files if is_docs(f)]
    if docs:
        print(f"Docs check: {len(visible)} user-visible file(s) changed, docs updated: {', '.join(docs)}")
        return 0

    declared = declared_not_affected(files)
    if declared:
        print(f"Docs check: user-visible files changed, '{declared}' says the docs are not affected.")
        return 0

    print("::error title=Docs do not follow the change::This pull request changes what users see but neither "
          "README.md nor docs/manual. Update the chapters of the pages, commands or skills you changed (the pictures "
          "come by themselves after the merge), or add a line 'Docs: not affected - <reason>' to the tasks.md of "
          "your OpenSpec change.")
    print("User-visible files changed:")
    for path in visible[:30]:
        print(f"  {path}")
    if len(visible) > 30:
        print(f"  ... and {len(visible) - 30} more")
    return 1


if __name__ == "__main__":
    sys.exit(main())
