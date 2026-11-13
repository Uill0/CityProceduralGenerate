using UnityEngine;
using System.Collections.Generic;

public class GridManager : MonoBehaviour
{
    public int tileSize = 1;
    int width;
    int depth;

    GridTile[,] grid;

    public event System.Action<int, int> OnTileChanged;

    public void Initialize(int worldWidth, int worldDepth)
    {
        width = Mathf.FloorToInt(worldWidth / tileSize);
        depth = Mathf.FloorToInt(worldDepth / tileSize);

        grid = new GridTile[width, depth];

        for (int x = 0; x < width; x++)
        for (int z = 0; z < depth; z++)
        {
            // worldPosition = CENTRO do tile (igual ao que SnapToGrid retorna)
            Vector3 center = new Vector3(
                x * tileSize + tileSize * 0.5f,
                0,
                z * tileSize + tileSize * 0.5f);

            grid[x, z] = new GridTile(x, z, center);
        }

    //    Debug.Log($"[GridManager] Grid criado: {width}x{depth} ({width * depth} tiles)");
    }

    // Converte posição do mundo para o centro do tile mais próximo
    public Vector3 SnapToGrid(Vector3 worldPos)
    {
        float x = Mathf.Floor(worldPos.x / tileSize) * tileSize + tileSize * 0.5f;
        float z = Mathf.Floor(worldPos.z / tileSize) * tileSize + tileSize * 0.5f;
        return new Vector3(x, 0, z);
    }

    // Converte posição do mundo para o GridTile correspondente
    public GridTile GetTileAtWorldPos(Vector3 worldPos)
    {
        // FloorToInt porque worldPos já pode ter o offset de 0.5 do snap
        int x = Mathf.FloorToInt(worldPos.x / tileSize);
        int z = Mathf.FloorToInt(worldPos.z / tileSize);
        return GetTile(x, z);
    }

    // informa o tipo da construção por buildingData(extrator, garagem)
    public void OccupyTiles(Vector3 worldPos, int w, int d, BuildingData data = null, GameObject instance = null)   
    {
        int startX = Mathf.FloorToInt(worldPos.x / tileSize);
        int startZ = Mathf.FloorToInt(worldPos.z / tileSize);

        startX -= Mathf.FloorToInt((w - 1) / 2f);
        startZ -= Mathf.FloorToInt((d - 1) / 2f);

        for (int x = startX; x < startX + w; x++)
        for (int z = startZ; z < startZ + d; z++)
            if (x >= 0 && x < width && z >= 0 && z < depth)
            {
                grid[x, z].isOccupied = true;
                grid[x, z].type = TileType.Building;
                grid[x, z].buildingData = data; 
                grid[x, z].building = instance; 

               NotifyTileChanged(x, z);
            }
    }

    public void FreeTiles(Vector3 worldPos, int w, int d)
    {
        int startX = Mathf.FloorToInt(worldPos.x / tileSize);
        int startZ = Mathf.FloorToInt(worldPos.z / tileSize);

        startX -= Mathf.FloorToInt((w - 1) / 2f);
        startZ -= Mathf.FloorToInt((d - 1) / 2f);

        for (int x = startX; x < startX + w; x++)
        for (int z = startZ; z < startZ + d; z++)
            if (x >= 0 && x < width && z >= 0 && z < depth)
            {
                grid[x, z].isOccupied = false;
                grid[x, z].type = TileType.Empty;
                grid[x, z].buildingData = null;
                grid[x, z].building = null;

               NotifyTileChanged(x, z);
            }
    }

    // public void SetBuildingData(Vector3 worldPos, int w, int d, BuildingData data)
    // {
    //     int startX = Mathf.FloorToInt(worldPos.x / tileSize);
    //     int startZ = Mathf.FloorToInt(worldPos.z / tileSize);

    //     startX -= Mathf.FloorToInt((w - 1) / 2f);
    //     startZ -= Mathf.FloorToInt((d - 1) / 2f);

    //     for (int x = startX; x < startX + w; x++)
    //     for (int z = startZ; z < startZ + d; z++)
    //         if (x >= 0 && x < width && z >= 0 && z < depth)
    //             grid[x, z].buildingData = data;
    // }

    public GridTile GetTile(int x, int z)
    {
        if (x < 0 || x >= width || z < 0 || z >= depth) return null;
        return grid[x, z];
    }

    // Retorna os 4 tiles vizinhos (N/S/L/O), ignorando nulos fora do grid
    public List<GridTile> GetNeighbors(GridTile tile)
    {
        var neighbors = new List<GridTile>(4);
        int[] dx = { 0, 0, 1, -1 };
        int[] dz = { 1, -1, 0, 0 };

        for (int i = 0; i < 4; i++)
        {
            GridTile neighbor = GetTile(tile.x + dx[i], tile.z + dz[i]);
            if (neighbor != null)
                neighbors.Add(neighbor);
        }

        return neighbors;
    }

    // Percorre todos os tiles do grid — usado por sistemas que precisam
    // varrer o mapa inteiro uma vez (ex: SubRegionBuilder, debug, etc.)
    public IEnumerable<GridTile> GetAllTiles()
    {
        for (int x = 0; x < width; x++)
        for (int z = 0; z < depth; z++)
            yield return grid[x, z];
    }
    
    public int CountResourcesInRange(int centerX, int centerZ, int radius)
    {
        int resourceCount = 0;

        for (int xOffset = -radius; xOffset <= radius; xOffset++)
        {
            for (int zOffset = -radius; zOffset <= radius; zOffset++)
            {
                int targetX = centerX + xOffset;
                int targetZ = centerZ + zOffset;

                if (targetX >= 0 && targetX < width && targetZ >= 0 && targetZ < depth)
                {
                    GridTile tile = GetTile(targetX, targetZ);

                    if (tile != null && tile.hasResource && tile.currentResourceAmount > 0)
                    {
                        resourceCount += tile.currentResourceAmount;
                    }
                }
            }
        }
        return resourceCount; 
    }

    public bool HasTileInRange(int centerX, int centerZ, int radius)
    {
        return CountResourcesInRange(centerX, centerZ, radius) > 0;
    }

    public bool IsAreBuildable(Vector3 worldPos, int w, int d)
    {
        int startX = Mathf.FloorToInt(worldPos.x / tileSize);
        int startZ = Mathf.FloorToInt(worldPos.z / tileSize);

        startX -= Mathf.FloorToInt((w - 1) / 2f);
        startX -= Mathf.FloorToInt((d - 1) / 2f);

        for (int x = startX; x < startX + w; x++)
        {
            for (int z = startZ; z < startZ + d; z++)
            {
                if (x >= 0 && x < width && z >= 0 && z < depth)
                {
                    GridTile tile = grid[x, z];

                    if (tile.isOccupied || tile.hasResource || tile.hasRoad || !tile.buildable)
                    {
                        return false;
                    }
                }
                else
                {
                    return false;
                }
            }
        }
        return true;
    }

    public int GetWidth() => width;
    public int GetDepth() => depth;

    // ——————————————— função de coleta de recursos —————————————————————
    public int GetResourceTile(int centerX, int centerZ, int amountToTake)
    {
        for (int xOffset = -1; xOffset <= 1; xOffset++)
        {
            for (int zOffset = -1; zOffset <= 1; zOffset++)
            {
                int targetX = centerX + xOffset;
                int targetZ = centerZ + zOffset;

                if (targetX >= 0 && targetX < width && targetZ >= 0 && targetZ < depth)
                {
                    GridTile tile = grid[targetX, targetZ];

                    if (tile != null && tile.hasResource && tile.currentResourceAmount > 0)
                    {
                        int taken = Mathf.Min(amountToTake, tile.currentResourceAmount);
                        tile.currentResourceAmount -= taken;

                        if (tile.currentResourceAmount <= 0)
                        {
                            tile.hasResource = false;
                            tile.type = TileType.Empty;

                            NotifyTileChanged(targetX, targetZ);
                        }
                        
                        return taken;
                    }
                }
            }
        }
        return 0;
    }

    //  notificação para o evento e alterar o pixel no mapa2D
    public void NotifyTileChanged(int x, int z)
    {
        OnTileChanged?.Invoke(x, z);
    }
}