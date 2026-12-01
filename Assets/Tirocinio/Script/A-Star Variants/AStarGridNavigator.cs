using System.Collections.Generic;
using UnityEngine;
using Aoiti.Pathfinding;

namespace StarterAssets
{
    public class AStarGridNavigator : MonoBehaviour
    {
        [Header("Collisioni (Layer Ambient)")]
        [Tooltip("Layer degli ostacoli da evitare (es. Ambient)")]
        public LayerMask obstacleLayer;
        [Tooltip("Raggio di ingombro del personaggio per evitare compenetrazioni")]
        public float agentRadius = 0.32f;
        [Tooltip("Altezza del personaggio per il controllo verticale")]
        public float agentHeight = 1.75f;
        [Tooltip("Solleva il controllo dal pavimento per evitare falsi contatti")]
        public float groundClearance = 0.15f;

        [Header("Impostazioni Griglia A*")]
        [Tooltip("Dimensione di ogni cella della griglia in metri (più bassa = più precisa)")]
        public float cellSize = 0.3f;
        [Tooltip("Numero massimo di iterazioni di Aoiti Pathfinder prima di fermarsi")]
        public int calculatorPatience = 3000;
        [Tooltip("Raggio massimo (in celle) per cercare un punto libero se la meta è dentro un ostacolo")]
        public int maxNearestSearchRadius = 15;
        [Tooltip("Elimina i nodi intermedi inutili per una camminata più naturale")]
        public bool smoothPath = true;

        [Header("Debug")]
        public bool drawGizmos = true;

        private Pathfinder<Vector2Int> _pathfinder;
        private readonly Dictionary<Vector2Int, bool> _walkableCache = new Dictionary<Vector2Int, bool>();
        private readonly List<Vector3> _lastDebugPath = new List<Vector3>();

        private Vector3 _gridOrigin;
        private float _pathY;
        private Vector2Int _startCell;
        private Vector2Int _goalCell;
        private bool _trackClosestExplored;
        private Vector2Int _closestExploredCell;
        private float _closestExploredDistSq;

        private static readonly Vector2Int[] Directions =
        {
            new Vector2Int( 1,  0),
            new Vector2Int(-1,  0),
            new Vector2Int( 0,  1),
            new Vector2Int( 0, -1),
            new Vector2Int( 1,  1),
            new Vector2Int( 1, -1),
            new Vector2Int(-1,  1),
            new Vector2Int(-1, -1)
        };

        private void Reset()
        {
            EnsureAmbientLayerDefault();
        }

        private void Awake()
        {
            EnsureAmbientLayerDefault();
            _pathfinder = new Pathfinder<Vector2Int>(HeuristicDistance, GetNeighbourNodes, calculatorPatience);
        }

        private void EnsureAmbientLayerDefault()
        {
            if (obstacleLayer.value == 0)
            {
                int ambientMask = LayerMask.GetMask("Ambient");
                if (ambientMask != 0)
                {
                    obstacleLayer = ambientMask;
                }
                else
                {
                    Debug.LogWarning("[AStarGridNavigator] Layer 'Ambient' non trovato: impostalo manualmente nell'Inspector.");
                }
            }
        }

        /// <summary>
        /// Calcola un percorso A* libero da ostacoli sul layer Ambient.
        /// Se la meta è bloccata o irraggiungibile, calcola il percorso verso il punto libero più vicino.
        /// </summary>
        public bool CalculatePath(Vector3 startWorld, Vector3 targetWorld, out List<Vector3> worldPath, out bool reachedExactTarget)
        {
            worldPath = new List<Vector3>();
            reachedExactTarget = false;
            _lastDebugPath.Clear();

            if (_pathfinder == null)
            {
                _pathfinder = new Pathfinder<Vector2Int>(HeuristicDistance, GetNeighbourNodes, calculatorPatience);
            }

            float stepSize = Mathf.Max(cellSize, 0.1f);
            _pathY = targetWorld.y;

            Vector3 flatStart = new Vector3(startWorld.x, _pathY, startWorld.z);
            Vector3 flatTarget = new Vector3(targetWorld.x, _pathY, targetWorld.z);

            // Fast-path: se la destinazione è libera e il tragitto diretto non ha ostacoli, evita la ricerca A*
            if (IsPointWalkable(flatTarget) && IsSegmentClear(flatStart, flatTarget))
            {
                worldPath.Add(flatTarget);
                reachedExactTarget = true;
                CacheDebugPath(flatStart, worldPath);
                return true;
            }

            // Ancora la griglia alla posizione attuale del player: startCell è sempre (0, 0)
            _gridOrigin = flatStart;
            _startCell = Vector2Int.zero;
            _walkableCache.Clear();

            Vector2Int rawGoalCell = WorldToGrid(flatTarget, stepSize);
            bool exactGoalWalkable = IsPointWalkable(flatTarget);

            // Se la cella target è dentro un ostacolo (es. click su un tavolo), cerca la cella libera più vicina
            if (!IsCellWalkable(rawGoalCell))
            {
                if (!TryFindNearestWalkableCell(rawGoalCell, flatTarget, stepSize, out _goalCell))
                {
                    return false;
                }
                exactGoalWalkable = false;
            }
            else
            {
                _goalCell = rawGoalCell;
            }

            if (_goalCell == _startCell)
            {
                if (exactGoalWalkable)
                {
                    worldPath.Add(flatTarget);
                    reachedExactTarget = true;
                    CacheDebugPath(flatStart, worldPath);
                    return true;
                }
                return false;
            }

            // Traccia il nodo esplorato più vicino alla meta nel caso il percorso completo fallisca
            _trackClosestExplored = true;
            _closestExploredCell = _startCell;
            _closestExploredDistSq = (_goalCell - _startCell).sqrMagnitude;

            bool found = _pathfinder.GenerateAstarPath(_startCell, _goalCell, out List<Vector2Int> gridPath);
            _trackClosestExplored = false;

            // Fallback: se la meta era chiusa dietro un ostacolo, calcola il percorso verso il punto raggiungibile più vicino
            if (!found || gridPath == null || gridPath.Count == 0)
            {
                exactGoalWalkable = false;
                if (_closestExploredCell == _startCell)
                {
                    return false;
                }

                found = _pathfinder.GenerateAstarPath(_startCell, _closestExploredCell, out gridPath);
                if (!found || gridPath == null || gridPath.Count == 0)
                {
                    return false;
                }
            }

            // Converte le celle della griglia in coordinate World
            for (int i = 0; i < gridPath.Count; i++)
            {
                Vector3 wp = GridToWorld(gridPath[i], stepSize);
                if (i == 0 && (wp - flatStart).sqrMagnitude < 0.01f) continue;
                worldPath.Add(wp);
            }

            // Sostituisce l'ultimo waypoint con la posizione esatta del target se è direttamente raggiungibile
            if (exactGoalWalkable && worldPath.Count > 0)
            {
                Vector3 prevPoint = worldPath.Count >= 2 ? worldPath[worldPath.Count - 2] : flatStart;
                if (IsSegmentClear(prevPoint, flatTarget))
                {
                    worldPath[worldPath.Count - 1] = flatTarget;
                    reachedExactTarget = true;
                }
            }

            if (worldPath.Count == 0)
            {
                return false;
            }

            if (smoothPath && worldPath.Count > 1)
            {
                worldPath = SmoothWorldPath(flatStart, worldPath);
            }

            CacheDebugPath(flatStart, worldPath);
            return true;
        }

        private float HeuristicDistance(Vector2Int a, Vector2Int b)
        {
            return Vector2Int.Distance(a, b);
        }

        private Dictionary<Vector2Int, float> GetNeighbourNodes(Vector2Int current)
        {
            var neighbours = new Dictionary<Vector2Int, float>(8);
            float stepSize = Mathf.Max(cellSize, 0.1f);

            if (_trackClosestExplored)
            {
                float distSq = (_goalCell - current).sqrMagnitude;
                if (distSq < _closestExploredDistSq)
                {
                    _closestExploredDistSq = distSq;
                    _closestExploredCell = current;
                }
            }

            Vector3 currentWorld = GridToWorld(current, stepSize);
            bool isStart = (current == _startCell);

            foreach (Vector2Int dir in Directions)
            {
                Vector2Int next = current + dir;
                if (!IsCellWalkable(next)) continue;

                bool isDiagonal = (dir.x != 0 && dir.y != 0);

                // Evita il taglio degli spigoli in diagonale attraverso tavoli o mura
                if (isDiagonal && !isStart)
                {
                    if (!IsCellWalkable(new Vector2Int(current.x + dir.x, current.y)) ||
                        !IsCellWalkable(new Vector2Int(current.x, current.y + dir.y)))
                    {
                        continue;
                    }
                }

                Vector3 nextWorld = GridToWorld(next, stepSize);

                // Controllo passaggio tra i due centri (utile per pareti o gambe sottili)
                if (!isStart && !IsSegmentClear(currentWorld, nextWorld))
                {
                    continue;
                }

                float cost = isDiagonal ? 1.41421356f : 1.0f;
                neighbours.Add(next, cost);
            }

            return neighbours;
        }

        private bool TryFindNearestWalkableCell(Vector2Int originCell, Vector3 exactTargetWorld, float stepSize, out Vector2Int bestCell)
        {
            bestCell = originCell;
            float bestDistSq = float.MaxValue;
            bool found = false;

            for (int r = 1; r <= maxNearestSearchRadius; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dz) != r) continue;

                        Vector2Int candidate = new Vector2Int(originCell.x + dx, originCell.y + dz);
                        if (!IsCellWalkable(candidate)) continue;

                        Vector3 worldPos = GridToWorld(candidate, stepSize);
                        float distSq = (worldPos - exactTargetWorld).sqrMagnitude;
                        if (distSq < bestDistSq)
                        {
                            bestDistSq = distSq;
                            bestCell = candidate;
                            found = true;
                        }
                    }
                }

                // Controlla ancora un anello dopo aver trovato il primo candidato per precisione euclidea
                if (found && r > 1) break;
            }

            return found;
        }

        private List<Vector3> SmoothWorldPath(Vector3 startWorld, List<Vector3> rawPath)
        {
            var smoothed = new List<Vector3>();
            Vector3 anchor = startWorld;
            int index = 0;

            while (index < rawPath.Count)
            {
                int furthestReachable = index;

                for (int j = rawPath.Count - 1; j > index; j--)
                {
                    if (IsSegmentClear(anchor, rawPath[j]))
                    {
                        furthestReachable = j;
                        break;
                    }
                }

                smoothed.Add(rawPath[furthestReachable]);
                anchor = rawPath[furthestReachable];
                index = furthestReachable + 1;
            }

            return smoothed;
        }

        private bool IsCellWalkable(Vector2Int cell)
        {
            if (_walkableCache.TryGetValue(cell, out bool cached))
            {
                return cached;
            }

            float stepSize = Mathf.Max(cellSize, 0.1f);
            bool walkable = IsPointWalkable(GridToWorld(cell, stepSize));
            _walkableCache[cell] = walkable;
            return walkable;
        }

        public bool IsPointWalkable(Vector3 worldPos)
        {
            GetCapsulePoints(worldPos, out Vector3 bottom, out Vector3 top);
            return !Physics.CheckCapsule(bottom, top, agentRadius, obstacleLayer, QueryTriggerInteraction.Ignore);
        }

        private bool IsSegmentClear(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            float dist = delta.magnitude;
            if (dist < 0.001f) return true;

            GetCapsulePoints(from, out Vector3 bottom, out Vector3 top);
            Vector3 dir = delta / dist;

            // Verifica sia il volume cilindrico/capsula sia una linea centrale contro eventuali overlap iniziali
            if (Physics.CapsuleCast(bottom, top, agentRadius * 0.95f, dir, dist, obstacleLayer, QueryTriggerInteraction.Ignore))
                return false;

            if (Physics.Linecast(bottom, to + (bottom - from), obstacleLayer, QueryTriggerInteraction.Ignore))
                return false;

            return true;
        }

        private void GetCapsulePoints(Vector3 basePos, out Vector3 bottom, out Vector3 top)
        {
            float bottomOffset = groundClearance + agentRadius;
            float topOffset = Mathf.Max(bottomOffset + 0.05f, agentHeight - agentRadius);
            bottom = basePos + Vector3.up * bottomOffset;
            top = basePos + Vector3.up * topOffset;
        }

        private Vector2Int WorldToGrid(Vector3 worldPos, float stepSize)
        {
            int x = Mathf.RoundToInt((worldPos.x - _gridOrigin.x) / stepSize);
            int z = Mathf.RoundToInt((worldPos.z - _gridOrigin.z) / stepSize);
            return new Vector2Int(x, z);
        }

        private Vector3 GridToWorld(Vector2Int cell, float stepSize)
        {
            return new Vector3(
                _gridOrigin.x + cell.x * stepSize,
                _pathY,
                _gridOrigin.z + cell.y * stepSize
            );
        }

        private void CacheDebugPath(Vector3 start, List<Vector3> path)
        {
            _lastDebugPath.Clear();
            _lastDebugPath.Add(start);
            _lastDebugPath.AddRange(path);
        }

        private void OnDrawGizmos()
        {
            if (!drawGizmos || _lastDebugPath.Count < 2) return;

            Gizmos.color = Color.cyan;
            for (int i = 0; i < _lastDebugPath.Count - 1; i++)
            {
                Vector3 a = _lastDebugPath[i] + Vector3.up * 0.1f;
                Vector3 b = _lastDebugPath[i + 1] + Vector3.up * 0.1f;
                Gizmos.DrawLine(a, b);
                Gizmos.DrawSphere(b, 0.08f);
            }
        }
    }
}