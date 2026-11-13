using UnityEngine;
using System.Collections.Generic;

// ─────────────────────────────────────────────────────────────────────────────
// VillageSpawner
// Ele usa Poisson Disk Sampling para espalhar as vilas iniciais pelo mapa
// com uma distância mínima entre elas.
// ─────────────────────────────────────────────────────────────────────────────
public class CityGenerate : MonoBehaviour
{
    [Header("Referências")]
    public GridManager gridManager;

    [Header("Prefab da Cidade")]
    // Prefab que deve ter: Settlement + SettlementGrowthEngine + (opcional) TextMeshPro
    public GameObject settlementPrefab;

    [Header("Poisson Disk Config")]
    public int   villageCount   = 8;    // quantas vilas tentar spawnar
    public float minDistance    = 60f;  // distância mínima entre vilas (unidades Unity)
    public int   poissonAttempts = 30;  // tentativas antes de desistir de um ponto

    [Header("Nomes das Vilas")]
    public string[] villageNames = {
        "Arvore", "Pedra", "Rio", "Vale", "Monte",
        "Bruma", "Ferro", "Cedro", "Duna", "Pico"
    };

    void Start()
    {   
        if (gridManager.GetWidth() == 0)
        {
            Debug.LogError("[CityGenerate] GridManager não foi inicializado ainda!");
            return;
        }

        SpawnVillages();
    }

    void SpawnVillages()
    {   
        if (gridManager.GetWidth() == 0)
        {
            Debug.LogError("GridManager ainda não inicializado!");
            return;
        }

        float mapW = gridManager.GetWidth() * gridManager.tileSize;
        float mapD = gridManager.GetDepth() * gridManager.tileSize;
        Vector3 origin = gridManager.transform.position;

        List<Vector2> points = PoissonDisk(mapW, mapD, minDistance, poissonAttempts);

        // Limita ao número desejado
        int count = Mathf.Min(villageCount, points.Count);

        for (int i = 0; i < count; i++)
        {
            Vector3 worldPos = new Vector3( origin.x + points[i].x, 0f, origin.z + points[i].y);

            // Snapa para o grid
            worldPos = gridManager.SnapToGrid(worldPos);

            GameObject settlementObj = Instantiate(settlementPrefab, worldPos, Quaternion.identity);

            // Nomeia a vila
            string vName = i < villageNames.Length? "Vila " + villageNames[i] : $"Vila {i + 1}";
            settlementObj.name = vName;

            Settlement s = settlementObj.GetComponent<Settlement>();
            if (s != null) s.settlementName = vName;

            // Injeta o GridManager no motor de crescimento
            SettlementGrowthEngine engine = settlementObj.GetComponent<SettlementGrowthEngine>();
            if (engine != null)
            {
                engine.gridManager = gridManager;
                engine.settlement = s;
            } 
        }

        Debug.Log($"[VillageSpawner] {count} vilas spawnadas.");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Poisson Disk Sampling
    // Gera pontos espaçados com distância mínima garantida
    // ─────────────────────────────────────────────────────────────────────────
    List<Vector2> PoissonDisk(float width, float height, float minDist, int attempts)
    {
        var points = new List<Vector2>();
        var active = new List<Vector2>();

        // Ponto inicial aleatório
        Vector2 first = new Vector2(
            Random.Range(minDist, width  - minDist),
            Random.Range(minDist, height - minDist));

        points.Add(first);
        active.Add(first);

        while (active.Count > 0)
        {
            int idx    = Random.Range(0, active.Count);
            Vector2 origin = active[idx];
            bool found = false;

            for (int i = 0; i < attempts; i++)
            {
                float angle     = Random.Range(0f, Mathf.PI * 2f);
                float dist      = Random.Range(minDist, minDist * 2f);
                Vector2 candidate = origin + new Vector2(
                    Mathf.Cos(angle) * dist,
                    Mathf.Sin(angle) * dist);

                // Fora dos limites
                if (candidate.x < 0 || candidate.x > width  ||
                    candidate.y < 0 || candidate.y > height) continue;

                // Verifica distância para todos os pontos existentes
                bool tooClose = false;
                foreach (var p in points)
                {
                    if (Vector2.Distance(p, candidate) < minDist)
                    { tooClose = true; break; }
                }

                if (!tooClose)
                {
                    points.Add(candidate);
                    active.Add(candidate);
                    found = true;
                    break;
                }
            }

            if (!found) active.RemoveAt(idx);
        }

        return points;
    }
}