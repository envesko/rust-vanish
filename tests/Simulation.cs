using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Newtonsoft.Json;

partial class Simulation
{
    // PLUGIN MEMBERS

    static int Main()
    {
        new Harmony("envesko.vanish.simulation").PatchAll();
        int failures = 0;
        void Test(string name, Action run)
        {
            BasePlayer.invisPlayers.Clear();
            BasePlayer.Found = null;
            Interface.veto = false;
            Interface.reappearCalls = 0;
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
            Require(plugin._hiddenOffline.Count == 0);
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
        Test("Native invisibility alone does not opt a player into Vanish", () =>
        {
            var plugin = new Simulation();
            var player = new BasePlayer { isInvisible = true, limitNetworking = true };
            BasePlayer.invisPlayers.Add(player);
            plugin.OnPlayerConnected(player);
            Require(!plugin._hiddenPlayers.IsHidden(player.userID) && player.Updates == 0);
            player.IsConnected = false;
            plugin.OnPlayerDisconnected(player, "quit");
            Require(plugin._hiddenOffline.Count == 0);
            Require(BasePlayer.invisPlayers.Contains(player) && player.isInvisible);
        });
        Test("Vetoed offline restore stays pending until a later successful reconnect", () =>
        {
            var plugin = new Simulation();
            var player = new BasePlayer();
            plugin._hiddenOffline.Add(player.userID);
            Interface.veto = true;
            plugin.OnPlayerConnected(player);
            Require(!player.isInvisible && plugin._hiddenOffline.Contains(player.userID));
            Interface.veto = false;
            plugin.OnPlayerConnected(player);
            Require(player.isInvisible && plugin._hiddenOffline.Count == 0 && player.Updates == 1);
        });
        Test("Permanent alone restores without a reappearance", () =>
        {
            var plugin = new Simulation { authorized = false, permanent = true };
            plugin.config.HideOnDisconnect = false;
            var player = new BasePlayer();
            plugin.Disappear(player);
            player.IsConnected = false;
            plugin.OnPlayerDisconnected(player, "quit");
            Require(plugin._hiddenOffline.Contains(player.userID));
            player.IsConnected = true;
            plugin.OnPlayerConnected(player);
            Require(player.isInvisible && plugin._hiddenOffline.Count == 0 && Interface.reappearCalls == 0);
        });
        foreach (var (keep, allowed) in new[] { (false, true), (true, false), (false, false) })
        Test($"Disconnect clears non-permanent state, keep={keep}, allowed={allowed}", () =>
        {
            var plugin = new Simulation();
            var player = new BasePlayer();
            plugin.Disappear(player);
            plugin.config.HideOnDisconnect = keep;
            plugin.authorized = allowed;
            player.IsConnected = false;
            plugin.OnPlayerDisconnected(player, "quit");
            Require(!player.limitNetworking && !player.isInvisible && plugin._hiddenOffline.Count == 0);
            player.IsConnected = true;
            plugin.OnPlayerConnected(player);
            Require(!player.limitNetworking && !plugin._hiddenPlayers.IsHidden(player.userID));
        });
        Test("A veto cannot keep a disconnected player active when hiding is disabled", () =>
        {
            var plugin = new Simulation();
            var player = new BasePlayer();
            plugin.Disappear(player);
            plugin.config.HideOnDisconnect = false;
            player.IsConnected = false;
            Interface.veto = true;
            plugin.OnPlayerDisconnected(player, "quit");
            player.EndFrame();
            Require(!player.limitNetworking && !plugin._hiddenPlayers.IsHidden(player.userID));
            Require(player.GetComponents<VanishPositionUpdate>().Length == 0 && plugin._hiddenOffline.Count == 0);
        });
        Test("Automatic disconnect still restores a permitted player", () =>
        {
            var plugin = new Simulation();
            plugin.config.EnforceOnDisconnect = true;
            var player = new BasePlayer { IsConnected = false };
            plugin.OnPlayerDisconnected(player, "quit");
            Require(plugin._hiddenOffline.Contains(player.userID));
            player.IsConnected = true;
            plugin.OnPlayerConnected(player);
            Require(plugin._hiddenPlayers.IsHidden(player.userID) && plugin._hiddenOffline.Count == 0);
        });
        Test("Reload checks current grants before restoring saved players", () =>
        {
            var plugin = new Simulation { authorized = false };
            var player = BasePlayer.Found = new BasePlayer();
            plugin._hiddenOffline.Add(player.userID);
            plugin.InitVanishedPlayers();
            Require(!player.limitNetworking && plugin._hiddenOffline.Count == 0);
            plugin.authorized = true;
            plugin._hiddenOffline.Add(player.userID);
            plugin.InitVanishedPlayers();
            Require(player.isInvisible && plugin._hiddenOffline.Count == 0);
        });
        Test("Ordinary reappearance respects a veto, unload still cleans up", () =>
        {
            var plugin = new Simulation();
            var player = new BasePlayer();
            plugin.Disappear(player);
            Interface.veto = true;
            plugin.Reappear(player);
            Require(player.isInvisible && player.limitNetworking);
            plugin.Unload();
            player.EndFrame();
            Require(!player.limitNetworking && !player.isInvisible && !BasePlayer.invisPlayers.Contains(player));
            Require(player.GetComponents<VanishPositionUpdate>().Length == 0 && plugin._hiddenOffline.Contains(player.userID));
        });
        Test("Null saved data initializes an empty list", () =>
        {
            var plugin = new Simulation();
            plugin.LoadData();
            plugin.InitVanishedPlayers();
            Require(plugin._hiddenOffline.Count == 0);
        });
        Test("Explicit Boolean commands are case-insensitive and a bare command toggles", () =>
        {
            var plugin = new Simulation();
            var player = new BasePlayer();
            foreach (string arg in new[] { "true", "True", "TRUE" })
            {
                plugin.VanishCommand(player, "vanish", new[] { arg });
                Require(player.isInvisible && player.Updates == 1);
            }
            plugin.VanishCommand(player, "vanish", new[] { "False" });
            Require(!player.isInvisible);
            plugin.VanishCommand(player, "vanish", Array.Empty<string>());
            Require(player.isInvisible);
        });
        Test("Automatic settings name the registered permission and read old files", () =>
        {
            var config = new Configuration();
            var labels = config.ToDictionary().Keys.Where(k => k.StartsWith("Automatically vanish")).ToList();
            Require(labels.Count == 2 && labels.All(k => k.Contains("vanish.allow")));
            foreach (string permission in new[] { "vanish.use", "vanish.allow" })
            {
                var settings = labels.ToDictionary(k => k.Replace("vanish.allow", permission), k => true);
                var parsed = JsonConvert.DeserializeObject<Configuration>(JsonConvert.SerializeObject(settings));
                Require(parsed.EnforceOnConnect && parsed.EnforceOnDisconnect);
            }
        });
        Test("Snapshot completion on the same connection restores Vanish once", () =>
        {
            var plugin = new Simulation();
            plugin.config.EnforceOnConnect = true;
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
            plugin.config.EnforceOnConnect = true;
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
            plugin.config.EnforceOnConnect = true;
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
        TestInteractions(Test);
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
    public interface IPlayer { object Object { get; } }
    public partial class BasePlayer : BaseEntity, IPlayer
    {
        public static BasePlayer Found;
        public static BasePlayer FindByID(ulong id) => Found?.userID == id ? Found : null;
        public static NativePlayers invisPlayers = new();
        public Connection Connection = new();
        public ulong userID = 42;
        public string UserIDString => userID.ToString();
        public bool IsConnected = true, syncPosition = true, isInvisible, limitNetworking, Receiving;
        public bool _limitedNetworking { get => limitNetworking; set => limitNetworking = value; }
        public bool IsFlying => false;
        public bool isMounted => false;
        public IPlayer IPlayer => this;
        public object Object => this;
        public int Updates;
        public Item Gift;
        public void GiveItem(Item gift) => Gift = gift ?? throw new Exception("null item passed to GiveItem");
        public enum PlayerFlags { ReceivingSnapshot, Workbench1, Workbench2, Workbench3 }
        public bool HasPlayerFlag(PlayerFlags flag) => Receiving;
        public BasePlayer gameObject => this;
        public BasePlayer transform => this;
        public Vector3 position = new(0, 0, 0);
        public static void ResetAntiHack(BasePlayer p, params object[] args) {}
        public void UpdateNetworkGroup() {}
        public void SendNetworkUpdate() {}
        public void EnablePlayerCollider() {}
        public BasePlayer GetHeldEntity() => null;
        public void SetHeld(bool value) {}
        public void PauseFlyHackDetection(float time) {}
        public void DisablePlayerCollider() {}
        public void OnNetworkSubscribersLeave(object list) {}
        public void OcclusionMakeSubscribersForget() {}
        public void SendVoiceMutedByInvisibility() {}
        public void SendConsoleCommand(string command) {}
    }
    public record Vector3(float x, float y, float z)
    {
        public static readonly Vector3 zero = new(0, 0, 0), one = new(1, 1, 1);
    }
    public class Connection { public bool active; public bool connected => false; public bool isAuthenticated => false; public object player => null; }
    class Timer { public Action pending; public void Once(float delay, Action action) => pending = action; }
    readonly Timer timer = new();
    readonly VanishedPlayers _hiddenPlayers = new();
    List<ulong> _hiddenOffline = new();
    const string PermAllow = "vanish.allow", PermVanish = "vanish.permanent", noclip = "noclip";
    const string PermUnlock = "vanish.unlock", PermInvView = "vanish.invviewer";
    readonly object cachedVanishUI = null;
    readonly Configuration config = new();
    static Simulation vanish;
    Simulation() { vanish = this; }
    object _registeredhooks { get; set; }
    object _EmptyDmgList { get; set; }
    class SavedData { public T ReadObject<T>() => JsonConvert.DeserializeObject<T>("null"); }
    readonly SavedData _hiddenOfflineData = new();
    void SaveData() {}
    void Puts(string msg) {}
    bool IsInvisible(BasePlayer player) => player._limitedNetworking;
    bool authorized = true, permanent, unlock;
    bool HasPerm(string id, string perm) => perm switch
    {
        PermAllow => authorized, PermVanish => permanent, PermUnlock => unlock, _ => false
    };
    void SubscribeToHooks() {}
    void UnSubscribeFromHooks() {}
    void Message(object p, string msg) {}
    void MetabolismPause(BasePlayer p) {}
    void RestartMetabolism(BasePlayer p) {}
    void SendEffect(BasePlayer p, string effect) {}
    static class Interface
    {
        public static bool veto;
        public static int reappearCalls;
        public static object CallHook(string hook, object p)
        {
            if (hook == "OnVanishReappear") reappearCalls++;
            return veto ? true : null;
        }
    }
    static class AntiHack { public const int PlayerStates = 0, PlayerNoclipStates = 0, PlayerSpeedhackStates = 0, PlayerFlyhackStates = 0; }
    static class SimpleAIMemory { public static void AddIgnorePlayer(BasePlayer p) {} public static void RemoveIgnorePlayer(BasePlayer p) {} }
    public partial class BaseEntity { public static class Query { public static class Server { public static void RemovePlayer(BasePlayer p) {} public static void AddPlayer(BasePlayer p) {} } } }
    static class Net { public static readonly Server sv = new(); public class Server { public Connection[] connections => Array.Empty<Connection>(); } }
    static class Pool { public static T Get<T>() where T : new() => new T(); public static void FreeUnmanaged<T>(ref T t) {} }
    static class ServerOcclusion { public static bool OcclusionEnabled => false; }
    static class Effect { public static readonly Server server = new(); public class Server { public void Run(string sound, Vector3 pos) {} } }
    static class CuiHelper { public static void AddUi(BasePlayer p, object ui) {} public static void DestroyUi(BasePlayer p, string name) {} }
    static class TerrainMeta { public static class HeightMap { public static float GetHeight(Vector3 p) => 0; } }
}
