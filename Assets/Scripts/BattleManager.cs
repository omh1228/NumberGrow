using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 전투 화면 진행.
// 1) 입장하면 합치기 필드를 숨기고, 필드의 숫자들을 큰 순서로 정렬(List.Sort)해 화면 아래에 줄 세운다.
// 2) 줄 선 숫자마다 attackInterval초마다 가장 가까운 몬스터(TargetFinder: 최솟값 탐색)에게 탄을 쏜다.
// 3) STAGE 1~30을 차례로 진행. 30(보스)까지 깨면 다음 사냥터 단계가 열린다. 시간 초과면 실패.
public class BattleManager : MonoBehaviour
{
    public MergeField field;
    public WaveManager waves;
    public Projectile projectilePrefab;
    public Sprite circleSprite;
    public GameObject homeGround;
    public GameObject battleGround;
    public Camera cam;
    public Color homeColor = new Color32(0x2F, 0x55, 0x2E, 255);
    public Color battleColor = new Color32(0x3B, 0x33, 0x58, 255);

    [Header("줄 세우기")]
    public int perRow = 10;
    public float spacing = 0.62f;
    public float shooterScale = 0.6f;
    public float topY = -2.7f;                           // 줄 세우기 맨 윗줄 (사냥터 바로 아래)
    public float attackInterval = 1f;

    // 사냥터 테마: 단계마다 바뀌고 5단계마다 반복 (배경, 바위, 줄 서는 곳 색)
    public static readonly string[] ThemeNames = { "보라 동굴", "모래 사막", "얼음 설원", "불꽃 화산", "어둠 숲" };
    static readonly Color32[] ThemeGround = { new Color32(0x45, 0x3B, 0x68, 255), new Color32(0x9C, 0x7A, 0x48, 255),
        new Color32(0x5E, 0x8F, 0xB0, 255), new Color32(0x5A, 0x24, 0x20, 255), new Color32(0x1F, 0x3A, 0x2A, 255) };
    static readonly Color32[] ThemeRock = { new Color32(0x56, 0x4B, 0x80, 255), new Color32(0xB8, 0x95, 0x5E, 255),
        new Color32(0xC8, 0xE0, 0xEE, 255), new Color32(0x8A, 0x33, 0x1E, 255), new Color32(0x2C, 0x52, 0x3A, 255) };
    static readonly Color32[] ThemeFormation = { new Color32(0x2E, 0x27, 0x47, 255), new Color32(0x6E, 0x55, 0x32, 255),
        new Color32(0x3C, 0x60, 0x7A, 255), new Color32(0x36, 0x14, 0x12, 255), new Color32(0x12, 0x24, 0x1A, 255) };

    public static string ThemeName(int tier) => ThemeNames[(tier - 1) % ThemeNames.Length];

    public bool InBattle { get; private set; }
    public int Tier { get; private set; }
    public int Stage { get; private set; }
    public long EarnedGold => GameState.I.gold - goldAtStart;

    public event Action<bool> OnResult;          // true = 단계 클리어, false = 시간 초과

    readonly List<NumberBlock> shooters = new List<NumberBlock>();
    long goldAtStart;

    void Awake()
    {
        Fx.circle = circleSprite;
        waves.OnStageClear += StageCleared;
        waves.OnTimeOut += () => Finish(false);
    }

    void Start()
    {
        ShowHome(true);
    }

    // ---------- 입장 / 나가기
    public void StartBattle(int tier)
    {
        Tier = tier;
        Stage = 1;
        InBattle = true;
        goldAtStart = GameState.I.gold;
        ShowHome(false);
        ApplyTheme(tier);
        BuildFormation();
        waves.Begin(Tier, Stage);
    }

    public void ExitBattle()
    {
        StopAllCoroutines();
        waves.StopAll();
        foreach (NumberBlock s in shooters) if (s != null) Destroy(s.gameObject);
        shooters.Clear();
        InBattle = false;
        ShowHome(true);
        GameState.I.Save();
    }

    void ShowHome(bool home)
    {
        field.gameObject.SetActive(home);
        homeGround.SetActive(home);
        battleGround.SetActive(!home);
        cam.backgroundColor = home ? homeColor : battleColor;
    }

    void ApplyTheme(int tier)
    {
        int t = (tier - 1) % ThemeNames.Length;
        foreach (SpriteRenderer sr in battleGround.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr.name == "Ground") sr.color = ThemeGround[t];
            else if (sr.name == "Rock") sr.color = ThemeRock[t];
            else if (sr.name == "Formation") sr.color = ThemeFormation[t];
        }
        cam.backgroundColor = ThemeGround[t];
    }

    // ---------- [알고리즘: 정렬] 큰 숫자부터 줄 세우기
    void BuildFormation()
    {
        var levels = new List<int>();
        foreach (NumberBlock b in field.Blocks) levels.Add(b.Level);
        levels.Sort((a, b) => b.CompareTo(a));                  // 내림차순: 맨 윗줄 왼쪽이 가장 큰 숫자

        for (int i = 0; i < levels.Count; i++)
        {
            int row = i / perRow, col = i % perRow;
            int inThisRow = Mathf.Min(perRow, levels.Count - row * perRow);
            float x = (col - (inThisRow - 1) / 2f) * spacing;
            float y = topY - row * spacing;                       // 맨 윗줄부터 아래로: 큰 숫자가 몬스터와 가까운 위쪽 줄
            NumberBlock s = Instantiate(field.blockPrefab, new Vector3(x, y, 0f), Quaternion.identity, transform);
            s.transform.localScale = Vector3.one * shooterScale;
            Destroy(s.GetComponent<Collider2D>());
            s.SetLevel(levels[i]);
            s.Rest = s.transform.position;                       // 이 자리에 머문다
            s.attackTimer = UnityEngine.Random.Range(0f, 0.15f);  // 거의 동시에 한꺼번에 던지기
            shooters.Add(s);
        }
    }

    // ---------- 공격
    void Update()
    {
        if (!InBattle || !waves.Running) return;
        IReadOnlyList<Monster> targets = waves.Alive;
        if (targets.Count == 0) return;

        GameState g = GameState.I;
        for (int i = 0; i < shooters.Count; i++)
        {
            NumberBlock s = shooters[i];
            s.attackTimer -= Time.deltaTime;
            if (s.attackTimer > 0f) continue;

            Monster t = TargetFinder.Nearest(s.transform.position, targets);   // 최솟값 탐색
            if (t == null) return;
            s.attackTimer = attackInterval * g.AttackInterval;              // 공격 속도 강화

            // 치명타: 확률에 걸리면 피해 x치명타 배율
            bool crit = UnityEngine.Random.value < g.CritChance;
            float dmg = g.Damage(s.Level) * (crit ? g.CritMultiplier : 1f);

            // 숫자 단계별 공격 차이: 5단계 구간마다 탄이 커지고, 16 이상은 범위 공격
            int tier = (s.Level - 1) / 5;                                   // 0: 1~5, 1: 6~10, ... 5: 26~30
            float splash = tier >= 3 ? 0.9f + 0.3f * (tier - 3) : 0f;

            Projectile p = Instantiate(projectilePrefab, s.transform.position, Quaternion.identity);
            p.transform.localScale = Vector3.one * (0.32f + 0.05f * tier);
            p.GetComponent<SpriteRenderer>().sprite = s.body.sprite;              // 그 숫자의 표창 모양으로 날아간다
            p.Launch(t, dmg, NumberBlock.ColorOf(s.Level), crit, splash, waves);
        }
    }

    // ---------- 스테이지 진행
    void StageCleared()
    {
        if (Stage >= WaveManager.StagesPerTier)
        {
            if (Tier + 1 > GameState.I.huntTier) GameState.I.huntTier = Tier + 1;   // 다음 사냥터 열기
            Finish(true);
            return;
        }
        StartCoroutine(NextStage());
    }

    IEnumerator NextStage()
    {
        yield return new WaitForSeconds(0.6f);
        Stage++;
        waves.Begin(Tier, Stage);
    }

    void Finish(bool cleared)
    {
        GameState.I.Save();
        OnResult?.Invoke(cleared);
    }
}