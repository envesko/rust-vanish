"""Compile the changed Vanish methods in a temporary server simulation."""
from pathlib import Path
import subprocess
import sys
import tempfile

root = Path(__file__).resolve().parent
source = Path(sys.argv[1]) if len(sys.argv) > 1 else root.parent / "Vanish.cs"
code = source.read_text(encoding="utf-8-sig")


def member(signature):
    start = code.index(signature)
    end = code.index("\n        }", start)
    return code[start:end + len("\n        }")]


members = [member(signature) for signature in (
    "public class VanishedPlayers",
    "private void Disappear(",
    "private void OnPlayerConnected(",
    "private void OnPlayerDisconnected(",
    '[HarmonyPatch(typeof(Item), "SetItemOwnership", typeof(BasePlayer), typeof(Translate.Phrase))',
    '[HarmonyPatch(typeof(Item), "SetItemOwnership", typeof(BasePlayer), typeof(string))',
)]
with tempfile.TemporaryDirectory() as tmp:
    path = Path(tmp)
    harness = (root / "Simulation.cs").read_text(encoding="utf-8")
    (path / "Simulation.cs").write_text(harness.replace("// PLUGIN MEMBERS", "\n".join(members)), encoding="utf-8")
    (path / "Tests.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
  <ItemGroup><PackageReference Include="Lib.Harmony" Version="2.4.2" /></ItemGroup>
</Project>""", encoding="utf-8")
    sys.exit(subprocess.run(["dotnet", "run", "--project", str(path / "Tests.csproj")], cwd=path).returncode)
