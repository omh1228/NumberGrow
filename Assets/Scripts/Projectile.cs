using UnityEngine;

// 숫자가 던지는 탄. 목표 몬스터를 따라가서 맞으면 피해를 주고 사라진다. 날아가며 빙글빙글 돈다.
public class Projectile : MonoBehaviour
{
    public float speed = 16f;

    Monster target;
    float damage;

    public void Launch(Monster t, float dmg, Color color)
    {
        target = t;
        damage = dmg;
        GetComponent<SpriteRenderer>().color = color;
    }

    void Update()
    {
        if (target == null || !target.Alive) { Destroy(gameObject); return; }   // 목표가 이미 죽음
        Vector3 to = target.transform.position;
        transform.position = Vector3.MoveTowards(transform.position, to, speed * Time.deltaTime);
        transform.Rotate(0f, 0f, 900f * Time.deltaTime);
        if ((to - transform.position).sqrMagnitude < 0.06f)
        {
            target.Hit(damage);
            Destroy(gameObject);
        }
    }
}
