# Fix calendar kicks and duplicate entries on reconnect

Proposed patch for Whispers88’s Vanish 2.1.6 on Rust with Oxide.

When an invisible player claims an Advent Calendar reward, Vanish skips the original `SetItemOwnership` call. The Harmony prefix leaves the result null. Rust then passes that result to `GiveItem` and the player can be disconnected with `RPC Error in RPC_RequestGift`.

Both ownership prefixes now return the original item for a hidden player. Visible players still use Rust’s normal ownership logic. The patch leaves daily limits and world event scheduling unchanged.

On reconnect, Rust may already have registered the player as invisible. The change avoids adding the same player twice, ignores delayed callbacks from a previous connection and respects a veto from `OnVanishDisappear` before tracking the player. It also replaces the deprecated ID accessor with a numeric comparison.

All 12 offline Harmony cases passed, including both ownership overloads, duplicate registration, snapshot timing, permissions and hook vetoes. The proposed file compiled against the December 18 Rust Linux references with Oxide 2.0.8159. Private server verification is still pending. No new commands, permission names, configuration keys or data migrations are required.
