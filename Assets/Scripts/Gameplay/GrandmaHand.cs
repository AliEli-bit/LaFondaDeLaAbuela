using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Fonda
{
    /// <summary>
    /// The grandma's hand (S7, GDD §5): the XR Hands model in a flat skin colour, with an apron sleeve and a bracelet,
    /// that follows the controller and closes its fingers with the real grip and trigger (<see cref="HandRule"/>). It
    /// holds what she picks up. Visual only: nothing in the game depends on it.
    /// </summary>
    public class GrandmaHand : MonoBehaviour
    {
        /// <summary>A finger: its joints from the knuckle to the tip, how far each bends at full curl, and the bone axis it bends around.</summary>
        [Serializable]
        public class Finger
        {
            public FingerKind kind;
            public Transform[] joints = Array.Empty<Transform>();
            [Tooltip("Rotation of each joint when the hand is open (set by the scene builder).")]
            public Quaternion[] rest = Array.Empty<Quaternion>();
            [Tooltip("Degrees each joint bends at full curl.")]
            public float[] maxAngles = Array.Empty<float>();
            [Tooltip("Axis, in each joint's own space, it bends around (chosen by the scene builder so the finger closes towards the palm).")]
            public Vector3 axis = Vector3.right;
            [NonSerialized] public float curl;
        }

        [SerializeField] NearFarInteractor interactor;
        [SerializeField] Finger[] fingers = Array.Empty<Finger>();
        [Tooltip("How quickly the hand opens and closes (higher is faster).")]
        [SerializeField, Min(0.1f)] float speed = 14f;

        public float Grip { get; private set; }
        public float Trigger { get; private set; }

        void Update()
        {
            ReadInput();
            Pose(Grip, Trigger, Time.deltaTime);
        }

        void ReadInput()
        {
            float grip = 0f, trigger = 0f;
            bool holding = false;
            if (interactor != null)
            {
                grip = interactor.selectInput.ReadValue();
                trigger = interactor.activateInput.ReadValue();
                holding = interactor.hasSelection;
            }
            Grip = HandRule.GripFor(grip, holding);
            Trigger = trigger;
        }

        /// <summary>Moves every finger towards what the grip and the trigger ask for and bends its joints.</summary>
        public void Pose(float grip, float trigger, float deltaTime)
        {
            foreach (var finger in fingers)
            {
                if (finger == null) continue;
                finger.curl = HandRule.Approach(finger.curl, HandRule.Target(finger.kind, grip, trigger), speed, deltaTime);
                Apply(finger);
            }
        }

        /// <summary>Sets the hand straight to a grip, with no smoothing (used by the previews and the tests).</summary>
        public void SetImmediate(float grip, float trigger)
        {
            Grip = grip;
            Trigger = trigger;
            foreach (var finger in fingers)
            {
                if (finger == null) continue;
                finger.curl = HandRule.Target(finger.kind, grip, trigger);
                Apply(finger);
            }
        }

        /// <summary>Sets every finger to the same curl, 0 (flat open) to 1 (closed), with no smoothing.</summary>
        public void SetAllCurl(float curl)
        {
            foreach (var finger in fingers)
            {
                if (finger == null) continue;
                finger.curl = curl;
                Apply(finger);
            }
        }

        static void Apply(Finger finger)
        {
            for (int i = 0; i < finger.joints.Length; i++)
            {
                var joint = finger.joints[i];
                if (joint == null || i >= finger.rest.Length || i >= finger.maxAngles.Length) continue;
                joint.localRotation = finger.rest[i] * Quaternion.AngleAxis(finger.curl * finger.maxAngles[i], finger.axis);
            }
        }

        public float CurlOf(FingerKind kind)
        {
            foreach (var finger in fingers)
                if (finger != null && finger.kind == kind) return finger.curl;
            return 0f;
        }

        [ContextMenu("Preview: open hand")] void PreviewOpen() => SetAllCurl(0f);
        [ContextMenu("Preview: fist")] void PreviewFist() => SetImmediate(1f, 0f);
        [ContextMenu("Preview: squeezing with the index")] void PreviewTrigger() => SetImmediate(1f, 1f);
        [ContextMenu("Preview: resting")] void PreviewResting() => SetImmediate(0f, 0f);
    }
}
