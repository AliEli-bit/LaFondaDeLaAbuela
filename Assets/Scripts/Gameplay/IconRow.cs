using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Fonda
{
    /// <summary>
    /// A row of small ingredient models, the "drawings" of the order bubble and the recipe notebook. Each icon is the
    /// ingredient's own KayKit model, with the pose and size it has in its prefab, centered and scaled to one icon wide.
    /// The icons are pooled under a parent and reused. With a cross, each icon wears a red × (the ingredient that was not ordered).
    /// </summary>
    public sealed class IconRow
    {
        sealed class Slot
        {
            public Transform Root;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
        }

        readonly Transform parent;
        readonly string slotName;
        readonly bool withCross;
        readonly float tiltDegrees;
        readonly List<Slot> pool = new List<Slot>();

        /// <param name="tiltDegrees">The slices lie flat: they tilt toward the reader so they read from the front.</param>
        public IconRow(Transform parent, string slotName, bool withCross, float tiltDegrees = -60f)
        {
            this.parent = parent;
            this.slotName = slotName;
            this.withCross = withCross;
            this.tiltDegrees = tiltDegrees;
        }

        /// <summary>How many icons are shown now.</summary>
        public int Count { get; private set; }

        public static bool HasModel(IngredientData data) =>
            data != null && data.Prefab != null && data.Prefab.GetComponentInChildren<MeshFilter>(true) != null;

        /// <summary>True when every ingredient has a model to draw.</summary>
        public static bool CanShow(IReadOnlyList<IngredientData> items)
        {
            if (items == null) return false;
            foreach (var item in items)
                if (!HasModel(item)) return false;
            return true;
        }

        /// <summary>
        /// Shows one icon per ingredient (those without a model are skipped), the first at <paramref name="firstX"/> and
        /// the next ones <paramref name="spacing"/> apart along the parent's x axis.
        /// </summary>
        public int Show(IReadOnlyList<IngredientData> items, float firstX, float size, float spacing)
        {
            int shown = 0;
            if (items != null)
                for (int i = 0; i < items.Count; i++)
                {
                    if (!HasModel(items[i])) continue;
                    var slot = GetSlot(shown, size);
                    SetModel(slot, items[i], size);
                    slot.Root.localPosition = new Vector3(firstX + shown * spacing, 0f, 0f);
                    shown++;
                }
            for (int i = shown; i < pool.Count; i++) pool[i].Root.gameObject.SetActive(false);
            Count = shown;
            return shown;
        }

        /// <summary>X of the first icon that centers a row of <paramref name="count"/> icons.</summary>
        public static float CenteredStart(int count, float spacing) => -(count - 1) / 2f * spacing;

        public void Hide()
        {
            foreach (var slot in pool) slot.Root.gameObject.SetActive(false);
            Count = 0;
        }

        Slot GetSlot(int index, float size)
        {
            while (pool.Count <= index)
            {
                var root = new GameObject(slotName).transform;
                root.SetParent(parent, false);
                var tilt = new GameObject("Tilt");
                tilt.transform.SetParent(root, false);
                tilt.transform.localRotation = Quaternion.Euler(tiltDegrees, 0f, 0f);
                var model = new GameObject("Model");
                model.transform.SetParent(tilt.transform, false);
                var slot = new Slot { Root = root, Filter = model.AddComponent<MeshFilter>(), Renderer = model.AddComponent<MeshRenderer>() };
                slot.Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                slot.Renderer.receiveShadows = false;
                if (withCross) AddCross(root, size);
                pool.Add(slot);
            }
            var s = pool[index];
            s.Root.gameObject.SetActive(true);
            return s;
        }

        static void AddCross(Transform root, float size)
        {
            var crossGo = new GameObject("Cross");
            crossGo.transform.SetParent(root, false);
            crossGo.transform.localPosition = new Vector3(0f, 0f, -size * 0.3f);
            var cross = crossGo.AddComponent<TextMeshPro>();
            cross.rectTransform.sizeDelta = new Vector2(size * 1.8f, size * 1.8f);
            cross.alignment = TextAlignmentOptions.Center;
            cross.fontSize = size * 20f;
            cross.fontStyle = FontStyles.Bold;
            cross.color = new Color(0.9f, 0.1f, 0.08f);
            cross.outlineColor = Color.white; // reads over any ingredient color
            cross.outlineWidth = 0.25f;
            cross.text = "×";
        }

        /// <summary>The ingredient's own model, with the pose and size it has in its prefab, centered and one icon wide.</summary>
        static void SetModel(Slot slot, IngredientData data, float size)
        {
            var filter = data.Prefab.GetComponentInChildren<MeshFilter>(true);
            var renderer = filter.GetComponent<MeshRenderer>();
            slot.Filter.sharedMesh = filter.sharedMesh;
            if (renderer != null) slot.Renderer.sharedMaterial = renderer.sharedMaterial;

            // The mesh's pose in the prefab root's space (the FBX may be rotated and scaled).
            var toRoot = filter.transform.root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            var bounds = filter.sharedMesh.bounds;
            var inRoot = new Bounds(toRoot.MultiplyPoint3x4(bounds.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                inRoot.Encapsulate(toRoot.MultiplyPoint3x4(corner));
            }
            float k = size / Mathf.Max(inRoot.size.x, inRoot.size.z, 1e-4f);
            var model = slot.Filter.transform;
            model.localRotation = toRoot.rotation;
            model.localScale = toRoot.lossyScale * k;
            model.localPosition = -inRoot.center * k;
        }
    }
}
