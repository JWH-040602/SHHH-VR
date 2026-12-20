using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 10/27 소음 빌런 #1 — 의자에 앉아 휴대폰 소리를 크게 틀고 영상 보는 사람 (speaker)
///  ① 시청(Texting)  : 폰을 오른손에 쥐고 화면을 봄. 폰에서 뉴스 소리 (NoiseSource)
///  ② 뺏김(Scared)   : 플레이어가 폰을 잡는 순간 → 깜짝 놀라 몸을 일으키고, 고개가 플레이어를 노려봄 + "어?! 야!" (snatchVoice)
///  ③ 던짐            : 폰이 바닥에 세게 부딪히면 NoiseSource가 소리를 끔 → 충격음
///  ④ 화남(SittingAngry) → 체념(SittingIdle) : 떨어진 폰을 바라보며 씩씩대다가 포기 + (angryVoice)
///  살살 던져서 소리가 안 꺼지면 계속 놀란/화난 상태로 폰을 쳐다봄 → 다시 주워서 세게 던지면 됨
/// 동작은 조원이 준 metarig 동작 그대로(Generic), 고개 돌리기만 코드로 덧입힘.
/// </summary>
[RequireComponent(typeof(Animator))]
public class PhoneVillain : MonoBehaviour
{
    [Header("휴대폰")]
    public Rigidbody phone;
    public NoiseSource phoneNoise;
    [Tooltip("폰을 쥘 손 뼈 이름")] public string handBone = "hand.R";
    [Tooltip("손 기준 폰 위치 보정(m) — Play 중에 바꾸면 바로 보임")] public Vector3 phoneOffset = new Vector3(0.00011f, 0f, 0f);   // 10/27 지우가 맞춘 값
    [Tooltip("손 기준 폰 각도 보정(도) — Play 중에 바꾸면 바로 보임")] public Vector3 phoneEulerOffset = new Vector3(-2f, -25f, 3f);   // 10/27 지우가 맞춘 값
    [Tooltip("폰 화면이 반대(뒷면이 얼굴 쪽)로 보이면 체크")] public bool flipScreen = true;
    [Tooltip("손바닥에서 얼굴 쪽으로 띄우는 거리(m) — 손가락이 폰을 뚫고 나오면 늘리기")] public float palmLift = 0.041f;   // 10/27 지우가 맞춘 값
    [Tooltip("손가락 끝 쪽으로 옮기는 거리(m)")] public float towardFingers = 0.035f;   // 10/27: 소매에서 떨어지게 0.015→0.035
    [Tooltip("폰을 기울이는 각도(도) — 화면을 얼굴 쪽으로 더 세우거나 눕히기")] public float tiltTowardFace = -20f;   // 10/27 지우가 맞춘 값
    [Tooltip("세로로 들고 보기 (폰 윗변이 앞쪽) — 끄면 손가락 방향으로 놓음")] public bool portrait = true;
    [Tooltip("화면 안에서 폰을 돌리는 각도(도) — 90이면 가로, 180이면 위아래 뒤집힘")] public float spinOnScreen = 0f;

    [Header("고개 돌리기")]
    public string headBone = "spine.006";
    public string neckBone = "spine.004";
    [Range(0f, 1f)] public float lookWeight = 0.85f;
    [Tooltip("고개를 돌릴 수 있는 최대 각도")] public float maxLookAngle = 70f;
    [Tooltip("뺏긴 뒤 플레이어를 노려보는 시간(초)")] public float glareSeconds = 3f;

    [Header("반응 시간")]
    [Tooltip("소리가 꺼진 뒤 씩씩대는 시간(초) → 이후 체념")] public float angrySeconds = 7f;

    [Header("목소리 (비워도 됨 — 녹음 파일 넣기)")]
    [Tooltip("폰 뺏기는 순간")] public AudioClip[] snatchVoice;
    [Tooltip("뺏긴 폰이 바닥(무엇이든)에 처음 떨어지는 순간")] public AudioClip[] angryVoice;
    [Tooltip("이 속도(m/s) 이상으로 부딪혀야 '떨어졌다'로 봄")] public float dropImpactSpeed = 0.8f;
    [Range(0f, 1f)] public float voiceVolume = 1f;
    [Tooltip("폰이 바닥에 떨어지는 소리 뒤 NPC 탄식까지 기다리는 시간(초)")] public float dropVoiceDelay = 0.45f;

    public UnityEvent onSnatched = new UnityEvent();
    public UnityEvent onPhoneSilenced = new UnityEvent();

    public enum State { Watching, Snatched, Angry, GaveUp }
    public State CurrentState { get; private set; }

    Animator anim; AudioSource voice;
    Transform hand, head, neck, playerHead;
    Component grabbable; PropertyInfo selectingCount;
    Vector3 headLocalFwd, neckLocalFwd;
    float stateTime, lookBlend;
    Vector3 holdLocalPos; Quaternion holdLocalRot; bool holdReady;

    void Awake()
    {
        anim = GetComponent<Animator>();
        var vgo = new GameObject("Voice"); vgo.transform.SetParent(transform, false); vgo.transform.localPosition = new Vector3(0f, 1.0f, 0.1f);   // 앉은 머리 높이쯤
        voice = vgo.AddComponent<AudioSource>();
        voice.spatialBlend = 0.85f; voice.minDistance = 2f; voice.maxDistance = 10f; voice.playOnAwake = false;   // 10/27: 폰 뉴스 소리에 묻혀 안 들려서 크게
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == handBone) hand = t;
            else if (t.name == headBone) head = t;
            else if (t.name == neckBone) neck = t;
        }
        if (phone != null)
        {
            if (phoneNoise == null) phoneNoise = phone.GetComponent<NoiseSource>();
            foreach (var c in phone.GetComponents<Component>())
                if (c != null && c.GetType().Name == "Grabbable") { grabbable = c; selectingCount = c.GetType().GetProperty("SelectingPointsCount"); }
        }
    }

    IEnumerator Start()
    {
        var cam = Camera.main; if (cam != null) playerHead = cam.transform;
        if (head != null) headLocalFwd = Quaternion.Inverse(head.rotation) * transform.forward;
        if (neck != null) neckLocalFwd = Quaternion.Inverse(neck.rotation) * transform.forward;
        if (phoneNoise != null) phoneNoise.onImpact += OnPhoneImpact;
        if (grabbable == null) Debug.LogWarning("[PhoneVillain] 폰에 Grabbable(잡기 기능)이 없음 — 메뉴 21 로그 확인");
        if (phone == null || hand == null) { if (hand == null) Debug.LogWarning("[PhoneVillain] 손 뼈 '" + handBone + "' 없음"); yield break; }
        foreach (var mine in GetComponentsInChildren<Collider>())
            foreach (var pc in phone.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(mine, pc);

        // 시청 동작이 한 번 적용된 뒤 → 폰을 손에 쥐어 줌
        phone.isKinematic = true; phone.useGravity = true;
        yield return null; yield return new WaitForEndOfFrame();
        // 손바닥 가운데(손목·손가락 뿌리들의 평균)에 폰을 놓고, 긴 쪽은 손가락 방향, 화면은 얼굴 쪽 (10/27: 손목=소매에 달려 보이던 문제)
        Vector3 palmR = Palm("R"), fingersR = FingerDir("R");
        Vector3 pos = palmR, along = fingersR;
        var palmLHand = FindBone("hand.L");
        if (palmLHand != null)
        {
            Vector3 palmL = Palm("L");
            if (Vector3.Distance(palmL, palmR) < 0.2f) { pos = (palmL + palmR) * 0.5f; along = (fingersR + FingerDir("L")).normalized; }   // 두 손으로 쥐는 자세
        }
        Vector3 toFace = head != null ? (head.position - pos).normalized : -transform.forward;
        Vector3 screen = Vector3.ProjectOnPlane(toFace, along).normalized;   // 화면이 얼굴을 향하게
        if (screen.sqrMagnitude < 0.01f) screen = toFace;
        pos += screen * palmLift + along * towardFingers;                     // 굽힌 손가락 위에 얹히게 (손가락이 화면을 뚫지 않게)
        // 세로 화면으로 보는 자세: 폰 윗변이 몸 바깥(앞)쪽을 향하게 → 소매 방향과 엇갈려 손바닥을 가로질러 놓임 (10/27)
        Vector3 up = portrait ? Vector3.ProjectOnPlane(transform.forward + transform.up * 0.3f, screen).normalized : along;
        if (up.sqrMagnitude < 0.01f) up = along;
        Quaternion rot = Quaternion.LookRotation(flipScreen ? screen : -screen, up);
        rot = Quaternion.AngleAxis(spinOnScreen, screen) * rot;                                   // 화면 안에서 돌리기(세로·가로)
        rot = Quaternion.AngleAxis(tiltTowardFace, Vector3.Cross(up, screen)) * rot;             // 얼굴 쪽으로 세우기
        phone.transform.SetPositionAndRotation(pos, rot);
        var rs = phone.GetComponentsInChildren<Renderer>();       // 폰 모델 중심이 손바닥에 오게 (원점이 아래 끝에 있어도)
        if (rs.Length > 0) { var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds); phone.transform.position += pos - bb.center; }
        phone.transform.SetParent(hand, true);
        holdLocalPos = phone.transform.localPosition; holdLocalRot = phone.transform.localRotation; holdReady = true;
    }

    Vector3 Palm(string side)
    {
        var h = FindBone("hand." + side); if (h == null) return hand.position;
        Vector3 sum = h.position; int n = 1;
        foreach (var f in new[] { "f_index.01.", "f_middle.01.", "f_ring.01.", "f_pinky.01." }) { var t = FindBone(f + side); if (t != null) { sum += t.position; n++; } }
        return sum / n;
    }
    Vector3 FingerDir(string side)
    {
        var h = FindBone("hand." + side); var m = FindBone("f_middle.01." + side);
        return (h != null && m != null) ? (m.position - h.position).normalized : transform.up;
    }

    Transform FindBone(string n) { foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }
    bool Grabbed => grabbable != null && selectingCount != null && (int)selectingCount.GetValue(grabbable) > 0;

    void Update()
    {
        stateTime += Time.deltaTime;
        if (anim.layerCount > 1) anim.SetLayerWeight(1, Mathf.MoveTowards(anim.GetLayerWeight(1), upperTarget, Time.deltaTime * 6f));
        switch (CurrentState)
        {
            case State.Watching:
                if (holdReady && phone != null)
                {
                    if (Grabbed || phone.transform.parent != hand) { Snatch(); break; }
                    // 손에 고정 — Phone Offset / Phone Euler Offset은 Play 중에 바꾸면 바로 반영 (10/27)
                    phone.transform.localPosition = holdLocalPos + phoneOffset;
                    phone.transform.localRotation = holdLocalRot * Quaternion.Euler(phoneEulerOffset);
                }
                break;
            case State.Snatched:
                if (phoneNoise != null && phoneNoise.IsSilenced) SetState(State.Angry);
                break;
        }
        // 던지기 보정: 플레이어 손에서 놓이는 순간 속도를 키우고 살짝 위로 띄워 포물선으로 날아가게 (10/27: 던진 방향 바닥으로 툭 떨어지던 문제)
        bool g = Grabbed;
        if (wasGrabbed && !g && phone != null) StartCoroutine(BoostThrow());
        wasGrabbed = g;
        switch (CurrentState)
        {
            case State.Angry:
                if (stateTime > angrySeconds) SetState(State.GaveUp);
                break;
        }
    }

    [Header("던지기 보정")]
    [Tooltip("손을 놓을 때 속도에 곱하는 배수")] public float throwMultiplier = 1.8f;
    [Tooltip("던질 때 위로 더하는 속도(m/s) — 포물선 높이")] public float throwLift = 1.5f;
    [Tooltip("이보다 느리게 놓으면(그냥 내려놓기) 보정 안 함 (m/s)")] public float throwMinSpeed = 1.2f;
    bool wasGrabbed;

    IEnumerator BoostThrow()
    {
        yield return new WaitForFixedUpdate();   // 잡기 기능이 손 속도를 넣은 다음 프레임에 보정
        if (phone == null || phone.isKinematic) yield break;
        var v = phone.linearVelocity;
        if (v.magnitude < throwMinSpeed) yield break;
        v *= throwMultiplier;
        v.y = Mathf.Max(v.y, 0f) + throwLift;   // 아래로 내리꽂아도 살짝 떠올랐다 떨어지게
        phone.linearVelocity = v;
    }

    [ContextMenu("테스트 1: 뺏기 (폰이 플레이어 손에 들린 것처럼)")]
    public void TestSnatch()
    {
        if (CurrentState != State.Watching || phone == null) return;
        Snatch();
        var cam = Camera.main != null ? Camera.main.transform : null;
        if (cam != null)   // 플레이어 눈앞 아래쪽에 띄워 둠 (손에 쥔 상태 흉내 — 떨어지지 않음)
        {
            phone.isKinematic = true;
            phone.transform.SetPositionAndRotation(cam.position + cam.forward * 0.35f - cam.up * 0.25f, Quaternion.LookRotation(-cam.forward, cam.up));
        }
    }

    [ContextMenu("테스트 2: 바닥에 던지기")]
    public void TestThrow()
    {
        if (phone == null) return;
        if (CurrentState == State.Watching) TestSnatch();
        var cam = Camera.main != null ? Camera.main.transform : transform;
        phone.isKinematic = false; phone.useGravity = true;
        // 플레이어와 NPC 사이 바닥(화면에 보이는 곳)으로 0.25초 만에 내리꽂히게 (부딪히는 속도 약 7m/s → 소리 꺼짐)
        Vector3 target = Vector3.Lerp(cam.position, transform.position, 0.6f); target.y = transform.position.y;
        const float T = 0.25f;
        phone.linearVelocity = (target - phone.position) / T - 0.5f * Physics.gravity * T;
        phone.angularVelocity = Random.insideUnitSphere * 10f;
    }

    // 손에서 떼어 냄 — 실제 퀘스트에서는 잡기 기능이 이어받아 플레이어 손을 따라감
    public void Snatch()
    {
        if (CurrentState != State.Watching) return;
        if (phone != null)
        {
            phone.transform.SetParent(transform.parent, true);
            if (!Grabbed) { phone.isKinematic = false; phone.useGravity = true; }
        }
        SetState(State.Snatched);
    }

    bool dropVoiceDone;
    void OnPhoneImpact(float speed)
    {
        if (CurrentState == State.Watching || dropVoiceDone || speed < dropImpactSpeed) return;
        dropVoiceDone = true;
        StartCoroutine(SayLater(angryVoice, dropVoiceDelay));   // 폰 떨어지는 소리가 먼저 → 잠깐 뒤 NPC 탄식 (10/27)
    }
    void OnDestroy() { if (phoneNoise != null) phoneNoise.onImpact -= OnPhoneImpact; }

    void SetState(State s)
    {
        if (CurrentState == s) return;
        CurrentState = s; stateTime = 0f;
        switch (s)
        {
            case State.Snatched: Upper("Scared", 0.15f); Say(snatchVoice); onSnatched.Invoke(); break;
            case State.Angry: Upper("SittingAngry", 0.4f); if (!dropVoiceDone) { dropVoiceDone = true; StartCoroutine(SayLater(angryVoice, dropVoiceDelay)); } onPhoneSilenced.Invoke(); break;
            case State.GaveUp: Upper("SittingIdle", 0.8f); break;
        }
    }

    // 상체 층(Upper)에서 반응 동작 재생 — 하체는 앉은 자세 그대로 (10/27)
    float upperTarget;
    void Upper(string state, float fade)
    {
        int layer = anim.layerCount > 1 ? 1 : 0;
        upperTarget = 1f;
        anim.CrossFadeInFixedTime(state, fade, layer);
    }

    void Say(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return;
        var c = clips[Random.Range(0, clips.Length)];
        if (c == null) return;
        voice.PlayOneShot(c, voiceVolume);
        StartCoroutine(DuckPhone(c.length));   // 말하는 동안 폰 소리를 줄여 목소리가 들리게
    }

    IEnumerator SayLater(AudioClip[] clips, float delay) { yield return new WaitForSeconds(delay); Say(clips); }

    IEnumerator DuckPhone(float sec)
    {
        var src = phone != null ? phone.GetComponent<AudioSource>() : null;
        if (src == null || !src.isPlaying) yield break;
        float v0 = src.volume;
        src.volume = v0 * 0.35f;
        yield return new WaitForSeconds(sec);
        if (src != null && src.isPlaying) src.volume = v0;
    }

    // 동작이 적용된 뒤 고개만 덧입힘 (시청 중엔 동작 그대로)
    void LateUpdate()
    {
        if (head == null) return;
        Vector3? target = null;
        if (CurrentState == State.Snatched && stateTime < glareSeconds && playerHead != null) target = playerHead.position;
        else if (CurrentState != State.Watching && phone != null) target = phone.position;
        if (target.HasValue) lastTarget = target.Value;
        lookBlend = Mathf.MoveTowards(lookBlend, target.HasValue ? lookWeight : 0f, Time.deltaTime * 3f);
        if (lookBlend <= 0.001f || !lastTarget.HasValue) return;
        if (neck != null) Turn(neck, neckLocalFwd, lastTarget.Value, lookBlend * 0.4f);
        Turn(head, headLocalFwd, lastTarget.Value, lookBlend * 0.7f);
    }
    Vector3? lastTarget;

    void Turn(Transform bone, Vector3 localFwd, Vector3 target, float w)
    {
        Vector3 cur = bone.rotation * localFwd;
        Vector3 want = (target - bone.position).normalized;
        float ang = Vector3.Angle(cur, want);
        if (ang > maxLookAngle) want = Vector3.Slerp(cur, want, maxLookAngle / ang);
        bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, want), w) * bone.rotation;
    }
}
