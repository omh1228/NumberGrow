using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

// 화면 UI를 코드로 만든다 (기준 해상도 1080x1920 세로).
// 합치기 화면: 위 골드/보유 수, 아래 제작 게이지와 버튼 6개 (강화, 도감, 전투, 자동, 정렬, 제작)
// 전투 화면: 사냥터 단계와 STAGE, 남은 시간, 나가기
// 창: 강화(숫자 / 강화 / 아이템), 도감(숫자 30개 + 업적), 사냥터 선택, 전투 결과
public class GameUI : MonoBehaviour
{
    public BlockSpawner spawner;
    public MergeField field;
    public BattleManager battle;

    static readonly Color Dark = new Color32(0x1E, 0x1B, 0x2E, 235);
    static readonly Color RowColor = new Color32(0x34, 0x30, 0x4F, 255);
    static readonly Color Green = new Color32(0x4C, 0xAF, 0x50, 255);
    static readonly Color Blue = new Color32(0x3A, 0x7B, 0xD5, 255);
    static readonly Color Purple = new Color32(0x8E, 0x44, 0xAD, 255);
    static readonly Color Orange = new Color32(0xE0, 0x8A, 0x00, 255);
    static readonly Color Gray = new Color32(0x6B, 0x72, 0x7B, 255);
    static readonly Color Red = new Color32(0xC0, 0x39, 0x2B, 255);
    static readonly Color Gold = new Color32(0xFF, 0xD2, 0x3F, 255);

    Font font;
    GameObject homeGroup, battleGroup;
    Text goldText, rightText, msgText, gaugeText, autoText, craftText;
    Image autoImage;
    RectTransform gaugeFill, timeFill;
    Text stageText;

    GameObject upPanel, bookPanel, huntPanel, resultPanel;
    GameObject[] tabLists = new GameObject[3];             // 0 숫자, 1 강화, 2 아이템
    Image[] tabImgs = new Image[3];

    readonly Image[] numSquares = new Image[NumberBlock.MaxLevel + 1];
    readonly Text[] numLabels = new Text[NumberBlock.MaxLevel + 1];
    readonly Text[] numInfo = new Text[NumberBlock.MaxLevel + 1];
    readonly Text[] numCost = new Text[NumberBlock.MaxLevel + 1];
    readonly Button[] numButtons = new Button[NumberBlock.MaxLevel + 1];
    readonly Text[] upInfo = new Text[7];
    readonly Text[] upCost = new Text[7];
    readonly Button[] upButtons = new Button[7];

    readonly Image[] bookCells = new Image[NumberBlock.MaxLevel];
    readonly Text[] bookNums = new Text[NumberBlock.MaxLevel];
    Text bookTitle, achText, resetText;

    Text huntTierText, huntInfoText;
    int selectedTier = 1;

    Text resultTitle, resultGold, resultNextText;
    bool lastCleared;

    float msgTimer;
    bool resetArmed;

    void Start()
    {
        font = Resources.Load<Font>("GameFont");
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        EnsureEventSystem();

        var canvasGo = new GameObject("Canvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        Transform root = canvasGo.transform;

        BuildTopBar(root);
        homeGroup = BuildHome(root);
        battleGroup = BuildBattleHud(root);
        BuildMessage(root);
        upPanel = BuildUpgradePanel(root);
        bookPanel = BuildBookPanel(root);
        huntPanel = BuildHuntPanel(root);
        resultPanel = BuildResultPanel(root);
        upPanel.SetActive(false);
        bookPanel.SetActive(false);
        huntPanel.SetActive(false);
        resultPanel.SetActive(false);
        ShowTab(0);

        battle.OnResult += ShowResult;
    }

    void OnDestroy()
    {
        if (battle != null) battle.OnResult -= ShowResult;
    }

    void Update()
    {
        GameState g = GameState.I;
        if (g == null || goldText == null) return;

        bool inBattle = battle.InBattle;
        homeGroup.SetActive(!inBattle);
        battleGroup.SetActive(inBattle);
        goldText.text = "골드 " + Short(g.gold);

        if (inBattle)
        {
            rightText.text = "획득 " + Short(battle.EarnedGold);
            stageText.text = "사냥터 " + battle.Tier + "단계    STAGE " + battle.Stage + " / " + WaveManager.StagesPerTier
                             + (WaveManager.IsBoss(battle.Stage) ? "  보스!" : "");
            float t = battle.waves.TimeLimit > 0f ? battle.waves.TimeLeft / battle.waves.TimeLimit : 0f;
            timeFill.anchorMax = new Vector2(Mathf.Clamp01(t), 1f);
        }
        else
        {
            rightText.text = "보유 " + field.Count + " / " + field.Capacity;
            gaugeFill.anchorMax = new Vector2(g.CraftGauge01, 1f);
            gaugeText.text = "제작 횟수 " + g.craftStock + " / " + g.StockMax + "      숫자 " + g.SpawnLevel + " 제작";
            craftText.text = "제작\n" + g.craftStock + "/" + g.StockMax;
            if (!g.AutoUnlocked) { autoText.text = "자동\n잠김"; autoImage.color = Gray; }
            else { autoText.text = g.autoOn ? "자동\nON" : "자동\nOFF"; autoImage.color = g.autoOn ? Orange : Gray; }
        }

        if (upPanel.activeSelf) RefreshUpgrades();
        if (bookPanel.activeSelf) RefreshBook();
        if (huntPanel.activeSelf) RefreshHunt();

        if (msgTimer > 0f)
        {
            msgTimer -= Time.deltaTime;
            Color c = msgText.color;
            c.a = Mathf.Clamp01(msgTimer / 0.5f);
            msgText.color = c;
        }
    }

    // ---------- 공통: 위쪽 막대, 알림
    void BuildTopBar(Transform root)
    {
        var bar = NewRect("TopBar", root);
        bar.anchorMin = new Vector2(0f, 1f);
        bar.anchorMax = new Vector2(1f, 1f);
        bar.pivot = new Vector2(0.5f, 1f);
        bar.sizeDelta = new Vector2(0f, 130f);
        bar.anchoredPosition = Vector2.zero;
        AddImage(bar, Dark);
        goldText = AddText(Box("Gold", bar, new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(520f, 100f)),
                           "", 52, TextAnchor.MiddleLeft, Gold);
        rightText = AddText(Box("Right", bar, new Vector2(1f, 0.5f), new Vector2(-40f, 0f), new Vector2(520f, 100f)),
                            "", 48, TextAnchor.MiddleRight, Color.white);
    }

    void BuildMessage(Transform root)
    {
        msgText = AddText(Box("Message", root, new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(1040f, 90f)),
                          "", 50, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0f));
        msgText.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
    }

    // ---------- 합치기 화면
    GameObject BuildHome(Transform root)
    {
        RectTransform group = Stretch("Home", root);

        var back = Box("CraftGauge", group, new Vector2(0.5f, 0f), new Vector2(0f, 172f), new Vector2(1000f, 44f));
        AddImage(back, Dark);
        gaugeFill = Stretch("Fill", back);
        gaugeFill.anchorMax = new Vector2(0f, 1f);
        AddImage(gaugeFill, new Color32(0x6F, 0xC2, 0x76, 255));
        gaugeText = AddText(Stretch("Text", back), "", 30, TextAnchor.MiddleCenter, Color.white);

        Vector2 a = new Vector2(0.5f, 0f);
        Vector2 size = new Vector2(166f, 124f);
        MakeButton(group, "강화", a, new Vector2(-440f, 30f), size, Blue, () => OpenOnly(upPanel), out _);
        MakeButton(group, "도감", a, new Vector2(-264f, 30f), size, Purple, () => OpenOnly(bookPanel), out _);
        MakeButton(group, "전투", a, new Vector2(-88f, 30f), size, Red,
                   () => { selectedTier = GameState.I.huntTier; OpenOnly(huntPanel); }, out _);
        Button auto = MakeButton(group, "자동", a, new Vector2(88f, 30f), size, Gray, OnAuto, out autoText);
        autoImage = (Image)auto.targetGraphic;
        autoText.fontSize = 34;
        MakeButton(group, "정렬", a, new Vector2(264f, 30f), size, Gray, () => field.SortByLevel(), out _);
        MakeButton(group, "제작", a, new Vector2(440f, 30f), size, Green, OnCraft, out craftText);
        craftText.fontSize = 34;
        return group.gameObject;
    }

    // ---------- 전투 화면
    GameObject BuildBattleHud(Transform root)
    {
        RectTransform group = Stretch("BattleHud", root);
        RectTransform raycastOff = group;   // 빈 영역은 클릭을 막지 않음 (Image 없음)
        stageText = AddText(Box("Stage", raycastOff, new Vector2(0f, 1f), new Vector2(30f, -150f), new Vector2(800f, 70f)),
                            "", 42, TextAnchor.MiddleLeft, Color.white);
        var back = Box("TimeBar", group, new Vector2(0f, 1f), new Vector2(30f, -230f), new Vector2(780f, 26f));
        AddImage(back, Dark);
        timeFill = Stretch("Fill", back);
        AddImage(timeFill, new Color32(0xFF, 0x7A, 0x45, 255));
        MakeButton(group, "나가기", new Vector2(1f, 1f), new Vector2(-30f, -150f), new Vector2(200f, 100f), Gray,
                   () => battle.ExitBattle(), out _);
        return group.gameObject;
    }

    // ---------- 강화 창 (숫자별 / 골드)
    GameObject BuildUpgradePanel(Transform root)
    {
        RectTransform dim = Stretch("UpgradePanel", root);
        AddImage(dim, new Color(0f, 0f, 0f, 0.6f));                      // 뒤쪽 클릭 막기
        RectTransform win = Box("Window", dim, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980f, 1520f));
        AddImage(win, Dark);

        string[] tabNames = { "숫자", "강화", "아이템" };
        for (int t = 0; t < 3; t++)
        {
            int tab = t;
            tabImgs[t] = (Image)MakeButton(win, tabNames[t], new Vector2(0.5f, 1f), new Vector2(-310f + t * 310f, -30f),
                                           new Vector2(290f, 100f), Gray, () => ShowTab(tab), out _).targetGraphic;
        }

        // 숫자별 강화: 30부터 1까지 스크롤 목록
        RectTransform content;
        tabLists[0] = BuildScroll(win, new Vector2(0f, -150f), new Vector2(940f, 1200f), out content).gameObject;
        for (int lv = NumberBlock.MaxLevel; lv >= 1; lv--)
        {
            int level = lv;
            RectTransform row = Row(content, 150f);
            RectTransform sq = Box("Square", row, new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(116f, 116f));
            numSquares[lv] = AddImage(sq, Color.gray);
            numLabels[lv] = AddText(Stretch("Num", sq), "?", 50, TextAnchor.MiddleCenter, Color.white);
            numInfo[lv] = AddText(Box("Info", row, new Vector2(0f, 0.5f), new Vector2(156f, 0f), new Vector2(480f, 130f)),
                                  "", 34, TextAnchor.MiddleLeft, Color.white);
            numButtons[lv] = MakeButton(row, "", new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(250f, 116f), Green,
                                        () => OnBuyNum(level), out numCost[lv]);
            numCost[lv].fontSize = 34;
        }

        // 강화 탭 (0~1), 아이템 탭 (2~6)
        tabLists[1] = BuildUpgradeList(win, 0, 1);
        tabLists[2] = BuildUpgradeList(win, 2, 6);

        MakeButton(win, "닫기", new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(300f, 110f), Gray,
                   () => dim.gameObject.SetActive(false), out _);
        return dim.gameObject;
    }

    GameObject BuildUpgradeList(RectTransform win, int from, int to)
    {
        GameObject list = BuildScroll(win, new Vector2(0f, -150f), new Vector2(940f, 1200f), out RectTransform content).gameObject;
        for (int i = from; i <= to; i++)
        {
            int idx = i;
            RectTransform row = Row(content, 190f);
            upInfo[i] = AddText(Box("Info", row, new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(580f, 170f)),
                                "", 36, TextAnchor.MiddleLeft, Color.white);
            upButtons[i] = MakeButton(row, "", new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(260f, 130f), Green,
                                      () => OnBuy(idx), out upCost[i]);
            upCost[i].fontSize = 34;
        }
        return list;
    }

    void ShowTab(int tab)
    {
        for (int t = 0; t < 3; t++)
        {
            tabLists[t].SetActive(t == tab);
            tabImgs[t].color = t == tab ? Blue : Gray;
        }
    }

    // ---------- 도감 창
    GameObject BuildBookPanel(Transform root)
    {
        RectTransform dim = Stretch("BookPanel", root);
        AddImage(dim, new Color(0f, 0f, 0f, 0.6f));
        RectTransform win = Box("Window", dim, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960f, 1500f));
        AddImage(win, Dark);
        bookTitle = AddText(Box("Title", win, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(900f, 90f)),
                            "도감", 64, TextAnchor.MiddleCenter, Gold);

        for (int i = 0; i < NumberBlock.MaxLevel; i++)        // 6 x 5 칸
        {
            int c = i % 6, r = i / 6;
            RectTransform cell = Box("Cell" + (i + 1), win, new Vector2(0.5f, 1f),
                                     new Vector2(-380f + c * 152f, -140f - r * 152f), new Vector2(140f, 140f));
            bookCells[i] = AddImage(cell, Color.gray);
            bookNums[i] = AddText(Stretch("Num", cell), "?", 52, TextAnchor.MiddleCenter, Color.white);
        }

        achText = AddText(Box("Achievements", win, new Vector2(0.5f, 1f), new Vector2(0f, -920f), new Vector2(860f, 400f)),
                          "", 38, TextAnchor.UpperLeft, Color.white);
        achText.lineSpacing = 1.15f;

        MakeButton(win, "처음부터", new Vector2(0f, 0f), new Vector2(30f, 30f), new Vector2(320f, 110f), Red, OnReset, out resetText);
        resetText.fontSize = 32;
        MakeButton(win, "닫기", new Vector2(1f, 0f), new Vector2(-30f, 30f), new Vector2(300f, 110f), Gray,
                   () => { resetArmed = false; resetText.text = "처음부터"; dim.gameObject.SetActive(false); }, out _);
        return dim.gameObject;
    }

    // ---------- 사냥터 선택 창
    GameObject BuildHuntPanel(Transform root)
    {
        RectTransform dim = Stretch("HuntPanel", root);
        AddImage(dim, new Color(0f, 0f, 0f, 0.6f));
        RectTransform win = Box("Window", dim, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 860f));
        AddImage(win, Dark);
        AddText(Box("Title", win, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(840f, 90f)),
                "사냥터", 64, TextAnchor.MiddleCenter, Gold);

        MakeButton(win, "<", new Vector2(0.5f, 1f), new Vector2(-300f, -160f), new Vector2(140f, 120f), Gray,
                   () => selectedTier = Mathf.Max(1, selectedTier - 1), out _);
        MakeButton(win, ">", new Vector2(0.5f, 1f), new Vector2(300f, -160f), new Vector2(140f, 120f), Gray,
                   () => selectedTier = Mathf.Min(GameState.I.huntTier, selectedTier + 1), out _);
        huntTierText = AddText(Box("Tier", win, new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(400f, 120f)),
                               "", 60, TextAnchor.MiddleCenter, Color.white);
        huntInfoText = AddText(Box("Info", win, new Vector2(0.5f, 1f), new Vector2(0f, -320f), new Vector2(820f, 300f)),
                               "", 36, TextAnchor.UpperCenter, Color.white);
        huntInfoText.lineSpacing = 1.2f;

        MakeButton(win, "닫기", new Vector2(0f, 0f), new Vector2(40f, 40f), new Vector2(300f, 120f), Gray,
                   () => dim.gameObject.SetActive(false), out _);
        MakeButton(win, "입장", new Vector2(1f, 0f), new Vector2(-40f, 40f), new Vector2(380f, 120f), Red, OnEnter, out _);
        return dim.gameObject;
    }

    void RefreshHunt()
    {
        GameState g = GameState.I;
        huntTierText.text = selectedTier + "단계";
        huntInfoText.text = "STAGE 1 ~ " + WaveManager.StagesPerTier + "   (" + WaveManager.StagesPerTier + "은 보스)\n"
                          + "스테이지마다 20초, 보스는 40초\n"
                          + "데려가는 숫자 " + field.Count + "개\n"
                          + "열린 사냥터: " + g.huntTier + "단계까지";
    }

    // ---------- 전투 결과 창
    GameObject BuildResultPanel(Transform root)
    {
        RectTransform dim = Stretch("ResultPanel", root);
        AddImage(dim, new Color(0f, 0f, 0f, 0.6f));
        RectTransform win = Box("Window", dim, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(880f, 640f));
        AddImage(win, Dark);
        resultTitle = AddText(Box("Title", win, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(840f, 100f)),
                              "", 56, TextAnchor.MiddleCenter, Gold);
        resultGold = AddText(Box("Gold", win, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(840f, 200f)),
                             "", 42, TextAnchor.UpperCenter, Color.white);
        MakeButton(win, "나가기", new Vector2(0f, 0f), new Vector2(40f, 40f), new Vector2(340f, 120f), Gray,
                   () => { dim.gameObject.SetActive(false); battle.ExitBattle(); }, out _);
        MakeButton(win, "", new Vector2(1f, 0f), new Vector2(-40f, 40f), new Vector2(340f, 120f), Red,
                   OnResultNext, out resultNextText);
        return dim.gameObject;
    }

    void ShowResult(bool cleared)
    {
        lastCleared = cleared;
        resultTitle.text = cleared ? "사냥터 " + battle.Tier + "단계 클리어!" : "시간 초과";
        resultGold.text = (cleared ? "보스까지 모두 잡았어요\n" : "STAGE " + battle.Stage + "에서 멈췄어요\n")
                        + "획득 골드  " + Short(battle.EarnedGold);
        resultNextText.text = cleared ? "다음 단계" : "다시 도전";
        resultPanel.SetActive(true);
    }

    void OnResultNext()
    {
        resultPanel.SetActive(false);
        int tier = lastCleared ? battle.Tier + 1 : battle.Tier;
        battle.ExitBattle();
        battle.StartBattle(tier);
    }

    // ---------- 갱신
    void RefreshUpgrades()
    {
        GameState g = GameState.I;
        if (tabLists[0].activeSelf)
        {
            for (int lv = 1; lv <= NumberBlock.MaxLevel; lv++)
            {
                bool has = g.discovered.Contains(lv);
                numSquares[lv].color = has ? NumberBlock.ColorOf(lv) : new Color(1f, 1f, 1f, 0.08f);
                numLabels[lv].text = has ? lv.ToString() : "?";
                numInfo[lv].text = has
                    ? "숫자 " + lv + "   Lv " + g.numUp[lv] + "\n공격력 " + Fx.ShortNum(g.Damage(lv))
                    : "아직 못 만든 숫자";
                bool max = g.numUp[lv] >= GameState.NumUpMax;
                numCost[lv].text = !has ? "-" : max ? "최대" : Short(g.NumCost(lv)) + " 골드";
                numButtons[lv].interactable = g.CanBuyNum(lv);
            }
        }
        else
        {
            for (int i = 0; i < 7; i++)
            {
                upInfo[i].text = GameState.UpNames[i] + "   Lv " + g.upLevel[i] + "/" + GameState.UpMax[i] + "\n" + g.Effect(i);
                upCost[i].text = g.IsMax(i) ? "최대" : Short(g.Cost(i)) + " 골드";
                upButtons[i].interactable = g.CanBuy(i);
            }
        }
    }

    void RefreshBook()
    {
        GameState g = GameState.I;
        for (int i = 0; i < NumberBlock.MaxLevel; i++)
        {
            int lv = i + 1;
            bool has = g.discovered.Contains(lv);
            bookCells[i].color = has ? NumberBlock.ColorOf(lv) : new Color(1f, 1f, 1f, 0.08f);
            bookNums[i].text = has ? lv.ToString() : "?";
        }
        bookTitle.text = "도감  " + g.discovered.Count + " / " + NumberBlock.MaxLevel;
        achText.text = "업적\n" + g.AchievementText();
    }

    // ---------- 버튼 동작
    void OpenOnly(GameObject panel)
    {
        upPanel.SetActive(panel == upPanel);
        bookPanel.SetActive(panel == bookPanel);
        huntPanel.SetActive(panel == huntPanel);
    }

    void OnCraft()
    {
        if (spawner.Craft() > 0) return;
        ShowMessage(GameState.I.craftStock <= 0 ? "제작 횟수가 없어요. 잠시 기다려요" : "자리가 꽉 찼어요. 합쳐서 비워요");
    }

    void OnAuto()
    {
        GameState g = GameState.I;
        if (!g.AutoUnlocked) { ShowMessage("아이템에서 자동 제작이나 자동 합치기를 먼저 강화해요"); return; }
        g.autoOn = !g.autoOn;
    }

    void OnEnter()
    {
        if (field.Count == 0) { ShowMessage("데려갈 숫자가 없어요"); return; }
        huntPanel.SetActive(false);
        battle.StartBattle(selectedTier);
    }

    void OnBuy(int i)
    {
        if (GameState.I.Buy(i)) ShowMessage(GameState.UpNames[i] + " 강화!");
        else ShowMessage("골드가 부족해요");
    }

    void OnBuyNum(int level)
    {
        if (!GameState.I.BuyNum(level)) ShowMessage("골드가 부족해요");
    }

    void OnReset()
    {
        if (!resetArmed)
        {
            resetArmed = true;
            resetText.text = "한 번 더 누르면\n초기화";
            return;
        }
        GameState.I.ResetAndReload();
    }

    public void ShowMessage(string s)
    {
        if (msgText == null) return;
        msgText.text = s;
        msgTimer = 2f;
        Color c = msgText.color;
        c.a = 1f;
        msgText.color = c;
    }

    public static string Short(long v) => Fx.ShortNum(v);

    // ---------- UI 도우미
    static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    // anchor와 pivot을 같게 둔다: anchor가 (0.5, 0)이면 아래 가운데를 기준으로 pos만큼 떨어진 곳
    static RectTransform Box(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        RectTransform rt = NewRect(name, parent);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    static RectTransform Stretch(string name, Transform parent)
    {
        RectTransform rt = NewRect(name, parent);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    // 세로 스크롤 목록: 안쪽 content에 Row를 넣으면 위에서부터 쌓인다
    static RectTransform BuildScroll(Transform parent, Vector2 pos, Vector2 size, out RectTransform content)
    {
        RectTransform view = Box("Scroll", parent, new Vector2(0.5f, 1f), pos, size);
        AddImage(view, new Color(0f, 0f, 0f, 0.15f));
        view.gameObject.AddComponent<RectMask2D>();

        content = NewRect("Content", view);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 12f;
        layout.padding = new RectOffset(10, 10, 10, 10);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = view;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 60f;
        return view;
    }

    static RectTransform Row(RectTransform content, float height)
    {
        RectTransform row = NewRect("Row", content);
        AddImage(row, RowColor);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        return row;
    }

    static Image AddImage(RectTransform rt, Color c)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.color = c;
        return img;
    }

    Text AddText(RectTransform rt, string s, int size, TextAnchor align, Color c)
    {
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.text = s;
        t.fontSize = size;
        t.alignment = align;
        t.color = c;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    Button MakeButton(Transform parent, string s, Vector2 anchor, Vector2 pos, Vector2 size, Color c,
                      UnityAction onClick, out Text label)
    {
        RectTransform rt = Box("Button " + s, parent, anchor, pos, size);
        Image img = AddImage(rt, c);
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(onClick);
        label = AddText(Stretch("Label", rt), s, 40, TextAnchor.MiddleCenter, Color.white);
        return b;
    }
}
