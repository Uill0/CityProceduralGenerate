using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace CityBenchmark
{
    public class CityBenchmarkRunner : MonoBehaviour
    {
        [Header("Configuração da Bateria")]
        public CityBenchmarkConfig config;
        public bool runOnStart = false;
        public bool disableSceneGeneratorsDuringRun = true;
        public bool centerCameraOnMap = true;
        public Camera benchmarkCamera;

        [Header("Último Resultado (Leitura)")]
        [SerializeField] private string lastJsonOutputPath;
        [SerializeField] private string lastHistoryOutputPath;
        [SerializeField] private BenchmarkSuiteReport lastReport;

        public bool IsRunning { get; private set; }
        public string LastJsonOutputPath => lastJsonOutputPath;
        public string LastHistoryOutputPath => lastHistoryOutputPath;
        public BenchmarkSuiteReport LastReport => lastReport;

        private readonly List<Behaviour> disabledSceneBehaviours = new List<Behaviour>();
        private Camera createdFallbackCamera;
        private bool savedCamState;
        private Camera savedCamRef;
        private Vector3 savedCamPos;
        private Quaternion savedCamRot;
        private float savedCamOrthoSize;

        void Start()
        {
            if (runOnStart)
                StartBenchmark();
        }

        [ContextMenu("Run Benchmark")]
        public void StartBenchmark()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[CityBenchmarkRunner] Execute em Play Mode para rodar a bateria.");
                return;
            }

            if (IsRunning)
            {
                Debug.LogWarning("[CityBenchmarkRunner] Uma bateria já está em execução.");
                return;
            }

            if (config == null)
            {
                Debug.LogError("[CityBenchmarkRunner] Atribua um CityBenchmarkConfig antes de executar.");
                return;
            }

            if (config.settlementPrefab == null)
            {
                Debug.LogError("[CityBenchmarkRunner] 'settlementPrefab' não está preenchido no CityBenchmarkConfig.");
                return;
            }

            StartCoroutine(RunBenchmarkCoroutine());
        }

        private IEnumerator RunBenchmarkCoroutine()
        {
            IsRunning = true;
            disabledSceneBehaviours.Clear();

            if (disableSceneGeneratorsDuringRun)
                DisableExistingSceneBehaviours();

            EnsureCameraExists();
            PositionCameraForBenchmark();

            var report = new BenchmarkSuiteReport
            {
                runLabel = string.IsNullOrEmpty(config.runLabel) ? "run" : config.runLabel,
                timestampUtc = DateTime.UtcNow.ToString("o"),
                unityVersion = Application.unityVersion,
                config = BuildConfigSnapshot(config)
            };

            int[] seedsToRun = (config.seeds != null && config.seeds.Length > 0)
                ? config.seeds
                : new[] { 101 };

            int runsPerSeed = Mathf.Max(1, config.determinismRunsPerSeed);

            foreach (int seed in seedsToRun)
            {
                var seedResult = new SeedBenchmarkResult
                {
                    seed = seed,
                    isDeterministic = true
                };

                DeterminismSnapshot baselineSnapshot = null;

                for (int runIdx = 0; runIdx < runsPerSeed; runIdx++)
                {
                    SingleRunReport singleRun = null;
                    yield return ExecuteSingleRunCoroutine(seed, runIdx, result => singleRun = result);

                    seedResult.runs.Add(singleRun);

                    if (runIdx == 0)
                    {
                        baselineSnapshot = singleRun.determinismSnapshot;
                    }
                    else
                    {
                        bool same = CityBenchmarkMetrics.CompareSnapshots(
                            baselineSnapshot,
                            singleRun.determinismSnapshot,
                            runIdx,
                            seedResult.determinismDiffs);

                        if (!same)
                            seedResult.isDeterministic = false;
                    }

                    // Aguarda 1 frame para garantir destruição completa do runRoot entre rodadas
                    yield return null;
                }

                report.seedResults.Add(seedResult);
            }

            report.seedDiversity = CityBenchmarkMetrics.MeasureSeedDiversity(report.seedResults);
            report.summary = BuildSummary(report);
            lastReport = report;

            lastJsonOutputPath = SaveReportAsJson(report);
            if (config.saveHistoryLog)
                lastHistoryOutputPath = AppendToHistoryLog(report, Path.GetFileName(lastJsonOutputPath));

            LogSuiteSummary(report, lastJsonOutputPath, lastHistoryOutputPath);

            CleanupFallbackCamera();
            RestoreSceneBehaviours();
            IsRunning = false;
        }

        private IEnumerator ExecuteSingleRunCoroutine(int seed, int runIndex, Action<SingleRunReport> onCompleted)
        {
            var timing = new GenerationTimingReport();
            var totalSw = Stopwatch.StartNew();
            var phaseSw = Stopwatch.StartNew();

            CityPlacementAudit.BeginSession();

            // 1. Cria hierarquia isolada desativada para configurar antes de Awake/Start
            var runRoot = new GameObject($"[CityBenchmark_Run_s{seed}_r{runIndex}]");
            runRoot.SetActive(false);

            var gridObj = new GameObject("GridManager");
            gridObj.transform.SetParent(runRoot.transform, false);
            gridObj.transform.position = Vector3.zero;
            var gridManager = gridObj.AddComponent<GridManager>();
            gridManager.tileSize = config.tileSize;

            var mapObj = new GameObject("MapManager");
            mapObj.transform.SetParent(runRoot.transform, false);
            var mapManager = mapObj.AddComponent<MapManager>();
            mapManager.groundMaterial = config.groundMaterial;
            mapManager.chunkWidth = config.chunkWidth;
            mapManager.chunkDepth = config.chunkDepth;
            mapManager.gridWidth = config.gridWidth;
            mapManager.gridDepth = config.gridDepth;
            mapManager.resourceTypes = config.resourceTypes ?? Array.Empty<ResourceDefinition>();
            mapManager.regionCount = config.regionCount;
            mapManager.biomeTypeCount = config.biomeTypeCount;
            mapManager.biomeSeed = config.syncBiomeSeedWithTestSeed ? seed : config.fixedBiomeSeed;
            mapManager.gridManager = gridManager;

            Camera cam = ResolveCamera();
            float worldW = config.chunkWidth * config.gridWidth * config.tileSize;
            float worldD = config.chunkDepth * config.gridDepth * config.tileSize;
            mapManager.cameraTransform = cam != null ? cam.transform : null;
            mapManager.viewDistance = Mathf.Max(worldW, worldD) * 2f;

            var roadSystemObj = new GameObject("RoadSystem");
            roadSystemObj.transform.SetParent(runRoot.transform, false);
            roadSystemObj.AddComponent<RoadSystem>();

            var roadPlacerObj = new GameObject("RoadPlacer");
            roadPlacerObj.transform.SetParent(runRoot.transform, false);
            var roadPlacer = roadPlacerObj.AddComponent<RoadPlacer>();
            roadPlacer.gridManager = gridManager;
            roadPlacer.roadStraightPrefab = config.roadStraightPrefab;
            roadPlacer.roadCornerPrefab = config.roadCornerPrefab;
            roadPlacer.roadTJunctionPrefab = config.roadTJunctionPrefab;
            roadPlacer.roadCrossroadPrefab = config.roadCrossroadPrefab;
            roadPlacer.roadDeadEndPrefab = config.roadDeadEndPrefab;

            var settlementMgrObj = new GameObject("SettlementManager");
            settlementMgrObj.transform.SetParent(runRoot.transform, false);
            settlementMgrObj.AddComponent<SettlementManager>();

            var cityGenObj = new GameObject("CityGenerate");
            cityGenObj.transform.SetParent(runRoot.transform, false);
            cityGenObj.SetActive(false);
            var cityGenerate = cityGenObj.AddComponent<CityGenerate>();
            cityGenerate.gridManager = gridManager;
            cityGenerate.settlementsParent = runRoot.transform;
            cityGenerate.settlementPrefab = config.settlementPrefab;
            cityGenerate.villageCount = config.villageCount;
            cityGenerate.minDistance = config.minDistance;

            runRoot.SetActive(true);
            yield return null;

            phaseSw.Stop();
            timing.mapAndGridMs = (float)phaseSw.Elapsed.TotalMilliseconds;

            // 2. Spawn das vilas e inicialização controlada
            phaseSw.Restart();
            UnityEngine.Random.InitState(seed);

            float prevTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            cityGenObj.SetActive(true);
            yield return null;
            Time.timeScale = prevTimeScale;

            var settlements = new List<Settlement>(runRoot.GetComponentsInChildren<Settlement>(true));
            var engines = new List<SettlementGrowthEngine>();

            foreach (Settlement s in settlements)
            {
                if (s == null) continue;
                var ctrl = s.GetComponent<SettlementController>();
                if (ctrl != null) ctrl.enabled = false;

                var engine = s.GetComponent<SettlementGrowthEngine>();
                if (engine != null)
                {
                    if (config.overrideGrowthRadius)
                        engine.growthRadius = config.growthRadiusOverride;

                    if (config.overrideLSystemRules && config.lSystemRulesOverride != null && config.lSystemRulesOverride.Count > 0)
                        engine.rules = new List<SettlementGrowthEngine.LSystemRule>(config.lSystemRulesOverride);

                    engines.Add(engine);
                }
            }

            // Aguarda 1 frame para SettlementGrowthEngine.Start() (axioma + tile inicial) executar
            yield return null;

            phaseSw.Stop();
            timing.settlementSpawnMs = (float)phaseSw.Elapsed.TotalMilliseconds;

            // 3. Execução controlada dos ticks do L-System
            float lSystemSumMs = 0f;
            float lSystemMaxMs = 0f;
            int ticks = Mathf.Max(1, config.maxInitialTicks);

            for (int t = 0; t < ticks; t++)
            {
                phaseSw.Restart();
                foreach (SettlementGrowthEngine engine in engines)
                {
                    if (engine == null) continue;
                    engine.EvolveLSystemPublic();
                    engine.DrawRoadsPublic();
                }
                phaseSw.Stop();

                float tickMs = (float)phaseSw.Elapsed.TotalMilliseconds;
                lSystemSumMs += tickMs;
                if (tickMs > lSystemMaxMs) lSystemMaxMs = tickMs;
            }

            timing.lSystemTotalMs = lSystemSumMs;
            timing.lSystemAvgTickMs = lSystemSumMs / ticks;
            timing.lSystemMaxTickMs = lSystemMaxMs;

            // 4. Preenchimento de quarteirões + instanciação de prédios 3D
            phaseSw.Restart();
            foreach (SettlementGrowthEngine engine in engines)
            {
                if (engine == null) continue;
                engine.FillBlocksPublic();
            }
            phaseSw.Stop();
            timing.fillBlocksAndBuildingsMs = (float)phaseSw.Elapsed.TotalMilliseconds;

            totalSw.Stop();
            timing.totalMs = (float)totalSw.Elapsed.TotalMilliseconds;

            CityPlacementAudit.EndSession();

            // Aguarda fim de frame para Destroy() de substituições visuais concluir antes de reconstruir a cena
            yield return null;

            // 5. Coleta e auditoria simples porém robusta
            PlacementAuditReport placementAudit = CityPlacementAudit.BuildReport();
            GridSummaryReport gridSummary = CityBenchmarkMetrics.CollectGridSummary(gridManager, settlements.Count);
            RoadContinuityReport roadContinuity = CityBenchmarkMetrics.MeasureRoadContinuity(gridManager, settlements);

            var sceneOccupants = CityBenchmarkMetrics.CollectSceneOccupants(gridManager, runRoot);
            ReconstructedOccupancyReport occupancyCheck = CityBenchmarkMetrics.MeasureReconstructedOccupancy(
                gridManager, sceneOccupants, placementAudit);
            GeometryCheckReport geometryCheck = CityBenchmarkMetrics.MeasureGeometry(
                sceneOccupants, config.checkGeometryBounds, config.geometryOverlapTolerance);
            DeterminismSnapshot snapshot = CityBenchmarkMetrics.ComputeDeterminismSnapshot(gridManager, settlements);

            List<string> failures = EvaluateRun(
                timing, gridSummary, roadContinuity, placementAudit, occupancyCheck, geometryCheck, out string verdict);

            var runReport = new SingleRunReport
            {
                runIndex = runIndex,
                passed = failures.Count == 0,
                verdict = verdict,
                failures = failures,
                timing = timing,
                gridSummary = gridSummary,
                roadContinuity = roadContinuity,
                placementAudit = placementAudit,
                occupancyCheck = occupancyCheck,
                geometryCheck = geometryCheck,
                determinismSnapshot = snapshot
            };

            // 6. Limpeza isolada do runRoot
            CityPlacementAudit.Clear();
            Destroy(runRoot);

            onCompleted?.Invoke(runReport);
        }

        private List<string> EvaluateRun(
            GenerationTimingReport timing,
            GridSummaryReport gridSummary,
            RoadContinuityReport roadContinuity,
            PlacementAuditReport placementAudit,
            ReconstructedOccupancyReport occupancyCheck,
            GeometryCheckReport geometryCheck,
            out string verdict)
        {
            var failures = new List<string>();

            if (timing.totalMs > config.maxGenerationTimeMs)
                failures.Add($"Tempo total {timing.totalMs:F1}ms > limite {config.maxGenerationTimeMs:F1}ms.");

            if (gridSummary.settlementCount <= 0)
                failures.Add("Nenhuma vila foi criada.");

            if (roadContinuity.totalRoadTiles <= 0)
                failures.Add("Nenhuma estrada foi gerada.");

            if (gridSummary.residentialTiles <= 0)
            {
                failures.Add("Nenhum edifício residencial foi gerado (mapa sem edifícios não pode ser aprovado).");
            }
            else if (config.minResidentialTilesPerSettlement > 0)
            {
                foreach (SettlementRoadStats stats in roadContinuity.perSettlement)
                {
                    if (stats.residentialTiles < config.minResidentialTilesPerSettlement)
                        failures.Add($"{stats.settlementName} gerou {stats.residentialTiles} edifício(s) < mínimo {config.minResidentialTilesPerSettlement}.");
                }
            }

            if (roadContinuity.totalRoadTiles > 0 && roadContinuity.minSettlementLargestComponentRatio < config.minRoadConnectivityRatio)
                failures.Add($"Continuidade viária por vila {roadContinuity.minSettlementLargestComponentRatio:P1} < mínimo {config.minRoadConnectivityRatio:P1}.");

            if (roadContinuity.missingVisualTiles > 0)
                failures.Add($"{roadContinuity.missingVisualTiles} tile(s) de estrada sem visual instanciado.");

            if (placementAudit.invalidAcceptanceCount > 0)
                failures.Add($"{placementAudit.invalidAcceptanceCount} aceitação(ões) inválida(s) no histórico de tentativas.");

            if (occupancyCheck.forbiddenConflicts > 0)
                failures.Add($"{occupancyCheck.forbiddenConflicts} conflito(s) proibido(s) na ocupação reconstruída.");

            if (occupancyCheck.missingSceneObjects > 0)
                failures.Add($"{occupancyCheck.missingSceneObjects} objeto(s) ausente(s) na cena em relação ao grid.");

            if (occupancyCheck.orphanSceneObjects > 0)
                failures.Add($"{occupancyCheck.orphanSceneObjects} objeto(s) órfão(s) na cena sem correspondência no grid.");

            if (occupancyCheck.stateDivergences > 0)
                failures.Add($"{occupancyCheck.stateDivergences} divergência(s) entre TileType, UrbanType, proprietário e cena.");

            if (geometryCheck.visualGeometryChecked && geometryCheck.prohibitedOverlaps > 0)
                failures.Add($"{geometryCheck.prohibitedOverlaps} sobreposição(ões) visual(is) proibida(s) entre modelos.");

            if (failures.Count == 0)
                verdict = "Approved";
            else if (gridSummary.residentialTiles <= 0)
                verdict = "Rejected: NoBuildings";
            else
                verdict = "Rejected";

            return failures;
        }

        private void DisableExistingSceneBehaviours()
        {
            DisableAllOfType<CityGenerate>();
            DisableAllOfType<MapManager>();
            DisableAllOfType<RoadPlacer>();
            DisableAllOfType<RoadSystem>();
            DisableAllOfType<SettlementManager>();
            DisableAllOfType<SettlementController>();
        }

        private void DisableAllOfType<T>() where T : Behaviour
        {
            foreach (T item in FindObjectsByType<T>(FindObjectsSortMode.None))
            {
                if (item != null && item.enabled)
                {
                    item.enabled = false;
                    disabledSceneBehaviours.Add(item);
                }
            }
        }

        private void RestoreSceneBehaviours()
        {
            foreach (Behaviour b in disabledSceneBehaviours)
            {
                if (b != null) b.enabled = true;
            }
            disabledSceneBehaviours.Clear();
        }

        private void EnsureCameraExists()
        {
            if (benchmarkCamera != null || Camera.main != null) return;

            var camObj = new GameObject("[CityBenchmark_FallbackCamera]");
            camObj.tag = "MainCamera";
            createdFallbackCamera = camObj.AddComponent<Camera>();
            float cx = config.chunkWidth * config.gridWidth * config.tileSize * 0.5f;
            float cz = config.chunkDepth * config.gridDepth * config.tileSize * 0.5f;
            camObj.transform.position = new Vector3(cx, 120f, cz);
            camObj.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }

        private Camera ResolveCamera()
        {
            if (benchmarkCamera != null) return benchmarkCamera;
            if (Camera.main != null) return Camera.main;
            return createdFallbackCamera;
        }

        private void PositionCameraForBenchmark()
        {
            if (!centerCameraOnMap) return;

            Camera cam = ResolveCamera();
            if (cam == null) return;

            if (cam != createdFallbackCamera && !savedCamState)
            {
                savedCamState = true;
                savedCamRef = cam;
                savedCamPos = cam.transform.position;
                savedCamRot = cam.transform.rotation;
                savedCamOrthoSize = cam.orthographicSize;
            }

            float worldW = config.chunkWidth * config.gridWidth * config.tileSize;
            float worldD = config.chunkDepth * config.gridDepth * config.tileSize;
            cam.transform.position = new Vector3(worldW * 0.5f, Mathf.Max(worldW, worldD), worldD * 0.5f);
            cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            if (cam.orthographic)
                cam.orthographicSize = Mathf.Max(worldW, worldD) * 0.55f;
        }

        private void CleanupFallbackCamera()
        {
            if (savedCamState && savedCamRef != null)
            {
                savedCamRef.transform.position = savedCamPos;
                savedCamRef.transform.rotation = savedCamRot;
                savedCamRef.orthographicSize = savedCamOrthoSize;
            }
            savedCamState = false;
            savedCamRef = null;

            if (createdFallbackCamera != null)
            {
                Destroy(createdFallbackCamera.gameObject);
                createdFallbackCamera = null;
            }
        }

        private ConfigSnapshot BuildConfigSnapshot(CityBenchmarkConfig c)
        {
            return new ConfigSnapshot
            {
                chunkWidth = c.chunkWidth,
                chunkDepth = c.chunkDepth,
                gridWidth = c.gridWidth,
                gridDepth = c.gridDepth,
                tileSize = c.tileSize,
                villageCount = c.villageCount,
                minDistance = c.minDistance,
                maxInitialTicks = c.maxInitialTicks,
                overrideGrowthRadius = c.overrideGrowthRadius,
                growthRadiusOverride = c.growthRadiusOverride,
                overrideLSystemRules = c.overrideLSystemRules,
                determinismRunsPerSeed = c.determinismRunsPerSeed,
                maxGenerationTimeMs = c.maxGenerationTimeMs,
                minRoadConnectivityRatio = c.minRoadConnectivityRatio,
                minResidentialTilesPerSettlement = c.minResidentialTilesPerSettlement,
                checkGeometryBounds = c.checkGeometryBounds,
                geometryOverlapTolerance = c.geometryOverlapTolerance
            };
        }

        private SuiteSummary BuildSummary(BenchmarkSuiteReport report)
        {
            var summary = new SuiteSummary
            {
                totalSeeds = report.seedResults.Count
            };

            float sumTime = 0f;
            float maxTime = 0f;
            float sumRoadRatio = 0f;
            float sumResidential = 0f;

            foreach (SeedBenchmarkResult seedRes in report.seedResults)
            {
                if (seedRes.isDeterministic) summary.deterministicSeedsPassed++;

                foreach (SingleRunReport run in seedRes.runs)
                {
                    summary.totalRuns++;
                    if (run.passed) summary.passedRuns++;

                    sumTime += run.timing.totalMs;
                    if (run.timing.totalMs > maxTime) maxTime = run.timing.totalMs;

                    sumRoadRatio += run.roadContinuity.avgSettlementLargestComponentRatio;
                    sumResidential += run.gridSummary.residentialTiles;

                    if (run.placementAudit != null)
                        summary.totalInvalidAcceptances += run.placementAudit.invalidAcceptanceCount;

                    if (run.occupancyCheck != null)
                    {
                        summary.totalOccupancyIssues +=
                            run.occupancyCheck.forbiddenConflicts +
                            run.occupancyCheck.missingSceneObjects +
                            run.occupancyCheck.orphanSceneObjects +
                            run.occupancyCheck.stateDivergences;
                    }

                    if (run.geometryCheck != null)
                        summary.totalProhibitedVisualOverlaps += run.geometryCheck.prohibitedOverlaps;
                }
            }

            if (summary.totalRuns > 0)
            {
                summary.avgTotalGenerationTimeMs = sumTime / summary.totalRuns;
                summary.maxTotalGenerationTimeMs = maxTime;
                summary.avgSettlementRoadConnectivityRatio = sumRoadRatio / summary.totalRuns;
                summary.avgResidentialTiles = sumResidential / summary.totalRuns;
            }

            return summary;
        }

        private string GetOutputDirectory()
        {
            string baseDir = config.outputLocation == JsonOutputLocation.PersistentDataPath
                ? Application.persistentDataPath
                : Directory.GetParent(Application.dataPath).FullName;

            string folder = string.IsNullOrEmpty(config.folderName) ? "BenchmarkResults" : config.folderName;
            string dirPath = Path.Combine(baseDir, folder);
            Directory.CreateDirectory(dirPath);
            return dirPath;
        }

        private string SaveReportAsJson(BenchmarkSuiteReport report)
        {
            string dirPath = GetOutputDirectory();
            string safeLabel = SanitizeFileName(report.runLabel);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string filePath = Path.Combine(dirPath, $"city_benchmark_{safeLabel}_{stamp}.json");

            string json = JsonUtility.ToJson(report, config.prettyPrintJson);
            File.WriteAllText(filePath, json);
            return filePath;
        }

        private string AppendToHistoryLog(BenchmarkSuiteReport report, string reportFileName)
        {
            string dirPath = GetOutputDirectory();
            string historyName = string.IsNullOrEmpty(config.historyFileName)
                ? "benchmark_history.json"
                : config.historyFileName;
            string historyPath = Path.Combine(dirPath, historyName);

            BenchmarkHistoryLog history = null;
            if (File.Exists(historyPath))
            {
                try
                {
                    history = JsonUtility.FromJson<BenchmarkHistoryLog>(File.ReadAllText(historyPath));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[CityBenchmark] Histórico existente ilegível; criando novo registro. Motivo: {ex.Message}");
                }
            }

            if (history == null)
                history = new BenchmarkHistoryLog();
            if (history.entries == null)
                history.entries = new List<BenchmarkHistoryEntry>();

            string geoScope = "LogicalGridOnly";
            if (report.seedResults.Count > 0 && report.seedResults[0].runs.Count > 0 && report.seedResults[0].runs[0].geometryCheck != null)
                geoScope = report.seedResults[0].runs[0].geometryCheck.geometryScope;

            SuiteSummary s = report.summary;
            bool overallPassed = s.totalRuns > 0 && s.passedRuns == s.totalRuns && s.deterministicSeedsPassed == s.totalSeeds;

            history.entries.Add(new BenchmarkHistoryEntry
            {
                runLabel = report.runLabel,
                timestampUtc = report.timestampUtc,
                reportFileName = reportFileName,
                overallPassed = overallPassed,
                totalSeeds = s.totalSeeds,
                totalRuns = s.totalRuns,
                deterministicSeedsPassed = s.deterministicSeedsPassed,
                passedRuns = s.passedRuns,
                cityVariesWithSeed = report.seedDiversity != null && report.seedDiversity.cityVariesWithSeed,
                uniqueCityLayouts = report.seedDiversity != null ? report.seedDiversity.uniqueCityLayouts : 0,
                avgTotalMs = s.avgTotalGenerationTimeMs,
                avgResidentialTiles = s.avgResidentialTiles,
                totalInvalidAcceptances = s.totalInvalidAcceptances,
                totalOccupancyIssues = s.totalOccupancyIssues,
                totalProhibitedVisualOverlaps = s.totalProhibitedVisualOverlaps,
                geometryScope = geoScope,
                summaryNote = report.seedDiversity != null ? report.seedDiversity.explanation : string.Empty
            });

            File.WriteAllText(historyPath, JsonUtility.ToJson(history, true));
            return historyPath;
        }

        private static string SanitizeFileName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "run";
            foreach (char c in Path.GetInvalidFileNameChars())
                raw = raw.Replace(c, '_');
            return raw;
        }

        private static void LogSuiteSummary(BenchmarkSuiteReport report, string jsonPath, string historyPath)
        {
            SuiteSummary s = report.summary;
            string diversityTag = report.seedDiversity != null && report.seedDiversity.cityVariesWithSeed
                ? $"Diversidade de seeds: {report.seedDiversity.uniqueCityLayouts}/{report.seedDiversity.seedsTested} layouts"
                : $"Diversidade de seeds: 1/{(report.seedDiversity != null ? report.seedDiversity.seedsTested : s.totalSeeds)} (seed não varia o traçado)";

            Debug.Log(
                $"[CityBenchmark] Concluído '{report.runLabel}': " +
                $"Seeds determinísticas {s.deterministicSeedsPassed}/{s.totalSeeds} | " +
                $"Runs aprovadas {s.passedRuns}/{s.totalRuns} | " +
                $"Tempo médio {s.avgTotalGenerationTimeMs:F1}ms | " +
                $"Prédios médios {s.avgResidentialTiles:F0} | " +
                $"Aceitações inválidas {s.totalInvalidAcceptances} | " +
                $"Problemas ocupação {s.totalOccupancyIssues} | " +
                $"Colisões visuais {s.totalProhibitedVisualOverlaps} | " +
                $"{diversityTag} | " +
                $"JSON: {jsonPath}" +
                (string.IsNullOrEmpty(historyPath) ? "" : $" | Histórico: {historyPath}"));
        }

        public static string BuildJsonComparison(string baselineJsonPath, string candidateJsonPath)
        {
            if (!File.Exists(baselineJsonPath) || !File.Exists(candidateJsonPath))
                return "Arquivo JSON não encontrado para comparação.";

            var baseReport = JsonUtility.FromJson<BenchmarkSuiteReport>(File.ReadAllText(baselineJsonPath));
            var candReport = JsonUtility.FromJson<BenchmarkSuiteReport>(File.ReadAllText(candidateJsonPath));

            if (baseReport?.summary == null || candReport?.summary == null)
                return "Falha ao desserializar um dos relatórios JSON.";

            SuiteSummary a = baseReport.summary;
            SuiteSummary b = candReport.summary;

            return
                $"=== Comparação CityBenchmark: '{baseReport.runLabel}' vs '{candReport.runLabel}' ===\n" +
                $"Determinismo (seeds):   {a.deterministicSeedsPassed}/{a.totalSeeds} -> {b.deterministicSeedsPassed}/{b.totalSeeds}\n" +
                $"Runs aprovadas:         {a.passedRuns}/{a.totalRuns} -> {b.passedRuns}/{b.totalRuns}\n" +
                $"Tempo médio (ms):       {a.avgTotalGenerationTimeMs:F2} -> {b.avgTotalGenerationTimeMs:F2} (Δ {b.avgTotalGenerationTimeMs - a.avgTotalGenerationTimeMs:+0.00;-0.00;0.00})\n" +
                $"Prédios médios:         {a.avgResidentialTiles:F1} -> {b.avgResidentialTiles:F1} (Δ {b.avgResidentialTiles - a.avgResidentialTiles:+0.0;-0.0;0.0})\n" +
                $"Aceitações inválidas:   {a.totalInvalidAcceptances} -> {b.totalInvalidAcceptances}\n" +
                $"Problemas ocupação:     {a.totalOccupancyIssues} -> {b.totalOccupancyIssues}\n" +
                $"Colisões visuais:       {a.totalProhibitedVisualOverlaps} -> {b.totalProhibitedVisualOverlaps}";
        }
    }
}
