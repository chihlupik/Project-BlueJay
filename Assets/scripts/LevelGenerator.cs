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

    // --- Hardcoded Pivot Offsets ---
    // These are the exact distances from the bottom-left corner of the grid cell to the prefab's pivot.
    private static readonly Vector3 BaseSquareOffset = new Vector3(1.5f, 0f, 1.5f);
    private static readonly Vector3 Straight2Offset = new Vector3(0f, 0f, 1.5f);
    private static readonly Vector3 Straight3Offset = new Vector3(1.5f, 0f, 1.5f);
    private static readonly Vector3 Square2x2Offset = new Vector3(3f, 0f, 3f);
    private static readonly Vector3 CornerLOffset = new Vector3(0f, 0f, 0f);
    private static readonly Vector3 CrossTOffset = new Vector3(0f, 0f, 0f);
    private static readonly Vector3 CrossXOffset = new Vector3(1.5f, 0f, 1.5f);
    private static readonly Vector3 ZigZagOffset = new Vector3(1.5f, 0f, 1.5f);

    // --- Exact Local Grid Offset Definitions ---
    private static readonly Vector2Int[] BaseSquare = { new Vector2Int(0, 0) };
    private static readonly Vector2Int[] Straight2 = { new Vector2Int(0, 0), new Vector2Int(1, 0) };
    private static readonly Vector2Int[] Straight3 = { new Vector2Int(-1, 0), new Vector2Int(0, 0), new Vector2Int(1, 0) };
    private static readonly Vector2Int[] Square2x2 = { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1) };
    private static readonly Vector2Int[] CornerL = { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, -1) };
    private static readonly Vector2Int[] CrossT = { new Vector2Int(0, 0), new Vector2Int(-1, 0), new Vector2Int(1, 0), new Vector2Int(0, -1) };
    private static readonly Vector2Int[] CrossX = { new Vector2Int(0, 0), new Vector2Int(-1, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
    private static readonly Vector2Int[] ZigZag = { new Vector2Int(0, -1), new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(1, 1) };

    private readonly HashSet<Vector2Int> occupied = new HashSet<Vector2Int>();
    private readonly HashSet<Vector2Int> mainCells = new HashSet<Vector2Int>();
    private readonly List<Vector2Int> mainPath = new List<Vector2Int>();
    
    private Vector2Int finishCell;
    private System.Random rng;

    private void Start()
    {
        GenerateLevel();
    }

    [ContextMenu("Generate Level")]
    public void GenerateLevel()
    {
        ClearGeneratedChildren();

        occupied.Clear();
        mainCells.Clear();
        mainPath.Clear();

        int randomSeed = System.Guid.NewGuid().GetHashCode();
        rng = new System.Random(randomSeed);

        BuildMainPath();
        BuildBranches();
        SpawnPiecesOptimized();
        SpawnFinishMarker();

        if (Application.isPlaying)
        {
            StaticBatchingUtility.Combine(gameObject);
        }
    }

    private void ClearGeneratedChildren()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(transform.GetChild(i).gameObject);
        }
    }

    private void BuildMainPath()
    {
        Vector2Int current = Vector2Int.zero;
        occupied.Add(current);
        mainCells.Add(current);
        mainPath.Add(current);

        for (int i = 0; i < levelLength; i++)
        {
            Vector2Int next = current + Vector2Int.up;

            if (rng.Next(0, 100) < 40) 
            {
                int shift = rng.Next(0, 2) == 0 ? 1 : -1;
                if (current.x + shift >= -maxHalfWidth && current.x + shift <= maxHalfWidth)
                    next.x += shift;
            }

            current = next;
            occupied.Add(current);
            mainCells.Add(current);
            mainPath.Add(current);

            if (i > 5 && rng.Next(0, 10) < 2) 
            {
                Vector2Int right = current + Vector2Int.right;
                Vector2Int up = current + Vector2Int.up;
                Vector2Int rightUp = current + Vector2Int.right + Vector2Int.up;

                if (IsWithinCorridor(right) && IsWithinCorridor(up) && IsWithinCorridor(rightUp) &&
                    !occupied.Contains(right) && !occupied.Contains(up) && !occupied.Contains(rightUp))
                {
                    occupied.Add(right);
                    occupied.Add(up);
                    occupied.Add(rightUp);
                    mainCells.Add(right);
                    mainCells.Add(up);
                    mainCells.Add(rightUp);
                }
            }
        }
        finishCell = current;
    }

    private void BuildBranches()
    {
        if (levelLength < 10) return;

        for (int i = 0; i < majorForksCount; i++)
        {
            int index = rng.Next(5, mainPath.Count - 5);
            Vector2Int start = mainPath[index];
            int side = (i % 2 == 0) ? 1 : -1;

            if (!TryGrowMajorBranch(start, side, forkLength))
                TryGrowMajorBranch(start, -side, forkLength); 
        }

        int placedShortBranches = 0;
        int attempts = 0;
        
        while (placedShortBranches < shortBranchCount && attempts < 200)
        {
            attempts++;
            int index = rng.Next(2, mainPath.Count - 1);
            Vector2Int start = mainPath[index];
            int side = rng.Next(0, 2) == 0 ? 1 : -1;
            int length = rng.Next(shortBranchMin, shortBranchMax + 1);

            if (TryGrowShortBranch(start, side, length)) placedShortBranches++;
        }
    }

    private bool TryGrowMajorBranch(Vector2Int start, int side, int length)
    {
        if (!occupied.Contains(start)) return false;

        List<Vector2Int> branchCells = new List<Vector2Int>();
        Vector2Int current = start;
        Vector2Int sideDir = new Vector2Int(side, 0);

        for (int step = 0; step < length; step++)
        {
            Vector2Int next;
            if (step <= 1) next = current + sideDir;
            else
            {
                next = current + Vector2Int.up;
                if (!CanAddBranchCell(next, current, branchCells, step == 0))
                {
                    next = current + sideDir;
                    if (!CanAddBranchCell(next, current, branchCells, step == 0)) break;
                }
            }

            if (!CanAddBranchCell(next, current, branchCells, step == 0)) break;

            branchCells.Add(next);
            current = next;
        }

        if (branchCells.Count != length) return false;

        foreach (Vector2Int cell in branchCells) occupied.Add(cell);
        return true;
    }

    private bool TryGrowShortBranch(Vector2Int start, int side, int length)
    {
        if (!occupied.Contains(start)) return false;

        List<Vector2Int> branchCells = new List<Vector2Int>();
        Vector2Int current = start;
        Vector2Int sideDir = new Vector2Int(side, 0);

        for (int step = 0; step < length; step++)
        {
            Vector2Int next;
            if (step == 0)
            {
                next = current + sideDir;
                if (!CanAddBranchCell(next, current, branchCells, true)) break;
            }
            else
            {
                List<Vector2Int> options = new List<Vector2Int>(4);
                Vector2Int[] dirs = { Vector2Int.up, sideDir, new Vector2Int(-side, 0), Vector2Int.down };

                for (int d = 0; d < dirs.Length; d++)
                {
                    Vector2Int candidate = current + dirs[d];
                    if (CanAddBranchCell(candidate, current, branchCells, false)) options.Add(candidate);
                }

                if (options.Count == 0) break;
                next = options[rng.Next(0, options.Count)];
            }

            branchCells.Add(next);
            current = next;
        }

        if (branchCells.Count != length) return false;

        foreach (Vector2Int cell in branchCells) occupied.Add(cell);
        return true;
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

                if (occupied.Contains(neighbor))
                {
                    if (firstStep && mainCells.Contains(neighbor)) continue; 
                    return false;
                }
            }
        }
        return true;
    }

    private void SpawnPiecesOptimized()
    {
        HashSet<Vector2Int> processed = new HashSet<Vector2Int>();
        List<Vector2Int> cells = new List<Vector2Int>(occupied);

        foreach (var cell in cells)
        {
            if (processed.Contains(cell)) continue;
            if (crossXPrefab != null && TryPlacePiece(cell, crossXPrefab, CrossX, CrossXOffset, processed)) continue;
        }

        foreach (var cell in cells)
        {
            if (processed.Contains(cell)) continue;
            if (square2x2Prefab != null && TryPlacePiece(cell, square2x2Prefab, Square2x2, Square2x2Offset, processed)) continue;
        }

        foreach (var cell in cells)
        {
            if (processed.Contains(cell)) continue;
            if (zigZagPrefab != null && TryPlacePiece(cell, zigZagPrefab, ZigZag, ZigZagOffset, processed)) continue;
        }

        foreach (var cell in cells)
        {
            if (processed.Contains(cell)) continue;
            if (crossTPrefab != null && TryPlacePiece(cell, crossTPrefab, CrossT, CrossTOffset, processed)) continue;
        }

        foreach (var cell in cells)
        {
            if (processed.Contains(cell)) continue;
            if (straight3Prefab != null && TryPlacePiece(cell, straight3Prefab, Straight3, Straight3Offset, processed)) continue;
        }

        foreach (var cell in cells)
        {
            if (processed.Contains(cell)) continue;
            if (cornerLPrefab != null && TryPlacePiece(cell, cornerLPrefab, CornerL, CornerLOffset, processed)) continue;
        }

        foreach (var cell in cells)
        {
            if (processed.Contains(cell)) continue;
            if (straight2Prefab != null && TryPlacePiece(cell, straight2Prefab, Straight2, Straight2Offset, processed)) continue;
        }

        foreach (var cell in cells)
        {
            if (processed.Contains(cell)) continue;
            if (baseSquarePrefab != null) SpawnPiece(baseSquarePrefab, cell, 0, BaseSquareOffset);
            processed.Add(cell);
        }
    }

    private bool TryPlacePiece(Vector2Int center, GameObject prefab, Vector2Int[] baseOffsets, Vector3 posOffset, HashSet<Vector2Int> processed)
    {
        for (int rot = 0; rot < 360; rot += 90)
        {
            bool valid = true;

            foreach (var offset in baseOffsets)
            {
                Vector2Int rotatedOffset = RotateOffset(offset, rot);
                Vector2Int targetCell = center + rotatedOffset;

                if (!occupied.Contains(targetCell) || processed.Contains(targetCell))
                {
                    valid = false;
                    break;
                }
            }

            if (valid)
            {
                SpawnPiece(prefab, center, rot, posOffset);
                
                foreach (var offset in baseOffsets)
                {
                    processed.Add(center + RotateOffset(offset, rot));
                }
                return true;
            }
        }
        return false;
    }

    private Vector2Int RotateOffset(Vector2Int offset, int rotY)
    {
        int normalizedRot = ((rotY % 360) + 360) % 360;
        
        switch (normalizedRot)
        {
            case 0: return offset;
            case 90: return new Vector2Int(offset.y, -offset.x);
            case 180: return new Vector2Int(-offset.x, -offset.y);
            case 270: return new Vector2Int(-offset.y, offset.x);
            default: return offset;
        }
    }

    private void SpawnPiece(GameObject prefab, Vector2Int cell, int rotationY, Vector3 manualOffset)
    {
        if (prefab == null) return;

        float halfGrid = gridSize * 0.5f;

        // 1. Get the exact center of the grid cell
        Vector3 cellCenter = new Vector3(
            cell.x * gridSize + halfGrid, 
            0f, 
            cell.y * gridSize + halfGrid);

        // 2. Convert the corner offset into a center-relative offset
        Vector3 offsetFromCenter = manualOffset - new Vector3(halfGrid, 0f, halfGrid);

        // 3. Rotate the offset around the center so the pivot stays inside the cell
        Vector3 rotatedOffset = Quaternion.Euler(0f, rotationY, 0f) * offsetFromCenter;
        
        // 4. Final world position
        Vector3 worldPos = cellCenter + rotatedOffset;
        
        // 5. Apply the FBX rotation to ALL prefabs if the box is checked
        float rotationX = useFbxRotationOffset ? fbxRotX : baseRotX;
        Quaternion rotation = Quaternion.Euler(rotationX, rotationY, 0f);
        
        GameObject obj = Instantiate(prefab, worldPos, rotation, transform);
        obj.isStatic = true; 
    }

    private void SpawnFinishMarker()
    {
        if (finishMarkerPrefab == null) return;
        
        float halfGrid = gridSize * 0.5f;
        Vector3 finishPos = new Vector3(finishCell.x * gridSize + halfGrid, 0.5f, finishCell.y * gridSize + halfGrid);
        
        // Apply the FBX rotation here too so the finish marker stands up!
        float rotationX = useFbxRotationOffset ? fbxRotX : baseRotX;
        Quaternion rotation = Quaternion.Euler(rotationX, 0f, 0f);
        
        Instantiate(finishMarkerPrefab, finishPos, rotation, transform);
    }

    private bool IsWithinCorridor(Vector2Int cell)
    {
        return cell.x >= -maxHalfWidth && cell.x <= maxHalfWidth && cell.y >= 0 && cell.y <= levelLength + 5;
    }
}
