using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Fonda
{
    /// <summary>
    /// A bottle of sauce (GDD "Salsas"): grab it and press the trigger (the interactable's <c>activated</c> event) and a
    /// jet leaves the tip with a "splurt" and leaves a stain where it lands. It is used however the player likes: on the
    /// dish, the bar or a customer. A customer hit reacts by its type (see <see cref="Customer.ReceiveSauce"/>). The
    /// sauce is not an ingredient: the tray never takes it. The bottle never runs out and, if it falls or is left
    /// somewhere else, it goes back to its place by itself.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class SauceBottle : MonoBehaviour
    {
        [Tooltip("The tip of the bottle: the jet leaves it along its up axis.")]
        [SerializeField] Transform nozzle;
        [SerializeField] Material stainMaterial;
        [Tooltip("Material of the jet that shows for a moment.")]
        [SerializeField] Material jetMaterial;
        [SerializeField] AudioSource audioSource;
        [Tooltip("Speed of the jet out of the tip; it drops a little with distance.")]
        [SerializeField, Min(1f)] float jetSpeed = 8f;
        [Tooltip("Width of a stain.")]
        [SerializeField, Min(0.01f)] float stainSize = 0.07f;
        [Tooltip("Minimum seconds between two squirts.")]
        [SerializeField, Min(0f)] float cooldown = 0.35f;
        [SerializeField, Min(0.05f)] float jetSeconds = 0.25f;
        [Tooltip("Seconds left away from its place before the bottle goes back to it.")]
        [SerializeField, Min(0f)] float returnDelay = 2.5f;
        [Tooltip("Below this height the bottle fell off the bar and goes back at once.")]
        [SerializeField] float fallHeight = -0.5f;

        /// <summary>Stains left in the room; the oldest disappear past this number.</summary>
        public const int MaxStains = 60;
        const float PathStep = 0.03f;
        const int PathSteps = 20;
        const float StainLift = 0.003f;

        static readonly Queue<Transform> stains = new Queue<Transform>();
        static readonly RaycastHit[] hits = new RaycastHit[16];
        static AudioClip splurt;

        /// <summary>A squirt landed: where, and which customer it hit (null when it hit something else or nothing).</summary>
        public event Action<SauceBottle, Vector3, Customer> Squirted;

        XRGrabInteractable grab;
        Rigidbody body;
        LineRenderer jet;
        Coroutine jetRoutine;
        Vector3 homePosition;
        Quaternion homeRotation;
        float awayTime;
        float lastSquirt = -100f;

        public Transform Nozzle => nozzle != null ? nozzle : transform;
        public Vector3 HomePosition => homePosition;

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            body = GetComponent<Rigidbody>();
        }

        void Start()
        {
            homePosition = transform.position;
            homeRotation = transform.rotation;
        }

        void OnEnable()
        {
            if (grab == null) grab = GetComponent<XRGrabInteractable>();
            grab.activated.AddListener(OnActivated);
        }

        void OnDisable()
        {
            if (grab != null) grab.activated.RemoveListener(OnActivated);
        }

        void OnActivated(ActivateEventArgs _) => Squirt();

        void Update()
        {
            if (grab != null && grab.isSelected) { awayTime = 0f; return; }
            if (transform.position.y < fallHeight) { ReturnHome(); return; }
            bool away = (transform.position - homePosition).sqrMagnitude > 0.05f * 0.05f ||
                        Vector3.Angle(transform.up, homeRotation * Vector3.up) > 25f;
            awayTime = away ? awayTime + Time.deltaTime : 0f;
            if (awayTime >= returnDelay) ReturnHome();
        }

        /// <summary>Puts the bottle back upright in its place.</summary>
        public void ReturnHome()
        {
            awayTime = 0f;
            if (body != null && !body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            transform.SetPositionAndRotation(homePosition, homeRotation);
            if (body != null) body.position = homePosition;
        }

        /// <summary>Fires the jet. False while the bottle is still recovering from the last squirt.</summary>
        [ContextMenu("Squirt")] // so it can be tried from the Inspector in Play mode, without a headset
        public bool Squirt()
        {
            if (Time.time - lastSquirt < cooldown) return false;
            lastSquirt = Time.time;

            var path = new List<Vector3>(PathSteps + 1);
            bool landed = Trace(path, out var hit);
            ShowJet(path);
            Play();

            Customer customer = null;
            Debug.Log("[SauceBottle] " + name + " lanza un chorro" + (landed ? " y cae sobre " + hit.collider.name : " que no alcanza nada"));
            if (landed)
            {
                customer = hit.collider.GetComponentInParent<Customer>();
                LeaveStain(hit);
                customer?.ReceiveSauce();
            }
            Squirted?.Invoke(this, landed ? hit.point : path[path.Count - 1], customer);
            return true;
        }

        /// <summary>Follows the jet from the tip, a bit lowered by gravity, until it lands on something solid.</summary>
        bool Trace(List<Vector3> path, out RaycastHit result)
        {
            var tip = Nozzle;
            var position = tip.position;
            var velocity = tip.up * jetSpeed;
            path.Add(position);
            for (int i = 0; i < PathSteps; i++)
            {
                var next = position + velocity * PathStep + 0.5f * PathStep * PathStep * Physics.gravity;
                var segment = next - position;
                if (Nearest(position, segment, out result))
                {
                    path.Add(result.point);
                    return true;
                }
                velocity += Physics.gravity * PathStep;
                position = next;
                path.Add(position);
            }
            result = default;
            return false;
        }

        /// <summary>The nearest solid thing along the segment that is not this bottle (triggers are ignored).</summary>
        bool Nearest(Vector3 from, Vector3 segment, out RaycastHit best)
        {
            best = default;
            float length = segment.magnitude;
            if (length < 1e-6f) return false;
            int count = Physics.RaycastNonAlloc(from, segment / length, hits, length, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].collider.transform.IsChildOf(transform)) continue;
                if (hits[i].distance >= nearest) continue;
                nearest = hits[i].distance;
                best = hits[i];
                found = true;
            }
            return found;
        }

        void LeaveStain(RaycastHit hit)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Sauce Stain";
            DestroyImmediate(go.GetComponent<Collider>()); // a stain is only seen
            go.AddComponent<SauceStain>();
            if (stainMaterial != null) go.GetComponent<Renderer>().sharedMaterial = stainMaterial;
            var tr = go.transform;
            // A quad is seen from its back (-z): its +z goes into the surface.
            tr.SetPositionAndRotation(hit.point + hit.normal * StainLift,
                Quaternion.LookRotation(-hit.normal) * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f)));
            float size = stainSize * UnityEngine.Random.Range(0.8f, 1.3f);
            tr.localScale = new Vector3(size, size, 1f);
            // Things that move (customers, ingredients, coins) carry their stains.
            if (hit.collider.attachedRigidbody != null || hit.collider.GetComponentInParent<Customer>() != null)
                tr.SetParent(hit.collider.transform, true);

            stains.Enqueue(tr);
            while (stains.Count > MaxStains)
            {
                var oldest = stains.Dequeue();
                if (oldest != null) Destroy(oldest.gameObject);
            }
        }

        void ShowJet(List<Vector3> path)
        {
            if (jet == null)
            {
                var go = new GameObject("Jet");
                go.transform.SetParent(transform, false);
                jet = go.AddComponent<LineRenderer>();
                jet.useWorldSpace = true;
                jet.widthMultiplier = 0.012f;
                jet.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                jet.receiveShadows = false;
                if (jetMaterial != null) jet.sharedMaterial = jetMaterial;
            }
            jet.positionCount = path.Count;
            jet.SetPositions(path.ToArray());
            jet.enabled = true;
            if (jetRoutine != null) StopCoroutine(jetRoutine);
            jetRoutine = StartCoroutine(HideJetLater());
        }

        IEnumerator HideJetLater()
        {
            yield return new WaitForSeconds(jetSeconds);
            if (jet != null) jet.enabled = false;
            jetRoutine = null;
        }

        void Play()
        {
            if (audioSource == null) return;
            audioSource.pitch = UnityEngine.Random.Range(0.9f, 1.15f);
            audioSource.PlayOneShot(Splurt(), 0.8f);
        }

        /// <summary>A short wet squirt made in code (a falling pitch, noise and a sputter), so no audio file is needed.</summary>
        static AudioClip Splurt()
        {
            if (splurt != null) return splurt;
            const int rate = 22050;
            int samples = (int)(rate * 0.28f);
            var data = new float[samples];
            var noise = new System.Random(7);
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                float envelope = Mathf.Exp(-t * 9f) * Mathf.Min(1f, t / 0.01f);
                float frequency = 300f - 520f * t;
                phase += 2f * Mathf.PI * Mathf.Max(60f, frequency) / rate;
                float sputter = 0.55f + 0.45f * Mathf.Sin(t * 2f * Mathf.PI * 38f);
                float grain = (float)(noise.NextDouble() * 2.0 - 1.0);
                data[i] = (0.55f * Mathf.Sin(phase) + 0.45f * grain) * envelope * sputter;
            }
            splurt = AudioClip.Create("Splurt", samples, 1, rate, false);
            splurt.SetData(data, 0);
            return splurt;
        }
    }
}
