using System;
using System.Collections;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace LockLight
{
    /// <summary>
    /// Host-side undo. Non-host moves/stores of the light switch go through normally (so every client
    /// stays in sync), then the host puts the switch back at its home spot with a normal placement.
    /// Only one revert runs at a time: moves or stores that arrive while one is pending are folded into it.
    /// </summary>
    internal static class Revert
    {
        private const float Delay = 0.25f;      // wait before moving the switch back
        private const float UnstoreTimeout = 3f;

        // Home spot as placement arguments, saved whenever the host places the switch.
        private static bool hasHomeArgs;
        private static Vector3 homeArgPos, homeArgRot;

        // Fallback before the host has ever placed it: where the switch was before the first non-host
        // move, relative to the ship (elevator) so it holds while the ship moves.
        private static bool hasHomeTransform;
        private static Vector3 homeLocalPos;
        private static Quaternion homeLocalRot;

        // Most recent non-host placement (arguments -> where the switch is now). Used with the fallback.
        private static bool hasLastPair;
        private static Vector3 lastArgPos, lastArgRot;

        private static bool running;

        // ---------- called from the patches ----------

        /// <summary>The host placed the switch in build mode: that's the new home.</summary>
        internal static void HostPlaced(Vector3 argPos, Vector3 argRot)
        {
            hasHomeArgs = true;
            homeArgPos = argPos;
            homeArgRot = argRot;
            hasHomeTransform = false;
        }

        /// <summary>Before a non-host move/store is applied.</summary>
        internal static void BeforeNonHostChange(PlaceableShipObject obj)
        {
            if (hasHomeArgs || hasHomeTransform || obj == null) return;
            Transform elev = StartOfRound.Instance.elevatorTransform;
            Transform t = obj.parentObject.transform;
            homeLocalPos = elev.InverseTransformPoint(t.position);
            homeLocalRot = Quaternion.Inverse(elev.rotation) * t.rotation;
            hasHomeTransform = true;
        }

        internal static void NonHostMoved(Vector3 argPos, Vector3 argRot)
        {
            hasLastPair = true;
            lastArgPos = argPos;
            lastArgRot = argRot;
            Start();
        }

        internal static void NonHostStored()
        {
            hasLastPair = false; // a stored/returned switch no longer matches any placement
            Start();
        }

        // ---------- the revert ----------

        private static void Start()
        {
            if (running || StartOfRound.Instance == null) return;
            running = true;
            StartOfRound.Instance.StartCoroutine(Routine());
        }

        private static IEnumerator Routine()
        {
            try
            {
                // Let the non-host change apply, then wait before moving it back.
                yield return new WaitForSeconds(Delay);

                // Stored: take it back out first, and wait for it to reappear.
                if (IsStored())
                {
                    StartOfRound.Instance.ReturnUnlockableFromStorageServerRpc(SwitchId());
                    float until = Time.time + UnstoreTimeout;
                    while ((IsStored() || FindSwitch() == null) && Time.time < until) yield return null;
                    yield return null;
                    yield return null;
                    hasLastPair = false;
                    Mod.Log.LogInfo("Returned light switch from storage");
                }

                PlaceableShipObject obj = FindSwitch();
                ShipBuildModeManager mgr = ShipBuildModeManager.Instance;
                if (obj == null || mgr == null || !HostOnly.IsServer)
                {
                    Mod.Log.LogWarning("Light switch revert skipped: switch or build manager not found");
                    yield break;
                }

                if (!hasHomeArgs)
                {
                    if (!hasHomeTransform)
                    {
                        Mod.Log.LogWarning("Light switch revert skipped: no home spot known");
                        yield break;
                    }
                    if (!hasLastPair)
                    {
                        // No known placement to work from: one silent, host-only test placement.
                        Transform e0 = StartOfRound.Instance.elevatorTransform;
                        lastArgPos = e0.TransformPoint(homeLocalPos);
                        lastArgRot = (e0.rotation * homeLocalRot).eulerAngles;
                        mgr.PlaceShipObject(lastArgPos, lastArgRot, obj, false);
                        hasLastPair = true;
                        yield return null;
                        yield return null;
                    }

                    // lastArg -> current transform; shift the arguments by the remaining error.
                    Transform elev = StartOfRound.Instance.elevatorTransform;
                    Transform t = obj.parentObject.transform;
                    Vector3 wantPos = elev.TransformPoint(homeLocalPos);
                    Quaternion wantRot = elev.rotation * homeLocalRot;
                    HostPlaced(lastArgPos + (wantPos - t.position),
                        (wantRot * Quaternion.Inverse(t.rotation) * Quaternion.Euler(lastArgRot)).eulerAngles);
                }

                // Same as the host placing it in build mode: local placement with sound, plus the
                // placement RPC as the host player, which the game relays to every client.
                NetworkObject netObj = obj.parentObject.GetComponent<NetworkObject>();
                if (netObj == null) netObj = obj.GetComponentInParent<NetworkObject>();
                int hostIndex = (int)GameNetworkManager.Instance.localPlayerController.playerClientId;
                mgr.PlaceShipObject(homeArgPos, homeArgRot, obj, true);
                mgr.PlaceShipObjectServerRpc(homeArgPos, homeArgRot, netObj, hostIndex);
                Mod.Log.LogInfo("Moved light switch back home");
            }
            finally
            {
                running = false;
            }
        }

        private static PlaceableShipObject FindSwitch() =>
            UnityEngine.Object.FindObjectsOfType<PlaceableShipObject>().FirstOrDefault(HostOnly.IsLightSwitch);

        private static int SwitchId()
        {
            var list = StartOfRound.Instance.unlockablesList.unlockables;
            return list.FindIndex(u => string.Equals(u.unlockableName?.Trim(), Mod.SwitchUnlockableName,
                StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsStored()
        {
            int id = SwitchId();
            return id >= 0 && StartOfRound.Instance.unlockablesList.unlockables[id].inStorage;
        }
    }
}
