using UnityEngine;

public class ResourceChunk : MonoBehaviour
{   
    [Header("Lista de Recursos")]
    ResourceDefinition[] resources;

    [Header("Configuração do Chunk")]
    int chunkWidth;
    int chunkDepth;

    int chunkX;
    int chunkZ;

    [Header("Mapa")]
    public int seed = 12345;

    [Header("Zona inicial sem recursos")]
    public Vector2 startPosition = Vector2.zero;
    public float startSafeRadius = 0f;

    [Header("Grid do mapa")]
    public GridManager gridManager;

    Quaternion resourceRotation;

    public void Initialize(int cx, int cz, int width, int depth, ResourceDefinition[] resourceList, GridManager manager)
    {
        chunkX = cx;
        chunkZ = cz;

        chunkWidth = width;
        chunkDepth = depth;

        resources = resourceList;

        this.gridManager = manager;

        resourceRotation = Quaternion.Euler(0f, 0f, 0f);

        GenerateResources();

    }

    void GenerateResources()
    {
        foreach (var resource in resources)
        {
            GenerateResource(resource);
        }
    }

    void GenerateResource(ResourceDefinition resource)
    {
        int grid = Mathf.CeilToInt(Mathf.Sqrt(resource.nodesPerField));
        int fieldSize = grid * resource.nodeSize;
        int margin = 0; // espaço extra mínimo entre campos vizinhos
        int cellSize = fieldSize + margin;

        int cellsX = Mathf.CeilToInt(chunkWidth / (float)cellSize);
        int cellsZ = Mathf.CeilToInt(chunkDepth / (float)cellSize);

        for (int cx = 0; cx < cellsX; cx++)
        {
            for (int cz = 0; cz < cellsZ; cz++)
            {
                // Deslocamento determinístico dentro da célula (jitter)
                int hash = GetCellHash(resource, cx, cz);
                System.Random rng = new System.Random(hash);

                int maxJitter = Mathf.Max(0, cellSize - fieldSize);
                int jitterX = rng.Next(0, maxJitter + 1);
                int jitterZ = rng.Next(0, maxJitter + 1);

                int x = cx * cellSize + jitterX;
                int z = cz * cellSize + jitterZ;

                // Descarta candidatos que caem fora dos limites válidos do chunk
                if (x < 0 || x >= chunkWidth - fieldSize) continue;
                if (z < 0 || z >= chunkDepth - fieldSize) continue;

                float worldX = chunkX * chunkWidth + x;
                float worldZ = chunkZ * chunkDepth + z;

                float dist = Vector2.Distance(new Vector2(worldX, worldZ), startPosition);
                if (dist < startSafeRadius) continue;

                float regionNoise = Mathf.PerlinNoise((worldX + seed) * resource.regionScale, (worldZ + seed) * resource.regionScale);
                if (regionNoise < resource.regionThreshold) continue;

                float depositNoise = Mathf.PerlinNoise((worldX + seed) * resource.depositScale, (worldZ + seed) * resource.depositScale);
                if (depositNoise > resource.depositThreshold)
                    SpawnResourceField(resource, x, z);
            }
        }
    }

    private int GetCellHash(ResourceDefinition resource, int cx, int cz)
    {
        // Combina seed + posição do chunk + célula + tipo de recurso,
        // garantindo que o mesmo chunk sempre gere o mesmo resultado (determinismo)
        unchecked
        {
            int hash = seed;
            hash = hash * 31 + chunkX;
            hash = hash * 31 + chunkZ;
            hash = hash * 31 + cx;
            hash = hash * 31 + cz;
            hash = hash * 31 + resource.GetHashCode();
            return hash;
        }
    }

    void SpawnResourceField(ResourceDefinition resource, float x, float z)
    {
        // 1. O ponto inicial agora começa direto no canto do campo (sem somar nodeSize extra)
        Vector3 basePos = transform.position + new Vector3(x, 0, z);

        int grid = Mathf.CeilToInt(Mathf.Sqrt(resource.nodesPerField));
        int spawned = 0;

        for (int ix = 0; ix < grid; ix++)
        {
            for (int iz = 0; iz < grid; iz++)
            {
                if (spawned >= resource.nodesPerField)
                    return;

                // 2. Incremento de 1 em 1 unidade no grid (sem multiplicar por resource.nodeSize)
                Vector3 offset = basePos + new Vector3(ix, 0, iz);
                Vector3 snappedPos = gridManager.SnapToGrid(offset);

                Instantiate(resource.nodePrefab, snappedPos + new Vector3(0, 0.5f, 0), resourceRotation, transform);

                GridTile tile = gridManager.GetTileAtWorldPos(snappedPos);

                if (tile != null)
                {   
                    tile.hasResource = true;
                    tile.resourceType = resource;
                    tile.maxResourceAmount = resource.maxAmount;
                    tile.currentResourceAmount = resource.maxAmount;
                    tile.type = TileType.Resource;

                    int localX = Mathf.FloorToInt(snappedPos.x - transform.position.x);
                    int localZ = Mathf.FloorToInt(snappedPos.z - transform.position.z);

                    localX = Mathf.Clamp(localX, 0, chunkWidth - 1);
                    localZ = Mathf.Clamp(localZ, 0, chunkDepth - 1);
            
                    tile.localX = localX;
                    tile.localZ = localZ; 
                }
                spawned++;
            }
        }
    }
}
