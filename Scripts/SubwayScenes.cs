using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 11/21: 1막 지하철을 '씬(장면)' 단위로 진행 — 한 씬 = 한 역 구간 = 인터랙션 하나.
///  흐름(씬마다): 블랙아웃 + 미션 카드 → (앉아서 시작하는 씬이면 앉을 때까지) → 플레이어를 그 씬 좌석으로 옮김 → 화면 밝아짐·역 출발
///             → 해결하면 반응 연출 뒤 / 제한 시간이 넘으면 해결 못 한 채로 → '이번 역은' 방송·감속·정차·문 열림 → 블랙아웃 → 다음 씬 (결과는 results에)
///  · 위치 기준은 '실제 의자': 첫 씬에서 앉은 순간의 머리 위치를 의자 자리로 기억하고, 씬마다 그 자리가 게임 속 좌석에 오도록 객차를 맞춤
///    → 플레이어가 일어나 걸어 다녀도 다음 씬에서 실제 의자 = 게임 속 의자
///  · 컨트롤러 이동(텔레포트·회전·미끄러지기)은 꺼 둠. 높이는 바닥에 고정(중력 없음) → 바닥 밑으로 떨어질 수 없음
///  · 의자 자리에서 maxRoam(m) 넘게 벗어나면 화면이 서서히 어두워짐
///  · 씬 추가: scenes 목록에 한 줄 (인터랙션 스크립트는 ISubwayPuzzle 구현)
///  · 테스트: Play 중 N 키 또는 ⋮ '테스트: 지금 씬 성공 처리'
/// </summary>
public class SubwayScenes : MonoBehaviour
{
    [Serializable]
    public class SceneDef
    {
        public string title = "#1";
        [TextArea(3, 10)] public string mission = "";
        [Tooltip("이 씬에서 실제 의자가 놓일 게임 속 좌석 (위치 = 앉은 머리 아래, 앞쪽 = 바라볼 방향)")] public Transform seat;
        [Tooltip("켜면 시작 전 '의자에 앉아 주세요' — 앉으면(또는 seatWaitMax초 뒤) 시작")] public bool seated = true;
        [Tooltip("이 씬을 막 출발하는 역 번호 (SubwayJourney 역 목록 기준, 0 = 홍대입구)")] public int fromStation = 0;
        [Tooltip("인터랙션 (ISubwayPuzzle 구현 스크립트). 비우면 제한 시간이나 N 키로만 넘어감")] public MonoBehaviour puzzle;
        [Tooltip("이 씬이 아닐 때(해결 전) 소리를 끌 대상 — 아래 AudioSource 전부")] public Transform[] muteWhenInactive;
        [Tooltip("이 씬이 아닐 때 평온 동작으로 두고 흘겨보기·한숨을 끌 모브")] public NpcReactor[] calmWhenInactive;
        public string calmState = "Calm";
        [Tooltip("성공하면 바로 '이번 역은' 방송, 이 시간(초) 뒤 감속 — 반응 연출을 볼 시간")] public float reactionSeconds = 4f;
        [Tooltip("문이 열린 뒤 블랙아웃까지(초)")] public float endHoldSeconds = 3f;
        [Tooltip("제한 시간(초) — 넘으면 해결 못 한 채로 역에 도착하고 다음 씬으로. 0 = 없음")] public float maxSeconds = 90f;
        [Tooltip("이 씬부터 객차에 나타나는 사람·물건 (그 전 씬엔 꺼 둠 — 예: 다음 역에서 탄 승객)")] public GameObject[] appearFromThisScene;
    }
    public enum Outcome { NotPlayed, Solved, Failed }
    /// 씬별 결과 — 엔딩 화면에서 사용 (11/21)
    public List<Outcome> results = new List<Outcome>();

    public List<SceneDef> scenes = new List<SceneDef>();

    [Header("연결 (비우면 자동)")]
    public SubwayJourney journey;
    public Transform rig;
    public Font titleFont, bodyFont;

    [Header("전환")]
    public float fadeSeconds = 1.2f;
    [Tooltip("씬과 씬 사이 깜깜한 시간(초) — 짧으면 장면이 바뀐 걸 알아채기 어려움")] public float blackHoldSeconds = 2.5f;
    [Tooltip("첫 앉기 때 의자 자리를 다시 맞추는 깜빡임(초, 반쪽)")] public float dipSeconds = 0.3f;
    [Tooltip("미션 카드 거리(m) — 블랙아웃 판(1m)보다 가까워야 보임")] public float cardDistance = 0.6f;
    [Tooltip("문제 확인용: 블랙아웃을 끔 (카드·위치 이동만 확인)")] public bool debugNoFade = false;
    [Tooltip("미션 카드를 최소 이만큼(초) 보여줌 — 12/03: 문구가 길어져 7→10")] public float cardMinSeconds = 10f;
    [Tooltip("앉기를 기다리는 최대 시간(초) — 넘으면 그냥 시작")] public float seatWaitMax = 10f;
    [Tooltip("머리 높이(바닥 기준, m)가 이보다 낮으면 앉은 것으로")] public float seatedHeadHeight = 1.35f;
    [Tooltip("에디터(시뮬레이터)에서는 앉기를 이만큼(초)만 기다림")] public float editorSeatWait = 1.5f;
    [Tooltip("에디터에서는 미션 카드를 이만큼(초)만 보여줌")] public float editorCardSeconds = 5f;   // 12/03: 3→5
    [Tooltip("에디터에서는 씬마다 지금 머리 위치를 의자 자리로 다시 잡음 (서서 테스트해도 좌석 위치가 정확히 보이게)")] public bool editorRecalibrate = true;
    [Tooltip("블랙아웃 동안 전체 소리 크기 — 지하철 소리(주행·방송)는 들림")] [Range(0f, 1f)] public float blackoutVolume = 0.85f;
    [Tooltip("블랙아웃 동안 소음원(인물·소품) 소리는 끄고, 밝아지면 이 시간(초)에 걸쳐 서서히 커짐")] public float noiseFadeInSeconds = 3f;

    [Header("활동 범위")]
    [Tooltip("의자 자리에서 이 거리(m)를 넘으면 화면이 어두워지기 시작")] public float maxRoam = 2.4f;
    [Tooltip("11/23: 두 번째 씬부터 — 실제 의자 자리에서 이 거리(m) 안에 앉아야 시작 (멀리 서 있으면 '의자로 돌아가 앉아 주세요' + 좌석에 깜빡이는 원)")] public float chairReturnRadius = 0.6f;
    [Tooltip("11/23: 의자에서 멀리 있을 때 기다리는 최대 시간(초) — 넘으면 그냥 시작")] public float returnWaitMax = 25f;
    [Tooltip("어두워지기 시작해서 완전히 깜깜해질 때까지 거리(m)")] public float roamFadeRange = 0.5f;

    [Header("카드 뒤 시작 안내 (12/03)")]
    public string startPromptText = SubwayTexts.StartPrompt;
    [Tooltip("보이는 시간(초)")] public float startPromptSeconds = 3.5f;
    [Tooltip("머리 앞 거리 / 눈높이보다 아래(m)")] public float startPromptDistance = 1.2f, startPromptBelow = 0.12f;
    [Tooltip("글자 크기(m)")] public float startPromptHeight = 0.06f;
    [Header("씬 외 인물 채도 낮추기 (12/08)")]
    public bool desaturateOthers = true;
    SubwayDesaturate desat;
    void Desat(int index)
    {
        if (!desaturateOthers && index >= 0) index = -1;
        if (desat == null) { desat = GetComponent<SubwayDesaturate>(); if (desat == null) desat = gameObject.AddComponent<SubwayDesaturate>(); }
        desat.Apply(index);
    }

    [Header("화면 위 타이머 (12/05)")]
    public bool showTimer = true;
    SubwayTimerUI timerUI;
    /// 출입문 닫히고 출발할 때(시작 안내와 동시) 나타나 제한 시간 동안 지하철이 다음 역으로 달림 — 해결하면 멈춤, 시간이 다 되면 꽉 참, 역 도착 문 열림에 사라짐
    System.Collections.IEnumerator RunTimer(SceneDef sc)
    {
        if (!showTimer || head == null || sc == null || sc.maxSeconds <= 0f) yield break;
        for (float w = 0f; w < 20f && Playing && journey != null && (journey.DoorsOpen || journey.CurrentPhase == SubwayJourney.Phase.Stopped); w += Time.deltaTime) yield return null;
        if (!Playing || SceneOver) yield break;
        if (timerUI == null) timerUI = SubwayTimerUI.Create(head);
        float t0 = SceneTime, dur = Mathf.Max(5f, sc.maxSeconds - t0);
        timerUI.SetProgress(0f); timerUI.Show(true);
        Debug.Log($"[Timer] 시작 — {dur:0.0}초");
        while (!SceneOver) { timerUI.SetProgress((SceneTime - t0) / dur); yield return null; }
        var pz = sc.puzzle as ISubwayPuzzle;
        if (pz != null && pz.Solved) Debug.Log($"[Timer] 해결 — {SceneTime - t0:0.0}초에서 멈춤");
        else { timerUI.SetProgress(1f); Debug.Log("[Timer] 시간 끝 — 꽉 참"); }
        for (float w = 0f; w < 40f && journey != null && !journey.DoorsOpen; w += Time.deltaTime) yield return null;   // 역에 도착해 문이 열리면 사라짐
        timerUI.Show(false);
    }

    System.Collections.IEnumerator StartPrompt()
    {
        if (string.IsNullOrEmpty(startPromptText) || head == null) yield break;
        // 12/03 2차: '출입문 닫습니다'·경고음·문 닫힘이 다 끝나고 열차가 출발할 때 (최대 20초 기다림)
        for (float w = 0f; w < 20f && Playing && journey != null && (journey.DoorsOpen || journey.CurrentPhase == SubwayJourney.Phase.Stopped); w += Time.deltaTime) yield return null;
        if (!Playing) yield break;
        var go = new GameObject("StartPrompt", typeof(RectTransform)); var root = go.transform;
        var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 90;
        ((RectTransform)root).sizeDelta = new Vector2(1400f, 120f); root.localScale = Vector3.one * (startPromptHeight / 60f);
        var tg = new GameObject("Text", typeof(RectTransform)); tg.transform.SetParent(root, false); ((RectTransform)tg.transform).sizeDelta = new Vector2(1400f, 120f);
        // 12/03 2차: 노란 글자가 배경에 묻혀서 → 어두운 반투명 띠 위에 흰 글자
        var bgo = new GameObject("Band", typeof(RectTransform)); bgo.transform.SetParent(root, false);
        var brt = (RectTransform)bgo.transform; brt.sizeDelta = new Vector2(1000f, 130f);
        var band = bgo.AddComponent<Image>(); band.color = new Color(0f, 0f, 0f, 0f); band.material = UiOnTop.Make(3969); band.raycastTarget = false;
        tg.transform.SetAsLastSibling();
        var tx = tg.AddComponent<Text>(); tx.font = bodyFont != null ? bodyFont : (titleFont != null ? titleFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        tx.text = startPromptText; tx.fontSize = 60; tx.alignment = TextAnchor.MiddleCenter; tx.horizontalOverflow = HorizontalWrapMode.Overflow; tx.raycastTarget = false;
        tx.material = UiOnTop.Make(3970);
        var ol = tg.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.85f); ol.effectDistance = new Vector2(3f, -3f);
        // 12/10: 타이머처럼 시선(위아래 포함) 기준으로 — 전엔 눈높이 기준이라 고개를 숙이면 시야 위쪽 타이머와 겹쳤음. 이제 늘 타이머(시선 위)와 떨어진 시선 아래에
        Vector3 Want() => head.position + head.forward * startPromptDistance - head.up * startPromptBelow;
        root.position = Want();
        for (float t = 0f; t < startPromptSeconds && Playing; t += Time.deltaTime)
        {
            root.position = Vector3.Lerp(root.position, Want(), Time.deltaTime * 3f);   // 고개를 돌려도 앞에 (천천히 따라옴)
            root.rotation = Quaternion.LookRotation(root.position - head.position, head.up);
            float a = Mathf.Clamp01(t / 0.3f) * Mathf.Clamp01((startPromptSeconds - t) / 0.5f);
            float blink = 0.8f + 0.2f * Mathf.Sin(t * 6f);
            tx.color = new Color(1f, 1f, 1f, a * blink);
            band.color = new Color(0f, 0f, 0f, 0.65f * a);
            yield return null;
        }
        Destroy(go);
    }

    // 12/03: 임시 엔딩 문구는 지움 → 사진 엔딩 (SubwayEnding)
    SubwayEnding ending;

    // ── 상태 (UI·관람객 화면용)
    public int CurrentIndex { get; private set; } = -1;
    public SceneDef Current => CurrentIndex >= 0 && CurrentIndex < scenes.Count ? scenes[CurrentIndex] : null;
    public ISubwayPuzzle CurrentPuzzle => Current?.puzzle as ISubwayPuzzle;
    public bool Playing { get; private set; }
    /// 12/01: 이번 씬의 플레이가 끝남(해결·시간 초과) — 도착·블랙아웃 동안 안내(글자·화살표)가 남지 않게 각 인터랙션이 봄
    public bool SceneOver { get; private set; }
    public static bool HintsOff => Instance != null && Instance.SceneOver;
    public float SceneTime { get; private set; }

    Transform head;
    OVRScreenFade fade;
    PlayerBodyBlocker blocker;
    bool calibrated, seatedCalibrated; Vector3 chairLocal; float chairYaw;   // 실제 의자 자리 (Camera Rig 기준)
    bool skip, failNow;
    Canvas card; Text cardTitle, cardBody, cardFoot; Transform cardRoot;
    readonly Dictionary<NpcReactor, (Transform glance, AudioClip sigh, string start)> savedGlance = new Dictionary<NpcReactor, (Transform, AudioClip, string)>();

    public static SubwayScenes Instance { get; private set; }
    /// 11/21: 지금 '조용히' 있어야 하는 인물인가 — 아직 자기 씬이 아니거나(해결 전) 지난 씬에서 해결 못 한 씬의 인물
    /// 12/08: 인물 소리(말·한숨·웃음)는 그 인물의 씬일 때만 — 앞 씬 해결 여부와 상관없이 다른 씬 인물 소리는 안 남
    ///   12/08 2차: 씬 목록(appearFromThisScene 등)으로 찾으니 '씬 3부터 앉아 있는' 코골이 모브가 씬 3 사람으로 잡혀 씬 4에서 소리가 막혔음
    ///   → 이름으로 정확히 (엔딩 사진·채도 낮추기와 같은 무리)
    public static readonly string[] SceneGroups =
    {
        "NPC_Snack_Student,NPC_Snack_Mob1_Book,NPC_Snack_Mob2_White",
        "NPC_Seller_Mob1_Pregnant,NPC_Seller_Mob2_Grandpa,NPC_Seller_Noise",
        "NPC_Phone_Speaker,NPC_Phone_Mob1_Headset,NPC_Phone_Mob2_Office",
        "NPC_Snore_Noise,NPC_Snore_Mob1_Bag,NPC_Snore_Mob2_Neck",
    };
    readonly Dictionary<NpcReactor, int> sceneOfCache = new Dictionary<NpcReactor, int>();
    public int SceneOf(NpcReactor r)
    {
        if (r == null) return -1;
        if (sceneOfCache.TryGetValue(r, out int c)) return c;
        int found = -1;
        for (int k = 0; k < SceneGroups.Length && found < 0; k++)
            foreach (var n in SceneGroups[k].Split(',')) if (n.Trim() == r.gameObject.name) { found = k; break; }
        sceneOfCache[r] = found; return found;
    }
    public static bool SoundAllowed(NpcReactor r)
    {
        var s = Instance; if (s == null || s.CurrentIndex < 0) return true;
        int k = s.SceneOf(r); return k < 0 || k == s.CurrentIndex;
    }
    public bool IsQuiet(NpcReactor r)
    {
        if (r == null) return false;
        for (int k = 0; k < scenes.Count; k++)
        {
            var sc = scenes[k];
            bool listed = sc.calmWhenInactive != null && System.Array.IndexOf(sc.calmWhenInactive, r) >= 0;
            if (!listed && sc.appearFromThisScene != null) foreach (var g in sc.appearFromThisScene) if (g != null && g == r.gameObject) listed = true;
            if (!listed) continue;
            var pz = sc.puzzle as ISubwayPuzzle;
            return k != CurrentIndex && !(pz != null && pz.Solved);   // 아직 자기 씬이 오지 않은 인물만 반응 안 함 (지난 씬 인물은 반응은 하고 소리만 꺼짐)
        }
        return false;
    }

    void Awake()
    {
        Instance = this;
        if (journey == null) journey = FindFirstObjectByType<SubwayJourney>();
        if (journey != null) journey.sceneDriven = true;
        if (rig == null) { var r = GameObject.Find("[BuildingBlock] Camera Rig"); if (r != null) rig = r.transform; }
        // 11/21: 블랙아웃을 시작 전(Awake)에 만들어 첫 화면부터 깜깜하게 — 예전엔 0.5초 동안 객차가 보였다가 꺼져서 깜빡였음
        if (rig != null) foreach (var t in rig.GetComponentsInChildren<Transform>(true)) if (t.name == "CenterEyeAnchor") head = t;
        if (head != null)
        {
            fade = head.GetComponent<OVRScreenFade>();
            if (fade == null) { fade = head.gameObject.AddComponent<OVRScreenFade>(); fade.fadeOnStart = false; }
            fade.fadeColor = new Color(0.01f, 0.01f, 0.01f, 1f);
            fade.renderQueue = 4990;
        }
        keepBlack = true; black = 1f;
        if (FindFirstObjectByType<SubwayAudioMix>() == null) gameObject.AddComponent<SubwayAudioMix>();   // 11/26: 메뉴 41을 안 돌렸어도 기본값으로
        // 자기 씬 전 상태로 (잡상인·카트 숨김 등) — 각 스크립트 Start보다 먼저
        results.Clear(); for (int i = 0; i < scenes.Count; i++) results.Add(Outcome.NotPlayed);
        for (int i = 0; i < scenes.Count; i++) SetSceneState(i, -1);
    }

    IEnumerator Start()
    {
        if (rig == null) { Debug.LogError("[Scenes] [BuildingBlock] Camera Rig 없음"); yield break; }
        foreach (var t in rig.GetComponentsInChildren<Transform>(true)) if (t.name == "CenterEyeAnchor") head = t;
        blocker = rig.GetComponent<PlayerBodyBlocker>();
        var sf = rig.GetComponent<StartFacing>(); if (sf != null) sf.enabled = false;   // 방향은 여기서 맞춤
        DisableLocomotion();
        if (head != null)
        {
            fade = head.GetComponent<OVRScreenFade>();
            if (fade == null) { fade = head.gameObject.AddComponent<OVRScreenFade>(); fade.fadeOnStart = false; }
            fade.fadeColor = new Color(0.01f, 0.01f, 0.01f, 1f);
            fade.renderQueue = 4990;   // 11/21 3차: URP는 렌더 순서 5000 넘는 건 아예 안 그림 → 블랙아웃 4990, 카드 4995
        }
        BuildCard();
        Debug.Log($"[Scenes] 시작 — 머리 {(head != null ? head.name : "⚠ 없음")}, 블랙아웃 {(fade != null ? "OVRScreenFade" : "⚠ 없음")}, 카메라 {(Camera.main != null ? Camera.main.name : "⚠ 없음")}, 씬 {scenes.Count}개");
        SetBlack(1f);
        AudioListener.volume = blackoutVolume;
        yield return new WaitForSeconds(0.5f);   // 트래킹이 잡힐 때까지
        SetBlack(1f);   // OVRScreenFade가 처음 켜질 때 값을 0으로 되돌려서 다시

        // 11/26: 오프닝 (승강장 → 타이틀 → 앉으면 열차 진입 → 상황 문구)
        var op = FindFirstObjectByType<SubwayOpening>();
        if (op != null && op.enabled && op.playOpening) { opening = op; yield return op.Run(this); }
        else { opening = op; }
        mainRun = StartCoroutine(RunFrom(0));
    }

    // ───────── 11/26: 오프닝에서 쓰는 것
    SubwayOpening opening;
    public Transform Head => head;
    public PlayerBodyBlocker Blocker => blocker;
    public float HeadHeightNow => HeadHeight();
    public bool ConsumeSkip() { bool s = skip; skip = false; return s; }
    public IEnumerator FadeOpening(float target, float seconds)
    {
        keepBlack = false;
        float from = black, vFrom = AudioListener.volume, vTo = target > 0.5f ? blackoutVolume : 1f;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            SetBlack(Mathf.Lerp(from, target, k)); AudioListener.volume = Mathf.Lerp(vFrom, vTo, k);
            yield return null;
        }
        SetBlack(target); AudioListener.volume = vTo;
    }

    // ───────── 11/26: 씬 사이 카메라 플래시 — 하얗게 번쩍 + 찰칵 → 블랙아웃 (씬 1→2, 2→3, 3→4…만. 오프닝→씬 1은 없음)
    [Header("씬 사이 카메라 플래시 (11/26)")]
    [Tooltip("하얗게 되는 시간 / 하얀 채 머무는 시간 / 하양→깜깜 시간(초)")] public float flashIn = 0.06f, flashHold = 0.12f, flashOut = 0.7f;
    Image flashImg;
    IEnumerator Flash()
    {
        if (head == null) { yield return FadeTo(1f, false); yield break; }
        if (flashImg == null)
        {
            var go = new GameObject("CameraFlash", typeof(RectTransform)); go.transform.SetParent(head, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.3f); go.transform.localRotation = Quaternion.identity;
            var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 200;
            ((RectTransform)go.transform).sizeDelta = new Vector2(4000f, 4000f); go.transform.localScale = Vector3.one * 0.001f;   // 4m 판 (0.3m 앞 → 시야 전부)
            var m = new Material(Canvas.GetDefaultCanvasMaterial()) { renderQueue = 4993 }; m.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            flashImg = go.AddComponent<Image>(); flashImg.material = m; flashImg.raycastTarget = false; flashImg.color = new Color(1f, 1f, 1f, 0f);
        }
        flashImg.gameObject.SetActive(true);
        var clip = opening != null && opening.shutterClip != null ? opening.shutterClip : SubwayOpening.Synth.Shutter();
        float vol = opening != null ? opening.shutterVolume : 0.9f;
        var a = new GameObject("ShutterSfx").AddComponent<AudioSource>(); a.transform.SetParent(head, false); a.spatialBlend = 0f; a.PlayOneShot(clip, vol); Destroy(a.gameObject, clip.length + 0.2f);
        for (float t = 0f; t < flashIn; t += Time.deltaTime) { flashImg.color = new Color(1f, 1f, 1f, t / flashIn); yield return null; }
        flashImg.color = Color.white;
        SetBlack(1f);   // 하얀 판 뒤에서 미리 깜깜하게 → 하양이 걷히면 바로 블랙아웃
        Playing = false; noiseTarget = 0f;
        yield return new WaitForSeconds(flashHold);
        for (float t = 0f; t < flashOut; t += Time.deltaTime) { flashImg.color = new Color(1f, 1f, 1f, 1f - t / flashOut); AudioListener.volume = Mathf.Lerp(1f, blackoutVolume, t / flashOut); yield return null; }
        flashImg.color = new Color(1f, 1f, 1f, 0f); flashImg.gameObject.SetActive(false); AudioListener.volume = blackoutVolume;
        Debug.Log("[Scenes] 카메라 플래시 (찰칵) → 블랙아웃");
    }

    // 11/23: 씬 진행 본체 — 에디터 테스트용 1·2·3 키로 중간 씬부터 다시 시작할 수 있게 따로 뺌
    Coroutine mainRun;
    IEnumerator RunFrom(int first)
    {
        for (int i = first; i < scenes.Count; i++) yield return RunScene(i);

        // 12/03: 사진 엔딩 — 해결한 씬의 사진 → 마무리 문구 → 타이틀·감사 인사 → 시작 화면으로
        Playing = false;
        if (black < 0.99f) yield return FadeTo(1f, false);
        Debug.Log("[Scenes] 1막 끝 → 엔딩");
        if (ending == null) { ending = GetComponent<SubwayEnding>(); if (ending == null) ending = gameObject.AddComponent<SubwayEnding>(); }
        var shutter = opening != null && opening.shutterClip != null ? opening.shutterClip : SubwayOpening.Synth.Shutter();
        Desat(-1);   // 12/08: 엔딩은 전부 원래 색
        yield return ending.Play(head, bodyFont != null ? bodyFont : titleFont, shutter, opening != null ? opening.shutterVolume : 0.9f, opening != null ? opening.titleSprite : null);
    }

    IEnumerator RunScene(int i)
    {
        var sc = scenes[i];
        CurrentIndex = i; Playing = false; SceneOver = false; SceneTime = 0f; skip = false; failNow = false;
        Desat(i);   // 12/08: 이번 씬 인물만 원래 색, 나머지는 채도 낮춤 (블랙아웃 중)
        // ── 블랙아웃 중: 다음 씬 준비 (11/21 4차: 카드는 멈춘 장면 위에)
        for (int k = 0; k < scenes.Count; k++) SetSceneState(k, i);
        Freeze(true);                                   // 인물은 멈춘 자세, 진행 스크립트도 멈춤
        journey?.SceneDepart(sc.fromStation);           // 열차는 역에 정차, 문 닫힘
        if (!calibrated || Application.isEditor && editorRecalibrate) Calibrate();   // 에디터(앉을 수 없음): 씬마다 지금 머리를 의자 자리로
        PlaceRig(sc);
        string station = journey != null ? $"{journey.StationName(sc.fromStation)} → {journey.StationName(sc.fromStation + 1)}" : "";
        Debug.Log($"[Scenes] 씬 {i + 1} 준비: {sc.title} ({station}) · 좌석 {(sc.seat != null ? sc.seat.name : "⚠ 없음")} · 머리 {(head != null ? head.position.ToString("F2") : "-")}");
        for (float w = 0f; w < blackHoldSeconds && !skip; w += Time.deltaTime) yield return null;   // 장면이 바뀐다는 걸 느낄 만큼 깜깜하게

        // ── 밝아짐: 멈춘 장면 + 미션 카드 (소리는 지하철 소리만)
        ShowCard(sc.title, sc.mission, sc.seated ? "의자에 앉아 주세요" : "");
        float t0 = Time.time;
        yield return FadeTo(0f, false);
        for (float w = 0f, cm = Application.isEditor ? editorCardSeconds : cardMinSeconds; w < cm && !skip; w += Time.deltaTime)
        {
            // 11/26: 카드가 뜨자마자 의자 표시 (예전엔 카드 최소 시간이 지난 뒤에야 나왔음)
            if (sc.seated && seatedCalibrated)
            {
                bool far = ChairDistance() > chairReturnRadius;
                SeatMarker(far || HeadHeight() > seatedHeadHeight, sc);   // 11/26 2차: 의자 근처여도 아직 서 있으면 표시 (씬 3에서 안 뜨던 문제)
                cardFoot.text = far ? "의자로 돌아가 앉아 주세요" : "의자에 앉아 주세요";
            }
            yield return null;
        }
        if (sc.seated)
        {
            float w = 0f, max = Application.isEditor ? Mathf.Min(seatWaitMax, editorSeatWait) : seatWaitMax;   // 시뮬레이터는 앉을 수 없어서 짧게
            // 11/23: 두 번째 씬부터는 앞 씬에서 움직인 자리 그대로 시작하므로 — 실제 의자로 돌아와 앉을 때까지 (멀면 더 오래) 기다림
            float d0 = ChairDistance();
            if (seatedCalibrated && d0 > chairReturnRadius && !Application.isEditor) max = Mathf.Max(max, returnWaitMax);
            while (w < max && !skip && (HeadHeight() > seatedHeadHeight || seatedCalibrated && ChairDistance() > chairReturnRadius))
            {
                bool far = seatedCalibrated && ChairDistance() > chairReturnRadius;
                cardFoot.text = far ? "의자로 돌아가 앉아 주세요" : "의자에 앉아 주세요";
                SeatMarker(seatedCalibrated && (far || HeadHeight() > seatedHeadHeight), sc);
                w += Time.deltaTime; yield return null;
            }
            SeatMarker(false, sc);
            Debug.Log($"[Scenes] 앉기 대기 {w:0.0}초 · 머리 높이 {HeadHeight():F2}m · 의자에서 {d0:F2}m → {ChairDistance():F2}m");
            // 첫 앉기: 실제 의자 자리를 다시 잡음 — 잠깐 깜빡이며 좌석에 맞춤
            if (!seatedCalibrated && HeadHeight() <= seatedHeadHeight)
            {
                yield return Dip(() => { Calibrate(); PlaceRig(sc); });
                seatedCalibrated = true;
            }
        }
        skip = false;
        cardFoot.text = "곧 출발합니다";
        yield return new WaitForSeconds(1.2f);

        // ── 출발: 인물 움직임 시작 + 역 출발 + 소음원 소리 서서히
        HideCard();
        Freeze(false);
        journey?.SceneGo();
        noiseTarget = 1f;
        Playing = true;
        StartCoroutine(RunTimer(sc));   // 12/05: "이제 시작해 주세요"와 함께 화면 위 타이머
        StartCoroutine(StartPrompt());   // 12/03: 카드가 내려간 뒤 "이제 자리에서 일어나 시작해 주세요." (카드가 사라져도 계속 앉아 있던 테스트 피드백)
        Debug.Log($"[Scenes] 씬 {i + 1} 시작 (카드 {Time.time - t0:0.0}초)");

        // ── 플레이: 해결하거나 제한 시간이 될 때까지 (11/21: 시간이 넘으면 해결 못 한 채로 다음 역에 도착)
        var pz = sc.puzzle as ISubwayPuzzle;
        bool timedOut = false;
        while (!(pz != null && pz.Solved) && !skip && !failNow)
        {
            SceneTime += Time.deltaTime;
            if (sc.maxSeconds > 0f && SceneTime > sc.maxSeconds) { timedOut = true; break; }
            yield return null;
        }
        if (failNow) timedOut = true;
        SceneOver = true;
        if (skip && pz != null && !pz.Solved) { pz.ForceSolve(); for (float w = 0f; !pz.Solved && w < 4f; w += Time.deltaTime) yield return null; }   // 12/05: 2→4초 (휴대폰 N 테스트는 2.5초 들고 있어서 2초로는 모자랐음)   // N 키 = 성공 테스트
        bool solvedInTime = pz != null && pz.Solved;
        // 12/03: 해결했으면 반응이 가장 잘 보일 때(씬마다 해결 뒤 몇 초) 목격자 시점 사진 — 엔딩 SNS 게시물용. 해결 못 하면 안 찍음
        if (solvedInTime)
        {
            if (ending == null) { ending = GetComponent<SubwayEnding>(); if (ending == null) ending = gameObject.AddComponent<SubwayEnding>(); }
            ending.TakePhotoLater(i);
        }
        Debug.Log($"[Scenes] 씬 {i + 1} {(solvedInTime ? (skip ? "성공(N 키 테스트)" : "성공") : timedOut ? $"시간 초과 — 해결 못 한 채 도착" : "해결 못 함")} — {SceneTime:0.0}초");

        // ── 도착: 해결했으면 반응 연출을 본 뒤, 못 했으면 바로 '이번 역은' → 감속 → 정차·문 열림 (그 사이 해결해도 성공으로 침)
        if (journey != null)
        {
            journey.SceneArrive(solvedInTime ? sc.reactionSeconds : 0f);
            while (!journey.DoorsOpen) yield return null;
        }
        else yield return new WaitForSeconds(sc.reactionSeconds);
        results[i] = pz != null && pz.Solved ? Outcome.Solved : Outcome.Failed;
        // 12/05: 도착하는 사이 늦게 해결한 경우(성공으로 침)도 엔딩 사진을 찍음 — 전엔 사진이 빠졌음
        if (results[i] == Outcome.Solved && !solvedInTime)
        {
            if (ending == null) { ending = GetComponent<SubwayEnding>(); if (ending == null) ending = gameObject.AddComponent<SubwayEnding>(); }
            ending.TakePhoto(i);
        }
        Debug.Log($"[Scenes] 씬 {i + 1} 결과: {results[i]}");

        yield return new WaitForSeconds(sc.endHoldSeconds);
        if (i + 1 < scenes.Count) yield return Flash();   // 11/26: 다음 씬이 있으면 카메라 플래시로 끝냄
        else yield return Flash();   // 12/03: 마지막 씬도 찰칵 플래시로 끝내고 엔딩(사진)으로
        // 12/01: 해결 못 했으면 블랙아웃 중에 '해결한 뒤' 모습으로 정리 — 다음 씬에선 해결했든 못 했든 똑같이 보임 (결과는 엔딩에만)
        if (results[i] == Outcome.Failed && pz != null) { pz.Settle(); Debug.Log($"[Scenes] 씬 {i + 1} 해결 못 함 → 해결 뒤 모습으로 정리 (결과는 Failed 그대로)"); }
    }

    // ───────── 씬별 상태: 진행 중이거나 이미 해결된 씬만 소리·불편 반응이 살아 있음
    void SetSceneState(int k, int currentIndex)
    {
        var sc = scenes[k];
        bool current = k == currentIndex;
        if (sc.appearFromThisScene != null) foreach (var g in sc.appearFromThisScene) if (g != null) g.SetActive(k <= currentIndex);
        var pz = sc.puzzle as ISubwayPuzzle;
        bool solved = pz != null && Application.isPlaying && pz.Solved;
        bool live = current;   // 11/21: 지난 씬(해결했어도)도 조용히 — 씬 2에서 씬 1의 책장 넘기는 소리·한숨이 들리던 문제
        if (pz != null) pz.SetSceneActive(current);   // 11/21: 해결한 씬도 다른 씬 동안엔 조용히 (과자 학생 몰래 먹기 소리 등)
        if (sc.muteWhenInactive != null)
            foreach (var root in sc.muteWhenInactive)
                if (root != null)
                {
                    foreach (var a in root.GetComponentsInChildren<AudioSource>(true)) a.mute = !live;
                    foreach (var pf in root.GetComponentsInChildren<PageFlipSound>(true)) pf.enabled = live;   // 책장 소리는 따로 재생돼서 직접 끔
                }
        if (sc.calmWhenInactive != null)
            foreach (var r in sc.calmWhenInactive)
            {
                if (r == null) continue;
                if (!savedGlance.ContainsKey(r)) savedGlance[r] = (r.idleGlance, r.glanceSigh, r.startState);
                var g = savedGlance[r];
                if (live) { r.idleGlance = g.glance; r.glanceSigh = g.sigh; r.startState = g.start; if (current) r.Play(g.start, 0f); }
                else { r.idleGlance = null; r.glanceSigh = null; if (!string.IsNullOrEmpty(sc.calmState)) { r.startState = sc.calmState; r.Play(sc.calmState, 0f); } }   // Start 전이면 startState로 평온 동작부터
            }
    }

    // ───────── 플레이어 위치
    float HeadHeight() => head != null && rig != null ? rig.InverseTransformPoint(head.position).y : 99f;

    /// 11/25: 실제 의자 자리(월드) — 몸 밀어내기(PlayerBodyBlocker)가 의자 근처에서는 쉬도록
    public bool HasChair => calibrated && rig != null;
    public Vector3 ChairWorld => rig != null ? rig.TransformPoint(chairLocal) : Vector3.zero;
    /// 머리가 실제 의자 자리에서 떨어진 거리(바닥 평면, m)
    float ChairDistance()
    {
        if (!calibrated || head == null || rig == null) return 0f;
        Vector3 d = head.position - rig.TransformPoint(chairLocal); d.y = 0f; return d.magnitude;
    }
    // 11/25: 돌아가 앉을 좌석(= 실제 의자 자리) 표시 — 더 눈에 띄게
    //  · 좌석 위: 색이 채워진 원 + 바깥 반투명 원이 퍼지며 깜빡임
    //  · 그 위 공중: 아래를 가리키는 화살표가 위아래로 통통 튀며 깜빡임 (멀리서도·사람 너머로도 보이게)
    //  · 둘 다 맨 앞에 그림 (인물·좌석에 가려지지 않음)
    Transform seatMarker, seatArrow; UnityEngine.UI.Image seatDisc, seatHalo, seatArrowImg;
    void SeatMarker(bool on, SceneDef sc)
    {
        if (!on) { if (seatMarker != null) { seatMarker.gameObject.SetActive(false); seatArrow.gameObject.SetActive(false); } return; }
        if (seatMarker == null) BuildSeatMarker();
        if (!seatMarker.gameObject.activeSelf) { seatMarker.gameObject.SetActive(true); seatArrow.gameObject.SetActive(true); }
        Vector3 c = rig.TransformPoint(chairLocal); c.y = rig.position.y + seatMarkerHeight;   // 좌석 방석 높이
        seatMarker.SetPositionAndRotation(c, Quaternion.Euler(90f, 0f, 0f));
        float k = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
        float ph = (Time.time * 0.9f) % 1f;   // 바깥 원이 퍼져 나가는 주기
        seatMarker.localScale = Vector3.one * 0.001f;
        seatDisc.color = new Color(1f, 0.82f, 0.2f, 0.55f + 0.4f * k);
        seatHalo.rectTransform.localScale = Vector3.one * (1f + 0.7f * ph);
        seatHalo.color = new Color(1f, 0.85f, 0.3f, 0.45f * (1f - ph));
        // 화살표: 좌석 위 0.75~0.85m에서 통통, 늘 머리 쪽을 봄
        Vector3 ap = c + Vector3.up * (0.8f + 0.08f * Mathf.Abs(Mathf.Sin(Time.time * 4f)));
        Vector3 toHead = head != null ? head.position - ap : Vector3.forward; toHead.y = 0f;
        seatArrow.SetPositionAndRotation(ap, Quaternion.LookRotation(toHead.sqrMagnitude > 1e-4f ? -toHead.normalized : Vector3.forward, Vector3.up));
        seatArrow.localScale = Vector3.one * 0.001f;
        seatArrowImg.color = new Color(1f, 0.85f, 0.25f, 0.6f + 0.4f * k);
    }
    void BuildSeatMarker()
    {
        var mat = new Material(Shader.Find("UI/Default")); mat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always); mat.renderQueue = 3980;
        int n = 128;
        Sprite Make(System.Func<float, float, float> alpha)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha((x + 0.5f) / n, (y + 0.5f) / n)));
            tex.Apply(); return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }
        float R(float u, float v) => new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
        var disc = Make((u, v) => Mathf.Clamp01((1f - R(u, v)) * 25f));
        var halo = Make((u, v) => { float d = R(u, v); return Mathf.Clamp01((1f - d) * 20f) * Mathf.Clamp01((d - 0.82f) * 20f); });
        // 아래 화살표: 위쪽 몸통(사각형) + 아래 삼각형 머리
        var arrow = Make((u, v) => { bool shaft = Mathf.Abs(u - 0.5f) < 0.11f && v > 0.45f && v < 0.95f; bool tip = v <= 0.48f && v > 0.05f && Mathf.Abs(u - 0.5f) < (v - 0.05f) * 0.85f; return shaft || tip ? 1f : 0f; });
        UnityEngine.UI.Image Img(Transform parent, string name, Sprite sp, float size)
        {
            var g = new GameObject(name, typeof(RectTransform)); g.transform.SetParent(parent, false);
            ((RectTransform)g.transform).sizeDelta = new Vector2(size, size);
            var im = g.AddComponent<UnityEngine.UI.Image>(); im.sprite = sp; im.material = mat; im.raycastTarget = false; return im;
        }
        var go = new GameObject("SeatReturnMarker", typeof(RectTransform)); seatMarker = go.transform;
        var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 40;
        ((RectTransform)go.transform).sizeDelta = new Vector2(600f, 600f);
        seatHalo = Img(go.transform, "Halo", halo, 420f);   // 1단위 = 1mm → 지름 0.42m에서 퍼짐
        seatDisc = Img(go.transform, "Disc", disc, 300f);   // 지름 0.3m
        var ag = new GameObject("SeatReturnArrow", typeof(RectTransform)); seatArrow = ag.transform;
        var acv = ag.AddComponent<Canvas>(); acv.renderMode = RenderMode.WorldSpace; acv.sortingOrder = 41;
        ((RectTransform)ag.transform).sizeDelta = new Vector2(250f, 250f);
        seatArrowImg = Img(ag.transform, "Arrow", arrow, 250f);   // 높이 0.25m
        go.SetActive(false); ag.SetActive(false);
    }
    [Tooltip("11/23: 돌아갈 좌석 표시 원의 높이(바닥에서 m) — 좌석 방석 위")] public float seatMarkerHeight = 0.48f;

    /// 지금 머리 위치(바닥 평면)·방향을 실제 의자 자리로 기억
    void Calibrate()
    {
        if (head == null || rig == null) return;
        var l = rig.InverseTransformPoint(head.position); chairLocal = new Vector3(l.x, 0f, l.z);
        var f = rig.InverseTransformDirection(head.forward); f.y = 0f;
        chairYaw = f.sqrMagnitude > 1e-4f ? Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg : 0f;
        calibrated = true;
        Debug.Log($"[Scenes] 의자 자리 기억: ({chairLocal.x:F2}, {chairLocal.z:F2}) 방향 {chairYaw:F0}° · 머리 높이 {l.y:F2}m");
    }

    /// 실제 의자 자리가 이 씬 좌석(seat)에 오도록 Camera Rig를 옮김 (높이는 그대로 = 바닥)
    void PlaceRig(SceneDef sc)
    {
        if (rig == null || sc.seat == null) return;
        Vector3 f = sc.seat.forward; f.y = 0f;
        float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        var rot = Quaternion.Euler(0f, yaw - chairYaw, 0f);
        Vector3 p = sc.seat.position - rot * chairLocal;
        rig.SetPositionAndRotation(new Vector3(p.x, rig.position.y, p.z), rot);
        blocker?.ResetSeatGrace();
    }

#if UNITY_EDITOR
    // 11/23: 에디터(노트북 시뮬레이터) 테스트 전용 — 키보드 1·2·3 = 그 씬으로 바로 건너뜀. Quest 빌드에는 이 코드가 아예 들어가지 않음
    void Update()
    {
        for (int n = 0; n < scenes.Count && n < 9; n++) if (DigitPressed(n + 1)) { JumpTo(n); break; }
    }
    static bool DigitPressed(int d)
    {
#if ENABLE_INPUT_SYSTEM
        var k = UnityEngine.InputSystem.Keyboard.current; if (k == null) return false;
        var key = (UnityEngine.InputSystem.Key)((int)UnityEngine.InputSystem.Key.Digit1 + d - 1);
        var pad = (UnityEngine.InputSystem.Key)((int)UnityEngine.InputSystem.Key.Numpad1 + d - 1);
        return k[key].wasPressedThisFrame || k[pad].wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Alpha1 + d - 1) || Input.GetKeyDown(KeyCode.Keypad1 + d - 1);
#endif
    }
    void JumpTo(int idx)
    {
        if (mainRun == null) { Debug.Log("[Scenes] (테스트) 아직 시작 전 — 화면이 밝아진 뒤 다시 눌러 주세요"); return; }
        if (idx <= CurrentIndex) { Debug.Log($"[Scenes] (테스트) 씬 {idx + 1}은 지금 씬({CurrentIndex + 1})이거나 지난 씬 — 앞으로만 건너뛸 수 있음. 처음부터는 Play를 다시 시작하세요"); return; }
        StopCoroutine(mainRun);
        // 건너뛴 씬 정리: 잡상인은 이미 내린 것으로 (나머지 인물은 그 자리에서 조용히)
        for (int j = 0; j < idx; j++) if (scenes[j].puzzle is SellerVillain sv) sv.SkipToGone();   // 결과는 '안 함(NotPlayed)'으로 남음
        // 12/01: 건너뛴 씬도 해결 뒤 모습으로 (임산부가 불편 자세로 남는 등)
        for (int j = 0; j < idx; j++) if (scenes[j].puzzle is ISubwayPuzzle p && !p.Solved) p.Settle();
        Playing = false; noiseTarget = 0f; HideCard(); SetBlack(1f);
        Debug.Log($"[Scenes] (테스트) {idx + 1} 키 → 씬 {idx + 1}로 건너뜀");
        mainRun = StartCoroutine(RunFrom(idx));
    }
#endif

    void LateUpdate()
    {
        if (keepBlack && fade != null) fade.SetExplicitFade(debugNoFade ? 0f : 1f);   // OVRScreenFade가 처음 켜질 때 0으로 되돌리는 것을 매 프레임 덮음
        if (KeyPressed(false)) skip = true;
        if (KeyPressed(true)) failNow = true;
        UpdateNoiseGain();
        // 활동 범위: 의자 자리에서 너무 멀어지면 어둡게
        if (Playing && fade != null && calibrated && head != null && Current != null && Current.seat != null)
        {
            Vector3 d = head.position - rig.TransformPoint(chairLocal); d.y = 0f;
            float roam = Mathf.Clamp01((d.magnitude - maxRoam) / Mathf.Max(0.05f, roamFadeRange));
            fade.SetUIFade(Mathf.Max(roam, blocker != null && blocker.enabled ? blocker.WallFade : 0f));   // 11/26 2차: 벽 너머로 머리를 내밀어도 어둡게
        }
        else if (fade != null) fade.SetUIFade(0f);
        // 카드는 머리 앞에 천천히 따라옴
        if (cardRoot != null && cardRoot.gameObject.activeSelf && head != null)
        {
            Vector3 fw = head.forward; fw.y = 0f; if (fw.sqrMagnitude < 1e-4f) fw = Vector3.forward; fw.Normalize();
            Vector3 want = head.position + fw * cardDistance;
            cardRoot.position = Vector3.Lerp(cardRoot.position, want, Time.deltaTime * 3f);
            cardRoot.rotation = Quaternion.Slerp(cardRoot.rotation, Quaternion.LookRotation(cardRoot.position - head.position), Time.deltaTime * 5f);
        }
    }

    // ───────── 화면·소리 페이드
    float black;
    void SetBlack(float a) { black = a; if (fade != null) fade.SetExplicitFade(debugNoFade ? 0f : a); }
    /// noiseOn: 소음원(인물·소품) 소리를 켤지 — 카드가 떠 있는 동안은 지하철 소리만
    bool keepBlack;
    IEnumerator FadeTo(float target, bool noiseOn)
    {
        keepBlack = false;
        noiseTarget = noiseOn ? 1f : 0f;
        float from = black, vFrom = AudioListener.volume, vTo = target > 0.5f ? blackoutVolume : 1f;
        for (float t = 0f; t < fadeSeconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / fadeSeconds);
            SetBlack(Mathf.Lerp(from, target, k)); AudioListener.volume = Mathf.Lerp(vFrom, vTo, k);
            yield return null;
        }
        SetBlack(target); AudioListener.volume = vTo;
    }

    /// 짧게 깜빡이며(dipSeconds) 그 사이 무언가를 바꿈 — 첫 앉기 때 의자 자리 다시 맞추기
    IEnumerator Dip(System.Action during)
    {
        float from = black;
        for (float t = 0f; t < dipSeconds; t += Time.deltaTime) { SetBlack(Mathf.Lerp(from, 1f, t / dipSeconds)); yield return null; }
        SetBlack(1f); during?.Invoke(); yield return null;
        for (float t = 0f; t < dipSeconds; t += Time.deltaTime) { SetBlack(Mathf.Lerp(1f, 0f, t / dipSeconds)); yield return null; }
        SetBlack(0f);
    }

    // ───────── 멈춘 장면 (11/21): 인물 애니메이션 정지 + 진행 스크립트(반응·소음원 인터랙션) 정지
    readonly List<(Animator a, float speed)> frozenAnims = new List<(Animator, float)>();
    readonly List<Behaviour> frozenBehaviours = new List<Behaviour>();
    readonly List<NpcReactor> frozenReactors = new List<NpcReactor>();
    void Freeze(bool on)
    {
        if (on)
        {
            Freeze(false);
            var car = GameObject.Find("SubwayCar_Root"); if (car == null) return;
            var pivot = car.transform.Find("SwayPivot") ?? car.transform;
            foreach (Transform t in pivot)
            {
                if (!(t.name.StartsWith("NPC_") || t.name.StartsWith("Prop_")) || !t.gameObject.activeInHierarchy) continue;
                foreach (var a in t.GetComponentsInChildren<Animator>()) { frozenAnims.Add((a, a.speed)); a.speed = 0f; }
                foreach (var b in t.GetComponentsInChildren<MonoBehaviour>())
                {
                    if (b is NpcReactor nr) { nr.paused = true; frozenReactors.Add(nr); continue; }   // 11/21: 끄면 무릎 모으기 등 자세 보정도 꺼져서 카드 동안 다리가 벌어져 있었음
                    if (b.enabled && (b is NearbyMood || b is ISubwayPuzzle || b is PageFlipSound)) { b.enabled = false; frozenBehaviours.Add(b); }
                }
                // 11/25: 잡상인은 카드 동안 그냥 서 있는 자세로 (아직 시작 전일 때만)
                var sv = t.GetComponentInChildren<SellerVillain>(true);
                if (sv != null && sv.CurrentState == SellerVillain.State.Intro && !sv.Started) { var r = sv.GetComponent<NpcReactor>(); if (r != null) r.StandRelaxed("Talk"); }
            }
        }
        else
        {
            foreach (var (a, sp) in frozenAnims) if (a != null) a.speed = sp == 0f ? 1f : sp;
            foreach (var b in frozenBehaviours) if (b != null) b.enabled = true;
            foreach (var r in frozenReactors) if (r != null) r.paused = false;
            frozenAnims.Clear(); frozenBehaviours.Clear(); frozenReactors.Clear();
        }
    }

    // ───────── 소음원 소리 크기 (11/21): 블랙아웃 = 0 → 밝아지면 서서히 1
    //  인물(NPC_)·소품(Prop_) 아래 AudioSource 전부. 각 스크립트가 바꾸는 음량은 그대로 두고 그 위에 곱함
    float noiseGain, noiseTarget;
    readonly Dictionary<AudioSource, (float set, float written)> noiseSrc = new Dictionary<AudioSource, (float, float)>();
    float noiseScan;
    void UpdateNoiseGain()
    {
        float rate = noiseTarget > noiseGain ? 1f / Mathf.Max(0.05f, noiseFadeInSeconds) : 1f / Mathf.Max(0.05f, fadeSeconds);
        noiseGain = Mathf.MoveTowards(noiseGain, noiseTarget, Time.deltaTime * rate);
        float g = noiseGain * noiseGain;   // 처음엔 천천히 커지게
        var mix = SubwayAudioMix.Instance;
        if ((noiseScan -= Time.deltaTime) <= 0f)
        {
            noiseScan = 0.5f;
            foreach (var a in FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                // 11/26: Meta XR Audio — 3D 소리에만 (화면 UI·2D 소리는 그대로)
                // 11/26 2차: 인물·소품·효과음만 (객차 주행음·안내방송·문 소리는 Meta XR Audio에서 빼서 예전처럼 — Quest에서 안 들리던 문제)
                if (mix != null && a.spatialBlend > 0.5f && IsNoise(a.transform)) { if (a.spatialize != mix.metaXRAudio) SubwayAudioMix.SetSpatialize(a, mix.metaXRAudio); mix.ApplyBoost(a); }
                else if (a.spatialize && !IsNoise(a.transform) && a.GetComponentInParent<SubwaySoundDirector>() != null) SubwayAudioMix.SetSpatialize(a, false);
                // 11/26: 지하철 소리(주행음·문)·안내방송(천장 스피커)을 음량 1보다 더 크게
                if (mix != null && !IsNoise(a.transform) && (a.GetComponentInParent<SubwaySoundDirector>() != null || a.name.StartsWith("SFX_") || a.transform.parent != null && a.transform.parent.name.StartsWith("SFX_")))
                {
                    var gf = a.GetComponent<GainFilter>(); if (gf == null) gf = a.gameObject.AddComponent<GainFilter>();
                    bool ann = false; for (var t = a.transform; t != null; t = t.parent) if (t.name.Contains("CeilingSpeaker") || t.name.Contains("Announce")) { ann = true; break; }
                    gf.gainDb = ann ? mix.announceGainDb : mix.trainGainDb;
                }
                if (!noiseSrc.ContainsKey(a) && IsNoise(a.transform)) { noiseSrc[a] = (a.volume, -1f); mixInfo[a] = (SubwayAudioMix.Classify(a), a.minDistance); }
            }
        }
        var keys = new List<AudioSource>(noiseSrc.Keys);
        foreach (var a in keys)
        {
            if (a == null) { noiseSrc.Remove(a); mixInfo.Remove(a); continue; }
            var v = noiseSrc[a];
            if (!Mathf.Approximately(a.volume, v.written)) v.set = a.volume;   // 스크립트가 음량을 바꿈 → 그 값을 기준으로
            // 11/26: 종류별 크기 — 1보다 작으면 음량을 줄이고, 크면 최소 거리를 늘려 멀리서도 크게
            float m = 1f;
            if (mix != null && mixInfo.TryGetValue(a, out var info))
            {
                m = mix.Gain(info.cat);
                float wantMin = info.min * Mathf.Max(1f, m);
                if (!Mathf.Approximately(a.minDistance, wantMin)) { a.minDistance = wantMin; if (a.maxDistance < wantMin * 2f) a.maxDistance = wantMin * 2f; }
            }
            float w = v.set * g * Mathf.Min(1f, m); a.volume = w; noiseSrc[a] = (v.set, a.volume);
        }
    }
    readonly Dictionary<AudioSource, (SubwayAudioMix.Cat cat, float min)> mixInfo = new Dictionary<AudioSource, (SubwayAudioMix.Cat, float)>();
    static bool IsNoise(Transform t)
    {
        for (; t != null; t = t.parent) if (t.name.StartsWith("NPC_") || t.name.StartsWith("Prop_") || t.name.StartsWith("Sfx_")) return true;
        return false;
    }

    // ───────── 미션 카드 (블랙아웃 위에 보이게 — 페이드보다 늦게, 깊이 무시하고 그림)
    [Header("미션 카드 아이콘 (12/05)")]
    public float cardIconSize = 120f;   // 12/05: 80→120
    public Color cardIconColor = new Color(0f, 0.66f, 0.3f, 1f);   // 2호선 초록
    void BuildCard()
    {
        // 11/21 2차: Canvas를 붙이면 Transform이 RectTransform으로 바뀌어 미리 받아 둔 Transform이 사라짐(=null) → 카드가 안 보이던 원인
        var go = new GameObject("SceneCard", typeof(RectTransform));
        card = go.AddComponent<Canvas>(); cardRoot = go.transform; card.renderMode = RenderMode.WorldSpace; card.sortingOrder = 100;
        if (Camera.main != null) card.worldCamera = Camera.main;
        var rt = go.GetComponent<RectTransform>(); rt.sizeDelta = new Vector2(1120f, 700f); go.transform.localScale = Vector3.one * 0.0006f;   // 12/03: 0.6×0.38m → 0.67×0.42m (미션 문구가 길어져서)
        var mat = new Material(Canvas.GetDefaultCanvasMaterial()) { renderQueue = 4995 };
        mat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
        Text T(string n, Font f, int size, Color c, float y, float h, FontStyle st = FontStyle.Normal)
        {
            var g = new GameObject(n); g.transform.SetParent(go.transform, false);
            var r = g.AddComponent<RectTransform>(); r.anchorMin = new Vector2(0f, 1f); r.anchorMax = new Vector2(1f, 1f); r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = new Vector2(0f, -y); r.sizeDelta = new Vector2(-80f, h);
            var tx = g.AddComponent<Text>(); tx.font = f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tx.fontSize = size; tx.color = c; tx.alignment = TextAnchor.UpperCenter; tx.lineSpacing = 1.15f; tx.fontStyle = st;
            tx.horizontalOverflow = HorizontalWrapMode.Wrap; tx.verticalOverflow = VerticalWrapMode.Overflow; tx.material = mat;
            return tx;
        }
        {   // 어두운 판 (블랙아웃 없이도 글자가 보이게)
            var bg = new GameObject("Panel"); bg.transform.SetParent(go.transform, false);
            var br = bg.AddComponent<RectTransform>(); br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.sizeDelta = Vector2.zero;
            var img = bg.AddComponent<Image>(); img.color = new Color(0.05f, 0.05f, 0.07f, 0.92f); img.material = mat;
        }
        {   // 12/05: 제목 위 지하철 아이콘 (조원 이미지 Resources/UI/Train_Icon.png, 흰 아이콘을 2호선 초록으로 칠함)
            var tex = Resources.Load<Texture2D>("UI/Train_Icon");
            if (tex != null)
            {
                var ig = new GameObject("TrainIcon"); ig.transform.SetParent(go.transform, false);
                var ir = ig.AddComponent<RectTransform>(); ir.anchorMin = ir.anchorMax = new Vector2(0.5f, 1f); ir.pivot = new Vector2(0.5f, 1f);
                ir.anchoredPosition = new Vector2(0f, -30f); ir.sizeDelta = new Vector2(cardIconSize, cardIconSize);
                var ri = ig.AddComponent<RawImage>(); ri.texture = tex; ri.color = cardIconColor; ri.material = mat; ri.raycastTarget = false;
            }
        }
        float ty = 30f + cardIconSize + 10f;   // 아이콘 아래로 제목·본문을 내림
        cardTitle = T("Title", titleFont, 64, Color.white, ty, 90f);
        cardBody = T("Body", bodyFont, 36, new Color(0.9f, 0.9f, 0.9f), ty + 125f, 600f - (ty + 125f));   // 12/03: 40→36 / 2차: 제목과 간격 넓힘 + 남는 공간 세로 가운데 (짧은 #3도 가운데)
        cardBody.alignment = TextAnchor.MiddleCenter; cardBody.verticalOverflow = VerticalWrapMode.Truncate; cardBody.lineSpacing = 1.2f;
        cardFoot = T("Foot", bodyFont, 36, new Color(1f, 0.82f, 0.35f), 620f, 60f);
        go.SetActive(false);
    }
    void ShowCard(string title, string body, string foot)
    {
        if (cardRoot == null) return;
        cardTitle.text = title; cardBody.text = body; cardFoot.text = foot;
        if (head != null)
        {
            Vector3 fw = head.forward; fw.y = 0f; if (fw.sqrMagnitude < 1e-4f) fw = Vector3.forward; fw.Normalize();
            cardRoot.position = head.position + fw * cardDistance; cardRoot.rotation = Quaternion.LookRotation(fw);
        }
        cardRoot.gameObject.SetActive(true);
        Debug.Log($"[Scenes] 카드 표시: '{title}' 위치 {cardRoot.position:F2}");
    }
    void HideCard() { if (cardRoot != null) cardRoot.gameObject.SetActive(false); }

    // ───────── 컨트롤러 이동 끄기 (텔레포트·회전·미끄러지기·중력 몸통)
    void DisableLocomotion()
    {
        // 11/21 2차: 컴포넌트를 하나씩 끄면 이동 상태가 멈춘 채 남아 '동그란 시야(터널 효과)'가 고정됨
        //            → 이동 관련 오브젝트(Locomotor·텔레포트) 자체를 꺼서 깨끗하게 멈춤. 손 잡기 등은 그대로
        var names = new List<string>();
        var root = GameObject.Find("[BuildingBlock] OVRInteractionComprehensive");
        if (root != null)
        {
            var targets = new List<GameObject>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!(t.name.Contains("Locomot") || t.name.Contains("Teleport"))) continue;
                bool parentListed = false;
                for (var p = t.parent; p != null; p = p.parent) if (targets.Contains(p.gameObject)) { parentListed = true; break; }
                if (!parentListed) targets.Add(t.gameObject);
            }
            foreach (var g in targets) { if (g.activeSelf) { g.SetActive(false); names.Add(g.name); } }
        }
        else Debug.LogWarning("[Scenes] [BuildingBlock] OVRInteractionComprehensive 를 못 찾음 — 이동 기능은 그대로");
        foreach (var cc in FindObjectsByType<CharacterController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { cc.enabled = false; names.Add("CharacterController(" + cc.name + ")"); }
        Debug.Log($"[Scenes] 컨트롤러 이동 끔: {(names.Count > 0 ? string.Join(", ", names) : "(해당 없음)")}");
    }

    // ───────── 테스트
    [ContextMenu("테스트: 지금 씬 성공 처리 (N 키)")]
    public void Skip() => skip = true;
    [ContextMenu("테스트: 지금 씬 시간 초과 처리 (F 키)")]
    public void FailNow() => failNow = true;
    static bool KeyPressed(bool fail)
    {
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
        var k = UnityEngine.InputSystem.Keyboard.current; return k != null && (fail ? k.fKey : k.nKey).wasPressedThisFrame;
#elif UNITY_EDITOR
        return Input.GetKeyDown(fail ? KeyCode.F : KeyCode.N);
#else
        return false;
#endif
    }
}
