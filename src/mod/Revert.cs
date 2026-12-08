using System;
using System.Collections;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace LockLight
{
    /// <summary>
    /// Host-side undo. Non-host moves/stores of the light switch are allowed to go through normally (so every client
    /// stays in sync with the server), then the host puts the switch back and syncs that to everyone.
    /// </summary>
    internal static class Revert
    {
        private const float Delay = 0.25f;       // let the non-host change finish applying everywhere first
        private const float StoreDelay = 1.0f;   // time for a stored switch to come back out of storage
        private const int MaxPasses = 4;

        // Switch placement, relative to the ship (elevator) so it holds while the ship moves.
        private static bool movePending;
        private static Vector3 wantLocalPos;
        private static Quaternion wantLocalRot;

        internal static void SnapshotSwitch(PlaceableShipObject obj)
        {
            if (movePending || obj == null) return;
            Transform elev = StartOfRound.Instance.elevatorTransform;
            Transform t = obj.parentObject.transform;
            wantLocalPos = elev.InverseTransformPoint(t.position);
            wantLocalRot = Quaternion.Inverse(elev.rotation) * t.rotation;
            movePending = true;
        }

        /// <param name="guessPos">The placement the non-host sent (a good starting point).</param>
        internal static void ScheduleMove(Vector3 guessPos, Vector3 guessRot) =>
            Run(MoveRoutine(guessPos, guessRot, Delay));

        internal static void ScheduleUnstore(int unlockableID) =>
            Run(UnstoreRoutine(unlockableID));

        private static IEnumerator UnstoreRoutine(int unlockableID)
        {
            yield return new WaitForSeconds(Delay);
            bool ok = false;
            try
            {
                StartOfRound.Instance.ReturnUnlockableFromStorageServerRpc(unlockableID);
                Mod.Log.LogInfo("Returned light switch from storage");
                ok = true;
            }
            catch (Exception e) { Mod.Log.LogError($"Unstore revert: {e}"); movePending = false; }
            if (!ok) yield break;

            // No placement args for a respawned object: start from where it should be.
            Transform elev = StartOfRound.Instance.elevatorTransform;
            Vector3 pos = elev.TransformPoint(wantLocalPos);
            Vector3 rot = (elev.rotation * wantLocalRot).eulerAngles;
            yield return MoveRoutine(pos, rot, StoreDelay);
        }

        /// <summary>
        /// Places the switch back where it was. PlaceShipObject's argument -> final transform mapping isn't
        /// public, so it places, measures, corrects and repeats; then sends the final placement to all clients.
        /// </summary>
        private static IEnumerator MoveRoutine(Vector3 argPos, Vector3 argRot, float delay)
        {
            yield return new WaitForSeconds(delay);

            PlaceableShipObject obj = FindSwitch();
            ShipBuildModeManager mgr = ShipBuildModeManager.Instance;
            if (obj == null || mgr == null || !HostOnly.IsServer)
            {
                Mod.Log.LogWarning("Light switch revert skipped: switch or build manager not found");
                movePending = false;
                yield break;
            }

            Transform elev = StartOfRound.Instance.elevatorTransform;
            float posErr = 0f, rotErr = 0f;
            for (int pass = 0; pass < MaxPasses; pass++)
            {
                Vector3 wantPos = elev.TransformPoint(wantLocalPos);
                Quaternion wantRot = elev.rotation * wantLocalRot;
                Transform t = obj.parentObject.transform;

                posErr = Vector3.Distance(t.position, wantPos);
                rotErr = Quaternion.Angle(t.rotation, wantRot);
                if (posErr < 0.01f && rotErr < 0.5f) break;

                // Correct the arguments by the remaining error (placement is a shift plus a fixed offset).
                argPos += wantPos - t.position;
                argRot = (wantRot * Quaternion.Inverse(t.rotation) * Quaternion.Euler(argRot)).eulerAngles;

                bool placed = false;
                try { mgr.PlaceShipObject(argPos, argRot, obj, false); placed = true; }
                catch (Exception e) { Mod.Log.LogError($"Switch revert PlaceShipObject: {e}"); }
                if (!placed) break;
                yield return null; // AutoParentToShip applies the new offset in LateUpdate
                yield return null;
            }

            try
            {
                NetworkObject netObj = obj.parentObject.GetComponent<NetworkObject>();
                if (netObj == null) netObj = obj.GetComponentInParent<NetworkObject>();
                int hostIndex = (int)GameNetworkManager.Instance.localPlayerController.playerClientId;
                mgr.PlaceShipObjectClientRpc(argPos, argRot, netObj, hostIndex);
                if (posErr < 0.01f && rotErr < 0.5f)
                    Mod.Log.LogInfo("Reverted light switch position");
                else
                    Mod.Log.LogWarning($"Light switch revert is off by {posErr:0.00} m / {rotErr:0.0} deg");
            }
            catch (Exception e) { Mod.Log.LogError($"Switch revert sync: {e}"); }
            finally { movePending = false; }
        }

        private static PlaceableShipObject FindSwitch() =>
            UnityEngine.Object.FindObjectsOfType<PlaceableShipObject>().FirstOrDefault(HostOnly.IsLightSwitch);

        private static void Run(IEnumerator routine)
        {
            if (StartOfRound.Instance != null) StartOfRound.Instance.StartCoroutine(routine);
        }
    }
}
