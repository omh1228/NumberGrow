using System.Collections.Generic;
using UnityEngine;

// [알고리즘: 최솟값 탐색]
// 살아 있는 몬스터를 한 번씩 훑으며 블록과의 거리가 가장 짧은 몬스터를 고른다.
//   입력: 블록 위치, 몬스터 목록   처리: 거리의 제곱을 비교 (제곱근 계산 생략)   출력: 가장 가까운 몬스터
public static class TargetFinder
{
    public static Monster Nearest(Vector3 from, IReadOnlyList<Monster> monsters)
    {
        Monster best = null;
        float bestDist = float.MaxValue;
        for (int i = 0; i < monsters.Count; i++)
        {
            Monster m = monsters[i];
            if (m == null || !m.Alive) continue;
            float d = (m.transform.position - from).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = m; }
        }
        return best;
    }
}
