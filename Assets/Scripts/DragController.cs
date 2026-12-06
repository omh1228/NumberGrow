using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// 마우스(또는 터치)로 블록을 끌어서 옮기거나 합친다.
// 놓은 칸이 비었으면 이동, 같은 단계 블록이 있으면 합치기, 아니면 원래 자리로 돌아간다.
public class DragController : MonoBehaviour
{
    public MergeField field;
    public Camera cam;

    NumberBlock dragging;
    Vector3 grabOffset;

    void Update()
    {
        Vector3 world = PointerWorld();

        if (PointerDown())
        {
            // 버튼이나 창 위를 누른 것은 무시
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            Collider2D hit = Physics2D.OverlapPoint(world);
            if (hit != null && hit.TryGetComponent(out NumberBlock b) && !b.Busy)
            {
                dragging = b;
                grabOffset = b.transform.position - world;
                b.SetDragging(true);
            }
        }
        else if (dragging != null && PointerHeld())
        {
            dragging.transform.position = world + grabOffset;
        }
        else if (dragging != null)
        {
            Drop(world);
        }
    }

    void Drop(Vector3 world)
    {
        NumberBlock b = dragging;
        dragging = null;
        b.SetDragging(false);

        if (field.WorldToCell(world, out Vector2Int cell))
        {
            NumberBlock target = field.Get(cell);
            if (target == null) { field.Move(b, cell); return; }        // 빈 칸: 이동
            if (!target.Busy && field.TryMerge(b, target)) return;      // 같은 단계: 합치기
        }
        // 그 밖: 아무것도 안 함 → 블록이 원래 자리(Rest)로 미끄러져 돌아간다
    }

    // ---------- 입력 (새 Input System과 예전 Input 둘 다 지원)
    Vector3 PointerWorld()
    {
        Vector2 screen;
#if ENABLE_INPUT_SYSTEM
        screen = Pointer.current != null ? Pointer.current.position.ReadValue() : Vector2.zero;
#else
        screen = Input.mousePosition;
#endif
        Vector3 w = cam.ScreenToWorldPoint(screen);
        w.z = 0f;
        return w;
    }

    bool PointerDown()
    {
#if ENABLE_INPUT_SYSTEM
        return Pointer.current != null && Pointer.current.press.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }

    bool PointerHeld()
    {
#if ENABLE_INPUT_SYSTEM
        return Pointer.current != null && Pointer.current.press.isPressed;
#else
        return Input.GetMouseButton(0);
#endif
    }
}
