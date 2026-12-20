using System;
using System.Collections.Generic;
using System.Linq;

partial class Simulation
{
    static void TestInteractions(Action<string, Action> test)
    {
        var locked = new BaseLock { Locked = true };
        foreach (var (name, slot, entityLocked, grant, hook, allowed) in new[]
        {
            ("No lock", null, false, false, false, true),
            ("Unlocked attachment", new BaseLock(), false, false, true, true),
            ("No unlock permission", locked, false, false, true, false),
            ("Authorized unlock", locked, false, true, true, true),
            ("Lock hook disabled", locked, false, true, false, false),
            ("Entity locked independently", null, true, true, true, false)
        })
        foreach (bool storage in new[] { false, true })
        {
            test($"{name} on {(storage ? "storage" : "door")} reload", () =>
            {
                var plugin = new Simulation { unlock = grant };
                plugin.config.UseCanUseLockedEntity = hook;
                var player = new BasePlayer();
                plugin.Disappear(player);
                var update = player.GetComponents<VanishPositionUpdate>().Single();
                if (storage)
                {
                    var box = new StorageContainer { Attached = slot, Locked = entityLocked };
                    update.Reload(box);
                    var loot = player.inventory.loot;
                    Require(loot.Cleared == allowed && player.PanelOpened == allowed);
                    Require(loot.Container == (allowed ? box.inventory : null));
                    return;
                }

                foreach (bool open in new[] { false, true })
                {
                    var door = new Door { Open = open, Attached = slot, Locked = entityLocked };
                    update.Reload(door);
                    Require(door.Open == (allowed ? !open : open));
                }
            });
        }
        test("Spectating restores only an active Vanish component", () =>
        {
            var plugin = new Simulation();
            var player = new BasePlayer { limitNetworking = true };
            plugin.OnPlayerSpectateEnd(player, "");
            Require(player.Updates == 0);
            plugin.Disappear(player);
            plugin.OnPlayerSpectate(player, "");
            plugin.OnPlayerSpectateEnd(player, "");
            player.EndFrame();
            Require(player.GetComponents<VanishPositionUpdate>().Single().enabled && player.localScale == Vector3.zero);
        });
        test("Deferred destruction leaves a replacement intact and resets on final reappear", () =>
        {
            var plugin = new Simulation();
            var player = new BasePlayer();
            plugin.Disappear(player);
            plugin.Reappear(player);
            plugin.Disappear(player);
            player.cachedCraftLevel = 2;
            player.EndFrame();
            Require(player.GetComponents<VanishPositionUpdate>().Length == 1);
            Require(player.localScale == Vector3.zero && player.cachedCraftLevel == 2);

            plugin.Reappear(player);
            player.EndFrame();
            Require(player.GetComponents<VanishPositionUpdate>().Length == 0);
            Require(player.localScale == Vector3.one && player.cachedCraftLevel == 0);
        });
    }

    public partial class BaseEntity
    {
        public bool Locked;
        public BaseLock Attached;
        public BaseLock GetLock() => Attached;
        public bool IsLocked() => Locked;
        public T GetComponent<T>() => default;
    }
    public class BaseLock : BaseEntity { }
    class Door : BaseEntity
    {
        public bool Open;
        public bool IsOpen() => Open;
        public void SetOpen(bool open, bool immediate) => Open = open;
    }
    class StorageContainer : BaseEntity { public readonly object inventory = new(); }
    class BaseMountable { public void AttemptMount(BasePlayer p, bool force) { } }
    public class Inventory
    {
        public readonly object containerMain = new(), containerWear = new(), containerBelt = new();
        public readonly Loot loot = new();
    }
    public class Loot
    {
        public bool Cleared, PositionChecks;
        public object Container, entitySource;
        public void Clear() => Cleared = true;
        public void AddContainer(object container) => Container = container;
        public void MarkDirty() { }
        public void SendImmediate() { }
    }

    public partial class BasePlayer
    {
        readonly List<VanishPositionUpdate> components = new();
        public T AddComponent<T>()
        {
            Updates++;
            var component = new VanishPositionUpdate(this);
            components.Add(component);
            return (T)(object)component;
        }
        public T[] GetComponents<T>() => components.OfType<T>().ToArray();
        public bool TryGetComponent<T>(out T component)
        {
            component = components.OfType<T>().FirstOrDefault();
            return component != null;
        }
        public void EndFrame()
        {
            foreach (var old in components.Where(c => c.PendingDestroy).ToArray())
            {
                old.FinishDestroy();
                components.Remove(old);
            }
        }
        public Vector3 localScale = Vector3.one;
        public float cachedCraftLevel, nextCheckTime, timeSinceLastMetabolism;
        public readonly List<TriggerWorkbench> triggers = new();
        public readonly Inventory inventory = new();
        public bool PanelOpened;
        public void ClientRPC(object target, string panel) => PanelOpened = true;
        public void SendNetworkUpdateImmediate() { }
        public void SetPlayerFlag(PlayerFlags flag, bool value) { }
        public BasePlayer metabolism => this;
        public BasePlayer eyes => this;
        public BasePlayer serverInput => this;
        public BasePlayer previous => this;
        public int buttons;
        public bool IsDown(int key) => true;
        public bool WasDown(int key) => true;
        public BaseEntity Target;
        public BaseEntity HeadRay() => Target;
    }
    record RaycastHit(BaseEntity Target) { public BaseEntity GetEntity() => Target; }
    static class Physics
    {
        public static bool Raycast(BaseEntity target, out RaycastHit hit, float distance, int mask)
        {
            hit = new RaycastHit(target);
            return target != null;
        }
    }
    static class RpcTarget { public static object Player(string method, BasePlayer p) => p; }
    static class RelationshipManager { public static object ServerInstance => null; }
    public class TriggerWorkbench { public void OnEntityLeave(BasePlayer p) { } }
    static class Time { public static float realtimeSinceStartup => 1f; }
    static class UnityEngine
    {
        public static class Object
        {
            public static void Destroy(object obj)
            {
                if (obj is VanishPositionUpdate update) update.PendingDestroy = true;
            }
        }
    }
    static class GameObject { public static void Destroy(object obj) { } }
    class VanishPositionUpdate
    {
        readonly BasePlayer player;
        const int _reload = 1, Layermask = 1;
        readonly object child = new(), col = new();
        public bool PendingDestroy, retired = false, enabled = true;
        public VanishPositionUpdate(BasePlayer p)
        {
            player = p;
            player.localScale = Vector3.zero; // Awake
        }
        public void Reload(BaseEntity entity) { player.Target = entity; FixedUpdate(); }
        public void EndSpectate() {}
        public void FinishDestroy() => OnDestroy();
        void UpdatePos() { }
        void RespawnCheck() { }
        void CancelInvoke(Action callback) { }
        void Destroy(object obj) => UnityEngine.Object.Destroy(obj);

        // COMPONENT MEMBERS
    }
}
