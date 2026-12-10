using UnityEngine;
using System.Collections;   
using System.Collections.Generic;

public class RoadPlacer : MonoBehaviour
{
    public static RoadPlacer Instance;

    [Header("Prefabs de Estrada")]
    public GameObject roadStraightPrefab;
    public GameObject roadCornerPrefab;
    public GameObject roadTJunctionPrefab;
    public GameObject roadCrossroadPrefab;
    public GameObject roadDeadEndPrefab;

    public GridManager gridManager;

    void Awake()
    {
        Instance = this;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // API pública para construção de estradas
    // ─────────────────────────────────────────────────────────────────────────

    public void PlaceRoad(GridTile tile)
    {
        if (tile == null || !tile.buildable) return;

        if (tile.building != null)
        {
            if (tile.urbanType == UrbanType.Road)
            {
                CityBenchmark.CityPlacementAudit.RecordValidReplacement(
                    CityBenchmark.PlacementEntityKind.Road, tile.x, tile.z,
                    "RoadPlacer_PlaceRoad", "ReplacedExistingRoadVisual");
            }
            Destroy(tile.building);
            tile.building = null;
        }

        tile.urbanType = UrbanType.Road;
        tile.type = TileType.Road;
        tile.isOccupied = true;
        tile.hasRoad = true;

        var affectedTiles = new List<GridTile> { tile };
        int[] dx = { -1, 0, 1, 0 };
        int[] dz = { 0, -1, 0, 1 };
        for (int i = 0; i < 4; i++)
        {
            GridTile neighbor = gridManager.GetTile(tile.x + dx[i], tile.z + dz[i]);
            if (neighbor != null && neighbor.urbanType == UrbanType.Road)
                affectedTiles.Add(neighbor);
        }

        RefreshAndReconnect(affectedTiles);

        RoadSystem.OnRoadMapChanged?.Invoke();
    }

    public void RemoveRoad(GridTile tile)
    {
        if (tile == null || tile.urbanType != UrbanType.Road) return;
        
        var neighborToRefresh = new List<GridTile>();
        int[] dx = { -1, 0, 1, 0 };
        int[] dz = { 0, -1, 0, 1 };
        for (int i = 0; i < 4; i++)
        {
            GridTile neighbor = gridManager.GetTile(tile.x + dx[i], tile.z + dz[i]);
            if (neighbor != null && neighbor.urbanType == UrbanType.Road)
                neighborToRefresh.Add(neighbor);
        }

        //Remove os nós do próprio tile antes de apagá-lo (ele não entra no refresh, só some)
        var ownRoad = tile.building?.GetComponent<Road>();
        if (ownRoad != null)
            foreach (var node in ownRoad.nodes)
                RoadSystem.Instance.RemoveNode(node);

        if (tile.building != null)
        {
            Destroy(tile.building);
            tile.building = null;
        }
        CityBenchmark.CityPlacementAudit.RecordValidRemoval();

        tile.urbanType = UrbanType.None;
        tile.type = TileType.Empty;
        tile.isOccupied = false;
        tile.hasRoad = false;

        RefreshAndReconnect(neighborToRefresh);

        gridManager.NotifyTileChanged(tile.x, tile.z);
        RoadSystem.OnRoadMapChanged?.Invoke();
    }

    private void RefreshAndReconnect(List<GridTile> tilesToRefresh)
    {
        // 1. Remove todos os nós antigos ANTES de destruir qualquer visual
        foreach (var t in tilesToRefresh)
        {
            var oldRoad = t.building?.GetComponent<Road>();
            if (oldRoad != null)
                foreach (var node in oldRoad.nodes)
                    RoadSystem.Instance.RemoveNode(node);
        }

        // 2. Recria o visual (novo GameObject/Road/RoadNode) de cada tile afetado
        foreach (var t in tilesToRefresh)
            RefreshRoadVisual(t);

        // 3. Registra os nós novos
        foreach (var t in tilesToRefresh)
        {
            var road = t.building?.GetComponent<Road>();
            if (road != null)
                RoadSystem.Instance.RegisterRoad(road);
        }

        // 4. Reconecta cada tile — simétrico, todo mundo processado como "newRoad" na sua vez
        foreach (var t in tilesToRefresh)
        {
            var road = t.building?.GetComponent<Road>();
            if (road != null)
                RoadSystem.Instance.ConnectNewRoad(road);
        }
    }
    

    // ─────────────────────────────────────────────────────────────────────────
    // Bitmask
    // ─────────────────────────────────────────────────────────────────────────

    public void RefreshRoadVisual(GridTile tile)
    {   
        if (tile.building != null)
        {
            CityBenchmark.CityPlacementAudit.RecordValidReplacement(
                CityBenchmark.PlacementEntityKind.Road, tile.x, tile.z,
                "RoadPlacer_BitmaskRefresh", "UpdatedExistingRoadVisual");
            Destroy(tile.building);
            tile.building = null;
        }

        int mask = GetRoadBitmask(tile.x, tile.z);
        GetPrefabAndRotation(mask, out GameObject prefab, out float rotY);

        if (prefab != null)
        {
           tile.building = Instantiate(prefab, tile.worldPosition, Quaternion.Euler(0, rotY, 0), transform);
        } 
    }

    int GetRoadBitmask(int x, int z)
    {
        int mask = 0;
        if (IsRoad(x, z,  0,  1)) mask |= 8; // Norte
        if (IsRoad(x, z,  0, -1)) mask |= 4; // Sul
        if (IsRoad(x, z,  1,  0)) mask |= 2; // Leste
        if (IsRoad(x, z, -1,  0)) mask |= 1; // Oeste
        return mask;
    }

    public bool IsRoad(int x, int z, int dx, int dz)
    {
        GridTile t = gridManager.GetTile(x + dx, z + dz);
        return t != null && t.urbanType == UrbanType.Road;
    }

    void GetPrefabAndRotation(int mask, out GameObject prefab, out float rotY)
    {
        prefab = roadStraightPrefab;
        rotY   = 0f;

        switch (mask)
        {
            // 0 vizinhos
            case 0b0000: prefab = roadStraightPrefab;  rotY =   0f; break;

            // 1 vizinho — DeadEnd
            case 0b1000: prefab = roadDeadEndPrefab;   rotY =   0f; break;
            case 0b0100: prefab = roadDeadEndPrefab;   rotY = 180f; break;
            case 0b0010: prefab = roadDeadEndPrefab;   rotY =  90f; break;
            case 0b0001: prefab = roadDeadEndPrefab;   rotY = 270f; break;

            // 2 opostos — Straight
            case 0b1100: prefab = roadStraightPrefab;  rotY =   0f; break;
            case 0b0011: prefab = roadStraightPrefab;  rotY =  90f; break;

            // 2 perpendiculares — Corner
            case 0b1010: prefab = roadCornerPrefab;    rotY =   0f; break;
            case 0b1001: prefab = roadCornerPrefab;    rotY = 270f; break;
            case 0b0110: prefab = roadCornerPrefab;    rotY =  90f; break;
            case 0b0101: prefab = roadCornerPrefab;    rotY = 180f; break;

            // 3 vizinhos — TJunction
            case 0b1110: prefab = roadTJunctionPrefab; rotY =  90f; break;
            case 0b1101: prefab = roadTJunctionPrefab; rotY = 270f; break;
            case 0b1011: prefab = roadTJunctionPrefab; rotY =   0f; break;
            case 0b0111: prefab = roadTJunctionPrefab; rotY = 180f; break;

            // 4 vizinhos — Crossroad
            case 0b1111: prefab = roadCrossroadPrefab; rotY =   0f; break;

            default: prefab = roadStraightPrefab; rotY = 0f; break;
        }

        // Fallback se algum prefab não estiver atribuído no Inspector
        if (prefab == null) prefab = roadStraightPrefab;
    }
}