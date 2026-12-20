using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 11/22: 씬 3 휴대폰 소음원(스피커 아저씨) 인터랙션
///  ① 아저씨가 이어폰 없이 뉴스를 봄 (폰은 두 손 사이 — PropHolder) → 휴대폰 둘레에 깜빡이는 원
///  ② 손을 폰에 대고 쥐면(손 추적: 주먹·꼬집기 / 컨트롤러: 그립·트리거) 빼앗음 → 아저씨 놀람 "어이!"
///  ③ 소리 끄기 — 두 가지 다 됨
///     · 다른 손 검지로 화면을 누름 → 딸깍, 화면이 꺼짐 (화면 가운데 작은 원이 깜빡여 안내)
///     · 던지거나 떨어뜨려 세게 부딪힘 → 소리 꺼짐
///  ④ (선택) 꺼진 폰을 아저씨 손 쪽으로 가져가 놓으면 돌려받음 (아저씨 손 쪽에 원 깜빡) → 머쓱하게 들고 있음
///  반응: 헤드셋 대학생 웃고 편해짐, 직장인 살짝 웃고 다리 꼬고 편히 앉음
///  소리가 꺼진 순간 = 해결 (ISubwayPuzzle)
/// </summary>
[DefaultExecutionOrder(120)]   // 11/22: 아저씨 손 IK(50) 뒤에 — 돌려받은 폰을 무릎 위 두 손 사이에
public class PhoneSpeakerVillain : MonoBehaviour, ISubwayPuzzle
{
    public enum State { Watching, Held, Loose, Returned }
    public State CurrentState { get; private set; } = State.Watching;

    [Header("연결 (메뉴 37이 채움)")]
    public NpcReactor speaker;
    public Transform phone;
    public NoiseSource news;
    public NpcReactor mobHeadset, mobOffice;

    [Header("잡기")]
    [Tooltip("손(꼬집는 점)이 폰에서 이 거리(m) 안이면 잡을 수 있음")] public float grabRadius = 0.14f;
    [Tooltip("손가락 끝~손목 평균 거리(m)가 이보다 작으면 '쥠'")] public float gripCurl = 0.13f, gripOpen = 0.16f;
    [Tooltip("쥔 손을 편 뒤 이 시간(초)이 지나면 놓음")] public float letGoSeconds = 0.25f;
    [Header("화면 누르기")]
    [Tooltip("손가락 끝이 화면 위 이 거리(m) 안이면 누른 것 — 11/25: 0.02는 손 떨림에 지나쳐서 넓힘")] public float tapDepth = 0.045f;
    [Tooltip("11/25: 화면을 뚫고 들어간 깊이(m)까지도 누른 것으로 (손이 폰을 통과해도 인정)")] public float tapThrough = 0.05f;
    [Tooltip("11/25: 화면 가장자리 바깥 여유(m)")] public float tapMargin = 0.025f;
    [Header("던지기")]
    [Tooltip("이 속도(m/s) 이상으로 부딪히면 소리 꺼짐")] public float impactSpeed = 2.0f;
    [Tooltip("놓을 때 손 속도 × 이 값으로 날아감 — 11/25: 1.25→1.6")] public float throwBoost = 1.6f;
    [Tooltip("11/25: 최근 이 시간(초) 동안 가장 빨랐던 손 속도로 던짐 (손을 펴는 판정이 늦어 속도가 줄어든 뒤 놓이던 문제)")] public float throwWindow = 0.2f;
    [Tooltip("11/25: 손이 이 속도(m/s) 이상으로 움직이다 펴지면 기다리지 않고 바로 놓음 / 손 추적이 끊겨도 놓음")] public float throwFastSpeed = 1.3f;
    [Header("돌려주기")]
    [Tooltip("꺼진 폰을 아저씨 손에서 이 거리(m) 안에서 놓으면 돌려받음 — 11/25: 0.3→0.45")] public float returnRadius = 0.45f;
    [Tooltip("11/25: 꺼진 폰을 든 플레이어가 아저씨 가슴에서 이 거리(m) 안이면 아저씨가 두 손을 내밂")] public float reachOutDistance = 1.1f;
    [Tooltip("11/25: 내민 손이 폰에 이만큼(m) 가까이 이 시간(초) 머물면 아저씨가 받아 감 (손을 안 펴도)")] public float takeRadius = 0.16f, takeSeconds = 0.35f;
    [Tooltip("11/25: 아저씨 팔이 가슴에서 뻗는 최대 거리(m)")] public float reachMax = 0.45f;
    [Tooltip("11/25 2차: 내민 두 손 사이 간격(m, 손목 기준) — 0.15는 두 손이 겹쳐서, 0.28은 옆 봉에 걸릴 수 있어 0.23 (확정)")] public float reachHandGap = 0.23f;
    [Tooltip("11/25 2차: 꺼진 폰을 아저씨 쪽으로 던지거나 떨어뜨려도 — 날아오는 폰이 손 이 거리(m) 안 또는 몸 앞 범위에 들어오면 받음")] public float catchRadius = 0.4f;
    [Header("안내 원")]
    [Tooltip("플레이어(머리)가 폰에서 이 거리(m) 안이면 폰 둘레에 원 — 11/22: 2.4는 시작 자리에서 바로 떠서 1.6")] public float hintDistance = 0.95f;   /* 11/22 2차: 1.6도 시작 자리에서 떠서 — 거의 아저씨 바로 앞 */
    [Tooltip("씬이 시작되고 최소 이 시간(초) 뒤")] public float hintDelay = 4f;
    [Tooltip("11/22: 대학생·직장인이 흘겨보며 불편해한 뒤 이 시간(초)이 지나야 원 표시 — 불편한 반응을 먼저 보게")] public float hintAfterGlance = 2.5f;
    [Header("소리")]
    public AudioClip heyClip, coughClip, laughMale, laughFemale, impactClip;
    [Range(0f, 1f)] public float heyVolume = 0.7f;
    [Header("화면 방향 (자동: 시작할 때 아저씨 얼굴 쪽 면 = 화면)")]
    public bool autoScreenSide = true;
    [Tooltip("폰 모델 기준 화면 쪽 (+1 / -1, 폰 두께 방향 z)")] public float screenSign = 1f;

    public bool Solved => silenced;
    public float Progress => silenced ? 1f : CurrentState == State.Held ? 0.5f : 0f;
    bool silenced, sceneActive = true, ready, annoyanceSeen;

    // 내부
    class HandInfo { public Transform anchor; public OVRHand hand; public OVRSkeleton skel; public OVRInput.Controller ctrl; public bool grip, known; public Transform[] tips; public Transform wrist, thumbTip, indexTip, middleTip; public Vector3 prev, vel; public bool hasPrev;
        public readonly Queue<(float t, Vector3 v)> hist = new Queue<(float, Vector3)>(); }
    // 11/25: 최근 throwWindow초 안에서 가장 빠른 손 속도
    Vector3 PeakVel(HandInfo h)
    {
        Vector3 best = h.vel; foreach (var e in h.hist) if (e.v.sqrMagnitude > best.sqrMagnitude) best = e.v;
        return best;
    }
    readonly List<HandInfo> hands = new List<HandInfo>();
    HandInfo holder; float openT;
    PropHolder holderProp; HandIK ik;
    Rigidbody rb; BoxCollider box;
    Vector3 halfSize = new Vector3(0.04f, 0.078f, 0.007f), center;   // 폰 기준 반크기·가운데 (Start에서 계산)
    Transform playerHead; float sceneT;
    Transform ringPhone, ringScreen, ringReturn; GameObject screenOff;
    AudioSource sfx;

    IEnumerator Start()
    {
        var cam = Camera.main; if (cam != null) playerHead = cam.transform;
        if (speaker == null) speaker = GetComponent<NpcReactor>();
        ik = GetComponent<HandIK>();
        if (phone != null)
        {
            holderProp = phone.GetComponent<PropHolder>();
            if (news == null) news = phone.GetComponent<NoiseSource>();
            var mf = phone.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                var b = mf.sharedMesh.bounds;   // 메시 기준 → 폰 기준
                Vector3 s = Vector3.Scale(mf.transform.lossyScale, Inv(phone.lossyScale));
                center = phone.InverseTransformPoint(mf.transform.TransformPoint(b.center));
                halfSize = Vector3.Scale(b.extents, Abs(s));
            }
            rb = phone.GetComponent<Rigidbody>(); if (rb == null) rb = phone.gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.useGravity = true; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; rb.mass = 0.2f;
            box = phone.GetComponent<BoxCollider>(); if (box == null) box = phone.gameObject.AddComponent<BoxCollider>();
            box.center = center; box.size = halfSize * 2f; box.enabled = false;
            if (news != null) { news.silenceOnImpact = true; news.impactSpeed = impactSpeed; news.onImpact += OnPhoneImpact; }
        }
        foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (t.name == "LeftHandAnchor" || t.name == "RightHandAnchor")
            {
                bool left = t.name.StartsWith("Left");
                var h = new HandInfo { anchor = t, ctrl = left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch, hand = t.GetComponentInChildren<OVRHand>(true) };
                if (h.hand == null)
                    foreach (var oh in FindObjectsByType<OVRHand>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (oh.name.Contains(left ? "Left" : "Right") || oh.transform.parent != null && oh.transform.parent.name.Contains(left ? "Left" : "Right")) { h.hand = oh; break; }
                if (h.hand != null) h.skel = h.hand.GetComponent<OVRSkeleton>();
                if (h.skel == null)   // 11/26: 손 뼈대가 다른 오브젝트에 있으면(Building Block) 이름으로 찾음
                    foreach (var sk in FindObjectsByType<OVRSkeleton>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (sk.GetSkeletonType().ToString().Contains(left ? "Left" : "Right") || sk.name.Contains(left ? "Left" : "Right")) { h.skel = sk; break; }
                hands.Add(h);
            }
        sfx = new GameObject("PhoneSfx").AddComponent<AudioSource>(); sfx.transform.SetParent(speaker != null && speaker.Head != null ? speaker.Head : transform, false);
        sfx.spatialBlend = 1f; sfx.minDistance = 1.5f; sfx.maxDistance = 10f; sfx.playOnAwake = false;
        yield return new WaitForSeconds(0.5f);
        FitStartleAwayFromPole();
        // 화면 쪽 자동 판단: 지금(아저씨가 보고 있을 때) 아저씨 얼굴 쪽을 향한 면
        if (autoScreenSide && phone != null && speaker != null && speaker.Head != null)
            screenSign = Vector3.Dot(phone.forward, speaker.Head.position - phone.TransformPoint(center)) >= 0f ? 1f : -1f;
        ready = true;
        Debug.Log($"[Phone] 준비 — 손 {hands.Count}개, 폰 크기 {Vector3.Scale(halfSize * 2f, Abs(phone.lossyScale)):F3}m, 화면 쪽 {(screenSign > 0 ? "+z" : "-z")}");
    }

    // 11/23: 빼앗겼을 때 놀라 드는 팔이 옆 봉(문 쪽 칸막이)을 뚫지 않게 — 몸 양옆 중 막힌 쪽 반대로 자세를 옮기고 폭을 줄임
    void FitStartleAwayFromPole()
    {
        if (ik == null || speaker == null) return;
        var chest = speaker.Bone(HumanBodyBones.Chest, "spine.003", "spine.002", "mixamorig:Spine2"); if (chest == null) return;
        Physics.SyncTransforms();
        int Hits(float side)
        {
            int n = 0;
            for (float d = 0.2f; d <= 0.45f; d += 0.05f)
                foreach (var c in Physics.OverlapSphere(chest.position + speaker.transform.right * side * d + speaker.transform.forward * 0.15f, 0.05f, ~0, QueryTriggerInteraction.Ignore))
                    if (c.GetComponentInParent<NpcReactor>() == null && c.attachedRigidbody == null) { n++; break; }
            return n;
        }
        int left = Hits(-1f), right = Hits(1f);
        if (left == right) return;
        ik.startleSideShift = left > right ? 0.07f : -0.07f;   // 막힌 쪽 반대로
        ik.startleHandGap = 0.34f; ik.elbowHint = new Vector3(0.22f, -0.35f, 0f);
        Debug.Log($"[Phone] 놀람 자세: {(left > right ? "왼쪽" : "오른쪽")}에 봉 → 반대쪽으로 {Mathf.Abs(ik.startleSideShift)}m, 손 간격 0.34m");
    }

    static Vector3 Inv(Vector3 v) => new Vector3(1f / Mathf.Max(1e-6f, v.x), 1f / Mathf.Max(1e-6f, v.y), 1f / Mathf.Max(1e-6f, v.z));
    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    Vector3 PhoneCenter => phone.TransformPoint(center);
    Vector3 ScreenNormal => phone.forward * screenSign;

    // ───────── 씬 진행
    int glanceBase = -1;
    public void SetSceneActive(bool active) { sceneActive = active; if (!active) Hints(false, false, false); if (active) { sceneT = 0f; glanceBase = -1; } }
    bool MobsShowedAnnoyance()
    {
        int c = (mobHeadset != null ? mobHeadset.GlanceCount : 0) + (mobOffice != null ? mobOffice.GlanceCount : 0);
        if (glanceBase < 0) glanceBase = c;
        if (mobHeadset == null && mobOffice == null) return true;
        float last = Mathf.Max(mobHeadset != null ? mobHeadset.LastGlanceTime : -99f, mobOffice != null ? mobOffice.LastGlanceTime : -99f);
        return c > glanceBase && Time.time > last + hintAfterGlance;
    }
    public void ForceSolve() { if (!silenced) StartCoroutine(TestFlow(true)); }
    /// 12/01: 해결 못 한 채 씬 3이 끝남 → 돌려받은 뒤의 마지막 모습으로 (소리·웃음 없이)
    ///  폰: 꺼진 화면, 아저씨 허벅지 위에 엎어 둠 / 아저씨: 정자세·양손 무릎·살짝 움츠림 / 대학생·직장인: 평온
    public void Settle()
    {
        if (!ready || phone == null || silenced) return;
        StopAllCoroutines();
        silenced = true; settled = true; returning = false; reaching = false; takeT = 0f; holder = null;
        if (news != null) news.Silence();
        Hints(false, false, false);
        ScreenOff();
        CurrentState = State.Returned;
        if (rb != null) { rb.isKinematic = true; } if (box != null) box.enabled = false;
        if (holderProp != null) holderProp.enabled = false;
        if (ik != null) { ik.kneeEach = true; ik.palmsDown = true; ik.kneeUp = handKneeUp; ik.kneeBack = handKneeBack; ik.SetMode(HandIK.Mode.Knees); }
        if (speaker != null) { speaker.Play("SitIdle", 0f); speaker.hunch = 8f; speaker.LookAtPoint(speaker.transform.position + speaker.transform.forward * 1.2f + Vector3.up * 0.2f, 8f); }
        phone.SetPositionAndRotation(HeldOnKnees(), LapRot());
        if (mobHeadset != null) { mobHeadset.StopSighing(); mobHeadset.idleGlance = null; mobHeadset.glanceSigh = null; mobHeadset.Play("Calm", 0f); }
        if (mobOffice != null)
        {
            mobOffice.StopSighing(); mobOffice.idleGlance = null; mobOffice.glanceSigh = null; mobOffice.Play("Calm", 0f); mobOffice.legsTogether = 0f;
            var oik = mobOffice.GetComponent<HandIK>(); if (oik != null) { oik.kneeTopOnly = true; oik.kneeUp = 0.06f; oik.kneeBack = 0.05f; oik.kneeHandGap = 0.09f; oik.SetMode(HandIK.Mode.Knees); }
        }
        Debug.Log("[Phone] (해결 못 함) 정리 — 꺼진 폰을 아저씨 무릎 위에, 대학생·직장인 평온");
    }

    void Update()
    {
        if (!ready || phone == null) return;
        float dt = Time.deltaTime; sceneT += dt;
        foreach (var h in hands) { UpdateHand(h, dt); }

        switch (CurrentState)
        {
            case State.Watching:
            case State.Loose:
                if (!sceneActive) break;
                if (CurrentState == State.Loose && tossed && CatchToss(dt)) break;
                foreach (var h in hands)
                    if (h.anchor != null && h.anchor.gameObject.activeInHierarchy && h.grip && NearPhone(h)) { Grab(h); break; }   // 12/10: 더 쉽게 — 손 어느 부분이든 폰 가까이서 쥐면
                break;
            case State.Held:
                if (holder == null || !holder.anchor.gameObject.activeInHierarchy) { Release(Vector3.zero); break; }
                bool visibleOpen = holder.known && !holder.grip;
                openT = visibleOpen ? openT + dt : 0f;
                Vector3 peak = PeakVel(holder);
                bool fast = peak.magnitude > throwFastSpeed;
                // 11/25: 빠르게 휘두르다 펴면 바로 놓음 · 휘두르는 중 손 추적이 끊겨도 놓음 (예전엔 0.25초 기다리는 동안 손이 멈춰 힘없이 떨어짐)
                if (openT > letGoSeconds || fast && (openT > 0.04f || !holder.known)) { Release(fast ? peak : holder.vel); break; }
                FollowHand(holder, dt);
                if (!silenced) CheckTap();
                else if (UpdateReachOut(dt)) break;
                break;
        }
        bool near = playerHead != null && (playerHead.position - PhoneCenter).sqrMagnitude < hintDistance * hintDistance;
        if (near) { Vector3 fd = playerHead.position - PhoneCenter; fd.y = 0f; near = fd.magnitude < hintFlatRange; }   // 12/05: 바닥 기준 거리로 더 좁게 (씬에 저장된 2.4는 높이 차까지 포함돼 너무 멀리서 떴음)
        if (sceneActive && !annoyanceSeen && CurrentState == State.Watching) annoyanceSeen = MobsShowedAnnoyance();
        Hints(sceneActive && !silenced && CurrentState != State.Held && near && sceneT > hintDelay && (annoyanceSeen || CurrentState == State.Loose),
              sceneActive && !silenced && CurrentState == State.Held,
              sceneActive && silenced && CurrentState == State.Held);
    }

    void LateUpdate()
    {
        // 들고 있는 동안 아저씨는 폰을 눈으로 쫓음
        if (CurrentState == State.Held && !silenced && speaker != null && Time.frameCount % 20 == 0) speaker.LookAt(phone, 0.5f);
        // 12/08: 폰을 뺏은 뒤 소리를 끌 때까지 대학생·직장인은 플레이어를 봄 (처음 잠깐 폰을 본 뒤) — 한숨은 뺏는 순간 멈춤
        if (mobsEngaged && !silenced && Time.time > engageLookAt && Time.frameCount % 10 == 0)
            foreach (var m in new[] { mobHeadset, mobOffice }) if (m != null) m.LookAtPlayer(0.5f);
        if (CurrentState == State.Returned && !returning) phone.SetPositionAndRotation(HeldOnKnees(), LapRot());   // 11/23: 한쪽 허벅지 위에 엎어 두고 두 손은 양 무릎 위 (정자세)
        if (screenOff != null) screenOff.transform.SetPositionAndRotation(PhoneCenter + ScreenNormal * (halfSize.z * Mathf.Abs(phone.lossyScale.z) + 0.0015f), Quaternion.LookRotation(-ScreenNormal, phone.up));
    }

    // ───────── 손
    void UpdateHand(HandInfo h, float dt)
    {
        if (h.anchor == null) return;
        h.grip = Gripping(h, out h.known);
        Vector3 p = h.anchor.position;
        if (h.hasPrev && dt > 1e-4f) h.vel = Vector3.Lerp(h.vel, (p - h.prev) / dt, 0.4f);
        h.prev = p; h.hasPrev = true;
        h.hist.Enqueue((Time.time, h.vel)); while (h.hist.Count > 0 && h.hist.Peek().t < Time.time - throwWindow) h.hist.Dequeue();
        if (h.skel != null && h.skel.IsInitialized && h.thumbTip == null && h.skel.Bones != null)
            foreach (var b in h.skel.Bones)
            {
                if (b == null || b.Transform == null) continue;
                string n = b.Id.ToString();
                if (n.Contains("ThumbTip")) h.thumbTip = b.Transform;
                if (n.Contains("IndexTip")) h.indexTip = b.Transform;
                if (n.Contains("MiddleTip")) h.middleTip = b.Transform;
            }
    }
    [Tooltip("12/10: 손 어느 부분(엄지·검지·가운데 끝, 손목)이든 폰에서 이 거리(m) 안에서 쥐면 잡힘")] public float snatchRadius = 0.2f;
    [Tooltip("12/10: 쥔 것으로 보는 꼬집기 세기 (0.6→0.45)")] public float pinchGrip = 0.45f;
    bool NearPhone(HandInfo h)
    {
        Vector3 c = PhoneCenter; float r2 = Mathf.Max(grabRadius, snatchRadius); r2 *= r2;
        if ((GrabPoint(h) - c).sqrMagnitude < r2 || (h.anchor.position - c).sqrMagnitude < r2) return true;
        foreach (var t in new[] { h.thumbTip, h.indexTip, h.middleTip }) if (t != null && (t.position - c).sqrMagnitude < r2) return true;
        return false;
    }
    Vector3 GrabPoint(HandInfo h) => h.thumbTip != null && h.indexTip != null && h.hand != null && h.hand.IsTracked ? (h.thumbTip.position + h.indexTip.position) * 0.5f : h.anchor.position;
    bool Gripping(HandInfo h, out bool known)
    {
        known = false; bool g = false;
        if (OVRInput.IsControllerConnected(h.ctrl))
        {
            known = true;
            if (OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, h.ctrl) > 0.4f || OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, h.ctrl) > 0.4f) g = true;
        }
        if (h.hand != null && h.hand.IsTracked && (h.hand.IsDataHighConfidence || CurrentState != State.Held))   // 12/10: 잡을 때는 추적 신뢰도가 조금 낮아도 인정
        {
            known = true;
            if (h.hand.GetFingerPinchStrength(OVRHand.HandFinger.Index) > pinchGrip || h.hand.GetFingerPinchStrength(OVRHand.HandFinger.Middle) > pinchGrip) g = true;
            float c = Curl(h); if (c > 0f && c < (h.grip ? gripOpen : gripCurl)) g = true;
        }
        if (!known) g = false;
        return g;
    }
    float Curl(HandInfo h)
    {
        if (h.skel == null || !h.skel.IsInitialized || h.skel.Bones == null) return -1f;
        if (h.tips == null || h.tips.Length == 0 || h.wrist == null)
        {
            var tl = new List<Transform>();
            foreach (var b in h.skel.Bones)
            {
                if (b == null || b.Transform == null) continue;
                string n = b.Id.ToString();
                if (n.Contains("IndexTip") || n.Contains("MiddleTip") || n.Contains("RingTip")) tl.Add(b.Transform);
                if (h.wrist == null && (n.Contains("WristRoot") || n.EndsWith("Wrist"))) h.wrist = b.Transform;
            }
            h.tips = tl.ToArray();
        }
        if (h.wrist == null || h.tips.Length == 0) return -1f;
        float s = 0f; foreach (var t in h.tips) s += Vector3.Distance(t.position, h.wrist.position);
        return s / h.tips.Length;
    }

    // ───────── 잡기·놓기
    void Grab(HandInfo h)
    {
        bool fromSpeaker = CurrentState == State.Watching;
        holder = h; openT = 0f;
        if (holderProp != null) holderProp.enabled = false;
        rb.isKinematic = true; box.enabled = false;
        CurrentState = State.Held;
        Debug.Log($"[Phone] 폰 잡음 ({h.anchor.name}){(fromSpeaker ? " — 아저씨에게서 빼앗음" : "")}");
        if (fromSpeaker) StartCoroutine(SnatchReactions());
    }
    // 11/26: 쥔 손 안(손바닥 가운데~가운데 손가락 시작점 사이)에 폰이 오게 — 예전엔 손 위치(손목)에 붙어 손목 위로 올라왔음
    [Tooltip("11/26: 폰 가운데를 손바닥에서 손가락 쪽으로 옮기는 비율 (0 = 손바닥 가운데, 1 = 가운데 손가락 시작 마디)")] [Range(0f, 1.5f)] public float holdTowardFingers = 0.6f;
    [Tooltip("11/26: 손 뼈를 못 찾았을 때 손 위치에서 손가락 쪽으로(m)")] public float holdFallbackForward = 0.07f;
    Vector3 HoldPoint(HandInfo h)
    {
        if (h.hand != null && h.hand.IsTracked && h.skel != null && h.skel.IsInitialized && h.skel.Bones != null)
        {
            Transform palm = null, wrist = null, mid = null;
            foreach (var b in h.skel.Bones)
            {
                if (b == null || b.Transform == null) continue; string n = b.Id.ToString();
                if (n.Contains("Palm")) palm = b.Transform;
                else if (n.Contains("Wrist")) wrist = b.Transform;
                else if (n.Contains("MiddleProximal") || n.EndsWith("Middle1")) mid = b.Transform;
            }
            Vector3 p0 = palm != null ? palm.position : wrist != null && mid != null ? Vector3.Lerp(wrist.position, mid.position, 0.5f) : h.anchor.position;
            if (mid != null) { if (!holdLogged) { holdLogged = true; Debug.Log("[Phone] 폰 위치: 손 뼈(손바닥·가운데 손가락) 기준"); } return Vector3.LerpUnclamped(p0, mid.position, holdTowardFingers); }
        }
        if (!holdLogged) { holdLogged = true; Debug.Log("[Phone] 폰 위치: 손 뼈를 못 찾아 손 위치 + 앞으로 " + holdFallbackForward + "m"); }
        return h.anchor.position + h.anchor.forward * holdFallbackForward;
    }
    bool holdLogged;
    void FollowHand(HandInfo h, float dt)
    {
        Vector3 gp = h.anchor != null && h.anchor.name == "TestHand" ? GrabPoint(h) : HoldPoint(h);
        Vector3 toHead = playerHead != null ? (playerHead.position - gp).normalized : -h.anchor.forward;
        // 화면이 플레이어 얼굴을 보게, 세로로
        Quaternion want = Quaternion.LookRotation(toHead * screenSign, Vector3.up);
        Vector3 wantPos = gp + toHead * 0.02f - (want * Vector3.Scale(center, phone.lossyScale));
        float k = 1f - Mathf.Exp(-dt * 25f);
        phone.SetPositionAndRotation(Vector3.Lerp(phone.position, wantPos, k), Quaternion.Slerp(phone.rotation, want, k));
    }
    void Release(Vector3 vel)
    {
        var h = holder; holder = null;
        if (silenced && speaker != null && InReturnZone(PhoneCenter)) { StartCoroutine(ReturnToSpeaker()); return; }
        StopReachOut();
        tossed = silenced; tossT = 0f;   // 꺼진 뒤에 놓은 폰 = 돌려주려고 던진 것 (받을 수 있음)
        CurrentState = State.Loose;
        box.enabled = true; rb.isKinematic = false;
        rb.linearVelocity = vel * throwBoost;
        // 11/25: 던지면 날아가는 방향을 축으로 휙 도는 회전 (예전: 아무 방향 무작위)
        rb.angularVelocity = vel.magnitude > 1f ? Vector3.Cross(Vector3.up, vel.normalized) * Mathf.Clamp(vel.magnitude * 5f, 6f, 22f) + Random.insideUnitSphere * 3f : Random.insideUnitSphere * 3f;
        if (vel.magnitude > 1.5f) PlayWhoosh(vel.magnitude);
        Debug.Log($"[Phone] 폰 놓음 — 속도 {vel.magnitude:F1}m/s → {vel.magnitude * throwBoost:F1}m/s {(vel.magnitude > 1.5f ? "(던짐)" : "")}");
    }
    Vector3 SpeakerHands()
    {
        if (speaker == null) return transform.position;
        var l = speaker.Bone(HumanBodyBones.LeftHand, "hand.L", "mixamorig:LeftHand"); var r = speaker.Bone(HumanBodyBones.RightHand, "hand.R", "mixamorig:RightHand");
        if (l != null && r != null) return (l.position + r.position) * 0.5f;
        return speaker.transform.position + speaker.transform.forward * 0.3f + Vector3.up * 0.7f;
    }

    // ───────── 소리 끄기
    // 11/25: 화면 누르기 — 손가락(검지·가운데) 끝이 화면 위아래 넓은 두께 안에 들어오면 (화면을 뚫고 들어가도 인정)
    void CheckTap()
    {
        foreach (var h in hands)
        {
            if (h == holder || h.anchor == null || !h.anchor.gameObject.activeInHierarchy) continue;
            bool tracked = h.hand != null && h.hand.IsTracked;
            if (tracked && (h.indexTip != null || h.middleTip != null))
            {
                if (h.indexTip != null && OnScreen(h.indexTip.position)) { Silence(true); return; }
                if (h.middleTip != null && OnScreen(h.middleTip.position)) { Silence(true); return; }
            }
            else if (OVRInput.IsControllerConnected(h.ctrl))
            {
                if (OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, h.ctrl) > 0.5f && OnScreen(h.anchor.position)) { Silence(true); return; }
            }
            else if (tracked && OnScreen(h.anchor.position)) { Silence(true); return; }   // 손가락 뼈를 못 찾았으면 손 위치로
        }
    }
    bool OnScreen(Vector3 tip)
    {
        Vector3 l = phone.InverseTransformPoint(tip) - center;
        Vector3 ls = Abs(phone.lossyScale);
        float x = l.x * ls.x, y = l.y * ls.y, z = l.z * ls.z * screenSign;   // 화면 바깥쪽이 +z
        float hx = halfSize.x * ls.x, hy = halfSize.y * ls.y, hz = halfSize.z * ls.z;
        return Mathf.Abs(x) < hx + tapMargin && Mathf.Abs(y) < hy + tapMargin && z > hz - tapThrough && z < hz + tapDepth;
    }

    // ───────── 11/25: 돌려주기 — 아저씨가 두 손을 내밀고, 손 근처면 받아 감
    float takeT; bool reaching;
    bool tossed; float tossT;
    // 11/25 2차: 꺼진 폰을 아저씨 쪽으로 던짐 → 손·몸 앞에 들어오면 받음 (놓친 폰이 바닥에 멈추면 그만)
    bool CatchToss(float dt)
    {
        tossT += dt;
        if (tossT > 2.5f || settled && tossT > 0.5f && rb.linearVelocity.magnitude < 0.05f) { tossed = false; return false; }
        Vector3 pc = PhoneCenter;
        bool inHands = (pc - SpeakerHands()).magnitude < catchRadius;
        if (!(inHands || InReturnZone(pc))) return false;
        tossed = false;
        if (speaker != null) speaker.Flinch();
        Debug.Log($"[Phone] 던져 준 폰을 아저씨가 받음 (날아온 속도 {rb.linearVelocity.magnitude:F1}m/s)");
        StartCoroutine(ReturnToSpeaker());
        return true;
    }
    bool InReturnZone(Vector3 p)
    {
        if ((p - SpeakerHands()).sqrMagnitude < returnRadius * returnRadius) return true;
        // 아저씨 몸 앞 넓은 곳(무릎~가슴 높이, 몸 앞 0.6m 안)이어도 돌려받음
        Vector3 c = SpeakerChest(); if (speaker == null) return false;
        Vector3 d = p - c; float fwd = Vector3.Dot(d, speaker.transform.forward), side = Vector3.Dot(d, speaker.transform.right);
        return fwd > -0.05f && fwd < 0.65f && Mathf.Abs(side) < 0.4f && d.y > -0.55f && d.y < 0.25f;
    }
    Vector3 SpeakerChest()
    {
        if (speaker == null) return transform.position;
        var c = speaker.Bone(HumanBodyBones.Chest, "spine.003", "spine.002", "mixamorig:Spine2");
        return c != null ? c.position : speaker.transform.position + Vector3.up * 1.1f;
    }
    bool UpdateReachOut(float dt)
    {
        if (speaker == null || ik == null || returning) return false;
        if (settled) { if (reaching) reaching = false; return false; }   // 머쓱 연기가 끝난 뒤엔 손을 내밀지 않음 (몸 앞에 놓으면 여전히 돌려받음)
        Vector3 c = SpeakerChest(), pc = PhoneCenter;
        bool near = playerHead != null && Flat(playerHead.position - c).magnitude < reachOutDistance + 0.3f && Flat(pc - c).magnitude < reachOutDistance;
        if (!near) { StopReachOut(); takeT = 0f; return false; }
        if (gripL == null) { gripL = new GameObject("PhoneGripL").transform; gripR = new GameObject("PhoneGripR").transform; gripL.SetParent(transform, false); gripR.SetParent(transform, false); }
        ik.gripL = gripL; ik.gripR = gripR;
        // 두 손이 폰 쪽으로 (가슴에서 reachMax까지만), 폰 양옆을 받치듯
        Vector3 to = pc - c; if (to.magnitude > reachMax) to = to.normalized * reachMax;
        Vector3 target = c + to + Vector3.down * 0.05f, across = speaker.transform.right;
        float half = reachHandGap * 0.5f;
        float k = 1f - Mathf.Exp(-dt * 5f);
        gripL.position = reaching ? Vector3.Lerp(gripL.position, target - across * half, k) : target - across * half;
        gripR.position = reaching ? Vector3.Lerp(gripR.position, target + across * half, k) : target + across * half;
        if (!reaching) { reaching = true; ik.SetMode(HandIK.Mode.Grip); if (playerHead != null) speaker.LookAt(phone, 1.5f); Debug.Log("[Phone] 아저씨가 폰을 받으려고 손을 내밂"); }
        // 손 바로 앞에 머물면 받아 감
        bool close = (pc - SpeakerHands()).magnitude < takeRadius + halfSize.y * Mathf.Abs(phone.lossyScale.y);
        takeT = close ? takeT + dt : 0f;
        if (takeT > takeSeconds) { holder = null; takeT = 0f; reaching = false; StartCoroutine(ReturnToSpeaker()); Debug.Log("[Phone] 아저씨가 내민 손으로 폰을 받아 감"); return true; }
        return false;
    }
    void StopReachOut()
    {
        if (!reaching) return;
        reaching = false;
        if (ik != null && CurrentState != State.Returned) ik.SetMode(HandIK.Mode.Startle);
    }
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    void PlayWhoosh(float speed)
    {
        int sr = 44100, n = (int)(sr * 0.28f); var data = new float[n]; float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n, env = Mathf.Sin(t * Mathf.PI) * Mathf.Sin(t * Mathf.PI);
            float a = Mathf.Lerp(0.05f, 0.25f, t); lp += ((Random.value * 2f - 1f) - lp) * a;   // 점점 밝아지는 바람 소리
            data[i] = lp * env * 1.6f;
        }
        var clip = AudioClip.Create("Whoosh", n, 1, sr, false); clip.SetData(data, 0);
        SubwayAudioMix.PlayAt(clip, phone.position, Mathf.Clamp01(speed / 4f) * 0.8f);
    }
    void OnPhoneImpact(float speed)
    {
        if (impactClip != null && speed > 0.8f) SubwayAudioMix.PlayAt(impactClip, phone.position, Mathf.Clamp01(speed / 4f) * 0.6f);
        if (!silenced && speed >= impactSpeed) Silence(false);
    }
    void Silence(bool byTap)
    {
        if (silenced) return;
        silenced = true;
        if (news != null) news.Silence();
        if (mobHeadset != null) mobHeadset.StopSighing();   // 11/26: 해결됐는데 대학생 한숨이 들리던 문제
        if (mobOffice != null) mobOffice.StopSighing();
        if (byTap) { PlayClick(); ScreenOff(); }
        Debug.Log($"[Phone] 소리 꺼짐 — {(byTap ? "화면 누름" : "던져서 부딪힘")}");
        StartCoroutine(SilencedReactions(byTap));
    }
    void ScreenOff()
    {
        if (screenOff != null) return;
        screenOff = GameObject.CreatePrimitive(PrimitiveType.Quad); screenOff.name = "PhoneScreenOff";
        Destroy(screenOff.GetComponent<Collider>());
        Vector3 ls = Abs(phone.lossyScale);
        screenOff.transform.localScale = new Vector3(halfSize.x * ls.x * 1.8f, halfSize.y * ls.y * 1.85f, 1f);
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); m.SetColor("_BaseColor", new Color(0.02f, 0.02f, 0.025f));
        screenOff.GetComponent<Renderer>().sharedMaterial = m;
        screenOff.transform.SetParent(phone, true);
    }
    void PlayClick()
    {
        int sr = 44100, n = sr / 25; var data = new float[n];
        for (int i = 0; i < n; i++) { float t = i / (float)sr; data[i] = (Random.value * 2f - 1f) * Mathf.Exp(-t * 250f) * 0.7f + Mathf.Sin(t * 2f * Mathf.PI * 2200f) * Mathf.Exp(-t * 400f) * 0.5f; }
        var clip = AudioClip.Create("Click", n, 1, sr, false); clip.SetData(data, 0);
        SubwayAudioMix.PlayAt(clip, phone.position, 0.9f);
    }

    // ───────── 반응
    IEnumerator SnatchReactions()
    {
        if (speaker != null)
        {
            speaker.Flinch(); speaker.Play("SitScared", 0.2f); if (ik != null) ik.SetMode(HandIK.Mode.Startle);
            if (heyClip != null && sfx != null) sfx.PlayOneShot(heyClip, heyVolume);
            if (playerHead != null) speaker.LookAt(playerHead, 1.2f);
        }
        mobsEngaged = true; engageLookAt = Time.time + 1.0f;
        foreach (var m in new[] { mobHeadset, mobOffice }) if (m != null) { m.idleGlance = null; m.StopSighing(); }
        if (mobOffice != null) { mobOffice.Flinch(); if (playerHead != null) mobOffice.LookAt(playerHead, 1.5f); if (officeGaspClip != null) SubwayAudioMix.PlayAt(officeGaspClip, HeadPos(mobOffice), gaspVolume); }   // 12/08: 직장인은 뺏는 순간부터 플레이어를 봄 + 헉(gasp2)
        yield return new WaitForSeconds(0.35f);
        if (mobHeadset != null) { mobHeadset.LookAt(phone, 0.7f); if (headsetGaspClip != null) SubwayAudioMix.PlayAt(headsetGaspClip, HeadPos(mobHeadset), gaspVolume); }   // 12/08: 헉(gasp1)   // 대학생은 폰을 잠깐 보고 → 플레이어
    }
    // 11/22: 소리가 꺼지면 → 대학생·직장인이 웃기 시작해 아저씨가 주변을 둘러보고 머쓱하게 자리 잡을 때까지 계속 키득거림
    //        → 그다음에야 대학생은 헤드셋 음악에 집중(해결 후 동작), 직장인은 다리 꼬고 편히 앉음
    bool settled, returning;
    IEnumerator SilencedReactions(bool byTap)
    {
        if (speaker != null)
        {
            speaker.hunch = 6f;
            if (!byTap) { speaker.Flinch(); speaker.LookAt(phone, 3f); }   // 11/22: 손은 놀라 든 채로 — 눈치 본 뒤 무릎 위로
        }
        yield return new WaitForSeconds(0.6f);
        if (mobHeadset != null)
        {
            mobHeadset.LookAt(playerHead != null ? playerHead : phone, 1.5f); mobHeadset.Chuckle(2f);
            if (whistleClip != null && !whistled) { whistled = true; StartCoroutine(WhistleAfter(whistleDelay)); }   // 12/10: 소리가 꺼지고 조금 뒤(1.4초)에 휘파람 — 너무 빨랐음
            if (headsetLaughClip != null) StartCoroutine(LaughAfter(mobHeadset, headsetLaughClip, whistleClip != null ? whistleDelay + 0.9f : 0f, headsetLaughVolume));   // 12/08 3차: 휘파람 뒤 아저씨가 자리 잡을 때까지 웃음(소리에 맞춰 들썩임)
            else if (laughMale != null) mobHeadset.Say(laughMale, 0.6f);
        }
        yield return new WaitForSeconds(0.7f);
        if (mobOffice != null) { if (officeGiggleClip != null) mobOffice.LaughStart(officeGiggleClip, officeGiggleVolume, 30f); else { mobOffice.Chuckle(1.6f); if (laughFemale != null) mobOffice.Say(laughFemale, 0.45f); } }   // 12/08: 직장인 킥킥 웃음
        StartCoroutine(GiggleUntilSettled());
        if (!byTap && speaker != null && coughClip != null && sfx != null) { yield return new WaitForSeconds(0.8f); sfx.PlayOneShot(coughClip, 0.8f); }
        // 화면을 눌러 껐으면 돌려줄 시간을 조금 줌 (돌려주면 바로, 아니면 6초 뒤) → 머쓱한 연기
        for (float w = 0f; byTap && CurrentState != State.Returned && w < returnWait; w += Time.deltaTime) yield return null;
        if (!byTap) yield return new WaitForSeconds(laughBeforeEmbarrassed);   // 12/10: 던져서·떨어뜨려 끈 경우도 모브들이 충분히 웃은 뒤 머쓱 (돌려줬을 때와 같게)
        while (returning) yield return null;
        yield return Embarrassed();
        settled = true;
        foreach (var m in new[] { mobHeadset, mobOffice }) if (m != null) m.LaughRelease(2.5f);   // 12/08 3차: 아저씨가 자리 잡으면 웃음이 서서히 사그라듦
        // 편해짐: 흘겨보기·한숨 그만, 해결 후 동작
        if (mobHeadset != null) { mobHeadset.idleGlance = null; mobHeadset.glanceSigh = null; mobHeadset.Play("Calm", 0.6f); }
        if (mobOffice != null)
        {
            mobOffice.idleGlance = null; mobOffice.glanceSigh = null; mobOffice.Play("Calm", 0.8f);
            var oik = mobOffice.GetComponent<HandIK>(); if (oik != null) { oik.kneeTopOnly = true; oik.kneeUp = 0.06f; oik.kneeBack = 0.05f; oik.kneeHandGap = 0.09f;   /* 11/23: 0.11은 떠 보여서 */ oik.SetMode(HandIK.Mode.Knees); }   // 11/23: 다리 꼰 뒤 손은 위에 올린 무릎 위로 (예전엔 손이 다리를 뚫음)
            StartCoroutine(Relax(mobOffice));
        }
        Debug.Log("[Phone] 아저씨가 머쓱하게 자리 잡음 → 대학생·직장인 편해짐");
    }
    [Header("12/08 소리")]
    [Tooltip("아저씨가 양쪽(대학생·직장인)을 둘러본 뒤 내는 머쓱한 '어흠'")] public AudioClip ahemClip; public float ahemVolume = 0.9f;
    [Tooltip("소리를 끈 직후 헤드셋 대학생이 플레이어를 보며 웃을 때 휘파람")] public AudioClip whistleClip; public float whistleVolume = 0.5f;
    [Tooltip("소리를 끈 뒤 직장인 모브가 웃을 때 (girl_giggle)")] public AudioClip officeGiggleClip; public float officeGiggleVolume = 0.6f;
    [Tooltip("12/08: 폰을 뺏을 때 대학생(gasp1)·직장인(gasp2) 헉 — 아저씨 소리보다 조금 작게")] public AudioClip headsetGaspClip, officeGaspClip; public float gaspVolume = 0.45f;
    [Tooltip("12/08: 휘파람 뒤 대학생 웃음 (man-laughs2)")] public AudioClip headsetLaughClip; public float headsetLaughVolume = 0.35f;
    IEnumerator LaughAfter(NpcReactor r, AudioClip c, float delay, float vol) { if (delay > 0f) yield return new WaitForSeconds(delay); if (r != null && !settled) r.LaughStart(c, vol, 30f); }
    [Tooltip("12/10: 휴대폰 소리가 꺼지고 휘파람까지(초, 대학생이 쳐다본 뒤)")] public float whistleDelay = 0.8f;
    IEnumerator WhistleAfter(float d) { yield return new WaitForSeconds(d); if (mobHeadset != null) { mobHeadset.LookAt(playerHead != null ? playerHead : phone, 1.2f); SubwayAudioMix.PlayAt(whistleClip, HeadPos(mobHeadset), whistleVolume); Debug.Log("[Phone] 헤드셋 대학생 휘파람"); } }
    [Tooltip("12/10: 던지거나 떨어뜨려 끈 경우에도 돌려줬을 때처럼 웃는 시간을 줌(초) — 그 뒤 아저씨 머쓱")] public float laughBeforeEmbarrassed = 5f;
    bool whistled, mobsEngaged; float engageLookAt;
    static Vector3 HeadPos(NpcReactor r) => r.Head != null ? r.Head.position : r.transform.position + Vector3.up * 1.2f;
    void Whistle()
    {
        if (whistled || whistleClip == null || mobHeadset == null || SubwayScenes.HintsOff && !silenced) return;
        whistled = true; StartCoroutine(WhistleLater());
    }
    IEnumerator WhistleLater()
    {
        yield return new WaitForSeconds(0.45f);
        mobHeadset.LookAt(phone, 1.2f);
        SubwayAudioMix.PlayAt(whistleClip, HeadPos(mobHeadset), whistleVolume);
        Debug.Log("[Phone] 헤드셋 대학생 휘파람");
    }
    [Tooltip("화면을 눌러 끈 뒤 돌려주기를 기다리는 시간(초) — 지나면 들고 있어도 머쓱 연기 시작")] public float returnWait = 8f;   // 11/25: 6→8 (손을 내밀어 받을 시간)

    IEnumerator GiggleUntilSettled()
    {
        // 12/08 3차: 소리 없이 어깨만 들썩이던 키득거림 → 웃음 소리(LaughStart)가 들썩임까지 맡음. 소리 파일이 없을 때만 예전처럼
        while (!settled)
        {
            if (mobHeadset != null && !mobHeadset.IsLaughing && headsetLaughClip == null) mobHeadset.Giggle(1f, 0.55f);
            if (mobOffice != null && !mobOffice.IsLaughing && officeGiggleClip == null) mobOffice.Giggle(1f, 0.45f);
            yield return new WaitForSeconds(0.5f);
        }
    }

    // 아저씨 머쓱: 플레이어 힐끔 → 폰(무릎)을 내려다봄 → 대학생·직장인을 차례로 둘러봄(둘은 웃음을 참듯 들썩) → 앞쪽 바닥을 보며 움츠림
    IEnumerator Embarrassed()
    {
        if (speaker == null) yield break;
        speaker.hunch = 10f;
        bool emptyHands = CurrentState != State.Returned;   // 폰을 못 돌려받음(던짐·플레이어가 들고 있음): 놀라 든 손 그대로
        if (playerHead != null) { speaker.LookAt(playerHead, 1.3f); yield return new WaitForSeconds(1.4f); }
        speaker.LookAtPoint(CurrentState == State.Returned ? SpeakerHands() : phone.position, 1.8f); yield return new WaitForSeconds(1.9f);
        if (mobHeadset != null && mobHeadset.Head != null) { speaker.LookAt(mobHeadset.Head, 1.4f); if (!mobHeadset.IsLaughing) mobHeadset.Chuckle(1.2f); yield return new WaitForSeconds(1.5f); }
        if (mobOffice != null && mobOffice.Head != null) { speaker.LookAt(mobOffice.Head, 1.4f); if (!mobOffice.IsLaughing) mobOffice.Chuckle(1.2f); yield return new WaitForSeconds(1.5f); }
        if (ahemClip != null) { SubwayAudioMix.PlayAt(ahemClip, HeadPos(speaker), ahemVolume); Debug.Log("[Phone] 아저씨 머쓱한 '어흠'"); yield return new WaitForSeconds(0.4f); }   // 12/08: 양쪽을 둘러본 뒤
        speaker.LookAtPoint(speaker.transform.position + speaker.transform.forward * 1.2f + Vector3.up * 0.2f, 8f);   // 앞쪽 바닥
        speaker.hunch = 8f;
        if (emptyHands && CurrentState != State.Returned && ik != null) { speaker.Play("SitIdle", 0.6f); ik.kneeEach = true; ik.palmsDown = true; ik.kneeUp = handKneeUp; ik.kneeBack = handKneeBack; ik.SetMode(HandIK.Mode.Knees); }   // 눈치 본 뒤 양손을 양 무릎 위로 (정자세)
        yield return new WaitForSeconds(1f);
    }
    IEnumerator Relax(NpcReactor r)   // 다리 꼬는 자세로 바뀌는 동안 무릎 모으기를 서서히 풂
    {
        float from = r.legsTogether;
        for (float t = 0f; t < 1f; t += Time.deltaTime) { r.legsTogether = Mathf.Lerp(from, 0f, t); yield return null; }
        r.legsTogether = 0f;
    }
    // 11/22: 돌려받은 폰은 다시 보지 않음 — 두 손으로 쥔 채 무릎 위에 올려 둠 (화면은 아래로). 머쓱 연기는 Embarrassed()
    IEnumerator ReturnToSpeaker()
    {
        CurrentState = State.Returned; returning = true; reaching = false; takeT = 0f;
        rb.isKinematic = true; box.enabled = false;
        if (holderProp != null) holderProp.enabled = false;
        if (ik != null) { ik.kneeEach = true; ik.palmsDown = true; ik.kneeUp = handKneeUp; ik.kneeBack = handKneeBack; ik.SetMode(HandIK.Mode.Knees); }   // 11/23: 양손을 각각 양 무릎 위에 (정자세)
        if (speaker != null) { speaker.Play("SitIdle", 0.5f); speaker.hunch = 10f; }
        Vector3 a = phone.position; Quaternion qa = phone.rotation;
        for (float t = 0f; t < 0.45f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.45f);
            phone.SetPositionAndRotation(Vector3.Lerp(a, HeldOnKnees(), k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.05f, Quaternion.Slerp(qa, LapRot(), k));
            yield return null;
        }
        returning = false;
        Debug.Log("[Phone] 꺼진 폰을 아저씨에게 돌려줌 — 두 손으로 무릎 위에");
    }
    Vector3 Lap()
    {
        if (speaker == null) return phone.position;
        var tl = speaker.Bone(HumanBodyBones.LeftUpperLeg, "thigh.L", "mixamorig:LeftUpLeg"); var tr = speaker.Bone(HumanBodyBones.RightUpperLeg, "thigh.R", "mixamorig:RightUpLeg");
        var kl = speaker.Bone(HumanBodyBones.LeftLowerLeg, "shin.L", "mixamorig:LeftLeg"); var kr = speaker.Bone(HumanBodyBones.RightLowerLeg, "shin.R", "mixamorig:RightLeg");
        if (tl == null || tr == null || kl == null || kr == null) return speaker.transform.position + speaker.transform.forward * 0.25f + Vector3.up * 0.6f;
        return (tl.position + tr.position + kl.position * 1.4f + kr.position * 1.4f) / 4.8f + Vector3.up * 0.075f;
    }
    Quaternion LapRot()   // 화면이 아래로 (엎어 둠), 길이 방향은 허벅지를 따라 (11/23: 한쪽 허벅지 위에 둠)
    {
        Vector3 along = speaker != null ? (lapCrosswise ? speaker.transform.right : speaker.transform.forward) : Vector3.forward;
        return Quaternion.LookRotation(Vector3.down * screenSign, along);
    }
    // 11/23: 폰은 손이 아니라 허벅지 위(엉덩이~무릎 가운데, 두 다리 사이)에 놓고 → 손이 폰 양끝을 쥠 (예전엔 손 위에 폰이 떠 보였음)
    Vector3 LapPoint()
    {
        if (speaker == null) return phone.position;
        var tl = speaker.Bone(HumanBodyBones.LeftUpperLeg, "thigh.L", "mixamorig:LeftUpLeg"); var tr = speaker.Bone(HumanBodyBones.RightUpperLeg, "thigh.R", "mixamorig:RightUpLeg");
        var kl = speaker.Bone(HumanBodyBones.LeftLowerLeg, "shin.L", "mixamorig:LeftLeg"); var kr = speaker.Bone(HumanBodyBones.RightLowerLeg, "shin.R", "mixamorig:RightLeg");
        if (tl == null || tr == null || kl == null || kr == null) return SpeakerHands();
        Vector3 mid = (tl.position + tr.position) * 0.5f * 0.4f + (kl.position + kr.position) * 0.5f * 0.6f;   // 무릎 쪽으로 조금
        float top = Mathf.Max(Mathf.Lerp(tl.position.y, kl.position.y, 0.6f), Mathf.Lerp(tr.position.y, kr.position.y, 0.6f));
        return new Vector3(mid.x, top + lapHeight, mid.z);
    }
    [Tooltip("11/23: 돌려받은 폰 높이 — 허벅지 뼈 위로(m)")] public float lapHeight = 0.1f;
    Vector3 HeldOnKnees() => ThighPoint() - LapRot() * Vector3.Scale(center, phone.lossyScale);
    // 11/23: 폰을 둘 허벅지 — 봉 반대쪽(놀람 자세를 옮긴 쪽) 다리, 엉덩이~무릎 사이 thighAlong 지점 위
    Vector3 ThighPoint()
    {
        if (speaker == null) return phone.position;
        bool right = ik == null || ik.startleSideShift >= 0f;
        var t = speaker.Bone(right ? HumanBodyBones.RightUpperLeg : HumanBodyBones.LeftUpperLeg, right ? "thigh.R" : "thigh.L", right ? "mixamorig:RightUpLeg" : "mixamorig:LeftUpLeg");
        var k = speaker.Bone(right ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg, right ? "shin.R" : "shin.L", right ? "mixamorig:RightLeg" : "mixamorig:LeftLeg");
        if (t == null || k == null) return LapPoint();
        return Vector3.Lerp(t.position, k.position, thighAlong) + Vector3.up * thighHeight;
    }
    [Tooltip("11/23: 정자세 때 손 위치 — 무릎 뼈 기준 위(m)·몸 쪽(m). 손이 다리에 묻히면 위를 올림")] public float handKneeUp = 0.11f, handKneeBack = 0.07f;
    [Tooltip("11/23: 허벅지 뼈 위로 폰 높이(m) — 다리에 묻히면 올리고 떠 보이면 내림")] public float thighHeight = 0.09f;
    [Tooltip("11/23: 폰 위치 — 엉덩이(0)~무릎(1) 사이 어디쯤 (0.45→0.68, 무릎 쪽으로)")] [Range(0f, 1f)] public float thighAlong = 0.65f;
    [Tooltip("11/23: 켜면 무릎 위 폰을 가로로(허벅지를 가로질러), 끄면 세로로(허벅지를 따라)")] public bool lapCrosswise = true;
    Transform gripL, gripR;
    void PlaceGrips()   // 폰 양끝(길이 방향 = 몸 가로) 조금 아래 — 손가락이 폰 옆을 감싸게
    {
        if (ik == null || speaker == null) return;
        if (gripL == null) { gripL = new GameObject("PhoneGripL").transform; gripR = new GameObject("PhoneGripR").transform; gripL.SetParent(transform, false); gripR.SetParent(transform, false); ik.gripL = gripL; ik.gripR = gripR; }
        Vector3 c = LapPoint(), across = speaker.transform.right; float half = halfSize.y * Mathf.Abs(phone.lossyScale.y);
        gripL.position = c - across * (half + 0.01f) - Vector3.up * 0.015f;
        gripR.position = c + across * (half + 0.01f) - Vector3.up * 0.015f;
    }

    // ───────── 안내 원 (텍스트 없이)
    ActionArrow returnArrow;
    void Hints(bool aroundPhone, bool onScreen, bool atReturn)
    {
        // 12/01: 해결 못 하고 씬이 끝나면 안내 끔 — 12/03: 소리를 끈 뒤(해결)의 '돌려주기' 안내는 계속 (전엔 이것까지 꺼졌음)
        if (SubwayScenes.HintsOff && !silenced) { aroundPhone = false; onScreen = false; atReturn = false; }
        float k = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
        if (aroundPhone || ringPhone != null) Place(ref ringPhone, aroundPhone, 0.26f, PhoneCenter, k);
        if (onScreen || ringScreen != null) Place(ref ringScreen, onScreen, 0.05f, PhoneCenter + ScreenNormal * (halfSize.z * Mathf.Abs(phone.lossyScale.z) + 0.004f), k, ScreenNormal);
        ScreenText(aroundPhone, onScreen, atReturn, k);
        if (atReturn || ringReturn != null) Place(ref ringReturn, atReturn, 0.24f, SpeakerHands(), k);
        // 11/29: 꺼진 폰을 들고 있으면 — 폰에서 아저씨 손으로 향하는 연한 회색 화살표 (돌려주라는 뜻)
        if (returnArrow == null) returnArrow = ActionArrow.Create("PhoneReturnArrow", 5);
        returnArrow.Set(PhoneCenter, SpeakerHands(), atReturn && !reaching);
    }
    // 12/03: 화면 동그라미 위 글자 — 동그라미만으로는 뭘 하라는 건지 모를 수 있어서
    [Header("화면 끄기 안내 글자 (12/03)")]
    [Tooltip("12/05: 폰 주변 동그라미 위 — 빼앗으라는 안내")] public string grabHintText = SubwayTexts.PhoneGrab;
    [Tooltip("폰 주변 안내 글자: 폰 가운데에서 위로(m) — 동그라미(0.26m) 위")] public float grabTextAbove = 0.3f;   // 12/05: 0.2→0.3 (동그라미와 겹쳐서)
    [Tooltip("12/05: 폰 동그라미·안내 글자는 바닥 기준 이 거리(m) 안에서만 — 과자·코골이 안내와 같은 1.0m")] public float hintFlatRange = 1.0f;
    public string screenHintText = SubwayTexts.PhoneScreen;
    [Tooltip("12/03: 소리를 끈 뒤 돌려주기 안내 (아저씨 손 동그라미 위)")] public string returnHintText = SubwayTexts.PhoneReturn;
    [Tooltip("에디터 N 키 테스트: 폰을 잡은 뒤 화면을 끄기 전까지 들고 있는 시간(초)")] public float testHoldSeconds = 2.5f;
    [Tooltip("글자 크기(m)")] public float screenTextHeight = 0.03f;
    [Tooltip("폰 가운데에서 위로(m)")] public float screenTextAbove = 0.09f;
    Transform screenTextRoot; UnityEngine.UI.Text screenTextUI;
    void ScreenText(bool aroundPhone, bool onScreen, bool atReturn, float k)
    {
        bool on = aroundPhone || onScreen || atReturn;
        if (on && screenTextRoot == null)
        {
            var go = new GameObject("PhoneScreenHintText", typeof(RectTransform)); screenTextRoot = go.transform;
            var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 61;
            ((RectTransform)screenTextRoot).sizeDelta = new Vector2(900f, 90f);
            var tg = new GameObject("Text", typeof(RectTransform)); tg.transform.SetParent(screenTextRoot, false);
            ((RectTransform)tg.transform).sizeDelta = new Vector2(900f, 90f);
            screenTextUI = tg.AddComponent<UnityEngine.UI.Text>();
            var sc = FindFirstObjectByType<SubwayScenes>();
            screenTextUI.font = sc != null && sc.titleFont != null ? sc.titleFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            screenTextUI.fontSize = 56; screenTextUI.alignment = TextAnchor.MiddleCenter; screenTextUI.horizontalOverflow = HorizontalWrapMode.Overflow; screenTextUI.raycastTarget = false;
            screenTextUI.material = UiOnTop.Make(3960);   // 손·폰에 가려지지 않게
            var ol = tg.AddComponent<UnityEngine.UI.Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.8f); ol.effectDistance = new Vector2(2f, -2f);
        }
        if (screenTextRoot == null) return;
        if (screenTextRoot.gameObject.activeSelf != on) screenTextRoot.gameObject.SetActive(on);
        if (!on) return;
        screenTextUI.text = onScreen ? screenHintText : atReturn ? returnHintText : grabHintText;
        Vector3 at = onScreen ? PhoneCenter + Vector3.up * screenTextAbove : atReturn ? SpeakerHands() + Vector3.up * 0.25f : PhoneCenter + Vector3.up * grabTextAbove;   // 돌려주기: 아저씨 손 동그라미 위
        Vector3 n = playerHead != null ? (playerHead.position - at).normalized : Vector3.forward;
        screenTextRoot.position = at + n * 0.03f;
        screenTextRoot.rotation = Quaternion.LookRotation(screenTextRoot.position - (playerHead != null ? playerHead.position : at - Vector3.forward), Vector3.up);
        screenTextRoot.localScale = Vector3.one * (screenTextHeight / 56f);
        screenTextUI.color = new Color(1f, 0.92f, 0.5f, 0.7f + 0.3f * k);
    }

    void Place(ref Transform ring, bool on, float size, Vector3 pos, float k, Vector3? normal = null)
    {
        if (ring == null) ring = MakeRing(size);
        if (ring.gameObject.activeSelf != on) ring.gameObject.SetActive(on);
        if (!on) return;
        Vector3 n = normal ?? (playerHead != null ? (playerHead.position - pos).normalized : Vector3.forward);
        ring.position = pos + (normal == null ? n * 0.04f : Vector3.zero);
        ring.rotation = Quaternion.LookRotation(-n, Vector3.up);
        ring.localScale = Vector3.one * (size / 200f) * (0.85f + 0.3f * k);
        var img = ring.GetComponentInChildren<UnityEngine.UI.Image>(); if (img != null) img.color = new Color(1f, 0.85f, 0.25f, 0.45f + 0.55f * k);
    }
    static Sprite ringSprite;
    static Transform MakeRing(float size)
    {
        if (ringSprite == null)
        {
            int n = 128; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude / (n / 2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 20f) * Mathf.Clamp01((d - 0.74f) * 20f)));
            }
            tex.Apply(); ringSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }
        var go = new GameObject("PhoneHintRing", typeof(RectTransform));
        var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 60;
        ((RectTransform)go.transform).sizeDelta = new Vector2(200f, 200f);
        var img = new GameObject("Ring", typeof(RectTransform)); img.transform.SetParent(go.transform, false);
        ((RectTransform)img.transform).sizeDelta = new Vector2(200f, 200f);
        var im = img.AddComponent<UnityEngine.UI.Image>(); im.sprite = ringSprite; im.raycastTarget = false;
        go.SetActive(false);
        return go.transform;
    }
    void OnDisable() { foreach (var r in new[] { ringPhone, ringScreen, ringReturn, screenTextRoot }) if (r != null) r.gameObject.SetActive(false); if (returnArrow != null) returnArrow.Hide(); }

    // ───────── 테스트 (Play 중 ⋮)
    [ContextMenu("테스트 1: 빼앗기 → 화면 눌러 끄기 → 돌려주기")] void TestTap() { if (Application.isPlaying) StartCoroutine(TestFlow(true)); }
    [ContextMenu("테스트 2: 빼앗기 → 던지기")] void TestThrow() { if (Application.isPlaying) StartCoroutine(TestFlow(false)); }
    IEnumerator TestFlow(bool tap)
    {
        if (!ready || phone == null || silenced) yield break;
        var fake = new HandInfo { anchor = new GameObject("TestHand").transform };
        var cam = playerHead != null ? playerHead : transform;
        fake.anchor.position = PhoneCenter;
        Grab(fake);
        for (float t = 0f; t < 0.8f; t += Time.deltaTime) { fake.anchor.position = Vector3.Lerp(fake.anchor.position, cam.position + cam.forward * 0.35f - Vector3.up * 0.2f, Time.deltaTime * 6f); FollowHand(fake, Time.deltaTime); yield return null; }
        if (tap)
        {
            // 12/03: 에디터 테스트에서 화면 동그라미·"휴대폰을 터치해서 끄세요" 글자를 볼 수 있게 2.5초 들고 있다가 끔
            for (float t = 0f; t < testHoldSeconds; t += Time.deltaTime) { FollowHand(fake, Time.deltaTime); yield return null; }
            Silence(true);
            yield return new WaitForSeconds(1f);
            for (float t = 0f; t < 0.8f && CurrentState == State.Held; t += Time.deltaTime) { fake.anchor.position = Vector3.Lerp(fake.anchor.position, SpeakerHands(), Time.deltaTime * 6f); FollowHand(fake, Time.deltaTime); yield return null; }
            if (CurrentState == State.Held) { holder = null; StartCoroutine(ReturnToSpeaker()); }   // 11/25: 내민 손이 이미 받아 갔으면 두 번 돌려주지 않음
        }
        else
        {
            holder = fake; Release((cam.forward + Vector3.down * 0.6f).normalized * 4f);
        }
        Destroy(fake.anchor.gameObject, 2f);
    }
}
