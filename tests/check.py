"""Compile the changed Vanish methods in a temporary server simulation."""
from pathlib import Path
import subprocess
import sys
import tempfile

root = Path(__file__).resolve().parent
source = Path(sys.argv[1]) if len(sys.argv) > 1 else root.parent / "Vanish.cs"
code = source.read_text(encoding="utf-8-sig")


def member(signature, indent=8):
    start = code.rindex("\n", 0, code.index(signature)) + 1
    closing = "\n" + " " * indent + "}"
    end = code.index(closing, start)
    return code[start:end + len(closing)]


members = [member(signature) for signature in (
    "public class VanishedPlayers",
    "public class Configuration",
    "private void LoadData(",
    "private void SaveData(",
    "private void InitVanishedPlayers(",
    "private void Unload(",
    "private void VanishCommand(",
    "private void InventoryViewerCMD(",
    "private void StartLootingPlayer(",
    " Disappear(BasePlayer player)",
    " Reappear(BasePlayer player",
    "private void OnPlayerConnected(",
    "private void OnPlayerDisconnected(",
    "private void OnPlayerSpectate(",
    "private void OnPlayerSpectateEnd(",
    "private object CanUseLockedEntity(",
    '[HarmonyPatch(typeof(BaseEntity), "SignalBroadcast"',
    '[HarmonyPatch(typeof(EffectNetwork), "Send"',
    '[HarmonyPatch(typeof(Item), "SetItemOwnership", typeof(BasePlayer), typeof(Translate.Phrase))',
    '[HarmonyPatch(typeof(Item), "SetItemOwnership", typeof(BasePlayer), typeof(string))',
)]
members.extend(line for line in code.splitlines()
               if "private " in line and any(field in line for field in
                   (" _hiddenOffline = new ", " _initialRestores = new ", " _savedRestores = new ",
                    " _sleepPositions = ", " _retainedSleepers = ")))
# These helpers are absent when comparing the unpatched upstream plugin.
for signature in ("private void CancelSavedRestore(", "private bool UpdateSavedRestore(",
                  "private bool RestoreSleepPosition(", '[HarmonyPatch(typeof(BasePlayer), "Save"',
                  "private void RestorePlayer(", "private void RemovePositionUpdates(", "private bool CanInteract(",
                  "private void RestoreVisibility(", "private bool CanRestore(", "private static bool HasConcealment(",
                  "private bool NeedsCleanup(", "private static bool ShouldFilterOutput(", "private void MoveSleeperBelowTerrain("):
    if signature in code:
        members.append(member(signature))
component = [member(signature, 12) for signature in ("private void FixedUpdate(", "private void OnDestroy(")]
if "public void Retire(" in code:
    component.append(member("public void Retire(", 12))
with tempfile.TemporaryDirectory() as tmp:
    path = Path(tmp)
    harness = (root / "Simulation.cs").read_text(encoding="utf-8")
    (path / "Simulation.cs").write_text(harness.replace("// PLUGIN MEMBERS", "\n".join(members)), encoding="utf-8")
    interactions = (root / "Interactions.cs").read_text(encoding="utf-8")
    (path / "Interactions.cs").write_text(interactions.replace("// COMPONENT MEMBERS", "\n".join(component)), encoding="utf-8")
    (path / "Tests.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <Nullable>annotations</Nullable>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Lib.Harmony" Version="2.4.2" />
    <PackageReference Include="Newtonsoft.Json" Version="13.0.3" />
  </ItemGroup>
</Project>""", encoding="utf-8")
    sys.exit(subprocess.run(["dotnet", "run", "--project", str(path / "Tests.csproj")], cwd=path).returncode)
