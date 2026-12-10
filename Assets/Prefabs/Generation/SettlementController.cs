using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(SettlementGrowthEngine))]
public class SettlementController : MonoBehaviour
{
    [Header("Fase 1")]
    public int   maxInitialTicks = 6;
    public float tickInterval    = 5f;

    [Header("Fase 2")]
    public float growthInterval      = 0.5f;
    public int   populationThreshold = 10;
    public int   chanceCross         = 15;

    [HideInInspector] public bool  phase2Ready = false;
    [HideInInspector] public float timer       = 0f;


    private SettlementGrowthEngine engine;
    private int  ticksDone    = 0;
    private float growthRadiusSq;

    private HashSet<Vector2Int> frontier = new HashSet<Vector2Int>();

    private List<Vector2Int> _frontierBuffer = new List<Vector2Int>();

    void Awake()
    {
        engine        = GetComponent<SettlementGrowthEngine>();
        growthRadiusSq = engine.growthRadius * engine.growthRadius;
    }

    void OnEnable()  => SettlementManager.Instance?.Register(this);
    void OnDisable() => SettlementManager.Instance?.Unregister(this);

    // Update só roda a Fase 1 — Fase 2 é controlada pelo SettlementManager
    void Update()
    {
        if (phase2Ready) return;

        timer += Time.deltaTime;
        if (timer < tickInterval) return;
        timer = 0f;

        engine.EvolveLSystemPublic();
        engine.DrawRoadsPublic();
        ticksDone++;

        if (ticksDone >= maxInitialTicks)
            EnterPhase2();
    }

    void EnterPhase2()
    {
        engine.FillBlocksPublic();
   //     engine.UpgradeInnerBlocksPublic();

        // phase2Ready = true;
        // timer       = 0f;

        // SeedFrontier();
        // Debug.Log($"[{gameObject.name}] Fase 2 — {frontier.Count} tiles na fronteira.");

        this.enabled = false;
    }

    void SeedFrontier()
    {
        frontier.Clear();

        int w = engine.gridManager.GetWidth();
        int d = engine.gridManager.GetDepth();

        for (int x = 0; x < w; x++)
        for (int z = 0; z < d; z++)
        {
            GridTile t = engine.gridManager.GetTile(x, z);
            if (t != null && t.urbanType == UrbanType.Road)
                AddNeighborsToFrontier(x, z);
        }
    }

    public bool ShouldGrowNow()
    {
        if (engine.settlement == null) return true;
        return engine.settlement.GetPopulation() >= populationThreshold;
    }

    public void GrowOneTile()
    {
        if (frontier.Count == 0)
        {
            Debug.Log($"[{gameObject.name}] Crescimento finalizado.");
            this.enabled = false;
            return;
        }

        // Copia para buffer para poder modificar o HashSet com segurança
        _frontierBuffer.Clear();
        _frontierBuffer.AddRange(frontier);

        // Pega próximo candidato de forma determinística
        _frontierBuffer.Sort((a, b) =>
        {
            int cmpX = a.x.CompareTo(b.x);
            return cmpX != 0 ? cmpX : a.y.CompareTo(b.y);
        });
        Vector2Int pos = _frontierBuffer[0];
        frontier.Remove(pos);

        GridTile chosen = engine.gridManager.GetTile(pos.x, pos.y);
        if (IsCandidateForExpansion(chosen))
        {
            PlaceTile(chosen);
            engine.FillBlocks();
        }

    }

    void PlaceTile(GridTile tile)
    {
        bool isInsideBlock     = engine.HasOppositeRoadsPublic(tile.x, tile.z);
        int  roadNeighbors     = engine.CountNearbyRoads(tile.x, tile.z);
        bool wouldDoubleRoad   = engine.CheckIfCreatesDoubleRoad(tile.x, tile.z);
        int  deterministicRoll = ((tile.x * 37 + tile.z * 17) & 0x7FFFFFFF) % 100;
        bool forceCross        = deterministicRoll < chanceCross;

        if (forceCross || (!isInsideBlock && roadNeighbors < 3 && !wouldDoubleRoad))
        {
            engine.ClaimRoadPublic(tile);
            AddNeighborsToFrontier(tile.x, tile.z);
        }
        else
        {
            engine.ClaimResidentialPublic(tile);
        }
    }

    void AddNeighborsToFrontier(int x, int z)
    {
        int[] dx = {  0,  0, 1, -1 };
        int[] dz = {  1, -1, 0,  0 };

        for (int i = 0; i < 4; i++)
        {
            GridTile neighbor = engine.gridManager.GetTile(x + dx[i], z + dz[i]);
            if (!IsCandidateForExpansion(neighbor)) continue;

            // sqrMagnitude evita sqrt — custo de float simples
            float distSq = (neighbor.worldPosition - transform.position).sqrMagnitude;
            if (distSq <= growthRadiusSq)
                frontier.Add(new Vector2Int(x + dx[i], z + dz[i]));
        }
    }

    bool IsCandidateForExpansion(GridTile t)
    {
        return t != null
            && t.buildable
            && !t.hasResource
            && t.urbanType == UrbanType.None;
    }
}