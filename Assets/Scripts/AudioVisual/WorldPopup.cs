using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace TaxiRush2D
{
    /// <summary>
    /// Pooled world-space TextMeshPro popups with crisp dark outline, elastic scale punch,
    /// upward drift, and zero per-event GameObject churn.
    /// </summary>
    public class WorldPopup : MonoBehaviour
    {
        private const int PoolSize = 14;
        private static WorldPopup instance;

        private readonly Queue<TextMeshPro> available = new Queue<TextMeshPro>(PoolSize);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            instance = null;
        }

        private static WorldPopup EnsureInstance()
        {
            if (instance != null) return instance;

            GameObject go = new GameObject("WorldPopupPool");
            instance = go.AddComponent<WorldPopup>();
            return instance;
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            PrewarmPool();
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void PrewarmPool()
        {
            for (int i = 0; i < PoolSize; i++)
            {
                available.Enqueue(CreateEntry(i));
            }
        }

        private TextMeshPro CreateEntry(int index)
        {
            GameObject obj = new GameObject($"WorldPopup_{index}");
            obj.transform.SetParent(transform, false);
            TextMeshPro tmp = obj.AddComponent<TextMeshPro>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            tmp.fontSize = 4.6f;
            tmp.enableWordWrapping = false;
            tmp.sortingOrder = 30;
            tmp.outlineWidth = 0.25f;
            tmp.outlineColor = new Color32(10, 14, 22, 240);
            obj.SetActive(false);
            return tmp;
        }

        public static void Show(Vector3 worldPos, string text, Color color, float scale = 1f)
        {
            if (string.IsNullOrEmpty(text)) return;
            WorldPopup pool = EnsureInstance();
            if (pool == null) return;
            pool.Spawn(worldPos, text, color, scale);
        }

        private void Spawn(Vector3 worldPos, string text, Color color, float scale)
        {
            TextMeshPro tmp = available.Count > 0 ? available.Dequeue() : CreateEntry(PoolSize);
            if (tmp == null) return;

            tmp.gameObject.SetActive(true);
            tmp.transform.position = new Vector3(worldPos.x, worldPos.y, 0f);
            tmp.transform.localScale = Vector3.one * (0.6f * scale);
            tmp.text = text;
            tmp.color = color;
            tmp.sortingOrder = 30;

            StartCoroutine(AnimateEntry(tmp, color, scale));
        }

        private IEnumerator AnimateEntry(TextMeshPro tmp, Color baseColor, float targetScale)
        {
            const float punchDuration = 0.15f;
            const float totalDuration = 0.85f;
            float elapsed = 0f;

            while (elapsed < totalDuration && tmp != null)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / totalDuration);

                // Elastic scale punch: 0.6 -> 1.25 -> 1.0 over first 0.15s
                float s;
                if (elapsed < punchDuration * 0.55f)
                {
                    float p = elapsed / (punchDuration * 0.55f);
                    s = Mathf.Lerp(0.6f, 1.25f, p);
                }
                else if (elapsed < punchDuration)
                {
                    float p = (elapsed - punchDuration * 0.55f) / (punchDuration * 0.45f);
                    s = Mathf.Lerp(1.25f, 1.0f, p);
                }
                else
                {
                    s = 1.0f;
                }

                tmp.transform.localScale = Vector3.one * (s * targetScale);
                tmp.transform.position += Vector3.up * (dt * 1.1f);

                float alpha = t < 0.55f ? 1f : 1f - ((t - 0.55f) / 0.45f);
                tmp.color = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.Clamp01(alpha));
                yield return null;
            }

            if (tmp != null)
            {
                tmp.gameObject.SetActive(false);
                available.Enqueue(tmp);
            }
        }
    }
}
