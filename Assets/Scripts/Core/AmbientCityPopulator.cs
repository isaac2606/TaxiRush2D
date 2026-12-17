using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TaxiRush2D
{
    /// <summary>
    /// Populates active level scenes with extra looped traffic cars, walking sidewalk NPCs,
    /// a visible waving passenger + floating "TAXI!" badge at the pickup zone, and vehicle headlights.
    /// </summary>
    public class AmbientCityPopulator : MonoBehaviour
    {
        private PassengerManager passengerManager;
        private GameObject waitingPassengerVisual;
        private GameObject targetBayVisual;
        private SpriteRenderer targetBayRenderer;
        private Texture2D personTexture;
        private Sprite personSprite;
        private Texture2D headlightTexture;
        private Sprite headlightSprite;
        private Texture2D bayTexture;
        private Sprite baySprite;

        private readonly List<PedestrianAgent> pedestrians = new List<PedestrianAgent>();

        private struct PedestrianAgent
        {
            public Transform Transform;
            public Vector3 StartPos;
            public Vector3 EndPos;
            public float Speed;
            public float Phase;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnAfterSceneLoad()
        {
            if (UnityCompat.FindFirst<GameManager>() == null) return;
            if (UnityCompat.FindFirst<AmbientCityPopulator>() != null) return;

            GameObject go = new GameObject("AmbientCityPopulator");
            go.AddComponent<AmbientCityPopulator>();
        }

        private void Start()
        {
            passengerManager = UnityCompat.FindFirst<PassengerManager>();
            personSprite = BuildTopDownPersonSprite();
            headlightSprite = BuildHeadlightSprite();
            baySprite = BuildTargetBaySprite();

            PopulateExtraTraffic();
            SpawnSidewalkPedestrians();
            CreateWaitingPassengerVisual();
            CreateTargetBayVisual();
            AttachVehicleHeadlights();
        }

        private void Update()
        {
            UpdatePedestrians();
            UpdateWaitingPassenger();
            UpdateTargetBayVisual();
        }

        private void PopulateExtraTraffic()
        {
            TrafficCarAI[] existingCars = UnityCompat.FindAll<TrafficCarAI>();
            if (existingCars == null || existingCars.Length == 0) return;

            string sceneName = SceneManager.GetActiveScene().name;
            int targetTotalCars = sceneName.Contains("Level3") ? 9 : (sceneName.Contains("Level2") ? 7 : 5);
            int spawned = 0;
            int pass = 1;

            while (existingCars.Length + spawned < targetTotalCars && pass <= 4)
            {
                for (int i = 0; i < existingCars.Length && existingCars.Length + spawned < targetTotalCars; i++)
                {
                    TrafficCarAI src = existingCars[i];
                    if (src == null || src.WaypointCount < 2) continue;

                    GameObject clone = Instantiate(src.gameObject, src.transform.parent);
                    clone.name = $"{src.gameObject.name}_Extra_{pass}_{i}";
                    TrafficCarAI ai = clone.GetComponent<TrafficCarAI>();
                    if (ai != null)
                    {
                        int offset = Mathf.Max(1, (src.WaypointCount * pass) / 3);
                        ai.SetStartingWaypointIndex(offset);
                    }
                    spawned++;
                }
                pass++;
            }
        }

        private void AttachVehicleHeadlights()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            bool isNight = sceneName.Contains("Level3") || sceneName.Contains("Night");
            bool isDowntown = sceneName.Contains("Level2");
            if (!isNight && !isDowntown) return;

            float alpha = isNight ? 0.55f : 0.22f;
            float beamScale = isNight ? 2.4f : 1.7f;

            TaxiController taxi = UnityCompat.FindFirst<TaxiController>();
            if (taxi != null)
            {
                AddHeadlightChild(taxi.transform, new Color(1f, 0.96f, 0.72f, alpha * 1.25f), beamScale * 1.15f);
            }

            TrafficCarAI[] traffic = UnityCompat.FindAll<TrafficCarAI>();
            for (int i = 0; i < traffic.Length; i++)
            {
                AddHeadlightChild(traffic[i].transform, new Color(1f, 0.95f, 0.78f, alpha), beamScale);
            }

            PatrolCarAI[] patrols = UnityCompat.FindAll<PatrolCarAI>();
            for (int i = 0; i < patrols.Length; i++)
            {
                AddHeadlightChild(patrols[i].transform, new Color(0.86f, 0.94f, 1f, alpha * 1.2f), beamScale * 1.1f);
            }
        }

        private void AddHeadlightChild(Transform parent, Color tint, float scale)
        {
            if (parent == null || parent.Find("HeadlightBeam") != null) return;

            GameObject beam = new GameObject("HeadlightBeam");
            beam.transform.SetParent(parent, false);
            beam.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            beam.transform.localRotation = Quaternion.identity;
            beam.transform.localScale = new Vector3(scale, scale * 1.25f, 1f);

            SpriteRenderer sr = beam.AddComponent<SpriteRenderer>();
            sr.sprite = headlightSprite;
            sr.color = tint;
            sr.sortingOrder = 2;
        }

        private void SpawnSidewalkPedestrians()
        {
            GameObject container = new GameObject("SidewalkPedestrians");
            List<Vector3> anchors = new List<Vector3>();

            GameObject[] allObjects = UnityCompat.FindAll<GameObject>();
            for (int i = 0; i < allObjects.Length; i++)
            {
                string n = allObjects[i].name;
                if (n.Contains("Pickup") || n.Contains("DropOff"))
                {
                    if (allObjects[i].transform.childCount == 0)
                    {
                        anchors.Add(allObjects[i].transform.position);
                    }
                }
            }

            if (anchors.Count == 0)
            {
                anchors.Add(new Vector3(-12f, 6f, 0f));
                anchors.Add(new Vector3(14f, -8f, 0f));
                anchors.Add(new Vector3(-18f, -12f, 0f));
                anchors.Add(new Vector3(18f, 10f, 0f));
            }

            Color[] jacketColors =
            {
                new Color(0.92f, 0.32f, 0.30f, 1f),
                new Color(0.24f, 0.64f, 0.96f, 1f),
                new Color(0.96f, 0.72f, 0.22f, 1f),
                new Color(0.32f, 0.84f, 0.50f, 1f),
                new Color(0.80f, 0.42f, 0.92f, 1f),
                new Color(0.95f, 0.52f, 0.24f, 1f)
            };

            int count = Mathf.Min(16, Mathf.Max(10, anchors.Count * 2));
            for (int i = 0; i < count; i++)
            {
                Vector3 basePos = anchors[i % anchors.Count];
                Vector3 sideOffset = (i % 2 == 0) ? new Vector3(1.9f, 1.6f, 0f) : new Vector3(-1.9f, -1.6f, 0f);
                Vector3 walkAxis = (i % 3 == 0) ? new Vector3(4.5f, 0f, 0f) : new Vector3(0f, 4.5f, 0f);

                GameObject pedObj = new GameObject($"Pedestrian_{i + 1}");
                pedObj.transform.SetParent(container.transform);
                SpriteRenderer sr = pedObj.AddComponent<SpriteRenderer>();
                sr.sprite = personSprite;
                sr.color = jacketColors[i % jacketColors.Length];
                sr.sortingOrder = 5;

                Vector3 startPos = basePos + sideOffset - walkAxis * 0.5f;
                Vector3 endPos = basePos + sideOffset + walkAxis * 0.5f;
                pedObj.transform.position = startPos;
                pedObj.transform.localScale = new Vector3(0.82f, 0.82f, 1f);

                pedestrians.Add(new PedestrianAgent
                {
                    Transform = pedObj.transform,
                    StartPos = startPos,
                    EndPos = endPos,
                    Speed = 0.25f + (i % 4) * 0.06f,
                    Phase = i * 0.7f
                });
            }
        }

        private void UpdatePedestrians()
        {
            for (int i = 0; i < pedestrians.Count; i++)
            {
                PedestrianAgent ped = pedestrians[i];
                if (ped.Transform == null) continue;

                float t = Mathf.PingPong(Time.time * ped.Speed + ped.Phase, 1f);
                Vector3 pos = Vector3.Lerp(ped.StartPos, ped.EndPos, t);
                ped.Transform.position = pos;

                bool forward = Mathf.FloorToInt(Time.time * ped.Speed + ped.Phase) % 2 == 0;
                Vector3 dir = forward ? (ped.EndPos - ped.StartPos) : (ped.StartPos - ped.EndPos);
                if (dir.sqrMagnitude > 0.001f)
                {
                    float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
                    ped.Transform.rotation = Quaternion.Euler(0f, 0f, angle);
                }
            }
        }

        private void CreateWaitingPassengerVisual()
        {
            waitingPassengerVisual = new GameObject("WaitingPassengerVisual");
            SpriteRenderer sr = waitingPassengerVisual.AddComponent<SpriteRenderer>();
            sr.sprite = personSprite;
            sr.color = new Color(1f, 0.88f, 0.16f, 1f);
            sr.sortingOrder = 7;
            waitingPassengerVisual.transform.localScale = new Vector3(1.25f, 1.25f, 1f);

            GameObject labelObj = new GameObject("TaxiCallout");
            labelObj.transform.SetParent(waitingPassengerVisual.transform, false);
            labelObj.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            TextMeshPro tmp = labelObj.AddComponent<TextMeshPro>();
            tmp.text = "TAXI!";
            tmp.fontSize = 4.2f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(1f, 0.94f, 0.25f, 1f);
            tmp.sortingOrder = 12;

            waitingPassengerVisual.SetActive(false);
        }

        private void UpdateWaitingPassenger()
        {
            if (waitingPassengerVisual == null) return;
            if (passengerManager == null) passengerManager = UnityCompat.FindFirst<PassengerManager>();

            if (passengerManager == null || passengerManager.ActiveTarget == null || passengerManager.HasPassenger)
            {
                if (waitingPassengerVisual.activeSelf) waitingPassengerVisual.SetActive(false);
                return;
            }

            if (!waitingPassengerVisual.activeSelf) waitingPassengerVisual.SetActive(true);
            if (waitingPassengerVisual.activeSelf)
            {
                float bob = Mathf.Sin(Time.time * 6f) * 0.14f;
                waitingPassengerVisual.transform.position = passengerManager.ActiveTarget.position + new Vector3(0.55f, 0.55f + bob, 0f);
                waitingPassengerVisual.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 5f) * 10f);
            }
        }

        private void CreateTargetBayVisual()
        {
            targetBayVisual = new GameObject("GlowingTargetBay");
            targetBayRenderer = targetBayVisual.AddComponent<SpriteRenderer>();
            targetBayRenderer.sprite = baySprite;
            targetBayRenderer.sortingOrder = 1;
            targetBayVisual.transform.localScale = new Vector3(3.4f, 3.4f, 1f);
            targetBayVisual.SetActive(false);
        }

        private void UpdateTargetBayVisual()
        {
            if (targetBayVisual == null) return;
            if (passengerManager == null) passengerManager = UnityCompat.FindFirst<PassengerManager>();

            if (passengerManager == null || passengerManager.ActiveTarget == null)
            {
                if (targetBayVisual.activeSelf) targetBayVisual.SetActive(false);
                return;
            }

            if (!targetBayVisual.activeSelf) targetBayVisual.SetActive(true);
            targetBayVisual.transform.position = passengerManager.ActiveTarget.position;
            float pulse = 1f + 0.12f * Mathf.Sin(Time.time * 5.5f);
            targetBayVisual.transform.localScale = new Vector3(3.5f * pulse, 3.5f * pulse, 1f);

            if (targetBayRenderer != null)
            {
                targetBayRenderer.color = passengerManager.HasPassenger
                    ? new Color(0.12f, 0.90f, 1f, 0.78f)
                    : new Color(0.18f, 0.96f, 0.45f, 0.75f);
            }
        }

        private Sprite BuildTargetBaySprite()
        {
            const int size = 64;
            bayTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            bayTexture.filterMode = FilterMode.Bilinear;
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool border = x < 5 || x >= size - 5 || y < 5 || y >= size - 5;
                    bool innerBorder = (x >= 8 && x < 10) || (x >= size - 10 && x < size - 8) || (y >= 8 && y < 10) || (y >= size - 10 && y < size - 8);
                    float dx = (x - 31.5f) / 32f;
                    float dy = (y - 31.5f) / 32f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (border)
                        px[y * size + x] = new Color(1f, 1f, 1f, 0.95f);
                    else if (innerBorder)
                        px[y * size + x] = new Color(1f, 1f, 1f, 0.55f);
                    else
                        px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Lerp(0.35f, 0.08f, Mathf.Clamp01(r)));
                }
            }
            bayTexture.SetPixels(px);
            bayTexture.Apply();
            return Sprite.Create(bayTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
        }

        private Sprite BuildTopDownPersonSprite()
        {
            const int size = 32;
            personTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            personTexture.filterMode = FilterMode.Point;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - 15.5f) / 16f;
                    float dy = (y - 15.5f) / 16f;
                    bool inBody = (dx * dx) / 0.36f + (dy * dy) / 0.18f <= 1f;
                    bool inHead = (dx * dx + dy * dy) <= 0.11f;
                    if (inHead)
                    {
                        pixels[y * size + x] = new Color(0.96f, 0.80f, 0.66f, 1f);
                    }
                    else if (inBody)
                    {
                        pixels[y * size + x] = Color.white;
                    }
                    else
                    {
                        pixels[y * size + x] = Color.clear;
                    }
                }
            }

            personTexture.SetPixels(pixels);
            personTexture.Apply();
            return Sprite.Create(personTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
        }

        private Sprite BuildHeadlightSprite()
        {
            const int size = 64;
            headlightTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            headlightTexture.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1); // 0 at bottom (car nose), 1 at top (far beam)
                float halfWidth = Mathf.Lerp(0.14f, 0.48f, ny);
                float fadeY = (1f - ny) * (1f - ny);
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs((x / (float)(size - 1)) - 0.5f);
                    if (nx <= halfWidth)
                    {
                        float edgeSoft = Mathf.Clamp01(1f - (nx / halfWidth));
                        float alpha = fadeY * Mathf.Sqrt(edgeSoft) * 0.9f;
                        pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                    }
                    else
                    {
                        pixels[y * size + x] = Color.clear;
                    }
                }
            }

            headlightTexture.SetPixels(pixels);
            headlightTexture.Apply();
            return Sprite.Create(headlightTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0f), 32f);
        }

        private void OnDestroy()
        {
            if (personSprite != null) Destroy(personSprite);
            if (personTexture != null) Destroy(personTexture);
            if (headlightSprite != null) Destroy(headlightSprite);
            if (headlightTexture != null) Destroy(headlightTexture);
            if (baySprite != null) Destroy(baySprite);
            if (bayTexture != null) Destroy(bayTexture);
        }
    }
}
