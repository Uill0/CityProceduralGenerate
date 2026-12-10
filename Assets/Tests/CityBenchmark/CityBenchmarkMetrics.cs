using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace CityBenchmark
{
    public static class CityBenchmarkMetrics
    {
        private static readonly int[] OrthoDx = { 0, 0, 1, -1 };
        private static readonly int[] OrthoDz = { 1, -1, 0, 0 };

        public struct SceneOccupant
        {
            public GameObject gameObject;
            public string kind;
            public int x;
            public int z;
        }

        public static GridSummaryReport CollectGridSummary(GridManager gridManager, int settlementCount)
        {
            var report = new GridSummaryReport
            {
                mapWidth = gridManager.GetWidth(),
                mapDepth = gridManager.GetDepth(),
                settlementCount = settlementCount
            };
            report.totalTiles = report.mapWidth * report.mapDepth;

            foreach (GridTile tile in gridManager.GetAllTiles())
            {
                if (tile == null) continue;
                if (tile.urbanType == UrbanType.Road) report.roadTiles++;
                else if (tile.urbanType == UrbanType.Residential) report.residentialTiles++;
                else if (tile.hasResource) report.resourceTiles++;
                else report.emptyTiles++;
            }

            return report;
        }

        public static RoadContinuityReport MeasureRoadContinuity(GridManager gridManager, List<Settlement> settlements)
        {
            var report = new RoadContinuityReport();
            var roadCoords = new HashSet<Vector2Int>();
            var roadBySettlement = new Dictionary<Settlement, HashSet<Vector2Int>>();
            var residentialBySettlement = new Dictionary<Settlement, int>();

            foreach (GridTile tile in gridManager.GetAllTiles())
            {
                if (tile == null) continue;

                if (tile.urbanType == UrbanType.Residential && tile.ownerSettlement != null)
                {
                    residentialBySettlement.TryGetValue(tile.ownerSettlement, out int count);
                    residentialBySettlement[tile.ownerSettlement] = count + 1;
                }

                if (tile.urbanType != UrbanType.Road) continue;

                var coord = new Vector2Int(tile.x, tile.z);
                roadCoords.Add(coord);
                report.totalRoadTiles++;

                if (tile.building == null)
                    report.missingVisualTiles++;

                if (tile.ownerSettlement != null)
                {
                    if (!roadBySettlement.TryGetValue(tile.ownerSettlement, out var set))
                    {
                        set = new HashSet<Vector2Int>();
                        roadBySettlement[tile.ownerSettlement] = set;
                    }
                    set.Add(coord);
                }

                int degree = CountRoadDegree(gridManager, tile.x, tile.z);
                switch (degree)
                {
                    case 0: report.isolatedRoadTiles++; break;
                    case 1: report.deadEndTiles++; break;
                    case 2: report.degree2Tiles++; break;
                    case 3: report.tJunctionTiles++; break;
                    case 4: report.crossroadTiles++; break;
                }
            }

            ComputeGridComponents(roadCoords, out int components, out int largest);
            report.connectedComponents = components;
            report.largestComponentTiles = largest;
            report.largestComponentRatio = report.totalRoadTiles > 0
                ? (float)largest / report.totalRoadTiles
                : 0f;

            float minRatio = float.MaxValue;
            float sumRatio = 0f;
            int activeSettlements = 0;

            foreach (Settlement s in settlements)
            {
                if (s == null) continue;

                roadBySettlement.TryGetValue(s, out var sCoords);
                residentialBySettlement.TryGetValue(s, out int sResCount);

                int sRoadCount = sCoords != null ? sCoords.Count : 0;
                int sComponents = 0;
                int sLargest = 0;
                if (sCoords != null && sCoords.Count > 0)
                    ComputeGridComponents(sCoords, out sComponents, out sLargest);

                float sRatio = sRoadCount > 0 ? (float)sLargest / sRoadCount : 0f;
                if (sRatio < minRatio) minRatio = sRatio;
                sumRatio += sRatio;
                activeSettlements++;

                report.perSettlement.Add(new SettlementRoadStats
                {
                    settlementName = s.settlementName,
                    roadTiles = sRoadCount,
                    residentialTiles = sResCount,
                    connectedComponents = sComponents,
                    largestComponentTiles = sLargest,
                    largestComponentRatio = sRatio
                });
            }

            report.minSettlementLargestComponentRatio = activeSettlements > 0 ? minRatio : 0f;
            report.avgSettlementLargestComponentRatio = activeSettlements > 0 ? sumRatio / activeSettlements : 0f;

            return report;
        }

        public static List<SceneOccupant> CollectSceneOccupants(GridManager gridManager, GameObject runRoot)
        {
            var occupants = new List<SceneOccupant>();
            var seenObjects = new HashSet<GameObject>();

            if (runRoot != null)
            {
                foreach (Road road in runRoot.GetComponentsInChildren<Road>(true))
                {
                    if (road == null || !road.gameObject.activeInHierarchy) continue;
                    if (!seenObjects.Add(road.gameObject)) continue;

                    GridTile tile = gridManager.GetTileAtWorldPos(road.transform.position);
                    int tx = tile != null ? tile.x : Mathf.FloorToInt(road.transform.position.x / gridManager.tileSize);
                    int tz = tile != null ? tile.z : Mathf.FloorToInt(road.transform.position.z / gridManager.tileSize);
                    occupants.Add(new SceneOccupant
                    {
                        gameObject = road.gameObject,
                        kind = "Road",
                        x = tx,
                        z = tz
                    });
                }

                foreach (ResourceChunk chunk in runRoot.GetComponentsInChildren<ResourceChunk>(true))
                {
                    if (chunk == null) continue;
                    for (int i = 0; i < chunk.transform.childCount; i++)
                    {
                        GameObject resObj = chunk.transform.GetChild(i).gameObject;
                        if (resObj == null || !resObj.activeInHierarchy || !seenObjects.Add(resObj)) continue;

                        GridTile tile = gridManager.GetTileAtWorldPos(resObj.transform.position);
                        int tx = tile != null ? tile.x : Mathf.FloorToInt(resObj.transform.position.x / gridManager.tileSize);
                        int tz = tile != null ? tile.z : Mathf.FloorToInt(resObj.transform.position.z / gridManager.tileSize);
                        occupants.Add(new SceneOccupant
                        {
                            gameObject = resObj,
                            kind = "Resource",
                            x = tx,
                            z = tz
                        });
                    }
                }
            }

            foreach (GameObject bObj in CityPlacementAudit.GetTrackedBuildings())
            {
                if (bObj == null || !bObj.activeInHierarchy || !seenObjects.Add(bObj)) continue;
                if (runRoot != null && !bObj.transform.IsChildOf(runRoot.transform)) continue;

                GridTile tile = gridManager.GetTileAtWorldPos(bObj.transform.position);
                int tx = tile != null ? tile.x : Mathf.FloorToInt(bObj.transform.position.x / gridManager.tileSize);
                int tz = tile != null ? tile.z : Mathf.FloorToInt(bObj.transform.position.z / gridManager.tileSize);
                occupants.Add(new SceneOccupant
                {
                    gameObject = bObj,
                    kind = "Residential",
                    x = tx,
                    z = tz
                });
            }

            // Captura qualquer building referenciado no GridTile que não tenha passado pelo hook
            foreach (GridTile tile in gridManager.GetAllTiles())
            {
                if (tile == null || tile.building == null || !tile.building.activeInHierarchy) continue;
                if (!seenObjects.Add(tile.building)) continue;

                string kind = tile.urbanType == UrbanType.Road ? "Road" : "Residential";
                occupants.Add(new SceneOccupant
                {
                    gameObject = tile.building,
                    kind = kind,
                    x = tile.x,
                    z = tile.z
                });
            }

            return occupants;
        }

        public static ReconstructedOccupancyReport MeasureReconstructedOccupancy(
            GridManager gridManager,
            List<SceneOccupant> sceneOccupants,
            PlacementAuditReport placementAudit,
            int maxAnomalies = 50)
        {
            var report = new ReconstructedOccupancyReport
            {
                validReplacementsDiscounted = placementAudit != null ? placementAudit.validReplacements : 0,
                validRemovalsDiscounted = placementAudit != null ? placementAudit.validRemovals : 0
            };

            var byCell = new Dictionary<Vector2Int, List<SceneOccupant>>();
            foreach (SceneOccupant occ in sceneOccupants)
            {
                switch (occ.kind)
                {
                    case "Road": report.sceneRoadObjects++; break;
                    case "Residential": report.sceneBuildingObjects++; break;
                    case "Resource": report.sceneResourceObjects++; break;
                }

                var key = new Vector2Int(occ.x, occ.z);
                if (!byCell.TryGetValue(key, out var list))
                {
                    list = new List<SceneOccupant>();
                    byCell[key] = list;
                }
                list.Add(occ);
            }

            report.occupiedCellsCount = byCell.Count;

            // 1. Conflitos proibidos (>1 objeto vivo na mesma célula) e órfãos
            foreach (var kvp in byCell)
            {
                Vector2Int cell = kvp.Key;
                List<SceneOccupant> list = kvp.Value;
                GridTile tile = gridManager.GetTile(cell.x, cell.y);

                if (list.Count > 1)
                {
                    report.forbiddenConflicts++;
                    if (report.anomalies.Count < maxAnomalies)
                        report.anomalies.Add($"Conflito em ({cell.x},{cell.y}): {list.Count} objetos ativos ({string.Join(", ", list.ConvertAll(o => o.kind))}).");
                }

                foreach (SceneOccupant occ in list)
                {
                    if (occ.kind == "Resource")
                    {
                        if (tile == null || !tile.hasResource)
                        {
                            report.orphanSceneObjects++;
                            if (report.anomalies.Count < maxAnomalies)
                                report.anomalies.Add($"Recurso órfão na cena em ({cell.x},{cell.y}) sem flag hasResource no GridTile.");
                        }
                        continue;
                    }

                    if (tile == null || tile.building != occ.gameObject)
                    {
                        report.orphanSceneObjects++;
                        if (report.anomalies.Count < maxAnomalies)
                            report.anomalies.Add($"Objeto {occ.kind} '{occ.gameObject.name}' em ({cell.x},{cell.y}) não corresponde a tile.building.");
                    }
                }
            }

            // 2. Objetos ausentes e divergências de estado no GridTile
            foreach (GridTile tile in gridManager.GetAllTiles())
            {
                if (tile == null) continue;
                var key = new Vector2Int(tile.x, tile.z);
                byCell.TryGetValue(key, out var cellOccupants);

                if (tile.hasResource && tile.urbanType != UrbanType.None)
                {
                    report.stateDivergences++;
                    if (report.anomalies.Count < maxAnomalies)
                        report.anomalies.Add($"Divergência em ({tile.x},{tile.z}): hasResource=true junto com urbanType={tile.urbanType}.");
                }

                if (tile.urbanType == UrbanType.Road)
                {
                    bool hasLiveRoad = cellOccupants != null && cellOccupants.Exists(o => o.kind == "Road");
                    if (tile.building == null || !hasLiveRoad)
                    {
                        report.missingSceneObjects++;
                        if (report.anomalies.Count < maxAnomalies)
                            report.anomalies.Add($"Objeto ausente em ({tile.x},{tile.z}): tile é Road mas sem objeto Road ativo.");
                    }

                    if (tile.type != TileType.Road || !tile.isOccupied || !tile.hasRoad || tile.ownerSettlement == null)
                    {
                        report.stateDivergences++;
                        if (report.anomalies.Count < maxAnomalies)
                            report.anomalies.Add($"Divergência Road em ({tile.x},{tile.z}): type={tile.type}, occupied={tile.isOccupied}, hasRoad={tile.hasRoad}, owner={(tile.ownerSettlement != null ? tile.ownerSettlement.settlementName : "null")}.");
                    }
                }
                else if (tile.urbanType == UrbanType.Residential)
                {
                    bool hasLiveBuilding = cellOccupants != null && cellOccupants.Exists(o => o.kind == "Residential");
                    if (tile.building == null || !hasLiveBuilding)
                    {
                        report.missingSceneObjects++;
                        if (report.anomalies.Count < maxAnomalies)
                            report.anomalies.Add($"Objeto ausente em ({tile.x},{tile.z}): tile é Residential mas sem prédio ativo.");
                    }

                    if (tile.type != TileType.Building || !tile.isOccupied || tile.hasRoad || tile.ownerSettlement == null)
                    {
                        report.stateDivergences++;
                        if (report.anomalies.Count < maxAnomalies)
                            report.anomalies.Add($"Divergência Residential em ({tile.x},{tile.z}): type={tile.type}, occupied={tile.isOccupied}, hasRoad={tile.hasRoad}, owner={(tile.ownerSettlement != null ? tile.ownerSettlement.settlementName : "null")}.");
                    }
                }
                else
                {
                    if (tile.type == TileType.Road || tile.type == TileType.Building || tile.isOccupied || tile.hasRoad || tile.building != null)
                    {
                        report.stateDivergences++;
                        if (report.anomalies.Count < maxAnomalies)
                            report.anomalies.Add($"Divergência UrbanType.None em ({tile.x},{tile.z}): type={tile.type}, occupied={tile.isOccupied}, hasRoad={tile.hasRoad}, building={(tile.building != null ? tile.building.name : "null")}.");
                    }
                }
            }

            return report;
        }

        private struct BoundsEntry
        {
            public int index;
            public string name;
            public string kind;
            public int x;
            public int z;
            public Bounds bounds;
        }

        public static GeometryCheckReport MeasureGeometry(
            List<SceneOccupant> sceneOccupants,
            bool checkGeometryBounds,
            float overlapTolerance,
            int maxAnomalies = 50)
        {
            var report = new GeometryCheckReport();

            if (!checkGeometryBounds)
            {
                report.geometryScope = "LogicalGridOnly";
                report.visualGeometryChecked = false;
                return report;
            }

            var entries = new List<BoundsEntry>(sceneOccupants.Count);
            var cellLookup = new Dictionary<Vector2Int, List<BoundsEntry>>();

            foreach (SceneOccupant occ in sceneOccupants)
            {
                if (occ.gameObject == null) continue;

                if (!TryComputeWorldBounds(occ.gameObject, out Bounds combinedBounds))
                {
                    report.objectsWithoutRenderer++;
                    continue;
                }

                var entry = new BoundsEntry
                {
                    index = entries.Count,
                    name = occ.gameObject.name,
                    kind = occ.kind,
                    x = occ.x,
                    z = occ.z,
                    bounds = combinedBounds
                };
                entries.Add(entry);

                var key = new Vector2Int(occ.x, occ.z);
                if (!cellLookup.TryGetValue(key, out var list))
                {
                    list = new List<BoundsEntry>();
                    cellLookup[key] = list;
                }
                list.Add(entry);
            }

            report.objectsInspected = entries.Count;
            if (entries.Count == 0)
            {
                report.geometryScope = "LogicalGridOnly";
                report.visualGeometryChecked = false;
                return report;
            }

            report.visualGeometryChecked = true;
            report.geometryScope = report.objectsWithoutRenderer > 0
                ? "PartialVisualBoundsAndLogicalGrid"
                : "VisualBoundsAndLogicalGrid";

            float tol = Mathf.Max(0f, overlapTolerance);

            for (int i = 0; i < entries.Count; i++)
            {
                BoundsEntry a = entries[i];

                for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    var neighborCell = new Vector2Int(a.x + dx, a.z + dz);
                    if (!cellLookup.TryGetValue(neighborCell, out var candidates)) continue;

                    for (int j = 0; j < candidates.Count; j++)
                    {
                        BoundsEntry b = candidates[j];
                        if (b.index <= a.index) continue;

                        float ox = Mathf.Min(a.bounds.max.x, b.bounds.max.x) - Mathf.Max(a.bounds.min.x, b.bounds.min.x);
                        float oy = Mathf.Min(a.bounds.max.y, b.bounds.max.y) - Mathf.Max(a.bounds.min.y, b.bounds.min.y);
                        float oz = Mathf.Min(a.bounds.max.z, b.bounds.max.z) - Mathf.Max(a.bounds.min.z, b.bounds.min.z);

                        if (ox <= 0f || oy <= 0f || oz <= 0f) continue;

                        bool isOrthoAdjacentRoads =
                            a.kind == "Road" && b.kind == "Road" &&
                            (Mathf.Abs(a.x - b.x) + Mathf.Abs(a.z - b.z) == 1);

                        if (isOrthoAdjacentRoads)
                        {
                            report.acceptableRoadJunctionContacts++;
                            continue;
                        }

                        if (ox <= tol || oy <= tol || oz <= tol)
                        {
                            report.boundaryTouchesWithinTolerance++;
                            continue;
                        }

                        report.prohibitedOverlaps++;
                        if (report.anomalies.Count < maxAnomalies)
                        {
                            report.anomalies.Add(new GeometryOverlapAnomaly
                            {
                                objectA = a.name,
                                kindA = a.kind,
                                cellA = new CellCoord { x = a.x, z = a.z },
                                objectB = b.name,
                                kindB = b.kind,
                                cellB = new CellCoord { x = b.x, z = b.z },
                                overlapX = ox,
                                overlapY = oy,
                                overlapZ = oz
                            });
                        }
                    }
                }
            }

            return report;
        }

        private static bool TryComputeWorldBounds(GameObject root, out Bounds combined)
        {
            combined = default;
            bool hasBounds = false;

            foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (mr == null || !mr.enabled) continue;
                if (!hasBounds)
                {
                    combined = mr.bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(mr.bounds);
                }
            }

            return hasBounds;
        }

        public static DeterminismSnapshot ComputeDeterminismSnapshot(GridManager gridManager, List<Settlement> settlements)
        {
            var sortedSettlements = new List<Settlement>(settlements);
            sortedSettlements.Sort((a, b) =>
            {
                if (a == null && b == null) return 0;
                if (a == null) return -1;
                if (b == null) return 1;
                int cmpX = a.transform.position.x.CompareTo(b.transform.position.x);
                return cmpX != 0 ? cmpX : a.transform.position.z.CompareTo(b.transform.position.z);
            });

            var sbSettlements = new StringBuilder();
            foreach (Settlement s in sortedSettlements)
            {
                if (s == null) continue;
                sbSettlements.Append(s.settlementName)
                    .Append('@')
                    .Append(Mathf.RoundToInt(s.transform.position.x * 100f))
                    .Append(',')
                    .Append(Mathf.RoundToInt(s.transform.position.z * 100f))
                    .Append(';');
            }

            var sbUrban = new StringBuilder();
            int roadCount = 0;
            int resCount = 0;
            int resourceCount = 0;

            int w = gridManager.GetWidth();
            int d = gridManager.GetDepth();
            for (int x = 0; x < w; x++)
            for (int z = 0; z < d; z++)
            {
                GridTile tile = gridManager.GetTile(x, z);
                if (tile == null) continue;

                if (tile.urbanType == UrbanType.Road) roadCount++;
                else if (tile.urbanType == UrbanType.Residential) resCount++;
                if (tile.hasResource) resourceCount++;

                sbUrban.Append((int)tile.urbanType)
                    .Append(':')
                    .Append((int)tile.type)
                    .Append(':')
                    .Append(tile.ownerSettlement != null ? tile.ownerSettlement.settlementName : "-")
                    .Append('|');
            }

            return new DeterminismSnapshot
            {
                settlementLayoutHash = Fnv1a64Hex(sbSettlements.ToString()),
                gridUrbanHash = Fnv1a64Hex(sbUrban.ToString()),
                settlementCount = sortedSettlements.Count,
                roadTileCount = roadCount,
                residentialTileCount = resCount,
                resourceTileCount = resourceCount
            };
        }

        public static bool CompareSnapshots(DeterminismSnapshot baseline, DeterminismSnapshot candidate, int runIndex, List<string> diffs)
        {
            bool match = true;

            if (baseline.settlementLayoutHash != candidate.settlementLayoutHash)
            {
                match = false;
                diffs.Add($"Run {runIndex}: layout de assentamentos divergiu ({baseline.settlementCount} vs {candidate.settlementCount} vilas).");
            }
            if (baseline.gridUrbanHash != candidate.gridUrbanHash)
            {
                match = false;
                diffs.Add($"Run {runIndex}: malha urbana divergiu (estradas {baseline.roadTileCount} vs {candidate.roadTileCount}, prédios {baseline.residentialTileCount} vs {candidate.residentialTileCount}).");
            }

            return match;
        }

        public static SeedDiversityReport MeasureSeedDiversity(List<SeedBenchmarkResult> seedResults)
        {
            var uniqueCityHashes = new HashSet<string>();
            var uniqueSettlementHashes = new HashSet<string>();
            int tested = 0;

            foreach (SeedBenchmarkResult sr in seedResults)
            {
                if (sr == null || sr.runs == null || sr.runs.Count == 0) continue;
                DeterminismSnapshot snap = sr.runs[0].determinismSnapshot;
                if (snap == null) continue;

                tested++;
                uniqueCityHashes.Add(snap.gridUrbanHash);
                uniqueSettlementHashes.Add(snap.settlementLayoutHash);
            }

            bool varies = tested > 1 && uniqueCityHashes.Count > 1;
            string explanation;
            if (tested <= 1)
            {
                explanation = "Apenas 1 seed foi executada; não é possível medir diversidade entre seeds.";
            }
            else if (!varies)
            {
                explanation = $"Todas as {tested} seeds produziram exatamente o mesmo traçado urbano (1 layout único). " +
                              "O L-System usa ruleStep sequencial e o posicionamento de vilas/casas é determinístico sem consumir seed.";
            }
            else
            {
                explanation = $"As {tested} seeds produziram {uniqueCityHashes.Count} traçados urbanos distintos.";
            }

            return new SeedDiversityReport
            {
                seedsTested = tested,
                uniqueCityLayouts = uniqueCityHashes.Count,
                uniqueSettlementLayouts = uniqueSettlementHashes.Count,
                cityVariesWithSeed = varies,
                explanation = explanation
            };
        }

        private static int CountRoadDegree(GridManager gridManager, int x, int z)
        {
            int degree = 0;
            for (int i = 0; i < 4; i++)
            {
                GridTile neighbor = gridManager.GetTile(x + OrthoDx[i], z + OrthoDz[i]);
                if (neighbor != null && neighbor.urbanType == UrbanType.Road)
                    degree++;
            }
            return degree;
        }

        private static void ComputeGridComponents(HashSet<Vector2Int> coords, out int components, out int largest)
        {
            components = 0;
            largest = 0;
            if (coords == null || coords.Count == 0) return;

            var visited = new HashSet<Vector2Int>();
            var queue = new Queue<Vector2Int>();

            foreach (Vector2Int start in coords)
            {
                if (visited.Contains(start)) continue;

                components++;
                int size = 0;
                visited.Add(start);
                queue.Enqueue(start);

                while (queue.Count > 0)
                {
                    Vector2Int cur = queue.Dequeue();
                    size++;

                    for (int i = 0; i < 4; i++)
                    {
                        var next = new Vector2Int(cur.x + OrthoDx[i], cur.y + OrthoDz[i]);
                        if (coords.Contains(next) && visited.Add(next))
                            queue.Enqueue(next);
                    }
                }

                if (size > largest) largest = size;
            }
        }

        private static string Fnv1a64Hex(string input)
        {
            const ulong offsetBasis = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;

            ulong hash = offsetBasis;
            for (int i = 0; i < input.Length; i++)
            {
                hash ^= input[i];
                hash *= prime;
            }
            return hash.ToString("X16");
        }
    }
}
