using UnityEditor;
using UnityEngine;

namespace DigiPhant.Editor
{
    internal static class DigiPhantNavigationDebug
    {
        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
        private static void Draw(DigiPhantLocomotion locomotion, GizmoType gizmoType)
        {
            if (!SceneView.currentDrawingSceneView || !locomotion.showNavigationDebug || !locomotion.travelRoot) return;

            using (new Handles.DrawingScope(Color.yellow))
            {
                if (locomotion.stageRadius > 0)
                    Handles.DrawWireDisc(locomotion.TravelOrigin, Vector3.up, locomotion.stageRadius);
                if (!string.IsNullOrEmpty(locomotion.MovementBlockReason))
                    Handles.Label(locomotion.travelRoot.position + Vector3.up * 4, locomotion.MovementBlockReason);
            }

            var body = locomotion.elephantAnimator
                ? locomotion.elephantAnimator.GetComponent<CharacterController>() : null;
            if (body && body.enabled)
            {
                using (new Handles.DrawingScope(Color.cyan, body.transform.localToWorldMatrix))
                {
                    Vector3 groundCenter = body.center;
                    groundCenter.y = 0;
                    Handles.DrawWireDisc(groundCenter, Vector3.up, body.radius);
                }
            }

            foreach (var root in locomotion.gameObject.scene.GetRootGameObjects())
            foreach (var collider in root.GetComponentsInChildren<Collider>())
            {
                if (collider == body || !collider.enabled || collider.isTrigger) continue;
                using (new Handles.DrawingScope(new Color(1f, .5f, .15f)))
                    Handles.DrawWireCube(collider.bounds.center, collider.bounds.size);
            }
        }
    }
}
