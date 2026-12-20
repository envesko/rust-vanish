# Advent Calendar kicks vanished admins with RPC_RequestGift on Vanish 2.1.6

Hi Whispers88,

We saw an admin disconnect when claiming an Advent Calendar gift with Vanish 2.1.6. The server logged a `NullReferenceException` immediately before `RPC Error in RPC_RequestGift`.

To reproduce, use an account with `vanish.allow` and an unclaimed day, run `/vanish`, then claim the gift. The player should receive the item and stay connected.

We reproduced a null item in both `SetItemOwnership` overloads in an offline Harmony test. When the player is hidden, the prefix skips the original method without assigning its result. Rust passes that result to `GiveItem`.

We tested this prefix for both overloads while keeping their existing Harmony targets.

```csharp
private static bool Prefix(Item __instance, BasePlayer player, ref Item __result)
{
    if (player == null || !player._limitedNetworking) return true;
    __result = __instance;
    return false;
}
```

The hidden and visible player cases passed offline. The patch compiled with Oxide 2.0.8159 and the December 18 Rust Linux references. We still need to verify it in game. Would you like the diff for review?
