using System.Collections;
using UnityEngine;

// 필드 위의 숫자 블록 하나.
// 블록은 자기 단계(Level)와 놓인 칸(Cell)만 안다. 색, 글자, 공격력은 단계에서 정해진다.
public class NumberBlock : MonoBehaviour
{
    public const int MaxLevel = 30;              // 최고 단계

    public SpriteRenderer body;                  // 표창 몸통 (5단계마다 모양, 단계마다 색)
    public SpriteRenderer hub;                   // 가운데 어두운 원 (숫자 받침)
    public TextMesh label;                       // 가운데 숫자
    public Sprite[] tierSprites;                 // 구간별 표창 모양: 날 4, 5, 6, 8, 10, 12개

    public int Level { get; private set; }
    public Vector2Int Cell { get; set; }         // 지금 놓인 칸 (MergeField가 관리)
    public bool IsDragging { get; private set; } // 끌고 있는 중이면 자동 합치기와 공격에서 빠진다
    [HideInInspector] public float attackTimer;  // 다음 공격까지 남은 시간 (BattleManager가 씀)

    public Vector3 Rest { get; set; }            // 있어야 할 자리. 손을 떼면 여기로 미끄러져 간다
    public bool Busy { get; set; }               // 자동 합치기로 짝이 정해짐 (끌기, 다른 합치기에서 제외)
    public bool Flying { get; set; }             // 짝에게 날아가는 중

    Vector3 baseScale;

    // 5단계마다 색이 바뀐다: 회색, 초록, 파랑, 보라, 금색, 빨강
    static readonly Color[] TierColors =
    {
        new Color32(0x8A, 0x8F, 0x98, 255),
        new Color32(0x4C, 0xAF, 0x50, 255),
        new Color32(0x3A, 0x7B, 0xD5, 255),
        new Color32(0x8E, 0x44, 0xAD, 255),
        new Color32(0xE0, 0xA8, 0x00, 255),
        new Color32(0xD6, 0x45, 0x41, 255),
    };

    void Awake()
    {
        baseScale = transform.localScale;
    }

    void Update()
    {
        if (IsDragging || Flying) return;
        float dist = (Rest - transform.position).magnitude;
        if (dist > 0.0001f)
            transform.position = Vector3.MoveTowards(transform.position, Rest, (2f + dist * 10f) * Time.deltaTime);
    }

    public void SetOnTop(bool on)
    {
        SetOrder(on ? 50 : 0);
    }

    void SetOrder(int o)
    {
        body.sortingOrder = o;
        if (hub != null) hub.sortingOrder = o + 1;
        label.GetComponent<MeshRenderer>().sortingOrder = o + 2;
    }

    public void SetLevel(int level)
    {
        Level = Mathf.Clamp(level, 1, MaxLevel);
        label.text = Level.ToString();
        body.color = ColorOf(Level);
        if (tierSprites != null && tierSprites.Length > 0)
            body.sprite = tierSprites[Mathf.Min(Tier(Level), tierSprites.Length - 1)];
    }

    // 5단계씩 묶은 구간 번호: 0(1~5), 1(6~10), ... 5(26~30)
    public static int Tier(int level) => (level - 1) / 5;

    // 단계가 하나 오를 때마다 공격력 1.8배
    public static float BaseDamage(int level)
    {
        return Mathf.Pow(1.8f, level - 1);
    }

    // 같은 구간 안에서는 단계가 오를수록 조금씩 진해진다
    public static Color ColorOf(int level)
    {
        int tier = Mathf.Min((level - 1) / 5, TierColors.Length - 1);
        float darker = ((level - 1) % 5) * 0.07f;
        return Color.Lerp(TierColors[tier], Color.black, darker);
    }

    // 끄는 동안에는 다른 블록 위에 그려지고 살짝 커진다
    public void SetDragging(bool on)
    {
        IsDragging = on;
        SetOrder(on ? 100 : 0);
        transform.localScale = baseScale * (on ? 1.15f : 1f);
    }

    // 합쳐졌을 때 한 번 튀어 오르는 효과
    public void Pop()
    {
        StopAllCoroutines();
        StartCoroutine(PopRoutine());
    }

    IEnumerator PopRoutine()
    {
        for (float t = 0f; t < 0.15f; t += Time.deltaTime)
        {
            transform.localScale = baseScale * Mathf.Lerp(1.3f, 1f, t / 0.15f);
            yield return null;
        }
        transform.localScale = baseScale;
    }
}
