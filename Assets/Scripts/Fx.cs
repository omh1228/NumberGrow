using UnityEngine;

// 전투 효과: 빨간 데미지 숫자, 튀어나와 골드 쪽으로 날아가는 코인
public static class Fx
{
    public static Sprite circle;                         // BattleManager가 넣어 줌
    public static Vector3 coinTarget = new Vector3(-3.6f, 7.4f, 0f);
    static Font font;

    // 데미지 숫자: 보통은 빨강, 치명타는 노랑 + 크게 + 느낌표
    public static void Damage(Vector3 at, float dmg, bool crit = false)
    {
        Text(at + new Vector3(Random.Range(-0.3f, 0.3f), 0.3f, 0f),
             ShortNum(dmg) + (crit ? "!" : ""),
             crit ? new Color(1f, 0.85f, 0.2f) : new Color(1f, 0.25f, 0.25f),
             crit ? 64 : 48);
    }

    public static void Text(Vector3 at, string text, Color color, int size = 48)
    {
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var go = new GameObject("FxText");
        go.transform.position = at;
        var tm = go.AddComponent<TextMesh>();
        tm.font = font;
        tm.text = text;
        tm.fontSize = size;
        tm.characterSize = 0.06f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.fontStyle = FontStyle.Bold;
        tm.color = color;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = font.material;
        mr.sortingOrder = 40;
        go.AddComponent<FloatingText>();
    }

    // 범위 공격 표시: 퍼지면서 사라지는 원
    public static void Ring(Vector3 at, float radius, Color color)
    {
        if (circle == null) return;
        var go = new GameObject("Ring");
        go.transform.position = at;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = circle;
        color.a = 0.45f;
        sr.color = color;
        sr.sortingOrder = 30;
        go.AddComponent<RingFx>().radius = radius;
    }

    public static void Coins(Vector3 at, int count)
    {
        if (circle == null) return;
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Coin");
            go.transform.position = at;
            go.transform.localScale = Vector3.one * 0.28f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = circle;
            sr.color = new Color32(0xFF, 0xC8, 0x2E, 255);
            sr.sortingOrder = 35;
            go.AddComponent<CoinFly>().Launch(at + (Vector3)(Random.insideUnitCircle * 0.8f), coinTarget);
        }
    }

    public static string ShortNum(double v)
    {
        if (v < 1000) return ((long)v).ToString();
        if (v < 1e6) return (v / 1e3).ToString("0.#") + "K";
        if (v < 1e9) return (v / 1e6).ToString("0.#") + "M";
        if (v < 1e12) return (v / 1e9).ToString("0.#") + "B";
        return (v / 1e12).ToString("0.#") + "T";
    }
}

// 범위 공격 원: 0.25초 동안 커지며 투명해진다
public class RingFx : MonoBehaviour
{
    public float radius = 1f;
    float t;
    SpriteRenderer sr;

    void Awake() { sr = GetComponent<SpriteRenderer>(); }

    void Update()
    {
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / 0.25f);
        transform.localScale = Vector3.one * Mathf.Lerp(0.2f, radius * 2f, k);
        Color c = sr.color;
        c.a = 0.45f * (1f - k);
        sr.color = c;
        if (k >= 1f) Destroy(gameObject);
    }
}

// 위로 떠오르며 사라지는 글자
public class FloatingText : MonoBehaviour
{
    float t;
    TextMesh tm;

    void Awake() { tm = GetComponent<TextMesh>(); }

    void Update()
    {
        t += Time.deltaTime;
        transform.position += Vector3.up * 1.2f * Time.deltaTime;
        Color c = tm.color;
        c.a = 1f - t / 0.6f;
        tm.color = c;
        if (t >= 0.6f) Destroy(gameObject);
    }
}

// 잠깐 튀어나갔다가 골드 표시 쪽으로 빨려 들어가는 코인
public class CoinFly : MonoBehaviour
{
    Vector3 pop, target;
    float t;

    public void Launch(Vector3 popTo, Vector3 flyTo)
    {
        pop = popTo;
        target = flyTo;
    }

    void Update()
    {
        t += Time.deltaTime;
        if (t < 0.25f) transform.position = Vector3.Lerp(transform.position, pop, 0.3f);
        else transform.position = Vector3.MoveTowards(transform.position, target, 18f * Time.deltaTime);
        if (t > 0.25f && (transform.position - target).sqrMagnitude < 0.05f) Destroy(gameObject);
        if (t > 2f) Destroy(gameObject);
    }
}
