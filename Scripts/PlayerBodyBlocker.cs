using UnityEngine;

/// <summary>
/// VR에서 벽·의자·봉을 몸이 통과하지 못하게 막는다.
/// 머리 위치를 기준으로 몸통(캡슐)을 만들고, Environment 레이어 충돌체와 겹치면
/// Camera Rig 전체를 반대 방향으로 밀어낸다. (실제로 걸어도, 시뮬레이터로 움직여도 동작)
/// 높이(Y)는 건드리지 않으므로 바닥 아래로 떨어지지 않는다.
/// [BuildingBlock] Camera Rig 에 붙인다.
/// </summary>
public class PlayerBodyBlocker : MonoBehaviour
{
    [Tooltip("막을 대상 레이어 (벽·의자·봉·승강장). 움직이는 물건(Rigidbody)과 손은 자동으로 무시")]
    public LayerMask blockLayers = 1; // Default
    [Tooltip("몸통 반지름(m)")]
    public float bodyRadius = 0.18f;
    [Tooltip("발목 높이(m) — 이보다 낮은 바닥·턱은 무시")]
    public float kneeHeight = 0.35f;

    [Tooltip("의자에 앉은 채 시작 — 처음 자리에서 이만큼(m) 벗어나기 전까지는 밀어내지 않음 (앉은 자리 의자와 겹쳐도 튕겨나지 않게, 10/27)")]
    public float seatedStartGrace = 0.45f;

    [Header("11/25 — 객차·승강장 사이에 끼는 문제")]
    [Tooltip("실제 의자 자리에서 이 거리(m) 안에서는 밀어내지 않음 — 실제 의자에 앉을 때 좌석·등받이·벽과 겹쳐 밀려나던 문제")] public float chairFreeRadius = 0.7f;
    [Tooltip("객차 바깥(옆벽 너머)으로는 절대 밀지 않고, 벽 안쪽 이 여유(m)를 넘으면 안으로 되돌림")] public float wallMargin = 0.22f;
    Transform car, station; float innerHalfX = -1f; float innerCenterX;
    [Tooltip("11/26 2차: 벽에 밀어낼 때 한 프레임에 이 비율만큼만 (1 = 한 번에) — 경계에서 화면이 덜덜 떨리던 문제")] [Range(0.1f, 1f)] public float pushSmoothing = 0.35f;
    [Tooltip("11/26 2차: 옆벽 안쪽 여유를 넘으면 위치를 옮기지 않고 화면을 어둡게 — 이 거리(m)에서 완전히 깜깜")] public float wallFadeRange = 0.25f;
    /// 벽 너머로 머리를 내민 정도 (0~1) — SubwayScenes가 화면을 어둡게 하는 데 씀
    public float WallFade { get; private set; }

    Transform head;
    CapsuleCollider body;
    Vector3 startRig; bool graceDone;
    readonly Collider[] hits = new Collider[32];

    void Start()
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == "CenterEyeAnchor") { head = t; break; }

        var go = new GameObject("BodyProbe");
        go.transform.SetParent(transform, false);
        go.layer = 2; // Ignore Raycast
        body = go.AddComponent<CapsuleCollider>();
        body.isTrigger = true;
        body.radius = bodyRadius;
        body.direction = 1;
        startRig = transform.position;
        graceDone = seatedStartGrace <= 0f;
        FindCarBounds();
    }

    // 11/25: 객차 안쪽 폭(객차 기준 x) — 'Interior' 모델 크기에서 계산
    void FindCarBounds()
    {
        var root = GameObject.Find("SubwayCar_Root"); if (root == null) return;
        car = root.transform;
        float minX = float.MaxValue, maxX = float.MinValue;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.name.StartsWith("Interior")) continue;
            var b = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                float x = car.InverseTransformPoint(c).x; minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
            }
        }
        if (maxX <= minX) { car = null; return; }
        var st = GameObject.Find("StationRoot"); if (st != null) station = st.transform;
        innerCenterX = (minX + maxX) * 0.5f; innerHalfX = (maxX - minX) * 0.5f - wallMargin;
        Debug.Log($"[Body] 객차 안쪽 폭: 가운데 x={innerCenterX:F2}, 벽까지 {innerHalfX + wallMargin:F2}m → 머리는 ±{innerHalfX:F2}m 안에서만");
    }

    // 머리가 실제 의자 근처면 밀어내지 않음
    bool NearChair()
    {
        var sc = SubwayScenes.Instance;
        if (sc == null || !sc.HasChair) return false;
        Vector3 d = head.position - sc.ChairWorld; d.y = 0f;
        return d.magnitude < chairFreeRadius;
    }

    Vector2 headStart; bool headStartSet;
    /// 11/21: 씬이 바뀌어 의자 자리로 옮긴 직후 — 다시 처음 자리처럼 의자와 겹쳐도 밀어내지 않음
    public void ResetSeatGrace()
    {
        startRig = transform.position; graceDone = seatedStartGrace <= 0f;
        if (head != null) { headStart = new Vector2(head.position.x, head.position.z); headStartSet = true; }
    }
    Vector2 startHeadXZ()
    {
        if (!headStartSet && head != null && Time.timeSinceLevelLoad > 1f) { headStart = new Vector2(head.position.x, head.position.z); headStartSet = true; }
        return headStart;
    }

    void LateUpdate()
    {
        if (head == null || body == null) return;
        if (!graceDone)
        {
            Vector3 moved = transform.position - startRig;
            var hs = startHeadXZ();
            var h = headStartSet ? new Vector2(head.position.x - hs.x, head.position.z - hs.y) : Vector2.zero;   // 머리 추적이 안정된 1초 뒤 위치 기준
            if (moved.magnitude > seatedStartGrace || h.magnitude > seatedStartGrace) graceDone = true;   // 텔레포트했거나 걸어 나감
            else { KeepInsideCar(); return; }
        }

        float floorY = transform.position.y;
        Vector3 top = head.position + Vector3.down * 0.1f;
        Vector3 bottom = new Vector3(head.position.x, floorY + kneeHeight, head.position.z);
        if (top.y < bottom.y + 0.05f) top.y = bottom.y + 0.05f;

        // 탐지용 캡슐 위치·크기 갱신
        Vector3 center = (top + bottom) * 0.5f;
        body.transform.position = center;
        body.transform.rotation = Quaternion.identity;
        body.height = (top.y - bottom.y) + bodyRadius * 2f;

        int n = Physics.OverlapCapsuleNonAlloc(bottom, top, bodyRadius, hits, blockLayers, QueryTriggerInteraction.Ignore);
        Vector3 push = Vector3.zero;
        for (int i = 0; i < n; i++)
        {
            var c = hits[i];
            if (c.transform.IsChildOf(transform)) continue;                       // 내 손·몸
            if (c.attachedRigidbody != null) continue;                                    // 물건(폰 등 리지드바디 달린 것)은 고정·잡힘 상태여도 몸을 밀지 않음 (10/27: 폰을 쥐면 몸이 밀려 NPC에게서 멀어지던 문제)
            if (c.GetComponentInParent<PhoneVillain>() != null) continue;                  // NPC 몸통도 밀지 않음 (손을 뻗어 폰을 뺏을 때)
            if (station != null && c.transform.IsChildOf(station)) continue;               // 11/26 2차: 승강장은 밀지 않음 — 역에 들어올 때 미끄러져 오는 승강장이 문 쪽 플레이어를 밀어 위치가 저절로 옮겨지던 문제 (객차 밖은 아래 WallFade로)
            if (Physics.ComputePenetration(body, center, Quaternion.identity,
                                           c, c.transform.position, c.transform.rotation,
                                           out Vector3 dir, out float dist))
            {
                dir.y = 0f; // 위아래로는 밀지 않음
                push += dir.normalized * dist;
            }
        }
        if (car != null && innerHalfX > 0f)
        {
            // 객차 바깥쪽(옆벽 너머)으로 미는 성분은 버림 — 벽을 반쯤 넘은 상태에서 바깥으로 밀려 승강장과 사이에 끼던 문제
            float hx = car.InverseTransformPoint(head.position).x - innerCenterX;
            Vector3 px = car.right * Vector3.Dot(push, car.right);
            if (Mathf.Abs(hx) > 0.3f && Vector3.Dot(px, car.right) * Mathf.Sign(hx) > 0f) push -= px;
        }
        if (NearChair()) push = Vector3.zero;   // 실제 의자에 앉는 중엔 좌석·등받이와 겹쳐도 그대로
        if (push.sqrMagnitude > 0.000001f)
            transform.position += push * pushSmoothing;   // 11/26 2차: 부드럽게 (한 번에 밀면 경계에서 앞뒤로 튐)
        KeepInsideCar();
    }

    // 11/26 2차: 머리가 옆벽 안쪽 여유를 넘으면 — 위치를 옮기지 않고 화면을 어둡게 (옮기면 경계에서 깜빡거림)
    //  벽 너머로 한참(0.45m 넘게) 나갔을 때만 천천히 안으로 되돌림 (끼임 방지)
    void KeepInsideCar()
    {
        WallFade = 0f;
        if (car == null || innerHalfX <= 0f || head == null) return;
        float hx = car.InverseTransformPoint(head.position).x - innerCenterX;
        float over = Mathf.Abs(hx) - innerHalfX;
        if (over <= 0f) return;
        WallFade = Mathf.Clamp01(over / Mathf.Max(0.05f, wallFadeRange));
        float far = over - 0.45f;
        if (far > 0f) { Vector3 d = -car.right * Mathf.Sign(hx) * far * Mathf.Min(1f, Time.deltaTime * 2f); d.y = 0f; transform.position += d; }
    }
}
