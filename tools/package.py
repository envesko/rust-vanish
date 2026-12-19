"""Create versioned release assets from the Vanish source, without game binaries."""
from hashlib import sha256
from pathlib import Path
import re
import sys
from zipfile import ZipFile, ZipInfo

root = Path(__file__).resolve().parents[1]
source = (root / "Vanish.cs").read_text(encoding="utf-8-sig")
metadata = re.search(r'\[Info\("Vanish", "Whispers88, Envesko", "(\d+\.\d+\.\d+)"\)\]', source)
if not metadata:
    sys.exit("Expected the Envesko edition in the root Vanish.cs")
version = metadata[1]
if len(sys.argv) > 1 and sys.argv[1] != "v" + version:
    sys.exit(f"Release tag must match v{version}")
if (root / "LICENSE").read_text(encoding="utf-8").strip() not in source:
    sys.exit("Standalone plugin is missing its license notice")
if f"## {version} (Envesko)" not in (root / "CHANGELOG.md").read_text(encoding="utf-8"):
    sys.exit("Add the release version to CHANGELOG.md before packaging")

out = root / "dist"
out.mkdir(exist_ok=True)
plugin = out / "Vanish.cs"
plugin.write_bytes(source.encode())
archive = out / f"Vanish-{version}.zip"
with ZipFile(archive, "w") as bundle:
    for name in ("Vanish.cs", "LICENSE", "README.md", "CHANGELOG.md", "CONTRIBUTING.md",
                 "RELEASING.md", "docs/vanish.svg", "docs/UMOD.md", "docs/SUPPORT.md", "docs/SUBMISSION.md"):
        entry = ZipInfo(name)
        entry.create_system = 3
        entry.external_attr = 0o100644 << 16
        bundle.writestr(entry, (root / name).read_text(encoding="utf-8-sig").encode())
checksums = "".join(f"{sha256(p.read_bytes()).hexdigest()}  {p.name}\n" for p in (plugin, archive))
(out / "SHA256SUMS").write_bytes(checksums.encode())
print(checksums, end="")
