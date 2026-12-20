# Vanish changes

## 2.1.7 (Envesko)

Based on [Vanish 2.1.6](https://umod.org/plugins/vanish/updates) by Whispers88.

- Fix `RPC Error in RPC_RequestGift` when a hidden admin claims an Advent Calendar reward. Both `SetItemOwnership` overloads now return the original item to `GiveItem`.
- Restore hidden admins on reconnect without adding them to Rust’s invisibility list twice or rebuilding an active Vanish component.
- Ignore delayed snapshot callbacks after disconnect or connection replacement.
- Retry vetoed restores on a later login. While Rust still hides a permitted player awaiting restore, filter their signals and effects without activating Vanish.
- Check current permissions before restoring saved players. Release hidden sleepers on unload and restore eligible sleepers when Vanish loads again.
- Honor the disconnect setting for regular staff and avoid reappearance effects when permanent staff reconnect.
- Clean up Vanish on unload even when another plugin blocks ordinary reappearance. Preserve a replacement component when toggling or spectating in the same frame.
- Apply the lock hook setting and `vanish.unlock` to the reload shortcut on doors and storage.
- Treat `/vanish True` like `/vanish true` and load a null player list as empty.
- Show `vanish.allow` in newly generated automatic Vanish settings. Continue reading the old `vanish.use` labels.
- Honor the metabolism setting during physics updates.
- Recheck the staff member’s connection and `vanish.invviewer` before opening another player’s inventory.
- Update a staff member’s existing restart entry when they reappear or hide again. Authorized staff can also cancel a pending restore with `/vanish false` while already visible.
- Warn staff privately if their change could not be saved and tell them which command to retry.
- Write the restore list to a temporary file first so an interrupted write leaves the previous list intact.
- Restore position syncing, collision and metabolism for players who return visible after losing access, cancelling a restore or having it vetoed.
- Keep temporary underground moves out of world saves. Recover the original position before using the terrain fallback and respect later moves.
- Compare the numeric player ID without the deprecated `Get()` extension.

Existing 2.1.6 settings and player data work without migration. The file name, commands and permission names are unchanged.

Daily claim limits still apply. Rust may have recorded a failed claim before delivering the item. This patch cannot replay a previous claim or start the separate Christmas present event.
