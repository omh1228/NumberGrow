using System;
using System.Collections;
using UnityEngine;

// 사냥터를 돌아다니는 몬스터. 영역(area) 안에서 아무 곳이나 골라 걸어가고, 도착하면 다시 고른다.
public class Monster : MonoBehaviour
{
    public SpriteRenderer body;
    public Transform hpFill;          // 체력 막대 (가로 크기 = 남은 체력 비율)
    public GameObject horns;          // 보스만 보이는 뿔

    public float hp;
    public float maxHp;
    public float speed;
    public long reward;
    public bool isBoss;
    public float armor;               // 받는 피해 감소 비율 (단단한 몬스터 0.6). 치명타는 방어 무시
    public int kind;                  // 0 보통, 1 빠름, 2 단단함

    public bool Alive { get; private set; }
    public Action<Monster> onDeath;

    Rect area;
    Vector3 goal;
    Color baseColor;

    public void Init(float hp, float speed, long reward, bool boss, Rect area, Color color,
                     int kind = 0, float armor = 0f, float scaleMul = 1f)
    {
        this.kind = kind;
        this.armor = armor;
        transform.localScale *= scaleMul;
        this.hp = maxHp = hp;
        this.speed = speed;
        this.reward = reward;
        this.area = area;
        isBoss = boss;
        if (boss) transform.localScale *= 2f;
        if (horns != null) horns.SetActive(boss);
        body.color = baseColor = color;
        Alive = true;
        goal = RandomPoint();
        UpdateBar();
    }

    void Update()
    {
        if (!Alive) return;
        transform.position = Vector3.MoveTowards(transform.position, goal, speed * Time.deltaTime);
        if ((transform.position - goal).sqrMagnitude < 0.01f) goal = RandomPoint();
    }

    Vector3 RandomPoint()
    {
        return new Vector3(UnityEngine.Random.Range(area.xMin, area.xMax), UnityEngine.Random.Range(area.yMin, area.yMax), 0f);
    }

    public void Hit(float damage, bool crit = false)
    {
        if (!Alive) return;
        if (!crit && armor > 0f) damage *= 1f - armor;      // 단단한 몬스터: 치명타에 약하다
        hp -= damage;
        Fx.Damage(transform.position, damage, crit);
        UpdateBar();
        if (hp <= 0f)
        {
            Alive = false;
            onDeath?.Invoke(this);
            Fx.Coins(transform.position, isBoss ? 8 : 2);
            Destroy(gameObject);
            return;
        }
        StopAllCoroutines();
        StartCoroutine(Flash());
    }

    IEnumerator Flash()
    {
        body.color = Color.white;
        yield return new WaitForSeconds(0.05f);
        body.color = baseColor;
    }

    void UpdateBar()
    {
        float r = Mathf.Clamp01(hp / maxHp);
        hpFill.localScale = new Vector3(r, hpFill.localScale.y, 1f);
        hpFill.localPosition = new Vector3(-(1f - r) / 2f, hpFill.localPosition.y, hpFill.localPosition.z);  // 왼쪽 끝 고정
    }
}
