using UnityEngine;

namespace TaxiRush2D
{
    /// <summary>
    /// Renders a consistent lower-right top-down drop shadow beneath vehicles and buildings.
    /// Static buildings compute shadow placement once; moving vehicles track world offset in LateUpdate.
    /// </summary>
    public class DropShadow : MonoBehaviour
    {
        private static readonly Vector3 WorldOffset = new Vector3(0.16f, -0.16f, 0f);
        private static readonly Color ShadowTint = new Color(0f, 0f, 0f, 0.32f);

        private Transform shadowTransform;
        private SpriteRenderer sourceRenderer;
        private SpriteRenderer shadowRenderer;
        private bool isDynamic;

        public static void Attach(GameObject target, bool dynamic, int sortingOrder)
        {
            if (target == null || target.GetComponent<DropShadow>() != null) return;
            SpriteRenderer sr = target.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) return;

            DropShadow ds = target.AddComponent<DropShadow>();
            ds.Initialize(sr, dynamic, sortingOrder);
        }

        private void Initialize(SpriteRenderer source, bool dynamic, int sortingOrder)
        {
            sourceRenderer = source;
            isDynamic = dynamic;

            Transform existing = transform.Find("DropShadow");
            GameObject shadowObj = existing != null ? existing.gameObject : new GameObject("DropShadow");
            shadowObj.transform.SetParent(transform, false);
            shadowTransform = shadowObj.transform;

            shadowRenderer = shadowObj.GetComponent<SpriteRenderer>();
            if (shadowRenderer == null) shadowRenderer = shadowObj.AddComponent<SpriteRenderer>();

            shadowRenderer.sprite = sourceRenderer.sprite;
            shadowRenderer.color = ShadowTint;
            shadowRenderer.sortingLayerID = sourceRenderer.sortingLayerID;
            shadowRenderer.sortingOrder = sortingOrder;
            shadowRenderer.flipX = sourceRenderer.flipX;
            shadowRenderer.flipY = sourceRenderer.flipY;

            shadowTransform.localScale = Vector3.one;
            shadowTransform.rotation = transform.rotation;
            shadowTransform.position = transform.position + WorldOffset;
        }

        private void LateUpdate()
        {
            if (!isDynamic || shadowTransform == null || sourceRenderer == null) return;

            if (shadowRenderer != null)
            {
                shadowRenderer.enabled = sourceRenderer.enabled;
                if (shadowRenderer.sprite != sourceRenderer.sprite)
                {
                    shadowRenderer.sprite = sourceRenderer.sprite;
                }
            }

            shadowTransform.rotation = transform.rotation;
            shadowTransform.position = transform.position + WorldOffset;
        }
    }
}
