using UnityEngine;
using System.Collections.Generic;

public class SettlementGrowthEngine : MonoBehaviour
{
    [Header("Referências")]
    public GridManager gridManager;
    public Settlement  settlement;

    [Header("Prefabs de Edificação")]
    public GameObject[] residentialPrefabs;
    public GameObject[] innerBlockPrefabs;

    [Header("Configuração")]
    public float tickInterval = 15f;
    public float growthRadius = 40f;

    private const string Axiom = "F[+F][-F][++F][--F]";
    private string currentSentence;

    [Header("Regras L-System")]
    public List<LSystemRule> rules = new List<LSystemRule>();

    [System.Serializable]
    public class LSystemRule
    {
        public char     input;
        public string[] outputs;
    }

    void Start()
    {
        currentSentence = Axiom;
        GridTile origin = gridManager.GetTileAtWorldPos(transform.position);
        ClaimRoad(origin);
    }

    // L-SYSTEM

    void EvolveLSystem()
    {
        string next = "";
        foreach (char c in currentSentence)
        {
            bool replaced = false;
            foreach (var rule in rules)
            {
                if (c == rule.input)
                {
                    next += rule.outputs[Random.Range(0, rule.outputs.Length)];
                    replaced = true;
                    break;
                }
            }
            if (!replaced) next += c;
        }
        currentSentence = next;
    }

    void DrawRoads()
    {
        var stack = new Stack<(Vector2Int pos, Vector2Int dir)>();
        GridTile start = gridManager.GetTileAtWorldPos(transform.position);
        if (start == null) return;

        Vector2Int pos = new Vector2Int(start.x, start.z);
        Vector2Int dir = Vector2Int.up;

        foreach (char c in currentSentence)
        {
            switch (c)
            {
                case 'F':
            //  for (int i = 0; i < 4; i++) { pos += dir; TryClaimRoad(pos); } break;
                for (int i = 0; i < 4; i++) { if (!StepForwardWithDetour(ref pos, dir)); } break;
                case '+': dir = new Vector2Int( dir.y, -dir.x); break;
                case '-': dir = new Vector2Int(-dir.y,  dir.x); break;
                case '[': stack.Push((pos, dir)); break;
                case ']': if (stack.Count > 0) (pos, dir) = stack.Pop(); break;
            }
        }
    }

    bool TryClaimRoad(Vector2Int gridPos)
    {
        GridTile t = gridManager.GetTile(gridPos.x, gridPos.y);
        if (t == null || !t.buildable || t.hasResource) return false;

        if (t.urbanType == UrbanType.Road) return true;

        float dist = Vector3.Distance(t.worldPosition, transform.position);
        if (dist > growthRadius) return false;

        ClaimRoad(t);
        return true;
    }

    // CLAIM

    void ClaimRoad(GridTile tile)
    {
        if (tile == null) return;
        tile.ownerSettlement = settlement;
        
        // instanciação das roads para o placeRoad
        RoadPlacer.Instance.PlaceRoad(tile);    

        gridManager.NotifyTileChanged(tile.x, tile.z);

    }

    void ClaimResidential(GridTile tile)
    {
        if (tile.building != null) Destroy(tile.building);

        tile.urbanType       = UrbanType.Residential;
        tile.type            = TileType.Building;
        tile.isOccupied      = true;
        tile.ownerSettlement = settlement;

        gridManager.NotifyTileChanged(tile.x, tile.z);

        if (residentialPrefabs != null && residentialPrefabs.Length > 0)
        {
            GameObject prefab = residentialPrefabs[Random.Range(0, residentialPrefabs.Length)];
            //tile.building = Instantiate(prefab, tile.worldPosition, Quaternion.Euler(0, Random.Range(0, 4) * 90f, 0));
            tile.building = Instantiate(prefab, tile.worldPosition + Vector3.up, Quaternion.Euler(0,0,0));
        }
    }

    bool StepForwardWithDetour(ref Vector2Int pos, Vector2Int dir)
    {
        Vector2Int forward = pos + dir;
        if (TryClaimRoad(forward))
        {
            pos = forward;
            return true;
        }

        Vector2Int right = new Vector2Int(dir.y, -dir.x);
        Vector2Int left = new Vector2Int(-dir.y, dir.x);

        foreach (var side in new[] { right, left})
        {
            Vector2Int sidePos = pos + side;
            Vector2Int aroundPos = sidePos + dir;

            if (TryClaimRoad(sidePos) && TryClaimRoad(aroundPos))
            {
                pos = aroundPos;
                return true;
            }
        }

        return false;
    }

 
    // fill
    public void FillBlocks()
    {
        int w = gridManager.GetWidth();
        int d = gridManager.GetDepth();
        var visited = new bool[w, d];

        for (int x = 0; x < w; x++)
        for (int z = 0; z < d; z++)
        {
            if (visited[x, z]) continue;

            GridTile t = gridManager.GetTile(x, z);
            if (t == null || visited[x, z]) continue;
            if (t.urbanType != UrbanType.None || !t.buildable || t.hasResource) continue;

            var region = new List<GridTile>();
            var queue = new Queue<(int x, int z)>();
            queue.Enqueue((x, z));
            visited[x, z] = true;

            bool touchesEdgeOrOpenArea = false;

            int[] dx = { 1, -1, 0, 0};
            int[] dz = { 0, 0, 1, -1};

            while (queue.Count > 0)
            {
                var (cx, cz) = queue.Dequeue();
                GridTile current = gridManager.GetTile(cx, cz);
                region.Add(current);

                for (int i = 0; i < 4; i++)
                {
                    int nx = cx + dx[i];
                    int nz = cz + dz[i];

                    GridTile neighbor = gridManager.GetTile(nx, nz);

                    if (neighbor == null)
                    {
                        touchesEdgeOrOpenArea = true;
                        continue;
                    }

                    if (neighbor.urbanType == UrbanType.Road) continue;

                    if (neighbor.urbanType == UrbanType.None && !visited[nx, nz]
                        && neighbor.buildable && !neighbor.hasResource)
                    {
                        visited[nx, nz] = true;
                        queue.Enqueue((nx, nz));
                    }
                }
            }

            if (!touchesEdgeOrOpenArea)
            {
                foreach (var tile in region)
                    ClaimResidential(tile);
            }
        }
    }

    // HELPERS

    public bool HasOppositeRoads(int x, int z)
    {
        bool n = IsRoad(x, z,  0,  1);
        bool s = IsRoad(x, z,  0, -1);
        bool e = IsRoad(x, z,  1,  0);
        bool w = IsRoad(x, z, -1,  0);
        return (n && s) && (e && w);
    }

    bool IsRoad(int x, int z, int dx, int dz, int depth = 6)
    {
        for (int i = 1; i <= depth; i++)
        {
            GridTile t = gridManager.GetTile(x + dx * i, z + dz * i);
            if (t == null)                            return false;
            if (t.urbanType == UrbanType.Road)        return true;
            if (t.urbanType == UrbanType.Residential) continue;
        }
        return false;
    }

    bool IsCompletelySurroundedByBuildings(int x, int z)
    {
        int[] dx = {  0,  0, 1, -1, 1, -1,  1, -1 };
        int[] dz = {  1, -1, 0,  0, 1,  1, -1, -1 };
        foreach (var (ddx, ddz) in System.Linq.Enumerable.Zip(dx, dz, (a, b) => (a, b)))
        {
            GridTile t = gridManager.GetTile(x + ddx, z + ddz);
            if (t == null || t.urbanType != UrbanType.Residential) return false;
        }
        return true;
    }

    public int CountNearbyRoads(int x, int z)
    {
        int count = 0;
        if (RoadPlacer.Instance.IsRoad(x, z,  1,  0)) count++;
        if (RoadPlacer.Instance.IsRoad(x, z, -1,  0)) count++;
        if (RoadPlacer.Instance.IsRoad(x, z,  0,  1)) count++;
        if (RoadPlacer.Instance.IsRoad(x, z,  0, -1)) count++;
        return count;
    }

    public bool CheckIfCreatesDoubleRoad(int x, int z)
    {
        int diag = 0;
        if (RoadPlacer.Instance.IsRoad(x, z,  1,  1)) diag++;
        if (RoadPlacer.Instance.IsRoad(x, z, -1,  1)) diag++;
        if (RoadPlacer.Instance.IsRoad(x, z,  1, -1)) diag++;
        if (RoadPlacer.Instance.IsRoad(x, z, -1, -1)) diag++;
        return diag >= 1;
    }

    // WRAPPERS PÚBLICOS

    public void EvolveLSystemPublic()              => EvolveLSystem();
    public void DrawRoadsPublic()                  => DrawRoads();
    public void FillBlocksPublic()                 => FillBlocks();
    //public void UpgradeInnerBlocksPublic()         => UpgradeInnerBlocks();
    public void ClaimRoadPublic(GridTile t)        => ClaimRoad(t);
    public void ClaimResidentialPublic(GridTile t) => ClaimResidential(t);  

    public bool HasOppositeRoadsPublic(int x, int z)         => HasOppositeRoads(x, z);
    public bool CheckIfCreatesDoubleRoadPublic(int x, int z) => CheckIfCreatesDoubleRoad(x, z);
}