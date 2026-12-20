using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Video;

/// <summary>
/// 지하철 운행 시간표 (1막 전체의 기준 시계).
/// 시작 = 이전 역에서 막 문 닫고 출발한 순간 → 주행 → 감속·승강장 진입 → 정차·문 열림 → 경고 → 문 닫힘 → 출발 … 반복.
/// 플레이 시간(sessionSeconds)이 끝나는 순간 마지막 역에 정차하도록 역 수·구간 시간을 자동 계산한다.
/// 영상은 이 시계를 따라갈 뿐이라, 영상을 빼거나 바꿔도 운행은 그대로다.
/// 기능 추가(안내방송·경고음·UI 등)는 아래 이벤트에 연결하는 방식으로 — 이 스크립트를 고칠 필요 없음.
/// </summary>
public class SubwayJourney : MonoBehaviour
{
    public enum Phase { Departing, Running, Braking, Stopped, Finished }

    [Serializable] public class StationEvent : UnityEvent<int> { }

    [Serializable]
    public class StationInfo
    {
        public string name = "역삼";
        [Tooltip("안내방송 기준 내리는 문 방향 (현재 모델은 한쪽 문만 열림 — 방송용 정보)")]
        public bool doorsOnRight = true;
        [Tooltip("이번 역 안내방송 — 끝나는 순간이 문 열림 직전에 오도록 자동 배치")] public AudioClip arrivalAnnouncement;
        [Tooltip("출발 후 방송 — 다음 역 안내 또는 역 사이 안전 안내 (이 역으로 출발한 직후 재생)")] public AudioClip nextAnnouncement;
        [Tooltip("11/21: 씬 단위 진행용 짧은 '이번 역은' (한국어 부분만) — 성공 뒤 이 방송이 끝나자마자 문이 열림. 비우면 긴 방송")] public AudioClip arrivalAnnouncementShort;
        [Tooltip("이 역으로 가는 구간에 보여줄 창밖 영상 구간(초). x=시작, y=끝. 여러 개면 순서대로 이어 재생. 비우면 영상을 그냥 이어서 재생")]
        public List<Vector2> videoRanges = new List<Vector2>();
    }

    [Header("씬 단위 진행 (11/21)")]
    [Tooltip("켜면 시간표 대신 SubwayScenes(씬 진행 관리)가 운행을 지휘: 씬 시작 = 역 출발, 인터랙션 성공까지 계속 주행(창밖 반복), 성공하면 '이번 역은' 방송 → 감속 → 정차·문 열림")]
    public bool sceneDriven = false;
    [Tooltip("씬 진행: 출발 후 몇 초 뒤 '다음 역은' 방송 (11/21: 3초는 승강장을 빠져나가자마자라 어색 → 승강장을 다 벗어나고 주행이 안정된 뒤)")]
    public float sceneNextAnnounceDelay = 12f;

    [Header("플레이 시간")]
    [Tooltip("1막 플레이 시간(초). 이 시간에 맞춰 마지막 역에 정차하며 끝남. 0 = 끝없이 반복")]
    public float sessionSeconds = 300f;

    [Header("역 간격 (실제 2호선은 역당 약 2분 — 게임용으로 압축)")]
    [Tooltip("역과 역 사이 주행 시간 기준값(초) — 가속·감속 포함")] public float runSeconds = 60f;
    [Tooltip("구간마다 ±몇 초 랜덤 차이 (합계는 플레이 시간에 맞춰 보정됨)")] public float runJitter = 8f;
    [Tooltip("정차 시간(초) — 문 열림부터 다시 출발할 때까지")] public float dwellSeconds = 20f;
    [Tooltip("출발 가속 시간(초) — 흔들림·승강장 빠져나감")] public float accelSeconds = 6f;
    [Tooltip("도착 감속 시간(초) — 흔들림 감소·승강장 진입")] public float brakeSeconds = 10f;
    [Tooltip("문 닫힘 경고음 시작 → 문이 닫히기 시작할 때까지(초). 경고음은 문 닫히는 동안 계속 울림")] public float doorWarningSeconds = 1f;
    [Tooltip("정차 → 문 열림까지(초). 문 열림 차임·문 소리가 이때 남")] public float doorOpenDelay = 1f;
    [Tooltip("문 닫히는 애니메이션 시간(초)")] public float doorCloseSeconds = 2f;

    [Header("안내방송 타이밍")]
    [Tooltip("출발 후 몇 초 뒤 출발 후 방송")] public float nextAnnounceAfterDepart = 3f;
    [Tooltip("(이번 역 방송 파일이 없을 때만) 감속 시작 몇 초 전 '이번 역은…'")] public float arrivalAnnounceBeforeBrake = 12f;
    [Tooltip("이번 역 방송이 끝나고 문이 열리기까지(초) — 원본 방송 기준 약 0.8초")] public float arrivalEndBeforeDoorOpen = 0.8f;
    [Tooltip("출발 후 방송과 이번 역 방송 사이 최소 간격(초)")] public float announceGap = 2f;
    [Tooltip("방송이 길어 주행 시간 안에 안 들어가는 구간은 주행 시간을 자동으로 늘림 (끄면 방송이 겹칠 수 있음)")]
    public bool fitRunToAnnouncements = true;
    [Tooltip("문 닫힘 안내(차임 + '출입문 닫습니다', 약 7초) 시작 → 경고음까지(초). 7초 + 텀 1초")] public float closingAnnounceBeforeWarning = 8f;

    [Header("노선 (2호선 예시 — 자유롭게 추가·수정)")]
    public List<StationInfo> stations = new List<StationInfo>
    {
        new StationInfo { name = "강남" }, new StationInfo { name = "역삼" }, new StationInfo { name = "선릉" },
        new StationInfo { name = "삼성" }, new StationInfo { name = "종합운동장" }, new StationInfo { name = "잠실새내" },
        new StationInfo { name = "잠실" },
    };
    [Tooltip("시작할 때 막 떠난 역의 번호 (0 = 목록 첫 역). 다음 역은 그 다음 번호")]
    public int departedStationIndex = 0;

    [Header("승강장 연출")]
    [Tooltip("비우면 씬의 StationRoot 자동 연결")] public Transform stationRoot;
    [Tooltip("열차 진행 방향 (승강장은 이 방향 앞에서 들어와 뒤로 빠져나감)")] public Vector3 travelDirection = Vector3.forward;
    [Tooltip("감속 시작 시 승강장까지 거리(m)")] public float approachDistance = 60f;
    [Tooltip("주행 중 승강장 숨기기 (성능)")] public bool hideStationWhileRunning = true;

    [Header("문 쪽 창 (영상 → 실제 승강장 전환)")]
    [Tooltip("창밖 영상을 유리 대신 객차 바깥 판(SubwayWindowBackdrop)에 띄우는 방식 — 켜면 창 유리는 항상 투명, 역에서는 승강장이 영상 판을 가림")]
    public bool useVideoBackdrop = false;
    [Tooltip("승강장 쪽 창 재질 이름(앞부분). 여러 개면 쉼표로 구분 — 예: Windows_R,Window_R")]
    public string doorWindowMaterialName = "Windows_R,Window_R";
    [Tooltip("승강장이 이 거리(m) 안에 들어오면 창 영상을 지우고 실제 승강장을 보여줌")] public float windowRevealDistance = 14f;
    [Tooltip("켜면 승강장 모델 길이로 위 거리를 자동 계산 (승강장이 창을 다 가리는 동안만 전환 → 출발·도착 때 빈 배경이 안 보이게)")]
    public bool autoRevealFromStation = true;
    public float windowFadeSeconds = 1f;

    [Header("창밖 영상 (없어도 됨)")]
    [Tooltip("비우면 Videos 아래 Video_Window_* 자동 연결")] public VideoPlayer[] sceneryVideos;
    [Tooltip("영상 중 반복 재생할 구간(초). 끝=0이면 전체. 역 장면이 섞인 영상에서 주행 구간만 쓰기용")]
    public float videoLoopStart = 0f, videoLoopEnd = 0f;
    public bool pauseVideosWhenStopped = true;
    [Tooltip("정차 중 창밖 영상을 이 시간(초)의 장면으로 바꿔 멈춤 — 승강장 반대편 창에 터널(어두운 벽)이 보이게. -1 = 끄기 (10/27: 189초 = 좌우 영상 모두 터널 구간)")]
    public float stoppedVideoTime = 189f;
    [Tooltip("열차 속도에 맞춰 영상 재생 속도를 바꾸고, 역마다 정한 영상 구간(videoRanges)만 재생 — 감속하면 창밖도 느려지고 정차하면 멈춤")]
    public bool syncVideoToTrain = true;
    [Tooltip("구간 길이를 주행 시간에 맞출 때 허용하는 기본 재생 속도 범위 (너무 빠르거나 느려 보이지 않게)")]
    public Vector2 videoSpeedRange = new Vector2(0.7f, 1.35f);
    [Tooltip("영상 비율이 창(렌더텍스처)과 다를 때 — FitVertically = 비율 유지, 양옆 잘라냄(권장)")]
    public VideoAspectRatio videoAspect = VideoAspectRatio.FitVertically;

    [Header("창에 보이는 영상 범위 (거리감 조절)")]
    [Tooltip("1 = 기본. 1보다 작으면 확대(가깝게), 크면 축소(멀게 — 더 넓은 범위가 보임)")]
    [Range(0.3f, 2f)] public float windowVideoZoom = 1f;
    [Tooltip("영상 위치 이동 (x 좌우, y 상하)")] public Vector2 windowVideoOffset = Vector2.zero;
    [Tooltip("창밖 영상이 나오는 창 재질 이름 (쉼표로 구분)")] public string windowVideoMaterialNames = "Windows_R,Window_R,Windows_L";

    [Header("연결 (비우면 자동)")]
    public SubwaySway sway;
    public SubwayDoorController doors;

    [Header("이벤트 — 사운드·UI 연결용 (int = 역 번호)")]
    public StationEvent onDepart;               // 출발 (가속 시작)
    public StationEvent onNextStationAnnounce;  // '다음 역은 ○○' (출발 후)
    public StationEvent onArrivalAnnounce;      // '이번 역은 ○○' (감속 전)
    public StationEvent onBrake;                // 감속 시작
    public StationEvent onArrive;               // 정차
    public StationEvent onDoorsOpen;            // 문 열림
    public StationEvent onDoorClosingAnnounce = new StationEvent();  // 차임 → '출입문 닫습니다'
    public StationEvent onDoorWarning;          // 문 닫힘 경고음
    public StationEvent onDoorsClose;           // 문 닫힘
    public StationEvent onSessionEnd;           // 플레이 종료 (마지막 역 정차)

    // ── 밖에서 읽을 수 있는 상태 (UI·관람객 화면용)
    public Phase CurrentPhase { get; private set; } = Phase.Departing;
    public float SessionTime { get; private set; }
    public float TimeRemaining => sessionSeconds > 0 ? Mathf.Max(0, PlannedTotalSeconds - SessionTime) : -1f;
    /// <summary>방송 길이에 맞춰 늘어난 구간까지 반영한 실제 플레이 시간(초)</summary>
    public float PlannedTotalSeconds { get; private set; }
    public int NextStationIndex { get; private set; }
    public string NextStationName => StationName(NextStationIndex);
    public int PlannedStops => plan.Count;

    readonly List<float> plan = new List<float>();
    Vector3 stationStopPos;
    // 승강장 쪽 창 전부(옆 창 + 문 창) — 각 렌더러의 실행용 재질 사본
    readonly List<Material> windowMats = new List<Material>();
    readonly List<Color> windowBases = new List<Color>(), windowEmissions = new List<Color>();
    float windowAlpha = 1f, windowTarget = 1f;
    List<Vector2> vRanges; int vRange; float vBaseSpeed = 1f;
    float appliedZoom = -1f; Vector2 appliedOffset = new Vector2(-99, -99);
    readonly List<(Renderer r, int i)> videoSlots = new List<(Renderer, int)>();

    public string StationName(int i) => stations.Count == 0 ? "" : stations[Mod(i, stations.Count)].name;
    public StationInfo Station(int i) => stations.Count == 0 ? null : stations[Mod(i, stations.Count)];
    static int Mod(int a, int n) => ((a % n) + n) % n;

    void Start()
    {
        AutoWire();
        BuildPlan();
        if (sway != null) { sway.accelSeconds = accelSeconds; sway.brakeSeconds = brakeSeconds; sway.SetImmediate(false); }
        if (stationRoot != null) stationStopPos = stationRoot.position;
        if (autoRevealFromStation) ComputeRevealDistance();
        SetupWindow();
        SetupVideoSlots();
        if (sceneryVideos != null) foreach (var vp in sceneryVideos) if (vp != null) vp.aspectRatio = videoAspect;
        NextStationIndex = departedStationIndex + 1;
        if (sceneDriven) { CurrentPhase = Phase.Stopped; return; }   // 씬 진행 관리가 SceneDepart()로 출발시킴
        StartCoroutine(Journey());
    }

    // ───────────────────────────── 씬 단위 진행 (11/21)
    Coroutine sceneRun; bool sceneGo, sceneArrive; float sceneBrakeDelay;
    /// 정차해서 문이 열려 있는 상태 (씬 끝 판단용)
    public bool DoorsOpen { get; private set; }
    /// 씬 시작 때의 문 닫힘 안내 중 (차임 없이 목소리만)
    public bool SceneStartClosing { get; private set; }

    /// 블랙아웃 중 호출: 문을 닫고 승강장을 정차 위치에 둔 채 대기 → SceneGo() 순간 fromStation역을 출발
    public void SceneDepart(int fromStation)
    {
        if (sceneRun != null) StopCoroutine(sceneRun);
        // 11/21 4차: 카드가 떠 있는 동안 문이 열린 채 정차 → 출발 신호로 '출입문 닫습니다' → 경고음 → 문 닫힘 → 출발
        if (!DoorsOpen) { doors?.Open(); DoorsOpen = true; }
        sceneGo = false; sceneArrive = false;
        NextStationIndex = fromStation + 1;
        CurrentPhase = Phase.Stopped;
        sway?.SetImmediate(false);
        if (stationRoot != null) { stationRoot.gameObject.SetActive(true); stationRoot.position = stationStopPos; }
        windowTarget = 0f;
        if (sceneryVideos != null) { vRanges = null; if (stoppedVideoTime >= 0f) SeekVideos(stoppedVideoTime); PauseVideos(); }   // 11/21: 정차 중 반대편 창 = 터널 벽, 멈춤
        sceneRun = StartCoroutine(SceneSegment(NextStationIndex));
    }
    /// 화면이 밝아지는 순간 호출 → 출발
    public void SceneGo() => sceneGo = true;
    /// 인터랙션 성공 → 지금 '이번 역은' 방송, brakeDelay초 뒤 감속 → 정차·문 열림
    /// (11/21) 반응 연출 시간(minDelay)과 '이번 역은' 방송 길이 중 긴 쪽에 맞춰 감속 시작 → 방송이 끝나고 약 0.8초 뒤 문 열림
    public void SceneArrive(float minDelay = 4f)
    {
        float needed = Len(SceneArrivalClip(NextStationIndex)) + arrivalEndBeforeDoorOpen - doorOpenDelay - brakeSeconds;
        sceneArrive = true; sceneBrakeDelay = Mathf.Max(minDelay, needed);
    }
    /// 씬 단위 진행이면 짧은 방송(있으면), 아니면 원래 방송
    public AudioClip SceneArrivalClip(int i)
    {
        var s = Station(i); if (s == null) return null;
        return sceneDriven && s.arrivalAnnouncementShort != null ? s.arrivalAnnouncementShort : s.arrivalAnnouncement;
    }

    IEnumerator SceneSegment(int next)
    {
        while (!sceneGo) yield return null;
        if (DoorsOpen)
        {
            // 11/21: 씬 시작은 차임 없이 '출입문 닫습니다'부터 (SubwaySoundDirector가 SceneStartClosing을 보고 목소리만 재생)
            var sd = FindFirstObjectByType<SubwaySoundDirector>();
            float voice = sd != null && sd.doorClosingVoice != null ? sd.doorClosingVoice.length : 4f;
            SceneStartClosing = true;
            onDoorClosingAnnounce?.Invoke(next);
            SceneStartClosing = false;
            yield return new WaitForSeconds(voice + 0.6f);
            onDoorWarning?.Invoke(next);
            yield return new WaitForSeconds(doorWarningSeconds);
            doors?.Close(); DoorsOpen = false;
            onDoorsClose?.Invoke(next);
            yield return new WaitForSeconds(doorCloseSeconds);
        }
        float run = Mathf.Max(runSeconds, RequiredRun(next));   // 창밖 영상 속도 계산용 기준 길이
        CurrentPhase = Phase.Departing;
        sway?.SetRunning(true);
        ResumeVideos();
        onDepart?.Invoke(next);
        BeginVideoSegment(next, run);
        StartCoroutine(StationDepart());
        StartCoroutine(InvokeAfter(sceneNextAnnounceDelay, () => { if (!sceneArrive) onNextStationAnnounce?.Invoke(next); }));   // 11/21: 그 전에 해결했으면 건너뜀 ('이번 역은'이 이미 나오는 중)
        yield return new WaitForSeconds(accelSeconds);
        CurrentPhase = Phase.Running;
        while (!sceneArrive) yield return null;               // 성공할 때까지 계속 주행 (창밖은 구간 반복)
        onArrivalAnnounce?.Invoke(next);
        yield return new WaitForSeconds(sceneBrakeDelay);
        CurrentPhase = Phase.Braking;
        sway?.SetRunning(false);
        onBrake?.Invoke(next);
        yield return StationArrive();
        CurrentPhase = Phase.Stopped;
        if (stoppedVideoTime >= 0f && sceneryVideos != null) { vRanges = null; SeekVideos(stoppedVideoTime); }
        if (pauseVideosWhenStopped) PauseVideos();
        onArrive?.Invoke(next);
        yield return new WaitForSeconds(doorOpenDelay);
        doors?.Open();
        DoorsOpen = true;
        onDoorsOpen?.Invoke(next);
        sceneRun = null;
    }

    void Update()
    {
        if (CurrentPhase != Phase.Finished) SessionTime += Time.deltaTime;

        // 창 영상 페이드
        float glassTarget = useVideoBackdrop ? 0f : windowTarget;   // 바깥 판 방식: 유리는 항상 투명
        if (windowMats.Count > 0 && !Mathf.Approximately(windowAlpha, glassTarget))
        {
            windowAlpha = Mathf.MoveTowards(windowAlpha, glassTarget, Time.deltaTime / Mathf.Max(0.01f, windowFadeSeconds));
            for (int i = 0; i < windowMats.Count; i++)
            {
                var c = windowBases[i]; c.a = windowAlpha; windowMats[i].SetColor("_BaseColor", c);
                windowMats[i].SetColor("_EmissionColor", windowEmissions[i] * windowAlpha);
            }
        }
        UpdateVideoSync();
        if (!Mathf.Approximately(appliedZoom, windowVideoZoom) || appliedOffset != windowVideoOffset) ApplyWindowVideoTransform();

        // 영상 구간 반복 (역별 구간을 쓰지 않을 때만)
        if (vRanges == null && videoLoopEnd > videoLoopStart && sceneryVideos != null)
            foreach (var vp in sceneryVideos)
                if (vp != null && vp.isPlaying && vp.time > videoLoopEnd) vp.time = videoLoopStart;
    }

    // ───────────────────────────── 시간표 계산
    void BuildPlan()
    {
        plan.Clear();
        if (sceneDriven) { PlannedTotalSeconds = 0f; Debug.Log("[SubwayJourney] 씬 단위 진행 — 시간표 없이 SubwayScenes가 출발·도착을 지휘"); return; }
        float minRun = accelSeconds + brakeSeconds + 4f;
        if (sessionSeconds <= 0f) return; // 무한 모드: 구간마다 즉석 계산
        int n = Mathf.Max(1, Mathf.RoundToInt((sessionSeconds + dwellSeconds) / (runSeconds + dwellSeconds)));
        float totalRun = sessionSeconds - (n - 1) * dwellSeconds;
        while (n > 1 && totalRun / n < minRun) { n--; totalRun = sessionSeconds - (n - 1) * dwellSeconds; }
        // 랜덤 차이를 주고 합계를 플레이 시간에 맞게 보정
        float sum = 0f;
        for (int i = 0; i < n; i++) { float r = runSeconds + UnityEngine.Random.Range(-runJitter, runJitter); plan.Add(r); sum += r; }
        for (int i = 0; i < n; i++) plan[i] = Mathf.Max(minRun, plan[i] * totalRun / sum);

        // 방송이 긴 구간만 주행 시간 연장 (다른 구간은 그대로 → 전체 시간이 그만큼 늘어남)
        var log = new System.Text.StringBuilder();
        float total = 0f;
        for (int i = 0; i < n; i++)
        {
            int st = departedStationIndex + 1 + i;
            float need = RequiredRun(st);
            if (fitRunToAnnouncements && need > plan[i]) plan[i] = need;
            total += plan[i] + doorOpenDelay + (i < n - 1 ? dwellSeconds : 0f);
            log.Append($"\n  {i + 1}. {StationName(st)} — 주행 {plan[i]:0.0}초" + (need > 0 ? $" (방송에 필요한 최소 {need:0.0}초)" : ""));
        }
        PlannedTotalSeconds = total;
        Debug.Log($"[SubwayJourney] {n}개 역 정차, 전체 {Mathf.FloorToInt(total / 60)}분 {total % 60:00}초 (목표 {sessionSeconds}초){log}");
    }

    float RunTime(int i) => i < plan.Count ? plan[i] : Mathf.Max(RequiredRun(departedStationIndex + 1 + i), runSeconds + UnityEngine.Random.Range(-runJitter, runJitter));

    static float Len(AudioClip c) => c != null ? c.length : 0f;

    /// <summary>출발 후 방송 → (간격) → 이번 역 방송이 문 열림 직전에 끝나도록 하는 데 필요한 최소 주행 시간</summary>
    float RequiredRun(int st)
    {
        var s = Station(st); if (s == null) return 0f;
        float dep = Len(s.nextAnnouncement), arr = Len(s.arrivalAnnouncement);
        if (dep <= 0f && arr <= 0f) return 0f;
        float depEnd = dep > 0f ? nextAnnounceAfterDepart + dep + announceGap : accelSeconds;
        return Mathf.Max(accelSeconds + brakeSeconds + 4f, depEnd + arr + arrivalEndBeforeDoorOpen - doorOpenDelay);
    }

    /// <summary>구간 시작부터 '이번 역은' 방송을 시작할 시각(초)</summary>
    float ArrivalAnnounceAt(int st, float run)
    {
        float arr = Len(Station(st)?.arrivalAnnouncement);
        if (arr > 0f) return Mathf.Max(0f, run + doorOpenDelay - arrivalEndBeforeDoorOpen - arr);
        return Mathf.Max(accelSeconds, run - brakeSeconds - arrivalAnnounceBeforeBrake);
    }
    bool IsLastStop(int i) => sessionSeconds > 0f && i >= plan.Count - 1;

    // ───────────────────────────── 운행
    IEnumerator Journey()
    {
        for (int i = 0; ; i++)
        {
            int next = NextStationIndex;
            float run = RunTime(i);

            // 1) 출발 (시작 시에도 '막 떠난 역'이 빠져나가는 모습부터)
            CurrentPhase = Phase.Departing;
            sway?.SetRunning(true);
            ResumeVideos();
            onDepart?.Invoke(next);
            BeginVideoSegment(next, run);
            StartCoroutine(StationDepart());
            StartCoroutine(InvokeAfter(nextAnnounceAfterDepart, () => onNextStationAnnounce?.Invoke(next)));

            // 이번 역 방송: 끝나는 순간이 문 열림 직전이 되도록 거꾸로 계산해 예약 (감속 중에도 계속 나옴)
            StartCoroutine(InvokeAfter(ArrivalAnnounceAt(next, run), () => onArrivalAnnounce?.Invoke(next)));

            // 2) 주행 → 감속
            yield return new WaitForSeconds(accelSeconds);
            CurrentPhase = Phase.Running;
            yield return new WaitForSeconds(Mathf.Max(0f, run - accelSeconds - brakeSeconds));

            CurrentPhase = Phase.Braking;
            sway?.SetRunning(false);
            onBrake?.Invoke(next);
            yield return StationArrive();

            // 3) 정차·문 열림
            CurrentPhase = Phase.Stopped;
            if (stoppedVideoTime >= 0f && sceneryVideos != null) { vRanges = null; SeekVideos(stoppedVideoTime); }   // 반대편 창 = 터널 벽
            if (pauseVideosWhenStopped) PauseVideos();
            onArrive?.Invoke(next);
            yield return new WaitForSeconds(doorOpenDelay);
            doors?.Open();
            onDoorsOpen?.Invoke(next);

            if (IsLastStop(i))
            {
                CurrentPhase = Phase.Finished;
                onSessionEnd?.Invoke(next);
                Debug.Log($"[SubwayJourney] 플레이 종료 — {StationName(next)}역 정차");
                yield break;
            }

            // 4) 대기 → '출입문 닫습니다' → 경고음 → 문 닫힘(경고음 계속) → 다음 구간
            float warnAt = Mathf.Max(0f, dwellSeconds - doorWarningSeconds - doorCloseSeconds);
            float voiceAt = Mathf.Max(0f, warnAt - closingAnnounceBeforeWarning);
            yield return new WaitForSeconds(voiceAt);
            onDoorClosingAnnounce?.Invoke(next);
            yield return new WaitForSeconds(warnAt - voiceAt);
            onDoorWarning?.Invoke(next);
            yield return new WaitForSeconds(doorWarningSeconds);
            doors?.Close();
            onDoorsClose?.Invoke(next);
            yield return new WaitForSeconds(doorCloseSeconds);

            NextStationIndex = next + 1;
        }
    }

    IEnumerator InvokeAfter(float sec, Action a) { yield return new WaitForSeconds(sec); a(); }

    // ───────────────────────────── 승강장 이동 (등가속 운동)
    IEnumerator StationArrive()
    {
        if (stationRoot == null) { yield return new WaitForSeconds(brakeSeconds); yield break; }
        stationRoot.gameObject.SetActive(true);
        var dir = travelDirection.normalized;
        for (float t = 0f; t < brakeSeconds; t += Time.deltaTime)
        {
            float k = 1f - t / brakeSeconds;
            float d = approachDistance * k * k;               // 감속: 처음엔 빠르게, 정차 직전 천천히
            stationRoot.position = stationStopPos + dir * d;
            windowTarget = d < windowRevealDistance ? 0f : 1f;
            yield return null;
        }
        stationRoot.position = stationStopPos;
        windowTarget = 0f;
    }

    IEnumerator StationDepart()
    {
        if (stationRoot == null) yield break;
        stationRoot.gameObject.SetActive(true);
        var dir = travelDirection.normalized;
        float dur = accelSeconds * 1.6f;                       // 가속이 끝난 뒤에도 조금 더 빠져나감
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = t / accelSeconds;
            float d = approachDistance * k * k;                // 가속: 처음엔 천천히, 점점 빠르게
            stationRoot.position = stationStopPos - dir * d;
            windowTarget = d < windowRevealDistance ? 0f : 1f;
            yield return null;
        }
        windowTarget = 1f;
        if (hideStationWhileRunning) stationRoot.gameObject.SetActive(false);
    }

    // ───────────────────────────── 영상·창
    /// <summary>승강장이 창을 가리고 있는 동안(정차·진입 직전·출발 직후) true — 바깥 영상 판을 숨기는 데 사용</summary>
    public bool PlatformCoversWindows => windowTarget < 0.5f;

    void ComputeRevealDistance()
    {
        var car = sway != null ? sway.transform.root : (doors != null ? doors.transform.root : null);
        if (stationRoot == null || car == null) return;
        var dir = travelDirection.normalized;
        float Half(Transform root)
        {
            float mn = float.MaxValue, mx = float.MinValue;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r.name.StartsWith("Backdrop") || r.name.StartsWith("NextCar")) continue;
                var b = r.bounds;
                for (int c = 0; c < 8; c++)
                {
                    var p = b.center + Vector3.Scale(b.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                    float v = Vector3.Dot(p - root.position, dir); mn = Mathf.Min(mn, v); mx = Mathf.Max(mx, v);
                }
            }
            return mn < mx ? (mx - mn) * 0.5f : 0f;
        }
        bool was = stationRoot.gameObject.activeSelf; stationRoot.gameObject.SetActive(true);
        float st = Half(stationRoot), cr = Half(car);
        stationRoot.gameObject.SetActive(was);
        if (st > 0f && cr > 0f)
        {
            windowRevealDistance = Mathf.Max(0.5f, st - cr);
            Debug.Log($"[SubwayJourney] 승강장 길이 {st * 2:0.0}m, 객차 {cr * 2:0.0}m → 창 전환 거리 {windowRevealDistance:0.0}m");
        }
    }

    // ───────────────────────────── 창밖 영상 ↔ 열차 속도 싱크 (10/25)
    void BeginVideoSegment(int st, float run)
    {
        var r = Station(st)?.videoRanges;
        if (!syncVideoToTrain || r == null || r.Count == 0 || sceneryVideos == null || sceneryVideos.Length == 0) { vRanges = null; return; }
        vRanges = r; vRange = 0;
        float total = 0f; foreach (var v in r) total += Mathf.Max(0f, v.y - v.x);
        // 가속·감속 구간은 절반 속도로 친다 → 실제로 영상이 '흘러가는' 시간
        float eff = Mathf.Max(1f, run - 0.5f * accelSeconds - 0.5f * brakeSeconds);
        vBaseSpeed = Mathf.Clamp(total / eff, videoSpeedRange.x, videoSpeedRange.y);
        SeekVideos(r[0].x);
        Debug.Log($"[SubwayJourney] {StationName(st)} 구간 영상 {string.Join(", ", r.ConvertAll(v => $"{v.x:0}~{v.y:0}초"))} · 기본 재생 속도 {vBaseSpeed:0.00}배");
    }

    float pendingSeek = -1f;
    float seekTarget = -1f, seekTimer, resyncCooldown;
    void SeekVideos(float t)
    {
        bool allReady = true;
        foreach (var vp in sceneryVideos) if (vp != null) { if (vp.isPrepared) vp.time = t; else allReady = false; }
        pendingSeek = allReady ? -1f : t;   // 아직 준비 안 된 영상은 준비되는 대로 이동
        seekTarget = t; seekTimer = 0f;     // 이동이 끝날 때까지 구간 끝 판정 보류 (10/25 수정: 끝 판정이 이동 중에 반복돼 영상이 멈춰 있던 문제)
    }

    void UpdateVideoSync()
    {
        if (vRanges == null || sceneryVideos == null || sceneryVideos.Length == 0) return;
        if (pendingSeek >= 0f) SeekVideos(pendingSeek);
        float k = sway != null ? Mathf.SmoothStep(0f, 1f, sway.RunAmount) : 1f;
        VideoPlayer master = null;
        foreach (var vp in sceneryVideos)
        {
            if (vp == null) continue;
            if (master == null) master = vp;
            if (vp.canSetPlaybackSpeed) vp.playbackSpeed = Mathf.Max(0.05f, vBaseSpeed * k);
        }
        if (master == null || !master.isPlaying) return;

        // 이동(seek) 중이면 끝날 때까지 기다림
        if (seekTarget >= 0f)
        {
            seekTimer += Time.deltaTime;
            bool arrived = true;
            foreach (var vp in sceneryVideos) if (vp != null && System.Math.Abs(vp.time - seekTarget) > 1.5) arrived = false;
            if (!arrived && seekTimer < 3f) return;
            seekTarget = -1f;
        }

        var cur = vRanges[vRange];
        double t = master.time;
        if (t > cur.y && t < cur.y + 3f)                 // 구간 끝에 자연스럽게 도달 → 다음 구간
        {
            vRange = (vRange + 1) % vRanges.Count;
            SeekVideos(vRanges[vRange].x);
            return;
        }
        if (t < cur.x - 3f || t >= cur.y + 3f)           // 구간 밖(영상 끝에서 처음으로 돌아감 등) → 구간 시작으로
        {
            SeekVideos(cur.x);
            return;
        }
        // 좌우 영상이 벌어지면 맞춤 (1초에 한 번까지만)
        resyncCooldown -= Time.deltaTime;
        if (resyncCooldown > 0f) return;
        foreach (var vp in sceneryVideos)
            if (vp != null && vp != master && System.Math.Abs(vp.time - t) > 0.4) { vp.time = t; resyncCooldown = 1f; }
    }

    void SetupVideoSlots()
    {
        videoSlots.Clear();
        var names = windowVideoMaterialNames.Split(',');
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                foreach (var n in names)
                    if (n.Trim().Length > 0 && mats[i].name.StartsWith(n.Trim())) { videoSlots.Add((r, i)); break; }
            }
        }
    }

    /// <summary>창 재질의 영상 확대·위치(타일링/오프셋)를 재질 원본은 건드리지 않고 렌더러별로 적용</summary>
    void ApplyWindowVideoTransform()
    {
        appliedZoom = windowVideoZoom; appliedOffset = windowVideoOffset;
        float z = Mathf.Max(0.05f, windowVideoZoom);
        var st = new Vector4(z, z, 0.5f - 0.5f * z + windowVideoOffset.x, 0.5f - 0.5f * z + windowVideoOffset.y);
        var mpb = new MaterialPropertyBlock();
        foreach (var (r, i) in videoSlots)
        {
            if (r == null) continue;
            r.GetPropertyBlock(mpb, i);
            mpb.SetVector("_BaseMap_ST", st);
            r.SetPropertyBlock(mpb, i);
        }
    }

    void ResumeVideos() { if (sceneryVideos != null) foreach (var v in sceneryVideos) if (v != null && !v.isPlaying) v.Play(); }
    void PauseVideos()  { if (sceneryVideos != null) foreach (var v in sceneryVideos) if (v != null && v.isPlaying) v.Pause(); }

    /// <summary>
    /// 승강장 쪽 창(재질 이름이 doorWindowMaterialName으로 시작 — 옆 창·문 창 모두)을 전부 찾아 투명 전환 가능하게 만든다.
    /// (10/25 수정: 예전엔 처음 찾은 렌더러 1개만 바꾸고 멈춰서 가운데 문 한쪽 창에만 역이 보였음)
    /// </summary>
    void SetupWindow()
    {
        var bd = FindFirstObjectByType<SubwayWindowBackdrop>();
        if (bd != null && bd.isActiveAndEnabled) useVideoBackdrop = true;
        var names = (useVideoBackdrop ? doorWindowMaterialName + "," + windowVideoMaterialNames : doorWindowMaterialName).Split(',');
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                bool match = false;
                foreach (var n in names) if (n.Trim().Length > 0 && mats[i].name.StartsWith(n.Trim())) match = true;
                if (!match) continue;
                var m = new Material(mats[i]) { name = mats[i].name + " (Runtime)" };
                // 투명 모드로 전환 (실행 중 사본만 바꾸므로 원본 재질은 그대로)
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                if (windowMats.Contains(mats[i])) continue;
                windowMats.Add(m);
                windowBases.Add(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white);
                windowEmissions.Add(m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black);
                mats[i] = m; changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
        if (windowMats.Count == 0) Debug.LogWarning($"[SubwayJourney] 승강장 쪽 창 재질 '{doorWindowMaterialName}'을 찾지 못함 — 창 전환 없이 진행");
        else Debug.Log($"[SubwayJourney] 승강장 쪽 창 {windowMats.Count}개 연결 (역 도착 시 투명 → 실제 승강장 보임)");
    }

    void AutoWire()
    {
        if (sway == null) sway = FindFirstObjectByType<SubwaySway>();
        if (doors == null) doors = FindFirstObjectByType<SubwayDoorController>();
        if (stationRoot == null) { var s = GameObject.Find("StationRoot"); if (s != null) stationRoot = s.transform; }
        if (sceneryVideos == null || sceneryVideos.Length == 0)
        {
            var list = new List<VideoPlayer>();
            foreach (var v in FindObjectsByType<VideoPlayer>(FindObjectsSortMode.None))
                if (v.name.StartsWith("Video_Window")) list.Add(v);
            sceneryVideos = list.ToArray();
        }
    }
}
