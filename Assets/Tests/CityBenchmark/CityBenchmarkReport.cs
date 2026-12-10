using System;
using System.Collections.Generic;

namespace CityBenchmark
{
    [Serializable]
    public class BenchmarkSuiteReport
    {
        public string schemaVersion = "2.0";
        public string runLabel;
        public string timestampUtc;
        public string unityVersion;
        public ConfigSnapshot config;
        public SuiteSummary summary;
        public SeedDiversityReport seedDiversity;
        public List<SeedBenchmarkResult> seedResults = new List<SeedBenchmarkResult>();
    }

    [Serializable]
    public class ConfigSnapshot
    {
        public int chunkWidth;
        public int chunkDepth;
        public int gridWidth;
        public int gridDepth;
        public int tileSize;
        public int villageCount;
        public float minDistance;
        public int maxInitialTicks;
        public bool overrideGrowthRadius;
        public float growthRadiusOverride;
        public bool overrideLSystemRules;
        public int determinismRunsPerSeed;
        public float maxGenerationTimeMs;
        public float minRoadConnectivityRatio;
        public int minResidentialTilesPerSettlement;
        public bool checkGeometryBounds;
        public float geometryOverlapTolerance;
    }

    [Serializable]
    public class SuiteSummary
    {
        public int totalSeeds;
        public int totalRuns;
        public int deterministicSeedsPassed;
        public int passedRuns;
        public float avgTotalGenerationTimeMs;
        public float maxTotalGenerationTimeMs;
        public float avgSettlementRoadConnectivityRatio;
        public float avgResidentialTiles;
        public int totalInvalidAcceptances;
        public int totalOccupancyIssues;
        public int totalProhibitedVisualOverlaps;
    }

    [Serializable]
    public class SeedDiversityReport
    {
        public int seedsTested;
        public int uniqueCityLayouts;
        public int uniqueSettlementLayouts;
        public bool cityVariesWithSeed;
        public string explanation;
    }

    [Serializable]
    public class SeedBenchmarkResult
    {
        public int seed;
        public bool isDeterministic;
        public List<string> determinismDiffs = new List<string>();
        public List<SingleRunReport> runs = new List<SingleRunReport>();
    }

    [Serializable]
    public class SingleRunReport
    {
        public int runIndex;
        public bool passed;
        public string verdict;
        public List<string> failures = new List<string>();
        public GenerationTimingReport timing;
        public GridSummaryReport gridSummary;
        public RoadContinuityReport roadContinuity;
        public PlacementAuditReport placementAudit;
        public ReconstructedOccupancyReport occupancyCheck;
        public GeometryCheckReport geometryCheck;
        public DeterminismSnapshot determinismSnapshot;
    }

    [Serializable]
    public class GenerationTimingReport
    {
        public float mapAndGridMs;
        public float settlementSpawnMs;
        public float lSystemTotalMs;
        public float lSystemAvgTickMs;
        public float lSystemMaxTickMs;
        public float fillBlocksAndBuildingsMs;
        public float totalMs;
    }

    [Serializable]
    public class GridSummaryReport
    {
        public int mapWidth;
        public int mapDepth;
        public int totalTiles;
        public int roadTiles;
        public int residentialTiles;
        public int resourceTiles;
        public int emptyTiles;
        public int settlementCount;
    }

    [Serializable]
    public class RoadContinuityReport
    {
        public int totalRoadTiles;
        public int connectedComponents;
        public int largestComponentTiles;
        public float largestComponentRatio;
        public float minSettlementLargestComponentRatio;
        public float avgSettlementLargestComponentRatio;
        public int isolatedRoadTiles;
        public int deadEndTiles;
        public int degree2Tiles;
        public int tJunctionTiles;
        public int crossroadTiles;
        public int missingVisualTiles;
        public List<SettlementRoadStats> perSettlement = new List<SettlementRoadStats>();
    }

    [Serializable]
    public class SettlementRoadStats
    {
        public string settlementName;
        public int roadTiles;
        public int residentialTiles;
        public int connectedComponents;
        public int largestComponentTiles;
        public float largestComponentRatio;
    }

    [Serializable]
    public class CellCoord
    {
        public int x;
        public int z;
    }

    [Serializable]
    public class PlacementAttemptRecord
    {
        public int attemptId;
        public string kind;
        public CellCoord intendedCell;
        public CellCoord effectiveCell;
        public int examinedPositionsCount;
        public string previousOccupant;
        public string ruleApplied;
        public string decision;
        public string reason;
    }

    [Serializable]
    public class PlacementAuditReport
    {
        public string attemptUnit;
        public int totalRequests;
        public int totalPositionsExamined;
        public int settlementRequests;
        public int roadRequests;
        public int residentialRequests;
        public int acceptedCount;
        public int detouredCount;
        public int updatedExistingRoadCount;
        public int blockedCount;
        public int invalidAcceptanceCount;
        public int validReplacements;
        public int validRemovals;
        public List<PlacementAttemptRecord> anomalies = new List<PlacementAttemptRecord>();
    }

    [Serializable]
    public class ReconstructedOccupancyReport
    {
        public int sceneRoadObjects;
        public int sceneBuildingObjects;
        public int sceneResourceObjects;
        public int occupiedCellsCount;
        public int validReplacementsDiscounted;
        public int validRemovalsDiscounted;
        public int forbiddenConflicts;
        public int missingSceneObjects;
        public int orphanSceneObjects;
        public int stateDivergences;
        public List<string> anomalies = new List<string>();
    }

    [Serializable]
    public class GeometryCheckReport
    {
        public string geometryScope;
        public bool visualGeometryChecked;
        public int objectsInspected;
        public int objectsWithoutRenderer;
        public int acceptableRoadJunctionContacts;
        public int boundaryTouchesWithinTolerance;
        public int prohibitedOverlaps;
        public List<GeometryOverlapAnomaly> anomalies = new List<GeometryOverlapAnomaly>();
    }

    [Serializable]
    public class GeometryOverlapAnomaly
    {
        public string objectA;
        public string kindA;
        public CellCoord cellA;
        public string objectB;
        public string kindB;
        public CellCoord cellB;
        public float overlapX;
        public float overlapY;
        public float overlapZ;
    }

    [Serializable]
    public class DeterminismSnapshot
    {
        public string settlementLayoutHash;
        public string gridUrbanHash;
        public int settlementCount;
        public int roadTileCount;
        public int residentialTileCount;
        public int resourceTileCount;
    }

    [Serializable]
    public class BenchmarkHistoryLog
    {
        public string schemaVersion = "2.0";
        public List<BenchmarkHistoryEntry> entries = new List<BenchmarkHistoryEntry>();
    }

    [Serializable]
    public class BenchmarkHistoryEntry
    {
        public string runLabel;
        public string timestampUtc;
        public string reportFileName;
        public bool overallPassed;
        public int totalSeeds;
        public int totalRuns;
        public int deterministicSeedsPassed;
        public int passedRuns;
        public bool cityVariesWithSeed;
        public int uniqueCityLayouts;
        public float avgTotalMs;
        public float avgResidentialTiles;
        public int totalInvalidAcceptances;
        public int totalOccupancyIssues;
        public int totalProhibitedVisualOverlaps;
        public string geometryScope;
        public string summaryNote;
    }
}
