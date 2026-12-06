using UnityEngine;

// 전투 효과: 빨간 데미지 숫자, 튀어나와 골드 쪽으로 날아가는 코인
public static class Fx
{
    public static Sprite circle;                         // BattleManager가 넣어 줌
    public static Vector3 coinTarget = new Vector3(-3.6f, 7.4f, 0f);
    static Font font;

    public static void Damage(Vector3 at, float dmg)
    {
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var go = new GameObject("Dmg");
        go.transform.position = at + new Vector3(Random.Range(-0.3f, 0.3f), 0.3f, 0f);
        var tm = go.AddComponent<TextMesh>();
        tm.font = font;
        tm.text = ShortNum(dmg);
        tm.fontSize = 48;
        tm.characterSize = 0.06f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.fontStyle = FontStyle.Bold;
        tm.color = new Color(1f, 0.25f, 0.25f);
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = font.material;
        mr.sortingOrder = 40;
        go.AddComponent<FloatingText>();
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
