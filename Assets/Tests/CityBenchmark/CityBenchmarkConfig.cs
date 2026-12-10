using System.Collections.Generic;
using UnityEngine;

namespace CityBenchmark
{
    public enum JsonOutputLocation
    {
        ProjectRootFolder,
        PersistentDataPath
    }

    [CreateAssetMenu(fileName = "CityBenchmarkConfig", menuName = "City Benchmark/Test Config")]
    public class CityBenchmarkConfig : ScriptableObject
    {
        [Header("Identificação da Bateria")]
        public string runLabel = "baseline";

        [Header("Referências da Ferramenta")]
        public Material groundMaterial;
        public ResourceDefinition[] resourceTypes;
        public GameObject settlementPrefab;

        [Header("Prefabs de Estrada (RoadPlacer)")]
        public GameObject roadStraightPrefab;
        public GameObject roadCornerPrefab;
        public GameObject roadTJunctionPrefab;
        public GameObject roadCrossroadPrefab;
        public GameObject roadDeadEndPrefab;

        [Header("Seeds e Determinismo")]
        public int[] seeds = { 101, 202, 303 };
        [Min(1)] public int determinismRunsPerSeed = 2;
        public bool syncBiomeSeedWithTestSeed = true;
        public int fixedBiomeSeed = 0;

        [Header("Parâmetros do Mapa e Grid")]
        [Min(1)] public int chunkWidth = 30;
        [Min(1)] public int chunkDepth = 30;
        [Min(1)] public int gridWidth = 4;
        [Min(1)] public int gridDepth = 4;
        [Min(1)] public int tileSize = 1;
        [Min(1)] public int regionCount = 40;
        [Min(1)] public int biomeTypeCount = 3;

        [Header("Parâmetros de Assentamento (CityGenerate & L-System)")]
        [Min(1)] public int villageCount = 3;
        [Min(1f)] public float minDistance = 20f;
        [Min(1)] public int poissonAttempts = 20;
        [Min(1)] public int maxInitialTicks = 10;

        [Header("Overrides Opcionais do SettlementGrowthEngine")]
        public bool overrideGrowthRadius = false;
        [Min(1f)] public float growthRadiusOverride = 200f;
        public bool overrideLSystemRules = false;
        public List<SettlementGrowthEngine.LSystemRule> lSystemRulesOverride = new List<SettlementGrowthEngine.LSystemRule>();

        [Header("Critérios Simples e Robustos de Aprovação")]
        [Min(1f)] public float maxGenerationTimeMs = 2000f;
        [Range(0f, 1f)] public float minRoadConnectivityRatio = 0.90f;
        [Min(0)] public int minResidentialTilesPerSettlement = 1;
        public bool checkGeometryBounds = true;
        [Min(0f)] public float geometryOverlapTolerance = 0.02f;

        [Header("Campos Legados (Compatibilidade de Asset)")]
        [HideInInspector] public int maxDrawCalls = 300;
        [HideInInspector] public int maxBatches = 300;
        [HideInInspector] public long maxTriangles = 150000;
        [HideInInspector] public bool requireRouteGraphNodes = false;
        [HideInInspector] public float minRouteReachabilityRatio = 0.50f;

        [Header("Saída e Histórico JSON")]
        public JsonOutputLocation outputLocation = JsonOutputLocation.ProjectRootFolder;
        public string folderName = "BenchmarkResults";
        public bool prettyPrintJson = true;
        public bool saveHistoryLog = true;
        public string historyFileName = "benchmark_history.json";
    }
}
