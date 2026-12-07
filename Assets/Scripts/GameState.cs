using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// 게임 전체 진행 상태: 골드, 제작 횟수, 강화, 사냥터 단계, 도감, 업적, 저장/불러오기.
// 어디서나 GameState.I 로 접근한다 (싱글턴).
public class GameState : MonoBehaviour
{
    public static GameState I { get; private set; }

    public MergeField field;

    [Header("진행")]
    public long gold;
    public int huntTier = 1;                                   // 열린 사냥터 최고 단계
    public int[] upLevel = new int[10];                        // 강화 10종 (아래 UpNames)
    public int[] numUp = new int[NumberBlock.MaxLevel + 1];    // 숫자별 공격력 강화 (인덱스 = 숫자)
    public bool autoOn;
    public bool autoSort = true;                               // 정렬 ON: 항상 큰 숫자부터 줄 세우기

    [Header("제작")]
    public int craftStock = 5;                                 // 지금 만들 수 있는 횟수 (최대 StockMax)
    float craftTimer;

    [Header("기록")]
    public int merges;
    public int kills;
    public int bossKills;
    public int bestLevel;
    public readonly HashSet<int> discovered = new HashSet<int>();   // [Hash] 만든 적 있는 숫자 (도감)

    public string SavedLayout { get; private set; }

    // 0, 1, 7, 8, 9는 '강화' 탭, 2~6은 '아이템' 탭
    public static readonly string[] UpNames =
        { "전체 공격력", "제작 단계", "보유량", "제작량", "제작 시간", "자동 제작", "자동 합치기", "치명타 확률", "치명타 피해", "공격 속도" };
    public static readonly int[] UpMax = { 100, 9, 75, 70, 30, 30, 30, 50, 50, 30 };

    // 알림 (새 숫자 첫 달성 보상 등). GameUI가 받아서 화면에 띄운다
    public static event Action<string> OnNotice;

    // 우편함: 오프라인(방치) 보상이 쌓이는 곳. '받기'를 눌러야 들어온다
    public const float OfflineCapHours = 8f;
    [HideInInspector] public float mailSeconds;
    [HideInInspector] public long mailGold;
    [HideInInspector] public int mailStock;
    public bool HasMail => mailGold > 0 || mailStock > 0;
    [HideInInspector] public bool mailArrived;     // 이번 실행에서 새로 도착했는지 (알림용)
    bool loading;

    // 업적: 목표를 채우면 '받기'로 골드 보상. 받은 업적은 비트로 기록 (achClaimed)
    public static readonly string[] AchNames =
        { "첫 합치기", "숫자 10 만들기", "숫자 20 만들기", "보스 처치", "사냥터 3단계 열기",
          "몬스터 100마리 처치", "몬스터 1000마리 처치", "몬스터 5000마리 처치" };
    static readonly int[] AchGoals = { 1, 10, 20, 1, 3, 100, 1000, 5000 };
    static readonly long[] AchRewards = { 50, 2000, 500000, 3000, 20000, 500, 20000, 300000 };
    [HideInInspector] public int achClaimed;
    public const int NumUpMax = 100;

    const string P = "ng3_";           // 저장 키 앞에 붙는 글자
    const float AutoSaveEvery = 10f;
    float saveTimer;
    bool skipSave;

    // ---------- 강화 효과 (처음엔 작게 시작해서 아이템 강화로 늘어난다)
    public float DamageMultiplier => 1f + 0.2f * upLevel[0];                       // 단계마다 +20%
    public int SpawnLevel => 1 + upLevel[1];                                       // 1, 2, 3 ... 으로 제작
    public int HoldMax => 5 + upLevel[2];                                          // 보유량: 5 → 80
    public int StockMax => 5 + upLevel[3];                                         // 제작량: 5 → 75
    public float CraftInterval => 6f * Mathf.Pow(1f / 6f, upLevel[4] / 30f);       // 제작 시간: 6초 → 1초
    public float AutoCraftInterval => 10f * Mathf.Pow(0.15f, (upLevel[5] - 1) / 29f);   // 10초 → 1.5초
    public float AutoMergeInterval => 10f * Mathf.Pow(0.15f, (upLevel[6] - 1) / 29f);   // 10초 → 1.5초
    public bool AutoUnlocked => upLevel[5] > 0 || upLevel[6] > 0;
    public float CritChance => Mathf.Min(0.05f + 0.01f * upLevel[7], 0.6f);             // 5% → 55%
    public float CritMultiplier => 2f + 0.1f * upLevel[8];                              // x2 → x7
    public float AttackInterval => Mathf.Pow(0.97f, upLevel[9]);                        // 1초 → 0.4초
    public float CraftGauge01 => craftStock >= StockMax ? 1f : Mathf.Clamp01(craftTimer / CraftInterval);

    // 숫자 하나의 공격력 = 기본(1.8^(숫자-1)) x 숫자별 강화(+10%씩) x 전체 공격력
    public float Damage(int level)
    {
        return NumberBlock.BaseDamage(level) * (1f + 0.1f * numUp[level]) * DamageMultiplier;
    }

    void Awake()
    {
        I = this;
        loading = true;
        Load();
        loading = false;
    }

    void OnDestroy()
    {
        if (I == this) I = null;
    }

    void Update()
    {
        // 제작 횟수는 화면과 상관없이 계속 찬다
        if (craftStock < StockMax)
        {
            craftTimer += Time.deltaTime;
            if (craftTimer >= CraftInterval) { craftTimer = 0f; craftStock++; }
        }

        saveTimer += Time.deltaTime;
        if (saveTimer >= AutoSaveEvery) { saveTimer = 0f; Save(); }
        if (Application.isEditor && CheatKey()) gold += 1000;   // 에디터 테스트용: F1 = 골드 +1000
    }

    // ---------- 골드 강화
    public long Cost(int i) => CostAt(i, upLevel[i]);

    // lv 단계에서 한 단계 올리는 값
    long CostAt(int i, int lv)
    {
        switch (i)
        {
            case 0: return (long)(30 * Mathf.Pow(1.35f, lv));
            case 1: return (long)(500 * Mathf.Pow(3f, lv));
            case 2: return (long)(20 * Mathf.Pow(1.22f, lv));
            case 3: return (long)(15 * Mathf.Pow(1.22f, lv));
            case 4: return (long)(25 * Mathf.Pow(1.3f, lv));
            case 7: return (long)(50 * Mathf.Pow(1.4f, lv));
            case 8: return (long)(50 * Mathf.Pow(1.4f, lv));
            case 9: return (long)(80 * Mathf.Pow(1.45f, lv));
            default: return (long)(80 * Mathf.Pow(1.3f, lv));
        }
    }

    public bool IsMax(int i) => upLevel[i] >= UpMax[i];
    public bool CanBuy(int i) => !IsMax(i) && gold >= Cost(i);

    // 다음 n단계를 모두 올리는 값 (최대 단계까지만)
    public long CostN(int i, int n)
    {
        long sum = 0;
        for (int k = 0; k < n && upLevel[i] + k < UpMax[i]; k++) sum += CostAt(i, upLevel[i] + k);
        return sum;
    }

    public bool Buy(int i) => BuyMany(i, 1) > 0;

    // 최대 n단계까지, 골드가 되는 만큼 올린다. 올린 단계 수를 돌려준다
    public int BuyMany(int i, int n)
    {
        int bought = 0;
        while (bought < n && CanBuy(i))
        {
            gold -= Cost(i);
            upLevel[i]++;
            bought++;
            if ((i == 5 || i == 6) && upLevel[i] == 1) autoOn = true;     // 자동은 처음 열자마자 켠다
        }
        if (bought > 0) Save();
        return bought;
    }

    public string Effect(int i)
    {
        switch (i)
        {
            case 0: return "모든 숫자 공격력 x" + DamageMultiplier.ToString("0.0");
            case 1: return "숫자 " + SpawnLevel + "부터 제작";
            case 2: return "숫자를 최대 " + HoldMax + "개까지 놓기";
            case 3: return "제작 횟수 최대 " + StockMax;
            case 4: return CraftInterval.ToString("0.0") + "초마다 제작 횟수 +1";
            case 5: return upLevel[5] == 0 ? "강화하면 자동으로 제작" : AutoCraftInterval.ToString("0.0") + "초마다 자동 제작";
            case 6: return upLevel[6] == 0 ? "강화하면 자동으로 합치기" : AutoMergeInterval.ToString("0.0") + "초마다 자동 합치기";
            case 7: return "치명타 확률 " + (CritChance * 100f).ToString("0") + "%";
            case 8: return "치명타 피해 x" + CritMultiplier.ToString("0.0");
            default: return AttackInterval.ToString("0.00") + "초마다 공격";
        }
    }

    // ---------- 숫자별 강화
    public long NumCost(int level) => NumCostAt(level, numUp[level]);
    long NumCostAt(int level, int lv) => (long)(10 * Mathf.Pow(1.7f, level - 1) * Mathf.Pow(1.12f, lv));
    public bool CanBuyNum(int level) => discovered.Contains(level) && numUp[level] < NumUpMax && gold >= NumCost(level);

    public long NumCostN(int level, int n)
    {
        long sum = 0;
        for (int k = 0; k < n && numUp[level] + k < NumUpMax; k++) sum += NumCostAt(level, numUp[level] + k);
        return sum;
    }

    public bool BuyNum(int level) => BuyNumMany(level, 1) > 0;

    public int BuyNumMany(int level, int n)
    {
        int bought = 0;
        while (bought < n && CanBuyNum(level))
        {
            gold -= NumCost(level);
            numUp[level]++;
            bought++;
        }
        return bought;
    }

    // ---------- 기록
    public void AddGold(long v) { gold += v; }

    // 숫자 첫 달성 보상: 처음 만든 숫자면 골드 지급 (HashSet.Add가 true = 처음)
    public static long FirstReward(int level) => (long)(10 * Mathf.Pow(1.8f, level - 1));

    public void Discover(int level)
    {
        bool first = discovered.Add(level);        // HashSet: 이미 있으면 false
        if (level > bestLevel) bestLevel = level;
        if (first && level >= 2 && !loading)
        {
            long r = FirstReward(level);
            gold += r;
            OnNotice?.Invoke("숫자 " + level + " 첫 달성!  +" + Fx.ShortNum(r) + " 골드");
        }
    }

    public void OnMerged(int newLevel)
    {
        merges++;
        Discover(newLevel);
    }

    // ---------- 업적
    public int AchCount => AchNames.Length;
    public int AchGoal(int i) => AchGoals[i];
    public long AchReward(int i) => AchRewards[i];

    public int AchProgress(int i)
    {
        int v;
        switch (i)
        {
            case 0: v = merges; break;
            case 1: case 2: v = bestLevel; break;
            case 3: v = bossKills; break;
            case 4: v = huntTier; break;
            default: v = kills; break;
        }
        return Mathf.Min(v, AchGoals[i]);
    }

    public bool AchClaimed(int i) => (achClaimed & (1 << i)) != 0;
    public bool AchCanClaim(int i) => !AchClaimed(i) && AchProgress(i) >= AchGoals[i];

    public bool AnyAchClaimable
    {
        get
        {
            for (int i = 0; i < AchNames.Length; i++) if (AchCanClaim(i)) return true;
            return false;
        }
    }

    // 업적 모두 받기: 받을 수 있는 것을 한 번에. 받은 골드 합계를 돌려준다
    public long ClaimAllAch()
    {
        long total = 0;
        for (int i = 0; i < AchNames.Length; i++)
            if (AchCanClaim(i)) { achClaimed |= 1 << i; total += AchRewards[i]; }
        gold += total;
        if (total > 0) Save();
        return total;
    }

    public bool ClaimAch(int i)
    {
        if (!AchCanClaim(i)) return false;
        achClaimed |= 1 << i;
        gold += AchRewards[i];
        Save();
        return true;
    }

    // 도감 아래 기록 한 줄
    public string StatsText() => "최고 숫자 " + bestLevel + "     처치 " + kills + "     보스 " + bossKills;

    // ---------- 우편함 받기
    public void ClaimMail()
    {
        gold += mailGold;
        craftStock = Mathf.Min(StockMax, craftStock + mailStock);
        mailGold = 0;
        mailStock = 0;
        mailSeconds = 0f;
        Save();
    }

    // ---------- 저장 / 불러오기 (PlayerPrefs)
    public void Save()
    {
        if (skipSave) return;
        PlayerPrefs.SetString(P + "gold", gold.ToString());
        PlayerPrefs.SetInt(P + "huntTier", huntTier);
        PlayerPrefs.SetString(P + "up", string.Join(",", upLevel));
        PlayerPrefs.SetString(P + "numUp", string.Join(",", numUp));
        PlayerPrefs.SetInt(P + "auto", autoOn ? 1 : 0);
        PlayerPrefs.SetInt(P + "sort", autoSort ? 1 : 0);
        PlayerPrefs.SetInt(P + "stock", craftStock);
        PlayerPrefs.SetInt(P + "merges", merges);
        PlayerPrefs.SetInt(P + "kills", kills);
        PlayerPrefs.SetInt(P + "bossKills", bossKills);
        PlayerPrefs.SetInt(P + "bestLevel", bestLevel);
        PlayerPrefs.SetString(P + "book", string.Join(",", discovered));
        if (field != null) PlayerPrefs.SetString(P + "layout", field.SaveLayout());
        PlayerPrefs.SetString(P + "time", DateTime.UtcNow.Ticks.ToString());    // 마지막 저장 시각
        PlayerPrefs.SetString(P + "mailGold", mailGold.ToString());
        PlayerPrefs.SetInt(P + "mailStock", mailStock);
        PlayerPrefs.SetFloat(P + "mailSec", mailSeconds);
        PlayerPrefs.SetInt(P + "ach", achClaimed);
        PlayerPrefs.Save();
    }

    void Load()
    {
        long.TryParse(PlayerPrefs.GetString(P + "gold", "0"), out gold);
        huntTier = PlayerPrefs.GetInt(P + "huntTier", 1);
        ReadInts(PlayerPrefs.GetString(P + "up", ""), upLevel);
        ReadInts(PlayerPrefs.GetString(P + "numUp", ""), numUp);
        autoOn = PlayerPrefs.GetInt(P + "auto", 0) == 1 && AutoUnlocked;
        autoSort = PlayerPrefs.GetInt(P + "sort", 1) == 1;
        craftStock = PlayerPrefs.GetInt(P + "stock", 5);
        merges = PlayerPrefs.GetInt(P + "merges", 0);
        kills = PlayerPrefs.GetInt(P + "kills", 0);
        bossKills = PlayerPrefs.GetInt(P + "bossKills", 0);
        bestLevel = PlayerPrefs.GetInt(P + "bestLevel", 0);
        discovered.Clear();
        foreach (string s in PlayerPrefs.GetString(P + "book", "").Split(','))
            if (int.TryParse(s, out int lv)) discovered.Add(lv);
        SavedLayout = PlayerPrefs.GetString(P + "layout", "");
        long.TryParse(PlayerPrefs.GetString(P + "mailGold", "0"), out mailGold);
        mailStock = PlayerPrefs.GetInt(P + "mailStock", 0);
        mailSeconds = PlayerPrefs.GetFloat(P + "mailSec", 0f);
        achClaimed = PlayerPrefs.GetInt(P + "ach", 0);
        CalcOffline();
    }

    // ---------- 오프라인 보상: 마지막 저장 뒤 지난 시간만큼 (최대 8시간)
    void CalcOffline()
    {
        if (!long.TryParse(PlayerPrefs.GetString(P + "time", ""), out long ticks)) return;
        double sec = (DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc)).TotalSeconds;
        if (sec < 60) return;                                                  // 1분 미만은 무시
        float capped = (float)Math.Min(sec, OfflineCapHours * 3600.0);         // 방치 시간 제한

        // 제작 횟수: 제작 시간마다 1개 (받을 때 최대치까지만)
        mailStock += Mathf.Min(StockMax, (int)(capped / CraftInterval));

        // 골드: 1분당 (2 + 최고 숫자) x 사냥터 단계 보너스
        float perMin = (2 + bestLevel) * Mathf.Pow(1.1f, (huntTier - 1) * 10);
        mailGold += (long)(perMin * capped / 60f);
        mailSeconds = Mathf.Min(mailSeconds + capped, OfflineCapHours * 3600f);
        mailArrived = true;
    }

    static void ReadInts(string text, int[] into)
    {
        string[] parts = text.Split(',');
        for (int i = 0; i < into.Length && i < parts.Length; i++)
            if (int.TryParse(parts[i], out int v)) into[i] = v;
    }

    static readonly string[] Keys =
        { "gold", "huntTier", "up", "numUp", "auto", "sort", "stock", "merges", "kills", "bossKills", "bestLevel", "book", "layout", "time", "mailGold", "mailStock", "mailSec", "ach" };

    public static void DeleteSave()
    {
        foreach (string k in Keys) PlayerPrefs.DeleteKey(P + k);
        PlayerPrefs.Save();
    }

    [ContextMenu("저장 초기화")]
    void ResetSaveMenu() { DeleteSave(); Debug.Log("NumberGrow 저장을 지웠습니다."); }

    // 도감 창의 '처음부터' 버튼
    public void ResetAndReload()
    {
        skipSave = true;
        DeleteSave();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void OnApplicationPause(bool paused) { if (paused) Save(); }
    void OnApplicationQuit() { Save(); }

    bool CheatKey()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.F1);
#endif
    }
}
