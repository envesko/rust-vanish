# Contributing to Vanish

Help us reproduce a Rust server problem, improve the documentation or propose a focused fix. This repository maintains [Envesko’s edition](README.md). For a fix intended for Whispers88’s original release, see the [uMod guide](docs/UMOD.md).

## Report a problem

Open an issue with a short title that describes what happened. Check for an existing report first. Include the following details.

- Rust build, Oxide version, Vanish version and edition.
- Steps to reproduce on a private server, expected behavior and observed result.
- Whether the test player was hidden, reconnecting or still loading. Mention relevant permissions and settings.
- The smallest useful error excerpt. Remove player names, IDs, addresses, passwords, tokens and chat.

Keep save files, player lists and full server logs private. If the issue could expose staff or grant access, contact the maintainers privately before sharing a reproduction.

## Propose a change

Discuss new features in an issue before writing code. For a fix, start from the current `development` branch and keep the change limited to the reported problem.

1. Fork or clone the repository. In a clean checkout, fetch the latest branches and create a descriptive feature branch from `origin/development`.
2. Reproduce the failure first. Add a test for the behavior and a control for the unaffected player or permission.
3. Edit the root `Vanish.cs`. Keep it independently loadable. Preserve the plugin identity, MIT notice, configuration keys, data layout and public helpers.
4. Run the checks below. Update the relevant documentation and [changelog](CHANGELOG.md). Leave release version changes to the maintainer unless agreed in advance.
5. Open a pull request targeting `development`. Include the failure, fix, before and after evidence, and any checks you could not run. Keep unrelated changes in separate requests.

From a clone of the main repository, create an isolated worktree. If you cloned a personal fork with only the default branch, add the original repository as `upstream` and substitute `upstream` for `origin` in these commands.

```bash
git fetch origin
git worktree add -b fix/calendar-delivery ../vanish-calendar origin/development
cd ../vanish-calendar
```

## Run the checks

Use a source checkout with Git, Python 3.10 or later, a .NET 8 or newer SDK and the .NET 8 runtime. The first simulation restores Lib.Harmony and Newtonsoft.Json from NuGet. On Linux, substitute `python3` for `python` if needed.

```bash
python tests/check.py
python tools/package.py
```

The simulation runs the plugin’s Harmony prefixes, connection handlers, commands and reload interactions with stand-in game objects. It uses the plugin’s configuration defaults unless a case overrides them. Use `python tests/check.py /path/to/previous/Vanish.cs` to compare a previous copy. The package command writes the installable files and checksums to `dist/`.

For a full compile, supply local references from the same Rust and Oxide builds as the test server. Use the directory containing the matching publicized `Assembly-CSharp.dll`. Omit `--oxide` when the managed directory already includes Oxide.

```bash
python tools/compile.py --managed /path/to/RustDedicated_Data/Managed --oxide /path/to/oxide/Managed --publicized /path/to/publicized
```

Keep dependencies, binaries, credentials, logs and generated packages out of commits. A successful simulation or compile still needs in-game verification.

## Test on a private server

Use two clients and a test account with `vanish.allow`. Back up the test instance before changing versions. Record the build, version and results for the exact file tested.

| Scenario | What to verify |
| --- | --- |
| Hidden calendar claim | On an eligible day, check inventory before and after claiming. Receive one reward, stay connected and remain invisible to the observer. A retry grants nothing extra. |
| Visible calendar claim | Use a separate eligible account. Verify normal item ownership, inventory delivery and the daily limit. |
| Hidden reconnect | Reconnect while hidden. Check the icon, observer visibility, voice behavior and both directions of `/vanish`. Check for duplicate keys or timer errors. |
| Loading or reconnecting | With automatic Vanish enabled, disconnect during the initial snapshot and reconnect. A previous timer must not change the new connection. |
| No permission | A player without Vanish permissions stays visible and cannot hide. |
| Saved state | Revoke the last Vanish grant before reloading. The player stays visible. A vetoed restore retries on a later login if the grant is still valid. |
| Revoked access after relocation | Enable underground relocation and above-ground recovery. Disconnect while hidden, revoke the last grant and reconnect. Verify the observer sees movement, collision works and metabolism resumes. Repeat after another plugin moves the sleeper and confirm the newer position wins. |
| Vetoed reconnect | When Rust keeps a returning staff member hidden after a restore veto, check that a second client receives no signals or effects from them. Confirm normal output resumes when they reappear. |
| Cancel a pending restore | With automatic Vanish off, restore one staff member and veto a second restore. Have the second player run `/vanish false`. Before unloading, copy `VanishPlayers.json` to an isolated test instance. Without the veto, only the first player should return hidden. Repeat with the second player still invisible in Rust. |
| Hide again | After cancelling a saved restore, run `/vanish true`. Test a copy of the file before unload and another after disconnect. Confirm the player returns hidden unless the disconnect setting or their permissions require visibility. Check that other staff keep their own choices. |
| Restore file | Confirm a change to an existing restore and an orderly unload both replace `oxide/data/VanishPlayers.json` on the test host. A successful save leaves no `.tmp` file behind. On a disposable copy, block the temporary write with chat notifications off. Check that only the affected staff member receives a warning, then restore write access and retry the indicated command. |
| Inventory access | Check both targeted and aimed inventory commands. Revoke `vanish.invviewer` or disconnect during the delay and confirm the inventory stays closed. |
| Metabolism | With “Disable metabolism in vanish” off, confirm that a hidden player’s metabolism continues normally. Check the pause resumes when enabled. |
| Disconnect options | Turn off both automatic options and keeping staff hidden on disconnect. Regular staff return visible. Permanent staff return hidden without a reappearance sound. |
| Door and storage locks | Confirm the reload shortcut respects attached locks. Only grant bypass with the hook enabled and `vanish.unlock`. Check unlocked objects still work. |
| Cleanup | Check that ending spectate restores the hidden state. Unload with a reappearance veto active and verify normal visibility and interaction from both clients. |
| Sleeping staff | Disconnect while hidden, then unload Vanish. Verify the sleeper is visible and interactive. Reload and confirm only eligible sleepers hide again. Repeat with underground relocation enabled. |
| World save | Enable underground relocation. Save once above terrain, disconnect while hidden and save twice more to exercise Rust’s save cache. Load copies of both post-disconnect saves without Vanish. Verify the sleeper is at the original position in both. |
| Later movement | Move a relocated sleeper with another plugin. Confirm the newer position on reconnect, then save and load a copy without Vanish to verify that no cached position overwrote it. |

Outside the calendar event, mark the calendar checks as pending. Do not manufacture a claim or force an event to fill a test result.

## After review

Maintainers integrate reviewed changes through `development`, then compare the release candidate with `master`. [Preparing a GitHub release](RELEASING.md), [submitting an upstream patch](docs/UMOD.md) and installing a plugin are separate decisions.
