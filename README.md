# ![Vanish for Rust, an independent patch by Envesko](docs/vanish.svg)

Whispers88 maintains [Vanish](https://umod.org/plugins/vanish), originally written by Wulf. Patch by [Envesko](https://envesko.com).

Vanish lets Rust admins observe players without being seen. Use `/vanish` to hide and again to reappear.

[Download Vanish.cs](https://github.com/envesko/rust-vanish/releases/latest/download/Vanish.cs) · [Releases](https://github.com/envesko/rust-vanish/releases) · [Changelog](CHANGELOG.md) · [Permissions](#commands-and-permissions) · [Troubleshooting](#troubleshooting)

## Install or upgrade

Vanish requires Rust Dedicated with Oxide and [Publicizer](https://docs.oxidemod.com/guides/developers/publicizer). Test on a private server first. A reload can briefly reveal hidden staff and sleepers.

1. Download `Vanish.cs` and `SHA256SUMS` from the same [release](https://github.com/envesko/rust-vanish/releases). Verify the plugin’s checksum.
2. Back up any existing `oxide/plugins/Vanish.cs`, `oxide/config/Vanish.json` and `oxide/data/VanishPlayers.json` outside the plugins directory.
3. For an upgrade, follow the [staff visibility steps](#before-an-upgrade-or-rollback) before copying the file. [Oxide can load it immediately](https://docs.oxidemod.com/guides/owners/install-plugins).
4. Put a single copy of `Vanish.cs` in `oxide/plugins/`. Run `oxide.plugins` in the server console. Once the expected version loads without compiler or Harmony errors, restore any grants and groups you changed and remove temporary access.
5. Test `/vanish` with an account that has `vanish.allow` and no `vanish.permanent`. Confirm both visibility changes from a second client. Have permanent staff reconnect and verify they are hidden before ending maintenance. Run the [private server checks](CONTRIBUTING.md#test-on-a-private-server) before rolling out.

For a new install, grant only the permissions each trusted staff member needs. Replace `<staff-id>` with the account ID in the server console.

```text
oxide.grant user <staff-id> vanish.allow
```

## Commands and permissions

| Permission | What it allows |
| --- | --- |
| `vanish.allow` | Toggle visibility with `/vanish`. Use `/vanish true` to hide or `/vanish false` to reappear. |
| `vanish.permanent` | Keep a staff member hidden. They cannot toggle themselves visible. |
| `vanish.invviewer` | Inspect inventories with `/inv` or `/invspy` by default. |
| `vanish.unlock` | Bypass attached locks while hidden when the lock hook is enabled. This also applies to the reload shortcut on doors and storage. |
| `vanish.damage` | Deal damage while hidden when the damage hook is enabled. |
| `vanish.teleport` | Hold reload while placing a map marker to teleport when enabled, hidden and unmounted. |

Adjust options in `oxide/config/Vanish.json`. The damage hook is off by default. Automatic Vanish on connect and disconnect requires `vanish.allow`. Existing settings labeled `vanish.use` still work. Newly generated files use the correct permission name.

Turn off “Keep a vanished player hidden on disconnect” to clear Vanish when a staff member leaves. Permanent staff stay hidden. Automatic Vanish on connect applies separately at the next login.

Underground relocation is off by default. Vanish sends the original position to world saves while the sleeper remains at the temporary location. Verify [two consecutive saves](CONTRIBUTING.md#test-on-a-private-server) on your server before relying on crash recovery. Vanish skips mounted or parented players and logs a warning if the world save patch is unavailable.

## Before an upgrade or rollback

Vanish 2.1.6 and early 2.1.7 builds can leave a visible player on the saved restore list. The replacement reads that list as soon as it loads.

1. During private maintenance, record the grants and groups of staff who should stay visible through the change. Temporarily remove their `vanish.permanent` access, including inherited grants, and confirm they have `vanish.allow`.
2. Have them run `/vanish false` even if already visible. Confirm visibility from a second client and resolve any veto. Keep them connected until unload to avoid automatic Vanish on disconnect.
3. Run [`oxide.unload Vanish`](https://docs.oxidemod.com/guides/owners/commands) in the server console. Confirm it unloaded without save errors. Back up the resulting `oxide/data/VanishPlayers.json` separately.
4. While Vanish is unloaded, check that file for the affected IDs. Remove only those IDs if present. Use a local editor that preserves every digit of each numeric ID. Reopen the file and verify a valid JSON array with all other IDs unchanged. Stop before replacing the plugin if the save or verification fails.
5. For rollback only, restore the matching `Vanish.json` before copying the previous plugin. Keep the verified restore list.

Continue at step 4 of [Install or upgrade](#install-or-upgrade). If you stop partway through, undo any temporary permission changes before ending maintenance.

## Troubleshooting

- If a calendar claim fails, check the loaded version and try an account with an unclaimed day. Confirm the reward reaches the inventory.
- If a reconnect logs a duplicate key, include the plugin and server versions, auto-vanish setting and whether the player was still loading in a [redacted report](CONTRIBUTING.md#report-a-problem).
- To roll back, back up the current plugin, settings and data. Follow the [staff visibility steps](#before-an-upgrade-or-rollback) before restoring the previous `Vanish.cs`.

### Visibility save warning

Vanish warns you privately if a restart could change your visibility, even with chat notifications off. Retry before reloading Vanish.

1. Have the owner fix the save error. For permanent staff, the owner must record and temporarily remove `vanish.permanent`, including inherited grants, and confirm `vanish.allow`.
2. Retry the command in the warning. The owner should check `oxide/data/VanishPlayers.json` without editing it. After `/vanish false` your ID should be absent. After `/vanish true` it should be present.
3. Once the save succeeds and visibility matches, restore the original grants and groups and remove temporary access. Have permanent staff reconnect privately and verify they are hidden.

## Credits and license

The [upstream credits](https://umod.org/plugins/vanish#credits) also recognize Nogrod, Jake_Rich, nivex and dcode. The standalone file includes the [MIT license](LICENSE) and copyright notices for Wulf and Envesko’s modifications.

[Contributor guide](CONTRIBUTING.md) · [Release guide](RELEASING.md) · [Contributing to uMod](docs/UMOD.md)
