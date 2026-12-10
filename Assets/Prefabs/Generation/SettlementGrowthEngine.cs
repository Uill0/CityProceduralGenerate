using UnityEngine;
using System.Collections.Generic;
using System.Text;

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
    private int ruleStep;
    private bool originInitialized;
    private System.Random roadRng;

    [Header("Seed das Estradas")]
    public int roadSeed = 12345;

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
        InitializeOrigin();
    }

    public void InitializeOrigin()
    {
        if (originInitialized) return;
        originInitialized = true;

        currentSentence = Axiom;
        ruleStep = 0;
        roadRng = new System.Random(roadSeed);

        if (gridManager == null) return;
        GridTile origin = gridManager.GetTileAtWorldPos(transform.position);
        if (origin == null)
        {
            CityBenchmark.CityPlacementAudit.RecordAttempt(
                CityBenchmark.PlacementEntityKind.Road, -1, -1, -1, -1, 1,
                "OutOfBounds", "AxiomOrigin",
                CityBenchmark.PlacementDecision.Blocked, "OriginOutOfBounds");
            return;
        }

        string prev = CityBenchmark.CityPlacementAudit.DescribeTileOccupant(origin);
        bool validOrigin = origin.buildable && !origin.hasResource;
        bool alreadyRoad = origin.urbanType == UrbanType.Road;

        ClaimRoad(origin);

        if (!origin.buildable)
        {
            CityBenchmark.CityPlacementAudit.RecordAttempt(
                CityBenchmark.PlacementEntityKind.Road, origin.x, origin.z, -1, -1, 1,
                prev, "AxiomOrigin",
                CityBenchmark.PlacementDecision.Blocked, "OriginNonBuildable");
        }
        else if (!validOrigin)
        {
            CityBenchmark.CityPlacementAudit.RecordAttempt(
                CityBenchmark.PlacementEntityKind.Road, origin.x, origin.z, origin.x, origin.z, 1,
                prev, "AxiomOrigin",
                CityBenchmark.PlacementDecision.InvalidAcceptance, $"OriginPlacedOn_{prev}");
        }
        else
        {
            CityBenchmark.CityPlacementAudit.RecordAttempt(
                CityBenchmark.PlacementEntityKind.Road, origin.x, origin.z, origin.x, origin.z, 1,
                prev, "AxiomOrigin",
                alreadyRoad ? CityBenchmark.PlacementDecision.UpdatedExistingRoad : CityBenchmark.PlacementDecision.Accepted,
                alreadyRoad ? "ExistingRoadOrigin" : "OriginTile");
        }
    }

    // L-SYSTEM

    void EvolveLSystem()
    {
        if (string.IsNullOrEmpty(currentSentence))
            currentSentence = Axiom;

        var next = new StringBuilder(currentSentence.Length * 2);
        for (int i = 0; i < currentSentence.Length; i++)
        {
            char c = currentSentence[i];
            bool replaced = false;

            for (int r = 0; r < rules.Count; r++)
            {
                var rule = rules[r];
                if (c == rule.input && rule.outputs != null && rule.outputs.Length > 0)
                {
                    // Seleção determinística sem depender de UnityEngine.Random
                    next.Append(rule.outputs[roadRng.Next(rule.outputs.Length)]);
                    ruleStep++;
                    replaced = true;
                    break;
                }
            }

            if (!replaced) next.Append(c);
        }

        currentSentence = next.ToString();
    }

    public void SetRoadSeed(int seed)
    {
        roadSeed = seed;
        roadRng = new System.Random(roadSeed);
        ruleStep = 0;
    }

    void DrawRoads()
    {
        if (gridManager == null || string.IsNullOrEmpty(currentSentence)) return;

        var stack = new Stack<(Vector2Int pos, Vector2Int dir)>();
        GridTile start = gridManager.GetTileAtWorldPos(transform.position);
        if (start == null) return;

        Vector2Int pos = new Vector2Int(start.x, start.z);
        Vector2Int dir = Vector2Int.up;

        for (int i = 0; i < currentSentence.Length; i++)
        {
            char c = currentSentence[i];
            switch (c)
            {
                case 'F':
                    for (int step = 0; step < 4; step++)
                        StepForwardWithDetour(ref pos, dir);
                    break;
                case '+': dir = new Vector2Int( dir.y, -dir.x); break;
                case '-': dir = new Vector2Int(-dir.y,  dir.x); break;
                case '[': stack.Push((pos, dir)); break;
                case ']': if (stack.Count > 0) (pos, dir) = stack.Pop(); break;
            }
        }
    }

    bool TryClaimRoad(Vector2Int gridPos)
    {
        return TryClaimRoadInternal(gridPos, out _, out _, out _);
    }

    bool TryClaimRoadInternal(Vector2Int gridPos, out string failReason, out string previousOccupant, out bool wasExistingRoad)
    {
        failReason = string.Empty;
        wasExistingRoad = false;

        GridTile t = gridManager.GetTile(gridPos.x, gridPos.y);
        previousOccupant = CityBenchmark.CityPlacementAudit.DescribeTileOccupant(t);

        if (t == null)
        {
            failReason = "OutOfBounds";
            return false;
        }
        if (!t.buildable)
        {
            failReason = "BlockedByNonBuildable";
            return false;
        }
        if (t.hasResource)
        {
            failReason = "BlockedByResource";
            return false;
        }

        if (t.urbanType == UrbanType.Road)
        {
            wasExistingRoad = true;
            return true;
        }

        float dist = Vector3.Distance(t.worldPosition, transform.position);
        if (dist > growthRadius)
        {
            failReason = "OutOfGrowthRadius";
            return false;
        }

        ClaimRoad(t);
        return true;
    }

    // CLAIM

    void ClaimRoad(GridTile tile)
    {
        if (tile == null || RoadPlacer.Instance == null) return;
        tile.ownerSettlement = settlement;

        RoadPlacer.Instance.PlaceRoad(tile);

        gridManager.NotifyTileChanged(tile.x, tile.z);
    }

    void ClaimResidential(GridTile tile, Settlement owner = null)
    {
        if (tile == null) return;

        string prev = CityBenchmark.CityPlacementAudit.DescribeTileOccupant(tile);
        bool hadBuilding = tile.building != null;
        bool invalidTarget = !tile.buildable || tile.hasResource || tile.urbanType == UrbanType.Road;

        if (tile.building != null)
        {
            tile.building.SetActive(false);
            Destroy(tile.building);
            tile.building = null;
        }

        Settlement effectiveOwner = owner != null ? owner : settlement;

        tile.urbanType       = UrbanType.Residential;
        tile.type            = TileType.Building;
        tile.isOccupied      = true;
        tile.ownerSettlement = effectiveOwner;

        gridManager.NotifyTileChanged(tile.x, tile.z);

        if (residentialPrefabs != null && residentialPrefabs.Length > 0)
        {
            int index = ((tile.x * 31 + tile.z * 17) & 0x7FFFFFFF) % residentialPrefabs.Length;
            GameObject prefab = residentialPrefabs[index];
            Transform parentTransform = effectiveOwner != null
                ? effectiveOwner.transform
                : (gridManager != null ? gridManager.transform : transform);

            tile.building = Instantiate(prefab, tile.worldPosition + Vector3.up, Quaternion.identity, parentTransform);
            CityBenchmark.CityPlacementAudit.RegisterSpawnedBuilding(tile.building);
        }

        if (invalidTarget)
        {
            CityBenchmark.CityPlacementAudit.RecordAttempt(
                CityBenchmark.PlacementEntityKind.Residential, tile.x, tile.z, tile.x, tile.z, 1,
                prev, "FillBlocks",
                CityBenchmark.PlacementDecision.InvalidAcceptance, $"PlacedResidentialOn_{prev}");
        }
        else if (hadBuilding)
        {
            CityBenchmark.CityPlacementAudit.RecordValidReplacement(
                CityBenchmark.PlacementEntityKind.Residential, tile.x, tile.z,
                "FillBlocks", "ReplacedExistingBuilding");
        }
        else
        {
            CityBenchmark.CityPlacementAudit.RecordAttempt(
                CityBenchmark.PlacementEntityKind.Residential, tile.x, tile.z, tile.x, tile.z, 1,
                prev, "FillBlocks",
                CityBenchmark.PlacementDecision.Accepted, "ClosedBlockCell");
        }
    }

    bool StepForwardWithDetour(ref Vector2Int pos, Vector2Int dir)
    {
        Vector2Int forward = pos + dir;
        if (TryClaimRoadInternal(forward, out string failReason, out string prevOccupant, out bool wasExisting))
        {
            if (wasExisting)
            {
                CityBenchmark.CityPlacementAudit.RecordAttempt(
                    CityBenchmark.PlacementEntityKind.Road, forward.x, forward.y, forward.x, forward.y, 1,
                    prevOccupant, "LSystem_StepForward",
                    CityBenchmark.PlacementDecision.UpdatedExistingRoad, "ExistingRoadRevisited");
            }
            else if (prevOccupant == "Residential")
            {
                CityBenchmark.CityPlacementAudit.RecordAttempt(
                    CityBenchmark.PlacementEntityKind.Road, forward.x, forward.y, forward.x, forward.y, 1,
                    prevOccupant, "LSystem_StepForward",
                    CityBenchmark.PlacementDecision.InvalidAcceptance, "RoadOverwroteResidential");
            }
            else
            {
                CityBenchmark.CityPlacementAudit.RecordAttempt(
                    CityBenchmark.PlacementEntityKind.Road, forward.x, forward.y, forward.x, forward.y, 1,
                    prevOccupant, "LSystem_StepForward",
                    CityBenchmark.PlacementDecision.Accepted, "FreeTile");
            }

            pos = forward;
            return true;
        }

        Vector2Int right = new Vector2Int(dir.y, -dir.x);
        Vector2Int left = new Vector2Int(-dir.y, dir.x);
        Vector2Int[] sides = { right, left };
        string[] sideRules = { "LSystem_DetourRight", "LSystem_DetourLeft" };
        int examined = 1;

        for (int i = 0; i < sides.Length; i++)
        {
            Vector2Int sidePos = pos + sides[i];
            Vector2Int aroundPos = sidePos + dir;

            examined++;
            bool sideOk = TryClaimRoadInternal(sidePos, out _, out string sidePrev, out bool sideWasExisting);
            if (sideOk)
            {
                examined++;
                if (TryClaimRoadInternal(aroundPos, out _, out _, out _))
                {
                    CityBenchmark.CityPlacementAudit.RecordAttempt(
                        CityBenchmark.PlacementEntityKind.Road, forward.x, forward.y, aroundPos.x, aroundPos.y, examined,
                        prevOccupant, sideRules[i],
                        CityBenchmark.PlacementDecision.Detoured, $"Forward_{failReason}_DetourSucceeded");
                    pos = aroundPos;
                    return true;
                }

                if (!sideWasExisting)
                {
                    CityBenchmark.CityPlacementAudit.RecordAttempt(
                        CityBenchmark.PlacementEntityKind.Road, sidePos.x, sidePos.y, sidePos.x, sidePos.y, 1,
                        sidePrev, sideRules[i],
                        CityBenchmark.PlacementDecision.Accepted, "DetourSideClaimedBeforeAroundBlocked");
                }
            }
        }

        CityBenchmark.CityPlacementAudit.RecordAttempt(
            CityBenchmark.PlacementEntityKind.Road, forward.x, forward.y, -1, -1, examined,
            prevOccupant, "LSystem_DetourSearch",
            CityBenchmark.PlacementDecision.Blocked, $"ForwardAndDetoursBlocked_{failReason}");
        return false;
    }

 
    // fill
    public void FillBlocks()
    {
        if (gridManager == null) return;

        int w = gridManager.GetWidth();
        int d = gridManager.GetDepth();
        var visited = new bool[w, d];
        var borderRoadOwners = new Dictionary<Settlement, int>();

        int[] dx = { 1, -1, 0, 0 };
        int[] dz = { 0, 0, 1, -1 };

        for (int x = 0; x < w; x++)
        for (int z = 0; z < d; z++)
        {
            if (visited[x, z]) continue;

            GridTile t = gridManager.GetTile(x, z);
            if (t == null) continue;
            if (t.urbanType != UrbanType.None || !t.buildable || t.hasResource) continue;

            var region = new List<GridTile>();
            var queue = new Queue<(int x, int z)>();
            queue.Enqueue((x, z));
            visited[x, z] = true;
            borderRoadOwners.Clear();

            bool touchesEdgeOrOpenArea = false;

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

                    if (neighbor.urbanType == UrbanType.Road)
                    {
                        if (neighbor.ownerSettlement != null)
                        {
                            borderRoadOwners.TryGetValue(neighbor.ownerSettlement, out int count);
                            borderRoadOwners[neighbor.ownerSettlement] = count + 1;
                        }
                        continue;
                    }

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
                Settlement regionOwner = ResolveRegionOwner(borderRoadOwners);
                foreach (var tile in region)
                    ClaimResidential(tile, regionOwner);
            }
        }
    }

    private Settlement ResolveRegionOwner(Dictionary<Settlement, int> borderRoadOwners)
    {
        Settlement best = null;
        int bestCount = -1;

        foreach (var kvp in borderRoadOwners)
        {
            if (kvp.Key == null) continue;
            if (kvp.Value > bestCount ||
                (kvp.Value == bestCount && best != null &&
                 string.CompareOrdinal(kvp.Key.settlementName, best.settlementName) < 0))
            {
                best = kvp.Key;
                bestCount = kvp.Value;
            }
        }

        return best != null ? best : settlement;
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
