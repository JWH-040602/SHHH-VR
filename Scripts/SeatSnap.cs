using UnityEngine;

/// <summary>
/// 11/26: 앉은 인물이 의자에서 떠 보이면 — 실제 몸(메시)의 엉덩이 아래쪽과 의자 윗면 사이 간격을 재서 인물을 내림/올림
///  · 시작하고 delay초 뒤 한 번 (지금 동작 자세 기준). 뼈가 아니라 보이는 몸으로 재서 모델마다 달라도 맞음
///  · 잡상인 씬 할아버지에 붙임 (메뉴 44)
/// </summary>
public class SeatSnap : MonoBehaviour
{
    [Tooltip("의자에 살짝 파묻히는 깊이(m) — 0이면 딱 닿음")] public float sink = 0.01f;
    [Tooltip("시작하고 이만큼(초) 뒤에 잼 (동작이 자리 잡은 뒤)")] public float delay = 0.6f;
    [Tooltip("엉덩이 뼈 주변 이 반경(m) 안의 몸만 봄")] public float radius = 0.2f;
    [Tooltip("한 번에 옮기는 최대 거리(m) — 잘못 재서 크게 튀지 않게")] public float maxMove = 0.25f;
    float t; bool done;

    void LateUpdate()
    {
        if (done) return;
        t += Time.deltaTime; if (t < delay) return;
        done = true;
        var anim = GetComponent<Animator>(); Transform hips = null;
        if (anim != null && anim.isHuman) hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        if (hips == null) foreach (var x in GetComponentsInChildren<Transform>(true)) if (x.name == "mixamorig:Hips" || x.name == "Hips" || x.name == "spine") { hips = x; break; }
        if (hips == null) { Debug.LogWarning($"[SeatSnap] {name}: 엉덩이 뼈 없음"); return; }
        // 의자 윗면
        float seatY = float.NaN, best = float.MaxValue;
        foreach (var h in Physics.RaycastAll(hips.position + Vector3.up * 0.05f, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore))
            if (!h.collider.transform.IsChildOf(transform) && h.distance < best) { best = h.distance; seatY = h.point.y; }
        if (float.IsNaN(seatY)) { Debug.LogWarning($"[SeatSnap] {name}: 아래 의자를 못 찾음"); return; }
        // 보이는 몸의 엉덩이 아래쪽 (엉덩이 뼈 주변·아래 정점 중 가장 낮은 곳)
        float low = float.MaxValue; var mesh = new Mesh();
        Vector2 hp = new Vector2(hips.position.x, hips.position.z);
        foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            smr.BakeMesh(mesh);   // 12/01: 11/29의 (mesh, true)는 할아버지를 22cm 띄워서 되돌림 (코골이 세트는 이제 SeatSnap 안 씀)
            var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            foreach (var v in mesh.vertices)
            {
                var w = m.MultiplyPoint3x4(v);
                if (w.y < hips.position.y && w.y > seatY - 0.3f && (new Vector2(w.x, w.z) - hp).magnitude < radius) low = Mathf.Min(low, w.y);
            }
        }
        Destroy(mesh);
        if (low == float.MaxValue) { Debug.LogWarning($"[SeatSnap] {name}: 엉덩이 아래 몸을 못 찾음"); return; }
        float gap = low - seatY, dy = Mathf.Clamp(-(gap + sink), -maxMove, maxMove);
        transform.position += Vector3.up * dy;
        Debug.Log($"[SeatSnap] {name}: 엉덩이 아래~의자 간격 {gap:F3}m → {dy:+0.000;-0.000}m 옮김");
    }
}
