using System.Collections.Generic;
using UnityEngine;

// 숫자가 던지는 탄. 목표 몬스터를 따라가서 맞으면 피해를 주고 사라진다. 날아가며 빙글빙글 돈다.
// 숫자 16 이상은 맞은 곳 주변에도 피해를 주는 범위 공격 (splashRadius > 0)
public class Projectile : MonoBehaviour
{
    public float speed = 16f;
    public const float SplashRatio = 0.4f;     // 범위 피해 = 본 피해의 40%

    Monster target;
    float damage;
    bool crit;
    float splashRadius;
    WaveManager waves;
    Color color;

    public void Launch(Monster t, float dmg, Color color, bool crit = false, float splashRadius = 0f, WaveManager waves = null)
    {
        target = t;
        damage = dmg;
        this.crit = crit;
        this.splashRadius = splashRadius;
        this.waves = waves;
        this.color = color;
        GetComponent<SpriteRenderer>().color = crit ? Color.Lerp(color, Color.white, 0.5f) : color;
    }

    void Update()
    {
        if (target == null || !target.Alive) { Destroy(gameObject); return; }   // 목표가 이미 죽음
        Vector3 to = target.transform.position;
        transform.position = Vector3.MoveTowards(transform.position, to, speed * Time.deltaTime);
        transform.Rotate(0f, 0f, 900f * Time.deltaTime);
        if ((to - transform.position).sqrMagnitude < 0.06f)
        {
            Monster main = target;
            main.Hit(damage, crit);
            if (splashRadius > 0f && waves != null) Splash(to, main);
            Destroy(gameObject);
        }
    }

    // 범위 공격: 맞은 곳에서 splashRadius 안에 있는 다른 몬스터에게 40% 피해
    void Splash(Vector3 at, Monster main)
    {
        Fx.Ring(at, splashRadius, color);
        float r2 = splashRadius * splashRadius;
        var list = new List<Monster>(waves.Alive);          // 맞아서 죽으면 목록이 바뀌므로 복사해서 돈다
        foreach (Monster m in list)
        {
            if (m == null || m == main || !m.Alive) continue;
            if ((m.transform.position - at).sqrMagnitude <= r2) m.Hit(damage * SplashRatio, crit);
        }
    }
}
