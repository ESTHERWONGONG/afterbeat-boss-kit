using System.Collections.Generic;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class RearFollowCameraRig
    {
        int routeRequestedMode, routeAppliedMode;
        Vector3 routePlayer, routeFromPosition, routeFilteredPosition, routeLastPosition;
        Quaternion routeFromRotation, routeLastRotation;
        float routeYaw = 90, routePitch = 25, routeTransitionAge, routeFromFov, routeLastFov, routeEstablishProgress;
        bool routeHadPose, routeExiting;
        readonly List<Renderer> routeHiddenRenderers = new List<Renderer>();
        readonly List<bool> routePriorHidden = new List<bool>();
        public int RoutePresentationMode => routeRequestedMode;
        public bool RouteSubjectHidden => routeHiddenRenderers.Count != 0;

        public void SetRoutePresentation(int mode, Vector3 player, float yaw, float pitch, float establishProgress = 0)
        { routeRequestedMode = mode; routePlayer = player; routeYaw = yaw; routePitch = Mathf.Clamp(pitch, 10, 30); routeEstablishProgress = Mathf.Clamp01(establishProgress); }

        public void ResetRoutePresentation()
        {
            RestoreRouteSubject(); routeRequestedMode = routeAppliedMode = 0;
            routeHadPose = routeExiting = false; routeTransitionAge = 0;
        }

        public void SnapRoutePresentation()
        {
            if (OutputCamera == null || routeRequestedMode == 0) return;
            var p = OutputCamera.transform.position; var q = OutputCamera.transform.rotation;
            ApplyRoutePresentation(ref p, ref q, 0, true);
            // A checkpoint snap is complete, not the first frame of another entrance blend.
            routeTransitionAge = 1f;
            routeFromPosition = routeFilteredPosition = p; routeFromRotation = q;
            routeFromFov = OutputCamera.fieldOfView;
            OutputCamera.transform.SetPositionAndRotation(p, q);
        }

        void ApplyRoutePresentation(ref Vector3 position, ref Quaternion rotation, float delta, bool snap)
        {
            int mode = scriptedCameraPriority ? 0 : routeRequestedMode;
            // Tutorial, boss reveal and death are authored later in the camera stack.
            if (scriptedCameraPriority) { ResetRoutePresentation(); return; }
            if (mode != routeAppliedMode)
            {
                routeFromPosition = routeHadPose ? routeLastPosition : OutputCamera.transform.position;
                routeFromRotation = routeHadPose ? routeLastRotation : OutputCamera.transform.rotation;
                routeFromFov = routeHadPose ? routeLastFov : OutputCamera.fieldOfView;
                routeTransitionAge = 0; routeAppliedMode = mode;
                routeExiting = mode == 0 && routeHadPose;
                routeFilteredPosition = routeFromPosition;
            }
            if (mode == 0 && !routeExiting) { RestoreRouteSubject(); return; }
            routeTransitionAge += Mathf.Max(0, delta);
            float duration = mode == 2 ? .85f : .45f;
            float blend = snap ? 1 : Mathf.SmoothStep(0, 1, routeTransitionAge / duration);
            Vector3 desired = position; Quaternion desiredRotation = rotation; float fov = fieldOfView;
            if (mode == 1)
            {
                float pan=Mathf.SmoothStep(0,1,routeEstablishProgress);
                desired=Vector3.Lerp(new Vector3(2.8f,3.5f,50.0f),new Vector3(3.1f,3.0f,48.6f),pan);
                // Establish the far landing, rather than framing the unreached centre rest slab.
                var landing=ClockyardBeatStairRoute.ArenaEntry+Vector3.up*.65f;
                desiredRotation=Quaternion.LookRotation(landing-desired,Vector3.up);
                fov=66;
            }
            else if (mode == 2)
            {
                // Same configured rear distance/FOV as normal play, with a modest .35m elevation.
                // Ground anchoring deliberately excludes animated head motion and the jump arc.
                Vector3 forward=Quaternion.Euler(0,routeYaw,0)*Vector3.forward;
                float normalPitch=Mathf.Atan2(height-lookHeight,Mathf.Max(.1f,distance+lookAhead));
                float pivotHeight=height-distance*Mathf.Tan(normalPitch);
                float raisedHeight=pivotHeight+distance*Mathf.Tan(routePitch*Mathf.Deg2Rad)+.35f;
                Vector3 anchor=new Vector3(routePlayer.x,ClockyardBeatStairRoute.CameraFloor(routePlayer),routePlayer.z);
                desired=anchor-forward*distance+Vector3.up*raisedHeight;
                Vector3 origin=anchor+Vector3.up*Mathf.Max(.8f,lookHeight),arm=desired-origin;
                float allowed=FindAllowedDistance(origin,arm.normalized,arm.magnitude,collisionRadius);
                desired=origin+arm.normalized*allowed;
                desiredRotation=Quaternion.LookRotation(anchor+forward*lookAhead+Vector3.up*lookHeight-desired,Vector3.up);
                fov=fieldOfView;
            }
            else if (mode == 3)
            {
                float ground = FreeRhythmCombatController.DescendingCameraFloor(routePlayer.x);
                Vector3 anchor = new Vector3(routePlayer.x, ground, routePlayer.z);
                desired = anchor + new Vector3(-3.25f, 2.5f, 0);
                // An elevated collision origin stays above the rising treads behind the player.
                Vector3 origin = anchor + Vector3.up * 1.4f, arm = desired - origin;
                float allowed = FindAllowedDistance(origin, arm.normalized, arm.magnitude, collisionRadius);
                desired = origin + arm.normalized * allowed;
                desiredRotation = Quaternion.Euler(22, 90, 0); fov = 64;
            }
            if (mode == 2 || mode == 3)
            {
                if (snap || routeTransitionAge <= delta) routeFilteredPosition = desired;
                else routeFilteredPosition = Vector3.Lerp(routeFilteredPosition, desired, 1 - Mathf.Exp(-Mathf.Max(0, delta) / .065f));
                desired = routeFilteredPosition;
            }
            position = Vector3.Lerp(routeFromPosition, desired, blend);
            rotation = Quaternion.Slerp(routeFromRotation, desiredRotation, blend);
            OutputCamera.fieldOfView = Mathf.Lerp(routeFromFov, fov, blend);
            // E is an elevated rear shot now: keep the real character visible throughout.
            RestoreRouteSubject();
            CurrentDistance = Vector3.ProjectOnPlane(position - routePlayer, Vector3.up).magnitude;
            routeLastPosition = position; routeLastRotation = rotation; routeLastFov = OutputCamera.fieldOfView;
            routeHadPose = mode != 0 || blend < 1;
            if (mode == 0 && blend >= 1) routeExiting = false;
        }

        void HideRouteSubject()
        {
            if (routeHiddenRenderers.Count != 0 || ignoredRoot == null) return;
            foreach (var renderer in ignoredRoot.GetComponentsInChildren<Renderer>(true))
            {
                routeHiddenRenderers.Add(renderer); routePriorHidden.Add(renderer.forceRenderingOff);
                renderer.forceRenderingOff = true;
            }
        }
        void RestoreRouteSubject()
        {
            for (int i = 0; i < routeHiddenRenderers.Count; i++)
                if (routeHiddenRenderers[i] != null) routeHiddenRenderers[i].forceRenderingOff = routePriorHidden[i];
            routeHiddenRenderers.Clear(); routePriorHidden.Clear();
        }
        void OnDisable() { RestoreRouteSubject(); }
    }
}
