using UnityEngine;

/// 11/15: 팔꿈치~손 위치를 직접 정해 주는 두 마디 IK (Generic 뼈대용)
///  동작이 팔을 몸통 안으로 넣어도, 손을 정한 자리(가슴 앞)에 두고 팔꿈치는 바깥·아래로 빼서 몸을 뚫지 않게 함
///  · Phone: 두 손을 가슴 앞에 모아 가로 폰을 쥔 자세 (폰은 PropHolder BetweenHands가 두 손 사이에 놓음)
///  · Startle: 놀랐을 때 두 손을 가슴 앞 양옆으로 벌림 (팔끼리 겹치지 않게)
///  · Off: 동작 그대로
///  Play 중 값을 바꾸면 바로 보임 → 맞는 값을 알려 주면 고정
[DefaultExecutionOrder(50)]   // NpcReactor(0) 다음, PropHolder(100) 전에
public class HandIK : MonoBehaviour
{
    public enum Mode { Off, Phone, Startle, Grip, Knees, Offset }   // 11/25 Offset: 동작 그대로 두고 손만 살짝 옮김 (임산부 손이 배에 묻히던 문제)   // 11/21 Knees: 두 손을 무릎 위에 모음 (직장인)   // 11/15 Grip: 두 손을 정한 점(gripL/gripR, 예: 카트 손잡이)에
    public Mode mode = Mode.Phone;
    [Range(0f, 1f)] public float weight = 1f;
    public float blendSpeed = 4f;

    [Header("Phone — 가슴 기준(m): 앞, 위, 두 손 간격")]
    public float phoneForward = 0.30f;
    public float phoneUp = -0.12f;
    public float phoneHandGap = 0.19f;   // 11/15 지우가 맞춘 값 (앞 0.3, 위 -0.12, 간격 0.19)
    [Header("Startle — 놀람")]
    public float startleForward = 0.22f;
    public float startleUp = 0.02f;
    public float startleHandGap = 0.42f;
    [Tooltip("11/23: 놀람 자세를 옆으로 옮김(m, +면 오른쪽) — 옆 봉·칸막이를 팔이 뚫지 않게")] public float startleSideShift = 0f;
    [Header("팔꿈치 방향 (바깥, 아래, 뒤)")]
    public Vector3 elbowHint = new Vector3(0.35f, -0.35f, -0.05f);
    [Tooltip("손바닥이 서로(폰)를 보게 돌리기")] public bool aimHands = false;
    [Tooltip("손목 비틀기(도)")] public float handTwist = 0f;
    [Header("Grip — 두 손을 붙일 점 (잡상인 카트 손잡이: SellerVillain이 채움)")]
    public Transform gripL, gripR;
    [Header("Offset — 동작의 손 위치에서 몸 기준으로 옮김(m): 앞, 위, 바깥")]
    public float offsetForward = 0.03f, offsetUp = 0f, offsetOut = 0f;
    [Header("Knees — 무릎 위에 손 모으기 (무릎 기준 m: 위, 몸 쪽, 두 손 간격)")]
    public float kneeUp = 0.07f, kneeBack = 0.06f, kneeHandGap = 0.11f;
    [Tooltip("11/23: 다리를 꼰 자세 — 두 무릎 중 높은 쪽(위에 올린 다리) 위에 손을 올림")] public bool kneeTopOnly = false;
    [Tooltip("11/23: 정자세 — 왼손은 왼무릎, 오른손은 오른무릎 위에 각각")] public bool kneeEach = false;
    [Tooltip("11/23: 무릎 위 손바닥을 아래로(무릎을 덮게) — 아래팔을 같이 비틀어 손목이 꼬이지 않게")] public bool palmsDown = false;
    [Tooltip("손가락 끝이 아래로 숙는 정도 (0 = 수평 앞, 1 = 45° 아래)")] [Range(0f, 1.5f)] public float palmFingerDown = 0.5f;
    [Tooltip("비틀기 중 아래팔이 나눠 갖는 비율 — 나머지는 손목")] [Range(0f, 1f)] public float palmForearmShare = 0.6f;
    [Tooltip("11/23: 손바닥을 아래로 돌린 뒤 엄지를 검지 옆으로 자연스럽게 펴서 붙임 (1 = 완전히, 0 = 애니메이션 그대로)")] [Range(0f, 1f)] public float thumbRelax = 1f;
    [Tooltip("엄지가 몸 안쪽으로 벌어지는 정도 / 아래로 숙는 정도")] public float thumbInward = 0.45f, thumbDown = 0.35f;
    Transform kneeL, kneeR, idxL, idxR, pkyL, pkyR, midL, midR;
    Transform[] thL, thR;
    Vector3 sL, sR; bool hasSmooth;

    NpcReactor npc; Transform chest, uL, fL, hL, uR, fR, hR;
    float w; Mode active = Mode.Phone;   // 끌 때(Off로 사라지는 동안)도 마지막 자세 기준으로

    void Start()
    {
        npc = GetComponent<NpcReactor>();
        if (npc == null) { enabled = false; return; }
        chest = npc.Bone(HumanBodyBones.Chest, "spine.003", "spine.002", "mixamorig:Spine2");
        uL = npc.Bone(HumanBodyBones.LeftUpperArm, "upper_arm.L", "mixamorig:LeftArm");
        fL = npc.Bone(HumanBodyBones.LeftLowerArm, "forearm.L", "mixamorig:LeftForeArm");
        hL = npc.Bone(HumanBodyBones.LeftHand, "hand.L", "mixamorig:LeftHand");
        uR = npc.Bone(HumanBodyBones.RightUpperArm, "upper_arm.R", "mixamorig:RightArm");
        fR = npc.Bone(HumanBodyBones.RightLowerArm, "forearm.R", "mixamorig:RightForeArm");
        hR = npc.Bone(HumanBodyBones.RightHand, "hand.R", "mixamorig:RightHand");
        kneeL = npc.Bone(HumanBodyBones.LeftLowerLeg, "shin.L", "mixamorig:LeftLeg");
        kneeR = npc.Bone(HumanBodyBones.RightLowerLeg, "shin.R", "mixamorig:RightLeg");
        idxL = npc.Bone(HumanBodyBones.LeftIndexProximal, "f_index.01.L", "mixamorig:LeftHandIndex1");
        idxR = npc.Bone(HumanBodyBones.RightIndexProximal, "f_index.01.R", "mixamorig:RightHandIndex1");
        pkyL = npc.Bone(HumanBodyBones.LeftLittleProximal, "f_pinky.01.L", "mixamorig:LeftHandPinky1");
        pkyR = npc.Bone(HumanBodyBones.RightLittleProximal, "f_pinky.01.R", "mixamorig:RightHandPinky1");
        midL = npc.Bone(HumanBodyBones.LeftMiddleProximal, "f_middle.01.L", "mixamorig:LeftHandMiddle1");
        midR = npc.Bone(HumanBodyBones.RightMiddleProximal, "f_middle.01.R", "mixamorig:RightHandMiddle1");
        thL = new[] { npc.Bone(HumanBodyBones.LeftThumbProximal, "thumb.01.L", "mixamorig:LeftHandThumb1"), npc.Bone(HumanBodyBones.LeftThumbIntermediate, "thumb.02.L", "mixamorig:LeftHandThumb2"), npc.Bone(HumanBodyBones.LeftThumbDistal, "thumb.03.L", "mixamorig:LeftHandThumb3") };
        thR = new[] { npc.Bone(HumanBodyBones.RightThumbProximal, "thumb.01.R", "mixamorig:RightHandThumb1"), npc.Bone(HumanBodyBones.RightThumbIntermediate, "thumb.02.R", "mixamorig:RightHandThumb2"), npc.Bone(HumanBodyBones.RightThumbDistal, "thumb.03.R", "mixamorig:RightHandThumb3") };
    }

    public void SetMode(Mode m) { mode = m; }
    public enum Hands { Both, LeftOnly, RightOnly }
    [Tooltip("12/03: 한 손만 움직이기 (뼈 이름 기준 L/R — 예: 코골이 가방 모브는 가방이 hand.R이라 LeftOnly)")] public Hands hands = Hands.Both;

    void LateUpdate()
    {
        w = Mathf.MoveTowards(w, mode == Mode.Off ? 0f : weight, Time.deltaTime * blendSpeed);
        if (mode != Mode.Off) active = mode;
        if (w <= 0.001f || chest == null) return;
        Vector3 f = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized, r = transform.right, u = Vector3.up;
        float fwd = active == Mode.Startle ? startleForward : phoneForward;
        float up = active == Mode.Startle ? startleUp : phoneUp;
        float gap = active == Mode.Startle ? startleHandGap : phoneHandGap;
        Vector3 center = chest.position + f * fwd + u * up;
        if (active == Mode.Startle) center += r * startleSideShift;
        Vector3 tL = center - r * gap * 0.5f, tR = center + r * gap * 0.5f;
        if (active == Mode.Knees)
        {
            if (kneeL == null || kneeR == null) return;
            Vector3 kc = kneeTopOnly ? (kneeL.position.y > kneeR.position.y ? kneeL.position : kneeR.position) : (kneeL.position + kneeR.position) * 0.5f;
            center = kc + u * kneeUp - f * kneeBack;
            tL = center - r * kneeHandGap * 0.5f; tR = center + r * kneeHandGap * 0.5f;
            if (kneeEach) { tL = kneeL.position + u * kneeUp - f * kneeBack; tR = kneeR.position + u * kneeUp - f * kneeBack; }
        }
        if (active == Mode.Offset)
        {
            if (hL == null || hR == null || fL == null || fR == null) return;
            Vector3 oL = f * offsetForward + u * offsetUp - r * offsetOut, oR = f * offsetForward + u * offsetUp + r * offsetOut;
            Vector3 eL = fL.position + (fL.position - hL.position).normalized * 0.05f, eR = fR.position + (fR.position - hR.position).normalized * 0.05f;   // 팔꿈치는 동작 그대로 쪽으로
            Solve(uL, fL, hL, hL.position + oL, eL, w);
            Solve(uR, fR, hR, hR.position + oR, eR, w);
            return;
        }
        if (active == Mode.Grip)
        {
            if (gripL == null || gripR == null) return;
            tL = gripL.position; tR = gripR.position; center = (tL + tR) * 0.5f;
        }
        // 11/23: 무릎 위 손은 자리가 바뀔 때(다리 꼬기 등) 툭 튀지 않고 부드럽게 옮겨 감
        if (active == Mode.Knees)
        {
            float k = hasSmooth ? 1f - Mathf.Exp(-Time.deltaTime * 6f) : 1f;
            sL = Vector3.Lerp(sL, tL, k); sR = Vector3.Lerp(sR, tR, k); hasSmooth = true;
            tL = sL; tR = sR;
        }
        else hasSmooth = false;
        // 12/03: 좌우 반전된 인물(가방 모브 등)은 L 팔이 오른쪽에 있음 → 실제 위치로 바깥쪽 방향을 정함
        Vector3 outL = uL != null && chest != null && Vector3.Dot(uL.position - chest.position, r) > 0f ? r : -r, outR = -outL;
        bool doL = hands != Hands.RightOnly, doR = hands != Hands.LeftOnly;
        if (doL) Solve(uL, fL, hL, tL, uL != null ? uL.position + (outL * elbowHint.x + u * elbowHint.y + f * elbowHint.z) : Vector3.zero, w);
        if (doR) Solve(uR, fR, hR, tR, uR != null ? uR.position + (outR * elbowHint.x + u * elbowHint.y + f * elbowHint.z) : Vector3.zero, w);
        if (palmsDown && active == Mode.Knees)
        {
            if (doL) { PalmDown(fL, hL, idxL, pkyL, midL, -outL, f, w); RelaxThumb(thL, hL, midL, idxL, -outL, w * thumbRelax); }    // 엄지(검지 쪽)가 몸 안쪽
            if (doR) { PalmDown(fR, hR, idxR, pkyR, midR, -outR, f, w); RelaxThumb(thR, hR, midR, idxR, -outR, w * thumbRelax); }
        }
        if (aimHands && active == Mode.Phone)
        {
            Aim(hL, fL, center, w); Aim(hR, fR, center, w);
        }
    }

    // 위팔(a)·아래팔(b)·손(c): 손이 target에 오도록, 팔꿈치는 hint 쪽으로
    public static void Solve(Transform a, Transform b, Transform c, Vector3 target, Vector3 hint, float w)
    {
        if (a == null || b == null || c == null) return;
        float la = Vector3.Distance(a.position, b.position), lb = Vector3.Distance(b.position, c.position);
        Vector3 at = target - a.position;
        float d = Mathf.Clamp(at.magnitude, Mathf.Abs(la - lb) + 1e-3f, la + lb - 1e-3f);
        Vector3 dir = at.normalized;
        float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f);
        Vector3 bend = Vector3.ProjectOnPlane(hint - a.position, dir);
        if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.down, dir);
        bend.Normalize();
        Vector3 elbow = a.position + dir * (la * cosA) + bend * (la * Mathf.Sqrt(1f - cosA * cosA));
        Quaternion ra = Quaternion.FromToRotation(b.position - a.position, elbow - a.position) * a.rotation;
        a.rotation = Quaternion.Slerp(a.rotation, ra, w);
        Vector3 tgt = a.position + dir * d;   // 팔 길이 안으로 줄인 목표
        Quaternion rb = Quaternion.FromToRotation(c.position - b.position, tgt - b.position) * b.rotation;
        b.rotation = Quaternion.Slerp(b.rotation, rb, w);
    }

    // 11/23: 손바닥을 아래로 — 손가락은 앞(조금 아래), 검지 쪽(엄지 쪽)은 몸 안쪽(medial)을 향하게.
    //  손 뼈 축이 모델마다 달라서, 실제 손가락 뼈 위치(검지·새끼·가운데 손가락 시작점)로 지금 방향을 재서 맞춤
    void PalmDown(Transform fore, Transform hand, Transform idx, Transform pky, Transform mid, Vector3 medial, Vector3 f, float w)
    {
        if (fore == null || hand == null || idx == null || pky == null) return;
        Vector3 axis = (hand.position - fore.position).normalized;   // 아래팔 축
        // 1) 아래팔을 축으로 비틀어 검지 쪽이 안쪽을 보게 (일부만 — 나머지는 손목에서)
        Vector3 side = Vector3.ProjectOnPlane(idx.position - pky.position, axis), want = Vector3.ProjectOnPlane(medial, axis);
        if (side.sqrMagnitude > 1e-8f && want.sqrMagnitude > 1e-8f)
        {
            float ang = Vector3.SignedAngle(side, want, axis) * palmForearmShare * w;
            fore.rotation = Quaternion.AngleAxis(ang, axis) * fore.rotation;
        }
        // 2) 손: 손가락 방향·검지 쪽 방향을 목표 방향으로
        Vector3 fing = ((mid != null ? mid.position : (idx.position + pky.position) * 0.5f) - hand.position).normalized;
        Vector3 cs = idx.position - pky.position;
        Vector3 dFing = (Vector3.ProjectOnPlane(axis, Vector3.up).normalized + Vector3.down * palmFingerDown).normalized;
        if (Vector3.Dot(dFing, f) < 0f) dFing = (f + Vector3.down * palmFingerDown).normalized;   // 손가락이 몸 쪽으로 꺾이지 않게
        Vector3 dSide = Vector3.ProjectOnPlane(medial, dFing);
        if (fing.sqrMagnitude < 1e-6f || Vector3.ProjectOnPlane(cs, fing).sqrMagnitude < 1e-8f || dSide.sqrMagnitude < 1e-8f) return;
        Quaternion cur = Quaternion.LookRotation(fing, Vector3.ProjectOnPlane(cs, fing).normalized);
        Quaternion des = Quaternion.LookRotation(dFing, dSide.normalized);
        hand.rotation = Quaternion.Slerp(hand.rotation, des * Quaternion.Inverse(cur) * hand.rotation, w);
    }

    // 11/23: 엄지 — 애니메이션의 엄지 굽힘이 손을 뒤집은 뒤엔 옆으로 꺾여 보여서,
    //  엄지 마디마다 '손가락 방향 + 조금 안쪽 + 조금 아래' 쪽으로 곧게 펴 검지 옆에 붙임 (무릎을 감싸는 느낌)
    void RelaxThumb(Transform[] th, Transform hand, Transform mid, Transform idx, Vector3 medial, float w)
    {
        if (th == null || hand == null || w <= 0f) return;
        Vector3 fing = ((mid != null ? mid.position : idx != null ? idx.position : hand.position + hand.forward) - hand.position).normalized;
        Vector3 want = (fing + medial * thumbInward + Vector3.down * thumbDown).normalized;
        for (int i = 0; i < th.Length; i++)
        {
            var b = th[i]; if (b == null) continue;
            Transform child = i + 1 < th.Length ? th[i + 1] : (b.childCount > 0 ? b.GetChild(0) : null);
            if (child == null) break;
            Vector3 cur = child.position - b.position; if (cur.sqrMagnitude < 1e-8f) continue;
            Quaternion q = Quaternion.FromToRotation(cur, want) * b.rotation;
            b.rotation = Quaternion.Slerp(b.rotation, q, w * (i == 0 ? 1f : 0.85f));   // 끝마디는 아주 살짝 굽은 채로
        }
    }

    // 손등→손가락 방향은 아래팔 방향 그대로 두고, 손바닥이 폰(가운데)을 향하게 살짝 돌림
    void Aim(Transform hand, Transform fore, Vector3 center, float w)
    {
        if (hand == null || fore == null) return;
        Vector3 along = (hand.position - fore.position).normalized;
        Vector3 toC = Vector3.ProjectOnPlane(center - hand.position, along);
        if (toC.sqrMagnitude < 1e-6f) return;
        Quaternion want = Quaternion.LookRotation(along, -toC.normalized) * Quaternion.Euler(0f, 0f, handTwist);
        Quaternion cur = Quaternion.LookRotation(along, hand.rotation * Vector3.up);
        Quaternion delta = want * Quaternion.Inverse(cur);
        hand.rotation = Quaternion.Slerp(hand.rotation, delta * hand.rotation, w * 0.5f);
    }
}
