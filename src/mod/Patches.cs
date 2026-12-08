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

    /// <summary>
    /// Server side: a host placement of the light switch saves its home spot; a non-host move goes
    /// through, then the host moves it back.
    /// </summary>
    [HarmonyPatch(typeof(ShipBuildModeManager), nameof(ShipBuildModeManager.PlaceShipObjectServerRpc))]
    internal static class PlaceObjectServerRpcPatch
    {
        private static void Prefix(NetworkObjectReference objectRef, Vector3 newPosition, Vector3 newRotation, out bool __state)
        {
            __state = false;
            try
            {
                // The host's own placement (build mode, or our revert): that's the new home spot.
                if (HostOnly.IsServer && !HostOnly.RemoteNonHostRpc)
                {
                    if (HostOnly.IsLightSwitch(HostOnly.GetPlaceable(objectRef)))
                        Revert.HostPlaced(newPosition, newRotation);
                    return;
                }

                PlaceableShipObject obj = NonHostSwitch(objectRef, "move");
                if (obj == null) return;
                Revert.BeforeNonHostChange(obj);
                __state = true;
            }
            catch (Exception e) { Mod.Log.LogError($"PlaceObjectServerRpcPatch: {e}"); }
        }

        private static void Postfix(Vector3 newPosition, Vector3 newRotation, bool __state)
        {
            if (__state) Revert.NonHostMoved(newPosition, newRotation);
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
        private static void Prefix(NetworkObjectReference objectRef, out bool __state)
        {
            __state = false;
            try
            {
                PlaceableShipObject obj = PlaceObjectServerRpcPatch.NonHostSwitch(objectRef, "store");
                if (obj == null) return;
                Revert.BeforeNonHostChange(obj);
                __state = true;
            }
            catch (Exception e) { Mod.Log.LogError($"StoreObjectServerRpcPatch: {e}"); }
        }

        private static void Postfix(bool __state)
        {
            if (__state) Revert.NonHostStored();
        }
    }
}
