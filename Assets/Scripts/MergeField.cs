using System.Collections.Generic;
using UnityEngine;

// 숫자 블록을 놓는 필드 (최대 80개). 보이지 않는 격자(columns x rows)로 나눠 칸마다 블록 하나만 둔다.
// 칸 정보는 2차원 배열 grid, 필드 위 블록 전체는 리스트 blocks에 저장한다.
public class MergeField : MonoBehaviour
{
    public int columns = 10;
    public int rows = 8;
    public float cellSize = 0.8f;
    public NumberBlock blockPrefab;
    public Sprite cellSprite;                    // 칸 바닥 표시용

    NumberBlock[,] grid;
    readonly List<NumberBlock> blocks = new List<NumberBlock>();

    public IReadOnlyList<NumberBlock> Blocks => blocks;
    public int Count => blocks.Count;            // 지금 필드에 있는 블록 수
    // 최대 블록 수: 아이템 '보유량'으로 늘어난다 (5 → 80)
    public int Capacity => GameState.I != null ? Mathf.Min(columns * rows, GameState.I.HoldMax) : columns * rows;

    void Awake()
    {
        grid = new NumberBlock[columns, rows];
    }

    void Start()
    {
        // cellSprite를 넣으면 칸 바닥을 옅게 그린다 (원작처럼 칸을 숨기려면 비워 둠)
        if (cellSprite == null) return;
        for (int x = 0; x < columns; x++)
            for (int y = 0; y < rows; y++)
            {
                var cell = new GameObject("Cell " + x + "," + y);
                cell.transform.SetParent(transform, false);
                cell.transform.position = CellToWorld(new Vector2Int(x, y));
                cell.transform.localScale = Vector3.one * cellSize * 0.95f;
                var sr = cell.AddComponent<SpriteRenderer>();
                sr.sprite = cellSprite;
                sr.color = new Color(0f, 0f, 0f, 0.18f);
                sr.sortingOrder = -10;
            }
    }

    // ---------- 칸 <-> 화면 위치
    public Vector3 CellToWorld(Vector2Int c)
    {
        return transform.position + new Vector3(
            (c.x - (columns - 1) / 2f) * cellSize,
            (c.y - (rows - 1) / 2f) * cellSize, 0f);
    }

    public bool WorldToCell(Vector3 world, out Vector2Int c)
    {
        Vector3 local = world - transform.position;
        int x = Mathf.RoundToInt(local.x / cellSize + (columns - 1) / 2f);
        int y = Mathf.RoundToInt(local.y / cellSize + (rows - 1) / 2f);
        c = new Vector2Int(x, y);
        return InBounds(c);
    }

    public bool InBounds(Vector2Int c) => c.x >= 0 && c.x < columns && c.y >= 0 && c.y < rows;
    public bool IsEmpty(Vector2Int c) => InBounds(c) && grid[c.x, c.y] == null;
    public NumberBlock Get(Vector2Int c) => InBounds(c) ? grid[c.x, c.y] : null;

    // ---------- 블록 만들기, 옮기기, 합치기
    // from을 주면 그 위치에서 나타나 칸으로 날아간다 (제작할 때 아래 가운데에서)
    public NumberBlock Spawn(int level, Vector2Int cell, Vector3? from = null)
    {
        if (!IsEmpty(cell)) return null;
        NumberBlock b = Instantiate(blockPrefab, from ?? CellToWorld(cell), Quaternion.identity, transform);
        b.SetLevel(level);
        Put(b, cell);
        blocks.Add(b);
        if (GameState.I != null) GameState.I.Discover(level);
        Arrange();
        return b;
    }

    public void Move(NumberBlock b, Vector2Int to)
    {
        grid[b.Cell.x, b.Cell.y] = null;
        Put(b, to);
        Arrange();
    }

    // 같은 단계 두 개 → target이 한 단계 오르고 moving은 사라진다
    public bool TryMerge(NumberBlock moving, NumberBlock target)
    {
        if (moving == target || moving.Level != target.Level) return false;
        if (target.Level >= NumberBlock.MaxLevel) return false;

        grid[moving.Cell.x, moving.Cell.y] = null;
        blocks.Remove(moving);
        Destroy(moving.gameObject);
        target.SetLevel(target.Level + 1);
        target.Pop();
        if (GameState.I != null) GameState.I.OnMerged(target.Level);
        Arrange();
        return true;
    }

    void Put(NumberBlock b, Vector2Int cell)
    {
        grid[cell.x, cell.y] = b;
        b.Cell = cell;
        b.Rest = CellToWorld(cell);              // 위치는 NumberBlock이 Rest로 미끄러지며 맞춘다
    }

    // 정렬 ON이면 변화가 생길 때마다 자동으로 줄 세우기 (원작처럼). OFF면 놓은 자리 그대로
    public bool AutoArrange => GameState.I == null || GameState.I.autoSort;

    void Arrange()
    {
        if (AutoArrange) SortByLevel();
    }

    // 칸의 읽는 순서 번호: 윗줄 왼쪽이 0
    int Rank(Vector2Int c) => (rows - 1 - c.y) * columns + c.x;

    // ---------- [알고리즘: 정렬] 높은 숫자부터 왼쪽 위 칸에 차례로 놓는다 (한 줄 10개)
    // 같은 숫자끼리는 원래 순서를 지켜서(안정 정렬처럼) 자리가 불필요하게 바뀌지 않게 한다
    public void SortByLevel()
    {
        var list = new List<NumberBlock>(blocks);
        list.Sort((a, b) =>
        {
            int byLevel = b.Level.CompareTo(a.Level);                // 1순위: 숫자 내림차순
            return byLevel != 0 ? byLevel : Rank(a.Cell).CompareTo(Rank(b.Cell));   // 2순위: 지금 자리 순서
        });
        System.Array.Clear(grid, 0, grid.Length);
        int i = 0;
        for (int y = rows - 1; y >= 0; y--)
            for (int x = 0; x < columns; x++)
                if (i < list.Count) Put(list[i++], new Vector2Int(x, y));
    }

    // ---------- 저장 (칸마다 단계, 빈 칸은 0)
    public string SaveLayout()
    {
        var parts = new string[columns * rows];
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
                parts[y * columns + x] = grid[x, y] != null ? grid[x, y].Level.ToString() : "0";
        return string.Join(",", parts);
    }

    public bool LoadLayout(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        string[] parts = text.Split(',');
        if (parts.Length != columns * rows) return false;
        for (int i = 0; i < parts.Length; i++)
            if (int.TryParse(parts[i], out int lv) && lv > 0)
                Spawn(lv, new Vector2Int(i % columns, i / columns));
        return Count > 0;
    }

    // 에디터 Scene 창에서 격자를 선으로 보여 준다
    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 1f, 1f, 0.3f);
        for (int x = 0; x < columns; x++)
            for (int y = 0; y < rows; y++)
                Gizmos.DrawWireCube(CellToWorld(new Vector2Int(x, y)), Vector3.one * cellSize);
    }
}
