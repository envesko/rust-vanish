"""Check the full plugin with local Rust, Oxide and publicized references."""
import argparse
from pathlib import Path
import subprocess
import tempfile

root = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--source", type=Path, default=root / "Vanish.cs", help="Vanish.cs to compile")
parser.add_argument("--managed", required=True, type=Path, help="RustDedicated_Data/Managed")
parser.add_argument("--oxide", type=Path, help="matching Oxide Managed overrides if separate")
parser.add_argument("--publicized", required=True, type=Path, help="Oxide Publicizer output directory")
args = parser.parse_args()

# Use the game's Mono framework. Avoid bringing in a second desktop framework or
# Oxide.References, which duplicates types already present in the dependency set.
framework = {"mscorlib", "netstandard", "System", "System.Core", "System.Xml", "System.Data",
             "System.Memory", "System.Runtime.Serialization"}
references = {}
for directory in (args.managed, args.oxide):
    if directory is None:
        continue
    for dll in directory.glob("*.dll"):
        if dll.stem not in framework and dll.stem.startswith(("System.", "Microsoft.", "Mono.", "Oxide.References")):
            continue
        references[dll.name] = dll.resolve()
# Use the publicized copy of Oxide's game assembly for the inherited private field accesses.
references["Assembly-CSharp.dll"] = (args.publicized / "Assembly-CSharp.dll").resolve()
for name in ("Assembly-CSharp", "mscorlib", "Oxide.Core", "Oxide.Rust", "Rust.Data", "0Harmony"):
    if name + ".dll" not in references or not references[name + ".dll"].is_file():
        parser.error(f"Missing {name}.dll in the supplied reference directories")

sdk = subprocess.check_output(["dotnet", "--version"], text=True).strip()
sdks = subprocess.check_output(["dotnet", "--list-sdks"], text=True).splitlines()
sdk_path = next(line.split("[", 1)[1].rstrip("]") for line in sdks if line.startswith(sdk + " "))
compiler = Path(sdk_path) / sdk / "Roslyn/bincore/csc.dll"
with tempfile.TemporaryDirectory() as folder:
    response = Path(folder) / "references.rsp"
    response.write_text("".join(f'/r:"{dll}"\n' for dll in references.values()), encoding="utf-8")
    subprocess.run(["dotnet", str(compiler), "/nologo", "/noconfig", "/nostdlib+", "/langversion:latest",
                    "/nullable:annotations", "/target:library", "/define:OXIDE_PUBLICIZED",
                    f"@{response}", str(args.source.resolve())], cwd=folder, check=True)
print("Full plugin compiled against supplied references.")
