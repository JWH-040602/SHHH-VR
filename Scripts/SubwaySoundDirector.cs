using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Video;

/// <summary>
/// 지하철 1막 사운드 총괄. SubwayJourney(운행 시계)의 이벤트를 듣고 소리를 낸다 — 타이밍은 전부 SubwayJourney가 정한다.
///
///  ■ 바닥 소리(반복): 주행 / 터널 / 정차 대기 — 흔들림 속도(RunAmount)에 따라 자동으로 섞임
///      · 주행 루프는 감속하면 음높이·음량이 함께 내려가 '감속이 시작되는 느낌'을 만든다
///      · 터널: 창밖 영상이 어두워지면 터널 굉음으로 넘어감 (영상 밝기 자동 감지 → 영상을 다시 찍어도 그대로 동작)
///  ■ 단발: 출발 가속음(출발 순간) / 감속음(정차 순간에 끝나도록) / 문 열림·닫힘(문 3곳)
///  ■ 천장 스피커 3개: 출발 후 방송, 이번 역 방송, 문 열림 차임, '출입문 닫습니다', 문 닫힘 경고음 — 3개가 동시에 재생
///      · 스피커 음색(좁은 음역)을 필터로 입히고, 레일 덜컹 순간 방송이 살짝 묻힘
///
/// 씬 배치는 메뉴 Tools > Subway Setup > 11. 사운드 배치 가 해 준다.
/// </summary>
[DefaultExecutionOrder(-50)] // SubwayJourney보다 먼저 준비해야 첫 출발 소리를 놓치지 않음
public class SubwaySoundDirector : MonoBehaviour
{
    [Header("연결 (비우면 자동)")]
    public SubwayJourney journey;
    public SubwaySway sway;

    [Header("위치 (메뉴 11이 자동 생성)")]
    public AudioSource[] ceilingSpeakers;
    public AudioSource[] doorSources;
    [Tooltip("바닥 소리·단발 열차 소리가 나는 곳 (객차 바닥 가운데)")] public Transform floorPoint;

    [Header("바닥 소리 (반복)")]
    public AudioClip runLoop;
    public AudioClip tunnelLoop;
    public AudioClip idleLoop;
    [Range(0f, 1f)] public float runVolume = 1f;
    [Range(0f, 1f)] public float tunnelVolume = 0.9f;
    [Range(0f, 1f)] public float idleVolume = 0.35f;
    [Tooltip("주행음 음높이 (정차 직전 ~ 최고 속도)")] public Vector2 runPitch = new Vector2(0.78f, 1f);
    [Tooltip("터널에서 주행음을 얼마나 줄일지 (0 = 안 줄임)")] [Range(0f, 1f)] public float runDuckInTunnel = 0.3f;

    [Header("단발 열차 소리")]
    public AudioClip departAccel;
    public AudioClip brakeArrive;
    [Range(0f, 1f)] public float accelVolume = 0.9f;
    [Range(0f, 1f)] public float brakeVolume = 1f;
    [Tooltip("가속음이 출발 후 몇 초부터 줄어들기 시작할지 (주행음으로 넘어감)")] public float accelFadeStart = 8f;
    public float accelFadeSeconds = 6f;
    [Tooltip("감속음이 정차 순간보다 몇 초 먼저 끝날지 (0 = 정차 순간에 끝남)")] public float brakeEndBeforeStop = 0f;

    [Header("문 소리 (문 위치)")]
    public AudioClip doorOpen;
    public AudioClip doorClose;
    [Range(0f, 1f)] public float doorVolume = 0.9f;
    [Tooltip("켜면 문 닫힘 애니메이션 길이(Door_Close ÷ 문 속도)로 소리 시점을 자동 계산")]
    public bool autoDoorCloseSync = true;
    [Tooltip("(자동) 문짝이 맞닿는 지점 — 닫힘 애니메이션 전체 길이 중 비율. 소리가 늦으면 낮추고, 빠르면 올리기")]
    [Range(0.3f, 1.2f)] public float doorContactRatio = 0.95f;
    [Tooltip("닫힘 소리 파일에서 '탁'이 가장 큰 지점(초) — SFX_Door_Close는 0.54초")]
    public float doorCloseSoundPeak = 0.54f;
    [Tooltip("(자동을 끈 경우) 문이 닫히기 시작한 뒤 몇 초 후 닫힘 소리 재생")]
    public float doorCloseSoundDelay = 1.0f;
    [Tooltip("자동 계산된 닫힘 소리 시작 시점(초) — 확인용")] public float computedDoorCloseDelay;

    [Header("안내방송 (천장 스피커) — 문 닫힘 순서: 차임 → '출입문 닫습니다' → (텀) → 경고음 → 문 닫힘")]
    [Tooltip("차임 + '출입문 닫습니다'를 원본 간격 그대로 이은 파일 (Ann_Common_DoorClosingSeq). 있으면 이것을 사용")]
    public AudioClip doorClosingSequence;
    [Tooltip("(묶음 파일이 없을 때만) 문 닫히기 전 차임")] public AudioClip doorOpenChime;
    [Tooltip("(묶음 파일이 없을 때만) '출입문 닫습니다'")] public AudioClip doorClosingVoice;
    public AudioClip doorCloseWarning;
    [Range(0f, 1f)] public float announceVolume = 0.6f;
    [Tooltip("터널 굉음 속에서 방송을 몇 dB 더 낮출지 (묻히는 느낌)")] public float tunnelAnnounceDuckDb = 6f;
    [Tooltip("터널에서 방송 고음을 깎는 정도 — 스피커 고음 한계(Hz). 낮을수록 웅얼거림")] public float tunnelAnnounceLowpass = 2500f;

    [Header("레일 덜컹 — 방송이 살짝 묻히는 효과")]
    public bool maskOnRailJoint = true;
    [Tooltip("덜컹 순간 방송을 몇 dB 낮출지")] public float maskDb = 4f;
    public float maskSeconds = 0.35f;
    [Tooltip("(선택) 덜컹 단발 소리 — 넣으면 덜컹마다 랜덤 재생")] public AudioClip[] railJointClips;
    [Range(0f, 1f)] public float railJointVolume = 0.6f;

    [Header("터널 자동 감지 (창밖 영상 밝기)")]
    public bool autoTunnel = true;
    [Tooltip("비우면 창밖 영상 자동 연결")] public VideoPlayer brightnessSource;
    [Tooltip("이 밝기(0~1)보다 어두우면 터널 — 원본 영상: 터널 약 0.07, 지상 0.3~0.5")]
    [Range(0f, 1f)] public float darkThreshold = 0.12f;
    public float tunnelFadeSeconds = 1.5f;
    [Tooltip("영상 없이 테스트할 때 직접 터널 여부 지정")] public bool forceTunnel;

    // 밖에서 읽기 (디버그·관람객 화면용)
    public float Brightness { get; private set; } = 1f;
    public float TunnelMix { get; private set; }

    AudioSource runSrc, tunnelSrc, idleSrc, accelSrc, brakeSrc, jointSrc;
    float tunnelTarget, maskT;
    RenderTexture probe;
    float probeTimer;
    bool probePending;
    Coroutine accelFade;
    readonly List<AudioLowPassFilter> speakerLP = new List<AudioLowPassFilter>();
    readonly List<float> speakerLPBase = new List<float>();
    readonly List<AudioSource> alertSources = new List<AudioSource>();   // 경고음 전용 (방송을 끊지 않도록 스피커마다 하나 더)

    void Start()
    {
        if (journey == null) journey = FindFirstObjectByType<SubwayJourney>();
        if (sway == null) sway = FindFirstObjectByType<SubwaySway>();
        if (floorPoint == null) floorPoint = transform;

        runSrc    = MakeBed("Bed_Run", runLoop);
        tunnelSrc = MakeBed("Bed_Tunnel", tunnelLoop);
        idleSrc   = MakeBed("Bed_Idle", idleLoop);
        accelSrc  = MakeOneShot("OneShot_Accel");
        brakeSrc  = MakeOneShot("OneShot_Brake");
        jointSrc  = MakeOneShot("OneShot_RailJoint");

        if (ceilingSpeakers != null)
            foreach (var s in ceilingSpeakers)
            {
                if (s == null) continue;
                s.playOnAwake = false; s.loop = false;
                var lp = s.GetComponent<AudioLowPassFilter>();
                if (lp != null) { speakerLP.Add(lp); speakerLPBase.Add(lp.cutoffFrequency); }

                // 같은 스피커 위치에 경고음 전용 소리 채널 (같은 음색 필터 포함)
                var go = new GameObject("Alert"); go.transform.SetParent(s.transform, false);
                var a = go.AddComponent<AudioSource>();
                a.playOnAwake = false; a.spatialBlend = s.spatialBlend; a.minDistance = s.minDistance; a.maxDistance = s.maxDistance;
                a.rolloffMode = s.rolloffMode; a.dopplerLevel = 0f;
                var shp = s.GetComponent<AudioHighPassFilter>();
                if (shp != null) go.AddComponent<AudioHighPassFilter>().cutoffFrequency = shp.cutoffFrequency;
                if (lp != null) { var alp = go.AddComponent<AudioLowPassFilter>(); alp.cutoffFrequency = lp.cutoffFrequency; speakerLP.Add(alp); speakerLPBase.Add(lp.cutoffFrequency); }
                alertSources.Add(a);
            }

        if (journey != null)
        {
            journey.onDepart.AddListener(OnDepart);
            journey.onNextStationAnnounce.AddListener(i => Announce(journey.Station(i)?.nextAnnouncement));
            journey.onArrivalAnnounce.AddListener(i => Announce(journey.SceneArrivalClip(i)));   // 11/21: 씬 진행이면 짧은 방송
            journey.onBrake.AddListener(OnBrake);
            journey.onDoorsOpen.AddListener(i => Doors(doorOpen, 0f));            // 문 열림: 문 소리만 (차임 없음)
            journey.onDoorClosingAnnounce.AddListener(i => ClosingAnnounce());    // 차임 → '출입문 닫습니다'
            journey.onDoorWarning.AddListener(i => Alert(doorCloseWarning));       // 방송을 끊지 않고 겹쳐서 울림

            // 문 닫힘 안내(차임 + '출입문 닫습니다' 2번)가 경고음 전에 끝까지 나오도록 간격 보장
            float seq = doorClosingSequence != null ? doorClosingSequence.length
                      : (doorOpenChime != null ? doorOpenChime.length + 0.05f : 0f) + (doorClosingVoice != null ? doorClosingVoice.length : 0f);
            if (seq > 0f && journey.closingAnnounceBeforeWarning < seq + 0.5f)
            {
                Debug.Log($"[SubwaySound] 문 닫힘 안내({seq:0.0}초)가 경고음 전에 끝나도록 간격 {journey.closingAnnounceBeforeWarning:0.0} → {seq + 1f:0.0}초");
                journey.closingAnnounceBeforeWarning = seq + 1f;
            }
            journey.onDoorsClose.AddListener(i => Doors(doorClose, DoorCloseDelay()));
        }
        else Debug.LogWarning("[SubwaySound] SubwayJourney 없음 — 바닥 소리만 재생");

        if (sway != null) sway.onRailJoint.AddListener(OnRailJoint);

        if (brightnessSource == null)
            foreach (var v in FindObjectsByType<VideoPlayer>(FindObjectsSortMode.None))
                if (v.name.StartsWith("Video_Window") && v.renderMode == VideoRenderMode.RenderTexture) { brightnessSource = v; break; }
        if (autoTunnel && brightnessSource != null && SystemInfo.supportsAsyncGPUReadback)
            probe = new RenderTexture(16, 9, 0, RenderTextureFormat.ARGB32) { name = "TunnelProbe" };
    }

    void OnDestroy() { if (probe != null) probe.Release(); }

    // ───────────────────────────── 바닥 소리 섞기
    void Update()
    {
        float run = sway != null ? sway.RunAmount : 1f;
        float k = Mathf.SmoothStep(0f, 1f, run);

        UpdateTunnel();
        TunnelMix = Mathf.MoveTowards(TunnelMix, forceTunnel ? 1f : tunnelTarget, Time.deltaTime / Mathf.Max(0.05f, tunnelFadeSeconds));

        float pitch = Mathf.Lerp(runPitch.x, runPitch.y, k);
        if (runSrc)    { runSrc.volume = runVolume * k * (1f - runDuckInTunnel * TunnelMix); runSrc.pitch = pitch; }
        if (tunnelSrc) { tunnelSrc.volume = tunnelVolume * k * TunnelMix; tunnelSrc.pitch = pitch; }
        if (idleSrc)   { idleSrc.volume = idleVolume * (1f - k); }

        // 덜컹 순간 방송이 살짝 묻힘 (빠르게 줄었다가 천천히 회복)
        maskT = Mathf.MoveTowards(maskT, 0f, Time.deltaTime / Mathf.Max(0.05f, maskSeconds));
        // + 터널 굉음 속에서는 방송이 더 작고 먹먹하게
        float mask = Mathf.Pow(10f, -(maskDb * maskT * maskT + tunnelAnnounceDuckDb * TunnelMix * k) / 20f);
        if (ceilingSpeakers != null) foreach (var s in ceilingSpeakers) if (s) s.volume = announceVolume * mask;
        foreach (var a in alertSources) if (a) a.volume = announceVolume * mask;
        for (int i = 0; i < speakerLP.Count; i++)
            if (speakerLP[i]) speakerLP[i].cutoffFrequency = Mathf.Lerp(speakerLPBase[i], Mathf.Min(speakerLPBase[i], tunnelAnnounceLowpass), TunnelMix * k);
    }

    void UpdateTunnel()
    {
        if (probe == null || brightnessSource == null) return;
        if (!brightnessSource.isPlaying) return;           // 정차 중(영상 멈춤)엔 마지막 판단 유지
        probeTimer -= Time.deltaTime;
        if (probeTimer > 0f || probePending) return;
        var src = brightnessSource.targetTexture;
        if (src == null) return;
        probeTimer = 0.25f;
        Graphics.Blit(src, probe);
        probePending = true;
        AsyncGPUReadback.Request(probe, 0, TextureFormat.RGBA32, req =>
        {
            probePending = false;
            if (req.hasError) return;
            var px = req.GetData<Color32>();
            float sum = 0f;
            for (int i = 0; i < px.Length; i++) sum += (0.299f * px[i].r + 0.587f * px[i].g + 0.114f * px[i].b) / 255f;
            Brightness = px.Length > 0 ? sum / px.Length : 1f;
            tunnelTarget = Brightness < darkThreshold ? 1f : 0f;
        });
    }

    // ───────────────────────────── 이벤트
    void OnDepart(int i)
    {
        if (departAccel == null || accelSrc == null) return;
        if (accelFade != null) StopCoroutine(accelFade);
        accelSrc.clip = departAccel; accelSrc.volume = accelVolume; accelSrc.Play();
        accelFade = StartCoroutine(FadeOut(accelSrc, accelFadeStart, accelFadeSeconds, accelVolume));
    }

    void OnBrake(int i)
    {
        if (brakeArrive == null || brakeSrc == null || journey == null) return;
        float delay = Mathf.Max(0f, journey.brakeSeconds - brakeEndBeforeStop - brakeArrive.length);
        brakeSrc.clip = brakeArrive; brakeSrc.volume = brakeVolume;
        brakeSrc.PlayScheduled(AudioSettings.dspTime + delay);
    }

    void OnRailJoint()
    {
        if (maskOnRailJoint) maskT = 1f;
        if (railJointClips != null && railJointClips.Length > 0 && jointSrc != null)
        {
            var c = railJointClips[Random.Range(0, railJointClips.Length)];
            if (c != null) { jointSrc.pitch = Random.Range(0.94f, 1.06f); jointSrc.PlayOneShot(c, railJointVolume * (sway != null ? sway.RunAmount : 1f)); }
        }
    }

    void ClosingAnnounce()
    {
        if (journey != null && journey.SceneStartClosing && doorClosingVoice != null) { Announce(doorClosingVoice); return; }   // 11/21: 씬 시작은 '출입문 닫습니다'부터
        if (doorClosingSequence != null) { Announce(doorClosingSequence); return; }
        Announce(doorOpenChime);                                     // 묶음 파일이 없으면 차임 다음에 목소리를 이어서
        if (doorClosingVoice != null) StartCoroutine(AnnounceAfter(doorClosingVoice, (doorOpenChime != null ? doorOpenChime.length : 0f) + 0.05f));
    }
    IEnumerator AnnounceAfter(AudioClip c, float wait) { yield return new WaitForSeconds(wait); Announce(c); }

    /// <summary>천장 스피커 전부에서 같은 방송을 동시에 시작 (소리 어긋남 방지)</summary>
    public void Announce(AudioClip clip)
    {
        if (clip == null || ceilingSpeakers == null) return;
        double t = AudioSettings.dspTime + 0.05;
        foreach (var s in ceilingSpeakers)
            if (s != null) { s.Stop(); s.clip = clip; s.PlayScheduled(t); }
    }

    /// <summary>경고음 — 방송 채널과 따로 울려서 진행 중인 방송을 끊지 않음</summary>
    public void Alert(AudioClip clip)
    {
        if (clip == null) return;
        double t = AudioSettings.dspTime + 0.05;
        foreach (var a in alertSources) if (a != null) { a.Stop(); a.clip = clip; a.PlayScheduled(t); }
    }

    void Doors(AudioClip clip, float delay)
    {
        if (clip == null || doorSources == null) return;
        foreach (var s in doorSources)
        {
            if (s == null) continue;
            s.clip = clip; s.volume = doorVolume; s.pitch = Random.Range(0.97f, 1.03f);
            s.PlayScheduled(AudioSettings.dspTime + delay + Random.Range(0f, 0.06f)); // 문마다 아주 살짝 어긋나게
        }
    }

    IEnumerator FadeOut(AudioSource s, float after, float seconds, float from)
    {
        yield return new WaitForSeconds(after);
        for (float t = 0f; t < seconds && s.isPlaying; t += Time.deltaTime) { s.volume = from * (1f - t / seconds); yield return null; }
        s.Stop(); s.volume = from;
    }

    /// <summary>문 닫힘 소리를 문이 닫히기 시작한 뒤 몇 초에 틀지 — 소리의 '탁'이 문짝이 맞닿는 순간에 오도록</summary>
    float DoorCloseDelay()
    {
        if (!autoDoorCloseSync) return computedDoorCloseDelay = doorCloseSoundDelay;
        var door = journey != null ? journey.doors : FindFirstObjectByType<SubwayDoorController>();
        var anim = door != null ? door.GetComponent<Animator>() : null;
        float len = 0f;
        if (anim != null && anim.runtimeAnimatorController != null)
            foreach (var c in anim.runtimeAnimatorController.animationClips)
                if (c != null && c.name == "Door_Close") { len = c.length; break; }
        if (len <= 0f) return computedDoorCloseDelay = doorCloseSoundDelay;
        float speed = Mathf.Max(0.01f, door.doorSpeed);
        return computedDoorCloseDelay = Mathf.Max(0f, len / speed * doorContactRatio - doorCloseSoundPeak);
    }

    // ───────────────────────────── 테스트 (플레이 중 컴포넌트 ⋮ 메뉴) — 1분 기다리지 않고 문 싱크 맞추기
    [ContextMenu("테스트: 문 열기 (+소리)")]
    void TestOpen() { var d = journey != null ? journey.doors : FindFirstObjectByType<SubwayDoorController>(); d?.Open(); Doors(doorOpen, 0f); }
    [ContextMenu("테스트: 문 닫기 (+경고음·소리)")]
    void TestClose()
    {
        var d = journey != null ? journey.doors : FindFirstObjectByType<SubwayDoorController>();
        Alert(doorCloseWarning);
        StartCoroutine(CloseAfter(d, journey != null ? journey.doorWarningSeconds : 1f));
    }
    [ContextMenu("테스트: 문 닫힘 전체 순서 (차임→방송→경고음→닫힘)")]
    void TestCloseSequence() { StartCoroutine(CloseSequence()); }
    IEnumerator CloseSequence()
    {
        ClosingAnnounce();
        yield return new WaitForSeconds(journey != null ? journey.closingAnnounceBeforeWarning : 8f);
        TestClose();
    }
    IEnumerator CloseAfter(SubwayDoorController d, float wait)
    {
        yield return new WaitForSeconds(wait);
        d?.Close(); Doors(doorClose, DoorCloseDelay());
        Debug.Log($"[SubwaySound] 문 닫힘 소리 {computedDoorCloseDelay:0.00}초 후 재생 ('탁' = {computedDoorCloseDelay + doorCloseSoundPeak:0.00}초)");
    }

    // ───────────────────────────── 소스 생성
    AudioSource MakeBed(string n, AudioClip clip)
    {
        if (clip == null) return null;
        var s = MakeOneShot(n);
        s.clip = clip; s.loop = true; s.volume = 0f;
        s.time = Random.Range(0f, clip.length * 0.9f);   // 시작 지점을 매번 다르게 → 반복감 감소
        s.Play();
        return s;
    }

    AudioSource MakeOneShot(string n)
    {
        var go = new GameObject(n);
        go.transform.SetParent(floorPoint, false);
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = 0.6f;            // 객차 전체를 감싸는 소리 — 위치감은 약하게
        s.spread = 120f;
        s.minDistance = 4f; s.maxDistance = 25f;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.dopplerLevel = 0f;
        return s;
    }
}
