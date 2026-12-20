using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 11/29: 씬 4 코골이 — 고개를 젖히고 코를 골며 다리를 쩍 벌린 아저씨
/// 12/01 재구성:
///  · 등장: 씬 3부터 가방 모브(씬 1 플레이어 자리)·고개 모브(한 칸 띄어서)가 앉아 있음 — 기본 자세 + 지하철 흔들림만
///          씬 4에 코골이 아저씨가 둘 사이 빈자리에 등장 (등장 시점은 씬 진행의 appearFromThisScene)
///  · 이 스크립트는 늘 켜진 Prop_SnorePuzzle에 붙음 (아저씨가 꺼져 있는 씬 3에도 모브를 다뤄야 해서)
///  · 씬 4 흐름: ⓪ 아저씨 고개가 고개 모브 쪽으로 몇 번 툭툭 쓰러짐 → 고개 모브 움찔·흘겨봄, 가방 모브 다리 쪽 흘겨보고 한숨
///              ① 머리에 원 + '고개를 똑바로 세워주세요' → 손으로 머리를 받쳐 잠깐 머무르면 고개가 섬 (코골이 작아짐)
///              ② 양 무릎 바깥에 깜빡이는 곧은 화살표 + '다리를 모아주세요' → 무릎을 안쪽으로 밀면 그 다리가 모임
///                 양손 모드(기본): 두 손이 거의 같이(0.4초 안) 양 무릎을 밀어야 모임. 잘 안 되면 assistAfter초 뒤 한 손씩도 인정
///              플레이어가 손을 댈 때마다 두 모브가 플레이어를 봄 / 다 하면 아저씨는 조용히 계속 자고 두 모브가 웃음
///  · 에디터 테스트 키: H = 고개 세우기, J = 양 다리 모으기, K = 왼다리만, L = 오른다리만, N = 바로 해결
/// </summary>
[DefaultExecutionOrder(120)]
public class SnoreVillain : MonoBehaviour, ISubwayPuzzle
{
    public NpcReactor snorer, mobBag, mobNeck;
    [Header("소리")]
    public AudioClip snoreLoop, clothClip, coughClip, laughMale, laughFemale;
    [Header("12/08 소리")]
    [Tooltip("해결해서 눈 뜬 모델로 바뀔 때 '컹!' 하고 깸")] public AudioClip wakeSnortClip; public float wakeSnortVolume = 1f; [Tooltip("'컹' 소리 추가 증폭(배)")] public float wakeSnortBoost = 1.6f;
    [Tooltip("다소곳이 앉고 두 모브가 정자세가 된 뒤 아저씨 헛기침")] public AudioClip clearThroatClip; public float clearThroatVolume = 0.8f; public float clearThroatDelay = 1.6f;
    [Tooltip("가방 모브가 몰래 웃는 소리 (작게)")] public AudioClip bagSnickerClip; public float bagSnickerVolume = 0.3f;
    static Vector3 HeadPos(NpcReactor r) => r.Head != null ? r.Head.position : r.transform.position + Vector3.up * 1.1f;
    // 12/08 2차: '컹'이 작아서 안 들렸음 → 아저씨 머리에 붙인 소리로 크게 (볼륨 1 넘게: 같은 소리 두 겹)
    IEnumerator Snort()
    {
        var go = new GameObject("WakeSnort"); go.transform.SetParent(snorer.Head != null ? snorer.Head : snorer.transform, false);
        var a = go.AddComponent<AudioSource>(); a.spatialBlend = 1f; a.minDistance = 1.2f; a.maxDistance = 20f; a.rolloffMode = AudioRolloffMode.Logarithmic; a.playOnAwake = false;
        var mix = SubwayAudioMix.Instance; if (mix != null) { a.spatialize = mix.metaXRAudio; mix.ApplyBoost(a); }
        float v = wakeSnortVolume * wakeSnortBoost;
        while (v > 0.01f) { a.PlayOneShot(wakeSnortClip, Mathf.Min(1f, v)); v -= 1f; }
        yield return new WaitForSeconds(wakeSnortClip.length + 0.2f);
        Destroy(go);
    }
    public AudioClip[] creakClips;
    [Range(0f, 1f)] public float snoreVolume = 0.9f;
    [Tooltip("고개를 세운 뒤 코골이 크기 (처음 대비)")] [Range(0f, 1f)] public float snoreAfterHead = 0.3f;

    [Header("⓪ 시작 연출 (고개가 옆으로 툭툭)")]
    [Tooltip("안내가 뜨기 전 고개가 쓰러지는 횟수")] public int introNods = 3;
    [Tooltip("한 번 쓰러졌다 돌아오는 시간(초)")] public float nodSeconds = 1.6f;
    [Tooltip("쓰러짐 사이 쉬는 시간(초)")] public float nodGap = 0.7f;
    [Tooltip("쓰러지는 세기 (0~1)")] [Range(0f, 1f)] public float nodWeight = 0.85f;
    [Tooltip("안내가 뜬 뒤에도 이 간격(초)마다 다시 쓰러짐 (손을 대고 있으면 안 쓰러짐)")] public float nodRepeat = 4.5f;

    [Header("① 고개 세우기")]
    [Tooltip("손(손바닥·손가락 아무 곳)이 머리 가운데에서 이 거리(m) 안이면 받친 것 — 12/03: 0.22(손목 기준) → 0.16(손 전체 기준)")] public float headRadius = 0.16f;
    [Tooltip("머리 가운데 = 머리 뼈 기준점(목 쪽)에서 머리 방향으로 이만큼(m)")] public float headCenterUp = 0.1f;
    [Tooltip("이 시간(초) 동안 받치고 있으면 고개가 다 세워짐 — 12/03: 0.8→0.6")] public float headHoldSeconds = 0.6f;
    float nextHeadLog;
    Vector3 HeadCenter => snoreHead != null ? snoreHead.position + snoreHead.up * headCenterUp : transform.position;
    // 손에서 점까지 가장 가까운 거리 — 손 추적 뼈대(손바닥·손가락 마디)가 있으면 전부, 없으면 손목 기준점
    static float HandDistance(HandInfo h, Vector3 p)
    {
        float best = Vector3.Distance(h.anchor.position, p);
        if (h.skel != null && h.skel.IsInitialized && h.skel.Bones != null)
            foreach (var b in h.skel.Bones) if (b != null && b.Transform != null) best = Mathf.Min(best, Vector3.Distance(b.Transform.position, p));
        return best;
    }
    [Tooltip("세운 고개가 보는 곳: 몸 앞 이 거리(m), 높이(앉은 엉덩이 기준 m) — 살짝 숙임")] public float headLookAhead = 1.2f, headLookHeight = 0.35f;

    [Header("② 다리 모으기")]
    [Tooltip("손이 무릎에서 이 거리(m) 안이면 닿은 것")] public float kneeRadius = 0.2f;
    [Tooltip("무릎 하나를 안쪽으로 이만큼(m) 밀면 그 다리가 다 모임")] public float kneePushTotal = 0.15f;
    [Tooltip("안쪽으로 미는 속도가 이 이상(m/s)이어야 셈")] public float kneeMinSpeed = 0.12f;
    [Tooltip("다 모았을 때 허벅지를 안쪽으로 돌리는 각도(도, 다리마다)")] public float kneeCloseAngle = 14f;
    [Tooltip("양손 모드: 두 손으로 양 무릎을 거의 같이 밀어야 모임")] public bool bothHandsTogether = true;
    [Header("12/10 다리 모으기 쉽게")]
    [Tooltip("양손으로 같이 밀어야만 인정 (끄면 한 손씩 밀어도 됨)")] public bool requireBothHands = false;
    [Tooltip("손(손가락 포함)이 무릎에서 이 거리(m) 안이면 닿은 것")] public float kneeTouch = 0.26f;
    [Tooltip("무릎 하나를 안쪽으로 이만큼(m) 밀면 다 모임")] public float kneePushEasy = 0.1f;
    [Tooltip("미는 속도 최소(m/s)")] public float kneeMinSpeedEasy = 0.06f;
    [Tooltip("양손 모드에서 '같이'로 보는 시간 차(초)")] public float togetherWindow = 0.4f;
    [Tooltip("양손 모드가 이 시간(초) 안에 안 되면 한 손씩 밀어도 인정 (0이면 계속 양손만)")] public float assistAfter = 15f;

    [Header("씬 4 시작 자세 (12/03)")]
    [Tooltip("가방 모브: '불편' 동작에서 몸을 가장 많이 돌린 시점(초) — 메뉴 49가 재서 넣음. 해결 전까지 이 자세로 멈춰 있음")] public float bagAnnoyedTime = -1f;
    [Tooltip("고개 모브: 같은 방식")] public float neckAnnoyedTime = -1f;

    [Header("해결 뒤")]
    [Tooltip("12/01: 해결 뒤 '조용히 잠' 동작을 이 시점(초)부터 — 동작 앞부분이 다리를 벌린 자세에서 시작해서, 다 모은 다리가 다시 벌어졌다 모이던 문제. 메뉴 49가 다리가 다 모인 시점을 재서 넣음")] public float calmStartSeconds = 0f;
    [Tooltip("해결 뒤 동작으로 넘어가는 시간(초)")] public float calmFade = 0.8f;
    [Tooltip("12/01: 해결 뒤 무릎 위에 올린 손이 무릎에 파묻혀서 — 위팔을 이만큼(도) 들어 손을 띄움")] public float calmArmLift = 7f;

    [Header("안내")]
    public string headText = SubwayTexts.SnoreHead;   // 12/03: 띄어쓰기 (세워 주세요)
    public string legText = SubwayTexts.SnoreLegs;
    [Tooltip("안내 글자 크기(m)")] public float textHeight = 0.05f;
    [Tooltip("12/05: 플레이어가 아저씨에게서 이 거리(m, 바닥 기준) 안으로 와야 머리 동그라미·안내 글자가 보임 (과자 안내와 같은 1.0m) — 다리 화살표는 그대로")] public float hintTextRange = 1.0f;
    [Tooltip("12/05: 머리 동그라미는 글자보다 이만큼(m) 더 멀리서 먼저 보임")] public float ringExtraRange = 0.25f;

    public bool Solved { get; private set; }
    public float Progress => Solved ? 1f : 0.5f * headK + 0.25f * legKL + 0.25f * legKR;
    bool sceneActive, ready, introDone;
    float headK, legKL, legKR, headHoldT, sceneT, legStageT, creakAcc, nodT = -1f, nextNod = 1f;
    int nodsDone; bool headDone, legDone, clothPlayed, assistLogged, engaged, calmStarted;
    float lastPushL = -99f, lastPushR = -99f; int lastHandL = -1, lastHandR = -1;
    bool testHead, testLegL, testLegR;
    AudioSource snoreSrc; AudioClip bagSigh, neckSigh;
    Transform playerHead, kneeL, kneeR, hips, snoreHead;
    class HandInfo { public Transform anchor; public OVRHand hand; public OVRSkeleton skel; public Vector3 prev, vel; public bool hasPrev; }
    readonly List<HandInfo> hands = new List<HandInfo>();
    Transform ringHead; ArcArrow arKneeL, arKneeR; Transform textRoot; UnityEngine.UI.Text text;

    public void SetSceneActive(bool active)
    {
        sceneActive = active;
        if (snoreSrc != null) { if (!active) snoreSrc.Stop(); else if (!Solved && !snoreSrc.isPlaying) snoreSrc.Play(); }
        if (!active) Hints(false, false);
        if (active && !Solved)
        {
            // 카드(멈춘 장면) 동안에도 불편한 자세로 보이게
            //  12/03: 첫 장면은 아직 몸을 돌리기 전 정자세라 → 몸을 가장 많이 돌린 시점으로 바로, 해결 전까지 그 자세로 멈춤
            PoseAnnoyed();
            PlayNow(snorer, "Snore");
            StartCoroutine(PoseAgain());   // 12/03: 씬 3을 건너뛰고 바로 씬 4로 오면 모브가 방금 켜져 시작 동작(정자세)으로 덮어써서 → 몇 프레임 뒤 다시
        }
    }
    /// 12/01: 해결 못 한 채 씬 4가 끝남 (마지막 씬) — 조용히 해결 뒤 모습으로
    public void Settle()
    {
        if (Solved) return;
        headK = 1f; headDone = true; legKL = legKR = 1f; legDone = true; Solved = true; calmStarted = true; Hints(false, false);
        if (snoreSrc != null) snoreSrc.Stop();
        if (snorer != null) snorer.armLift = calmArmLift;
        var fsw = snorer != null ? snorer.GetComponent<FaceSwap>() : null; if (fsw != null) fsw.SetAwake(true);
        if (snorer != null && snorer.Anim != null && snorer.Anim.HasState(0, Animator.StringToHash("Calm"))) snorer.Anim.Play("Calm", 0, 0.98f);
        mobsReleased = true;
        foreach (var m in new[] { mobBag, mobNeck }) if (m != null) { m.StopSighing(); m.idleGlance = null; if (m.Anim != null) m.Anim.speed = 1f; m.Play("Calm", 0f); }
        Debug.Log("[Snore] (해결 못 함) 정리 — 해결 뒤 모습으로");
    }
    public void ForceSolve()
    {
        if (Solved) return;
        headK = 1f; headDone = true; legKL = legKR = 1f; legDone = true;
        Debug.Log("[Snore] (테스트·시간 초과) 바로 해결");
        Resolve();
    }

    void Start()
    {
        var cam = Camera.main; if (cam != null) playerHead = cam.transform;
        foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (t.name == "LeftHandAnchor" || t.name == "RightHandAnchor")
                { var oh = t.GetComponentInChildren<OVRHand>(true); hands.Add(new HandInfo { anchor = t, hand = oh, skel = oh != null ? oh.GetComponent<OVRSkeleton>() : null }); }
        if (mobBag != null) bagSigh = mobBag.glanceSigh;
        if (mobNeck != null) neckSigh = mobNeck.glanceSigh;
        if (SubwayScenes.Instance == null) sceneActive = true;   // 씬 진행 없이 테스트할 때
        Debug.Log($"[Snore] 시작 — 손 {hands.Count}개, 아저씨 {(snorer != null ? "OK" : "⚠ 없음")}, 모브 {(mobBag != null && mobNeck != null ? "OK" : "⚠ 없음")}");
    }

    // 아저씨가 켜진 뒤(씬 4) 처음 한 번 — 뼈·코골이 소리 준비
    bool TryInit()
    {
        if (ready) return true;
        if (snorer == null || !snorer.gameObject.activeInHierarchy) return false;
        snoreHead = snorer.Head != null ? snorer.Head : snorer.FindDeep("spine.006");
        kneeL = snorer.Bone(HumanBodyBones.LeftLowerLeg, "shin.L", "mixamorig:LeftLeg");
        kneeR = snorer.Bone(HumanBodyBones.RightLowerLeg, "shin.R", "mixamorig:RightLeg");
        hips = snorer.Bone(HumanBodyBones.Hips, "spine", "mixamorig:Hips");
        if (snoreHead == null) return false;
        var g = new GameObject("Voice_Snore"); g.transform.SetParent(snoreHead, false);
        snoreSrc = g.AddComponent<AudioSource>(); snoreSrc.clip = snoreLoop; snoreSrc.loop = true; snoreSrc.spatialBlend = 1f; snoreSrc.minDistance = 1.2f; snoreSrc.maxDistance = 10f;
        snoreSrc.rolloffMode = AudioRolloffMode.Logarithmic; snoreSrc.volume = snoreVolume; snoreSrc.playOnAwake = false;
        if (snoreLoop != null) { snoreSrc.time = Random.Range(0f, snoreLoop.length * 0.5f); if (sceneActive && !Solved) snoreSrc.Play(); }
        ready = true;
        StartCoroutine(BagProbe());
        Debug.Log($"[Snore] 아저씨 준비 — 무릎 {(kneeL != null && kneeR != null ? "OK" : "⚠ 없음")}, 코골이 소리 {(snoreLoop != null ? snoreLoop.name : "⚠ 없음")}");
        return true;
    }

    // 12/01: 확인용 — 씬 4에서 가방 모브의 가방(가방 재질 부분)이 실제로 움직이는지·아저씨 무릎까지 거리를 12초 동안 재서 로그
    IEnumerator BagProbe()
    {
        if (mobBag == null) yield break;
        SkinnedMeshRenderer smr = null; int sub = -1;
        foreach (var r in mobBag.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && (mats[i].name.Contains("09cb2a7a") || mats[i].mainTexture != null && mats[i].mainTexture.name.Contains("_Bag"))) { smr = r; sub = i; }
        }
        if (smr == null) { Debug.Log("[Snore] 가방 확인: 가방 재질을 못 찾음 (몸과 같은 재질)"); yield break; }
        var mesh = new Mesh(); HashSet<int> idx = null;   // 구운 메시에서 삼각형을 읽음 (원본은 Quest에서 못 읽음)
        Vector3 first = Vector3.zero; float maxMove = 0f, minKnee = float.MaxValue; int n = 0;
        while (n < 24)
        {
            yield return new WaitForSeconds(0.5f);
            if (!sceneActive || frozenPose) continue;
            smr.BakeMesh(mesh, true);
            if (idx == null) { if (sub >= mesh.subMeshCount) break; idx = new HashSet<int>(mesh.GetTriangles(sub)); }
            var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one); var v = mesh.vertices;
            Vector3 c = Vector3.zero; int cnt = 0;
            foreach (var i in idx) { var w = m.MultiplyPoint3x4(v[i]); c += w; cnt++; foreach (var k in new[] { kneeL, kneeR }) if (k != null) minKnee = Mathf.Min(minKnee, Vector3.Distance(w, k.position)); }
            if (cnt == 0) break;
            c /= cnt; if (n == 0) first = c; maxMove = Mathf.Max(maxMove, Vector3.Distance(c, first)); n++;
        }
        Destroy(mesh);
        Debug.Log($"[Snore] 가방 확인 (12초): 가방이 처음 자리에서 최대 {maxMove * 100f:F0}cm 움직임 · 가방~아저씨 무릎 가장 가까울 때 {minKnee * 100f:F0}cm");
    }

    IEnumerator PoseAgain()
    {
        for (int i = 0; i < 3; i++) yield return null;   // 카드 동안 이 스크립트가 꺼져 있어도 코루틴은 돎
        if (sceneActive && !Solved) PoseAnnoyed();
    }
    void PoseAnnoyed()
    {
        BagFreeHand();   // 카드 동안(이 스크립트가 꺼져 있을 때)도 빈손은 무릎 위, 가방은 '불편할 때' 값
        foreach (var (m, t) in new[] { (mobBag, bagAnnoyedTime), (mobNeck, neckAnnoyedTime) })
        {
            if (m == null || !m.gameObject.activeInHierarchy) continue;
            var an = m.GetComponent<Animator>();
            if (an == null || an.runtimeAnimatorController == null || !an.HasState(0, Animator.StringToHash("Annoyed"))) continue;
            an.speed = 1f;
            an.PlayInFixedTime("Annoyed", 0, Mathf.Max(0f, t)); an.Update(0f);
            if (t >= 0f) an.speed = 0f;
        }
    }
    // 12/03: 가방 모브의 가방 안 든 손 — 씬 3(기본 자세)·해결 뒤엔 무릎 위에 올림 (HandIK, 한 손만) / 씬 4 불편 자세 동안은 동작 그대로
    HandIK bagIK; BagTurn bagTurn;
    void BagFreeHand()
    {
        if (mobBag == null) return;
        if (bagIK == null) { bagIK = mobBag.GetComponent<HandIK>(); if (bagIK == null) return; }
        // 12/03 2차: 빈손은 씬 3·4·해결 뒤 모두 무릎 위 (씬 4에서 떠 있었고, 넘어갈 때 손이 올라가던 문제)
        bagIK.SetMode(HandIK.Mode.Knees);
        if (bagTurn == null) bagTurn = mobBag.GetComponent<BagTurn>();
        // 가방: 불편할 때 값 ↔ 평소 값 — 12/03 2차: 해결 뒤에도 웃는 동안은 '불편할 때' 값 유지, 정자세로 고쳐 앉을 때(mobsReleased) 평소 값으로
        if (bagTurn != null) bagTurn.annoyed = sceneActive && !mobsReleased;
    }
    // 12/03: 해결 전까지 두 모브는 불편 자세로 멈춤 (씬 진행이 카드 뒤 동작 속도를 1로 되돌려도 다시 멈춤)
    bool MobsHeld => sceneActive && !mobsReleased && (bagAnnoyedTime >= 0f || neckAnnoyedTime >= 0f);
    bool mobsReleased;
    void HoldMobs()
    {
        foreach (var (m, t) in new[] { (mobBag, bagAnnoyedTime), (mobNeck, neckAnnoyedTime) })
        {
            if (m == null || t < 0f) continue;
            var an = m.GetComponent<Animator>(); if (an != null && an.speed != 0f) an.speed = 0f;
        }
    }

    static void PlayNow(NpcReactor r, string st)
    {
        if (r == null || !r.gameObject.activeInHierarchy) return;
        var an = r.GetComponent<Animator>();
        if (an != null && an.runtimeAnimatorController != null && an.HasState(0, Animator.StringToHash(st))) { an.Play(st, 0, 0f); an.Update(0f); }
    }

    // 자기 씬이 아닐 땐 기본 자세로 멈춤 (지하철 흔들림만 — NpcReactor.trainSway는 멈춰도 계속)
    //  씬 진행(SubwayScenes)이 카드가 끝날 때 동작 속도를 1로 되돌려도 매 프레임 다시 멈춤
    bool frozenPose;
    void HoldStill(bool still)
    {
        foreach (var r in new[] { snorer, mobBag, mobNeck })
        {
            if (r == null || !r.gameObject.activeInHierarchy) continue;
            var an = r.GetComponent<Animator>();
            if (an != null)
            {
                // 씬 3(아저씨가 아직 없음): 모브는 편한 자세 첫 장면 / 해결 뒤: 모두 편한 자세
                //  매 프레임 다시 세움 — 모브가 막 켜진 프레임에 NpcReactor.Start가 다른 지점으로 섞어도 바로 덮음
                if (still) PlayNow(r, Solved || r != snorer ? "Calm" : "Snore");
                an.speed = still ? 0f : 1f;
            }
            r.paused = still;
        }
        frozenPose = still;
    }

    void Update()
    {
        TestKeys();
        BagFreeHand();
        if (!sceneActive) { HoldStill(true); return; }
        if (frozenPose) HoldStill(false);
        if (MobsHeld) HoldMobs();
        if (!TryInit() || Solved) return;
        float dt = Time.deltaTime; sceneT += dt;
        foreach (var h in hands) UpdateHand(h, dt);

        bool touchHead = false, touchKnee = false;
        // ⓪ 고개 툭툭 (시작 연출 + 안내 중 가끔)
        UpdateNods(dt);
        // ① 고개 받치기
        if (!headDone)
        {
            // 12/03: 손목 기준점 하나만 보던 것을 → 손 전체(손바닥·손가락 뼈)가 머리 가운데 근처에 닿으면 인정
            //  (머리 뼈 기준점은 목 쪽이라 손바닥으로 머리를 감싸도 손목은 22cm 밖이던 문제 — Quest에서 인식 안 됨)
            Vector3 hc = HeadCenter; float nearest = 99f;
            foreach (var h in hands) if (Usable(h)) { float d = HandDistance(h, hc); nearest = Mathf.Min(nearest, d); if (d < headRadius) touchHead = true; }
            if (introDone && Time.time > nextHeadLog && nearest < 1f) { nextHeadLog = Time.time + 2f; Debug.Log($"[Snore] 손~머리 가장 가까운 거리 {nearest * 100f:F0}cm (인정 {headRadius * 100f:F0}cm 안) · 받친 정도 {headK:P0}"); }
            if (testHead) touchHead = true;
            if (touchHead && !clothPlayed) { clothPlayed = true; Sfx(clothClip, snoreHead.position, 0.7f); }
            headHoldT = touchHead ? headHoldT + dt : Mathf.Max(0f, headHoldT - dt * 0.5f);
            headK = Mathf.Max(headK, Mathf.Clamp01(headHoldT / headHoldSeconds));
            if (headK >= 1f) { headDone = true; testHead = false; Debug.Log("[Snore] ① 고개 세움 → 코골이 작아짐"); }   // 12/08: 고개만 세웠을 때 나던 기침('컹'처럼 들림) 뺌 — '컹'은 해결해서 깰 때만
        }
        // ② 무릎 안쪽으로 밀기 (고개를 세운 뒤 — 테스트 키는 언제든)
        if (!legDone && kneeL != null && kneeR != null)
        {
            if (headDone) legStageT += dt;
            bool assist = !bothHandsTogether || !requireBothHands || assistAfter > 0f && legStageT > assistAfter;   // 12/10: 처음부터 한 손씩 밀어도 인정
            if (assist && bothHandsTogether && !assistLogged) { assistLogged = true; Debug.Log($"[Snore] 양손으로 {assistAfter:F0}초 안에 못 모아서 → 한 손씩 밀어도 인정"); }
            Vector3 mid = (kneeL.position + kneeR.position) * 0.5f;
            float pushL = 0f, pushR = 0f; int handL = -1, handR = -1;
            if (headDone)
                for (int i = 0; i < hands.Count; i++)
                {
                    var h = hands[i]; if (!Usable(h)) continue;
                    for (int s = 0; s < 2; s++)
                    {
                        var k = s == 0 ? kneeL : kneeR;
                        if (HandDistance(h, k.position) > Mathf.Max(kneeRadius, kneeTouch)) continue;   // 12/10: 손목 한 점 → 손 전체(뼈) 기준, 범위 넓힘
                        touchKnee = true;
                        Vector3 inward = Vector3.ProjectOnPlane(mid - k.position, Vector3.up);
                        if (inward.sqrMagnitude < 1e-6f) inward = Vector3.ProjectOnPlane(snorer.transform.position - k.position, Vector3.up);
                        float sp = Vector3.Dot(h.vel, inward.normalized);
                        if (sp > Mathf.Min(kneeMinSpeed, kneeMinSpeedEasy))
                        {
                            if (s == 0 && sp > pushL) { pushL = sp; handL = i; }
                            if (s == 1 && sp > pushR) { pushR = sp; handR = i; }
                        }
                    }
                }
            if (pushL > 0f) { lastPushL = Time.time; lastHandL = handL; }
            if (pushR > 0f) { lastPushR = Time.time; lastHandR = handR; }
            // 양손 모드: 다른 무릎도 '다른 손'으로 방금(togetherWindow 안) 밀렸어야 셈
            bool togetherL = Time.time - lastPushR < togetherWindow && lastHandR != handL;
            bool togetherR = Time.time - lastPushL < togetherWindow && lastHandL != handR;
            float need = Mathf.Min(kneePushTotal, kneePushEasy);
            float addL = pushL > 0f && (assist || togetherL) ? pushL * dt / need : 0f;
            float addR = pushR > 0f && (assist || togetherR) ? pushR * dt / need : 0f;
            if (testLegL) addL = dt / 1.2f;
            if (testLegR) addR = dt / 1.2f;
            legKL = Mathf.Min(1f, legKL + addL); legKR = Mathf.Min(1f, legKR + addR); creakAcc += addL + addR;
            if (legKL >= 1f) testLegL = false;
            if (legKR >= 1f) testLegR = false;
            if (creakAcc > 0.2f) { creakAcc = 0f; if (creakClips != null && creakClips.Length > 0) Sfx(creakClips[Random.Range(0, creakClips.Length)], snorer.transform.position, 0.6f); }
            if (legKL >= 1f && legKR >= 1f) { legDone = true; Debug.Log("[Snore] ② 다리 모음"); }
        }
        // 12/01: 플레이어가 처음 손을 댄 뒤로는 다 끝날 때까지 두 모브가 계속 플레이어를 봄 (흘겨보기·한숨은 멈춤)
        if (touchHead || touchKnee || testHead || testLegL || testLegR) Engage();
        if (engaged && playerHead != null)
            foreach (var m in new[] { mobBag, mobNeck }) if (m != null) m.LookAtPlayer(0.5f);
        // 코골이 크기
        if (snoreSrc != null) snoreSrc.volume = snoreVolume * Mathf.Lerp(1f, snoreAfterHead, headK) * Mathf.Lerp(1f, 0.6f, 0.5f * (legKL + legKR));
        if (headDone && legDone) { Resolve(); return; }

        // 안내: 시작 연출이 끝나면 머리(원 + 글자) → 고개를 세운 뒤 무릎(곧은 화살표 + 글자)
        Hints(introDone && !headDone, introDone && headDone && !legDone);
    }

    [Tooltip("12/03: 웃을 때 내려다보는 정도 — 머리에서 앞으로 / 아래로(m)")] public float laughLookAhead = 0.7f, laughLookDown = 0.75f;
    Vector3 DownPoint(NpcReactor m, NpcReactor toward)
    {
        Vector3 h = m.Head != null ? m.Head.position : m.transform.position + Vector3.up * 1.1f;
        Vector3 dir = Vector3.ProjectOnPlane(m.transform.forward, Vector3.up).normalized;
        if (toward != null) { Vector3 side = Vector3.ProjectOnPlane(toward.transform.position - m.transform.position, Vector3.up); if (side.sqrMagnitude > 1e-4f) dir = (dir + side.normalized * 0.8f).normalized; }
        return h + dir * laughLookAhead - Vector3.up * laughLookDown;
    }
    static IEnumerator LiftArms(NpcReactor r, float to, float seconds)
    {
        float from = r.armLift;
        for (float t = 0f; t < seconds; t += Time.deltaTime) { r.armLift = Mathf.Lerp(from, to, t / seconds); yield return null; }
        r.armLift = to;
    }
    void Engage()
    {
        if (engaged) return;
        engaged = true;
        foreach (var m in new[] { mobBag, mobNeck }) if (m != null) { m.idleGlance = null; m.StopSighing(); }
        Debug.Log("[Snore] 플레이어가 손을 댐 → 다 끝날 때까지 두 모브가 플레이어를 봄");
    }

    void UpdateNods(float dt)
    {
        if (headK > 0.01f || mobNeck == null) { nodT = -1f; return; }   // 받치기 시작하면 더는 안 쓰러짐
        if (nodT < 0f)
        {
            bool handNear = false;
            foreach (var h in hands) if (Usable(h) && (h.anchor.position - snoreHead.position).sqrMagnitude < 0.5f * 0.5f) handNear = true;
            if (!handNear && sceneT >= nextNod) { nodT = 0f; nodPeakDone = false; }
            return;
        }
        nodT += dt;
        if (!nodPeakDone && nodT > nodSeconds * 0.35f)
        {
            nodPeakDone = true; nodsDone++;
            // 고개 모브: 움찔하고 아저씨 머리를 흘겨봄 / 가방 모브: 두 번째마다 벌린 다리를 보고 한숨
            mobNeck.Flinch(); mobNeck.LookAt(snoreHead, 1.4f);
            if (nodsDone % 2 == 0 && neckSigh != null) mobNeck.Say(neckSigh, 0.7f);
            if (mobBag != null && nodsDone % 2 == 1) { mobBag.LookAt(kneeR != null ? kneeR : snorer.transform, 1.6f); if (nodsDone > 1 && bagSigh != null) mobBag.Say(bagSigh, 0.7f); }
        }
        if (nodT >= nodSeconds)
        {
            nodT = -1f;
            if (!introDone && nodsDone >= introNods) { introDone = true; Debug.Log($"[Snore] 시작 연출 끝 (고개 {nodsDone}번) → '{headText}' 안내"); }
            nextNod = sceneT + (introDone ? nodRepeat : nodGap);
        }
    }
    bool nodPeakDone;

    void LateUpdate()
    {
        if (!ready || snorer == null || !snorer.gameObject.activeInHierarchy) return;
        // 고개: 받친 만큼 세워 살짝 숙임 / 아직 안 받쳤으면 가끔 고개 모브 쪽으로 툭 쓰러짐
        // 12/01: 고개·다리 보정은 '조용히 잠' 동작이 시작될 때부터 그 전환 시간 동안 풂 (전엔 코골이 소리가 줄어드는 1.2초 사이에 먼저 풀려서 다리가 다시 벌어졌음)
        if (Solved && calmStarted) snorer.lookWeight = Mathf.MoveTowards(snorer.lookWeight, 0f, Time.deltaTime / Mathf.Max(0.3f, calmFade * 1.5f));
        if (hips != null && (headK > 0.001f || Solved && snorer.lookWeight > 0.001f))
        {
            if (!Solved) snorer.lookWeight = headK;
            snorer.maxLookAngle = 100f;
            snorer.LookAtPoint(hips.position + snorer.transform.forward * headLookAhead + Vector3.up * headLookHeight, 0.5f);
        }
        else if (nodT >= 0f && mobNeck != null && snoreHead != null)
        {
            float k = Mathf.Sin(Mathf.Clamp01(nodT / nodSeconds) * Mathf.PI); k = Mathf.Pow(k, 0.6f);   // 툭 쓰러졌다가 천천히 돌아옴
            snorer.lookWeight = nodWeight * k; snorer.maxLookAngle = 100f;
            Vector3 side = mobNeck.Head != null ? mobNeck.Head.position : mobNeck.transform.position + Vector3.up * 1f;
            snorer.LookAtPoint(Vector3.Lerp(snoreHead.position, side, 0.6f) - Vector3.up * 0.25f, 0.3f);   // 고개 모브 어깨 쪽으로
        }
        // 다리: 민 만큼 모음 (다리마다 따로)
        snorer.legsTogether = 0f;
        float release = kneeCloseAngle * Time.deltaTime / Mathf.Max(0.2f, calmFade);
        snorer.legInL = Solved ? (calmStarted ? Mathf.MoveTowards(snorer.legInL, 0f, release) : snorer.legInL) : legKL * kneeCloseAngle;
        snorer.legInR = Solved ? (calmStarted ? Mathf.MoveTowards(snorer.legInR, 0f, release) : snorer.legInR) : legKR * kneeCloseAngle;
    }

    void Resolve()
    {
        if (Solved) return;
        Solved = true; Hints(false, false);
        Debug.Log("[Snore] 해결 — 아저씨는 바른 자세로 조용히 계속 잠, 모브들 웃음");
        StartCoroutine(Resolved());
    }
    IEnumerator Resolved()
    {
        // 12/03: 해결 = 잠에서 깸(눈 뜬 모델) → 코골이는 바로 끊음 (전엔 1.2초 동안 서서히 줄어 다소곳한 자세로 바뀌는 중에도 들렸음)
        //  나중에 사운드 작업: 여기에 '컹!' 하고 깨는 소리 → 헛기침·머쓱한 소리 넣기
        if (snoreSrc != null) { float v = snoreSrc.volume; for (float t = 0f; t < 0.15f; t += Time.deltaTime) { snoreSrc.volume = v * (1f - t / 0.15f); yield return null; } snoreSrc.Stop(); snoreSrc.enabled = false; }
        calmStarted = true;
        var fsw = snorer != null ? snorer.GetComponent<FaceSwap>() : null; if (fsw != null) fsw.SetAwake(true);   // 12/03: 눈 뜬 무표정 모델로
        if (snorer != null && wakeSnortClip != null) { StartCoroutine(Snort()); Debug.Log("[Snore] '컹!' 깨는 소리"); }   // 12/08
        if (snorer != null) StartCoroutine(LiftArms(snorer, calmArmLift, calmFade + 0.4f));
        // 해결 후 동작 (조용히 잠) — 다리가 이미 모인 지점부터 (calmStartSeconds)
        if (snorer != null && snorer.Anim != null && calmStartSeconds > 0f && snorer.Anim.HasState(0, Animator.StringToHash("Calm")))
            snorer.Anim.CrossFadeInFixedTime("Calm", calmFade, 0, calmStartSeconds);
        else if (snorer != null) snorer.Play("Calm", 1.5f);
        foreach (var m in new[] { mobBag, mobNeck }) if (m != null) { m.StopSighing(); m.idleGlance = null; }
        yield return new WaitForSeconds(0.6f);
        // 12/03: 웃을 때 고개를 아래로 숙여 웃음 (위를 보며 웃으면 무표정 얼굴과 안 어울려서) — 가방 모브는 앞 바닥 쪽, 고개 모브는 아저씨 무릎 쪽
        if (mobBag != null) { mobBag.LookAtPoint(DownPoint(mobBag, null), 3.2f); if (bagSnickerClip != null) { mobBag.Chuckle(3.2f); SubwayAudioMix.PlayAt(bagSnickerClip, HeadPos(mobBag), bagSnickerVolume); } else { mobBag.Chuckle(1.2f); if (laughMale != null) mobBag.Say(laughMale, 0.5f); } }   // 12/08: 몰래 웃는 소리(작게)
        if (mobNeck != null) mobNeck.LookAtPoint(DownPoint(mobNeck, snorer), 3.0f);
        yield return new WaitForSeconds(1.2f);
        if (mobNeck != null) { mobNeck.Chuckle(1f); if (laughFemale != null) mobNeck.Say(laughFemale, 0.4f); }
        yield return new WaitForSeconds(1.0f);
        mobsReleased = true;
        foreach (var m in new[] { mobBag, mobNeck }) if (m != null && m.Anim != null) m.Anim.speed = 1f;
        if (mobBag != null) mobBag.Play("Calm", 1f);    // 가방을 내려놓고 편히
        if (mobNeck != null) mobNeck.Play("Calm", 1f);  // 편히 앉음
        yield return new WaitForSeconds(clearThroatDelay);   // 12/08: 두 모브가 정자세가 된 뒤 아저씨 헛기침
        if (snorer != null && clearThroatClip != null && sceneActive) { SubwayAudioMix.PlayAt(clearThroatClip, HeadPos(snorer), clearThroatVolume); Debug.Log("[Snore] 아저씨 헛기침"); }
    }

    // ───────── 에디터 테스트 키 (Quest 빌드엔 없음)
    void TestKeys()
    {
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current; if (kb == null || !sceneActive || Solved || !ready) return;
        if (kb.hKey.wasPressedThisFrame && !headDone) { testHead = true; introDone = true; Debug.Log("[Snore] (테스트 H) 고개 세우기"); }
        if (kb.jKey.wasPressedThisFrame) { testLegL = testLegR = true; Debug.Log("[Snore] (테스트 J) 양 다리 모으기"); }
        if (kb.kKey.wasPressedThisFrame) { testLegL = true; Debug.Log("[Snore] (테스트 K) 왼다리 모으기"); }
        if (kb.lKey.wasPressedThisFrame) { testLegR = true; Debug.Log("[Snore] (테스트 L) 오른다리 모으기"); }
        if (testHead || testLegL || testLegR) foreach (var m in new[] { mobBag, mobNeck }) if (m != null) m.LookAtPlayer(0.8f);
#endif
    }

    // ───────── 손
    void UpdateHand(HandInfo h, float dt)
    {
        if (h.anchor == null || !Usable(h)) { h.hasPrev = false; h.vel = Vector3.zero; return; }
        Vector3 p = h.anchor.position;
        if (h.hasPrev && dt > 1e-4f) { Vector3 raw = (p - h.prev) / dt; h.vel = raw.magnitude > 6f ? Vector3.zero : Vector3.Lerp(h.vel, raw, 0.5f); }   // 손 추적이 튀면 무시
        h.prev = p; h.hasPrev = true;
    }
    static bool Usable(HandInfo h) => h.anchor != null && h.anchor.gameObject.activeInHierarchy && (h.hand == null || h.hand.IsTracked);
    void Sfx(AudioClip c, Vector3 pos, float vol) { if (c != null) SubwayAudioMix.PlayAt(c, pos, vol); }

    // ───────── 안내: 머리 = 깜빡이는 원 + 글자 / 무릎 = 바깥→안쪽 곧은 화살표 2개 + 글자
    void Hints(bool head, bool knees)
    {
        if (SubwayScenes.HintsOff) { head = false; knees = false; }
        float k = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
        bool near = true, nearRing = true;   // 12/05: 글자는 1.0m, 머리 동그라미는 1.25m 안에서 (자리에 앉아 있을 땐 둘 다 안 보임)
        if (playerHead != null && snorer != null) { Vector3 dd = playerHead.position - snorer.transform.position; dd.y = 0f; near = dd.magnitude <= hintTextRange; nearRing = dd.magnitude <= hintTextRange + ringExtraRange; }
        bool headRing = head && nearRing;
        if (headRing || ringHead != null) Place(ref ringHead, headRing, 0.3f, snoreHead != null ? HeadCenter : transform.position, k);
        if (arKneeL == null && (head || knees))
        {
            arKneeL = ArcArrow.Create("SnoreKneeArrowL"); arKneeR = ArcArrow.Create("SnoreKneeArrowR");
            foreach (var a in new[] { arKneeL, arKneeR }) { a.tipSize = 0.05f; a.width = 0.012f; }
        }
        if (arKneeL != null)
        {
            if (knees && kneeL != null && kneeR != null)
            {
                Vector3 mid = (kneeL.position + kneeR.position) * 0.5f;
                Vector3 toP = playerHead != null ? Vector3.ProjectOnPlane(playerHead.position - mid, Vector3.up).normalized : snorer.transform.forward;
                for (int s = 0; s < 2; s++)
                {
                    var kn = s == 0 ? kneeL : kneeR; var ar = s == 0 ? arKneeL : arKneeR; float done = s == 0 ? legKL : legKR;
                    Vector3 inw = Vector3.ProjectOnPlane(mid - kn.position, Vector3.up); inw = inw.sqrMagnitude > 1e-6f ? inw.normalized : snorer.transform.right;
                    Vector3 basePt = kn.position + toP * 0.06f + Vector3.up * 0.06f;
                    ar.SetStraight(basePt - inw * 0.26f, basePt - inw * 0.05f, done < 1f);   // 다 모은 다리는 화살표 끔
                }
            }
            else { arKneeL.Hide(); arKneeR.Hide(); }
        }
        // 글자
        bool any = head || knees;
        if (!near) any = false;   // 12/05: 자리에 앉아 있을 땐 글자 안 띄움
        if (any && textRoot == null) BuildText();
        if (textRoot != null)
        {
            if (textRoot.gameObject.activeSelf != any) textRoot.gameObject.SetActive(any);
            if (any)
            {
                Vector3 at = head ? (snoreHead != null ? snoreHead.position + Vector3.up * 0.28f : transform.position)
                                  : (kneeL != null && kneeR != null ? (kneeL.position + kneeR.position) * 0.5f + Vector3.up * 0.32f : transform.position);
                text.text = head ? headText : legText;
                Vector3 n = playerHead != null ? (playerHead.position - at).normalized : Vector3.forward;
                textRoot.position = at + n * 0.08f; textRoot.rotation = Quaternion.LookRotation(textRoot.position - (playerHead != null ? playerHead.position : at - Vector3.forward), Vector3.up);
                textRoot.localScale = Vector3.one * (textHeight / 56f);
                text.color = new Color(1f, 0.92f, 0.5f, 0.7f + 0.3f * k);
            }
        }
    }
    void BuildText()
    {
        var go = new GameObject("SnoreHintText", typeof(RectTransform)); textRoot = go.transform;
        var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 61;
        ((RectTransform)textRoot).sizeDelta = new Vector2(900f, 90f);
        var tg = new GameObject("Text", typeof(RectTransform)); tg.transform.SetParent(textRoot, false);
        ((RectTransform)tg.transform).sizeDelta = new Vector2(900f, 90f);
        text = tg.AddComponent<UnityEngine.UI.Text>();
        var sc = FindFirstObjectByType<SubwayScenes>();
        text.font = sc != null && sc.titleFont != null ? sc.titleFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 56; text.alignment = TextAnchor.MiddleCenter; text.horizontalOverflow = HorizontalWrapMode.Overflow; text.raycastTarget = false;
        var m = UiOnTop.Make(3960);
        text.material = m;   // 몸에 가려지지 않게
        var ol = tg.AddComponent<UnityEngine.UI.Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.8f); ol.effectDistance = new Vector2(2f, -2f);
        go.SetActive(false);
    }
    void Place(ref Transform ring, bool on, float size, Vector3 pos, float k)
    {
        if (ring == null) ring = MakeRing();
        if (ring.gameObject.activeSelf != on) ring.gameObject.SetActive(on);
        if (!on) return;
        Vector3 n = playerHead != null ? (playerHead.position - pos).normalized : Vector3.forward;
        ring.position = pos + n * 0.06f; ring.rotation = Quaternion.LookRotation(-n, Vector3.up);
        ring.localScale = Vector3.one * (size / 200f) * (0.85f + 0.3f * k);
        var img = ring.GetComponentInChildren<UnityEngine.UI.Image>(); if (img != null) img.color = new Color(1f, 0.85f, 0.25f, 0.45f + 0.55f * k);
    }
    static Sprite ringSprite;
    static Transform MakeRing()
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
        var go = new GameObject("SnoreHintRing", typeof(RectTransform));
        var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 60;
        ((RectTransform)go.transform).sizeDelta = new Vector2(200f, 200f);
        var img = new GameObject("Ring", typeof(RectTransform)); img.transform.SetParent(go.transform, false);
        ((RectTransform)img.transform).sizeDelta = new Vector2(200f, 200f);
        var im = img.AddComponent<UnityEngine.UI.Image>(); im.sprite = ringSprite; im.raycastTarget = false;
        var m = UiOnTop.Make(3900); im.material = m;   // 몸에 가려지지 않게
        go.SetActive(false);
        return go.transform;
    }
    void OnDisable()
    {
        if (ringHead != null) ringHead.gameObject.SetActive(false);
        if (textRoot != null) textRoot.gameObject.SetActive(false);
        foreach (var a in new[] { arKneeL, arKneeR }) if (a != null) a.Hide();
    }
}
