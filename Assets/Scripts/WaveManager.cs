using System;
using System.Collections.Generic;
using UnityEngine;

// [알고리즘: 큐] (2강) 사냥터 스테이지
// 스테이지가 시작되면 이번에 나올 몬스터를 모두 큐에 넣고, spawnGap초마다 앞에서 하나씩 꺼내 등장시킨다.
// 큐가 비고 살아 있는 몬스터도 없으면 스테이지 클리어. 제한 시간이 끝나면 실패.
// 사냥터 한 단계 = STAGE 1~30, STAGE 30은 보스.
public class WaveManager : MonoBehaviour
{
    public Monster monsterPrefab;
    public Rect area = new Rect(-3.8f, -1.0f, 7.6f, 6.6f);   // 몬스터가 돌아다니는 영역
    public float spawnGap = 0.2f;

    public const int StagesPerTier = 30;

    public event Action OnStageClear;
    public event Action OnTimeOut;

    struct MonsterSpec
    {
        public float hp;
        public float speed;
        public long reward;
        public bool boss;
    }

    readonly Queue<MonsterSpec> queue = new Queue<MonsterSpec>();
    readonly List<Monster> alive = new List<Monster>();
    public IReadOnlyList<Monster> Alive => alive;

    public bool Running { get; private set; }
    public float TimeLeft { get; private set; }
    public float TimeLimit { get; private set; }
    int tier;
    float spawnTimer;

    static readonly Color[] Colors =
    {
        new Color32(0x7C, 0xB3, 0x42, 255),
        new Color32(0xBA, 0x68, 0xC8, 255),
        new Color32(0x64, 0xB5, 0xF6, 255),
        new Color32(0xFF, 0xB7, 0x4D, 255),
        new Color32(0xE5, 0x73, 0x73, 255),
    };
    static readonly Color BossColor = new Color32(0x8E, 0x1B, 0x1B, 255);

    public static bool IsBoss(int stage) => stage == StagesPerTier;

    // 단계와 스테이지를 이어서 센 번호. 체력과 보상이 이 번호로 커진다
    static int Index(int tier, int stage) => (tier - 1) * StagesPerTier + stage;

    public void Begin(int tier, int stage)
    {
        StopAll();
        this.tier = tier;
        int g = Index(tier, stage);
        float hp = 3f * Mathf.Pow(1.12f, g - 1);
        float speed = 1.2f;
        long reward = 1 + (long)(2f * Mathf.Pow(1.1f, g - 1));

        if (IsBoss(stage))
        {
            for (int i = 0; i < 4; i++) queue.Enqueue(new MonsterSpec { hp = hp, speed = speed, reward = reward });
            queue.Enqueue(new MonsterSpec { hp = hp * 30f, speed = 0.6f, reward = reward * 30, boss = true });
            TimeLimit = 40f;
        }
        else
        {
            int count = Mathf.Min(5 + stage / 4, 12);
            for (int i = 0; i < count; i++) queue.Enqueue(new MonsterSpec { hp = hp, speed = speed, reward = reward });
            TimeLimit = 20f;
        }
        TimeLeft = TimeLimit;
        spawnTimer = 0.3f;
        Running = true;
    }

    public void StopAll()
    {
        Running = false;
        queue.Clear();
        foreach (Monster m in alive) if (m != null) Destroy(m.gameObject);
        alive.Clear();
    }

    void Update()
    {
        if (!Running) return;

        TimeLeft -= Time.deltaTime;
        if (TimeLeft <= 0f)
        {
            StopAll();
            OnTimeOut?.Invoke();
            return;
        }

        if (queue.Count > 0)
        {
            spawnTimer -= Time.deltaTime;
            if (spawnTimer <= 0f)
            {
                spawnTimer = spawnGap;
                SpawnNext();
            }
        }
        else if (alive.Count == 0)
        {
            Running = false;
            OnStageClear?.Invoke();
        }
    }

    void SpawnNext()
    {
        MonsterSpec s = queue.Dequeue();                     // 먼저 넣은 몬스터부터 등장 (선입선출)
        float x = s.boss ? 0f : UnityEngine.Random.Range(area.xMin, area.xMax);
        Monster m = Instantiate(monsterPrefab, new Vector3(x, area.yMax, 0f), Quaternion.identity, transform);
        Color c = s.boss ? BossColor : Colors[(tier - 1) % Colors.Length];
        m.Init(s.hp, s.speed, s.reward, s.boss, area, c);
        m.onDeath = OnDeath;
        alive.Add(m);
    }

    void OnDeath(Monster m)
    {
        alive.Remove(m);
        GameState g = GameState.I;
        g.AddGold(m.reward);
        g.kills++;
        if (m.isBoss) g.bossKills++;
    }
}
