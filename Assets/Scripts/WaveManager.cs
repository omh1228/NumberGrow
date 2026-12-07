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
    public Sprite fastSprite;         // 빠른 몬스터: 마름모
    public Sprite tankSprite;         // 단단한 몬스터: 네모 철갑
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
        public int kind;              // 0 보통, 1 빠름, 2 단단함
        public bool fromBoss;         // 보스가 소환한 부하 (보스 옆에서 등장)
    }

    public float bossSummonEvery = 6f;   // 보스 전용 패턴: 이 간격마다 부하 2마리 소환
    Monster boss;
    float bossTimer;

    readonly Queue<MonsterSpec> queue = new Queue<MonsterSpec>();
    readonly List<Monster> alive = new List<Monster>();
    public IReadOnlyList<Monster> Alive => alive;

    public bool Running { get; private set; }
    public float TimeLeft { get; private set; }
    public float TimeLimit { get; private set; }
    int tier, stage;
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
        this.stage = stage;
        int g = Index(tier, stage);
        float hp = 3f * Mathf.Pow(1.12f, g - 1);
        float speed = 1.2f;
        long reward = 1 + (long)(2f * Mathf.Pow(1.1f, g - 1));

        if (IsBoss(stage))
        {
            for (int i = 0; i < 4; i++) queue.Enqueue(MakeSpec(stage, hp, speed, reward));
            queue.Enqueue(new MonsterSpec { hp = hp * 30f, speed = 0.6f, reward = reward * 30, boss = true });
            TimeLimit = 40f;
        }
        else
        {
            int count = Mathf.Min(5 + stage / 4, 12);
            for (int i = 0; i < count; i++) queue.Enqueue(MakeSpec(stage, hp, speed, reward));
            TimeLimit = 20f;
        }
        TimeLeft = TimeLimit;
        spawnTimer = 0.3f;
        Running = true;
    }

    // 몬스터 종류: STAGE 4부터 빠른 몬스터 25%, STAGE 8부터 단단한 몬스터 20%
    MonsterSpec MakeSpec(int stage, float hp, float speed, long reward)
    {
        float r = UnityEngine.Random.value;
        if ((stage >= 8 || tier > 1) && r < 0.2f)
            return new MonsterSpec { hp = hp * 1.5f, speed = speed * 0.6f, reward = reward * 2, kind = 2 };
        if ((stage >= 4 || tier > 1) && r < 0.45f)
            return new MonsterSpec { hp = hp * 0.6f, speed = speed * 2.2f, reward = reward, kind = 1 };
        return new MonsterSpec { hp = hp, speed = speed, reward = reward };
    }

    public void StopAll()
    {
        Running = false;
        boss = null;
        bossTimer = 0f;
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

        // 보스 전용 패턴: 살아 있는 동안 일정 시간마다 부하 2마리를 큐에 넣는다
        if (boss != null && boss.Alive)
        {
            bossTimer += Time.deltaTime;
            if (bossTimer >= bossSummonEvery)
            {
                bossTimer = 0f;
                int g = Index(tier, stage);
                float hp = 3f * Mathf.Pow(1.12f, g - 1);
                for (int i = 0; i < 2; i++)
                    queue.Enqueue(new MonsterSpec { hp = hp, speed = 1.5f, reward = 1, fromBoss = true });
                Fx.Text(boss.transform.position + Vector3.up * 1.2f, "SUMMON!", new Color(1f, 0.5f, 0.9f), 56);
            }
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
        Vector3 at = new Vector3(x, area.yMax, 0f);
        if (s.fromBoss && boss != null) at = boss.transform.position + (Vector3)(UnityEngine.Random.insideUnitCircle * 0.8f);
        Monster m = Instantiate(monsterPrefab, at, Quaternion.identity, transform);
        Color c = s.boss ? BossColor : Colors[(tier - 1) % Colors.Length];
        if (s.kind == 1 && fastSprite != null) m.body.sprite = fastSprite;
        if (s.kind == 2 && tankSprite != null) m.body.sprite = tankSprite;
        if (s.kind == 1) m.Init(s.hp, s.speed, s.reward, false, area, Color.Lerp(c, Color.white, 0.45f), 1, 0f, 0.75f);
        else if (s.kind == 2) m.Init(s.hp, s.speed, s.reward, false, area, new Color32(0x78, 0x90, 0x9C, 255), 2, 0.6f, 1.25f);
        else m.Init(s.hp, s.speed, s.reward, s.boss, area, c);
        if (s.boss) { boss = m; bossTimer = 0f; }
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
