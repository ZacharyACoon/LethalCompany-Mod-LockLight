using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace LockLight
{
    /// <summary>
    /// Records who sent each incoming RPC on ShipBuildModeManager, so the ServerRpc
    /// patches below can tell the host from everyone else.
    /// </summary>
    [HarmonyPatch]
    internal static class RpcSenderPatch
    {
        private static IEnumerable<MethodBase> TargetMethods() =>
            AccessTools.GetDeclaredMethods(typeof(ShipBuildModeManager))
                .Where(m => m.IsStatic && m.Name.StartsWith("__rpc_handler_"));

        private static void Prefix(__RpcParams rpcParams) =>
            HostOnly.CurrentRpcSender = rpcParams.Server.Receive.SenderClientId;

        private static void Finalizer() => HostOnly.CurrentRpcSender = null;
    }

    /// <summary>Client side (modded non-host): leave build mode when the light switch is picked up.</summary>
    [HarmonyPatch(typeof(ShipBuildModeManager), nameof(ShipBuildModeManager.EnterBuildMode))]
    internal static class EnterBuildModePatch
    {
        private static void Postfix(ShipBuildModeManager __instance)
        {
            if (HostOnly.IsServer) return;
            if (!__instance.InBuildMode || !HostOnly.IsLightSwitch(__instance.placingObject)) return;
            __instance.CancelBuildMode(true);
            HostOnly.Tip("Only the host can move the light switch.");
        }
    }

    /// <summary>Server side: a non-host move of the light switch goes through, then the host moves it back.</summary>
    [HarmonyPatch(typeof(ShipBuildModeManager), nameof(ShipBuildModeManager.PlaceShipObjectServerRpc))]
    internal static class PlaceObjectServerRpcPatch
    {
        private static void Prefix(NetworkObjectReference objectRef, out bool __state)
        {
            __state = false;
            try
            {
                PlaceableShipObject obj = NonHostSwitch(objectRef, "move");
                if (obj == null) return;
                Revert.SnapshotSwitch(obj);
                __state = true;
            }
            catch (Exception e) { Mod.Log.LogError($"PlaceObjectServerRpcPatch: {e}"); }
        }

        private static void Postfix(Vector3 newPosition, Vector3 newRotation, bool __state)
        {
            if (__state) Revert.ScheduleMove(newPosition, newRotation);
        }

        /// <summary>The light switch, if this RPC is a non-host acting on it; otherwise null.</summary>
        internal static PlaceableShipObject NonHostSwitch(NetworkObjectReference objectRef, string action)
        {
            if (!HostOnly.RemoteNonHostRpc) return null;
            PlaceableShipObject obj = HostOnly.GetPlaceable(objectRef);
            if (!HostOnly.IsLightSwitch(obj)) return null;
            Mod.Log.LogInfo($"Light switch {action} from client {HostOnly.CurrentRpcSender}; reverting");
            return obj;
        }
    }

    /// <summary>Server side: a non-host store of the light switch goes through, then the host takes it back out.</summary>
    [HarmonyPatch(typeof(ShipBuildModeManager), nameof(ShipBuildModeManager.StoreObjectServerRpc))]
    internal static class StoreObjectServerRpcPatch
    {
        private static void Prefix(NetworkObjectReference objectRef, out int __state)
        {
            __state = -1;
            try
            {
                PlaceableShipObject obj = PlaceObjectServerRpcPatch.NonHostSwitch(objectRef, "store");
                if (obj == null) return;
                Revert.SnapshotSwitch(obj);
                __state = obj.unlockableID;
            }
            catch (Exception e) { Mod.Log.LogError($"StoreObjectServerRpcPatch: {e}"); }
        }

        private static void Postfix(int __state)
        {
            if (__state >= 0) Revert.ScheduleUnstore(__state);
        }
    }
}
