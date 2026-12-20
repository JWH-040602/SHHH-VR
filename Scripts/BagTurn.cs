using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 12/01: 코골이 씬 가방 모브 — 오른손 뼈(hand.R)에 달린 가방(black briefcase)을 손잡이를 중심으로 돌려 세움
///  · 12/01 2차: 가방은 몸 메시가 아니라 손 뼈 아래 따로 된 물체 → 그 물체의 회전만 바꿈 (1차는 몸 재질 이름에도 '_Bag'이 있어 몸을 돌려 찢어졌음)
///  · 자동 맞춤(기본): 가방의 납작한 옆면(두께 쪽)이 몸의 옆면과 나란하게 — 넓은 면이 옆(코골이 아저씨 쪽)을 보고 다리 옆에 앞뒤로 길게 세워짐
///    반대로 원하면 Extra Yaw 90
///  · 손 뼈의 자식이라 어느 동작에서든 손과 같이 움직임 (Play 중 켜진 뒤 3프레임째에 한 번만)
/// </summary>
public class BagTurn : MonoBehaviour
{
    [Tooltip("가방 넓은 면이 몸 옆쪽을 보게 자동으로 돌림")] public bool autoAlign = true;
    [Tooltip("자동 맞춤 뒤 더 돌리는 각도(도, 위에서 볼 때 시계 방향 +)")] public float extraYaw = 0f;
    [Tooltip("가방 물체 이름에 들어간 글자")] public string bagName = "briefcase";
    [Header("가방 쥔 손 — 평소 (씬 3 정자세·해결 뒤) · Play 중 바꾸면 바로 보임, 맞는 값을 알려 주면 고정")]
    [Tooltip("손가락을 손잡이 쪽으로 굽히는 각도(도, 마디마다). 손가락이 뒤로 젖혀지면 음수로")] [Range(-60f, 60f)] public float fingerCurl = 0f;
    [Tooltip("엄지 굽히는 각도(도)")] [Range(-60f, 60f)] public float thumbCurl = 0f;
    [Tooltip("가방을 손 쪽으로 올림(m) — 손잡이가 손가락 끝에 걸려 보이면 +")] [Range(-0.08f, 0.08f)] public float handleLift = 0f;
    [Tooltip("12/03: 가방 든 손목 각도(도, x·y·z) — 손과 가방이 같이 돌아감")] public Vector3 handEuler = Vector3.zero;
    [Header("가방 쥔 손 — 불편할 때 (씬 4 해결 전) · 다른 사람과 안 겹치게")]
    [Range(-60f, 60f)] public float annoyedFingerCurl = 0f;   // 12/03 2차 지우가 맞춘 값 (손가락 0·엄지 0·높이 0·손목 30/22/-50·팔 위 0.248·앞 -0.037)
    [Range(-60f, 60f)] public float annoyedThumbCurl = 0f;
    [Range(-0.08f, 0.08f)] public float annoyedHandleLift = 0f;
    public Vector3 annoyedHandEuler = new Vector3(30f, 22f, -50f);
    [Tooltip("12/03: 가방 든 손을 팔째로 위로(m) — 가방이 의자에 묻혀서 (빈손 무릎 올리기와 같은 방식)")] [Range(-0.1f, 0.3f)] public float annoyedHandRaise = 0.248f;
    [Tooltip("가방 든 손을 앞(+)·뒤(-)로(m)")] [Range(-0.15f, 0.15f)] public float annoyedHandForward = -0.037f;
    [Header("평소에도 손 옮기기 (기본 0)")]
    [Range(-0.1f, 0.25f)] public float handRaise = 0f;
    [Range(-0.15f, 0.15f)] public float handForward = 0f;
    [Tooltip("SnoreVillain이 켜고 끔 (씬 4 불편 자세 동안 켜짐) — 두 값 사이를 이 시간(초) 동안 부드럽게 넘어감")] public bool annoyed;
    public float switchSeconds = 0.8f;
    float mix;
    Finger wrist;
    int frames; bool done; Transform bagT; Vector3 bagBaseLocal; float appliedLift;
    class Finger { public Transform t; public bool thumb, has; public Quaternion baseRot, lastSet; }
    readonly List<Finger> fingers = new List<Finger>();

    void OnEnable() { frames = 0; }
    void LateUpdate()
    {
        if (!done && ++frames >= 3) { done = true; Apply(); }
        if (!done) return;
        mix = Mathf.MoveTowards(mix, annoyed ? 1f : 0f, Time.deltaTime / Mathf.Max(0.05f, switchSeconds));
        float fc = Mathf.Lerp(fingerCurl, annoyedFingerCurl, mix), tc = Mathf.Lerp(thumbCurl, annoyedThumbCurl, mix), hl = Mathf.Lerp(handleLift, annoyedHandleLift, mix);
        Vector3 he = Vector3.Lerp(handEuler, annoyedHandEuler, mix);
        // 12/03: 가방 든 손을 팔째로 옮김 (위팔·아래팔 IK, 팔꿈치는 지금 굽은 쪽 그대로) → 손목 각도·손가락은 그 위에
        float up = Mathf.Lerp(handRaise, annoyedHandRaise, mix), fw = Mathf.Lerp(handForward, annoyedHandForward, mix);
        if (wrist != null && wrist.t != null && (Mathf.Abs(up) > 1e-4f || Mathf.Abs(fw) > 1e-4f))
        {
            Transform hand = wrist.t, fore = hand.parent, upper = fore != null ? fore.parent : null;
            if (upper != null)
            {
                Vector3 fdir = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                HandIK.Solve(upper, fore, hand, hand.position + Vector3.up * up + fdir * fw, fore.position + (fore.position - upper.position) * 0.2f, 1f);
            }
        }
        // 손가락 굽히기 — 동작이 매 프레임 손가락을 덮어쓰므로 매 프레임 그 위에 더함
        //  (동작이 손가락을 안 건드리는 프레임엔 지난번 기준 자세를 그대로 써서 굽힘이 계속 쌓이지 않게)
        foreach (var f in fingers)
        {
            if (f.t == null) continue;
            var cur = f.t.localRotation;
            if (!f.has || Quaternion.Angle(cur, f.lastSet) > 0.01f) { f.baseRot = cur; f.has = true; }
            f.lastSet = f.baseRot * Quaternion.Euler(f.thumb ? tc : fc, 0f, 0f);
            f.t.localRotation = f.lastSet;
        }
        // 12/03: 가방 든 손목 각도 (손가락과 같은 방식 — 동작 위에 더함)
        if (wrist != null && wrist.t != null && (he != Vector3.zero || wrist.has))
        {
            var cur = wrist.t.localRotation;
            if (!wrist.has || Quaternion.Angle(cur, wrist.lastSet) > 0.01f) { wrist.baseRot = cur; wrist.has = true; }
            wrist.lastSet = wrist.baseRot * Quaternion.Euler(he);
            wrist.t.localRotation = wrist.lastSet;
        }
        // 가방 높이
        if (bagT != null && !Mathf.Approximately(appliedLift, hl))
        {
            appliedLift = hl;
            bagT.localPosition = bagBaseLocal + bagT.parent.InverseTransformVector(Vector3.up * hl);
        }
    }

    void Apply()
    {
        Transform bag = null;
        foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name.ToLower().Contains(bagName)) { bag = t; break; }
        var mf = bag != null ? bag.GetComponent<MeshFilter>() : null;
        Mesh mesh = mf != null ? mf.sharedMesh : null;
        if (mesh == null && bag != null) { var sm = bag.GetComponent<SkinnedMeshRenderer>(); if (sm != null) mesh = sm.sharedMesh; }
        if (bag == null || mesh == null) { Debug.LogWarning($"[BagTurn] {name}: 가방 물체('{bagName}')를 못 찾음"); return; }
        if (!mesh.isReadable) { Debug.LogWarning($"[BagTurn] {name}: 가방 메시 읽기가 꺼져 있음 (메뉴 49 다시 실행)"); return; }

        var world = new List<Vector3>(mesh.vertexCount);
        foreach (var v in mesh.vertices) world.Add(bag.TransformPoint(v));
        // 손잡이(위쪽 6%) 가운데 = 회전 중심
        var ys = new List<float>(world.Count); foreach (var p in world) ys.Add(p.y); ys.Sort();
        float topY = ys[Mathf.Clamp((int)(ys.Count * 0.94f), 0, ys.Count - 1)];
        Vector3 pivot = Vector3.zero; int n = 0; foreach (var p in world) if (p.y >= topY) { pivot += p; n++; }
        pivot /= Mathf.Max(1, n);

        // 위에서 본 가방의 가장 얇은 방향 (평면 주성분)
        Vector3 sideAx = transform.right; sideAx.y = 0f; sideAx.Normalize();
        Vector3 fwdAx = Vector3.Cross(sideAx, Vector3.up).normalized;
        Vector2 mean = Vector2.zero; foreach (var p in world) mean += new Vector2(Vector3.Dot(p, sideAx), Vector3.Dot(p, fwdAx)); mean /= world.Count;
        float sxx = 0, syy = 0, sxy = 0;
        foreach (var p in world) { var q = new Vector2(Vector3.Dot(p, sideAx), Vector3.Dot(p, fwdAx)) - mean; sxx += q.x * q.x; syy += q.y * q.y; sxy += q.x * q.y; }
        float major = 0.5f * Mathf.Atan2(2f * sxy, sxx - syy);
        Vector3 thin = Quaternion.AngleAxis(-(major * Mathf.Rad2Deg + 90f), Vector3.up) * sideAx;
        float ang = Vector3.SignedAngle(thin, sideAx, Vector3.up);
        if (ang > 90f) ang -= 180f; if (ang < -90f) ang += 180f;
        float yaw = (autoAlign ? ang : 0f) + extraYaw;
        bag.RotateAround(pivot, Vector3.up, yaw);
        bagT = bag; bagBaseLocal = bag.localPosition; appliedLift = 0f;
        if (bag.parent != null) wrist = new Finger { t = bag.parent };
        // 가방을 쥔 손(가방의 부모 뼈)의 손가락 마디
        if (bag.parent != null)
            foreach (var t in bag.parent.GetComponentsInChildren<Transform>(true))
            {
                if (t == bag || t.IsChildOf(bag)) continue;
                string bn = t.name;
                if (bn.StartsWith("f_") || bn.StartsWith("thumb")) fingers.Add(new Finger { t = t, thumb = bn.StartsWith("thumb") });
            }
        Debug.Log($"[BagTurn] {name}: 가방({bag.name}) {yaw:+0;-0}° 돌림 (자동 {ang:+0;-0}°, 추가 {extraYaw:+0;-0}°) — 손잡이 기준, 손 뼈 {(bag.parent != null ? bag.parent.name : "-")}");
    }
}
