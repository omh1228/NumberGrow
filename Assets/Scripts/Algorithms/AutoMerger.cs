using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// [알고리즘: Dictionary & Hash] (3강) + 오토체스 합성 (10강)
// 필드의 블록을 단계별로 Dictionary에 묶고, 같은 단계에서 2개씩 짝을 지어 한꺼번에 합친다.
//   입력: 필드의 블록 목록   처리: Dictionary<단계, 블록 목록>으로 묶고 2개씩 짝짓기   출력: 짝마다 한 단계 위 블록
// 짝 중 하나가 다른 하나에게 날아가 닿으면 합쳐진다. 아이템 '자동 합치기'를 강화하면 일정 시간마다 실행.
public class AutoMerger : MonoBehaviour
{
    public MergeField field;
    public float flySpeed = 12f;

    float timer;

    void Update()
    {
        GameState g = GameState.I;
        if (g == null || !g.autoOn || g.upLevel[6] == 0) return;
        timer += Time.deltaTime;
        if (timer < g.AutoMergeInterval) return;
        timer = 0f;
        MergeAll();
    }

    public int MergeAll()
    {
        // 1) 같은 단계끼리 묶기. 키를 찾는 데 걸리는 시간이 블록 수와 상관없이 거의 일정 (해시)
        var groups = new Dictionary<int, List<NumberBlock>>();
        foreach (NumberBlock b in field.Blocks)
        {
            if (b.IsDragging || b.Busy) continue;            // 끌고 있거나 이미 짝이 있는 블록은 제외
            if (!groups.TryGetValue(b.Level, out List<NumberBlock> list))
            {
                list = new List<NumberBlock>();
                groups[b.Level] = list;
            }
            list.Add(b);
        }

        // 2) 단계마다 2개씩 짝을 지어 날려 보낸다
        int pairs = 0;
        foreach (KeyValuePair<int, List<NumberBlock>> kv in groups)
        {
            if (kv.Key >= NumberBlock.MaxLevel) continue;
            List<NumberBlock> list = kv.Value;
            for (int i = 0; i + 1 < list.Count; i += 2)
            {
                StartCoroutine(Fly(list[i + 1], list[i]));
                pairs++;
            }
        }
        return pairs;
    }

    IEnumerator Fly(NumberBlock moving, NumberBlock target)
    {
        moving.Busy = target.Busy = true;
        moving.Flying = true;
        moving.SetOnTop(true);
        while (moving != null && target != null)
        {
            Vector3 to = target.transform.position;
            moving.transform.position = Vector3.MoveTowards(moving.transform.position, to, flySpeed * Time.deltaTime);
            if ((moving.transform.position - to).sqrMagnitude < 0.01f) break;
            yield return null;
        }
        if (moving != null) { moving.Busy = false; moving.Flying = false; moving.SetOnTop(false); }
        if (target != null) target.Busy = false;
        if (moving != null && target != null) field.TryMerge(moving, target);   // 3) 닿으면 합치기
    }

    // 전투에 들어가 필드가 꺼지면 날던 블록을 원래 상태로 되돌린다
    void OnDisable()
    {
        StopAllCoroutines();
        foreach (NumberBlock b in field.Blocks)
        {
            if (b == null) continue;
            b.Busy = false;
            b.Flying = false;
            b.SetOnTop(false);
        }
    }
}
