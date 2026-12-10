using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityBenchmark
{
    public enum PlacementEntityKind
    {
        Settlement,
        Road,
        Residential
    }

    public enum PlacementDecision
    {
        Accepted,
        Detoured,
        UpdatedExistingRoad,
        Blocked,
        InvalidAcceptance
    }

    /// <summary>
    /// Sessão leve de auditoria ativa apenas durante a execução de um run de benchmark.
    /// Unidade principal: pedido inicial de colocação (com contagem de posições examinadas na busca).
    /// </summary>
    public static class CityPlacementAudit
    {
        public static bool IsRecording { get; private set; }

        private static int nextAttemptId;
        private static readonly List<PlacementAttemptRecord> allRecords = new List<PlacementAttemptRecord>();
        private static readonly HashSet<GameObject> trackedBuildings = new HashSet<GameObject>();
        private static int totalPositionsExamined;
        private static int validReplacements;
        private static int validRemovals;

        public static void BeginSession()
        {
            IsRecording = true;
            nextAttemptId = 1;
            allRecords.Clear();
            trackedBuildings.Clear();
            totalPositionsExamined = 0;
            validReplacements = 0;
            validRemovals = 0;
        }

        public static void EndSession()
        {
            IsRecording = false;
        }

        public static void Clear()
        {
            IsRecording = false;
            nextAttemptId = 0;
            allRecords.Clear();
            trackedBuildings.Clear();
            totalPositionsExamined = 0;
            validReplacements = 0;
            validRemovals = 0;
        }

        public static void RecordPositionsExamined(int count = 1)
        {
            if (!IsRecording) return;
            totalPositionsExamined += Mathf.Max(0, count);
        }

        public static void RecordValidReplacement(PlacementEntityKind kind, int x, int z, string ruleApplied, string reason)
        {
            if (!IsRecording) return;
            validReplacements++;
            allRecords.Add(new PlacementAttemptRecord
            {
                attemptId = nextAttemptId++,
                kind = kind.ToString(),
                intendedCell = new CellCoord { x = x, z = z },
                effectiveCell = new CellCoord { x = x, z = z },
                examinedPositionsCount = 1,
                previousOccupant = kind == PlacementEntityKind.Road ? "Road" : "Residential",
                ruleApplied = ruleApplied,
                decision = kind == PlacementEntityKind.Road
                    ? PlacementDecision.UpdatedExistingRoad.ToString()
                    : PlacementDecision.Accepted.ToString(),
                reason = reason
            });
        }

        public static void RecordValidRemoval()
        {
            if (!IsRecording) return;
            validRemovals++;
        }

        public static void RegisterSpawnedBuilding(GameObject buildingObj)
        {
            if (!IsRecording || buildingObj == null) return;
            trackedBuildings.Add(buildingObj);
        }

        public static IReadOnlyCollection<GameObject> GetTrackedBuildings() => trackedBuildings;

        public static void RecordAttempt(
            PlacementEntityKind kind,
            int intendedX,
            int intendedZ,
            int effectiveX,
            int effectiveZ,
            int examinedCount,
            string previousOccupant,
            string ruleApplied,
            PlacementDecision decision,
            string reason)
        {
            if (!IsRecording) return;

            totalPositionsExamined += Mathf.Max(1, examinedCount);

            allRecords.Add(new PlacementAttemptRecord
            {
                attemptId = nextAttemptId++,
                kind = kind.ToString(),
                intendedCell = new CellCoord { x = intendedX, z = intendedZ },
                effectiveCell = new CellCoord { x = effectiveX, z = effectiveZ },
                examinedPositionsCount = Mathf.Max(1, examinedCount),
                previousOccupant = previousOccupant ?? "Unknown",
                ruleApplied = ruleApplied ?? string.Empty,
                decision = decision.ToString(),
                reason = reason ?? string.Empty
            });
        }

        public static string DescribeTileOccupant(GridTile tile)
        {
            if (tile == null) return "OutOfBounds";
            if (tile.hasResource) return "Resource";
            if (!tile.buildable) return "NonBuildable";
            if (tile.urbanType == UrbanType.Road) return "Road";
            if (tile.urbanType == UrbanType.Residential) return "Residential";
            if (tile.isOccupied) return $"Occupied({tile.type})";
            return "Empty";
        }

        public static PlacementAuditReport BuildReport(int maxAnomalies = 50)
        {
            var report = new PlacementAuditReport
            {
                attemptUnit = "InitialRequestWithSearchTrace",
                totalRequests = allRecords.Count,
                totalPositionsExamined = totalPositionsExamined,
                validReplacements = validReplacements,
                validRemovals = validRemovals
            };

            foreach (PlacementAttemptRecord rec in allRecords)
            {
                switch (rec.kind)
                {
                    case nameof(PlacementEntityKind.Settlement): report.settlementRequests++; break;
                    case nameof(PlacementEntityKind.Road): report.roadRequests++; break;
                    case nameof(PlacementEntityKind.Residential): report.residentialRequests++; break;
                }

                switch (rec.decision)
                {
                    case nameof(PlacementDecision.Accepted):
                        report.acceptedCount++;
                        break;
                    case nameof(PlacementDecision.Detoured):
                        report.detouredCount++;
                        break;
                    case nameof(PlacementDecision.UpdatedExistingRoad):
                        report.updatedExistingRoadCount++;
                        break;
                    case nameof(PlacementDecision.Blocked):
                        report.blockedCount++;
                        if (rec.kind == nameof(PlacementEntityKind.Settlement) && report.anomalies.Count < maxAnomalies)
                            report.anomalies.Add(rec);
                        break;
                    case nameof(PlacementDecision.InvalidAcceptance):
                        report.invalidAcceptanceCount++;
                        if (report.anomalies.Count < maxAnomalies)
                            report.anomalies.Add(rec);
                        break;
                }
            }

            return report;
        }
    }
}
