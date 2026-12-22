using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace ERResponder.Comfort
{
    /// <summary>
    /// Makes a room's whole floor a teleport target. The rooms were built with narrow teleport strips, so aiming a
    /// little beside one did nothing. Here any point on the floor works: when there is no room to stand exactly
    /// there (too close to a wall, bed or trolley) the user lands on the nearest free spot instead.
    /// Put on the "Floor" next to every "TeleportArea" at start-up, so the room scenes stay as their owners built them.
    /// </summary>
    [AddComponentMenu("ER Responder/Whole Floor Teleport")]
    public class WholeFloorTeleport : TeleportationArea
    {
        const float k_SnapDistance = 0.9f;

        /// <summary>Replaces the teleport strips of every loaded room. Safe to call again.</summary>
        public static void ReplaceStrips()
        {
            foreach (var strip in FindObjectsByType<TeleportationArea>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (strip is WholeFloorTeleport || strip.transform.parent == null) continue;
                var floor = strip.transform.parent.Find("Floor");
                if (floor == null || floor.GetComponent<Collider>() == null || floor.GetComponent<WholeFloorTeleport>() != null) continue;
                var area = floor.gameObject.AddComponent<WholeFloorTeleport>();
                area.interactionLayers = strip.interactionLayers;
                area.teleportTrigger = strip.teleportTrigger;
                area.matchOrientation = strip.matchOrientation;
                if (strip.teleportationProvider != null) area.teleportationProvider = strip.teleportationProvider;
                strip.gameObject.SetActive(false);
            }
        }

        protected override bool GenerateTeleportRequest(IXRInteractor interactor, RaycastHit raycastHit, ref TeleportRequest teleportRequest)
        {
            if (!base.GenerateTeleportRequest(interactor, raycastHit, ref teleportRequest)) return false;
            var origin = FindAnyObjectByType<XROrigin>();
            Vector3 wanted = teleportRequest.destinationPosition;
            wanted.y = 0f;
            if (!StandingSpace.TryFindNearest(wanted, origin != null ? origin.transform : null, k_SnapDistance, out var free))
            {
                StepHud.Toast("There is no room to stand there. Aim at a free part of the floor.", 3f);
                return false;
            }
            teleportRequest.destinationPosition = free;
            return true;
        }
    }
}
