using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Newtonsoft.Json;

partial class Simulation
{
    // PLUGIN MEMBERS

    static int Main()
    {
        var harmony = new Harmony("envesko.vanish.simulation");
        harmony.PatchAll();
        int failures = 0;
        void Test(string name, Action run)
        {
            BasePlayer.invisPlayers.Clear();
            BasePlayer.Found = null;
            Effect.server.Runs = 0;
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
            Require(!_hiddenPlayers.IsHidden(player.userID));
            // Rust restores its native registration while Vanish waits for the snapshot.
            BasePlayer.invisPlayers.Remove(player);
            player.Connection = new Connection();
            player.IsConnected = true;
            player.Receiving = true;
            plugin.OnPlayerConnected(player);
            BasePlayer.invisPlayers.Add(player);
            player.Receiving = false;
            plugin.timer.pending();
            Require(_hiddenPlayers.IsHidden(player.userID) && player.Updates == 2);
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
            Require(!_hiddenPlayers.IsHidden(player.userID) && player.Updates == 0);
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
            Require(!player.limitNetworking && !_hiddenPlayers.IsHidden(player.userID));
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
            Require(!player.limitNetworking && !_hiddenPlayers.IsHidden(player.userID));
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
            Require(_hiddenPlayers.IsHidden(player.userID) && plugin._hiddenOffline.Count == 0);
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
        foreach (bool permanent in new[] { false, true })
        Test($"Unload releases a disconnected sleeper and reload restores it, permanent={permanent}", () =>
        {
            var plugin = new Simulation { authorized = !permanent, permanent = permanent };
            var player = BasePlayer.Found = new BasePlayer();
            plugin.Disappear(player);
            player.IsConnected = false;
            plugin.OnPlayerDisconnected(player, "quit");
            player.EndFrame();
            // Rust removes the active lookup and native registration when the player sleeps.
            BasePlayer.invisPlayers.Remove(player);
            player.Connection = null;
            plugin.config.PublicSound = true;
            plugin.Unload();
            Require(!player.isInvisible && !player.limitNetworking && player.syncPosition && player.ColliderEnabled);
            Require(player.OfflineCalls == 0 && Effect.server.Runs == 0);
            Require(plugin.Saved == "[42]");

            var next = new Simulation { authorized = !permanent, permanent = permanent };
            next._hiddenOfflineData.Json = plugin.Saved;
            next.LoadData();
            next.InitVanishedPlayers();
            Require(player.limitNetworking && !player.syncPosition && !player.ColliderEnabled);
            Require(_hiddenPlayers.Count == 0 && next._hiddenOffline.Contains(player.userID));
        });
        Test("Unload leaves missing and visible records alone", () =>
        {
            var plugin = new Simulation();
            var player = BasePlayer.Found = new BasePlayer { IsConnected = false };
            plugin._hiddenOffline.Add(player.userID);
            plugin._hiddenOffline.Add(43);
            plugin.Unload();
            Require(player.NetworkUpdates == 0 && player.OfflineCalls == 0);
            Require(JsonConvert.DeserializeObject<HashSet<ulong>>(plugin.Saved).SetEquals(new ulong[] { 42, 43 }));
        });
        foreach (var (moved, visible) in new[] { (false, false), (true, false), (false, true) })
        Test($"Unload reverses only Vanish's own underground move, moved again={moved}, visible={visible}", () =>
        {
            var plugin = new Simulation();
            plugin.config.UnderWorldOnDisconnect = true;
            var original = new Vector3(1, 2, 3);
            var player = BasePlayer.Found = new BasePlayer { position = original };
            plugin.Disappear(player);
            player.IsConnected = false;
            plugin.OnPlayerDisconnected(player, "quit");
            Require(player.position.y < 0);
            var other = new Vector3(5, -8, 6);
            if (moved) player.position = other;
            if (visible) player.isInvisible = player.limitNetworking = false;
            plugin.Unload();
            Require(player.position == (moved ? other : original));
        });
        Test("A revoked grant cannot leave a returning player at the sleeper location", () =>
        {
            var plugin = new Simulation();
            plugin.config.UnderWorldOnDisconnect = true;
            plugin.config.AboveWorldOnConnect = false;
            var original = new Vector3(1, 2, 3);
            var player = BasePlayer.Found = new BasePlayer { position = original };
            plugin.Disappear(player);
            player.IsConnected = false;
            plugin.OnPlayerDisconnected(player, "quit");
            Require(player.position.y < 0);
            plugin.authorized = false;
            player.IsConnected = true;
            plugin.OnPlayerConnected(player);
            Require(player.position == original && player.ColliderEnabled && !player.limitNetworking);
        });
        foreach (bool relocate in new[] { false, true })
        foreach (bool revoke in new[] { false, true })
        Test($"A veto retains concealment until the next login, relocated={relocate}, revoked={revoke}", () =>
        {
            var plugin = new Simulation();
            plugin.config.UnderWorldOnDisconnect = relocate;
            var player = BasePlayer.Found = new BasePlayer { position = new Vector3(8, 14, 10) };
            plugin.Disappear(player);
            CheckOutput(player, filtered: true);
            player.IsConnected = false;
            plugin.OnPlayerDisconnected(player, "quit");
            player.EndFrame();
            BasePlayer.invisPlayers.Remove(player);
            player.IsConnected = true;
            Interface.veto = true;
            plugin.OnPlayerConnected(player);
            Require(_hiddenPlayers.Count == 0 && player.Updates == 1 && player.limitNetworking);
            Require(player.isInvisible && !player.ColliderEnabled);
            Require(plugin._hiddenOffline.Contains(player.userID));
            CheckOutput(player, filtered: true);
            player.IsConnected = false;
            plugin.OnPlayerDisconnected(player, "quit");
            player.isInvisible = player.limitNetworking = false;
            player.IsConnected = true;
            plugin.authorized = !revoke;
            CheckOutput(player, filtered: false);
            Interface.veto = false;
            plugin.OnPlayerConnected(player);
            Require(_hiddenPlayers.IsHidden(player.userID) == !revoke && plugin._hiddenOffline.Count == 0);
            if (!revoke) plugin.Reappear(player);
            Require(player.syncPosition && player.ColliderEnabled && !player.MetabolismPaused);
            CheckOutput(player, filtered: false);
        });
        Test("Pending filters require saved state, current permission and native concealment", () =>
        {
            var plugin = new Simulation();
            var player = BasePlayer.Found = new BasePlayer { isInvisible = true };
            CheckOutput(player, filtered: false);
            plugin._hiddenOffline.Add(player.userID);
            Interface.veto = true;
            plugin.OnPlayerConnected(player);
            CheckOutput(player, filtered: true);
            plugin.authorized = false;
            CheckOutput(player, filtered: false);
            plugin.Unload();
            Require(!player.isInvisible && plugin.Saved == "[42]");
        });
        foreach (bool enabled in new[] { false, true })
        Test($"Physics updates honor the metabolism option, enabled={enabled}", () =>
        {
            var plugin = new Simulation();
            plugin.config.Metabolism = enabled;
            var player = new BasePlayer();
            plugin.Disappear(player);
            player.timeSinceLastMetabolism = 13;
            player.GetComponents<VanishPositionUpdate>().Single().Reload(null);
            Require(player.timeSinceLastMetabolism == (enabled ? 0 : 13));
        });
        foreach (bool direct in new[] { false, true })
        foreach (string change in new[] { "none", "revoked", "disconnected", "replaced" })
        Test($"Delayed inventory check, direct={direct}, change={change}", () =>
        {
            var plugin = new Simulation { inspect = true };
            var target = BasePlayer.Found = new BasePlayer { userID = 100 };
            var player = new BasePlayer { Target = target };
            plugin.InventoryViewerCMD(player, "inv", direct ? new[] { "100" } : Array.Empty<string>());
            Require(plugin.timer.pending != null && !player.PanelOpened);
            if (change == "revoked") plugin.inspect = false;
            if (change == "disconnected") player.IsConnected = false;
            if (change == "replaced") player.Connection = new Connection();
            plugin.timer.pending();
            Require(player.PanelOpened == (change == "none"));
            Require(player.inventory.loot.Container == (change == "none" ? target.inventory.containerBelt : null));
        });
        foreach (bool allowed in new[] { true, false })
        Test($"Explicit visible state cancels a vetoed restore only when authorized, allowed={allowed}", () =>
        {
            var plugin = new Simulation();
            var player = BasePlayer.Found = new BasePlayer();
            plugin._hiddenOffline.Add(player.userID);
            Interface.veto = true;
            plugin.OnPlayerConnected(player);
            Require(!player.isInvisible && plugin._hiddenOffline.Contains(player.userID));
            plugin.authorized = allowed;
            plugin.VanishCommand(player, "vanish", new[] { "false" });
            Require(Interface.reappearCalls == 0);
            plugin.Unload();
            var replacement = new Simulation();
            replacement._hiddenOfflineData.Json = plugin.Saved;
            replacement.LoadData();
            Interface.veto = false;
            replacement.InitVanishedPlayers();
            Require(player.isInvisible == !allowed);
        });
        foreach (string state in new[] { "visible", "native-only", "restored" })
        Test($"Cancellation survives a restart without unload and preserves other restores, state={state}", () =>
        {
            var plugin = new Simulation();
            plugin._hiddenOfflineData.Json = "[42,43,44]";
            plugin.LoadData();
            var other = new BasePlayer { userID = 43 };
            plugin.OnPlayerConnected(other);
            Require(other.isInvisible && !plugin._hiddenOffline.Contains(other.userID));
            plugin.Disappear(new BasePlayer { userID = 45 }); // Not in the last save.
            var player = new BasePlayer { isInvisible = state == "native-only" };
            Interface.veto = state != "restored";
            plugin.OnPlayerConnected(player);
            Require(plugin._hiddenOffline.Contains(player.userID) == Interface.veto);
            Interface.veto = false;
            plugin.VanishCommand(player, "vanish", new[] { "false" });
            Require(!player.isInvisible && !player.limitNetworking && other.isInvisible);
            Require(plugin._hiddenOffline.SetEquals(new ulong[] { 44 }));

            // An orderly Unload would mask a stale or incomplete VanishPlayers file.
            var next = new Simulation();
            next._hiddenOfflineData.Json = plugin.Saved;
            next.LoadData();
            Require(next._hiddenOffline.SetEquals(new ulong[] { 43, 44 }));
            var returning = new BasePlayer { userID = 43 };
            next.OnPlayerConnected(returning);
            Require(returning.isInvisible);
        });
        Test("A reappearance veto leaves native concealment and the saved restore intact", () =>
        {
            var plugin = new Simulation();
            plugin._hiddenOfflineData.Json = "[42]";
            plugin.LoadData();
            var player = new BasePlayer { isInvisible = true };
            Interface.veto = true;
            plugin.VanishCommand(player, "vanish", new[] { "false" });
            Require(Interface.reappearCalls == 1 && player.isInvisible);
            Require(plugin._hiddenOffline.Contains(player.userID) && plugin.Saved == "[42]");
        });
        foreach (string action in new[] { "true", "toggle", "veto", "disconnect", "automatic", "keep off", "revoked" })
        Test($"Hide again after a saved cancellation and restart without unload, action={action}", () =>
        {
            var plugin = new Simulation();
            plugin._hiddenOfflineData.Json = "[42,43,44]";
            plugin.LoadData();
            var player = new BasePlayer();
            plugin.OnPlayerConnected(player);
            plugin.VanishCommand(player, "vanish", new[] { "false" });
            plugin.VanishCommand(new BasePlayer { userID = 44 }, "vanish", new[] { "false" });
            Require(plugin.Saved == "[43]");
            if (action == "automatic") plugin.config.EnforceOnDisconnect = true;
            else
            {
                Interface.veto = action == "veto";
                plugin.VanishCommand(player, "vanish", action == "toggle" ? Array.Empty<string>() : new[] { "true" });
                Require(player.isInvisible == !Interface.veto);
            }
            if (action is "disconnect" or "automatic" or "keep off" or "revoked")
            {
                plugin.config.HideOnDisconnect = action != "keep off";
                plugin.authorized = action != "revoked";
                player.IsConnected = false;
                plugin.OnPlayerDisconnected(player, "quit");
            }

            Interface.veto = false;
            var next = new Simulation();
            next._hiddenOfflineData.Filename = plugin._hiddenOfflineData.Filename;
            next.LoadData();
            var returning = new BasePlayer();
            next.OnPlayerConnected(returning);
            Require(returning.isInvisible == (action is "true" or "toggle" or "disconnect" or "automatic"));
            Require(next._hiddenOffline.SetEquals(new ulong[] { 43 }));
        });
        foreach (bool hidden in new[] { true, false })
        Test($"A failed cancellation warns the caller even with notifications off, hidden={hidden}", () =>
        {
            var plugin = new Simulation();
            plugin.config.EnableNotifications = false;
            plugin._hiddenOfflineData.Json = "[42,43]";
            plugin.LoadData();
            plugin.VanishCommand(new BasePlayer(), "vanish", new[] { "false" });
            var player = new BasePlayer { userID = 43 };
            if (hidden) plugin.OnPlayerConnected(player);
            plugin._hiddenOfflineData.FailWrite = true;
            plugin.VanishCommand(player, "vanish", new[] { "false" });
            Require(!player.isInvisible && plugin.Saved == "[43]");
            Require(plugin.messages.Single() == (player, "CancelSaveFailed"));
            plugin._hiddenOfflineData.FailWrite = false;
            plugin.VanishCommand(player, "vanish", new[] { "false" });
            Require(plugin.Saved == "[]" && plugin.messages.Count == 1);
        });
        foreach (bool disconnect in new[] { true, false })
        Test($"A failed hide warns the caller and can be retried, disconnect={disconnect}", () =>
        {
            var plugin = new Simulation();
            plugin._hiddenOfflineData.Json = "[42,43]";
            plugin.LoadData();
            var player = new BasePlayer();
            plugin.VanishCommand(player, "vanish", new[] { "false" });
            plugin._hiddenOfflineData.FailWrite = true;
            plugin.VanishCommand(player, "vanish", new[] { "true" });
            Require(player.isInvisible && plugin.Saved == "[43]");
            Require(plugin.messages.Single() == (player, "HideSaveFailed"));
            plugin._hiddenOfflineData.FailWrite = false;
            if (disconnect)
            {
                player.IsConnected = false;
                plugin.OnPlayerDisconnected(player, "quit");
            }
            else plugin.VanishCommand(player, "vanish", new[] { "true" });
            Require(JsonConvert.DeserializeObject<HashSet<ulong>>(plugin.Saved).SetEquals(new ulong[] { 42, 43 }));
            Require(player.Updates == 1);
        });
        foreach (bool unloading in new[] { false, true })
        Test($"An interrupted restore write leaves the previous file readable, unloading={unloading}", () =>
        {
            var plugin = new Simulation();
            plugin._hiddenOfflineData.Json = "[42,43]";
            plugin.LoadData();
            var player = new BasePlayer();
            plugin.OnPlayerConnected(player);
            plugin._hiddenOfflineData.InterruptWrite = true;
            if (unloading) plugin.Unload();
            else plugin.VanishCommand(player, "vanish", new[] { "false" });
            Require(plugin._hiddenOfflineData.Interrupted && plugin.Saved == "[42,43]");

            var next = new Simulation();
            next._hiddenOfflineData.Filename = plugin._hiddenOfflineData.Filename;
            next.LoadData();
            Require(next._hiddenOffline.SetEquals(new ulong[] { 42, 43 }));
            next.VanishCommand(new BasePlayer(), "vanish", new[] { "false" });
            Require(next.Saved == "[43]");
        });
        foreach (string phase in new[] { "loading", "vetoed", "vetoed without recovery" })
        Test($"A visible returning player can cancel a relocation without another veto, phase={phase}", () =>
        {
            var plugin = new Simulation();
            plugin.config.UnderWorldOnDisconnect = true;
            plugin.config.AboveWorldOnConnect = phase != "vetoed without recovery";
            var player = new BasePlayer { position = new Vector3(8, 14, 10) };
            plugin.Disappear(player);
            player.IsConnected = false;
            plugin.OnPlayerDisconnected(player, "quit");
            player.isInvisible = player.limitNetworking = false;
            BasePlayer.invisPlayers.Remove(player);
            player.Receiving = phase == "loading";
            player.IsConnected = true;
            var newer = player.position = new Vector3(2, 3, 4);
            Interface.veto = true;
            plugin.OnPlayerConnected(player);
            Require(plugin._hiddenOffline.Contains(player.userID));
            if (!player.Receiving) Require(player.syncPosition && player.ColliderEnabled && !player.MetabolismPaused);
            plugin.VanishCommand(player, "vanish", new[] { "false" });
            Require(player.syncPosition && player.ColliderEnabled && !player.MetabolismPaused);
            Require(Interface.reappearCalls == 0 && player.position == newer && plugin._hiddenOffline.Count == 0);
        });
        foreach (bool moved in new[] { false, true })
        foreach (bool cleared in new[] { false, true })
        Test($"Revoked reconnect restores player state, moved again={moved}, native flags cleared={cleared}", () =>
        {
            var plugin = new Simulation();
            plugin.config.UnderWorldOnDisconnect = true;
            var original = new Vector3(8, 14, 10);
            var player = new BasePlayer { position = original };
            plugin.Disappear(player);
            player.IsConnected = false;
            plugin.OnPlayerDisconnected(player, "quit");
            var newer = new Vector3(3, -4, 5);
            if (moved) player.position = newer;
            if (cleared)
            {
                player.isInvisible = player.limitNetworking = false;
                BasePlayer.invisPlayers.Remove(player);
            }
            Require(!player.syncPosition && !player.ColliderEnabled && player.MetabolismPaused);
            plugin.authorized = false;
            Interface.veto = true;
            player.IsConnected = true;
            plugin.OnPlayerConnected(player);
            Require(player.position == (moved ? newer : original));
            Require(player.syncPosition && player.ColliderEnabled && !player.MetabolismPaused);
            Require(!player.limitNetworking && !player.isInvisible && plugin._hiddenOffline.Count == 0);
        });
        Test("Only world saves substitute the original sleeper position", () =>
        {
            var plugin = new Simulation();
            plugin.config.UnderWorldOnDisconnect = true;
            var original = new Vector3(8, 14, 10);
            var player = new BasePlayer { position = original };
            plugin.Disappear(player);
            player.IsConnected = false;
            plugin.OnPlayerDisconnected(player, "quit");
            var underground = player.position;
            Require(underground.y < 0);
            Require(player.SavedPosition(false, false) == underground);
            Require(player.SavedPosition(true, true) == underground);
            Require(player.SavedPosition(true, false) == original && player.position == underground);
            player.position = new Vector3(3, -4, 5);
            Require(player.SavedPosition(true, false) == player.position);
        });
        Test("Parent-relative sleeper coordinates are left alone", () =>
        {
            var plugin = new Simulation();
            plugin.config.UnderWorldOnDisconnect = true;
            var player = new BasePlayer { Parent = new BaseEntity(), position = new Vector3(1, 2, 3) };
            plugin.Disappear(player);
            player.IsConnected = false;
            plugin.OnPlayerDisconnected(player, "quit");
            Require(player.position.y == 2);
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
            Require(!player.isInvisible && !_hiddenPlayers.IsHidden(player.userID));
        });
        Test("Vetoed transition leaves tracking unchanged", () =>
        {
            var plugin = new Simulation();
            var player = new BasePlayer();
            Interface.veto = true;
            plugin.Disappear(player);
            Require(!_hiddenPlayers.IsHidden(player.userID) && !player.isInvisible);
        });
        TestInteractions(Test);
        Test("A missing disk patch disables underground relocation", () =>
        {
            harmony.Unpatch(AccessTools.DeclaredMethod(typeof(BasePlayer), "Save"), HarmonyPatchType.Postfix, harmony.Id);
            var plugin = new Simulation();
            plugin.config.UnderWorldOnDisconnect = true;
            var player = new BasePlayer { position = new Vector3(1, 2, 3) };
            plugin.Disappear(player);
            player.IsConnected = false;
            plugin.OnPlayerDisconnected(player, "quit");
            Require(player.position.y == 2 && player.limitNetworking);
        });
        return failures;
    }

    static void CheckOutput(BasePlayer player, bool filtered)
    {
        var entity = new BaseEntity();
        entity.SignalBroadcast(default, "", new Connection { userid = player.userID }, "", 0);
        var effect = new Effect { source = player.userID };
        EffectNetwork.Send(effect, default);
        Require(entity.Broadcast == !filtered && effect.Sent == !filtered);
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
    public class BaseNetworkable
    {
        public class EntityPosition { public Vector3 pos; }
        public class Entity { public EntityPosition baseEntity = new(); public object parent; }
        public struct SaveInfo { public bool forDisk, forTransfer; public Entity msg; }
    }
    public partial class BasePlayer : BaseEntity, IPlayer
    {
        public static IEnumerable<BasePlayer> allPlayerList => new[] { Found };
        public string displayName = "player";
        public BaseEntity Parent;
        public BaseEntity GetParentEntity() => Parent;
        public void InvalidateSaveCache() {}
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void Save(BaseNetworkable.SaveInfo info)
        {
            info.msg.baseEntity.pos = position;
            info.msg.parent = Parent;
        }
        public Vector3 SavedPosition(bool disk, bool transfer)
        {
            var info = new BaseNetworkable.SaveInfo { forDisk = disk, forTransfer = transfer, msg = new() };
            Save(info);
            return info.msg.baseEntity.pos;
        }
        public static BasePlayer Found;
        public static BasePlayer FindByID(ulong id) => Found?.userID == id && Found.IsConnected ? Found : null;
        public static BasePlayer FindAwakeOrSleepingByID(ulong id) => Found?.userID == id ? Found : null;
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
        public int NetworkUpdates, OfflineCalls;
        public bool ColliderEnabled = true;
        public bool MetabolismPaused;
        public void SendNetworkUpdate() => NetworkUpdates++;
        public void EnablePlayerCollider() => ColliderEnabled = !isInvisible && !limitNetworking;
        public BasePlayer GetHeldEntity() => null;
        public void SetHeld(bool value) {}
        public void PauseFlyHackDetection(float time) {}
        public void DisablePlayerCollider() => ColliderEnabled = false;
        public void OnNetworkSubscribersLeave(object list) {}
        public void OcclusionMakeSubscribersForget() {}
        public void SendVoiceMutedByInvisibility() { if (!IsConnected) OfflineCalls++; }
        public void SendConsoleCommand(string command) { if (!IsConnected) OfflineCalls++; }
    }
    public record Vector3(float x, float y, float z)
    {
        public static readonly Vector3 zero = new(0, 0, 0), one = new(1, 1, 1);
    }
    public class Connection { public ulong userid; public bool active; public bool connected => false; public bool isAuthenticated => false; public object player => null; }
    class Timer { public Action pending; public void Once(float delay, Action action) => pending = action; }
    readonly Timer timer = new();
    static VanishedPlayers _hiddenPlayers;
    const string PermAllow = "vanish.allow", PermVanish = "vanish.permanent", noclip = "noclip";
    const string PermUnlock = "vanish.unlock", PermInvView = "vanish.invviewer";
    readonly object cachedVanishUI = null;
    readonly Configuration config = new();
    static Simulation vanish;
    Simulation() { vanish = this; _hiddenPlayers = new(); }
    object _registeredhooks { get; set; }
    object _EmptyDmgList { get; set; }
    class SavedData
    {
        // check.py runs the simulation inside a temporary directory.
        public string Filename = Path.GetFullPath($"VanishPlayers-{Guid.NewGuid():N}.json");
        public string Json
        {
            get => File.Exists(Filename) ? File.ReadAllText(Filename) : "null";
            set => File.WriteAllText(Filename, value);
        }
        public T ReadObject<T>() => JsonConvert.DeserializeObject<T>(Json);
        public bool FailWrite, InterruptWrite, Interrupted;
        public void WriteObject<T>(T value, bool sync = false, string filename = null)
        {
            if (FailWrite) throw new System.IO.IOException("Test write failed");
            var path = filename ?? Filename;
            if (InterruptWrite)
            {
                File.WriteAllText(path, "[");
                Interrupted = true;
                throw new IOException("Test write interrupted");
            }
            File.WriteAllText(path, JsonConvert.SerializeObject(value));
        }
    }
    readonly SavedData _hiddenOfflineData = new();
    string Saved => _hiddenOfflineData.Json;
    void Puts(string msg) {}
    void LogWarning(string msg) {}
    bool IsInvisible(BasePlayer player) => player._limitedNetworking;
    const int PlayerLayermask = 1;
    bool authorized = true, permanent, unlock, inspect;
    bool HasPerm(string id, string perm) => perm switch
    {
        PermAllow => authorized, PermVanish => permanent, PermUnlock => unlock, PermInvView => inspect, _ => false
    };
    void SubscribeToHooks() {}
    void UnSubscribeFromHooks() {}
    readonly List<(object recipient, string key)> messages = new();
    void Message(object p, string msg, params object[] args) => messages.Add((p, msg));
    void MetabolismPause(BasePlayer p) => p.MetabolismPaused = true;
    void RestartMetabolism(BasePlayer p) => p.MetabolismPaused = false;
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
    public partial class BaseEntity
    {
        public enum Signal { }
        public bool Broadcast;
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void SignalBroadcast(Signal signal, string arg, Connection sourceConnection, string fallbackEffect, float maxDistance) => Broadcast = true;
    }
    class Effect
    {
        public ulong source;
        public bool Sent;
        public static readonly Server server = new();
        public class Server { public int Runs; public void Run(string sound, Vector3 pos) => Runs++; }
    }
    enum EntityNetworkRange { }
    static class EffectNetwork
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Send(Effect effect, EntityNetworkRange networkRange) => effect.Sent = true;
    }
    static class CuiHelper { public static void AddUi(BasePlayer p, object ui) {} public static void DestroyUi(BasePlayer p, string name) {} }
    static class TerrainMeta { public static class HeightMap { public static float GetHeight(Vector3 p) => 0; } }
}
