using System.Collections;
using UnityEngine;

namespace TaxiRush2D
{
    public enum PickupHazardType
    {
        RepairWrench,
        NitroRefill,
        RoadblockHazard,
        FareBonus
    }

    /// <summary>
    /// Owner: Fares Sellami
    /// Handles collectible pickups (Repair Wrench, Nitro Refill) and static hazards (Roadblocks/Cones).
    /// </summary>
    public class PickupHazard : MonoBehaviour
    {
        [SerializeField] private PickupHazardType itemType = PickupHazardType.RepairWrench;
        [SerializeField] private float amount = 25f;
        [SerializeField] private int fareBonus = 25;
        [SerializeField] private bool destroyOnTrigger = true;
        [SerializeField] private bool respawnPickups = true;
        [SerializeField] private float respawnCooldown = 18f;

        private bool hasTriggered;
        private Collider2D cachedCollider;
        private SpriteRenderer[] cachedRenderers;
        private Vector3 originalScale;

        private void Awake()
        {
            if (itemType == PickupHazardType.RoadblockHazard)
            {
                // Removed ugly orange square cone placeholder from all levels per user feedback.
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }

            cachedCollider = GetComponent<Collider2D>();
            cachedRenderers = GetComponentsInChildren<SpriteRenderer>();
            originalScale = transform.localScale;
            if (cachedCollider == null)
            {
                Debug.LogError($"{nameof(PickupHazard)} on {name} requires a Collider2D.", this);
            }
            else if (!cachedCollider.isTrigger)
            {
                Debug.LogWarning($"{nameof(PickupHazard)} on {name} requires a trigger Collider2D.", this);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (hasTriggered) return;

            Transform player = other.transform;
            while (player != null && !player.CompareTag("Player"))
            {
                player = player.parent;
            }
            if (player == null) return;

            CarHealth health = player.GetComponentInParent<CarHealth>();
            TaxiController taxi = player.GetComponentInParent<TaxiController>();
            bool applied = true;
            switch (itemType)
            {
                case PickupHazardType.RepairWrench:
                    if (health == null)
                    {
                        Debug.LogWarning("RepairWrench requires CarHealth on the Player.", player);
                        applied = false;
                        break;
                    }

                    health.Heal(Mathf.Max(0f, amount));
                    PlaySfx(AudioCue.Pickup);
                    break;
                case PickupHazardType.NitroRefill:
                    if (taxi == null)
                    {
                        Debug.LogWarning("NitroRefill requires TaxiController on the Player.", player);
                        applied = false;
                        break;
                    }

                    taxi.AddNitro(Mathf.Max(0f, amount));
                    PlaySfx(AudioCue.Nitro);
                    break;
                case PickupHazardType.RoadblockHazard:
                    if (health == null)
                    {
                        Debug.LogWarning("RoadblockHazard requires CarHealth on the Player.", player);
                        applied = false;
                        break;
                    }

                    health.TakeDamage(Mathf.Max(0f, amount));
                    FlashPlayer(player.gameObject);
                    PlaySfx(AudioCue.Crash);
                    break;
                case PickupHazardType.FareBonus:
                    if (GameManager.Instance == null)
                    {
                        Debug.LogWarning("FareBonus requires an active GameManager.", this);
                        applied = false;
                        break;
                    }

                    int award = Mathf.Max(0, fareBonus);
                    GameManager.Instance.AddFare(award, false);
                    SpawnCashPopup(player.position, award);
                    PlaySfx(AudioCue.Cash);
                    break;
                default:
                    Debug.LogError($"Unsupported pickup/hazard type: {itemType}.", this);
                    applied = false;
                    break;
            }

            if (!applied) return;

            hasTriggered = true;
            SpawnImpactEffect();
            bool shouldRespawn = respawnPickups && itemType != PickupHazardType.RoadblockHazard && respawnCooldown > 0f;
            if (shouldRespawn)
            {
                StartCoroutine(RespawnRoutine());
            }
            else if (destroyOnTrigger)
            {
                Destroy(gameObject);
            }
        }

        private IEnumerator RespawnRoutine()
        {
            if (cachedCollider != null) cachedCollider.enabled = false;
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                if (cachedRenderers[i] != null) cachedRenderers[i].enabled = false;
            }

            yield return new WaitForSeconds(respawnCooldown);

            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                if (cachedRenderers[i] != null) cachedRenderers[i].enabled = true;
            }
            if (cachedCollider != null) cachedCollider.enabled = true;

            float elapsed = 0f;
            const float popIn = 0.35f;
            while (elapsed < popIn)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / popIn);
                transform.localScale = Vector3.Lerp(Vector3.zero, originalScale, t);
                yield return null;
            }
            transform.localScale = originalScale;
            hasTriggered = false;
        }

        private void PlaySfx(AudioCue cue)
        {
            if (AudioManager.Instance == null) return;

            switch (cue)
            {
                case AudioCue.Pickup:
                    AudioManager.Instance.PlayPickup();
                    break;
                case AudioCue.Nitro:
                    AudioManager.Instance.PlayNitro();
                    break;
                case AudioCue.Cash:
                    AudioManager.Instance.PlayCash();
                    break;
                case AudioCue.Crash:
                    AudioManager.Instance.PlayCrash();
                    break;
            }
        }

        private void SpawnImpactEffect()
        {
            Color effectColor = itemType switch
            {
                PickupHazardType.RepairWrench => new Color(0.35f, 1f, 0.55f),
                PickupHazardType.NitroRefill => new Color(0.25f, 0.8f, 1f),
                PickupHazardType.RoadblockHazard => new Color(1f, 0.35f, 0.2f),
                PickupHazardType.FareBonus => new Color(1f, 0.85f, 0.2f),
                _ => Color.white
            };

            GameObject effectObject = new GameObject($"{itemType} Feedback");
            effectObject.transform.position = transform.position;
            ParticleSystem particles = effectObject.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.duration = 0.3f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.startColor = effectColor;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 16;
            var emission = particles.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.15f;
            particles.Play();
            Destroy(effectObject, 1f);
        }

        private static void FlashPlayer(GameObject player)
        {
            SpriteRenderer[] renderers = player.GetComponentsInChildren<SpriteRenderer>();
            if (renderers.Length == 0) return;

            Color[] originalColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                originalColors[i] = renderers[i].color;
                renderers[i].color = Color.white;
            }

            MonoBehaviour coroutineHost = player.GetComponent<CarHealth>();
            if (coroutineHost == null) coroutineHost = player.GetComponent<TaxiController>();
            if (coroutineHost != null)
            {
                coroutineHost.StartCoroutine(RestorePlayerColor(renderers, originalColors));
            }
            else
            {
                RestoreColors(renderers, originalColors);
            }
        }

        private static IEnumerator RestorePlayerColor(SpriteRenderer[] renderers, Color[] originalColors)
        {
            yield return new WaitForSeconds(0.12f);
            RestoreColors(renderers, originalColors);
        }

        private static void RestoreColors(SpriteRenderer[] renderers, Color[] originalColors)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null) renderers[i].color = originalColors[i];
            }
        }

        private static void SpawnCashPopup(Vector3 position, int amount)
        {
            GameObject popup = new GameObject("Floating Cash Popup");
            popup.transform.position = position + Vector3.up * 0.6f;

            TextMesh text = popup.AddComponent<TextMesh>();
            text.text = $"+${amount}";
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 48;
            text.characterSize = 0.08f;
            text.color = new Color(0.35f, 1f, 0.45f);
            popup.GetComponent<MeshRenderer>().sortingOrder = 20;

            if (AudioManager.Instance == null)
            {
                Debug.LogWarning("Cash popup cannot animate because AudioManager is unavailable.", popup);
                Destroy(popup, 0.8f);
                return;
            }

            AudioManager.Instance.StartCoroutine(AnimateCashPopup(popup, text, text.color));
        }

        private static IEnumerator AnimateCashPopup(GameObject popup, TextMesh text, Color initialColor)
        {
            const float lifetime = 0.8f;
            float elapsed = 0f;
            while (elapsed < lifetime && popup != null)
            {
                elapsed += Time.deltaTime;
                float normalizedTime = Mathf.Clamp01(elapsed / lifetime);
                popup.transform.position += Vector3.up * (Time.deltaTime * 0.7f);
                text.color = new Color(initialColor.r, initialColor.g, initialColor.b, 1f - normalizedTime);
                yield return null;
            }

            if (popup != null) Destroy(popup);
        }

        private enum AudioCue
        {
            Pickup,
            Nitro,
            Cash,
            Crash
        }
    }
}
