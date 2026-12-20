# Fix calendar kicks and duplicate entries on reconnect

Proposed patch for Whispers88’s Vanish 2.1.6 on Rust with Oxide.

When an invisible player claims an Advent Calendar reward, Vanish skips the original `SetItemOwnership` call. The Harmony prefix leaves the result null. Rust then passes that result to `GiveItem` and the player can be disconnected with `RPC Error in RPC_RequestGift`.

Both ownership prefixes now return the original item for a hidden player. Visible players still use Rust’s normal ownership logic. The patch leaves daily limits and world event scheduling unchanged.

On reconnect, Rust may already have registered the player as invisible. The change avoids adding the same player twice, ignores delayed callbacks from a previous connection and respects a veto from `OnVanishDisappear` before tracking the player. It also replaces the deprecated ID accessor with a numeric comparison.

Saved players need a current grant. Players who return visible regain normal movement, collision and metabolism after losing access, cancelling a restore or having it vetoed. A vetoed restore remains pending, with signals and effects filtered while Rust still hides the permitted player. Permanent staff reconnect without reappearing and regular staff follow the disconnect setting.

Unload restores normal visibility for active staff and sleepers. Reload checks sleeper permissions again. The patch also handles same-frame component replacement and applies the lock permission to reload interactions on doors and storage.

The command accepts Boolean arguments in any capitalization. A null player list loads as empty. New automatic Vanish settings use the correct `vanish.allow` label and existing `vanish.use` labels still work.

Running `/vanish false` cancels only that staff member’s saved restore, even if they are already visible. A reappearance veto preserves the entry. Cancellation and unload write a temporary file with Oxide’s serializer before replacing `VanishPlayers.json`.

Inventory inspection rechecks the connection and permission when opening the panel. The physics update honors the metabolism setting. A disk-only save patch keeps temporary underground moves out of world saves.

The offline simulation passed and the proposed file compiled against the December 18 Rust Linux references with Oxide 2.0.8159. Private server verification is still pending.
