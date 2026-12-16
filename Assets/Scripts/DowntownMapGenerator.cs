
using UnityEngine;
using UnityEngine.Tilemaps;

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Fares Maalej
    /// Editor/context-menu helper to generate the Level 2 Downtown road grid and passenger points.
    /// </summary>
    public class DowntownMapGenerator : MonoBehaviour
    {
        [Header("Road Settings")]
        [SerializeField] private Tilemap roadTilemap;
        [SerializeField] private TileBase asphaltTile;
        [SerializeField] private int mapWidth = 40;
        [SerializeField] private int mapHeight = 30;
        [SerializeField] private int roadWidth = 5;
        [SerializeField] private int blockSize = 10;

        [Header("Passenger Locations")]
        [SerializeField] private int numberOfPoints = 4;

        [ContextMenu("Generate Downtown Roads")]
        public void GenerateRoads()
        {
            if (roadTilemap == null || asphaltTile == null)
            {
                Debug.LogError("Assign the Road Tilemap and Asphalt Tile first.");
                return;
            }

            roadTilemap.ClearAllTiles();

            for (int x = -mapWidth / 2; x < mapWidth / 2; x++)
            {
                for (int y = -mapHeight / 2; y < mapHeight / 2; y++)
                {
                    bool horizontalRoad =
                        Mathf.Abs(y) < roadWidth / 2 ||
                        Mathf.Abs(y - blockSize) < roadWidth / 2 ||
                        Mathf.Abs(y + blockSize) < roadWidth / 2;

                    bool verticalRoad =
                        Mathf.Abs(x) < roadWidth / 2 ||
                        Mathf.Abs(x - blockSize) < roadWidth / 2 ||
                        Mathf.Abs(x + blockSize) < roadWidth / 2;

                    if (horizontalRoad || verticalRoad)
                    {
                        roadTilemap.SetTile(
                            new Vector3Int(x, y, 0),
                            asphaltTile
                        );
                    }
                }
            }

            Debug.Log("Downtown roads generated!");
        }

        [ContextMenu("Generate Passenger Locations")]
        public void GeneratePassengerLocations()
        {
            Transform oldPickup = transform.Find("PickupPoints");
            Transform oldDropOff = transform.Find("DropOffPoints");

            if (oldPickup != null)
                DestroyImmediate(oldPickup.gameObject);

            if (oldDropOff != null)
                DestroyImmediate(oldDropOff.gameObject);

            GameObject pickupParent = new GameObject("PickupPoints");
            GameObject dropOffParent = new GameObject("DropOffPoints");

            pickupParent.transform.SetParent(transform, false);
            dropOffParent.transform.SetParent(transform, false);

            Vector2[] pickupPositions =
            {
                new Vector2(-10, -5),
                new Vector2(10, -5),
                new Vector2(-10, 5),
                new Vector2(10, 5)
            };

            Vector2[] dropOffPositions =
            {
                new Vector2(-10, 10),
                new Vector2(10, 10),
                new Vector2(-10, -10),
                new Vector2(10, -10)
            };

            for (int i = 0; i < numberOfPoints; i++)
            {
                CreatePoint("Pickup_" + (i + 1),
                    pickupPositions[i], pickupParent.transform);

                CreatePoint("DropOff_" + (i + 1),
                    dropOffPositions[i], dropOffParent.transform);
            }

            Debug.Log("Passenger locations generated!");
        }

        private void CreatePoint(string pointName, Vector2 position,
            Transform parent)
        {
            GameObject point = new GameObject(pointName);
            point.transform.SetParent(parent, false);
            point.transform.localPosition = position;
        }
    }
}
