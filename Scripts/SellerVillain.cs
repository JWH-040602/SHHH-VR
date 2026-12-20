using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// 11/15: 소음 빌런 #3 '잡상인' (여자, 카트)
///  1) 연결문 앞에서 카트를 밀고(Push) 할아버지 앞에서 선전 → 카트를 임산부 코앞까지 밀고 가서 선전 → 카트는 임산부 앞에 세워 두고
///     빈손으로 할아버지 앞에 돌아가 계속 선전 (11/15 수정: 왔다 갔다 반복 없음, 카트는 플레이어가 뺏기 쉽게 임산부 앞에)
///  2) 플레이어가 카트 손잡이에 손을 대면 카트를 '뺏음' → 카트는 플레이어 앞을 따라다님(텔레포트해도 따라옴)
///     잡상인 '어어!' → 카트를 쫓아 달려옴(Run) / 카트가 지나가면 주변 사람들 놀람·웃음·무시
///  3) 플레이어가 손을 떼면 잡상인이 카트를 되찾음 → 카트 짚고 헐떡임(Pant) → 주변 훑어봄(LookAround, 사람들 웃음) → 헛기침
///  4) 다음 역에서 문이 열리면 머쓱하게 카트를 밀고 내림
///  거리·위치는 객차(SwayPivot) 기준. 이동 시간은 Console에 로그로 남김(거리 측정용)
public class SellerVillain : MonoBehaviour, ISubwayPuzzle
{
    public enum State { Intro, Walking, Selling, WalkFree, SellLoop, Stolen, Chasing, Recover, LookAround, WaitDoor, Leaving, PlatformWalk, Gone }
    public State CurrentState { get; private set; }

    [Header("연결 (메뉴 30이 채움)")]
    public NpcReactor seller;
    public Transform cart;
    [Tooltip("카트 손잡이(플레이어·잡상인이 잡는 곳)")] public Transform cartHandle;
    public Transform[] sellTargets;   // 선전할 사람들 (할아버지, 임산부)

    [Header("이동 (m, m/s)")]
    public float walkSpeed = 0.75f;
    public float runSpeed = 2.8f;   // 11/21: 2.4→2.8 (급하게)
    [Tooltip("통로 좌우 한계(객차 기준 x)")] public float aisleHalfWidth = 0.32f;
    [Tooltip("통로 앞뒤 한계(객차 기준 z)")] public float aisleHalfLength = 4.6f;
    [Tooltip("빈손으로 선전할 때 사람 앞 통로 위치(가운데에서 그 사람 쪽으로)")] public float sellOffsetX = 0.18f;
    [Tooltip("카트를 밀고 다닐 통로 줄(객차 기준 x, 0 = 가운데) — 카트가 앉은 사람 무릎에 닿지 않게")] public float pushLaneX = 0f;
    public float sellSeconds = 7f;
    [Tooltip("시작하자마자 제자리(연결문 앞)에서 떠드는 시간(초) — 그다음 할아버지 쪽으로")] public float introSeconds = 6f;
    [Tooltip("임산부 앞에 세울 카트 위치(통로 가운데에서 임산부 쪽으로, m) — 11/15: 임산부 불편 동작과 겹쳐서 0.22→0.05→0")] public float parkX = 0f;
    [Tooltip("임산부 앞 카트를 임산부보다 이만큼(m) 덜 가서 세움 — 11/15: 카트 앞 모서리가 임산부 다리와 겹쳐서")] public float parkBack = 0.2f;
    [Tooltip("잡상인 앞 카트까지 거리 — 11/15: 잡상인 몸과 겹쳐서 0.62→0.72")] public float cartAhead = 0.72f;
    [Tooltip("11/25: 잡상인 몸(가운데)에서 카트 뒤 끝까지 최소 거리(m) — 새 카트(길이 1m)는 0.72면 뒤 끝이 몸에서 0.22m라 겹쳤음. 시작할 때 카트 크기로 cartAhead·할아버지 앞 거리를 자동으로 늘림")] public float bodyClear = 0.36f;
    [Header("카트 세우는 자세 (11/15)")]
    [Tooltip("할아버지 앞: 카트를 옆으로 돌려(앞이 맞은편 의자 쪽) 잡상인 옆에 세움 — 잡상인에서 앞쪽으로 떨어진 거리(m)")] public float grandpaCartSide = 0.55f;
    [Tooltip("할아버지 앞: 카트 가운데를 통로 가운데에서 맞은편 쪽으로(m)")] public float grandpaCartX = 0.12f;
    [Tooltip("임산부 앞: 카트 앞이 임산부 자리 쪽으로 틀어진 각도(도)")] public float parkAngle = 18f;   // 11/15: 25→18 (다리와 겹침)
    [Tooltip("임산부: 카트가 이 거리(m, 머리 기준) 안이면 불편 — 잡상인이 카트를 임산부 쪽으로 밀기 시작하면 거리와 상관없이 불편")] public float pregnantRadius = 0.9f;
    [Tooltip("잡상인이 카트를 밀 때 손을 손잡이에 붙임(팔 IK)")] public bool handsOnHandle = true;
    [Tooltip("손잡이 위 두 손 간격(m)")] public float gripGap = 0.24f;

    [Header("카트 밀기 (11/21) — 카트 어디든 손으로 밀면 통로를 따라 굴러가고 잡상인이 쫓아감")]
    [Tooltip("켜면 밀기 방식, 끄면 예전 손잡이 쥐고 끌기 방식")] public bool pushMode = true;
    [Tooltip("손이 이 속도(m/s) 이상으로 카트에 닿으면 밀림")] public float pushMinSpeed = 1.0f;   // 11/25: 0.45는 스치기만 해도 밀려서
    [Tooltip("손 속도 × 이 값 = 카트 출발 속도")] public float pushGain = 2.2f;
    [Tooltip("11/29: 카트에 닿은 손이 카트 쪽으로 이 거리(m) 이상 밀어야 밀림 — 손 추적이 잠깐 튀는 걸로는 안 밀리게")] public float pushMinTravel = 0.06f;
    [Tooltip("11/29: 손이 이 속도(m/s)보다 빠르게 '순간이동'하면 손 추적이 튄 것으로 보고 무시")] public float glitchSpeed = 6f;
    [Tooltip("카트 출발 속도 범위(m/s) — 살짝 밀어도 멀리 가게 최소값을 둠")] public float pushSpeedMin = 3.6f, pushSpeedMax = 5.2f;   // 11/25 2차: 기본(약하게 밀어도) 약 5.9m, 세게 밀수록 멀리(최대 약 12m) — 손 속도 1.65m/s부터 늘어남   // 11/21: 2.0~3.6은 덜 나가서 — 살살 밀어도 시원하게
    [Tooltip("굴러가다 서는 감속(m/s²) — 작을수록 멀리 감 (2.0 → 출발 3m/s면 약 2.3m)")] public float pushFriction = 1.1f;   // 11/21: 1.4→1.1 (출발 3.2m/s면 약 4.7m)
    [Tooltip("손이 카트 겉면에서 이만큼(m) 안이면 닿은 것으로")] public float pushMargin = 0.07f;
    [Tooltip("플레이어(머리)가 카트에서 이 거리(m) 안이면 '미세요!' 표시")] public float hintDistance = 1.9f;
    [Tooltip("카트 높이(m) — 손이 닿는 범위")] public float cartHeight = 1.0f;
    [Tooltip("(11/21, 지금은 안 씀) 임산부가 불편해하기 시작하고 이만큼(초) 뒤에 '미세요!' 표시")] public float hintAfterAnnoyed = 1.5f;
    [Tooltip("12/03: 잡상인이 할아버지 쪽으로 돌아선 뒤 이만큼(초) 뒤에 '미세요!' 표시")] public float hintAfterTurn = 0.6f;
    float hintFromT = -1f;
    [Tooltip("11/26: 굴러가다 사람 다리에 부딪히면 속도를 이만큼 남기고(0.25면 거의 멈춤) 통로 가운데 쪽으로 비켜 계속 감")] [Range(0f, 1f)] public float bumpKeepSpeed = 0.7f;
    [Tooltip("11/26: 부딪힌 뒤 옆으로 비키는 속도(m/s)·시간(초)")] public float dodgeSpeed = 0.7f, dodgeSeconds = 0.45f;

    [Header("휘둘러 밀기 (11/23) — 카트 옆에서 손을 카트가 갈 방향(플레이어 기준 오른쪽→왼쪽)으로 휘두르면 밀림")]
    [Tooltip("켜면 휘두르기로도 밀림 (닿아서 미는 방식도 그대로 됨)")] public bool swipePush = true;
    [Tooltip("휘두르는 손이 카트 겉면에서 이 거리(m) 안이면 인정 — 허공에서 조금 떨어져 휘둘러도 되게")] public float swipeReach = 0.45f;
    [Tooltip("카트가 갈 방향으로의 손 속도(m/s) 이상이어야 휘두르기로 셈")] public float swipeMinSpeed = 1.1f;
    [Tooltip("그 속도로 이 거리(m) 이상 휘둘러야 밀림 — 손 떨림·살짝 움직임은 무시")] public float swipeMinDistance = 0.16f;
    [Tooltip("손 움직임 중 카트 방향 비율 (1 = 정확히 그 방향만) — 낮출수록 대충 휘둘러도 됨")] [Range(0f, 1f)] public float swipeAlign = 0.55f;
    [Tooltip("휘두르기 안내 화살표 길이(m)")] public float hintArrowLength = 0.42f;

    [Header("카트 뺏기 (예전 방식, pushMode 끄면)")]
    [Tooltip("손이 손잡이 이 거리(m) 안에서 주먹을 쥐면 잡음 — 11/16: 0.2→0.4 (잘 안 잡혀서)")] public float grabRadius = 0.4f;
    [Tooltip("플레이어(머리)가 카트 가운데에서 이 거리(m) 안일 때만 잡힘 — 멀리서 실수로 잡히지 않게")] public float grabReach = 1.1f;
    [Tooltip("손이 이 거리 밖으로 이 시간 이상 떨어지면 놓음")] public float releaseRadius = 0.4f, releaseSeconds = 0.8f;
    [Tooltip("플레이어 앞 카트 거리")] public float playerCartAhead = 0.7f;
    public float catchDistance = 0.95f;
    [Tooltip("쫓아올 때 플레이어(머리)에게 이 거리(m)보다 가까이 붙지 않음 — 등 뒤까지 바짝 따라잡지 않게")] public float keepFromPlayer = 1.3f;
    [Tooltip("카트가 이보다 멀면 뛰고, 가까우면 걸으며 속도를 줄임(m)")] public float runAbove = 2.2f;

    [Header("내린 뒤 (11/15)")]
    [Tooltip("승강장에서 걸어가는 거리(m) — 다 걸으면 사라짐. 문이 닫히면 그 전에라도 사라짐")] public float platformWalk = 10f;
    [Tooltip("승강장에서 객차 벽과 떨어져 걷는 위치(객차 기준 |x|, m)")] public float platformLaneX = 2.6f;
    [Tooltip("11/19: 내린 뒤 최소 이만큼(객차 기준 |x|, m)은 직진한 뒤 꺾음 — 길이 막혀 있으면 maxLaneX까지 더 바깥 줄을 찾음")] public float minLaneX = 3.6f;   // 11/19: 3.0으로도 벽을 뚫어서 3.6
    public float maxLaneX = 5.5f;

    [Header("손으로 쥐기 (11/15) — 손을 손잡이에 대고 주먹을 쥐면 잡힘, 손을 펴면 놓임")]
    [Tooltip("손가락 끝~손목 평균 거리(m)가 이보다 작으면 '쥠'")] public float gripCurl = 0.13f;   // 11/16: 0.11→0.13 (덜 꽉 쥐어도)
    [Tooltip("쥔 상태에서 이보다 커지면 '폄'")] public float gripOpen = 0.16f;   // 11/16: 0.13→0.16 (끌고 가다 저절로 놓이지 않게)
    [Tooltip("손을 편 뒤 이 시간(초)이 지나면 놓은 것으로")] public float letGoSeconds = 0.35f;

    [Header("카트 부딪힘 (11/15) — 다리를 뚫지 않고 막힘 + 부딪힌 사람 움찔")]
    [Tooltip("의자 앞 줄(객차 기준 x) — 빈 자리에도 카트가 의자 안으로 못 들어감. 사람 다리는 아래 뼈 기준으로 따로 막음")] public float kneeLineX = 0.85f;
    [Tooltip("다리 뼈(무릎·정강이·발) 둘레 반지름(m)")] public float legRadius = 0.09f;
    [Tooltip("서 있는 사람 몸(엉덩이) 반지름(m)")] public float standingRadius = 0.2f;
    public float cartHalfWidth = 0.24f, cartHalfLength = 0.31f;

    [Header("밀린 순간 소리 (11/21)")]
    [Tooltip("'어어' 크기 (선전 목소리와 같은 기준)")] [Range(0f, 1f)] public float startleVolume = 1f;
    [Tooltip("밀린 뒤 선전 목소리가 사라지는 데 걸리는 시간(초)")] public float voiceFadeSeconds = 2.2f;

    [Header("되찾은 뒤")]
    public float pantSeconds = 4f;
    public float lookAroundSeconds = 6f;

    [Header("소리")]
    public AudioClip voiceLoop, startleClip, coughClip, pantLoop, footstepLoop, runLoop, cartRollLoop, cartBumpClip;
    public AudioClip[] crowdLaughs;
    [Range(0f, 1f)] public float voiceVolume = 0.85f;   // 11/19: 0.7→0.85 + 파일 음질 보정(-13 LUFS, 또렷하게) → 가까이 약 -14.7 LUFS
    [Range(0f, 1f)] public float rollVolume = 0.4f;    // 11/15: 과자 소리가 묻혀서 0.9→0.4 (파일이 -16 LUFS로 큼 → 약 -24)

    public UnityEvent onCartStolen = new UnityEvent(), onCartReturned = new UnityEvent(), onLeft = new UnityEvent();

    // ───────── 내부
    Transform car, playerHead;
    class HandInfo { public Transform anchor; public OVRHand hand; public OVRSkeleton skel; public OVRInput.Controller ctrl; public bool known, grip; public Transform[] tips; public Transform wrist; public Vector3 prev, vel; public bool hasPrev; }
    readonly List<HandInfo> hands = new List<HandInfo>();
    HandInfo holder; float awayT; bool held;
    NpcReactor scriptedSpeaker, scriptedGrandpa, scriptedPregnant;
    float bumpSoundT;
    bool holderGrip;   // 잡을 때 '쥐기'로 잡았는지 (손 추적이 잠깐 끊겨도 방식이 바뀌지 않게)
    readonly List<(Transform t, float r, NpcReactor owner)> obstacles = new List<(Transform, float, NpcReactor)>();
    AudioSource voice, feet, roll, shout;
    float voiceFadeT = -1f;
    SubwayJourney journey;
    bool doorsOpen, cartParked; int step; float stateTime, logT0;
    Vector3 cartDir;
    bool poseLock, dirLock; Vector3 poseCenter, poseDir; float travelZ = 1f;
    HandIK ik; NearbyMood pregnantMood;
    Vector3 platformDir; float platformWalked, chaseSpeed;   // 카트가 향하는 방향 (통로 앞뒤로 맞춤)
    Vector3 cartVel, lastCartPos;
    bool testHold; Transform testHand;
    float dodgeT, dodgeDir, nextDodge, bumpYaw, lastHitX = float.NaN;
    float cartSpeed, annoyedT; Vector3 pushDir;   // 11/21: 밀려서 굴러가는 카트
    readonly Dictionary<NpcReactor, float> reactCool = new Dictionary<NpcReactor, float>();
    NpcReactor[] crowd;

    public bool Started { get; private set; }   // 11/25: Start가 돌았는지 (멈춘 장면 자세용)
    IEnumerator Start()
    {
        Started = true;
        car = transform.parent != null ? transform.parent : transform;
        var cam = Camera.main; if (cam != null) playerHead = cam.transform;
        foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (t.name == "LeftHandAnchor" || t.name == "RightHandAnchor")
            {
                bool left = t.name.StartsWith("Left");
                var h = new HandInfo { anchor = t, ctrl = left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch, hand = t.GetComponentInChildren<OVRHand>(true) };
                if (h.hand == null)   // 손 추적 오브젝트가 다른 곳에 있으면 이름으로
                    foreach (var oh in FindObjectsByType<OVRHand>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (oh.name.Contains(left ? "Left" : "Right") || oh.transform.parent != null && oh.transform.parent.name.Contains(left ? "Left" : "Right")) { h.hand = oh; break; }
                if (h.hand != null) h.skel = h.hand.GetComponent<OVRSkeleton>();
                hands.Add(h);
            }
        if (seller == null) seller = GetComponent<NpcReactor>();
        // 11/15: 지하철 소리에 묻혀서 — 가까이서는 크게(최소 거리↑), 멀어져도 덜 작아지게(공간감 85%), 우선순위↑
        // 11/15: 공간 음향 100% — 가까이 가면 크게, 멀어지면 작게 (예전 85%는 멀리서도 15%가 그대로 들려 과자 소리를 덮음)
        shout = MakeSource("Shout", seller != null && seller.Head != null ? seller.Head : transform, 2.0f, 12f); shout.priority = 30;   // 11/21: '어어'는 선전 목소리와 같은 크기 기준
        voice = MakeSource("Voice", seller != null && seller.Head != null ? seller.Head : transform, 2.0f, 12f);   // 11/15: 2m 안은 최대 크기 → 시작 위치(약 5m)에서도 들림, 가까이 가면 여전히 더 큼 voice.priority = 40;
        feet = MakeSource("Feet", transform, 1f, 8f);
        if (cart != null) { roll = MakeSource("Roll", cart, 1.0f, 8f); roll.priority = 60; }
        journey = FindFirstObjectByType<SubwayJourney>();
        if (journey != null)
        {
            journey.onDoorsOpen.AddListener(_ => StartCoroutine(DoorsOpenAfter(doorOpenWait)));   // 11/23: 문이 다 열린 뒤에 내림 (가까운 가운데 문이면 열리는 중에 문을 뚫고 나가던 문제)
            journey.onDoorsClose.AddListener(_ => { doorsOpen = false; if (CurrentState == State.PlatformWalk) Gone(); });   // 승강장이 다음 역에서 다시 쓰이므로 출발 전에 사라짐
        }
        // 11/25: 카트 크기에 맞춰 몸과 겹치지 않게
        float needAhead = cartHalfLength + bodyClear, needSide = cartHalfWidth + bodyClear - 0.02f;
        if (cartAhead < needAhead || grandpaCartSide < needSide)
        {
            Debug.Log($"[Seller] 카트 거리 자동 조정 — 앞 {cartAhead:F2}→{Mathf.Max(cartAhead, needAhead):F2}m, 할아버지 앞 옆 {grandpaCartSide:F2}→{Mathf.Max(grandpaCartSide, needSide):F2}m (카트 반길이 {cartHalfLength:F2}, 반폭 {cartHalfWidth:F2})");
            cartAhead = Mathf.Max(cartAhead, needAhead); grandpaCartSide = Mathf.Max(grandpaCartSide, needSide);
        }
        crowd = FindObjectsByType<NpcReactor>(FindObjectsSortMode.None);
        BuildObstacles();
        foreach (var r in crowd) if (r != null && r.name == "NPC_Phone_Speaker") scriptedSpeaker = r;
        if (sellTargets != null && sellTargets.Length > 0 && sellTargets[0] != null) scriptedGrandpa = sellTargets[0].GetComponent<NpcReactor>();
        if (sellTargets != null && sellTargets.Length > 1 && sellTargets[1] != null) scriptedPregnant = sellTargets[1].GetComponent<NpcReactor>();
        if (scriptedGrandpa != null) { var gm = scriptedGrandpa.GetComponent<NearbyMood>(); if (gm != null) gm.glanceAtTarget = false; }   // 반복해서 쳐다보지 않게 (정해진 두 번만)
        if (scriptedPregnant != null) { pregnantMood = scriptedPregnant.GetComponent<NearbyMood>(); if (pregnantMood != null) { pregnantMood.radius = pregnantRadius; pregnantMood.suppressed = true; } }   // 할아버지 앞 선전이 끝날 때까지는 평온
        if (sellTargets != null && sellTargets.Length > 0 && sellTargets[0] != null) { float tz = Local(sellTargets[0].position).z - Local(transform.position).z; travelZ = tz < 0f ? -1f : 1f; }
        // 손잡이 위 두 손 자리 + 팔 IK
        if (handsOnHandle && cartHandle != null)
        {
            ik = GetComponent<HandIK>(); if (ik == null) ik = gameObject.AddComponent<HandIK>();
            ik.mode = HandIK.Mode.Off;
            ik.gripL = new GameObject("GripL").transform; ik.gripL.SetParent(cartHandle, false); ik.gripL.localPosition = new Vector3(-gripGap * 0.5f, 0f, 0f);
            ik.gripR = new GameObject("GripR").transform; ik.gripR.SetParent(cartHandle, false); ik.gripR.localPosition = new Vector3(gripGap * 0.5f, 0f, 0f);
        }
        int nh = 0; foreach (var h in hands) if (h.hand != null) nh++;
        Debug.Log($"[Seller] 손 {hands.Count}개 · 손 추적(OVRHand) {nh}개 연결 — 손 추적이 없으면 컨트롤러 그립, 둘 다 없으면 '손 대기'로 잡음");
        yield return null;
        logT0 = Time.time;
        if (cart != null) lastCartPos = cart.position;
        cartDir = car.forward * travelZ;
        SetState(introSeconds > 0f ? State.Intro : State.Walking);
    }

    AudioSource MakeSource(string n, Transform parent, float min, float max)
    {
        var g = new GameObject(n); g.transform.SetParent(parent, false);
        var a = g.AddComponent<AudioSource>(); a.spatialBlend = 1f; a.minDistance = min; a.maxDistance = max; a.rolloffMode = AudioRolloffMode.Logarithmic; a.playOnAwake = false;
        return a;
    }
    void Loop(AudioSource a, AudioClip c, float vol)
    {
        if (a == null) return;
        if (c == null || vol <= 0f) { if (a.isPlaying) a.Stop(); return; }
        if (a.clip != c || !a.isPlaying) { a.clip = c; a.loop = true; a.Play(); }
        a.volume = vol;
    }

    [Tooltip("문 열림 신호 후 이 시간(초) 뒤에 내리기 시작 — 문이 다 열릴 때까지")] public float doorOpenWait = 1.4f;
    IEnumerator DoorsOpenAfter(float t) { yield return new WaitForSeconds(t); if (journey == null || journey.DoorsOpen || !journey.sceneDriven) doorsOpen = true; }

    void SetState(State s)
    {
        CurrentState = s; stateTime = 0f;
        Debug.Log($"[Seller] {Time.time - logT0:F1}초 → {s}  (위치 z={Local(transform.position).z:F2})");
        switch (s)
        {
            case State.Intro: Play("Talk"); break;
            case State.Walking: Play("Push"); poseLock = false; dirLock = step == 1;
                if (step == 1) { cartDir = ParkDir(Target(1)); if (pregnantMood != null) { pregnantMood.suppressed = false; pregnantMood.forced = true; } }   // 임산부 쪽으로 카트를 틀어서 밀기 시작 → 임산부 불편
                break;
            case State.Selling: Play("Talk"); if (step == 0) GrandpaGlance(); break;
            case State.SellLoop: Play("Talk"); if (!grandpaLookedAgain) { grandpaLookedAgain = true; GrandpaGlance(); } if (hintFromT < 0f) hintFromT = Time.time + hintAfterTurn; break;   // 12/03: 카트를 임산부 앞에 세우고 할아버지 쪽으로 돌아선 때부터 '미세요' 안내
            case State.WalkFree: Play("Walk"); break;
            case State.Stolen: cartParked = false; poseLock = false; dirLock = false; if (pregnantMood != null) { pregnantMood.forced = false; pregnantMood.suppressed = false; } Play("Talk"); if (seller != null) seller.Flinch(); if (shout != null && startleClip != null) shout.PlayOneShot(startleClip, startleVolume); voiceFadeT = 0f; StartCoroutine(StealReactions()); StartCoroutine(OthersLaugh()); onCartStolen.Invoke(); break;   // 11/21: 선전 목소리 위에 '어어' (크게), 선전은 뛰어가며 서서히 꺼짐
            case State.Chasing: Play("Run"); chaseSpeed = runSpeed; break;
            case State.PlatformWalk: Play("Push"); break;
            case State.Recover: Play("Pant"); cartParked = false; poseLock = false; dirLock = false; cartDir = Snap(cart.position - transform.position, cartDir); onCartReturned.Invoke(); if (!clapped) { clapped = true; StartCoroutine(Clap()); } break;   // 12/08 2차: 잡상인이 카트를 붙잡은 뒤 박수
            case State.LookAround: Play("LookAround"); break;
            case State.WaitDoor: Play("Talk"); break;
            case State.Leaving: Play("Push"); break;
        }
    }
    string curAnim;
    void Play(string st) { if (seller == null || st == curAnim) return; curAnim = st; seller.Play(st, 0.3f); }   // 같은 동작을 매 프레임 다시 걸지 않게

    bool PlayerHolding => held;

    // ───────── 11/21: 카트 밀기
    //  · 손(손 추적·컨트롤러 모두 Left/RightHandAnchor)이 카트 겉면에 pushMinSpeed 이상으로 닿으면 밀림
    //  · 방향: 손이 통로 방향으로 밀었으면 그쪽, 옆으로 밀었으면(맞은편에서 미는 경우) 잡상인 반대쪽 → 잡상인이 멀리 쫓아가게
    //  · 플레이어가 가까이 오면 카트의 가장 가까운 곳에 깜빡이는 원 + '미세요!'
    void UpdatePush(float dt, bool canPush)
    {
        bool near = false;
        foreach (var h in hands)
        {
            if (h.anchor == null || !h.anchor.gameObject.activeInHierarchy) { h.hasPrev = false; continue; }
            // 11/29: 손 추적이 불안정할 때(카트에 가려짐·시야 밖) 손 위치가 튀어서, 휘두르지 않아도 '빠르게 민 것'으로 잡히던 문제
            //  → 손 추적 신뢰도가 낮으면 무시 / 한 프레임에 비정상적으로 빨리(초속 6m 넘게) 움직이면 튄 것으로 보고 속도 0
            bool trusted = h.hand == null || h.hand.IsTracked;   // (휘두를 땐 신뢰도가 잠깐 낮아질 수 있어 추적 여부만 봄 — 튀는 건 아래에서 거름)
            if (!trusted) { h.hasPrev = false; h.vel = Vector3.zero; pushAcc.Remove(h); swipeDist.Remove(h); continue; }
            Vector3 p = h.anchor.position;
            if (h.hasPrev && dt > 1e-4f)
            {
                Vector3 raw = (p - h.prev) / dt;
                if (raw.magnitude > glitchSpeed) { h.vel = Vector3.zero; h.prev = p; pushAcc.Remove(h); swipeDist.Remove(h); continue; }
                h.vel = Vector3.Lerp(h.vel, raw, 0.5f);
            }
            h.prev = p; h.hasPrev = true;
            if (!canPush || cart == null) continue;
            Vector3 lp = cart.InverseTransformPoint(p);
            bool touch = Mathf.Abs(lp.x) < cartHalfWidth + pushMargin && Mathf.Abs(lp.z) < cartHalfLength + pushMargin && lp.y > -0.05f && lp.y < cartHeight + pushMargin;
            Vector3 toCenter = cart.position + car.up * cartHeight * 0.5f - p;
            // 11/29: 닿은 채로 카트 쪽으로 일정 거리(pushMinTravel) 이상 밀어야 밀림 (한 프레임 튐으로는 안 밀림)
            pushAcc.TryGetValue(h, out float acc);
            float into = Vector3.Dot(h.vel, toCenter.normalized);
            acc = touch && h.vel.magnitude > pushMinSpeed && into > 0f ? acc + into * dt : Mathf.Max(0f, acc - dt * 0.5f);
            pushAcc[h] = acc;
            if (acc >= pushMinTravel) { pushAcc[h] = 0f; Debug.Log($"[Seller] {Time.time - logT0:F1}초 손으로 밀기 인식 — {h.anchor.name}, 속도 {h.vel.magnitude:F2}m/s"); Push(h.vel); break; }
            if (swipePush && Swiped(h, lp, dt)) { Push(AwayDir() * Mathf.Max(h.vel.magnitude, swipeMinSpeed)); break; }
        }
        if (canPush && cart != null && playerHead != null) near = (Flat(playerHead.position) - Flat(cart.position)).sqrMagnitude < hintDistance * hintDistance;
        // 11/21: '미세요!'는 카트가 임산부 쪽으로 가서 임산부가 불편해하기 시작하고 잠깐(hintAfterAnnoyed초) 뒤부터 — 피해 상황을 먼저 보게
        bool annoyed = pregnantMood != null ? pregnantMood.IsNear : cartParked;
        annoyedT = annoyed ? annoyedT + dt : 0f;
        // 12/03: 잡상인이 카트를 임산부 앞에 세우고 할아버지 쪽으로 돌아선 뒤(hintAfterTurn초)부터 '미세요' 글자·화살표
        UpdatePushHint(near && hintFromT >= 0f && Time.time >= hintFromT && CurrentState != State.Stolen);
    }

    // 11/23: 카트가 굴러갈 방향(잡상인 반대쪽, 통로 방향) — 시작 자리에서 보면 오른쪽→왼쪽
    float AwaySign() { float a = Mathf.Sign(Local(cart.position).z - Local(transform.position).z); return a == 0f ? 1f : a; }
    Vector3 AwayDir() => car.forward * AwaySign();
    // 휘두르기: 카트 근처(swipeReach)에서 손이 카트 갈 방향으로 빠르게 일정 거리 이상 움직이면
    readonly Dictionary<HandInfo, float> swipeDist = new Dictionary<HandInfo, float>();
    readonly Dictionary<HandInfo, float> pushAcc = new Dictionary<HandInfo, float>();
    bool Swiped(HandInfo h, Vector3 lp, float dt)
    {
        float ox = Mathf.Max(0f, Mathf.Abs(lp.x) - cartHalfWidth), oz = Mathf.Max(0f, Mathf.Abs(lp.z) - cartHalfLength);
        bool nearCart = ox * ox + oz * oz < swipeReach * swipeReach && lp.y > -0.1f && lp.y < cartHeight + 0.45f;
        Vector3 v = h.vel; float sp = v.magnitude, along = Vector3.Dot(v, AwayDir());
        swipeDist.TryGetValue(h, out float d);
        if (nearCart && along > swipeMinSpeed && along > swipeAlign * sp) d += along * dt;
        else d = Mathf.Max(0f, d - dt * 1.5f);   // 잠깐 끊겨도 바로 0이 되지 않게
        swipeDist[h] = d;
        if (d < swipeMinDistance) return false;
        swipeDist[h] = 0f;
        Debug.Log($"[Seller] {Time.time - logT0:F1}초 휘두르기 인식 — {(h.anchor != null ? h.anchor.name : "손")}, 카트 방향 속도 {along:F2}m/s");
        return true;
    }

    /// v = 미는 손 속도 (Vector3.zero면 테스트: 잡상인 반대쪽으로 보통 세기)
    void Push(Vector3 v)
    {
        float sp = v.magnitude, vz = Vector3.Dot(v, car.forward);
        float away = AwaySign();
        float sign = sp > 0.01f && Mathf.Abs(vz) > 0.5f * sp ? Mathf.Sign(vz) : away;
        // 바로 앞의 잡상인 쪽으로 밀면(1.5m 안) 몸에 막히니 반대로
        if (sign != away && (Flat(transform.position) - Flat(cart.position)).magnitude < 1.5f) sign = away;
        pushDir = car.forward * sign;
        cartSpeed = sp > 0.01f ? Mathf.Clamp(sp * pushGain, pushSpeedMin, pushSpeedMax) : (pushSpeedMin + pushSpeedMax) * 0.5f;
        cartParked = false; poseLock = false; dirLock = false;
        UpdatePushHint(false);
        Debug.Log($"[Seller] {Time.time - logT0:F1}초 카트 밀림 — 손 속도 {sp:F2}m/s → 카트 {cartSpeed:F1}m/s, {(sign > 0 ? "+Z" : "-Z")} 방향 (멈출 때까지 약 {cartSpeed * cartSpeed / (2f * pushFriction):F1}m)");
        SetState(State.Stolen);
    }

    // '미세요!' 표시 — 11/23: 원 대신 카트가 갈 방향(오른쪽→왼쪽)으로 미끄러지며 깜빡이는 화살표 + 글자
    //  화살표가 카트 앞면(플레이어 쪽) 허리 높이를 가로질러 지나가서 '손을 이렇게 휘두르세요'를 보여 줌
    [Header("휘두르기 안내 화살표 (12/01 4차: 오른쪽 위 → 왼쪽 아래, 아래로 둥글게 처진 포물선, 끝으로 갈수록 굵게, 꺾쇠(<) 화살촉)")]
    [Tooltip("화살표 길이(m) — 카트 앞면을 가로지르는 폭")] public float swipeArcLength = 0.6f;
    [Tooltip("시작(오른쪽)을 가운데보다 이만큼(m) 위로")] public float swipeArcStartUp = 0.17f;
    [Tooltip("끝(왼쪽)을 가운데보다 이만큼(m) 아래로")] public float swipeArcEndDown = 0.12f;
    [Tooltip("가운데가 아래로 둥글게 처지는 정도(m) — 클수록 둥금")] public float swipeArcSag = 0.07f;
    [Tooltip("12/01: 글자를 화살표 가운데 위로 이만큼(m)")] public float hintTextAbove = 0.08f;
    [Tooltip("12/01: 글자를 화살표 기울기에 맞추는 정도 (0 = 수평, 1 = 화살표와 같은 기울기)")] [Range(0f, 1f)] public float hintTextTilt = 1f;
    [Tooltip("플레이어 쪽으로 살짝 휘는 정도(m) — 11/30엔 0.2라 아래로 크게 둥글어 보였음")] public float swipeArcToward = 0.04f;
    [Tooltip("선 끝 굵기(m) — 시작은 이것의 swipeArcStartWidth배")] public float swipeArcWidth = 0.032f;
    [Range(0.05f, 1f)] public float swipeArcStartWidth = 0.2f;
    [Tooltip("화살촉 길이(m)")] public float swipeArcTip = 0.09f;
    [Tooltip("화살촉 폭 ÷ 길이")] public float swipeArcTipWidth = 1.3f;
    ArcArrow swipeArc;
    Transform hintRoot; RectTransform hintArrows; UnityEngine.UI.Image[] hintChevrons; UnityEngine.UI.Text hintText;
    void UpdatePushHint(bool on)
    {
        if (SubwayScenes.HintsOff) on = false;   // 12/01: 해결 못 하고 씬이 끝나면 도착·블랙아웃 동안 글자·화살표가 남던 문제
        if (on && hintRoot == null) BuildPushHint();
        if (hintRoot == null) return;
        if (hintRoot.gameObject.activeSelf != on) hintRoot.gameObject.SetActive(on);
        if (!on && swipeArc != null) swipeArc.Hide();
        if (!on || cart == null || playerHead == null) return;
        Vector3 lh = cart.InverseTransformPoint(playerHead.position);
        Vector3 c = new Vector3(Mathf.Clamp(lh.x, -cartHalfWidth, cartHalfWidth), cartHeight * 0.75f, Mathf.Clamp(lh.z, -cartHalfLength, cartHalfLength));
        Vector3 w = cart.TransformPoint(c);
        Vector3 toHead = playerHead.position - w;
        hintRoot.position = w + toHead.normalized * 0.12f;
        hintRoot.rotation = Quaternion.LookRotation(hintRoot.position - playerHead.position, car.up);
        // 12/01: 꺾쇠(>>>) 대신 다른 행동 화살표처럼 포물선 화살표 — 카트 앞면을 플레이어 쪽으로 휘어 가로지르며
        //  오른쪽→왼쪽(카트가 갈 방향)으로 흐름 = '손을 이렇게 휘두르세요'
        if (hintArrows != null && hintArrows.gameObject.activeSelf) hintArrows.gameObject.SetActive(false);
        if (swipeArc == null) swipeArc = ArcArrow.Create("CartSwipeArc");
        swipeArc.width = swipeArcWidth; swipeArc.startWidth = swipeArcStartWidth; swipeArc.tipSize = swipeArcTip; swipeArc.tipWidth = swipeArcTipWidth;
        swipeArc.tipStyle = ArcArrow.TipStyle.Chevron;   // 11/23 꺾쇠(>>>)처럼 납작한 '<' 모양
        Vector3 dir = AwayDir();
        Vector3 toP = Vector3.ProjectOnPlane(playerHead.position - w, car.up); toP = toP.sqrMagnitude > 1e-4f ? toP.normalized : -car.right;
        Vector3 mid = w + toP * 0.1f;
        float half = swipeArcLength * 0.5f;
        // 12/01 4차: 오른쪽 위에서 출발해 아래로 둥글게 처지며 왼쪽 아래(카트가 갈 방향)로 — 손을 휘둘러 쓸어내리는 궤적
        Vector3 a = mid - dir * half + car.up * swipeArcStartUp, b = mid + dir * half - car.up * swipeArcEndDown;
        Vector3 bend = (a + b) * 0.5f - car.up * (swipeArcSag * 2f) + toP * swipeArcToward;   // 2차 곡선은 휘는 점 깊이의 절반만큼 처짐
        swipeArc.SetCurve(a, bend, b, true);
        // 12/01 4차: 글자를 화살표 바로 위 가운데에 (전엔 카트 위쪽에 따로 떠 있었음)
        Vector3 arcTop = (a + b) * 0.5f + car.up * (Mathf.Max(swipeArcStartUp, swipeArcEndDown) * 0.5f + hintTextAbove);
        hintRoot.position = arcTop + toP * 0.03f;
        // 12/01 5차: 글자를 화살표 기울기에 맞춰 기울임 — 화살표처럼 오른쪽이 높고 왼쪽이 낮게 (전엔 원근 때문에 반대로 기울어 보였음)
        Vector3 fwd = (hintRoot.position - playerHead.position).normalized;
        Vector3 rightAx = Vector3.ProjectOnPlane(a - b, fwd);   // 화면에서 본 '왼쪽 끝 → 오른쪽 끝(시작)' 방향
        Vector3 upAx = rightAx.sqrMagnitude > 1e-6f ? Vector3.Slerp(Vector3.ProjectOnPlane(car.up, fwd).normalized, Vector3.Cross(fwd, rightAx.normalized), hintTextTilt) : car.up;
        hintRoot.rotation = Quaternion.LookRotation(fwd, upAx);
        if (hintText != null) hintText.rectTransform.anchoredPosition = Vector2.zero;
        float k = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
        hintText.color = new Color(1f, 0.92f, 0.5f, 0.7f + 0.3f * k);
    }
    void BuildPushHint()
    {
        var go = new GameObject("CartPushHint", typeof(RectTransform)); hintRoot = go.transform;
        var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 50;
        var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(600f, 300f); go.transform.localScale = Vector3.one * 0.001f;   // 1단위 = 1mm
        // 꺾쇠(>) 그림을 코드로 만듦 — 오른쪽을 가리킴, 회전으로 방향 맞춤
        int n = 128; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        Vector2 tip = new Vector2(0.78f, 0.5f), up = new Vector2(0.3f, 0.92f), dn = new Vector2(0.3f, 0.08f);
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            var q = new Vector2((x + 0.5f) / n, (y + 0.5f) / n);
            float d = Mathf.Min(SegDist(q, up, tip), SegDist(q, dn, tip));
            float a = Mathf.Clamp01((0.085f - d) * 60f);
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        var spr = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        var arr = new GameObject("Arrows", typeof(RectTransform)); arr.transform.SetParent(go.transform, false);
        hintArrows = (RectTransform)arr.transform; hintArrows.sizeDelta = new Vector2(hintArrowLength * 1000f, 120f);
        hintChevrons = new UnityEngine.UI.Image[3];
        float len = hintArrowLength * 1000f, sz = Mathf.Min(130f, len / 2.6f);
        for (int i = 0; i < 3; i++)
        {
            var cg = new GameObject("Chevron" + i, typeof(RectTransform)); cg.transform.SetParent(arr.transform, false);
            var crt = (RectTransform)cg.transform; crt.sizeDelta = new Vector2(sz, sz);
            crt.anchoredPosition = new Vector2(Mathf.Lerp(-len * 0.5f + sz * 0.5f, len * 0.5f - sz * 0.5f, i / 2f), 0f);
            hintChevrons[i] = cg.AddComponent<UnityEngine.UI.Image>(); hintChevrons[i].sprite = spr; hintChevrons[i].raycastTarget = false;
        }
        var tg = new GameObject("Text", typeof(RectTransform)); tg.transform.SetParent(go.transform, false);
        var trt = (RectTransform)tg.transform; trt.sizeDelta = new Vector2(400f, 70f); trt.anchoredPosition = new Vector2(0f, 115f);
        hintText = tg.AddComponent<UnityEngine.UI.Text>();
        var sc = FindFirstObjectByType<SubwayScenes>();
        hintText.font = sc != null && sc.titleFont != null ? sc.titleFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        hintText.text = SubwayTexts.SellerPush; hintText.fontSize = 56; hintText.alignment = TextAnchor.MiddleCenter;
        hintText.horizontalOverflow = HorizontalWrapMode.Overflow;
        // 12/01 3차: 봉·카트·사람에 가려지지 않게 맨 앞에 그림 (코골이 안내 글자와 같은 방식)
        var tm = UiOnTop.Make(3960);
        hintText.material = tm;
        var ol = tg.AddComponent<UnityEngine.UI.Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.8f); ol.effectDistance = new Vector2(2f, -2f);
        go.SetActive(false);
    }
    static float SegDist(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return (p - (a + ab * t)).magnitude;
    }
    void OnDisable() { if (hintRoot != null) hintRoot.gameObject.SetActive(false); if (swipeArc != null) swipeArc.Hide(); }

    // ───────── 손으로 쥐기 / 놓기
    //  · 손 추적: 손가락을 말아 쥐면(손가락 끝~손목 거리) 또는 꼬집기(pinch) 세게 → 쥠
    //  · 컨트롤러: 그립·트리거 버튼
    //  · 둘 다 알 수 없으면(에디터 등): 예전처럼 손을 대면 잡고, 손을 떼면 놓음
    // 11/16: 잡기 쉽게 — 카트 가까이(머리 1.1m 안) + 손이 손잡이 0.4m 안에서 주먹을 쥐면 바로 손에 붙음
    //  · 쥐는 중 손 추적이 잠깐 끊기면(손이 가려짐) 놓지 않고 그대로 — 손을 '보이게' 편 상태가 0.35초 이어져야 놓음
    void UpdateHold(float dt, bool canGrab)
    {
        foreach (var h in hands) h.grip = Gripping(h, out h.known);
        if (testHold) { held = true; return; }
        if (holder != null)
        {
            bool keep = true;
            if (holderGrip)
            {
                bool visibleOpen = holder.known && !holder.grip;   // 추적이 끊긴 동안(known=false)은 계속 쥔 것으로
                if (visibleOpen) awayT += dt; else awayT = 0f;
                keep = awayT < letGoSeconds;
            }
            else
            {
                bool near = cartHandle != null && (holder.anchor.position - cartHandle.position).sqrMagnitude < releaseRadius * releaseRadius;
                if (near) awayT = 0f; else awayT += dt; keep = awayT < releaseSeconds;
            }
            if (!keep || !holder.anchor.gameObject.activeInHierarchy) { holder = null; Debug.Log($"[Seller] {Time.time - logT0:F1}초 카트 놓음"); }
        }
        bool hint = false;
        if (holder == null && canGrab && cartHandle != null && cart != null)
        {
            bool close = playerHead == null || (Flat(playerHead.position) - Flat(cart.position)).sqrMagnitude < grabReach * grabReach;
            if (close) foreach (var h in hands) if (h.anchor != null && h.anchor.gameObject.activeInHierarchy && (h.anchor.position - cartHandle.position).sqrMagnitude < grabRadius * grabRadius) hint = true;
            if (close)
                foreach (var h in hands)
                {
                    if (h.anchor == null || !h.anchor.gameObject.activeInHierarchy) continue;
                    if ((h.anchor.position - cartHandle.position).sqrMagnitude > grabRadius * grabRadius) continue;
                    if (h.known && !h.grip) continue;
                    holder = h; holderGrip = h.known; awayT = 0f;
                    Debug.Log($"[Seller] {Time.time - logT0:F1}초 카트 잡음 ({(h.known ? "쥐기" : "손 대기")}, {h.anchor.name})");
                    break;
                }
        }
        held = holder != null;
        HandleHint(hint && !held);
    }
    // 11/16: 손이 잡을 수 있는 거리에 들어오면 손잡이가 노랗게 — '여기서 쥐면 잡힌다' 표시
    Renderer handleRend; MaterialPropertyBlock hintMpb; bool hintOn, hintInit;
    void HandleHint(bool on)
    {
        if (!hintInit)
        {
            hintInit = true;
            foreach (var r in cart != null ? cart.GetComponentsInChildren<Renderer>(true) : new Renderer[0]) if (r.name == "HandleBar") handleRend = r;
            hintMpb = new MaterialPropertyBlock();
        }
        if (handleRend == null || on == hintOn) return;
        hintOn = on;
        if (on) { hintMpb.SetColor("_BaseColor", new Color(1f, 0.85f, 0.2f)); handleRend.SetPropertyBlock(hintMpb); }
        else handleRend.SetPropertyBlock(null);
    }
    bool Gripping(HandInfo h, out bool known)
    {
        known = false; bool g = false;
        if (OVRInput.IsControllerConnected(h.ctrl))
        {
            known = true;
            if (OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, h.ctrl) > 0.4f || OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, h.ctrl) > 0.4f) g = true;
        }
        if (h.hand != null && h.hand.IsTracked && h.hand.IsDataHighConfidence)   // 11/16: 신뢰도 낮은(가려진) 손은 판정 안 함
        {
            known = true;
            if (h.hand.GetFingerPinchStrength(OVRHand.HandFinger.Index) > 0.6f || h.hand.GetFingerPinchStrength(OVRHand.HandFinger.Middle) > 0.6f) g = true;
            float c = Curl(h);
            if (c > 0f && c < (h.grip ? gripOpen : gripCurl)) g = true;
        }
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

    // ───────── 11/21: 씬 진행(SubwayScenes)용 — 카트를 빼앗긴 뒤 되찾으러 오면(헐떡임부터) 해결
    //  (카트 밀기 방식으로 바꿀 때 이 조건만 맞추면 됨)
    public bool Solved => pushMode ? CurrentState >= State.Stolen : CurrentState >= State.Recover;   // 밀기 방식: 밀어 보낸 순간 해결 (쫓아가는 건 반응 연출)
    public float Progress => Solved ? 1f : (CurrentState == State.Stolen || CurrentState == State.Chasing ? 0.5f : 0f);
    /// 잡상인·카트는 자기 씬 전엔 객차에 없음 → 씬 시작 때 켜지며 연결문 앞에서 선전 시작
    public void SetSceneActive(bool active)
    {
        if (active) { gameObject.SetActive(true); if (cart != null) cart.gameObject.SetActive(true); }
        else if (!Solved) { if (cart != null) cart.gameObject.SetActive(false); gameObject.SetActive(false); }
    }
    /// 12/01: 해결 못 한 채 씬 2가 끝남 → 해결했을 때처럼 잡상인·카트는 내린 것으로, 임산부는 평온한 자세로
    public void Settle()
    {
        if (Solved) return;
        SkipToGone();
        if (pregnantMood == null && scriptedPregnant != null) pregnantMood = scriptedPregnant.GetComponent<NearbyMood>();
        if (pregnantMood != null) { pregnantMood.suppressed = false; pregnantMood.SnapCalm(); }   // 불편(forced)을 풀고 바로 평온
        if (scriptedPregnant != null) scriptedPregnant.idleGlance = null;
        Debug.Log("[Seller] (해결 못 함) 정리 — 잡상인·카트 내림, 임산부 평온");
    }
    public void ForceSolve()
    {
        if (Solved || CurrentState == State.Gone) return;
        if (pushMode && cart != null) { Push(Vector3.zero); return; }
        testHold = false; holder = null; held = false; SetState(State.Recover);
    }

    void Update()
    {
        if (CurrentState == State.Gone) return;
        stateTime += Time.deltaTime;
        float dt = Time.deltaTime;

        // 카트 뺏기 판정 (잡상인이 카트를 밀고 있을 때만)
        bool sellerOwnsCart = CurrentState == State.Intro || CurrentState == State.Walking || CurrentState == State.Selling || CurrentState == State.WalkFree || CurrentState == State.SellLoop || CurrentState == State.WaitDoor;
        bool hintTime = hintFromT >= 0f && Time.time >= hintFromT;   // 12/05: '손을 휘둘러 미세요!' 안내가 뜰 수 있는 때(할아버지 쪽으로 돌아서고 0.6초 뒤)부터만 밀림
        if (pushMode) { held = false; UpdatePush(dt, sellerOwnsCart && hintTime); }
        else
        {
            UpdateHold(dt, sellerOwnsCart || CurrentState == State.Stolen || CurrentState == State.Chasing);   // 놓친 카트를 잡상인이 오기 전에 다시 잡을 수도 있음
            if (sellerOwnsCart && PlayerHolding) SetState(State.Stolen);
        }

        switch (CurrentState)
        {
            case State.Intro:   // 연결문 앞 제자리에서 선전
                CartInFront();
                if (stateTime > introSeconds) SetState(State.Walking);
                break;
            case State.Walking:   // step 0: 할아버지 앞까지 / step 1: 카트를 임산부 코앞까지 (카트를 밀고)
            {
                if (sellTargets == null || sellTargets.Length == 0) { SetState(State.SellLoop); break; }
                var mob = Target(step);
                Vector3 goal = step == 0 ? PushPoint(mob) : ParkSellerPoint(mob);
                if (MoveTo(goal, walkSpeed, dt)) SetState(State.Selling);
                CartInFront(); break;
            }
            case State.Selling:
                if (step == 0) { FaceToward(Target(0).position); if (!poseLock) GrandpaPose(); }   // 할아버지 쪽으로 몸을 돌리고, 카트는 옆으로 돌려 세움
                else FaceClamped(Target(1).position, 35f);   // 임산부 쪽은 카트 뒤에서 살짝만 (손잡이를 뚫지 않게)
                if (!cartParked) CartInFront();
                if (stateTime > (step == 1 ? sellSeconds * 0.7f : sellSeconds))
                {
                    if (step == 0 && sellTargets.Length > 1) { step = 1; SetState(State.Walking); }
                    else { cartParked = true; SetState(State.WalkFree); }   // 카트는 임산부 앞에 두고
                }
                break;
            case State.WalkFree:   // 빈손으로 할아버지 앞에 돌아감
                if (MoveTo(SellPoint(Target(0)), walkSpeed, dt)) SetState(State.SellLoop);
                break;
            case State.SellLoop:   // 할아버지 앞에서 계속 선전
                FaceToward(Target(0).position);
                break;
            case State.Stolen:
                if (stateTime > 0.7f) SetState(State.Chasing);
                break;
            case State.Chasing:
            {
                Vector3 toCart = Flat(cart.position) - Flat(transform.position);
                float d = toCart.magnitude;
                if (!held && d < catchDistance && cartSpeed < 0.15f) { cartSpeed = 0f; SetState(State.Recover); break; }   // 11/21: 굴러가는 중엔 못 잡음
                // 11/15: 멀면 뛰고 → 가까워지면 걸으며 속도를 줄이고 → 플레이어가 아직 쥐고 있으면 1.3m 떨어져 '돌려줘요' (Call)
                float dp = playerHead != null && !testHold ? (Flat(playerHead.position) - Flat(transform.position)).magnitude : 99f;
                bool stop = held ? (dp < keepFromPlayer || d < catchDistance * 0.85f) : d < catchDistance * 0.85f;
                float want = stop ? 0f : (pushMode || d > runAbove) ? runSpeed : walkSpeed * 1.3f;   // 11/21 밀기 방식: 거리와 상관없이 끝까지 급하게 뜀
                chaseSpeed = Mathf.MoveTowards(chaseSpeed, want, dt * (pushMode && stop ? 6f : 3.5f));   // 급정거 없이 서서히 (밀기 방식은 카트 앞에서 짧게 멈춤)
                Vector3 goal = Flat(cart.position) - toCart.normalized * (catchDistance * 0.8f);
                if (chaseSpeed > 0.05f) MoveTo(goal, chaseSpeed, dt); else FaceToward(cart.position);
                Play(pushMode ? (chaseSpeed > 0.3f ? "Run" : "Pant") : chaseSpeed > walkSpeed * 1.6f ? "Run" : chaseSpeed > 0.15f ? "Walk" : "Call");
                break;
            }
            case State.Recover:
                CartInFront();
                KeepGiggling();
                if (stateTime > pantSeconds) { SetState(State.LookAround); MobsLaugh(); }
                break;
            case State.LookAround:
                CartInFront();
                KeepGiggling();
                if (seller != null && Mathf.Repeat(stateTime, 2f) < dt) seller.LookAt(NearestMobHead(), 1.6f);
                if (stateTime > lookAroundSeconds) { if (seller != null) seller.Say(coughClip, 1f); SetState(State.WaitDoor); }
                break;
            case State.WaitDoor:
                CartInFront();
                if (doorsOpen) SetState(State.Leaving);
                break;
            case State.PlatformWalk: PlatformWalkUpdate(dt); break;
            case State.Leaving:
            {
                Vector3 door = NearestDoor();
                Vector3 inside = door; Vector3 l = Local(door); l.x = Mathf.Sign(l.x) * 0.2f; inside = World(l);
                Vector3 outside = World(new Vector3(Mathf.Sign(l.x) * 2.2f, 0f, l.z));
                if (stateTime < 30f)
                {
                    bool atInside = (Flat(transform.position) - Flat(inside)).magnitude < 0.15f || Mathf.Abs(Local(transform.position).x) > 0.25f;
                    if (!atInside) MoveTo(inside, walkSpeed, dt, false);
                    else if (MoveTo(outside, walkSpeed, dt, false)) { StartPlatformWalk(l.z); break; }
                }
                CartInFront();
                if (!doorsOpen && Mathf.Abs(Local(transform.position).x) < 0.9f) SetState(State.WaitDoor);   // 문이 닫혀 버리면 다음 역까지 기다림
                break;
            }
        }

        // 11/21: 밀린 카트 — 통로를 따라 굴러가다 서서히 멈춤, 사람·의자에 부딪히면 멈춤(쿵 + 움찔)
        if (cart != null && cartSpeed > 0f)
        {
            Vector3 want = cart.position + pushDir * cartSpeed * dt;
            if (dodgeT > 0f) { dodgeT -= dt; want += car.right * dodgeDir * dodgeSpeed * dt; }   // 11/26: 부딪힌 뒤 옆으로 비킴
            Quaternion rot = Quaternion.Slerp(cart.rotation, Quaternion.LookRotation(Snap(cart.forward, pushDir), car.up), 1f - Mathf.Exp(-dt * 3f));
            if (bumpYaw != 0f) { rot = rot * Quaternion.Euler(0f, bumpYaw, 0f); bumpYaw = Mathf.MoveTowards(bumpYaw, 0f, dt * 25f); }   // 부딪힌 쪽으로 살짝 틀어졌다 돌아옴
            lastHitX = float.NaN;
            Vector3 got = Block(want, rot);
            float moved = Vector3.Dot(got - cart.position, pushDir);
            cart.position = got; cart.rotation = rot;
            if (moved < cartSpeed * dt * 0.4f)
            {
                // 11/26: 사람 다리에 걸리면 — 예전엔 속도 25%만 남아 그 자리에 멈춤 → 쿵 하고 통로 가운데 쪽으로 비켜서 계속 굴러감
                if (!float.IsNaN(lastHitX) && Time.time > nextDodge)
                {
                    float cx = Local(cart.position).x;
                    dodgeDir = Mathf.Abs(lastHitX - cx) > 0.02f ? -Mathf.Sign(lastHitX - cx) : -Mathf.Sign(cx);   // 다리 반대쪽(=통로 가운데 쪽)으로
                    if (dodgeDir == 0f) dodgeDir = 1f;
                    dodgeT = dodgeSeconds; nextDodge = Time.time + 0.35f;
                    bumpYaw = 8f * dodgeDir * Mathf.Sign(Vector3.Dot(pushDir, car.forward));
                    cartSpeed *= bumpKeepSpeed;
                    Debug.Log($"[Seller] 카트가 다리에 부딪힘 → {(dodgeDir > 0 ? "+X" : "-X")} 쪽으로 비켜 계속 (속도 {cartSpeed:F1}m/s)");
                }
                else if (dodgeT <= 0f) cartSpeed *= 0.25f;   // 의자 줄·통로 끝 등 비킬 수 없는 곳: 예전처럼 멈춤
            }
            cartSpeed = Mathf.MoveTowards(cartSpeed, 0f, pushFriction * dt);
            if (cartSpeed < 0.05f) cartSpeed = 0f;
            CartPassReactions();
        }

        // 플레이어가 잡은 카트: 플레이어 앞을 따라다님
        //  · 손으로 쥔 경우: 손잡이가 쥔 손을 따라옴 (방향은 머리→손 쪽)
        //  · 손 대기만 알 수 있는 경우(에디터): 예전처럼 머리 앞 0.7m
        //  · 무릎 줄·서 있는 사람·잡상인은 뚫지 않고 막힘 → 부딪힌 사람 움찔·쳐다봄 + 쿵 소리
        if (cart != null && held && (CurrentState == State.Stolen || CurrentState == State.Chasing))
        {
            Vector3 want = cart.position, f = cart.forward; float k = 6f;
            if (testHold) { var th = TestHand(); f = Vector3.ProjectOnPlane(th.forward, car.up).normalized; want = Flat(th.position) + f * playerCartAhead; }
            else if (holder != null && holderGrip && !holder.known) { want = cart.position; f = cart.forward; }   // 손이 잠깐 가려지면 카트는 그 자리에
            else if (holder != null && holderGrip && playerHead != null)
            {
                Vector3 hp = Flat(holder.anchor.position);
                f = hp - Flat(playerHead.position);
                if (f.sqrMagnitude < 0.15f * 0.15f) f = Vector3.ProjectOnPlane(playerHead.forward, car.up);
                f.Normalize();
                float handleBack = cartHandle != null ? -cartHandle.localPosition.z : 0.38f;
                want = hp + f * handleBack; k = 20f;   // 11/16: 손에 바로 붙게
            }
            else if (playerHead != null)
            {
                f = Vector3.ProjectOnPlane(playerHead.forward, car.up); if (f.sqrMagnitude < 1e-4f) f = car.forward; f.Normalize();
                want = Flat(playerHead.position) + f * playerCartAhead;
            }
            Quaternion rot = Quaternion.Slerp(cart.rotation, Quaternion.LookRotation(f, car.up), 1f - Mathf.Exp(-dt * k));
            Vector3 pos = Vector3.Lerp(cart.position, want, 1f - Mathf.Exp(-dt * k));
            cart.rotation = rot;
            cart.position = Block(pos, rot);
            CartPassReactions();
        }

        // 손잡이에 손 (밀고 갈 때·헐떡일 때)
        if (ik != null)
        {
            bool onHandle = CurrentState == State.Walking || CurrentState == State.Leaving || CurrentState == State.PlatformWalk || CurrentState == State.Recover;
            ik.SetMode(onHandle ? HandIK.Mode.Grip : HandIK.Mode.Off);
        }

        // 소리
        if (cart != null)
        {
            cartVel = (cart.position - lastCartPos) / Mathf.Max(dt, 1e-4f); lastCartPos = cart.position;
            Loop(roll, cartRollLoop, Mathf.Clamp01(cartVel.magnitude / 0.6f) * rollVolume);   // 11/15: 천천히 밀어도 잘 들리게
        }
        bool talking = CurrentState == State.Intro || CurrentState == State.Selling || CurrentState == State.SellLoop || CurrentState == State.Walking || CurrentState == State.WalkFree;   // 11/21: 카트를 밀고 다닐 때도 계속 선전
        float vv = talking ? voiceVolume : 0f;
        if (voiceFadeT >= 0f && (CurrentState == State.Stolen || CurrentState == State.Chasing))   // 밀린 뒤: 선전이 이어지다 뛰어가며 서서히 사라짐
        { voiceFadeT += dt; vv = voiceVolume * (1f - Mathf.SmoothStep(0f, 1f, voiceFadeT / voiceFadeSeconds)); }
        Loop(voice, voiceLoop, vv);
        bool running = CurrentState == State.Chasing && curAnim == "Run";
        bool walking = CurrentState == State.Walking || CurrentState == State.WalkFree || CurrentState == State.Leaving || CurrentState == State.PlatformWalk || (CurrentState == State.Chasing && curAnim == "Walk");
        if (CurrentState == State.Recover) Loop(feet, pantLoop, 0.9f);
        else Loop(feet, running ? runLoop : walking && moving ? footstepLoop : null, 0.7f);
        moving = false;
    }
    bool moving;

    // ───────── 이동
    bool MoveTo(Vector3 goal, float speed, float dt, bool clamp = true)
    {
        goal = clamp ? Clamp(Flat(goal)) : Flat(goal);
        Vector3 p = Flat(transform.position);
        Vector3 d = goal - p;
        float dist = d.magnitude;
        if (dist < 0.05f) return true;
        Vector3 stepV = d / dist * Mathf.Min(dist, speed * dt);
        transform.position += stepV; moving = true;
        if (CurrentState == State.Leaving) cartDir = d / dist; else if (!dirLock) cartDir = Snap(d, cartDir);   // 카트는 통로 방향으로 똑바로
        FaceToward(transform.position + d);
        return false;
    }
    void FaceToward(Vector3 p)
    {
        Vector3 d = Vector3.ProjectOnPlane(p - transform.position, car.up);
        if (d.sqrMagnitude < 1e-4f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d, car.up), 1f - Mathf.Exp(-Time.deltaTime * 6f));
    }
    // 카트는 잡상인이 바라보는 쪽이 아니라 '통로 방향'으로 앞에 (11/15: 할아버지 쪽으로 몸을 돌리면 카트가 옆 사람을 뚫던 문제)
    void CartInFront()
    {
        if (cart == null) return;
        Vector3 want = poseLock ? poseCenter : Flat(transform.position) + cartDir * cartAhead;
        Vector3 dir = poseLock ? poseDir : cartDir;
        float k = poseLock ? 3f : 8f;   // 옆으로 돌려 세울 땐 천천히
        cart.position = Vector3.Lerp(cart.position, want, 1f - Mathf.Exp(-Time.deltaTime * k));
        cart.rotation = Quaternion.Slerp(cart.rotation, Quaternion.LookRotation(dir, car.up), 1f - Mathf.Exp(-Time.deltaTime * k));
    }
    // 할아버지 앞: 카트 앞이 맞은편 의자 쪽을 보게 옆으로 돌려, 잡상인 앞쪽 옆에 세움
    void GrandpaPose()
    {
        var g = Target(0); float gs = Mathf.Sign(Local(g.position).x); if (gs == 0f) gs = -1f;
        Vector3 me = Local(transform.position);
        poseCenter = World(new Vector3(-gs * grandpaCartX, 0f, me.z + travelZ * grandpaCartSide));
        poseDir = car.right * -gs;
        poseLock = true;
    }
    // 임산부 쪽: 통로 방향에서 임산부 자리 쪽으로 parkAngle만큼 튼 방향
    Vector3 ParkDir(Transform mob)
    {
        float ps = Mathf.Sign(Local(mob.position).x); if (ps == 0f) ps = 1f;
        float a = parkAngle * Mathf.Deg2Rad;
        return (car.forward * travelZ * Mathf.Cos(a) + car.right * ps * Mathf.Sin(a)).normalized;
    }
    // 바라보는 방향을 카트 방향에서 maxAngle 이내로
    void FaceClamped(Vector3 p, float maxAngle)
    {
        Vector3 d = Vector3.ProjectOnPlane(p - transform.position, car.up);
        if (d.sqrMagnitude < 1e-4f) return;
        float ang = Vector3.SignedAngle(cartDir, d, car.up);
        FaceToward(transform.position + Quaternion.AngleAxis(Mathf.Clamp(ang, -maxAngle, maxAngle), car.up) * cartDir);
    }
    Vector3 Snap(Vector3 d, Vector3 fallback)
    {
        float z = Vector3.Dot(d, car.forward);
        return Mathf.Abs(z) > 0.05f ? car.forward * Mathf.Sign(z) : fallback;
    }
    Transform Target(int i) => sellTargets[Mathf.Clamp(i, 0, sellTargets.Length - 1)];
    // 임산부: 카트 가운데가 임산부 무릎 앞(통로 쪽 parkX)에 오도록, 잡상인은 그 뒤
    Vector3 ParkSellerPoint(Transform mob)
    {
        Vector3 l = Local(mob.position);
        Vector3 center = World(new Vector3(Mathf.Sign(l.x) * parkX, 0f, l.z - travelZ * parkBack));
        return center - ParkDir(mob) * cartAhead;   // 카트 가운데가 임산부 앞, 잡상인은 틀어진 카트 손잡이 뒤
    }
    // 카트를 민 채로 사람 앞에 설 때: 통로 가운데 줄에서 그 사람과 같은 z (카트는 통로를 따라 똑바로 앞에)
    Vector3 PushPoint(Transform mob)
    {
        if (mob == null) return transform.position;
        return World(new Vector3(pushLaneX, 0f, Local(mob.position).z));
    }
    Vector3 SellPoint(Transform mob)
    {
        if (mob == null) return transform.position;
        Vector3 l = Local(mob.position);
        return World(new Vector3(Mathf.Sign(l.x) * sellOffsetX, 0f, l.z));
    }

    // 객차 기준 좌표 (바닥 높이 = 잡상인 현재 높이)
    Vector3 Local(Vector3 w) => car.InverseTransformPoint(w);
    Vector3 World(Vector3 l) { l.y = Local(transform.position).y; return car.TransformPoint(l); }
    Vector3 Flat(Vector3 w) { var l = Local(w); l.y = Local(transform.position).y; return car.TransformPoint(l); }
    Vector3 Clamp(Vector3 w)
    {
        var l = Local(w);
        l.x = Mathf.Clamp(l.x, -aisleHalfWidth, aisleHalfWidth); l.z = Mathf.Clamp(l.z, -aisleHalfLength, aisleHalfLength);
        l.y = Local(transform.position).y; return car.TransformPoint(l);
    }

    Vector3 NearestDoor()
    {
        var dir = FindFirstObjectByType<SubwaySoundDirector>();
        Vector3 best = World(new Vector3(-1f, 0f, Local(transform.position).z)); float bd = float.MaxValue;
        if (dir != null && dir.doorSources != null)
            foreach (var s in dir.doorSources)
            {
                if (s == null) continue;
                float d = (Flat(s.transform.position) - Flat(transform.position)).sqrMagnitude;
                if (d < bd) { bd = d; best = s.transform.position; }
            }
        return best;
    }

    Transform NearestMobHead()
    {
        Transform best = playerHead; float bd = 9f;
        if (crowd != null)
            foreach (var r in crowd)
            {
                if (r == null || r == seller || r.Head == null) continue;
                float d = (r.transform.position - transform.position).sqrMagnitude;
                if (d < bd && Random.value < 0.7f) { bd = d; best = r.Head; }
            }
        return best;
    }

    // 11/16: 카트가 사람 다리를 뚫지 않게 — 실제 다리 뼈(무릎·정강이·발목·발끝) 위치를 매 프레임 읽어서 막음
    //  (11/15의 '무릎 줄 0.55m' 추정은 실제 다리가 더 안쪽까지 나와 있어 뚫렸음)
    //  · 서 있는 사람·잡상인은 엉덩이 둘레도 막음 · 의자 앞 줄(kneeLineX)은 빈 자리용
    //  · 3cm 넘게 밀려나면 '부딪힘' → 쿵 소리, 그 사람 움찔·카트 쳐다봄 (사람마다 3초에 한 번)
    void BuildObstacles()
    {
        obstacles.Clear();
        if (crowd == null) return;
        foreach (var r in crowd)
        {
            if (r == null) continue;
            void Add(Transform t, float rad) { if (t != null) obstacles.Add((t, rad, r)); }
            Add(r.Bone(HumanBodyBones.LeftLowerLeg, "shin.L", "mixamorig:LeftLeg"), legRadius);
            Add(r.Bone(HumanBodyBones.RightLowerLeg, "shin.R", "mixamorig:RightLeg"), legRadius);
            Add(r.Bone(HumanBodyBones.LeftFoot, "foot.L", "mixamorig:LeftFoot"), legRadius);
            Add(r.Bone(HumanBodyBones.RightFoot, "foot.R", "mixamorig:RightFoot"), legRadius);
            Add(r.Bone(HumanBodyBones.LeftToes, "toe.L", "mixamorig:LeftToeBase"), legRadius * 0.8f);
            Add(r.Bone(HumanBodyBones.RightToes, "toe.R", "mixamorig:RightToeBase"), legRadius * 0.8f);
            if (Mathf.Abs(car.InverseTransformPoint(r.transform.position).x) < 0.6f)   // 통로에 서 있는 사람(잡상인 포함): 몸통
                Add(r.Bone(HumanBodyBones.Hips, "spine", "mixamorig:Hips"), standingRadius);
        }
        Debug.Log($"[Seller] 카트 장애물(다리·몸) {obstacles.Count}곳");
    }
    Vector3 Block(Vector3 want, Quaternion rot)
    {
        var l = Local(want); float y = Local(transform.position).y;
        Vector3 fw = Quaternion.Inverse(car.rotation) * (rot * Vector3.forward); fw.y = 0f; fw.Normalize();
        Vector2 F = new Vector2(fw.x, fw.z), Rt = new Vector2(fw.z, -fw.x);   // 카트 앞·오른쪽 (객차 기준 x,z)
        float halfX = Mathf.Abs(fw.x) * cartHalfLength + Mathf.Abs(fw.z) * cartHalfWidth;
        float lim = Mathf.Max(0.02f, kneeLineX - halfX);
        NpcReactor hit = null; float push = 0f;
        Vector2 c = new Vector2(l.x, l.z);
        for (int iter = 0; iter < 3; iter++)
        {
            foreach (var o in obstacles)
            {
                if (o.t == null || !o.t.gameObject.activeInHierarchy) continue;
                var pl = Local(o.t.position); Vector2 d = new Vector2(pl.x, pl.z) - c;
                float u = Vector2.Dot(d, Rt), v = Vector2.Dot(d, F);
                float hw = cartHalfWidth + o.r, hl = cartHalfLength + o.r;
                if (Mathf.Abs(u) >= hw || Mathf.Abs(v) >= hl) continue;
                float pu = hw - Mathf.Abs(u), pv = hl - Mathf.Abs(v);
                if (pu < pv) c -= Rt * (Mathf.Sign(u) * pu); else c -= F * (Mathf.Sign(v) * pv);   // 덜 겹친 쪽으로 밀어냄
                float over = Mathf.Min(pu, pv);
                if (over > push) { push = over; hit = o.owner; lastHitX = pl.x; }
            }
            if (Mathf.Abs(c.x) > lim) { float over = Mathf.Abs(c.x) - lim; c.x = Mathf.Sign(c.x) * lim; if (over > push) { push = over; hit = null; } }
            c.y = Mathf.Clamp(c.y, -aisleHalfLength, aisleHalfLength);
        }
        if (push > 0.03f) Bump(hit);
        return car.TransformPoint(new Vector3(c.x, y, c.y));
    }
    void Bump(NpcReactor r)
    {
        if (Time.time > bumpSoundT && cartBumpClip != null && roll != null) { roll.PlayOneShot(cartBumpClip, 0.8f); bumpSoundT = Time.time + 0.7f; }
        if (r == null || r == seller || Quiet(r)) return;
        if (reactCool.TryGetValue(r, out var t) && Time.time < t) return;
        reactCool[r] = Time.time + 3f;
        r.Flinch(); r.LookAt(cart, 1.5f);
    }

    // 11/15: 카트를 뺏는 순간 정해진 반응 — 휴대폰 아저씨는 카트를 눈으로 따라감, 할아버지는 힐끔, 임산부는 조금 있다 웃음
    IEnumerator StealReactions()
    {
        if (scriptedSpeaker != null) scriptedSpeaker.LookAt(cart, 3.5f);
        yield return new WaitForSeconds(0.4f);
        if (scriptedGrandpa != null) scriptedGrandpa.LookAt(cart, 0.9f);
        yield return new WaitForSeconds(1.4f);
        if (scriptedPregnant != null)
        {
            scriptedPregnant.LookAt(cart, 2.5f);
            if (pregnantGiggleClip == null) scriptedPregnant.Chuckle(1.6f);
            AudioClip f = null;
            if (crowdLaughs != null) foreach (var c in crowdLaughs) if (c != null && c.name.Contains("Female")) f = c;
            if (pregnantGiggleClip != null) scriptedPregnant.LaughFor(pregnantGiggleClip, pregnantGiggleClip.length * 1.6f, pregnantGiggleVolume);   // 12/08: girl-laughinh(scene2) — 소리에 맞춰 들썩임, 뒤로 갈수록 사그라듦
            else if (f != null) scriptedPregnant.Say(f, 0.6f);
        }
    }
    // 11/15: 할아버지는 잡상인이 처음 와서 선전할 때 한 번, 임산부 앞에서 돌아왔을 때 한 번만 쳐다보고 그다음엔 계속 무시
    bool grandpaLookedAgain;
    void GrandpaGlance()
    {
        if (scriptedGrandpa == null) return;
        scriptedGrandpa.LookAt(seller != null && seller.Head != null ? seller.Head : transform, 2f);
    }
    bool Scripted(NpcReactor r) => r == scriptedSpeaker || r == scriptedGrandpa || r == scriptedPregnant;
    // 11/21: 다른 씬 인물(아직 자기 씬이 아닌 휴대폰 모브 등)은 카트·잡상인에 반응하지 않음
    [Header("12/08 박수 — 카트가 밀려 굴러갈 때 헤드셋 대학생(씬 3 모브)")]
    public NpcReactor clapper; public AudioClip clapClip; public float clapVolume = 0.6f; [Tooltip("잡상인이 카트를 붙잡고 몇 초 뒤에")] public float clapDelay = 0.4f;
    bool clapped;
    IEnumerator Clap()
    {
        yield return new WaitForSeconds(clapDelay);
        if (clapper == null || clapClip == null) yield break;   // 12/08: 해결 직후엔 SceneOver(HintsOff)가 켜져서 박수가 막혔음 → 조건 뺌 (정리 Settle은 Stolen을 안 거쳐서 박수 안 남)
        clapper.LookAt(cart, 2.5f); clapper.Chuckle(3.5f);
        SubwayAudioMix.PlayAt(clapClip, clapper.Head != null ? clapper.Head.position : clapper.transform.position + Vector3.up * 1.4f, clapVolume);
        Debug.Log("[Seller] 헤드셋 대학생 박수");
    }
    [Header("12/08 임산부 웃음 · 다른 씬 사람들 웃음")]
    public AudioClip pregnantGiggleClip; public float pregnantGiggleVolume = 0.6f;
    [Tooltip("카트가 굴러가는 걸 본 때부터 잡상인이 헐떡이는 동안 계속 — 남자(man-laughs2)")] public AudioClip othersMaleLaugh;
    [Tooltip("여자(girl-laughing)")] public AudioClip othersFemaleLaugh;
    public float othersLaughVolume = 0.35f; [Tooltip("두리번거리기 시작한 뒤 사그라드는 시간(초)")] public float othersLaughFade = 3f;
    [Tooltip("이름:남/여 — 책 모브·헤드셋 대학생은 남자, 흰옷 모브·과자 학생은 여자 웃음")]
    public string[] othersLaughing = { "NPC_Snack_Mob1_Book:M", "NPC_Phone_Mob1_Headset:M", "NPC_Snack_Mob2_White:F", "NPC_Snack_Student:F" };
    bool othersLaughed;
    IEnumerator OthersLaugh()
    {
        if (othersLaughed) yield break; othersLaughed = true;
        yield return new WaitForSeconds(0.5f);   // 카트가 굴러가는 걸 보고
        var all = FindObjectsByType<NpcReactor>(FindObjectsSortMode.None);
        var people = new List<NpcReactor>();
        foreach (var e in othersLaughing)
        {
            var parts = e.Split(':'); if (parts.Length < 2) continue;
            var clip = parts[1].Trim() == "F" ? othersFemaleLaugh : othersMaleLaugh; if (clip == null) continue;
            NpcReactor r = null; foreach (var x in all) if (x != null && x.name == parts[0].Trim() && x.isActiveAndEnabled) r = x;
            if (r == null) continue;
            r.LaughStart(clip, othersLaughVolume, 30f); people.Add(r);   // 12/08 2차: 소리 크기만큼 어깨가 들썩임 (NpcReactor)
        }
        if (people.Count == 0) yield break;
        Debug.Log($"[Seller] 다른 씬 사람들 웃음 시작 ({people.Count}명)");
        // 카트가 굴러가는 동안 ~ 잡상인이 카트를 붙잡고 헐떡이는 동안 → 두리번거리기 시작하면 소리·들썩임이 함께 서서히 사그라듦
        while (CurrentState == State.Stolen || CurrentState == State.Chasing || CurrentState == State.Recover) yield return null;
        foreach (var r in people) if (r != null) r.LaughRelease(othersLaughFade);
        Debug.Log("[Seller] 다른 씬 사람들 웃음 사그라듦 (잡상인 두리번)");
    }
    static bool Quiet(NpcReactor r) => SubwayScenes.Instance != null && SubwayScenes.Instance.IsQuiet(r);

    // 카트를 몰고 사람 옆을 지나가면: 40% 놀람·쳐다봄, 30% 웃음, 30% 무시 (사람마다 6초에 한 번)
    //  · 휴대폰 아저씨·할아버지·임산부는 위의 정해진 반응만
    void CartPassReactions()
    {
        if (crowd == null || cart == null) return;
        foreach (var r in crowd)
        {
            if (r == null || r == seller || Scripted(r)) continue;
            if ((Flat(r.transform.position) - Flat(cart.position)).sqrMagnitude > 1.3f * 1.3f) continue;
            if (reactCool.TryGetValue(r, out var t) && Time.time < t) continue;
            reactCool[r] = Time.time + 6f;
            if (Quiet(r)) continue;   // 12/08 2차: 소리 없이 웃는 동작만 하던 것 뺌 (다른 씬 사람 웃음은 OthersLaugh)
            float x = Random.value;
            if (x < 0.4f) { r.Flinch(); r.LookAt(cart, 1.5f); }
            else if (x < 0.7f) { r.LookAt(cart, 1.2f); if (!r.IsLaughing && SubwayScenes.SoundAllowed(r)) { r.Chuckle(1.2f); if (crowdLaughs != null && crowdLaughs.Length > 0) r.Say(crowdLaughs[Random.Range(0, crowdLaughs.Length)], 0.7f); } }   // 12/08: 소리 안 나는 사람은 쳐다보기만
        }
    }
    // 11/21: 카트를 되찾고 헐떡이는 동안·두리번거리는 동안 계속 작게 키득거림 (밀린 뒤 웃었던 사람들 + 근처 사람들)
    readonly HashSet<NpcReactor> gigglers = new HashSet<NpcReactor>(), notGiggling = new HashSet<NpcReactor>();
    float giggleScan;
    void KeepGiggling()
    {
        // 12/08 2차: 소리 없이 어깨만 들썩이던 것 정리 — 이 씬 사람(소리가 나는 사람)만, 웃음 소리와 함께 한 번 (임산부)
        if (crowd == null) return;
        if ((giggleScan -= Time.deltaTime) > 0f) return;
        giggleScan = 0.5f;
        foreach (var r in crowd)
        {
            if (r == null || r == seller || r == scriptedGrandpa || r.IsLaughing || gigglers.Contains(r)) continue;   // 할아버지는 계속 무시
            if (!SubwayScenes.SoundAllowed(r)) continue;   // 다른 씬 사람은 OthersLaugh가 맡음
            if ((r.transform.position - transform.position).sqrMagnitude > 4f * 4f) continue;
            gigglers.Add(r);
            if (r == scriptedPregnant && pregnantGiggleClip != null) r.LaughFor(pregnantGiggleClip, 2.4f, pregnantGiggleVolume * 0.8f);
        }
    }

    // 되찾고 헐떡일 때: 근처 사람들이 잡상인을 보고 웃음
    void MobsLaugh()
    {
        if (crowd == null) return;
        foreach (var r in crowd)
        {
            if (r == null || r == seller || r == scriptedGrandpa) continue;   // 할아버지는 계속 무시
            if ((r.transform.position - transform.position).sqrMagnitude > 3.5f * 3.5f) continue;
            if (Quiet(r)) continue;   // 12/08 2차: 소리 없이 어깨만 들썩이던 것 뺌
            r.LookAt(seller != null && seller.Head != null ? seller.Head : transform, 2f);
            if (r.IsLaughing || !SubwayScenes.SoundAllowed(r)) continue;   // 다른 씬 사람은 OthersLaugh가 서서히 사그라드는 중
            if (Random.value < 0.6f) { if (r == scriptedPregnant && pregnantGiggleClip != null) r.LaughFor(pregnantGiggleClip, 2f, pregnantGiggleVolume * 0.7f); else if (crowdLaughs != null && crowdLaughs.Length > 0) r.Say(crowdLaughs[Random.Range(0, crowdLaughs.Length)], 0.6f); }   // 소리와 들썩임이 같이
        }
    }

    // 11/15: 문 밖으로 나가면 승강장(StationRoot)에 붙여서 객차 끝 쪽으로 걸어가다 사라짐
    // 11/19: 내린 뒤 바로 꺾으면 승강장 기둥을 뚫어서 → 객차에서 더 멀리 직진한 뒤 꺾음
    //  · 꺾을 줄(laneX)은 물리로 찾음: 문 앞에서 그 줄까지 직진 + 그 줄을 따라 platformWalk(m) 동안 기둥·벽(승강장 충돌체)에 안 걸리는 첫 줄
    //  · 바닥이 없는(승강장 밖) 줄은 제외. 끝까지 막혀 있으면 가장 멀리 갈 수 있는 줄로, 걸리기 전에 사라짐
    float laneX, laneWalk; bool laneReached;
    void StartPlatformWalk(float doorZ)
    {
        var st = journey != null ? journey.stationRoot : null;
        if (st != null) { transform.SetParent(st, true); if (cart != null) cart.SetParent(st, true); }
        float zs = Mathf.Abs(doorZ) > 0.5f ? Mathf.Sign(doorZ) : 1f;   // 가까운 객차 끝 쪽으로
        platformDir = Vector3.ProjectOnPlane(car.forward * zs, car.up).normalized;
        PickLane(); laneReached = false; platformWalked = 0f;
        SetState(State.PlatformWalk);
    }
    void PickLane()
    {
        Vector3 me = Local(transform.position); float side = Mathf.Sign(me.x);
        int mask = LayerMask.GetMask("Environment"); if (mask == 0) mask = ~0;
        const float R = 0.4f, H = 1.0f;   // 몸·카트 너비, 가슴 높이
        Vector3 up = car.up * H;
        float bestX = Mathf.Max(minLaneX, Mathf.Abs(me.x)), bestFree = -1f;   // 아무 줄도 확인이 안 되면 최소 이만큼은 직진
        for (float x = Mathf.Max(minLaneX, Mathf.Abs(me.x)); x <= maxLaneX + 1e-3f; x += 0.25f)
        {
            Vector3 p = car.TransformPoint(new Vector3(side * x, me.y, me.z));
            if (!Physics.Raycast(p + up, -car.up, H + 0.6f, mask, QueryTriggerInteraction.Ignore)) continue;   // 바닥 충돌체가 안 잡히는 줄은 건너뜀
            Vector3 from = transform.position + up, to = p + up;
            float outD = (to - from).magnitude;
            if (outD > 0.05f && Physics.SphereCast(from, R, (to - from) / outD, out _, outD, mask, QueryTriggerInteraction.Ignore)) break;   // 바깥으로 가는 길이 막힘
            float free = platformWalk + cartAhead + R;
            if (Physics.SphereCast(to - platformDir * 0.2f, R, platformDir, out var hit, free, mask, QueryTriggerInteraction.Ignore)) free = hit.distance;
            if (free > bestFree) { bestFree = free; bestX = x; }
            if (free >= platformWalk + cartAhead) break;   // 이 줄이면 끝까지 걸어갈 수 있음
        }
        laneX = side * bestX;
        laneWalk = bestFree < 0f ? platformWalk : Mathf.Clamp(bestFree - cartAhead - 0.3f, 1.5f, platformWalk);
        Debug.Log($"[Seller] 승강장: 객차에서 |x|={bestX:F2}까지 직진 후 꺾음, {laneWalk:F1}m 걸어감 (막힘 검사 {(bestFree < 0f ? "실패 — 최소값 사용" : "성공")})");
    }
    void PlatformWalkUpdate(float dt)
    {
        Vector3 me = Local(transform.position);
        if (!laneReached)   // 1) 객차에서 멀어지는 쪽으로 직진
        {
            Vector3 target = car.TransformPoint(new Vector3(laneX, me.y, me.z));
            Vector3 d = target - transform.position; float dist = d.magnitude;
            if (dist < 0.08f) laneReached = true;
            else
            {
                Vector3 dir = d / dist; transform.position += dir * Mathf.Min(dist, walkSpeed * dt); moving = true;
                FaceToward(transform.position + dir); cartDir = dir; CartInFront();
                if (stateTime > 40f) Gone();
                return;
            }
        }
        // 2) 꺾어서 승강장을 따라 걸어감 (카트가 먼저 돌아가도록 부드럽게)
        Vector3 lane = car.TransformPoint(new Vector3(laneX, me.y, me.z));
        transform.position += platformDir * walkSpeed * dt + (lane - transform.position) * Mathf.Min(1f, dt * 2f);
        moving = true; platformWalked += walkSpeed * dt;
        FaceToward(transform.position + platformDir);
        cartDir = Vector3.Slerp(cartDir, platformDir, 1f - Mathf.Exp(-dt * 4f)); CartInFront();
        if (platformWalked >= laneWalk || stateTime > 40f) Gone();
    }

    /// 11/23: 에디터 테스트에서 씬 2를 건너뛸 때 — 이미 내린 것으로
    public void SkipToGone() { if (CurrentState != State.Gone) { StopAllCoroutines(); UpdatePushHint(false); Gone(); } }
    void Gone()
    {
        Debug.Log($"[Seller] {Time.time - logT0:F1}초 → 내림");
        Loop(voice, null, 0f); Loop(feet, null, 0f); Loop(roll, null, 0f);
        CurrentState = State.Gone; onLeft.Invoke();
        gameObject.SetActive(false);
        if (cart != null) cart.gameObject.SetActive(false);
    }

    // ───────── 기기 없이 확인용 (Play 중 SellerVillain ⋮)
    Transform TestHand()
    {
        if (testHand == null)
        {
            testHand = new GameObject("TestCartPusher").transform;
            testHand.position = cart != null ? cart.position - cart.forward * playerCartAhead : transform.position;
            testHand.rotation = Quaternion.LookRotation(car.forward, car.up);
        }
        return testHand;
    }
    [ContextMenu("테스트 1: 카트 밀기 (밀기 방식) / 뺏기 (예전 방식)")]
    void TestSteal()
    {
        if (!Application.isPlaying) return;
        if (pushMode) { Push(Vector3.zero); return; }
        testHold = true; TestHand(); StartCoroutine(TestPush());
    }
    IEnumerator TestPush()
    {
        float t = 0f;
        while (testHold && t < 6f) { t += Time.deltaTime; testHand.position += car.forward * 1.2f * Time.deltaTime; testHand.position = Clamp(testHand.position); yield return null; }
    }
    [ContextMenu("테스트 2: 카트 놓기")]
    void TestRelease() { testHold = false; holder = null; held = false; }
    [ContextMenu("테스트 3: 지금 문이 열린 것으로 (내리기)")]
    void TestDoor() { doorsOpen = true; }
    [ContextMenu("거리 출력: 연결문→할아버지→임산부→가장 가까운 문")]
    void PrintDistances()
    {
        if (car == null) car = transform.parent != null ? transform.parent : transform;
        var pts = new List<(string, Vector3)> { ("시작", transform.position) };
        if (sellTargets != null && sellTargets.Length > 0) { pts.Add((sellTargets[0].name, PushPoint(sellTargets[0]))); if (sellTargets.Length > 1) pts.Add((sellTargets[1].name + "(카트 세움)", ParkSellerPoint(sellTargets[1]))); pts.Add((sellTargets[0].name + "(다시)", SellPoint(sellTargets[0]))); }
        float tot = 0f; var sb = new System.Text.StringBuilder("[Seller] 이동 거리\n");
        for (int i = 1; i < pts.Count; i++) { float d = (Flat(pts[i].Item2) - Flat(pts[i - 1].Item2)).magnitude; tot += d; sb.Append($"  {pts[i - 1].Item1} → {pts[i].Item1}: {d:F2}m ({d / walkSpeed:F1}초)\n"); }
        sb.Append($"  합계 {tot:F2}m, 걷는 속도 {walkSpeed}m/s · 선전 {sellSeconds}초 + 임산부 앞 {sellSeconds * 0.7f:F0}초 → 할아버지 앞 계속 선전 시작까지 약 {tot / walkSpeed + sellSeconds * 1.7f:F0}초");
        Debug.Log(sb.ToString());
    }
}
