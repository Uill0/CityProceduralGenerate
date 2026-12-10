using UnityEngine;
using System.Collections.Generic;

// ─────────────────────────────────────────────────────────────────────────────
// CityGenerate
// Distribui as vilas de forma determinística e reproduzível dentro do grid,
// respeitando o tamanho do mapa e a quantidade explícita de vilas configurada.
// ─────────────────────────────────────────────────────────────────────────────
public class CityGenerate : MonoBehaviour
{
    [Header("Referências")]
    public GridManager gridManager;
    public Transform settlementsParent;

    [Header("Prefab da Cidade")]
    // Prefab que deve ter: Settlement + SettlementGrowthEngine + (opcional) TextMeshPro
    public GameObject settlementPrefab;

    [Header("Configuração Determinística de Vilas")]
    [Min(0)] public int villageCount = 3;
    [Min(0f)] public float minDistance = 20f;
    public bool spawnOnStart = true;
    [Tooltip("Seed base usada para gerar traçados reproduzíveis de estradas.")]
    public int roadSeed = 54321;

    [Header("Nomes das Vilas")]
    public string[] villageNames = {
        "Arvore", "Pedra", "Rio", "Vale", "Monte",
        "Bruma", "Ferro", "Cedro", "Duna", "Pico"
    };

    void Start()
    {
        if (!spawnOnStart) return;

        if (gridManager == null || gridManager.GetWidth() == 0)
        {
            Debug.LogError("[CityGenerate] GridManager não foi inicializado ainda!");
            return;
        }

        SpawnVillages();
    }

    public List<Settlement> SpawnVillages()
    {
        var spawned = new List<Settlement>();

        if (gridManager == null || gridManager.GetWidth() == 0)
        {
            Debug.LogError("[CityGenerate] GridManager ainda não inicializado!");
            return spawned;
        }

        if (settlementPrefab == null || villageCount <= 0)
            return spawned;

        float mapW = gridManager.GetWidth() * gridManager.tileSize;
        float mapD = gridManager.GetDepth() * gridManager.tileSize;
        Vector3 origin = gridManager.transform.position;
        Transform parentTransform = settlementsParent != null ? settlementsParent : transform;

        List<Vector2> points = GenerateDeterministicPositions(mapW, mapD, villageCount, minDistance, gridManager.tileSize);
        var usedTiles = new HashSet<Vector2Int>();

        for (int i = 0; i < points.Count; i++)
        {
            Vector3 rawWorldPos = new Vector3(origin.x + points[i].x, 0f, origin.z + points[i].y);
            Vector3 worldPos = gridManager.SnapToGrid(rawWorldPos);

            GridTile tile = ResolveValidTile(worldPos, usedTiles, out int examinedCount, out GridTile directTile);
            if (tile == null)
            {
                int intendedX = directTile != null ? directTile.x : Mathf.FloorToInt(worldPos.x / gridManager.tileSize);
                int intendedZ = directTile != null ? directTile.z : Mathf.FloorToInt(worldPos.z / gridManager.tileSize);
                CityBenchmark.CityPlacementAudit.RecordAttempt(
                    CityBenchmark.PlacementEntityKind.Settlement,
                    intendedX, intendedZ, -1, -1, examinedCount,
                    DescribeSettlementBlock(directTile, usedTiles),
                    "CityGenerate_SpiralFallback",
                    CityBenchmark.PlacementDecision.Blocked,
                    "NoValidTileFound");
                continue;
            }

            if (directTile != null && tile == directTile)
            {
                CityBenchmark.CityPlacementAudit.RecordAttempt(
                    CityBenchmark.PlacementEntityKind.Settlement,
                    directTile.x, directTile.z, tile.x, tile.z, examinedCount,
                    "Empty",
                    "CityGenerate_Grid",
                    CityBenchmark.PlacementDecision.Accepted,
                    "FreeTile");
            }
            else
            {
                int intendedX = directTile != null ? directTile.x : Mathf.FloorToInt(worldPos.x / gridManager.tileSize);
                int intendedZ = directTile != null ? directTile.z : Mathf.FloorToInt(worldPos.z / gridManager.tileSize);
                CityBenchmark.CityPlacementAudit.RecordAttempt(
                    CityBenchmark.PlacementEntityKind.Settlement,
                    intendedX, intendedZ, tile.x, tile.z, examinedCount,
                    DescribeSettlementBlock(directTile, usedTiles),
                    "CityGenerate_SpiralFallback",
                    CityBenchmark.PlacementDecision.Detoured,
                    "SpiralFallbackTile");
            }

            usedTiles.Add(new Vector2Int(tile.x, tile.z));
            worldPos = tile.worldPosition;

            GameObject settlementObj = Instantiate(settlementPrefab, worldPos, Quaternion.identity, parentTransform);

            string vName = (villageNames != null && i < villageNames.Length)
                ? "Vila " + villageNames[i]
                : $"Vila {i + 1}";
            settlementObj.name = vName;

            Settlement s = settlementObj.GetComponent<Settlement>();
            if (s != null)
            {
                s.settlementName = vName;
                s.spawner = this;
                spawned.Add(s);
            }

            SettlementGrowthEngine engine = settlementObj.GetComponent<SettlementGrowthEngine>();
            if (engine != null)
            {
                engine.gridManager = gridManager;
                engine.settlement = s;
                engine.SetRoadSeed(unchecked(roadSeed + i * 10007));
                if (s != null) s.growthEngine = engine;
            }
        }

        Debug.Log($"[CityGenerate] {spawned.Count} vilas spawnadas de forma determinística.");
        return spawned;
    }

    private GridTile ResolveValidTile(Vector3 snappedWorldPos, HashSet<Vector2Int> usedTiles, out int examinedCount, out GridTile direct)
    {
        examinedCount = 1;
        direct = gridManager.GetTileAtWorldPos(snappedWorldPos);
        if (IsValidSettlementTile(direct, usedTiles))
            return direct;

        int w = gridManager.GetWidth();
        int d = gridManager.GetDepth();
        int cx = direct != null ? direct.x : Mathf.Clamp(Mathf.FloorToInt(snappedWorldPos.x / gridManager.tileSize), 0, w - 1);
        int cz = direct != null ? direct.z : Mathf.Clamp(Mathf.FloorToInt(snappedWorldPos.z / gridManager.tileSize), 0, d - 1);

        int maxRadius = Mathf.Max(w, d);
        for (int r = 1; r <= maxRadius; r++)
        {
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dz) != r) continue;
                    examinedCount++;
                    GridTile candidate = gridManager.GetTile(cx + dx, cz + dz);
                    if (IsValidSettlementTile(candidate, usedTiles))
                        return candidate;
                }
            }
        }

        return null;
    }

    private static string DescribeSettlementBlock(GridTile tile, HashSet<Vector2Int> usedTiles)
    {
        if (tile == null) return "OutOfBounds";
        if (usedTiles.Contains(new Vector2Int(tile.x, tile.z))) return "AlreadyClaimedBySettlement";
        return CityBenchmark.CityPlacementAudit.DescribeTileOccupant(tile);
    }

    private static bool IsValidSettlementTile(GridTile tile, HashSet<Vector2Int> usedTiles)
    {
        return tile != null
            && tile.buildable
            && !tile.hasResource
            && !usedTiles.Contains(new Vector2Int(tile.x, tile.z));
    }

    /// <summary>
    /// Distribui exatamente <paramref name="count"/> pontos em uma grade determinística
    /// proporcional às dimensões do mapa, preservando margem das bordas.
    /// </summary>
    private static List<Vector2> GenerateDeterministicPositions(
        float width,
        float height,
        int count,
        float spacingHint,
        float tileSize)
    {
        var points = new List<Vector2>(count);
        if (count <= 0 || width <= 0f || height <= 0f)
            return points;

        if (count == 1)
        {
            points.Add(new Vector2(width * 0.5f, height * 0.5f));
            return points;
        }

        float aspect = width / Mathf.Max(1f, height);
        int cols = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(count * aspect)), 1, count);
        int rows = Mathf.CeilToInt((float)count / cols);

        float marginX = Mathf.Clamp(Mathf.Max(tileSize * 2f, spacingHint * 0.5f), 0f, width * 0.25f);
        float marginZ = Mathf.Clamp(Mathf.Max(tileSize * 2f, spacingHint * 0.5f), 0f, height * 0.25f);

        float usableW = Mathf.Max(tileSize, width - marginX * 2f);
        float usableH = Mathf.Max(tileSize, height - marginZ * 2f);

        for (int i = 0; i < count; i++)
        {
            int col = i % cols;
            int row = i / cols;

            // Centraliza a última linha se ela tiver menos vilas que 'cols'
            int itemsInRow = (row == rows - 1) ? (count - row * cols) : cols;

            float nx = (itemsInRow <= 1) ? 0.5f : (col + 0.5f) / itemsInRow;
            float nz = (rows <= 1) ? 0.5f : (row + 0.5f) / rows;

            float x = marginX + nx * usableW;
            float z = marginZ + nz * usableH;

            points.Add(new Vector2(x, z));
        }

        return points;
    }
}
