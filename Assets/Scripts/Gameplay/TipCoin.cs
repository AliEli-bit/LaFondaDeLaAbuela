using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Fonda
{
    /// <summary>A grabbable coin left by a customer (S3). It only counts once it is released inside the tip jar.</summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class TipCoin : MonoBehaviour
    {
        [SerializeField] int value = 1;
        [Tooltip("A coin that hits a customer at least this fast (m/s) was thrown at it.")]
        [SerializeField, Min(0f)] float throwSpeed = 1.5f;

        XRGrabInteractable grab;

        public int Value => value;
        public bool Banked { get; private set; }

        /// <summary>True while a hand holds the coin.</summary>
        public bool IsHeld
        {
            get
            {
                if (grab == null) grab = GetComponent<XRGrabInteractable>();
                return grab != null && grab.isSelected;
            }
        }

        /// <summary>
        /// Thrown at a customer: it reacts, and the coin is lost. Throwing a tip gives nothing in return, so it stays a
        /// gesture. A coin only set down, carried in hand or already counted does not count as thrown.
        /// </summary>
        void OnCollisionEnter(Collision collision)
        {
            if (Banked || IsHeld || collision.relativeVelocity.magnitude < throwSpeed) return;
            var customer = collision.collider.GetComponentInParent<Customer>();
            if (customer == null) return;
            customer.ReceiveCoin();
            Destroy(gameObject);
        }

        /// <summary>Marks the coin as counted; returns false if it was already counted.</summary>
        public bool MarkBanked()
        {
            if (Banked) return false;
            Banked = true;
            return true;
        }
    }
}
