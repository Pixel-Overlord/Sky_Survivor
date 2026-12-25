using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

public class BuildingSpawner : MonoBehaviour
{
    [SerializeField] private BuildingPool buildingPool;
    [SerializeField] private Transform player;

    [Header("Spawn")]
    [SerializeField] private int initialBuildings = 100;
    [SerializeField] private float spawnAheadDistance = 100f;
    [SerializeField] private float despawnDistance = 20f;

    [Header("Building")]
    [SerializeField] private float minX = -100f;
    [SerializeField] private float maxX = 100f;
    public float minHeight = 5f;
    public float maxHeight = 25f;

    private readonly List<GameObject> activeBuildings = new();

    private float nextSpawnZ;
    private float gapStart = float.MaxValue;
    private float gapEnd = float.MaxValue;

    /// <summary>Keeps a stretch of the course free of buildings, for example where a cave stands.</summary>
    public void SetGap(float start, float end)
    {
        gapStart = start;
        gapEnd = end;
    }

    private void Start()
    {
        nextSpawnZ = player.position.z + 20f;

        for (int i = 0; i < initialBuildings; i++)
            SpawnBuilding();
    }

    private void Update()
    {
        while (nextSpawnZ < player.position.z + spawnAheadDistance)
            SpawnBuilding();

        CheckBuildingsBehindPlayer();
    }

    /*
     * Take a building object from pool.
     * Takes a random height and random scale.x and scale.z.
     * Add it to active buildings.
     * 
     * checks when to spawn next set of buildings.     * 
     */
    private void SpawnBuilding()
    {
        if (nextSpawnZ >= gapStart && nextSpawnZ < gapEnd)
            nextSpawnZ = gapEnd;

        float spawnZ = nextSpawnZ;
        // Move on before the pool check: otherwise an empty pool would loop forever in Update.
        nextSpawnZ += Random.Range(3f, 5f);

        GameObject building = buildingPool.getBuilding();

        if (building == null)
            return;

        float height = Random.Range(minHeight, maxHeight);

        building.transform.position = new Vector3(
            Random.Range(minX, maxX),
            0f,
            spawnZ);

        building.transform.localScale = new Vector3(
            Random.Range(8f, 12f),
            height,
            Random.Range(8f, 12f));

        activeBuildings.Add(building);
    }

    private void CheckBuildingsBehindPlayer()
    {
        for (int i = activeBuildings.Count - 1; i >= 0; i--)
        {
            if (activeBuildings[i].transform.position.z < player.position.z - despawnDistance)
            {
                // move building back to pool
                buildingPool.returnBuildingToPool(activeBuildings[i]);
                activeBuildings.RemoveAt(i);
            }
        }
    }
}