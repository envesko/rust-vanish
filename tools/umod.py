"""Build a reviewable contribution against the exact upstream Vanish release."""
import argparse
from difflib import unified_diff
from hashlib import sha256
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
UPSTREAM_SHA256 = "6e8acfc372322808ee89f09ff5130c89d8ee085f1399c1fa1bcd6bb557d34d57"
BASE = "2.1.6"
PROPOSAL = "2.1.7"


def contribution(upstream, fork):
    if sha256(upstream).hexdigest() != UPSTREAM_SHA256:
        raise SystemExit("uMod source changed. Review the new release and rebase before preparing a patch.")
    original = upstream.decode("utf-8")
    marker = "    public class Vanish : CovalencePlugin"
    if original.count(marker) != 1 or fork.count(marker) != 1:
        raise SystemExit("Vanish declaration changed. Review the patch generator.")
    if f'[Info("Vanish", "Whispers88, Envesko", "{PROPOSAL}")]' not in fork:
        raise SystemExit("Review the proposed uMod version against the Envesko release.")
    # Keep upstream imports, author and description. Only the proposed version changes.
    header, old_body = original.split(marker)
    imports, body = fork.split(marker)
    if imports[imports.index("using "):].split("[Info(")[0] != header.split("[Info(")[0]:
        raise SystemExit("Imports changed. Check whether the upstream patch needs them.")
    if body == old_body:
        raise SystemExit("No changes to contribute.")
    license_text = (ROOT / "LICENSE").read_text(encoding="utf-8").strip()
    header = header.replace(f'"{BASE}"', f'"{PROPOSAL}"')
    candidate = f"/*\n{license_text}\n*/\n{header}{marker}{body}"
    lines = unified_diff(original.splitlines(True), candidate.splitlines(True),
                         fromfile="a/Vanish.cs", tofile="b/Vanish.cs")
    # uMod's last line has no terminator. Git needs a marker before the next diff line.
    patch = "".join(line if line.endswith("\n") else line + "\n\\ No newline at end of file\n"
                    for line in lines)
    return candidate.encode(), patch.encode()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("upstream", type=Path, help="Fresh Vanish.cs downloaded from uMod")
    args = parser.parse_args()
    output = ROOT / "dist" / "umod"
    source, patch = contribution(args.upstream.read_bytes(), (ROOT / "Vanish.cs").read_text(encoding="utf-8-sig"))
    files = {"Vanish.cs": source, "Vanish.patch": patch,
             "SUPPORT.md": (ROOT / "docs/SUPPORT.md").read_bytes(),
             "SUBMISSION.md": (ROOT / "docs/SUBMISSION.md").read_bytes()}
    output.mkdir(parents=True, exist_ok=True)
    for name, content in files.items():
        (output / name).write_bytes(content)
    sums = "".join(f"{sha256(data).hexdigest()}  {name}\n" for name, data in files.items())
    (output / "SHA256SUMS").write_bytes(sums.encode())
    print(f"Prepared a local proposal against Vanish {BASE}. No upload was made.")
    print(sums, end="")


if __name__ == "__main__":
    main()
