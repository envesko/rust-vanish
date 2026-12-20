# ![Vanish for Rust, an independent patch by Envesko](docs/vanish.svg)

Whispers88 maintains [Vanish](https://umod.org/plugins/vanish), originally written by Wulf. Patch by [Envesko](https://envesko.com).

Vanish lets Rust admins observe players without being seen. Use `/vanish` to hide and again to reappear.

[Download Vanish.cs](https://github.com/envesko/rust-vanish/releases/latest/download/Vanish.cs) · [Releases](https://github.com/envesko/rust-vanish/releases) · [Changelog](CHANGELOG.md) · [Permissions](#commands-and-permissions) · [Troubleshooting](#troubleshooting)

## Install or upgrade

Vanish requires Rust Dedicated with Oxide and [Publicizer](https://docs.oxidemod.com/guides/developers/publicizer). Test on a private server first. A reload can briefly reveal hidden staff and sleepers. Before upgrading, follow the [staff visibility steps](#before-an-upgrade-or-rollback).

1. Download `Vanish.cs` and `SHA256SUMS` from the same [release](https://github.com/envesko/rust-vanish/releases). Verify the plugin’s checksum.
2. Back up any existing `oxide/plugins/Vanish.cs`, `oxide/config/Vanish.json` and `oxide/data/VanishPlayers.json` outside the plugins directory.
3. Put a single copy of `Vanish.cs` in `oxide/plugins/`. [Oxide detects the replacement](https://docs.oxidemod.com/guides/owners/install-plugins) and reloads it. Keep your current settings and permissions.
4. Run `oxide.plugins` in the server console. Confirm the loaded version matches your download and check for compiler or Harmony errors.
5. Use a second client to confirm the admin disappears and reappears. Run the [private server checks](CONTRIBUTING.md#test-on-a-private-server) before rolling out.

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

Underground relocation is optional. Vanish keeps the original position in world saves and skips relocation for mounted or parented players. If the world save patch is unavailable, Vanish logs a warning and leaves the sleeper in place.

## Before an upgrade or rollback

1. Record each affected staff member’s grants. For permanent staff, temporarily remove `vanish.permanent`, including any inherited grant, and make sure they have `vanish.allow`.
2. Have staff run `/vanish false` even if they already appear visible. This cancels a pending restore. Confirm visibility from a second client. If another plugin blocks reappearance, resolve that first.
3. After the replacement loads, restore the original grants and group memberships. Remove any temporary access and verify each staff member’s visibility.

## Troubleshooting

- If Vanish warns that your visibility could change on restart, ask the server owner to check the `VanishPlayers` save error. After the repair, retry `/vanish false` to stay visible or `/vanish true` to stay hidden. The warning appears even when chat notifications are off.
- If a calendar claim fails, check the loaded version and try an account with an unclaimed day. Confirm the reward reaches the inventory.
- If a reconnect logs a duplicate key, include the plugin and server versions, auto-vanish setting and whether the player was still loading in a [redacted report](CONTRIBUTING.md#report-a-problem).
- To roll back, follow the [staff visibility steps](#before-an-upgrade-or-rollback) and restore the previous `Vanish.cs`. If the settings file now uses the new labels, restore the matching `Vanish.json` backup too. Check the loaded version with `oxide.plugins`.

## Credits and license

The [upstream credits](https://umod.org/plugins/vanish#credits) also recognize Nogrod, Jake_Rich, nivex and dcode. The standalone file includes the [MIT license](LICENSE) and copyright notices for Wulf and Envesko’s modifications.

[Contributor guide](CONTRIBUTING.md) · [Release guide](RELEASING.md) · [Contributing to uMod](docs/UMOD.md)
