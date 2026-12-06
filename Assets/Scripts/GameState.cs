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
    public int[] upLevel = new int[7];                         // 강화 7종 (아래 UpNames)
    public int[] numUp = new int[NumberBlock.MaxLevel + 1];    // 숫자별 공격력 강화 (인덱스 = 숫자)
    public bool autoOn;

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

    // 0~1은 '강화' 탭, 2~6은 '아이템' 탭
    public static readonly string[] UpNames = { "전체 공격력", "제작 단계", "보유량", "제작량", "제작 시간", "자동 제작", "자동 합치기" };
    public static readonly int[] UpMax = { 100, 9, 75, 70, 30, 30, 30 };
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
    public float CraftGauge01 => craftStock >= StockMax ? 1f : Mathf.Clamp01(craftTimer / CraftInterval);

    // 숫자 하나의 공격력 = 기본(1.8^(숫자-1)) x 숫자별 강화(+10%씩) x 전체 공격력
    public float Damage(int level)
    {
        return NumberBlock.BaseDamage(level) * (1f + 0.1f * numUp[level]) * DamageMultiplier;
    }

    void Awake()
    {
        I = this;
        Load();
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
    public long Cost(int i)
    {
        int lv = upLevel[i];
        switch (i)
        {
            case 0: return (long)(30 * Mathf.Pow(1.35f, lv));
            case 1: return (long)(500 * Mathf.Pow(3f, lv));
            case 2: return (long)(20 * Mathf.Pow(1.22f, lv));
            case 3: return (long)(15 * Mathf.Pow(1.22f, lv));
            case 4: return (long)(25 * Mathf.Pow(1.3f, lv));
            default: return (long)(80 * Mathf.Pow(1.3f, lv));
        }
    }

    public bool IsMax(int i) => upLevel[i] >= UpMax[i];
    public bool CanBuy(int i) => !IsMax(i) && gold >= Cost(i);

    public bool Buy(int i)
    {
        if (!CanBuy(i)) return false;
        gold -= Cost(i);
        upLevel[i]++;
        if ((i == 5 || i == 6) && upLevel[i] == 1) autoOn = true;     // 자동은 처음 열자마자 켠다
        Save();
        return true;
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
            default: return upLevel[6] == 0 ? "강화하면 자동으로 합치기" : AutoMergeInterval.ToString("0.0") + "초마다 자동 합치기";
        }
    }

    // ---------- 숫자별 강화
    public long NumCost(int level) => (long)(10 * Mathf.Pow(1.7f, level - 1) * Mathf.Pow(1.12f, numUp[level]));
    public bool CanBuyNum(int level) => discovered.Contains(level) && numUp[level] < NumUpMax && gold >= NumCost(level);

    public bool BuyNum(int level)
    {
        if (!CanBuyNum(level)) return false;
        gold -= NumCost(level);
        numUp[level]++;
        return true;
    }

    // ---------- 기록
    public void AddGold(long v) { gold += v; }

    public void Discover(int level)
    {
        discovered.Add(level);                     // HashSet: 이미 있으면 그냥 무시
        if (level > bestLevel) bestLevel = level;
    }

    public void OnMerged(int newLevel)
    {
        merges++;
        Discover(newLevel);
    }

    public string AchievementText()
    {
        var sb = new StringBuilder();
        Line(sb, merges >= 1, "첫 합치기");
        Line(sb, bestLevel >= 10, "숫자 10 만들기");
        Line(sb, bestLevel >= 20, "숫자 20 만들기");
        Line(sb, bossKills >= 1, "보스 처치");
        Line(sb, huntTier >= 3, "사냥터 3단계 열기 (" + Mathf.Min(huntTier, 3) + "/3)");
        Line(sb, kills >= 300, "몬스터 300마리 (" + Mathf.Min(kills, 300) + "/300)");
        return sb.ToString();
    }

    static void Line(StringBuilder sb, bool done, string name)
    {
        sb.AppendLine((done ? "[완료]  " : "[    ]  ") + name);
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
        PlayerPrefs.SetInt(P + "stock", craftStock);
        PlayerPrefs.SetInt(P + "merges", merges);
        PlayerPrefs.SetInt(P + "kills", kills);
        PlayerPrefs.SetInt(P + "bossKills", bossKills);
        PlayerPrefs.SetInt(P + "bestLevel", bestLevel);
        PlayerPrefs.SetString(P + "book", string.Join(",", discovered));
        if (field != null) PlayerPrefs.SetString(P + "layout", field.SaveLayout());
        PlayerPrefs.Save();
    }

    void Load()
    {
        long.TryParse(PlayerPrefs.GetString(P + "gold", "0"), out gold);
        huntTier = PlayerPrefs.GetInt(P + "huntTier", 1);
        ReadInts(PlayerPrefs.GetString(P + "up", ""), upLevel);
        ReadInts(PlayerPrefs.GetString(P + "numUp", ""), numUp);
        autoOn = PlayerPrefs.GetInt(P + "auto", 0) == 1 && AutoUnlocked;
        craftStock = PlayerPrefs.GetInt(P + "stock", 5);
        merges = PlayerPrefs.GetInt(P + "merges", 0);
        kills = PlayerPrefs.GetInt(P + "kills", 0);
        bossKills = PlayerPrefs.GetInt(P + "bossKills", 0);
        bestLevel = PlayerPrefs.GetInt(P + "bestLevel", 0);
        discovered.Clear();
        foreach (string s in PlayerPrefs.GetString(P + "book", "").Split(','))
            if (int.TryParse(s, out int lv)) discovered.Add(lv);
        SavedLayout = PlayerPrefs.GetString(P + "layout", "");
    }

    static void ReadInts(string text, int[] into)
    {
        string[] parts = text.Split(',');
        for (int i = 0; i < into.Length && i < parts.Length; i++)
            if (int.TryParse(parts[i], out int v)) into[i] = v;
    }

    static readonly string[] Keys =
        { "gold", "huntTier", "up", "numUp", "auto", "stock", "merges", "kills", "bossKills", "bestLevel", "book", "layout" };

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
