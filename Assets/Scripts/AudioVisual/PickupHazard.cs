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

        private static Material sharedParticleMaterial;

        private bool hasTriggered;
        private Collider2D cachedCollider;
        private SpriteRenderer[] cachedRenderers;
        private Vector3 originalScale;
        private Vector3 originalPosition;
        private Quaternion originalRotation;

        private void Awake()
        {
            if (itemType == PickupHazardType.RoadblockHazard)
            {
                // Removed roadblock/orange block props inside the road per user request.
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }

            cachedCollider = GetComponent<Collider2D>();
            cachedRenderers = GetComponentsInChildren<SpriteRenderer>();
            originalScale = transform.localScale;
            originalPosition = transform.position;
            originalRotation = transform.rotation;
            if (cachedCollider == null)
            {
                Debug.LogError($"{nameof(PickupHazard)} on {name} requires a Collider2D.", this);
            }
            else if (!cachedCollider.isTrigger)
            {
                if (itemType == PickupHazardType.RoadblockHazard)
                {
                    cachedCollider.isTrigger = true;
                }
                else
                {
                    Debug.LogWarning($"{nameof(PickupHazard)} on {name} requires a trigger Collider2D.", this);
                }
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
                    // Knockable prop: 0 HP damage, never halts taxi, launches/spins away then respawns after 12s
                    hasTriggered = true;
                    if (cachedCollider != null) cachedCollider.enabled = false;
                    Vector2 launchDir = Vector2.up;
                    Rigidbody2D pRb = player.GetComponentInParent<Rigidbody2D>();
                    if (pRb != null)
                    {
                        Vector2 vel = UnityCompat.GetVelocity(pRb);
                        if (vel.sqrMagnitude > 0.2f) launchDir = vel.normalized;
                    }
                    else
                    {
                        Vector2 delta = (Vector2)transform.position - (Vector2)player.position;
                        if (delta.sqrMagnitude > 0.01f) launchDir = delta.normalized;
                    }
                    // Slight sideways scatter for arcade feel
                    launchDir = (launchDir + Random.insideUnitCircle * 0.45f).normalized;
                    SpawnImpactEffect();
                    AudioManager.Instance?.PlayScare();
                    StartCoroutine(KnockAndRespawnCone(launchDir, 12f));
                    return;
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

        private IEnumerator KnockAndRespawnCone(Vector2 launchDir, float respawnDelay)
        {
            const float flyDuration = 0.55f;
            float elapsed = 0f;
            float spinSpeed = (Random.value > 0.5f ? 1f : -1f) * Random.Range(420f, 680f);
            float launchSpeed = Random.Range(5.5f, 8.2f);
            Vector3 startPos = transform.position;

            while (elapsed < flyDuration)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / flyDuration);
                float ease = 1f - (1f - t) * (1f - t);
                transform.position = startPos + (Vector3)(launchDir * (launchSpeed * 0.36f * ease));
                transform.Rotate(0f, 0f, spinSpeed * dt * (1f - t * 0.6f));
                transform.localScale = originalScale * Mathf.Lerp(1f, 0.35f, t * t);
                yield return null;
            }

            if (cachedRenderers != null)
            {
                for (int i = 0; i < cachedRenderers.Length; i++)
                {
                    if (cachedRenderers[i] != null) cachedRenderers[i].enabled = false;
                }
            }

            yield return new WaitForSeconds(respawnDelay);

            transform.position = originalPosition;
            transform.rotation = originalRotation;
            transform.localScale = Vector3.zero;
            if (cachedRenderers != null)
            {
                for (int i = 0; i < cachedRenderers.Length; i++)
                {
                    if (cachedRenderers[i] != null) cachedRenderers[i].enabled = true;
                }
            }

            float popElapsed = 0f;
            const float popDur = 0.25f;
            while (popElapsed < popDur)
            {
                popElapsed += Time.deltaTime;
                transform.localScale = originalScale * Mathf.Clamp01(popElapsed / popDur);
                yield return null;
            }
            transform.localScale = originalScale;
            if (cachedCollider != null) cachedCollider.enabled = true;
            hasTriggered = false;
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

            ParticleSystemRenderer psr = effectObject.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                if (sharedParticleMaterial == null)
                {
                    sharedParticleMaterial = new Material(Shader.Find("Sprites/Default"));
                }
                psr.sharedMaterial = sharedParticleMaterial;
                psr.sortingOrder = 15;
            }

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
            WorldPopup.Show(position + Vector3.up * 0.6f, $"+${amount}", new Color(0.35f, 1f, 0.45f, 1f), 0.95f);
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
