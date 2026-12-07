using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// 메뉴 NumberGrow > 씬 구성 (전체) 한 번이면
// 그림(Art), 프리팹(Prefabs), 게임 씬(Scenes/Game.unity), 빌드 설정까지 만든다. 여러 번 눌러도 덮어쓴다.
public static class NumberGrowSetup
{
    const string ArtDir = "Assets/Art";
    const string PrefabDir = "Assets/Prefabs";
    const string SceneDir = "Assets/Scenes";
    const string ScenePath = SceneDir + "/Game.unity";

    [MenuItem("NumberGrow/씬 구성 (전체)")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(ArtDir);
        Directory.CreateDirectory(PrefabDir);
        Directory.CreateDirectory(SceneDir);
        AssetDatabase.Refresh();

        // 1) 그림: 둥근 네모, 원, 흰 네모
        Sprite rounded = MakeSprite(ArtDir + "/Rounded.png", 64, RoundedAlpha);
        Sprite circle = MakeSprite(ArtDir + "/Circle.png", 64, CircleAlpha);
        Sprite white = MakeSprite(ArtDir + "/White.png", 8, (x, y, s) => 1f);
        Sprite diamond = MakeSprite(ArtDir + "/Diamond.png", 64, DiamondAlpha);
        Sprite horn = MakeSprite(ArtDir + "/Horn.png", 64, HornAlpha);

        // 표창 6종: 5단계 구간마다 날 개수가 늘어난다 (가운데가 밝고 날 끝으로 갈수록 어두워짐)
        int[] points = { 4, 5, 6, 8, 10, 12 };
        float[] inner = { 0.30f, 0.38f, 0.45f, 0.52f, 0.58f, 0.64f };
        var stars = new Sprite[points.Length];
        for (int i = 0; i < points.Length; i++)
            stars[i] = MakeSprite(ArtDir + "/Star" + i + ".png", 128, StarAlpha(points[i], inner[i]), StarShade);

        // 2) 프리팹
        NumberBlock blockPrefab = MakeBlockPrefab(stars, circle);
        Monster monsterPrefab = MakeMonsterPrefab(circle, white, horn);
        Projectile projectilePrefab = MakeProjectilePrefab(stars[0]);

        // 3) 씬
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 8f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(0x2F, 0x55, 0x2E, 255);
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        camGo.AddComponent<AudioListener>();

        UnityEngine.Random.InitState(7);
        GameObject homeGround = MakeHomeGround(white, circle, rounded);
        GameObject battleGround = MakeBattleGround(white, circle);

        var stateGo = new GameObject("GameState");
        var state = stateGo.AddComponent<GameState>();

        // 합치기 필드: 10 x 8 = 최대 80개, 칸은 보이지 않음
        var fieldGo = new GameObject("Field");
        fieldGo.transform.position = new Vector3(0f, 1.0f, 0f);
        var field = fieldGo.AddComponent<MergeField>();
        field.columns = 10;
        field.rows = 8;
        field.cellSize = 0.8f;
        field.blockPrefab = blockPrefab;
        field.cellSprite = null;
        var spawner = fieldGo.AddComponent<BlockSpawner>();
        spawner.field = field;
        spawner.portal = new Vector3(0f, -4.6f, 0f);
        var drag = fieldGo.AddComponent<DragController>();
        drag.field = field;
        drag.cam = cam;
        var auto = fieldGo.AddComponent<AutoMerger>();
        auto.field = field;
        state.field = field;

        // 전투
        var battleGo = new GameObject("Battle");
        var waves = battleGo.AddComponent<WaveManager>();
        waves.monsterPrefab = monsterPrefab;
        waves.fastSprite = diamond;
        waves.tankSprite = rounded;
        var battle = battleGo.AddComponent<BattleManager>();
        battle.field = field;
        battle.waves = waves;
        battle.projectilePrefab = projectilePrefab;
        battle.circleSprite = circle;
        battle.homeGround = homeGround;
        battle.battleGround = battleGround;
        battle.cam = cam;

        var uiGo = new GameObject("UI");
        var ui = uiGo.AddComponent<GameUI>();
        ui.spawner = spawner;
        ui.field = field;
        ui.battle = battle;
        ui.coinSprite = circle;
        ui.tierSprites = stars;

        EditorSceneManager.SaveScene(scene, ScenePath);

        // 4) 빌드 설정: 이 씬 하나, 세로 창 540x960
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        PlayerSettings.productName = "NumberGrow";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 540;
        PlayerSettings.defaultScreenHeight = 960;
        PlayerSettings.resizableWindow = true;

        Debug.Log("NumberGrow: 씬 구성 완료 → " + ScenePath + "  (Game 창 해상도를 1080x1920으로 두고 Play)");
    }

    // ---------- 프리팹
    static NumberBlock MakeBlockPrefab(Sprite[] stars, Sprite circle)
    {
        var go = new GameObject("NumberBlock");
        go.transform.localScale = Vector3.one * 0.74f;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = stars[0];
        var col = go.AddComponent<BoxCollider2D>();
        col.size = Vector2.one * 0.9f;
        // 가운데 어두운 원 (숫자가 잘 보이게)
        var hub = MakeChild(go.transform, "Hub", circle, Vector3.zero, Vector3.one * 0.38f, new Color(0.1f, 0.1f, 0.14f, 0.9f), 1);

        var labelGo = new GameObject("Label");
        labelGo.transform.SetParent(go.transform, false);
        labelGo.transform.localPosition = new Vector3(0f, 0f, -0.01f);
        var tm = labelGo.AddComponent<TextMesh>();
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tm.font = font;
        tm.text = "1";
        tm.fontSize = 64;
        tm.characterSize = 0.048f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontStyle = FontStyle.Bold;
        tm.color = Color.white;
        var mr = labelGo.GetComponent<MeshRenderer>();
        mr.sharedMaterial = font.material;
        mr.sortingOrder = 2;

        var nb = go.AddComponent<NumberBlock>();
        nb.body = sr;
        nb.hub = hub;
        nb.label = tm;
        nb.tierSprites = stars;
        return SavePrefab(go, PrefabDir + "/NumberBlock.prefab").GetComponent<NumberBlock>();
    }

    static Monster MakeMonsterPrefab(Sprite circle, Sprite white, Sprite horn)
    {
        var go = new GameObject("Monster");
        go.transform.localScale = Vector3.one * 0.9f;
        var body = go.AddComponent<SpriteRenderer>();
        body.sprite = circle;
        body.sortingOrder = 5;

        for (int s = -1; s <= 1; s += 2)
        {
            MakeChild(go.transform, "Eye", circle, new Vector3(0.18f * s, 0.08f, 0f), new Vector3(0.24f, 0.24f, 1f), Color.white, 6);
            MakeChild(go.transform, "Pupil", circle, new Vector3(0.18f * s, 0.05f, 0f), new Vector3(0.11f, 0.11f, 1f), Color.black, 7);
        }
        MakeChild(go.transform, "HpBack", white, new Vector3(0f, 0.7f, 0f), new Vector3(1f, 0.14f, 1f), new Color(0f, 0f, 0f, 0.6f), 8);
        var fill = MakeChild(go.transform, "HpFill", white, new Vector3(0f, 0.7f, 0f), new Vector3(1f, 0.14f, 1f), new Color(0.45f, 1f, 0.45f), 9);

        // 보스 뿔 (평소엔 꺼 둠)
        var horns = new GameObject("Horns");
        horns.transform.SetParent(go.transform, false);
        for (int s = -1; s <= 1; s += 2)
        {
            var h = MakeChild(horns.transform, "Horn", horn, new Vector3(0.3f * s, 0.42f, 0f), new Vector3(0.28f, 0.42f, 1f),
                              new Color32(0xF2, 0xE6, 0xC0, 255), 4);
            h.transform.localRotation = Quaternion.Euler(0f, 0f, -25f * s);
        }
        horns.SetActive(false);

        var m = go.AddComponent<Monster>();
        m.body = body;
        m.hpFill = fill.transform;
        m.horns = horns;
        return SavePrefab(go, PrefabDir + "/Monster.prefab").GetComponent<Monster>();
    }

    static Projectile MakeProjectilePrefab(Sprite star)
    {
        var go = new GameObject("Projectile");
        go.transform.localScale = Vector3.one * 0.32f;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = star;
        sr.sortingOrder = 20;
        go.AddComponent<Projectile>();
        return SavePrefab(go, PrefabDir + "/Projectile.prefab").GetComponent<Projectile>();
    }

    static GameObject SavePrefab(GameObject go, string path)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    // ---------- 배경
    // 합치기 화면: 숲 (가운데 밝은 풀밭, 가장자리 덤불)
    static GameObject MakeHomeGround(Sprite white, Sprite circle, Sprite rounded)
    {
        var root = new GameObject("HomeGround");
        MakeChild(root.transform, "Grass", white, Vector3.zero, new Vector3(10f, 17f, 1f), new Color32(0x3B, 0x66, 0x37, 255), -30);
        MakeChild(root.transform, "Clearing", rounded, new Vector3(0f, -0.2f, 0f), new Vector3(8.4f, 11.4f, 1f),
                  new Color32(0x4A, 0x7C, 0x42, 255), -29);
        // 숫자가 나오는 구멍 (아래 가운데)
        MakeChild(root.transform, "Portal", circle, new Vector3(0f, -4.6f, 0f), new Vector3(1.8f, 1.0f, 1f),
                  new Color32(0x3A, 0x22, 0x55, 255), -27);
        MakeChild(root.transform, "PortalIn", circle, new Vector3(0f, -4.6f, 0f), new Vector3(1.3f, 0.65f, 1f),
                  new Color32(0x6B, 0x3F, 0x9E, 255), -26);
        for (int i = 0; i < 40; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            float x = side * UnityEngine.Random.Range(4.1f, 5.0f);
            float y = UnityEngine.Random.Range(-8f, 8f);
            float r = UnityEngine.Random.Range(0.8f, 1.6f);
            Color c = Color.Lerp(new Color32(0x1E, 0x3D, 0x22, 255), new Color32(0x2B, 0x52, 0x2C, 255), UnityEngine.Random.value);
            MakeChild(root.transform, "Bush", circle, new Vector3(x, y, 0f), new Vector3(r, r, 1f), c, -28);
        }
        return root;
    }

    // 전투 화면: 보라색 사냥터 (아래쪽은 숫자들이 줄 서는 곳)
    static GameObject MakeBattleGround(Sprite white, Sprite circle)
    {
        var root = new GameObject("BattleGround");
        MakeChild(root.transform, "Ground", white, Vector3.zero, new Vector3(10f, 17f, 1f), new Color32(0x45, 0x3B, 0x68, 255), -30);
        for (int i = 0; i < 18; i++)
        {
            float x = UnityEngine.Random.Range(-4.5f, 4.5f);
            float y = UnityEngine.Random.Range(-1.5f, 7f);
            float r = UnityEngine.Random.Range(0.3f, 0.9f);
            MakeChild(root.transform, "Rock", circle, new Vector3(x, y, 0f), new Vector3(r * 1.4f, r, 1f),
                      new Color32(0x56, 0x4B, 0x80, 255), -29);
        }
        MakeChild(root.transform, "Formation", white, new Vector3(0f, -4.6f, 0f), new Vector3(10f, 5.8f, 1f),
                  new Color32(0x2E, 0x27, 0x47, 255), -28);
        root.SetActive(false);
        return root;
    }

    static SpriteRenderer MakeChild(Transform parent, string name, Sprite sprite, Vector3 pos, Vector3 scale, Color color, int order)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }

    // ---------- 그림 파일 만들기 (흰색, 투명도만 다름 → 색은 SpriteRenderer.color로)
    static Sprite MakeSprite(string path, int size, Func<int, int, int, float> alpha, Func<int, int, int, float> shade = null)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                byte v = (byte)Mathf.RoundToInt((shade != null ? shade(x, y, size) : 1f) * 255f);
                px[y * size + x] = new Color32(v, v, v, (byte)Mathf.RoundToInt(alpha(x, y, size) * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(path);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = size;          // 그림 한 장 = 1칸(1 유닛)
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = false;
        ti.filterMode = FilterMode.Bilinear;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static float RoundedAlpha(int x, int y, int size)
    {
        float r = size * 0.2f;
        float h = size / 2f;
        float dx = Mathf.Max(Mathf.Abs(x + 0.5f - h) - (h - r), 0f);
        float dy = Mathf.Max(Mathf.Abs(y + 0.5f - h) - (h - r), 0f);
        float d = Mathf.Sqrt(dx * dx + dy * dy) - r;
        return Mathf.Clamp01(0.5f - d);
    }

    // 표창: 끝이 위로 향한 points개 날을 가진 별 모양 다각형. inner = 날 사이 오목한 곳의 반지름 비율
    // 픽셀마다 4x4 지점이 다각형 안에 있는지 세어서 가장자리를 부드럽게 한다
    static Func<int, int, int, float> StarAlpha(int points, float inner)
    {
        int n = points * 2;
        var vx = new float[n];
        var vy = new float[n];
        for (int k = 0; k < n; k++)
        {
            float ang = Mathf.PI / 2f + k * Mathf.PI / points;
            float rad = k % 2 == 0 ? 1f : inner;
            vx[k] = Mathf.Cos(ang) * rad;
            vy[k] = Mathf.Sin(ang) * rad;
        }
        return (x, y, size) =>
        {
            float h = size / 2f - 1f;
            int hit = 0;
            for (int sy = 0; sy < 4; sy++)
                for (int sx = 0; sx < 4; sx++)
                {
                    float px = (x + (sx + 0.5f) / 4f - size / 2f) / h;
                    float py = (y + (sy + 0.5f) / 4f - size / 2f) / h;
                    if (Inside(px, py, vx, vy)) hit++;
                }
            return hit / 16f;
        };
    }

    // 점이 다각형 안에 있는지 (반직선 교차 횟수가 홀수면 안)
    static bool Inside(float px, float py, float[] vx, float[] vy)
    {
        bool inside = false;
        for (int i = 0, j = vx.Length - 1; i < vx.Length; j = i++)
        {
            if ((vy[i] > py) != (vy[j] > py) &&
                px < (vx[j] - vx[i]) * (py - vy[i]) / (vy[j] - vy[i]) + vx[i])
                inside = !inside;
        }
        return inside;
    }

    static float StarShade(int x, int y, int size)
    {
        float h = size / 2f;
        float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(h, h)) / h;
        return 1f - 0.35f * r;
    }

    static float DiamondAlpha(int x, int y, int size)
    {
        float h = size / 2f;
        float d = Mathf.Abs(x + 0.5f - h) + Mathf.Abs(y + 0.5f - h);
        return Mathf.Clamp01((h - 1f - d) * 0.7f + 0.5f);
    }

    static float HornAlpha(int x, int y, int size)
    {
        float h = size / 2f;
        float v = (y + 0.5f) / size;                             // 0 아래 ~ 1 위 (뾰족)
        float half = (1f - v) * h;
        return Mathf.Clamp01(half - Mathf.Abs(x + 0.5f - h) + 0.5f);
    }

    static float CircleAlpha(int x, int y, int size)
    {
        float h = size / 2f;
        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(h, h)) - (h - 1f);
        return Mathf.Clamp01(0.5f - d);
    }
}
