using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Fonda
{
    /// <summary>Marks a grabbable object as an ingredient and links it to its data.</summary>
    public class Ingredient : MonoBehaviour
    {
        [SerializeField] IngredientData data;
        [Tooltip("An ingredient that hits a customer at least this fast (m/s) was thrown at it.")]
        [SerializeField, Min(0f)] float throwSpeed = 1.5f;

        XRGrabInteractable grab;

        public IngredientData Data => data;

        /// <summary>True while a hand or a tray slot holds the ingredient.</summary>
        public bool IsHeld
        {
            get
            {
                if (grab == null) grab = GetComponent<XRGrabInteractable>();
                return grab != null && grab.isSelected;
            }
        }

        /// <summary>
        /// Thrown at a customer: it reacts by its type (see <see cref="Customer.ReceiveFood"/>). The ingredient is not
        /// used up; it bounces off and the dispenser keeps making more. One only set down, or still in hand, does not count.
        /// </summary>
        void OnCollisionEnter(Collision collision)
        {
            if (IsHeld || collision.relativeVelocity.magnitude < throwSpeed) return;
            var customer = collision.collider.GetComponentInParent<Customer>();
            if (customer != null) customer.ReceiveFood();
        }

        /// <summary>How much this ingredient adds to the height of a dish when it lies flat on the pile.</summary>
        public float Thickness
        {
            get
            {
                var box = GetComponent<BoxCollider>();
                if (box != null) return box.size.y * transform.lossyScale.y;
                var meshFilter = GetComponent<MeshFilter>();
                if (meshFilter != null && meshFilter.sharedMesh != null)
                    return meshFilter.sharedMesh.bounds.size.y * transform.lossyScale.y;
                return 0f;
            }
        }
    }
}
