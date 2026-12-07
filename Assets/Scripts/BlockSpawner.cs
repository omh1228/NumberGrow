using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// [알고리즘: 큐] (2강) 제작 대기열
// '제작'을 한 번 누르면 1개, 꾹 누르고 있으면 연속으로 만들 숫자를 대기열 뒤에 넣고,
// 앞에서부터 하나씩 꺼내 BFS로 찾은 가장 가까운 빈 칸으로 보낸다 (선입선출).
// 새 숫자는 화면 아래 가운데(portal)에서 튀어나와 자기 칸으로 날아간다.
public class BlockSpawner : MonoBehaviour
{
    public MergeField field;
    public int startCount = 5;                             // 처음 시작할 때 놓는 1의 개수 (원작: 표창 5개)
    public Vector3 portal = new Vector3(0f, -4.6f, 0f);    // 숫자가 나오는 곳
    public float popGap = 0.04f;                           // 대기열에서 하나씩 꺼내는 간격

    public float holdDelay = 0.35f;                        // 스페이스를 꾹 누르면 이 시간 뒤부터
    public float holdRate = 0.08f;                         // 이 간격으로 연속 제작

    readonly Queue<int> waiting = new Queue<int>();
    float popTimer, autoTimer, holdTimer;

    public int Waiting => waiting.Count;
    Vector2Int Origin => new Vector2Int(field.columns / 2, 0);    // BFS 시작: 아래쪽 가운데 칸

    void Start()
    {
        // 저장된 필드가 있으면 불러오고, 없으면 1을 startCount개 넣고 시작
        bool loaded = GameState.I != null && field.LoadLayout(GameState.I.SavedLayout);
        if (!loaded) for (int i = 0; i < startCount; i++) waiting.Enqueue(1);
    }

    void Update()
    {
        GameState g = GameState.I;
        // 스페이스: 한 번 누르면 1개, 꾹 누르면 연속
        if (CraftKeyPressed()) { Craft(); holdTimer = holdDelay; }
        else if (CraftKeyHeld())
        {
            holdTimer -= Time.deltaTime;
            if (holdTimer <= 0f) { Craft(); holdTimer = holdRate; }
        }

        // 아이템 '자동 제작'을 강화했으면 일정 시간마다 1개 제작
        if (g.autoOn && g.upLevel[5] > 0)
        {
            autoTimer += Time.deltaTime;
            if (autoTimer >= g.AutoCraftInterval) { autoTimer = 0f; Craft(); }
        }

        // 대기열 앞에서부터 하나씩 꺼내 놓는다
        popTimer -= Time.deltaTime;
        if (waiting.Count > 0 && popTimer <= 0f && EmptyCellFinder.FindNearest(field, Origin, out Vector2Int cell))
        {
            field.Spawn(waiting.Dequeue(), cell, portal);
            popTimer = popGap;
        }
    }

    // 1개 제작 (제작 횟수와 남은 자리가 있을 때만). 만든 개수를 돌려준다
    public int Craft(int count = 1)
    {
        GameState g = GameState.I;
        int room = field.Capacity - field.Count - waiting.Count;
        int n = Mathf.Max(0, Mathf.Min(count, Mathf.Min(g.craftStock, room)));
        for (int i = 0; i < n; i++) waiting.Enqueue(g.SpawnLevel);
        g.craftStock -= n;
        return n;
    }

    bool CraftKeyHeld()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
#else
        return Input.GetKey(KeyCode.Space);
#endif
    }

    bool CraftKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Space);
#endif
    }
}
