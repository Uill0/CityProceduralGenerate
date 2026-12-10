#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace CityBenchmark
{
    [CustomEditor(typeof(CityBenchmarkRunner))]
    public class CityBenchmarkRunnerEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var runner = (CityBenchmarkRunner)target;
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Controles do Benchmark", EditorStyles.boldLabel);

            using (new EditorGUI.DisabledScope(!Application.isPlaying || runner.IsRunning))
            {
                if (GUILayout.Button("Executar Bateria (Play Mode)", GUILayout.Height(30)))
                    runner.StartBenchmark();
            }

            if (!Application.isPlaying)
                EditorGUILayout.HelpBox("Entre em Play Mode para executar a bateria e capturar métricas de geração e Draw Calls.", MessageType.Info);

            if (GUILayout.Button("Preencher Config com Objetos da Cena Atual"))
                PopulateConfigFromScene(runner);

            if (GUILayout.Button("Comparar Dois Relatórios JSON..."))
                CompareTwoReports();

            if (!string.IsNullOrEmpty(runner.LastJsonOutputPath) && GUILayout.Button("Abrir Pasta do Último JSON"))
                EditorUtility.RevealInFinder(runner.LastJsonOutputPath);

            if (!string.IsNullOrEmpty(runner.LastHistoryOutputPath) && GUILayout.Button("Ver Resumo do Histórico"))
                LogHistorySummary(runner.LastHistoryOutputPath);
        }

        private static void PopulateConfigFromScene(CityBenchmarkRunner runner)
        {
            if (runner.config == null)
            {
                Debug.LogWarning("[CityBenchmark] Crie e atribua um CityBenchmarkConfig primeiro.");
                return;
            }

            CityBenchmarkConfig cfg = runner.config;
            Undo.RecordObject(cfg, "Populate CityBenchmarkConfig from Scene");

            var map = Object.FindFirstObjectByType<MapManager>();
            if (map != null)
            {
                cfg.groundMaterial = map.groundMaterial;
                cfg.resourceTypes = map.resourceTypes;
                cfg.chunkWidth = map.chunkWidth;
                cfg.chunkDepth = map.chunkDepth;
                cfg.gridWidth = map.gridWidth;
                cfg.gridDepth = map.gridDepth;
                cfg.regionCount = map.regionCount;
                cfg.biomeTypeCount = map.biomeTypeCount;
                cfg.fixedBiomeSeed = map.biomeSeed;
            }

            var grid = Object.FindFirstObjectByType<GridManager>();
            if (grid != null)
                cfg.tileSize = grid.tileSize;

            var cityGen = Object.FindFirstObjectByType<CityGenerate>();
            if (cityGen != null)
            {
                cfg.settlementPrefab = cityGen.settlementPrefab;
                cfg.villageCount = cityGen.villageCount;
                cfg.minDistance = cityGen.minDistance;
              //  cfg.poissonAttempts = cityGen.poissonAttempts;
            }

            var roadPlacer = Object.FindFirstObjectByType<RoadPlacer>();
            if (roadPlacer != null)
            {
                cfg.roadStraightPrefab = roadPlacer.roadStraightPrefab;
                cfg.roadCornerPrefab = roadPlacer.roadCornerPrefab;
                cfg.roadTJunctionPrefab = roadPlacer.roadTJunctionPrefab;
                cfg.roadCrossroadPrefab = roadPlacer.roadCrossroadPrefab;
                cfg.roadDeadEndPrefab = roadPlacer.roadDeadEndPrefab;
            }

            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
            Debug.Log("[CityBenchmark] CityBenchmarkConfig preenchido a partir da cena atual.");
        }

        private static void CompareTwoReports()
        {
            string basePath = EditorUtility.OpenFilePanel("Selecione o JSON Baseline", "", "json");
            if (string.IsNullOrEmpty(basePath)) return;

            string candPath = EditorUtility.OpenFilePanel("Selecione o JSON Novo para Comparar", "", "json");
            if (string.IsNullOrEmpty(candPath)) return;

            Debug.Log(CityBenchmarkRunner.BuildJsonComparison(basePath, candPath));
        }

        private static void LogHistorySummary(string historyPath)
        {
            if (!System.IO.File.Exists(historyPath))
            {
                Debug.LogWarning("[CityBenchmark] Arquivo de histórico ainda não encontrado.");
                return;
            }

            var history = JsonUtility.FromJson<BenchmarkHistoryLog>(System.IO.File.ReadAllText(historyPath));
            if (history?.entries == null || history.entries.Count == 0)
            {
                Debug.Log("[CityBenchmark] Histórico vazio.");
                return;
            }

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"=== Histórico CityBenchmark ({history.entries.Count} execuções) ===");
            foreach (BenchmarkHistoryEntry entry in history.entries)
            {
                sb.AppendLine(
                    $"- [{entry.timestampUtc}] '{entry.runLabel}' | Aprovado={entry.overallPassed} ({entry.passedRuns}/{entry.totalRuns}) | " +
                    $"Determinístico={entry.deterministicSeedsPassed}/{entry.totalSeeds} | SeedVariaCidade={entry.cityVariesWithSeed} | " +
                    $"Tempo={entry.avgTotalMs:F1}ms | Prédios={entry.avgResidentialTiles:F1} | " +
                    $"Inv={entry.totalInvalidAcceptances} | Ocup={entry.totalOccupancyIssues} | Geo={entry.totalProhibitedVisualOverlaps} ({entry.geometryScope})");
            }
            Debug.Log(sb.ToString());
        }
    }
}
#endif
