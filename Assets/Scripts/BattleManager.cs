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
    public float shooterScale = 0.55f;
    public float bottomY = -6.9f;
    public float attackInterval = 1f;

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

    // ---------- [알고리즘: 정렬] 큰 숫자부터 줄 세우기
    void BuildFormation()
    {
        var levels = new List<int>();
        foreach (NumberBlock b in field.Blocks) levels.Add(b.Level);
        levels.Sort((a, b) => b.CompareTo(a));                  // 내림차순: 맨 윗줄 왼쪽이 가장 큰 숫자

        int rows = (levels.Count + perRow - 1) / perRow;
        for (int i = 0; i < levels.Count; i++)
        {
            int row = i / perRow, col = i % perRow;
            int inThisRow = Mathf.Min(perRow, levels.Count - row * perRow);
            float x = (col - (inThisRow - 1) / 2f) * spacing;
            float y = bottomY + (rows - 1 - row) * spacing;      // 큰 숫자가 위쪽 줄 (몬스터와 가까움)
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
            s.attackTimer = attackInterval;

            Projectile p = Instantiate(projectilePrefab, s.transform.position, Quaternion.identity);
            p.Launch(t, g.Damage(s.Level), NumberBlock.ColorOf(s.Level));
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
