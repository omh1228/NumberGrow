using System.Collections.Generic;
using UnityEngine;

// [알고리즘: 그래프 + BFS] (4강, 6강)
// 필드의 칸 하나를 그래프의 정점, 상하좌우로 붙은 칸을 간선으로 본다.
// 생성 위치(시작 칸)에서 BFS로 가까운 칸부터 넓혀 가며 처음 만나는 빈 칸을 돌려준다.
//   입력: 필드, 시작 칸   처리: 큐에 넣고 꺼내며 방문 표시   출력: 가장 가까운 빈 칸 (없으면 false)
public static class EmptyCellFinder
{
    static readonly Vector2Int[] Dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

    public static bool FindNearest(MergeField field, Vector2Int start, out Vector2Int result)
    {
        var visited = new bool[field.columns, field.rows];   // 방문 배열: 같은 칸을 두 번 넣지 않는다
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(start);
        visited[start.x, start.y] = true;

        while (queue.Count > 0)
        {
            Vector2Int cell = queue.Dequeue();
            if (field.IsEmpty(cell)) { result = cell; return true; }   // 처음 찾은 빈 칸 = 가장 가까운 빈 칸

            foreach (Vector2Int d in Dirs)
            {
                Vector2Int next = cell + d;
                if (!field.InBounds(next) || visited[next.x, next.y]) continue;
                visited[next.x, next.y] = true;
                queue.Enqueue(next);
            }
        }
        result = default;
        return false;                                         // 필드가 꽉 참
    }
}
