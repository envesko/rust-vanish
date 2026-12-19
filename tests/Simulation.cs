using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;

class Simulation
{
    // PLUGIN MEMBERS

    static int Main()
    {
        new Harmony("envesko.vanish.simulation").PatchAll();
        int failures = 0;
        void Test(string name, Action run)
        {
            BasePlayer.invisPlayers.Clear();
            Interface.veto = false;
            try { run(); Console.WriteLine("PASS " + name); }
            catch (Exception ex) { failures++; Console.WriteLine("FAIL " + name + ": " + ex.Message); }
        }
        foreach (bool limited in new[] { true, false })
        foreach (bool phrase in new[] { true, false })
        {
            Test($"Gift delivery, limited={limited}, phrase={phrase}", () =>
            {
                var player = new BasePlayer { limitNetworking = limited };
                var gift = new Item();
                player.GiveItem(phrase ? gift.SetItemOwnership(player, new Translate.Phrase())
                                       : gift.SetItemOwnership(player, "calendar"));
                Require(player.Gift == gift && gift.Owner == (limited ? null : player));
                Require(gift.Calls == (limited ? 0 : 1));
            });
        }
        Test("An absent player still goes through Rust's ownership method", () =>
        {
            var gift = new Item();
            Require(gift.SetItemOwnership(null, "calendar") == gift && gift.Calls == 1);
        });
        Test("Restore a hidden admin across disconnect and reconnect", () =>
        {
            var plugin = new Simulation();
            var player = new BasePlayer();
            plugin.Disappear(player);
            Require(player.isInvisible && BasePlayer.invisPlayers.Contains(player));
            player.IsConnected = false;
            plugin.OnPlayerDisconnected(player, "quit");
            Require(!plugin._hiddenPlayers.IsHidden(player.userID));
            // Rust restores its native registration while Vanish waits for the snapshot.
            BasePlayer.invisPlayers.Remove(player);
            player.Connection = new Connection();
            player.IsConnected = true;
            player.Receiving = true;
            plugin.OnPlayerConnected(player);
            BasePlayer.invisPlayers.Add(player);
            player.Receiving = false;
            plugin.timer.pending();
            Require(plugin._hiddenPlayers.IsHidden(player.userID) && player.Updates == 2);
            Require(BasePlayer.invisPlayers.Count == 1 && player.isInvisible);
        });
        Test("Ordinary player does not inherit invisibility", () =>
        {
            var plugin = new Simulation { authorized = false };
            var player = new BasePlayer();
            plugin.OnPlayerConnected(player);
            Require(!player.isInvisible && !player.limitNetworking && player.Updates == 0);
            player.IsConnected = false;
            plugin.OnPlayerDisconnected(player, "quit");
            Require(BasePlayer.invisPlayers.Count == 0 && plugin._hiddenOffline.Count == 0);
        });
        Test("Reconnect when only Rust tracks invisibility", () =>
        {
            var plugin = new Simulation();
            var player = new BasePlayer { isInvisible = true };
            BasePlayer.invisPlayers.Add(player);
            plugin.OnPlayerConnected(player);
            Require(plugin._hiddenPlayers.IsHidden(player.userID) && player.Updates == 1);
            Require(BasePlayer.invisPlayers.Count == 1 && player.limitNetworking);
        });
        Test("Snapshot completion on the same connection restores Vanish once", () =>
        {
            var plugin = new Simulation();
            var player = new BasePlayer { Receiving = true };
            plugin.OnPlayerConnected(player);
            player.Receiving = false;
            plugin.timer.pending();
            plugin.OnPlayerConnected(player);
            Require(player.isInvisible && player.Updates == 1);
        });
        Test("Snapshot callback belongs to the original connection", () =>
        {
            var plugin = new Simulation();
            var player = new BasePlayer { Receiving = true };
            plugin.OnPlayerConnected(player);
            player.Connection = new Connection();
            player.Receiving = false;
            plugin.timer.pending();
            Require(!player.isInvisible && player.Updates == 0);
        });
        Test("Delayed connection callback after disconnect", () =>
        {
            var plugin = new Simulation();
            var player = new BasePlayer { Receiving = true };
            plugin.OnPlayerConnected(player);
            player.IsConnected = false;
            player.Receiving = false;
            plugin.timer.pending();
            Require(!player.isInvisible && !plugin._hiddenPlayers.IsHidden(player.userID));
        });
        Test("Vetoed transition leaves tracking unchanged", () =>
        {
            var plugin = new Simulation();
            var player = new BasePlayer();
            Interface.veto = true;
            plugin.Disappear(player);
            Require(!plugin._hiddenPlayers.IsHidden(player.userID) && !player.isInvisible);
        });
        return failures;
    }

    static void Require(bool ok) { if (!ok) throw new Exception("unexpected player or item state"); }
    class AutoPatch : Attribute { }
    public class Translate { public class Phrase { } }
    public class Item
    {
        public BasePlayer Owner;
        public int Calls;
        [MethodImpl(MethodImplOptions.NoInlining)]
        public Item SetItemOwnership(BasePlayer player, Translate.Phrase reason) { Calls++; Owner = player; return this; }
        [MethodImpl(MethodImplOptions.NoInlining)]
        public Item SetItemOwnership(BasePlayer player, string reason) { Calls++; Owner = player; return this; }
    }

    // Like Rust's ListHashSet, duplicate insertion must throw.
    public class NativePlayers : Dictionary<BasePlayer, bool>
    {
        public void Add(BasePlayer p) => Add(p, true);
        public bool Contains(BasePlayer p) => ContainsKey(p);
    }
    public class BasePlayer
    {
        public static NativePlayers invisPlayers = new();
        public Connection Connection = new();
        public ulong userID = 42;
        public string UserIDString => userID.ToString();
        public bool IsConnected = true, syncPosition = true, isInvisible, limitNetworking, Receiving;
        public bool _limitedNetworking => limitNetworking;
        public bool IsFlying => false;
        public bool isMounted => false;
        public object IPlayer => this;
        public int Updates;
        public Item Gift;
        public void GiveItem(Item gift) => Gift = gift ?? throw new Exception("null item passed to GiveItem");
        public enum PlayerFlags { ReceivingSnapshot }
        public bool HasPlayerFlag(PlayerFlags flag) => Receiving;
        public BasePlayer gameObject => this;
        public BasePlayer transform => this;
        public Vector3 position = new(0, 0, 0);
        public void AddComponent<T>() => Updates++;
        public bool TryGetComponent<T>(out T t) { t = default; return false; }
        public BasePlayer GetHeldEntity() => null;
        public void SetHeld(bool value) {}
        public void PauseFlyHackDetection(float time) {}
        public void DisablePlayerCollider() {}
        public void OnNetworkSubscribersLeave(object list) {}
        public void OcclusionMakeSubscribersForget() {}
        public void SendVoiceMutedByInvisibility() {}
        public void SendConsoleCommand(string command) {}
    }
    public record Vector3(float x, float y, float z);
    class VanishPositionUpdate {}
    public class Connection { public bool connected => false; public bool isAuthenticated => false; public object player => null; }
    class Timer { public Action pending; public void Once(float delay, Action action) => pending = action; }
    readonly Timer timer = new();
    readonly VanishedPlayers _hiddenPlayers = new();
    readonly List<ulong> _hiddenOffline = new();
    const string PermAllow = "allow", PermVanish = "permanent", noclip = "noclip";
    readonly object cachedVanishUI = null;
    readonly dynamic config = new { AntiHack = false, Metabolism = false, EnableSound = false, EnableGUI = false,
        EnableNotifications = false, NoClipOnVanish = false, NativeIcon = false, AboveWorldOnConnect = false,
        EnforceOnConnect = true, EnforceOnDisconnect = true, HideOnDisconnect = true, UnderWorldOnDisconnect = false };
    bool IsInvisible(BasePlayer player) => player._limitedNetworking;
    bool authorized = true;
    bool HasPerm(string id, string perm) => authorized && perm == PermAllow;
    void Reappear(BasePlayer player) => throw new Exception("unexpected reappear");
    void SubscribeToHooks() {}
    void UnSubscribeFromHooks() {}
    void Message(object p, string msg) {}
    void MetabolismPause(BasePlayer p) {}
    void SendEffect(BasePlayer p, string effect) {}
    static class Interface { public static bool veto; public static object CallHook(string hook, object p) => veto ? true : null; }
    static class SimpleAIMemory { public static void AddIgnorePlayer(BasePlayer p) {} }
    static class BaseEntity { public static class Query { public static class Server { public static void RemovePlayer(BasePlayer p) {} } } }
    static class UnityEngine { public static class Object { public static void Destroy(object o) {} } }
    static class Net { public static readonly Server sv = new(); public class Server { public Connection[] connections => Array.Empty<Connection>(); } }
    static class Pool { public static T Get<T>() where T : new() => new T(); public static void FreeUnmanaged<T>(ref T t) {} }
    static class ServerOcclusion { public static bool OcclusionEnabled => false; }
    static class Effect { public static readonly Server server = new(); public class Server { public void Run(string sound, Vector3 pos) {} } }
    static class CuiHelper { public static void AddUi(BasePlayer p, object ui) {} }
    static class TerrainMeta { public static class HeightMap { public static float GetHeight(Vector3 p) => 0; } }
}
