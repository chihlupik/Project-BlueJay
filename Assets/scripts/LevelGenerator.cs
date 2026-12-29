using System.Collections.Generic;
using UnityEngine;

public class LevelGenerator : MonoBehaviour
{
    [Header("Grid / Level Settings")]
    [SerializeField] private float gridSize = 3f;
    [SerializeField] private int levelLength = 80;
    [SerializeField] private int maxHalfWidth = 6;

    [Header("Branching Settings")]
    [SerializeField] private int majorForksCount = 3;
    [SerializeField] private int forkLength = 18;
    [SerializeField] private int shortBranchCount = 12;
    [SerializeField] private int shortBranchMin = 2;
    [SerializeField] private int shortBranchMax = 6;

    [Header("Prefab Rotation")]
    [Tooltip("CHECK this if your prefabs are raw FBX files (standing upright).")]
    [SerializeField] private bool useFbxRotationOffset = true;
    [SerializeField] private float baseRotX = 0f;
    [SerializeField] private float fbxRotX = -90f;

    [Header("Placement")]
    [Tooltip("Kept for compatibility. Rigid multi-cell prefabs fill the grid exactly; anchor-biased shrink shift is no longer used.")]
    [Range(0.5f, 1f)]
    [SerializeField] private float footprintShrink = 1f;

    [Header("Prefabs")]
    [SerializeField] private GameObject baseSquarePrefab;
    [SerializeField] private GameObject straight2Prefab;
    [SerializeField] private GameObject straight3Prefab;
    [SerializeField] private GameObject square2x2Prefab;
    [SerializeField] private GameObject cornerLPrefab;
    [SerializeField] private GameObject crossTPrefab;
    [SerializeField] private GameObject crossXPrefab;
    [SerializeField] private GameObject zigZagPrefab;
    [SerializeField] private GameObject finishMarkerPrefab;

    [Header("Manual Base Rotation Overrides (optional, if auto-detect fails)")]
    [SerializeField] private List<BaseRotationOverride> baseRotationOverrides = new List<BaseRotationOverride>();

    [Header("Debug / Diagnostics")]
    [SerializeField] private bool showRuntimeDebugPanel = true;
    [SerializeField] private bool debugGizmosEnabled = true;
    [SerializeField] private bool debugDrawOccupiedCells = true;
    [SerializeField] private bool debugDrawAnchors = true;
    [SerializeField] private bool debugDrawPivots = true;
    [SerializeField] private bool debugDrawRendererBounds = false;
    [Tooltip("Allowed mismatch as a fraction of gridSize (0.15 = 15%).")]
    [SerializeField] private float debugBoundsTolerance = 0.15f;

    [System.Serializable]
    public struct BaseRotationOverride
    {
        public GameObject prefab;
        [Range(0, 270)]
        public int baseRotationY;
    }

    // --- Algorithm tuning constants ---
    private const int SideShiftProbabilityPct       = 40;
    private const int CorridorExpandMinIndex        = 5;
    private const int CorridorExpandProbabilityPct  = 20;
    private const int CorridorTopMargin             = 5;
    private const int MinimumLevelLengthForBranches = 10;
    private const int MajorBranchSearchMargin       = 5;
    private const int ShortBranchMinIndex           = 2;
    private const int ShortBranchAttemptLimit       = 200;
    private const float FinishMarkerHeight          = 0.5f;

    // --- Pivot offsets (kept only for diagnostics / legacy reference) ---
    private static readonly Vector3 BaseSquarePivot = new Vector3(1.5f, 0f, 1.5f);
    private static readonly Vector3 Straight2Pivot  = new Vector3(0f,   0f, 1.5f);
    private static readonly Vector3 Straight3Pivot  = new Vector3(1.5f, 0f, 1.5f);
    private static readonly Vector3 Square2x2Pivot  = new Vector3(3f,   0f, 3f);
    private static readonly Vector3 CornerLPivot    = new Vector3(0f,   0f, 0f);
    private static readonly Vector3 CrossTPivot     = new Vector3(0f,   0f, 0f);
    private static readonly Vector3 CrossXPivot     = new Vector3(1.5f, 0f, 1.5f);
    private static readonly Vector3 ZigZagPivot     = new Vector3(1.5f, 0f, 1.5f);

    // --- Cell footprints relative to the anchor cell ---
    private static readonly Vector2Int[] BaseSquareCells = { new Vector2Int(0, 0) };
    private static readonly Vector2Int[] Straight2Cells  = { new Vector2Int(0, 0), new Vector2Int(1, 0) };
    private static readonly Vector2Int[] Straight3Cells  = { new Vector2Int(-1, 0), new Vector2Int(0, 0), new Vector2Int(1, 0) };
    private static readonly Vector2Int[] Square2x2Cells  = { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1) };
    private static readonly Vector2Int[] CornerLCells    = { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, -1) };
    private static readonly Vector2Int[] CrossTCells     = { new Vector2Int(0, 0), new Vector2Int(-1, 0), new Vector2Int(1, 0), new Vector2Int(0, -1) };
    private static readonly Vector2Int[] CrossXCells     = { new Vector2Int(0, 0), new Vector2Int(-1, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
    private static readonly Vector2Int[] ZigZagCells     = { new Vector2Int(0, -1), new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(1, 1) };

    private readonly HashSet<Vector2Int> occupied  = new HashSet<Vector2Int>();
    private readonly HashSet<Vector2Int> mainCells = new HashSet<Vector2Int>();
    private readonly List<Vector2Int>    mainPath  = new List<Vector2Int>();

    private readonly List<PlacedPiece> placedPieces   = new List<PlacedPiece>();
    private readonly List<Material>    debugMaterials = new List<Material>();

    private readonly Dictionary<PrefabRotationKey, Vector3> prefabPivotOffsetCache = new Dictionary<PrefabRotationKey, Vector3>();
    private readonly Dictionary<GameObject, int> prefabBaseRotationCache = new Dictionary<GameObject, int>();

    private Vector2Int finishCell;
    private System.Random rng;
    private int pendingDebugAction;

    private struct PlacedPiece
    {
        public GameObject Prefab;
        public GameObject Instance;
        public Vector2Int Anchor;
        public int FootprintRotationY;
        public int MeshRotationY;
        public Vector3 PivotOffset;
        public Vector2Int[] Cells;
        public Vector3 PivotWorld;
    }

    private struct PieceDef
    {
        public GameObject Prefab;
        public Vector2Int[] Cells;
        public Vector3 PivotOffset;
    }

    private readonly struct PrefabRotationKey : System.IEquatable<PrefabRotationKey>
    {
        public readonly GameObject Prefab;
        public readonly int RotationY;

        public PrefabRotationKey(GameObject prefab, int rotationY)
        {
            Prefab = prefab;
            RotationY = rotationY;
        }

        public bool Equals(PrefabRotationKey other) => Prefab == other.Prefab && RotationY == other.RotationY;
        public override bool Equals(object obj) => obj is PrefabRotationKey o && Equals(o);
        public override int GetHashCode() => ((Prefab != null ? Prefab.GetHashCode() : 0) * 397) ^ RotationY;
    }

    // -------------------------------------------------------------------------
    // Lifecycle
    // -------------------------------------------------------------------------

    private void Start()
    {
        GenerateLevel();
    }

    private void Update()
    {
        if (pendingDebugAction == 0) return;

        int action = pendingDebugAction;
        pendingDebugAction = 0;

        switch (action)
        {
            case 1: GenerateLevel(); break;
            case 2: GenerateDebugLevel(); break;
            case 3: GenerateDebugLayoutOnly(); break;
            case 4: ClearLevel(); break;
        }
    }

    [ContextMenu("Generate Level")]
    public void GenerateLevel() => GenerateInternal(instantiatePrefabs: true, spawnMarkers: false);

    [ContextMenu("Generate Debug Level (Prefabs + Markers)")]
    public void GenerateDebugLevel() => GenerateInternal(instantiatePrefabs: true, spawnMarkers: true);

    [ContextMenu("Generate Debug Layout Only (No Prefabs)")]
    public void GenerateDebugLayoutOnly() => GenerateInternal(instantiatePrefabs: false, spawnMarkers: true);

    [ContextMenu("Clear Level")]
    public void ClearLevel()
    {
        ClearGeneratedChildren();
        ResetState();
        DestroyDebugMaterials();
    }

    [ContextMenu("Clear Prefab Pivot Cache")]
    public void ClearPrefabPivotCache()
    {
        prefabPivotOffsetCache.Clear();
        prefabBaseRotationCache.Clear();
    }

    private void GenerateInternal(bool instantiatePrefabs, bool spawnMarkers)
    {
        ClearLevel();

        rng = new System.Random(System.Guid.NewGuid().GetHashCode());

        BuildMainPath();
        BuildBranches();
        SpawnPieces(instantiatePrefabs);

        if (instantiatePrefabs)
            SpawnFinishMarker();

        if (spawnMarkers)
            SpawnDebugMarkers();

        if (Application.isPlaying && instantiatePrefabs && !spawnMarkers)
            StaticBatchingUtility.Combine(gameObject);
    }

    private void ResetState()
    {
        occupied.Clear();
        mainCells.Clear();
        mainPath.Clear();
        placedPieces.Clear();
        finishCell = default;
    }

    private void ClearGeneratedChildren()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
            DestroyImmediate(transform.GetChild(i).gameObject);
    }

    private void DestroyDebugMaterials()
    {
        foreach (Material m in debugMaterials)
        {
            if (m != null) DestroyImmediate(m);
        }
        debugMaterials.Clear();
    }

    // -------------------------------------------------------------------------
    // Main path
    // -------------------------------------------------------------------------

    private void BuildMainPath()
    {
        Vector2Int current = Vector2Int.zero;
        AddMainCell(current);
        mainPath.Add(current);

        for (int i = 0; i < levelLength; i++)
        {
            current = NextMainCell(current);
            AddMainCell(current);
            mainPath.Add(current);

            if (i > CorridorExpandMinIndex && rng.Next(0, 100) < CorridorExpandProbabilityPct)
                TryExpandCorridor(current);
        }

        finishCell = current;
    }

    private Vector2Int NextMainCell(Vector2Int current)
    {
        Vector2Int next = current + Vector2Int.up;

        if (rng.Next(0, 100) < SideShiftProbabilityPct)
        {
            int shift = rng.Next(0, 2) == 0 ? 1 : -1;
            int shiftedX = current.x + shift;

            if (shiftedX >= -maxHalfWidth && shiftedX <= maxHalfWidth)
                next.x = shiftedX;
        }

        return next;
    }

    private void AddMainCell(Vector2Int cell)
    {
        occupied.Add(cell);
        mainCells.Add(cell);
    }

    private void TryExpandCorridor(Vector2Int origin)
    {
        Vector2Int right   = origin + Vector2Int.right;
        Vector2Int up      = origin + Vector2Int.up;
        Vector2Int rightUp = right + Vector2Int.up;

        if (!IsWithinCorridor(right) || !IsWithinCorridor(up) || !IsWithinCorridor(rightUp)) return;
        if (occupied.Contains(right) || occupied.Contains(up) || occupied.Contains(rightUp)) return;

        AddMainCell(right);
        AddMainCell(up);
        AddMainCell(rightUp);
    }

    // -------------------------------------------------------------------------
    // Branches
    // -------------------------------------------------------------------------

    private void BuildBranches()
    {
        if (levelLength < MinimumLevelLengthForBranches) return;

        SpawnMajorBranches();
        SpawnShortBranches();
    }

    private void SpawnMajorBranches()
    {
        for (int i = 0; i < majorForksCount; i++)
        {
            int index = rng.Next(MajorBranchSearchMargin, mainPath.Count - MajorBranchSearchMargin);
            Vector2Int start = mainPath[index];
            int side = (i % 2 == 0) ? 1 : -1;

            if (!TryGrowMajorBranch(start, side, forkLength))
                TryGrowMajorBranch(start, -side, forkLength);
        }
    }

    private void SpawnShortBranches()
    {
        int placed = 0;
        int attempts = 0;

        while (placed < shortBranchCount && attempts < ShortBranchAttemptLimit)
        {
            attempts++;

            int index = rng.Next(ShortBranchMinIndex, mainPath.Count - 1);
            Vector2Int start = mainPath[index];
            int side = rng.Next(0, 2) == 0 ? 1 : -1;
            int length = rng.Next(shortBranchMin, shortBranchMax + 1);

            if (TryGrowShortBranch(start, side, length)) placed++;
        }
    }

    private delegate Vector2Int? BranchStepChooser(Vector2Int current, Vector2Int sideDir, int step, List<Vector2Int> branchCells);

    private bool TryGrowBranch(Vector2Int start, int side, int length, BranchStepChooser chooseNext)
    {
        if (!occupied.Contains(start)) return false;

        var branchCells = new List<Vector2Int>(length);
        Vector2Int current = start;
        Vector2Int sideDir = new Vector2Int(side, 0);

        for (int step = 0; step < length; step++)
        {
            Vector2Int? chosen = chooseNext(current, sideDir, step, branchCells);
            if (!chosen.HasValue) break;

            Vector2Int next = chosen.Value;
            if (!CanAddBranchCell(next, current, branchCells, step == 0)) break;

            branchCells.Add(next);
            current = next;
        }

        if (branchCells.Count != length) return false;

        foreach (Vector2Int cell in branchCells) occupied.Add(cell);
        return true;
    }

    private bool TryGrowMajorBranch(Vector2Int start, int side, int length)
    {
        return TryGrowBranch(start, side, length, (current, sideDir, step, branchCells) =>
        {
            if (step <= 1) return current + sideDir;

            Vector2Int up = current + Vector2Int.up;
            if (CanAddBranchCell(up, current, branchCells, false)) return up;

            Vector2Int sideways = current + sideDir;
            if (CanAddBranchCell(sideways, current, branchCells, false)) return sideways;

            return null;
        });
    }

    private bool TryGrowShortBranch(Vector2Int start, int side, int length)
    {
        return TryGrowBranch(start, side, length, (current, sideDir, step, branchCells) =>
        {
            if (step == 0) return current + sideDir;

            Vector2Int[] dirs =
            {
                Vector2Int.up,
                sideDir,
                new Vector2Int(-sideDir.x, 0),
                Vector2Int.down,
            };

            var options = new List<Vector2Int>(dirs.Length);
            for (int d = 0; d < dirs.Length; d++)
            {
                Vector2Int candidate = current + dirs[d];
                if (CanAddBranchCell(candidate, current, branchCells, false)) options.Add(candidate);
            }

            if (options.Count == 0) return null;
            return options[rng.Next(0, options.Count)];
        });
    }

    private bool CanAddBranchCell(Vector2Int cell, Vector2Int current, List<Vector2Int> branchCells, bool firstStep)
    {
        if (!IsWithinCorridor(cell)) return false;
        if (occupied.Contains(cell)) return false;

        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                if (dx == 0 && dz == 0) continue;

                Vector2Int neighbor = new Vector2Int(cell.x + dx, cell.y + dz);
                if (neighbor == current || branchCells.Contains(neighbor)) continue;
                if (!occupied.Contains(neighbor)) continue;

                if (firstStep && mainCells.Contains(neighbor)) continue;
                return false;
            }
        }
        return true;
    }

    // -------------------------------------------------------------------------
    // Piece placement
    // -------------------------------------------------------------------------

    private void SpawnPieces(bool instantiatePrefabs)
    {
        var processed = new HashSet<Vector2Int>();
        var cells = new List<Vector2Int>(occupied);

        // Детерминированный порядок обхода: сначала по X, потом по Z.
        // Убирает случайный разворот 90/180 у симметричных фигур (Straight2, Square2x2, ZigZag),
        // который раньше зависел от порядка итерации HashSet.
        cells.Sort((a, b) =>
        {
            int cmp = a.x.CompareTo(b.x);
            return cmp != 0 ? cmp : a.y.CompareTo(b.y);
        });

        PieceDef[] defs = BuildPieceDefinitions();

        foreach (PieceDef def in defs)
        {
            if (def.Prefab == null) continue;

            foreach (Vector2Int cell in cells)
            {
                if (processed.Contains(cell)) continue;
                TryPlacePiece(cell, def, processed, instantiatePrefabs);
            }
        }

        foreach (Vector2Int cell in cells)
            processed.Add(cell);
    }

    private PieceDef[] BuildPieceDefinitions()
    {
        return new[]
        {
            new PieceDef { Prefab = crossXPrefab,     Cells = CrossXCells,     PivotOffset = CrossXPivot     },
            new PieceDef { Prefab = square2x2Prefab,  Cells = Square2x2Cells,  PivotOffset = Square2x2Pivot  },
            new PieceDef { Prefab = zigZagPrefab,     Cells = ZigZagCells,     PivotOffset = ZigZagPivot     },
            new PieceDef { Prefab = crossTPrefab,     Cells = CrossTCells,     PivotOffset = CrossTPivot     },
            new PieceDef { Prefab = straight3Prefab,  Cells = Straight3Cells,  PivotOffset = Straight3Pivot  },
            new PieceDef { Prefab = cornerLPrefab,    Cells = CornerLCells,    PivotOffset = CornerLPivot    },
            new PieceDef { Prefab = straight2Prefab,  Cells = Straight2Cells,  PivotOffset = Straight2Pivot  },
            new PieceDef { Prefab = baseSquarePrefab, Cells = BaseSquareCells, PivotOffset = BaseSquarePivot },
        };
    }

    private bool TryPlacePiece(Vector2Int anchor, PieceDef def, HashSet<Vector2Int> processed, bool instantiatePrefabs)
    {
        int baseRot = GetPrefabBaseRotation(def.Prefab, def.Cells);

        for (int rot = 0; rot < 360; rot += 90)
        {
            if (!FitsAt(anchor, def, rot, processed)) continue;

            int meshRot = (rot + baseRot) % 360;
            Vector3 spawnPos = ComputeSpawnPosition(def.Prefab, anchor, def.Cells, rot, meshRot);

            GameObject instance = null;
            if (instantiatePrefabs)
            {
                Quaternion rotation = GetPieceRotation(meshRot);
                instance = Instantiate(def.Prefab, spawnPos, rotation, transform);
                instance.isStatic = true;
            }

            placedPieces.Add(new PlacedPiece
            {
                Prefab             = def.Prefab,
                Instance           = instance,
                Anchor             = anchor,
                FootprintRotationY = rot,
                MeshRotationY      = meshRot,
                PivotOffset        = def.PivotOffset,
                Cells              = def.Cells,
                PivotWorld         = spawnPos,
            });

            MarkProcessed(anchor, def, rot, processed);
            return true;
        }
        return false;
    }

    private bool FitsAt(Vector2Int anchor, PieceDef def, int rotation, HashSet<Vector2Int> processed)
    {
        foreach (Vector2Int offset in def.Cells)
        {
            Vector2Int target = anchor + RotateOffset(offset, rotation);
            if (!occupied.Contains(target) || processed.Contains(target)) return false;
        }
        return true;
    }

    private void MarkProcessed(Vector2Int anchor, PieceDef def, int rotation, HashSet<Vector2Int> processed)
    {
        foreach (Vector2Int offset in def.Cells)
            processed.Add(anchor + RotateOffset(offset, rotation));
    }

    private static Vector2Int RotateOffset(Vector2Int offset, int rotationY)
    {
        int normalized = ((rotationY % 360) + 360) % 360;
        switch (normalized)
        {
            case 0:   return offset;
            case 90:  return new Vector2Int(offset.y, -offset.x);
            case 180: return new Vector2Int(-offset.x, -offset.y);
            case 270: return new Vector2Int(-offset.y, offset.x);
            default:  return offset;
        }
    }

    // -------------------------------------------------------------------------
    // Spawning helpers
    // -------------------------------------------------------------------------

    private Vector3 CellCenter(Vector2Int cell)
    {
        float halfGrid = gridSize * 0.5f;
        return new Vector3(
            cell.x * gridSize + halfGrid,
            0f,
            cell.y * gridSize + halfGrid);
    }

    private Vector3 GetPrefabBoundsCenterOffsetRotated(GameObject prefab, int rotationY)
    {
        if (prefab == null) return Vector3.zero;

        var key = new PrefabRotationKey(prefab, rotationY);
        if (prefabPivotOffsetCache.TryGetValue(key, out Vector3 cached)) return cached;

        Quaternion rot = GetPieceRotation(rotationY);

        GameObject temp = Instantiate(prefab);
        temp.SetActive(true);
        temp.hideFlags = HideFlags.HideAndDontSave;
        temp.transform.position = Vector3.zero;
        temp.transform.rotation = rot;
        temp.transform.localScale = prefab.transform.localScale;

        Vector3 offset = Vector3.zero;
        if (TryGetRendererBounds(temp, out Bounds b))
        {
            // XZ выравниваем по центру bounds, а Y — по низу (чтобы полы всех кусков были на Y=0).
            offset = new Vector3(b.center.x, b.min.y, b.center.z);
        }

        DestroyImmediate(temp);
        prefabPivotOffsetCache[key] = offset;
        return offset;
    }

    private Vector3 FootprintBoundsCenterWorld(Vector2Int anchor, Vector2Int[] cells, int rotationY)
    {
        int minX = int.MaxValue, maxX = int.MinValue;
        int minZ = int.MaxValue, maxZ = int.MinValue;

        foreach (Vector2Int offset in cells)
        {
            Vector2Int r = RotateOffset(offset, rotationY);
            if (r.x < minX) minX = r.x;
            if (r.x > maxX) maxX = r.x;
            if (r.y < minZ) minZ = r.y;
            if (r.y > maxZ) maxZ = r.y;
        }

        float centerCellX = (minX + maxX + 1) * 0.5f;
        float centerCellZ = (minZ + maxZ + 1) * 0.5f;

        return new Vector3(
            (anchor.x + centerCellX) * gridSize,
            0f,
            (anchor.y + centerCellZ) * gridSize);
    }

    // -------------------------------------------------------------------------
    // Safe cell sampling (no ClosestPoint, no false single-Renderer fallback)
    // -------------------------------------------------------------------------

    private static HashSet<Vector2Int> NormalizeToBBox(IEnumerable<Vector2Int> cells)
    {
        int minX = int.MaxValue, minZ = int.MaxValue;
        foreach (var c in cells)
        {
            if (c.x < minX) minX = c.x;
            if (c.y < minZ) minZ = c.y;
        }

        var set = new HashSet<Vector2Int>();
        foreach (var c in cells)
            set.Add(new Vector2Int(c.x - minX, c.y - minZ));
        return set;
    }

    private static HashSet<Vector2Int> RotateAndNormalize(IEnumerable<Vector2Int> cells, int rot)
    {
        var rotated = new List<Vector2Int>();
        int minX = int.MaxValue, minZ = int.MaxValue;

        foreach (var c in cells)
        {
            Vector2Int r = RotateOffset(c, rot);
            rotated.Add(r);
            if (r.x < minX) minX = r.x;
            if (r.y < minZ) minZ = r.y;
        }

        var set = new HashSet<Vector2Int>();
        foreach (var r in rotated)
            set.Add(new Vector2Int(r.x - minX, r.y - minZ));
        return set;
    }

    private static bool HasAnyActiveCollider(Collider[] cols)
    {
        if (cols == null || cols.Length == 0) return false;
        for (int i = 0; i < cols.Length; i++)
        {
            Collider col = cols[i];
            if (col != null && col.enabled && col.gameObject.activeInHierarchy)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Сэмплирует занятые клетки меша (0-based координаты его bbox).
    /// Если у prefab'а есть активные коллайдеры — используется ТОЛЬКО Collider.Raycast
    /// (с временным queriesHitBackfaces=true). Промах луча = клетка пустая.
    /// </summary>
    private HashSet<Vector2Int> SampleOccupiedCells(GameObject temp, Bounds bounds, int widthCells, int heightCells)
    {
        var result = new HashSet<Vector2Int>();
        Collider[] cols = temp.GetComponentsInChildren<Collider>();
        Renderer[] renderers = GetMeshRenderers(temp);
        bool hasActiveColliders = HasAnyActiveCollider(cols);

        float topY = bounds.max.y + Mathf.Max(1f, gridSize);
        float rayLen = bounds.size.y + Mathf.Max(2f, gridSize * 2f) + 5f;

        bool prevBackfaces = Physics.queriesHitBackfaces;
        if (hasActiveColliders) Physics.queriesHitBackfaces = true;

        try
        {
            for (int ix = 0; ix < widthCells; ix++)
            {
                for (int iz = 0; iz < heightCells; iz++)
                {
                    float x = bounds.center.x + (ix + 0.5f - widthCells * 0.5f) * gridSize;
                    float z = bounds.center.z + (iz + 0.5f - heightCells * 0.5f) * gridSize;

                    bool hit = false;

                    if (hasActiveColliders)
                    {
                        Ray ray = new Ray(new Vector3(x, topY, z), Vector3.down);
                        for (int i = 0; i < cols.Length; i++)
                        {
                            Collider col = cols[i];
                            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;

                            if (col.Raycast(ray, out _, rayLen))
                            {
                                hit = true;
                                break;
                            }
                        }
                    }
                    else if (renderers != null && renderers.Length > 1)
                    {
                        for (int i = 0; i < renderers.Length; i++)
                        {
                            Renderer r = renderers[i];
                            if (r == null) continue;

                            Bounds rb = r.bounds;
                            if (x >= rb.min.x && x <= rb.max.x && z >= rb.min.z && z <= rb.max.z)
                            {
                                hit = true;
                                break;
                            }
                        }
                    }

                    if (hit) result.Add(new Vector2Int(ix, iz));
                }
            }
        }
        finally
        {
            if (hasActiveColliders) Physics.queriesHitBackfaces = prevBackfaces;
        }

        return result;
    }

    private int GetPrefabBaseRotation(GameObject prefab, Vector2Int[] cells)
    {
        if (prefab == null) return 0;

        // 1. Manual override
        for (int i = 0; i < baseRotationOverrides.Count; i++)
        {
            if (baseRotationOverrides[i].prefab == prefab)
                return ((baseRotationOverrides[i].baseRotationY % 360) + 360) % 360;
        }

        if (prefabBaseRotationCache.TryGetValue(prefab, out int cached)) return cached;

        HashSet<Vector2Int> footNorm = NormalizeToBBox(cells);
        if (footNorm.Count <= 1)
        {
            prefabBaseRotationCache[prefab] = 0;
            return 0;
        }

        GameObject temp = Instantiate(prefab);
        temp.SetActive(true);
        temp.hideFlags = HideFlags.HideAndDontSave;
        temp.transform.position = Vector3.zero;
        temp.transform.rotation = GetPieceRotation(0);
        temp.transform.localScale = prefab.transform.localScale;

        if (!TryGetRendererBounds(temp, out Bounds bounds))
        {
            DestroyImmediate(temp);
            prefabBaseRotationCache[prefab] = 0;
            return 0;
        }

        // Unity 6: autoSyncTransforms = false
        Physics.SyncTransforms();

        int widthCells = Mathf.Max(1, Mathf.RoundToInt(bounds.size.x / gridSize));
        int heightCells = Mathf.Max(1, Mathf.RoundToInt(bounds.size.z / gridSize));

        HashSet<Vector2Int> meshCells = SampleOccupiedCells(temp, bounds, widthCells, heightCells);
        DestroyImmediate(temp);

        if (meshCells.Count == 0 || meshCells.Count == widthCells * heightCells)
        {
            prefabBaseRotationCache[prefab] = 0;
            return 0;
        }

        int bestRot = 0;
        float bestIoU = -1f;

        for (int rot = 0; rot < 360; rot += 90)
        {
            HashSet<Vector2Int> rotatedMesh = RotateAndNormalize(meshCells, rot);

            int intersection = 0;
            foreach (Vector2Int c in rotatedMesh)
                if (footNorm.Contains(c)) intersection++;

            int union = rotatedMesh.Count + footNorm.Count - intersection;
            float iou = union > 0 ? (float)intersection / union : 0f;

            if (iou > bestIoU + 1e-4f)
            {
                bestIoU = iou;
                bestRot = rot;
            }
        }

        prefabBaseRotationCache[prefab] = bestRot;
        return bestRot;
    }

    private Vector3 ComputeSpawnPosition(GameObject prefab, Vector2Int anchor, Vector2Int[] cells, int footprintRotY, int meshRotY)
    {
        Vector3 footprintCenter = FootprintBoundsCenterWorld(anchor, cells, footprintRotY);
        Vector3 boundsOffset = GetPrefabBoundsCenterOffsetRotated(prefab, meshRotY);

        // footprintShrink больше не двигает anchor-зависимо: для жёстких много-клеточных префабов
        // это ломало сетку. Позиционирование строго по центру bbox footprint'а.
        return footprintCenter - boundsOffset;
    }

    private Quaternion GetPieceRotation(int rotationY)
    {
        float rotationX = useFbxRotationOffset ? fbxRotX : baseRotX;
        return Quaternion.Euler(rotationX, rotationY, 0f);
    }

    private void SpawnFinishMarker()
    {
        if (finishMarkerPrefab == null) return;

        Vector3 finishPos = CellCenter(finishCell) + Vector3.up * FinishMarkerHeight;
        Instantiate(finishMarkerPrefab, finishPos, GetPieceRotation(0), transform);
    }

    private bool IsWithinCorridor(Vector2Int cell)
    {
        return cell.x >= -maxHalfWidth
            && cell.x <= maxHalfWidth
            && cell.y >= 0
            && cell.y <= levelLength + CorridorTopMargin;
    }

    // -------------------------------------------------------------------------
    // Debug markers / visualization
    // -------------------------------------------------------------------------

    public void DebugSpawnMarkersOnly()
    {
        RemoveDebugMarkers();

        if (occupied.Count == 0)
        {
            Debug.LogWarning("[LevelDiag] No level data. Generate a level first.");
            return;
        }

        SpawnDebugMarkers();
    }

    private void RemoveDebugMarkers()
    {
        Transform existing = transform.Find("DBG_Markers");
        if (existing != null)
            DestroyImmediate(existing.gameObject);

        DestroyDebugMaterials();
    }

    private void SpawnDebugMarkers()
    {
        GameObject root = new GameObject("DBG_Markers");
        root.transform.SetParent(transform, false);

        if (debugDrawOccupiedCells)
        {
            foreach (Vector2Int cell in occupied)
            {
                bool isMain = mainCells.Contains(cell);
                Color color = isMain
                    ? new Color(0f, 1f, 0.2f, 0.28f)
                    : new Color(0f, 0.6f, 1f, 0.28f);

                CreateDebugCube(
                    root.transform,
                    $"DBG_Cell_{cell.x}_{cell.y}",
                    CellCenter(cell) + Vector3.up * 0.02f,
                    new Vector3(gridSize * 0.94f, 0.03f, gridSize * 0.94f),
                    color);
            }
        }

        foreach (PlacedPiece p in placedPieces)
        {
            Vector3 anchorCenter = CellCenter(p.Anchor);

            if (debugDrawAnchors)
            {
                CreateDebugCube(
                    root.transform,
                    $"DBG_Anchor_{p.Anchor.x}_{p.Anchor.y}",
                    anchorCenter + Vector3.up * 0.30f,
                    new Vector3(0.35f, 0.35f, 0.35f),
                    new Color(1f, 0.85f, 0f, 0.9f));
            }

            if (debugDrawPivots)
            {
                CreateDebugCube(
                    root.transform,
                    $"DBG_Pivot_{p.Anchor.x}_{p.Anchor.y}",
                    p.PivotWorld + Vector3.up * 0.55f,
                    new Vector3(0.35f, 0.35f, 0.35f),
                    new Color(1f, 0f, 0.8f, 0.9f));

                CreateDebugLine(
                    root.transform,
                    anchorCenter + Vector3.up * 0.30f,
                    p.PivotWorld + Vector3.up * 0.55f,
                    new Color(1f, 1f, 1f, 0.6f),
                    0.05f);
            }
        }
    }

    private GameObject CreateDebugCube(Transform parent, string name, Vector3 pos, Vector3 scale, Color color)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        go.isStatic = false;

        Collider col = go.GetComponent<Collider>();
        if (col != null) DestroyImmediate(col);

        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = CreateDebugMaterial(color);

        return go;
    }

    private void CreateDebugLine(Transform parent, Vector3 a, Vector3 b, Color color, float width)
    {
        var go = new GameObject("DBG_Line");
        go.transform.SetParent(parent, false);

        var lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.SetPosition(0, a);
        lr.SetPosition(1, b);
        lr.startWidth = width;
        lr.endWidth = width;
        lr.useWorldSpace = true;
        lr.sharedMaterial = CreateDebugMaterial(color);
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
    }

    private Material CreateDebugMaterial(Color color)
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null) shader = Shader.Find("Standard");

        Material mat = new Material(shader);
        mat.color = color;
        if (mat.HasProperty("_Color"))
            mat.SetColor("_Color", color);
        mat.hideFlags = HideFlags.HideAndDontSave;

        debugMaterials.Add(mat);
        return mat;
    }

    private static Renderer[] GetMeshRenderers(GameObject go)
    {
        if (go == null) return null;

        Renderer[] all = go.GetComponentsInChildren<Renderer>();
        if (all == null || all.Length == 0) return all;

        var list = new List<Renderer>(all.Length);
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null) continue;
            if (r is MeshRenderer || r is SkinnedMeshRenderer)
                list.Add(r);
        }

        return list.Count > 0 ? list.ToArray() : all;
    }

    private static bool TryGetRendererBounds(GameObject go, out Bounds bounds)
    {
        bounds = default;
        if (go == null) return false;

        Renderer[] renderers = GetMeshRenderers(go);
        if (renderers == null || renderers.Length == 0) return false;

        bool any = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;

            if (!any)
            {
                bounds = r.bounds;
                any = true;
            }
            else
            {
                bounds.Encapsulate(r.bounds);
            }
        }

        return any;
    }

    private Bounds GetExpectedWorldBounds(PlacedPiece p)
    {
        Vector3 anchorCenter = CellCenter(p.Anchor);
        float half = gridSize * 0.5f;

        Vector3 min = Vector3.one * float.MaxValue;
        Vector3 max = Vector3.one * float.MinValue;

        foreach (Vector2Int offset in p.Cells)
        {
            Vector2Int rotOffset = RotateOffset(offset, p.FootprintRotationY);
            Vector3 c = anchorCenter + new Vector3(rotOffset.x * gridSize, 0f, rotOffset.y * gridSize);

            min = Vector3.Min(min, new Vector3(c.x - half, 0f, c.z - half));
            max = Vector3.Max(max, new Vector3(c.x + half, 0f, c.z + half));
        }

        Bounds b = new Bounds();
        b.SetMinMax(min, max);
        return b;
    }

    // -------------------------------------------------------------------------
    // Diagnostics
    // -------------------------------------------------------------------------

    [ContextMenu("Debug/Log Placement Diagnostics")]
    public void LogPlacementDiagnostics()
    {
        if (placedPieces.Count == 0)
        {
            Debug.Log("[LevelDiag] No placed pieces recorded. Generate the level first.");
            return;
        }

        Physics.SyncTransforms();

        int withInstances = 0;
        int mismatches = 0;
        float tol = gridSize * Mathf.Clamp01(debugBoundsTolerance);

        foreach (PlacedPiece p in placedPieces)
        {
            if (p.Instance == null) continue;
            withInstances++;

            if (!TryGetRendererBounds(p.Instance, out Bounds actual)) continue;

            Bounds expected = GetExpectedWorldBounds(p);

            Vector3 dMin = actual.min - expected.min;
            Vector3 dMax = actual.max - expected.max;

            bool bad =
                Mathf.Abs(dMin.x) > tol || Mathf.Abs(dMax.x) > tol ||
                Mathf.Abs(dMin.z) > tol || Mathf.Abs(dMax.z) > tol;

            string prefabName = p.Prefab != null ? p.Prefab.name : "(null)";

            if (bad)
            {
                mismatches++;
                Debug.LogWarning(
                    $"[LevelDiag] Bounds mismatch on '{prefabName}' anchor={p.Anchor} footprintRot={p.FootprintRotationY} meshRot={p.MeshRotationY}\n" +
                    $"  Expected X/Z: ({expected.min.x:F2}, {expected.min.z:F2}) -> ({expected.max.x:F2}, {expected.max.z:F2})  size=({expected.size.x:F2}, {expected.size.z:F2})\n" +
                    $"  Actual   X/Z: ({actual.min.x:F2}, {actual.min.z:F2}) -> ({actual.max.x:F2}, {actual.max.z:F2})  size=({actual.size.x:F2}, {actual.size.z:F2})\n" +
                    $"  Delta min=({dMin.x:F2}, {dMin.z:F2})  max=({dMax.x:F2}, {dMax.z:F2})",
                    p.Instance);
                continue;
            }

            if (p.Cells.Length > 1 && IsNonRectangularFootprint(p.Cells))
            {
                bool coverageOk = CheckCellCoverage(p.Instance, p);
                if (!coverageOk)
                {
                    mismatches++;
                    Debug.LogWarning(
                        $"[LevelDiag] Cell coverage mismatch (possible wrong rotation) on '{prefabName}' " +
                        $"anchor={p.Anchor} footprintRot={p.FootprintRotationY} meshRot={p.MeshRotationY}",
                        p.Instance);
                }
            }
        }

        if (withInstances == 0)
        {
            Debug.Log("[LevelDiag] All placed pieces have no instance (layout-only debug mode). " +
                      "Run normal/debug generation with prefabs to compare renderer bounds.");
            return;
        }

        Debug.Log($"[LevelDiag] Placement diagnostics complete: {mismatches} mismatched piece(s) out of {withInstances} instantiated.");
    }

    private static bool IsNonRectangularFootprint(Vector2Int[] cells)
    {
        int minX = int.MaxValue, maxX = int.MinValue;
        int minZ = int.MaxValue, maxZ = int.MinValue;

        foreach (Vector2Int c in cells)
        {
            if (c.x < minX) minX = c.x;
            if (c.x > maxX) maxX = c.x;
            if (c.y < minZ) minZ = c.y;
            if (c.y > maxZ) maxZ = c.y;
        }

        int bboxCells = (maxX - minX + 1) * (maxZ - minZ + 1);
        return cells.Length < bboxCells;
    }

    private bool CheckCellCoverage(GameObject instance, PlacedPiece p)
    {
        if (!TryGetRendererBounds(instance, out Bounds actualBounds)) return true;

        int minX = int.MaxValue, maxX = int.MinValue;
        int minZ = int.MaxValue, maxZ = int.MinValue;

        Vector2Int[] rotatedCells = new Vector2Int[p.Cells.Length];
        for (int i = 0; i < p.Cells.Length; i++)
        {
            rotatedCells[i] = RotateOffset(p.Cells[i], p.FootprintRotationY);
            Vector2Int c = rotatedCells[i];
            if (c.x < minX) minX = c.x;
            if (c.x > maxX) maxX = c.x;
            if (c.y < minZ) minZ = c.y;
            if (c.y > maxZ) maxZ = c.y;
        }

        Vector3 anchorCenter = CellCenter(p.Anchor);
        float topY = actualBounds.max.y + Mathf.Max(1f, gridSize);
        float rayLen = actualBounds.size.y + Mathf.Max(2f, gridSize * 2f) + 5f;

        Collider[] cols = instance.GetComponentsInChildren<Collider>();
        Renderer[] renderers = GetMeshRenderers(instance);
        bool hasActiveColliders = HasAnyActiveCollider(cols);

        bool prevBackfaces = Physics.queriesHitBackfaces;
        if (hasActiveColliders) Physics.queriesHitBackfaces = true;

        try
        {
            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    bool expectedOccupied = false;
                    for (int i = 0; i < rotatedCells.Length; i++)
                    {
                        if (rotatedCells[i].x == x && rotatedCells[i].y == z)
                        {
                            expectedOccupied = true;
                            break;
                        }
                    }

                    Vector3 samplePos = anchorCenter + new Vector3(x * gridSize, 0f, z * gridSize);
                    bool actualCovered = false;

                    if (hasActiveColliders)
                    {
                        Ray ray = new Ray(new Vector3(samplePos.x, topY, samplePos.z), Vector3.down);
                        for (int i = 0; i < cols.Length; i++)
                        {
                            Collider col = cols[i];
                            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;

                            if (col.Raycast(ray, out _, rayLen))
                            {
                                actualCovered = true;
                                break;
                            }
                        }
                    }
                    else if (renderers != null && renderers.Length > 1)
                    {
                        for (int i = 0; i < renderers.Length; i++)
                        {
                            Renderer r = renderers[i];
                            if (r == null) continue;

                            Bounds rb = r.bounds;
                            if (samplePos.x >= rb.min.x && samplePos.x <= rb.max.x &&
                                samplePos.z >= rb.min.z && samplePos.z <= rb.max.z)
                            {
                                actualCovered = true;
                                break;
                            }
                        }
                    }
                    else
                    {
                        continue;
                    }

                    if (expectedOccupied != actualCovered)
                        return false;
                }
            }
        }
        finally
        {
            if (hasActiveColliders) Physics.queriesHitBackfaces = prevBackfaces;
        }

        return true;
    }

    [ContextMenu("Debug/Log Prefab Size & Pivot Checks")]
    public void LogPrefabDiagnostics()
    {
        PieceDef[] defs = BuildPieceDefinitions();

        foreach (PieceDef def in defs)
        {
            if (def.Prefab == null)
            {
                Debug.Log("[PrefabDiag] (null prefab)");
                continue;
            }

            int minX = int.MaxValue, maxX = int.MinValue;
            int minZ = int.MaxValue, maxZ = int.MinValue;

            foreach (Vector2Int c in def.Cells)
            {
                minX = Mathf.Min(minX, c.x);
                maxX = Mathf.Max(maxX, c.x);
                minZ = Mathf.Min(minZ, c.y);
                maxZ = Mathf.Max(maxZ, c.y);
            }

            Vector3 expectedMin = new Vector3(
                minX * gridSize - def.PivotOffset.x,
                0f,
                minZ * gridSize - def.PivotOffset.z);

            Vector3 expectedMax = new Vector3(
                (maxX + 1) * gridSize - def.PivotOffset.x,
                0f,
                (maxZ + 1) * gridSize - def.PivotOffset.z);

            GameObject temp = Instantiate(def.Prefab, Vector3.zero, GetPieceRotation(0));
            temp.SetActive(true);
            temp.hideFlags = HideFlags.HideAndDontSave;

            string msg;

            if (!TryGetRendererBounds(temp, out Bounds actual))
            {
                msg = $"[PrefabDiag] {def.Prefab.name}: prefab has no Renderer.";
            }
            else
            {
                Vector3 deltaMin = actual.min - expectedMin;
                Vector3 deltaMax = actual.max - expectedMax;
                float tol = gridSize * Mathf.Clamp01(debugBoundsTolerance);

                Vector3 expectedSize = expectedMax - expectedMin;
                bool sizeOk =
                    Mathf.Abs(actual.size.x - expectedSize.x) <= tol &&
                    Mathf.Abs(actual.size.z - expectedSize.z) <= tol;

                Vector3 realOffset = GetPrefabBoundsCenterOffsetRotated(def.Prefab, 0);
                int baseRot = GetPrefabBaseRotation(def.Prefab, def.Cells);

                msg =
                    $"[PrefabDiag] {def.Prefab.name}\n" +
                    $"  Expected (rel pivot) X/Z: ({expectedMin.x:F2}, {expectedMin.z:F2}) -> ({expectedMax.x:F2}, {expectedMax.z:F2})  size=({expectedSize.x:F2}, {expectedSize.z:F2})\n" +
                    $"  Actual   (rel pivot) X/Z: ({actual.min.x:F2}, {actual.min.z:F2}) -> ({actual.max.x:F2}, {actual.max.z:F2})  size=({actual.size.x:F2}, {actual.size.z:F2})\n" +
                    $"  Delta min=({deltaMin.x:F2}, {deltaMin.z:F2})  max=({deltaMax.x:F2}, {deltaMax.z:F2})\n" +
                    $"  Footprint cells={def.Cells.Length}  assumed PivotOffset=({def.PivotOffset.x:F2}, 0, {def.PivotOffset.z:F2})\n" +
                    $"  Bounds center offset from pivot (rot 0)=({realOffset.x:F2}, {realOffset.y:F2}, {realOffset.z:F2})\n" +
                    $"  Auto base rotation for mesh= {baseRot}°";

                if (!sizeOk)
                {
                    msg += $"\n  ⚠ SIZE mismatch (> {tol:F2}). Check prefab scale / FBX import scale / gridSize.";
                }
                else if (Mathf.Abs(deltaMin.x) > tol || Mathf.Abs(deltaMin.z) > tol ||
                         Mathf.Abs(deltaMax.x) > tol || Mathf.Abs(deltaMax.z) > tol)
                {
                    float dx = (deltaMin.x + deltaMax.x) * 0.5f;
                    float dz = (deltaMin.z + deltaMax.z) * 0.5f;

                    msg +=
                        $"\n  ⚠ PIVOT/SHIFT mismatch. Suggested PivotOffset ≈ " +
                        $"({def.PivotOffset.x - dx:F2}, 0, {def.PivotOffset.z - dz:F2}) " +
                        $"(current {def.PivotOffset.x:F2}, 0, {def.PivotOffset.z:F2})";
                }
                else
                {
                    msg += "\n  ✔ Pivot & size look consistent with footprint.";
                }
            }

            DestroyImmediate(temp);
            Debug.Log(msg, def.Prefab);
        }
    }

    // -------------------------------------------------------------------------
    // Gizmos
    // -------------------------------------------------------------------------

    private void OnDrawGizmos()
    {
        if (!debugGizmosEnabled) return;

        if (debugDrawOccupiedCells)
        {
            foreach (Vector2Int cell in occupied)
            {
                bool isMain = mainCells.Contains(cell);
                Gizmos.color = isMain
                    ? new Color(0f, 1f, 0.2f, 0.9f)
                    : new Color(0f, 0.6f, 1f, 0.9f);

                Gizmos.DrawWireCube(
                    CellCenter(cell) + Vector3.up * 0.02f,
                    new Vector3(gridSize * 0.96f, 0.02f, gridSize * 0.96f));
            }
        }

        if (debugDrawAnchors || debugDrawPivots)
        {
            foreach (PlacedPiece p in placedPieces)
            {
                Vector3 anchorCenter = CellCenter(p.Anchor);

                if (debugDrawAnchors)
                {
                    Gizmos.color = new Color(1f, 0.85f, 0f, 1f);
                    Gizmos.DrawSphere(anchorCenter + Vector3.up * 0.30f, gridSize * 0.08f);
                }

                if (debugDrawPivots)
                {
                    Gizmos.color = new Color(1f, 0f, 0.8f, 1f);
                    Gizmos.DrawSphere(p.PivotWorld + Vector3.up * 0.55f, gridSize * 0.08f);

                    Gizmos.color = new Color(1f, 1f, 1f, 0.6f);
                    Gizmos.DrawLine(anchorCenter + Vector3.up * 0.30f, p.PivotWorld + Vector3.up * 0.55f);
                }
            }
        }

        if (debugDrawRendererBounds)
        {
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.8f);

            foreach (PlacedPiece p in placedPieces)
            {
                if (p.Instance == null) continue;
                if (TryGetRendererBounds(p.Instance, out Bounds b))
                    Gizmos.DrawWireCube(b.center, b.size);
            }
        }
    }

    // -------------------------------------------------------------------------
    // Runtime debug UI
    // -------------------------------------------------------------------------

    private void OnGUI()
    {
        if (!showRuntimeDebugPanel || !Application.isPlaying) return;

        GUILayout.BeginArea(new Rect(10f, 10f, 260f, 195f), "Level Debug", GUI.skin.window);

        if (GUILayout.Button("Regenerate")) pendingDebugAction = 1;
        if (GUILayout.Button("Regenerate + Debug Markers")) pendingDebugAction = 2;
        if (GUILayout.Button("Debug Layout Only (No Prefabs)")) pendingDebugAction = 3;
        if (GUILayout.Button("Clear Level")) pendingDebugAction = 4;

        GUILayout.EndArea();
    }
}
