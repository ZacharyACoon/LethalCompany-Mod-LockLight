using System;
using Unity.Netcode;

namespace LockLight
{
    /// <summary>Who-is-the-host checks and light switch lookup used by the patches.</summary>
    internal static class HostOnly
    {
        /// <summary>Sender of the RPC the server is running right now (set by RpcSenderPatch).</summary>
        internal static ulong? CurrentRpcSender;

        internal static bool IsServer =>
            NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        /// <summary>True when the server is running an RPC sent by someone other than the host.</summary>
        internal static bool RemoteNonHostRpc =>
            IsServer && CurrentRpcSender.HasValue && CurrentRpcSender.Value != NetworkManager.ServerClientId;

        internal static bool IsLightSwitch(PlaceableShipObject obj)
        {
            if (obj == null || StartOfRound.Instance == null) return false;
            var list = StartOfRound.Instance.unlockablesList?.unlockables;
            if (list == null || obj.unlockableID < 0 || obj.unlockableID >= list.Count) return false;
            return string.Equals(list[obj.unlockableID].unlockableName?.Trim(),
                Mod.SwitchUnlockableName, StringComparison.OrdinalIgnoreCase);
        }

        internal static PlaceableShipObject GetPlaceable(NetworkObjectReference objectRef)
        {
            if (!objectRef.TryGet(out NetworkObject netObj) || netObj == null) return null;
            return netObj.GetComponentInChildren<PlaceableShipObject>();
        }

        internal static void Tip(string body)
        {
            if (HUDManager.Instance != null)
                HUDManager.Instance.DisplayTip("Light switch locked", body, false, false, "LC_Tip1");
        }
    }
}
