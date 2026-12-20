using UnityEngine;

/// <summary>
/// 12/01: 앉은 인물을 의자에 맞춤 (Play 중 실제 동작 자세로 한 번) — 코골이 세트용 (SeatSnap 개선판)
///  · 의자 윗면: 엉덩이 위 0.6m에서 아래로 쏴서 '위를 향한 면' 중 엉덩이 근처 높이의 가장 높은 면 (엉덩이가 이미 의자 속에 파묻혀 있어도 찾음)
///  · 엉덩이 아랫면: 엉덩이 뼈 둘레 반경 안·아래쪽 몸 정점 중 아래 4% 지점 (가방·손 끝 몇 개에 흔들리지 않게)
///  · 켜지고 몇 프레임 뒤 한 번만 옮김 (씬 3·4 블랙아웃 중에 켜지므로 옮기는 게 보이지 않음)
/// </summary>
public class SeatFit : MonoBehaviour
{
    [Tooltip("의자에 살짝 파묻히는 깊이(m)")] public float sink = 0.01f;
    [Tooltip("엉덩이 뼈 둘레 이 반경(m) 안의 몸만 봄")] public float radius = 0.16f;
    [Tooltip("한 번에 옮기는 최대 거리(m)")] public float maxMove = 0.6f;
    int frames; bool done;

    void OnEnable() { frames = 0; }
    void LateUpdate()
    {
        if (done || ++frames < 3) return;
        done = true;
        Transform hips = null;
        foreach (var x in GetComponentsInChildren<Transform>(true)) if (x.name == "spine" || x.name == "mixamorig:Hips") { hips = x; break; }
        if (hips == null) { Debug.LogWarning($"[SeatFit] {name}: 엉덩이 뼈 없음"); return; }
        Vector3 hp = hips.position;
        // 의자 윗면
        float seatY = float.NaN;
        foreach (var h in Physics.RaycastAll(hp + Vector3.up * 0.6f, Vector3.down, 1.4f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.transform.IsChildOf(transform) || h.collider.GetComponentInParent<NpcReactor>() != null) continue;
            if (h.normal.y < 0.85f || h.point.y > hp.y + 0.2f || h.point.y < hp.y - 0.6f) continue;
            if (float.IsNaN(seatY) || h.point.y > seatY) seatY = h.point.y;
        }
        if (float.IsNaN(seatY)) { Debug.LogWarning($"[SeatFit] {name}: 의자 윗면을 못 찾음"); return; }
        // 엉덩이 아랫면
        var ys = new System.Collections.Generic.List<float>(); var mesh = new Mesh();
        foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            smr.BakeMesh(mesh, true);
            var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            foreach (var v in mesh.vertices)
            {
                var w = m.MultiplyPoint3x4(v);
                if (w.y < hp.y && w.y > hp.y - 0.7f && new Vector2(w.x - hp.x, w.z - hp.z).magnitude < radius) ys.Add(w.y);
            }
        }
        Destroy(mesh);
        if (ys.Count < 20) { Debug.LogWarning($"[SeatFit] {name}: 엉덩이 아래 몸을 못 찾음 ({ys.Count})"); return; }
        ys.Sort();
        float low = ys[ys.Count / 25];
        float dy = Mathf.Clamp(seatY - sink - low, -maxMove, maxMove);
        transform.position += Vector3.up * dy;
        Debug.Log($"[SeatFit] {name}: 의자 윗면 {seatY:F3} · 엉덩이 아랫면 {low:F3} → {dy:+0.000;-0.000}m 옮김");
    }
}
