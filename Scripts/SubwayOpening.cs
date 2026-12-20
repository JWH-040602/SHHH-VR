using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 11/26: 오프닝 — 승강장에서 선로를 바라보는 1인칭 → 'SHHH!' 타이틀이 지하철처럼 달려 들어와 급정거하며 "쉬-이!"
///  → 의자에 앉으면 터널 쪽에서 열차 불빛·소리가 다가옴 → 블랙아웃 → 상황 문구 → 씬 1
///  · 객차는 겉면이 없어서 보여 주지 않음 (오프닝 동안 객차를 숨기고, 열차는 불빛·소리로만)
///  · 소리 파일이 오면 아래 '소리' 칸에 넣기만 하면 됨 (비어 있으면 코드로 만든 임시 소리)
///  · 씬 사이 카메라 플래시의 '찰칵'(shutterClip)도 여기서 넣음
/// </summary>
public class SubwayOpening : MonoBehaviour
{
    [Tooltip("끄면 오프닝 없이 바로 씬 1 (에디터 테스트용)")] public bool playOpening = true;

    [Header("시작 화면 (11/29) — 깜깜한 화면에 타이틀 + [시작하기] 버튼, 손가락으로 누르면 오프닝 시작")]
    public bool showStartScreen = true;
    public string startButtonText = SubwayTexts.StartButton;
    public string startHintText = SubwayTexts.StartHint;   // 12/03: 버튼 아래 깜빡이는 안내
    [Tooltip("버튼까지 거리(m) / 눈높이보다 아래(m) — 팔을 뻗어 편하게 누를 위치")] public float startDistance = 0.5f, startBelowEye = 0.22f;
    [Tooltip("버튼 누를 때 '딸깍'(비우면 임시 소리)")] public AudioClip startClickClip;

    [Header("타이틀")]
    public Sprite titleSprite;
    [Tooltip("머리에서 타이틀까지 거리(m)")] public float titleDistance = 3.2f;
    [Tooltip("타이틀 가로 크기(m)")] public float titleWidth = 4.8f;   // 11/26: 2.4→3.6→4.8 (Quest에서 작아서)
    [Tooltip("눈높이보다 위로(m)")] public float titleUp = 0.15f;
    [Tooltip("오른쪽 이만큼(m) 밖에서 달려 들어옴")] public float slideFrom = 5f;
    [Tooltip("달려 들어오는 시간(초)")] public float slideSeconds = 0.85f;
    [Tooltip("11/26: 화면이 밝아진 뒤 타이틀이 나오기까지(초) — 승강장을 먼저 둘러보게")] public float titleDelay = 3f;
    [Tooltip("11/26: 켜면 타이틀 거리를 반대편 선로 위로 자동으로 맞춤 (끄면 Title Distance 그대로)")] public bool titleOverTrack = true;
    [Tooltip("11/26 2차: 켜면 타이틀을 '승강장에서 선로를 정면으로 보는 방향'에 고정 (끄면 그 순간 고개 방향 앞) — 처음 고개 방향에 따라 오른쪽으로 치우치던 문제")] public bool titleFacePlatform = true;
    [Tooltip("11/26 2차: 타이틀·안내 글자를 늘 맨 앞에 그림 (승강장 기둥에 가려지지 않게)")] public bool titleOnTop = true;

    [Tooltip("11/26: '의자에 앉으면 시작합니다' 글자 높이(m)")] public float hintHeight = 0.3f;

    [Header("상황 문구 (블랙아웃 위)")]
    public string line1 = SubwayTexts.OpeningLine1;
    public string line2 = SubwayTexts.OpeningLine2;
    public string line3 = SubwayTexts.OpeningLine3;   // 12/03: 세 줄
    [Tooltip("한 줄이 나타나는 시간(초)")] public float lineFade = 1f;
    [Tooltip("첫 줄 뒤 둘째 줄까지(초)")] public float lineGap = 1.6f;
    [Tooltip("두 줄 다 보인 뒤 머무는 시간(초)")] public float linesHold = 2.8f;

    [Header("승강장 자리 (객차 기준, m) — 객차 가운데에서 승강장 쪽으로")]
    [Tooltip("객차 가운데에서 옆으로 떨어진 거리 (승강장 쪽은 자동으로 찾음)")] public float platformX = 3.4f;
    [Tooltip("객차 앞뒤 위치")] public float platformZ = 0f;
    [Tooltip("11/26: 객차 반대편(뒤쪽) 선로를 바라봄 — 승강장 가장자리에서 이만큼(m) 안쪽에 섬 (가장자리는 자동으로 찾음)")] public float backFromEdge = 2.3f;
    [Tooltip("승강장 가장자리에서 선로 가운데까지(m)")] public float edgeToTrack = 1.5f;

    [Header("열차 진입")]
    [Tooltip("앉은 뒤 블랙아웃까지(초) — 진입 멜로디 → 열차 소리·터널 빛·바람")] public float arrivalSeconds = 10.5f;
    [Tooltip("11/26 B안: 진입 멜로디 시작 뒤 열차 소리가 시작되기까지(초)")] public float trainDelay = 1.2f;
    [Tooltip("빛(조명)이 출발하는 거리 / 멈추는 거리(m, 터널 쪽) — 빛 자체는 안 보이고 벽·바닥이 밝아짐")] public float lightFrom = 30f, lightTo = 9f;
    [Tooltip("11/26 B안: 터널 입구까지 거리(m, 선로 가운데 기준) — 이 자리에서 빛이 번져 나옴 (승강장 길이 약 28m)")] public float tunnelMouth = 14.5f;
    [Tooltip("11/26 B안: 바람(먼지·종이 조각) 세기 0~2")] [Range(0f, 2f)] public float windStrength = 0.6f;   // 11/26 2차: 1 → 0.6 (너무 하얗고 많이 보여서)
    [Tooltip("11/26 2차: 진입 조명 최대 밝기 (9 → 16)")] public float lightMax = 16f;
    [Tooltip("에디터(시뮬레이터)는 앉을 수 없어서 이 시간(초) 뒤 자동 진행")] public float editorSeatWait = 3f;

    [Header("소리 — 파일이 오면 여기에 넣기 (비우면 임시 소리)")]
    [Tooltip("\"쉬-이!\" 사람 목소리 — 타이틀이 멈출 때")] public AudioClip shushClip;
    [Range(0f, 1f)] public float shushVolume = 1f;
    [Tooltip("타이틀이 달려 들어올 때 '휙'")] public AudioClip titleWhooshClip;
    [Range(0f, 1f)] public float whooshVolume = 0.65f;   // 11/26: 증폭 없이 0.35는 작아서 0.65
    [Tooltip("11/26: 타이틀이 멈춘 뒤 '쉬-이!'까지(초)")] public float shushDelay = 0.5f;
    [Tooltip("11/26: '쉬-이!' 할 때 타이틀 위쪽이 부푸는 정도 (0.25 = 25%)")] public float shushPuff = 0.25f;
    [Tooltip("11/26: '쉬-이!'가 최대 크기로 들리는 거리(m) — 클수록 멀리서도 크게")] public float shushMinDistance = 6f;
    [Tooltip("11/26: '쉬-이!' 뒤 열차 진입을 시작할 수 있기까지(초)")] public float afterShush = 1f;
    [Tooltip("승강장 웅성임·공조 소리 (반복)")] public AudioClip platformAmbienceClip;
    [Range(0f, 1f)] public float ambienceVolume = 0.35f;
    [Tooltip("승강장에서 듣는 열차 진입 소리 — 불빛과 함께 터널 쪽에서 다가옴")] public AudioClip arrivalClip;
    [Range(0f, 1f)] public float arrivalVolume = 0.9f;
    [Tooltip("(선택) 승강장 진입 안내방송 \"열차가 들어오고 있습니다\"")] public AudioClip arrivalAnnounceClip;
    [Range(0f, 1f)] public float announceVolume = 0.7f;
    [Tooltip("씬 사이 카메라 플래시 '찰칵'")] public AudioClip shutterClip;
    [Range(0f, 1f)] public float shutterVolume = 0.9f;

    // ───────── 내부
    SubwayScenes sc; Transform head, car, title, titleImgT, hint, lights; Image titleImg; Text hintText; readonly List<Image> speedLines = new List<Image>();
    AudioSource amb, arrive; Light lamp;
    readonly List<(Renderer r, bool on)> hiddenRenderers = new List<(Renderer, bool)>();
    readonly List<(AudioSource a, bool mute)> mutedAudio = new List<(AudioSource, bool)>();
    float side = 1f, floorY, trackDist = -1f; Vector3 trackCenter, lookDir = Vector3.forward, standPos; Vector3 rigPos0; Quaternion rigRot0; bool blockerWas;

    public IEnumerator Run(SubwayScenes scenes)
    {
        sc = scenes; head = sc.Head;
        var carGo = GameObject.Find("SubwayCar_Root"); car = carGo != null ? carGo.transform : null;
        if (head == null || sc.rig == null || car == null) { Debug.LogWarning("[Opening] 머리·Camera Rig·객차를 못 찾아 오프닝 건너뜀"); yield break; }
        Setup();
        if (showStartScreen) yield return StartScreen();   // 11/29: 시작 버튼 화면 (진행자가 실행해 두면 플레이어가 버튼을 눌러 시작)
        Debug.Log("[Opening] 시작 — 승강장에서 타이틀");
        BuildTitle(); BuildHint();
        amb = MakeSource("OpeningAmbience", head, false); amb.clip = platformAmbienceClip != null ? platformAmbienceClip : Synth.RoomTone(); amb.loop = true; amb.volume = ambienceVolume; amb.Play();

        // 밝아짐
        yield return sc.FadeOpening(0f, 1.4f);
        yield return new WaitForSeconds(titleDelay);

        // 타이틀 달려 들어옴 → 급정거 + "쉬-이!"
        Vector3 fwd = titleFacePlatform ? lookDir : Flat(head.forward), right = Vector3.Cross(Vector3.up, fwd);
        float td = titleOverTrack && trackDist > 0f ? Mathf.Clamp(trackDist, 2.5f, 6f) : titleDistance;
        Vector3 basePos = titleFacePlatform ? new Vector3(standPos.x, head.position.y, standPos.z) : head.position;   // 서 있는 자리 기준 정면
        Vector3 rest = basePos + fwd * td + Vector3.up * titleUp;
        title.rotation = Quaternion.LookRotation(fwd, Vector3.up);
        title.gameObject.SetActive(true);
        PlayAt(titleWhooshClip != null ? titleWhooshClip : Synth.Whoosh(), rest + right * 2f, whooshVolume, 3f, false);   // 11/26: 증폭 안 함 (찢어지던 소리)
        for (float t = 0f; t < slideSeconds; t += Time.deltaTime)
        {
            float k = t / slideSeconds, e = 1f - Mathf.Pow(1f - k, 3f);   // 처음 빠르게, 끝에서 브레이크
            title.position = rest + right * slideFrom * (1f - e);
            SetSpeedLines(1f - k * 0.3f, 1f);
            titleImgT.localScale = new Vector3(1f + 0.06f * (1f - k), 1f - 0.03f * (1f - k), 1f);   // 달릴 땐 살짝 길쭉
            yield return null;
        }
        title.position = rest;
        // 급정거: 앞으로 쏠림(찌그러짐) → 통통 튀며 제자리, 속도선은 사라짐
        for (float t = 0f; t < 0.7f; t += Time.deltaTime)
        {
            float k = t / 0.7f, b = Mathf.Exp(-k * 5f) * Mathf.Cos(k * 18f);
            titleImgT.localScale = new Vector3(1f - 0.1f * b, 1f + 0.08f * b, 1f) * (1f + 0.08f * Mathf.Exp(-k * 6f));
            titleImgT.localRotation = Quaternion.Euler(0f, 0f, 3f * b);
            SetSpeedLines(0f, 1f - k);
            yield return null;
        }
        titleImgT.localScale = Vector3.one; titleImgT.localRotation = Quaternion.identity; SetSpeedLines(0f, 0f);

        // 11/26: 멈추고 잠깐 뒤 "쉬-이!" — 타이틀이 말하듯 위쪽이 부풀었다가 통통 튀며 제 크기로 (휙 소리와 안 겹치게)
        yield return new WaitForSeconds(shushDelay);
        var sh = shushClip != null ? shushClip : Synth.Shush();
        PlayAt(sh, rest, shushVolume, shushMinDistance, true);
        Debug.Log("[Opening] 타이틀 정지 → \"쉬-이!\"");
        StartCoroutine(DuckAmbience(sh.length));
        float puffIn = Mathf.Min(0.25f, sh.length * 0.35f), hold = Mathf.Max(0f, sh.length - puffIn - 0.1f);
        for (float t = 0f; t < puffIn; t += Time.deltaTime) { float k = Mathf.SmoothStep(0f, 1f, t / puffIn); titleImgT.localScale = new Vector3(1f + 0.06f * k, 1f + shushPuff * k, 1f); Wobble(0.004f); yield return null; }
        for (float t = 0f; t < hold; t += Time.deltaTime) { float q = 1f + 0.015f * Mathf.Sin(t * 40f); titleImgT.localScale = new Vector3(1.06f, (1f + shushPuff) * q, 1f); yield return null; }   // 쉬- 하는 동안 살짝 떨림
        for (float t = 0f; t < 0.8f; t += Time.deltaTime)
        {
            float k = t / 0.8f, b = Mathf.Exp(-k * 4.5f) * Mathf.Cos(k * 16f);   // 통통 튀며 제자리
            titleImgT.localScale = new Vector3(1f + 0.06f * b, 1f + shushPuff * b, 1f); yield return null;
        }
        titleImgT.localScale = Vector3.one;
        yield return new WaitForSeconds(afterShush);

        // 앉을 때까지 (덜컹덜컹 + 안내 글자)
        float sat = 0f, waited = 0f; hint.gameObject.SetActive(true);
        while (true)
        {
            waited += Time.deltaTime;
            Wobble(0.004f);
            hintText.color = new Color(1f, 0.85f, 0.35f, waited < 1.5f ? 0f : 0.55f + 0.45f * Mathf.Sin(Time.time * 4f));
            bool seated = sc.HeadHeightNow <= sc.seatedHeadHeight;
            sat = seated ? sat + Time.deltaTime : 0f;
            if (sat > 0.6f || sc.ConsumeSkip() || Application.isEditor && waited > editorSeatWait) break;
            yield return null;
        }
        hint.gameObject.SetActive(false);
        Debug.Log($"[Opening] 앉음 확인({waited:0.0}초) → 열차 진입");

        // 11/26 B안 열차 진입 — 진입 멜로디(승강장 스피커) → 터널 입구가 점점 환해지고 빛이 승강장까지 번짐 + 열차 소리가 터널에서 다가옴
        //  → 바람에 먼지·종이 조각이 날리고 타이틀이 흔들림 → 가장 밝아질 때 블랙아웃 (열차 모습은 보이지 않음)
        Vector3 dir = sc.journey != null ? sc.journey.travelDirection.normalized : Vector3.forward;
        Vector3 c0 = trackCenter; c0.y = floorY + 0.6f;
        Vector3 from = c0 - dir * lightFrom, to = c0 - dir * lightTo, mouth = c0 - dir * tunnelMouth + Vector3.up * 0.6f;
        BuildLights(from, mouth, dir);
        if (arrivalAnnounceClip != null) Play2D(arrivalAnnounceClip, announceVolume);   // 승강장 전체 스피커 — 방향 없이(2D)
        bool trainStarted = false;
        for (float t = 0f; t < arrivalSeconds; t += Time.deltaTime)
        {
            if (!trainStarted && t >= trainDelay) { trainStarted = true; arrive.clip = arrivalClip != null ? arrivalClip : Synth.Arrival(arrivalSeconds + 2f); arrive.volume = arrivalVolume; arrive.Play(); }
            float k = t / arrivalSeconds, e = 1f - (1f - k) * (1f - k);   // 들어오며 감속
            lights.position = Vector3.Lerp(from, to, e);
            lamp.intensity = Mathf.Lerp(0.1f, lightMax, k * k * k);
            float g = Mathf.Clamp01((k - 0.15f) / 0.85f);
            mouthGlow.color = new Color(1f, 0.96f, 0.85f, 0.9f * g * g);
            mouthGlowT.localScale = Vector3.one * (0.005f + 0.009f * g);
            mouthGlowT.rotation = Quaternion.LookRotation(mouthGlowT.position - head.position);
            float w = Mathf.Clamp01((k - 0.35f) / 0.65f) * windStrength;   // 바람은 후반에
            var em = dust.emission; em.rateOverTime = 80f * w;
            var em2 = paper.emission; em2.rateOverTime = 3f * w;
            var mn = dust.main; mn.startSpeed = new ParticleSystem.MinMaxCurve(2f + 4f * w, 4f + 6f * w);
            var mn2 = paper.main; mn2.startSpeed = new ParticleSystem.MinMaxCurve(2f + 3f * w, 3f + 5f * w);
            Wobble(0.004f + 0.03f * k * k);
            amb.volume = ambienceVolume * (1f - 0.6f * k);
            if (t > arrivalSeconds - 1.2f && !fading) StartCoroutine(FadeOut());
            yield return null;
        }
        while (fading) yield return null;

        // 정리 (깜깜한 동안)
        StartCoroutine(FadeAudio(arrive, 2f)); StartCoroutine(FadeAudio(amb, 1f));
        Restore();
        Destroy(title.gameObject); Destroy(hint.gameObject); Destroy(lights.gameObject, 2.5f); Destroy(mouthGlowT.gameObject); Destroy(dust.gameObject); Destroy(paper.gameObject);

        // 상황 문구
        yield return Lines();
        Debug.Log("[Opening] 끝 → 씬 1");
    }
    bool fading;
    IEnumerator FadeOut() { fading = true; yield return sc.FadeOpening(1f, 1.1f); fading = false; }

    // ───────── 11/29: 시작 화면
    //  · 깜깜한 화면 위에 패널(타이틀 + [시작하기] 버튼)이 머리 앞에 떠 있고, 고개를 돌리면 천천히 따라옴
    //  · 검지 끝(손 추적) 또는 손이 버튼을 뚫고 지나가면 눌림 / 컨트롤러는 버튼에 대고 트리거 / 에디터는 Space·Enter·N
    IEnumerator StartScreen()
    {
        var mat = new Material(Canvas.GetDefaultCanvasMaterial()) { renderQueue = 4995 }; mat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);   // 블랙아웃 위에 보이게
        var go = new GameObject("StartScreen", typeof(RectTransform)); var panel = go.transform;
        var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 300;
        ((RectTransform)panel).sizeDelta = new Vector2(1000f, 700f); panel.localScale = Vector3.one * 0.0005f;   // 0.5m × 0.35m
        Image Img(Transform parent, Vector2 size, Vector2 pos, Color c, Sprite sp = null)
        {
            var g = new GameObject("Img", typeof(RectTransform)); g.transform.SetParent(parent, false);
            var rt = (RectTransform)g.transform; rt.sizeDelta = size; rt.anchoredPosition = pos;
            var im = g.AddComponent<Image>(); im.color = c; im.sprite = sp; im.material = mat; im.raycastTarget = false; if (sp != null) im.preserveAspect = true; return im;
        }
        // 11/29 2차: 검은 화면에 회색 [시작] 버튼만 (타이틀·배경판·안내 문구 없음)
        var btn = Img(panel, new Vector2(460f, 150f), Vector2.zero, BtnGray);
        var bt = MakeText(btn.transform, startButtonText, 70); bt.material = mat; bt.rectTransform.sizeDelta = new Vector2(460f, 150f); bt.rectTransform.anchoredPosition = Vector2.zero; bt.color = Color.white;
        var ht = MakeText(panel, startHintText, 48, 170f); ht.material = mat;   // 12/03: 안내 문구 다시 (깜빡임) — 2차: 버튼 위, 34→48
        Vector3 Want() { Vector3 f = Flat(head.forward); return head.position + f * startDistance - Vector3.up * startBelowEye; }
        panel.position = Want(); panel.rotation = Quaternion.LookRotation(Flat(head.forward));
        // 손가락 끝 찾기 (손 추적 뼈대)
        var tips = new List<Transform>(); var anchors = new List<Transform>();
        foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (t.name == "LeftHandAnchor" || t.name == "RightHandAnchor") anchors.Add(t);
        Debug.Log("[Opening] 시작 화면 — [" + startButtonText + "] 버튼을 누르면 시작");
        float hold = 0f; bool pressed = false; Vector3 btnScale = btn.rectTransform.localScale;
        while (!pressed)
        {
            if (tips.Count == 0)
                foreach (var sk in FindObjectsByType<OVRSkeleton>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    if (sk.IsInitialized && sk.Bones != null) foreach (var b in sk.Bones) if (b != null && b.Transform != null && b.Id.ToString().Contains("IndexTip")) tips.Add(b.Transform);
            // 천천히 따라옴 (진행자가 씌워 준 뒤 고개를 돌려도 앞에)
            panel.position = Vector3.Lerp(panel.position, Want(), Time.deltaTime * 1.5f);
            panel.rotation = Quaternion.Slerp(panel.rotation, Quaternion.LookRotation(panel.position - head.position - Vector3.up * (panel.position.y - head.position.y)), Time.deltaTime * 3f);
            // 버튼 위의 손가락: 버튼 면 기준 (가로·세로 안 + 앞 3cm ~ 뒤 6cm)
            float best = 99f;
            var pts = new List<Vector3>(); foreach (var t in tips) if (t != null && t.gameObject.activeInHierarchy) pts.Add(t.position);
            if (pts.Count == 0) foreach (var a in anchors) if (a != null) pts.Add(a.position);
            foreach (var p in pts)
            {
                Vector3 l = btn.rectTransform.InverseTransformPoint(p);   // 단위: 캔버스(1 = 0.5mm)
                bool inside = Mathf.Abs(l.x) < 230f + 40f && Mathf.Abs(l.y) < 75f + 40f;
                float depth = -l.z * 0.0005f;   // 버튼 앞(+)/뒤(-) m — 캔버스 앞쪽이 -z
                if (inside) best = Mathf.Min(best, Mathf.Abs(depth));
                if (inside && depth < 0.03f && depth > -0.06f) hold += Time.deltaTime;
            }
            bool keys = Application.isEditor && (KeyDown(KeyCode.Space) || KeyDown(KeyCode.Return) || KeyDown(KeyCode.N));
            bool trig = OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.Touch) && best < 0.08f;
            if (best > 0.08f) hold = 0f;
            // 손가락이 가까이 오면 버튼이 밝아짐
            float near = Mathf.Clamp01(1f - best / 0.1f);
            btn.color = Color.Lerp(BtnGray, new Color(0.62f, 0.62f, 0.64f, 1f), near);   // 손가락이 가까이 오면 밝은 회색
            ht.color = new Color(0.85f, 0.85f, 0.85f, 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(Time.time * 3f)));   // 12/03: 천천히 깜빡임
            if (hold > 0.06f || keys || trig) pressed = true;
            yield return null;
        }
        // 눌림: 딸깍 + 버튼 꾹 → 패널 사라짐
        var click = startClickClip != null ? startClickClip : Synth.Shutter();
        var src = new GameObject("StartClick").AddComponent<AudioSource>(); src.transform.SetParent(head, false); src.spatialBlend = 0f; src.PlayOneShot(click, 0.6f); Destroy(src.gameObject, 1f);
        Debug.Log("[Opening] 시작 버튼 눌림 → 오프닝");
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            float k = t / 0.5f;
            btn.rectTransform.localScale = btnScale * (k < 0.3f ? Mathf.Lerp(1f, 0.9f, k / 0.3f) : Mathf.Lerp(0.9f, 1f, (k - 0.3f) / 0.7f));
            foreach (var im in panel.GetComponentsInChildren<Graphic>()) { var c = im.color; c.a = Mathf.Min(c.a, 1f - k); im.color = c; }
            yield return null;
        }
        Destroy(go);
        yield return new WaitForSeconds(0.4f);
    }
    static readonly Color BtnGray = new Color(0.4f, 0.4f, 0.42f, 1f);
    static bool KeyDown(KeyCode k)
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        var kb = UnityEngine.InputSystem.Keyboard.current; if (kb == null) return false;
        return k == KeyCode.Space ? kb.spaceKey.wasPressedThisFrame : k == KeyCode.Return ? kb.enterKey.wasPressedThisFrame : k == KeyCode.N && kb.nKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(k);
#endif
    }

    // ───────── 준비·되돌리기
    void Setup()
    {
        // 객차 숨기기 (겉면이 없어서) + 객차 안 소리 끄기
        foreach (var r in car.GetComponentsInChildren<Renderer>(true)) { hiddenRenderers.Add((r, r.enabled)); r.enabled = false; }
        // 11/26 2차: 같은 소리를 두 번 담으면(스피커가 객차 아래에 있음) 두 번째에 '이미 꺼짐'이 원래 값으로 기록돼 오프닝 뒤에도 계속 꺼져 있던 문제 → 한 번만
        var seen = new HashSet<AudioSource>();
        void Mute(AudioSource a) { if (a == null || !seen.Add(a)) return; mutedAudio.Add((a, a.mute)); a.mute = true; }
        foreach (var a in car.GetComponentsInChildren<AudioSource>(true)) Mute(a);
        foreach (var n in new[] { "SubwaySound", "SFX_Door", "SFX_Announce" })   // 객차 안 스피커·문 소리도 (승강장에선 안 들려야)
        { var g = GameObject.Find(n); if (g != null) foreach (var a in g.GetComponentsInChildren<AudioSource>(true)) Mute(a); }
        if (sc.journey != null && sc.journey.stationRoot != null) sc.journey.stationRoot.gameObject.SetActive(true);
        var b = sc.Blocker; if (b != null) { blockerWas = b.enabled; b.enabled = false; }   // 객차 밖이라 몸 밀어내기 끔
        // 승강장 쪽 찾기: 객차 양옆 platformX 아래로 바닥이 있는 쪽
        rigPos0 = sc.rig.position; rigRot0 = sc.rig.rotation; floorY = rigPos0.y; side = 1f;
        float best = float.MaxValue;
        foreach (float s in new[] { 1f, -1f })
        {
            Vector3 o = car.TransformPoint(new Vector3(s * platformX, 0f, platformZ)); o.y = rigPos0.y + 2.5f;
            if (Physics.Raycast(o, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(car) && !hit.collider.transform.IsChildOf(sc.rig))
            {
                float d = Mathf.Abs(hit.point.y - rigPos0.y);
                if (d < best) { best = d; side = s; floorY = hit.point.y; }
            }
        }
        if (best == float.MaxValue) Debug.LogWarning("[Opening] 승강장 바닥을 못 찾음 — +쪽, 객차 바닥 높이로");
        // 11/26: 객차 반대편 선로를 봄 — 승강장 가장자리를 찾아 그 안쪽에 섬
        float edge = -1f;
        for (float x = platformX; x < platformX + 15f; x += 0.2f)
        {
            Vector3 o = car.TransformPoint(new Vector3(side * x, 0f, platformZ)); o.y = floorY + 2.5f;
            bool floor = Physics.Raycast(o, Vector3.down, out var h2, 3.2f, ~0, QueryTriggerInteraction.Ignore) && h2.point.y > floorY - 0.3f;
            if (!floor) { edge = x; break; }
        }
        float standX = platformX;
        if (edge > 0f) { standX = Mathf.Max(platformX * 0.8f, edge - backFromEdge); trackCenter = car.TransformPoint(new Vector3(side * (edge + edgeToTrack), 0f, platformZ)); trackDist = edge + edgeToTrack - standX; }
        else { trackCenter = car.TransformPoint(new Vector3(side * (platformX + 4f), 0f, platformZ)); trackDist = -1f; Debug.LogWarning("[Opening] 승강장 반대편 가장자리를 못 찾음"); }
        Vector3 target = car.TransformPoint(new Vector3(side * standX, 0f, platformZ));
        Vector3 look = Flat(car.right * side); lookDir = look; standPos = target;
        Debug.Log($"[Opening] 반대편 선로: 가장자리 객차에서 {edge:F1}m, 서는 자리 {standX:F1}m, 선로까지 {trackDist:F1}m");
        var hl = sc.rig.InverseTransformPoint(head.position); var hf = sc.rig.InverseTransformDirection(head.forward); hf.y = 0f;
        float headYaw = hf.sqrMagnitude > 1e-4f ? Mathf.Atan2(hf.x, hf.z) * Mathf.Rad2Deg : 0f;
        var rot = Quaternion.Euler(0f, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg - headYaw, 0f);
        Vector3 p = target - rot * new Vector3(hl.x, 0f, hl.z);
        sc.rig.SetPositionAndRotation(new Vector3(p.x, floorY, p.z), rot);
        Debug.Log($"[Opening] 승강장 자리: 객차 {(side > 0 ? "+" : "-")}X {platformX}m, 바닥 높이 {floorY:F2} (객차 바닥 {rigPos0.y:F2})");
    }
    void Restore()
    {
        foreach (var (r, on) in hiddenRenderers) if (r != null) r.enabled = on;
        for (int i = mutedAudio.Count - 1; i >= 0; i--) { var (a, m) = mutedAudio[i]; if (a != null) a.mute = m; }
        hiddenRenderers.Clear(); mutedAudio.Clear();
        var b = sc.Blocker; if (b != null) b.enabled = blockerWas;
        sc.rig.SetPositionAndRotation(rigPos0, rigRot0);   // 씬 1이 의자 자리에 맞춰 다시 옮김
    }

    // ───────── 타이틀
    void BuildTitle()
    {
        var go = new GameObject("OpeningTitle", typeof(RectTransform)); title = go.transform;
        var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 30;
        float aspect = titleSprite != null ? titleSprite.rect.height / titleSprite.rect.width : 0.38f;
        ((RectTransform)title).sizeDelta = new Vector2(1000f, 1000f * aspect); title.localScale = Vector3.one * (titleWidth / 1000f);
        // 속도선 (타이틀 뒤 오른쪽으로 길게)
        for (int i = 0; i < 5; i++)
        {
            var l = new GameObject("SpeedLine" + i, typeof(RectTransform)); l.transform.SetParent(title, false);
            var rt = (RectTransform)l.transform; float y = Mathf.Lerp(-0.32f, 0.32f, i / 4f) * 1000f * aspect;
            rt.sizeDelta = new Vector2(Random.Range(500f, 900f), 10f + (i % 2) * 6f); rt.pivot = new Vector2(0f, 0.5f); rt.anchoredPosition = new Vector2(380f + Random.Range(0f, 120f), y);
            var im = l.AddComponent<Image>(); im.color = new Color(0.85f, 0.95f, 1f, 0f); im.raycastTarget = false; speedLines.Add(im);
        }
        var ig = new GameObject("Image", typeof(RectTransform)); ig.transform.SetParent(title, false); titleImgT = ig.transform;
        ((RectTransform)titleImgT).sizeDelta = ((RectTransform)title).sizeDelta; ((RectTransform)titleImgT).pivot = new Vector2(0.15f, 0.1f);   // 앞(왼쪽 아래)을 축으로 쏠림
        ((RectTransform)titleImgT).anchoredPosition = new Vector2((0.15f - 0.5f) * 1000f, (0.1f - 0.5f) * 1000f * aspect);
        titleImg = ig.AddComponent<Image>(); titleImg.sprite = titleSprite; titleImg.preserveAspect = true; titleImg.raycastTarget = false;
        if (titleOnTop) { titleImg.material = OnTopMat(); foreach (var l in speedLines) l.material = OnTopMat(); }
        if (titleSprite == null) titleImg.color = new Color(0.15f, 0.5f, 0.6f, 0.9f);
        go.SetActive(false);
    }
    void SetSpeedLines(float stretch, float alpha)
    {
        for (int i = 0; i < speedLines.Count; i++)
        {
            var im = speedLines[i]; im.color = new Color(0.85f, 0.95f, 1f, 0.7f * alpha * (0.6f + 0.4f * Mathf.Sin(Time.time * 30f + i)));
            im.rectTransform.localScale = new Vector3(0.3f + stretch, 1f, 1f);
        }
    }
    void Wobble(float amp)
    {
        if (titleImgT == null) return;
        float t = Time.time;
        ((RectTransform)titleImgT).anchoredPosition = baseAnchor + new Vector2(Mathf.Sin(t * 23f) * 0.3f, (Mathf.Abs(Mathf.Sin(t * 9f)) - 0.5f) * 2f) * (amp / title.localScale.x);
    }
    Vector2 baseAnchor => new Vector2((0.15f - 0.5f) * 1000f, (0.1f - 0.5f) * ((RectTransform)title).sizeDelta.y);
    void BuildHint()
    {
        var go = new GameObject("OpeningHint", typeof(RectTransform)); hint = go.transform; go.transform.SetParent(null);
        var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 31;
        ((RectTransform)hint).sizeDelta = new Vector2(1600f, 160f); hint.localScale = Vector3.one * (hintHeight / 100f);   // 글자 100 = hintHeight m
        hintText = MakeText(hint, "의자에 앉으면 시작합니다", 100);
        if (titleOnTop) hintText.material = OnTopMat();
        var ol = hintText.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.85f); ol.effectDistance = new Vector2(3f, -3f);
        go.SetActive(false);
        StartCoroutine(FollowHint());
    }
    IEnumerator FollowHint()
    {
        while (hint != null && title != null)
        {
            hint.SetPositionAndRotation(title.position - Vector3.up * (titleWidth * 0.24f + hintHeight * 0.7f), title.rotation);
            yield return null;
        }
    }
    // 11/26 B안: 조명(보이지 않음 — 벽·선로·바닥만 밝힘) + 터널 입구에 번지는 빛 + 바람(먼지·종이)
    Image mouthGlow; Transform mouthGlowT; ParticleSystem dust, paper;
    void BuildLights(Vector3 at, Vector3 mouth, Vector3 dir)
    {
        lights = new GameObject("OpeningTrainLights").transform; lights.position = at;
        lamp = lights.gameObject.AddComponent<Light>(); lamp.type = LightType.Point; lamp.range = 32f; lamp.intensity = 0.1f; lamp.color = new Color(1f, 0.95f, 0.85f);
        arrive = lights.gameObject.AddComponent<AudioSource>(); arrive.spatialBlend = 1f; arrive.minDistance = 6f; arrive.maxDistance = 80f; arrive.rolloffMode = AudioRolloffMode.Logarithmic; arrive.dopplerLevel = 0f;
        var mix = SubwayAudioMix.Instance; arrive.spatialize = mix == null || mix.metaXRAudio; if (mix != null) mix.ApplyBoost(arrive);   // 열차 소리는 터널에서 다가오는 방향이 중요 → Meta XR Audio
        // 터널 입구 빛 번짐 (부드러운 원, 늘 나를 봄)
        var go = new GameObject("TunnelMouthGlow", typeof(RectTransform)); mouthGlowT = go.transform; go.transform.position = mouth;
        var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 5;
        ((RectTransform)go.transform).sizeDelta = new Vector2(1000f, 1000f); go.transform.localScale = Vector3.one * 0.004f;
        mouthGlow = go.AddComponent<Image>(); mouthGlow.sprite = Sprite.Create(Synth.Glow(), new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f)); mouthGlow.raycastTarget = false; mouthGlow.color = new Color(1f, 1f, 1f, 0f);
        // 바람: 터널 쪽에서 불어와 승강장을 지나감 (서 있는 자리 기준 터널 쪽 6m에서 출발)
        Vector3 origin = new Vector3(standPos.x, floorY + 0.7f, standPos.z) - dir * 6f + lookDir * Mathf.Max(0.5f, trackDist * 0.35f);
        dust = MakeWind("OpeningWindDust", origin, dir, 0.012f, 0.03f, new Color(0.45f, 0.43f, 0.4f, 0.4f), Synth.Glow(), 2.5f, false);   // 11/26 2차: 더 작고 어둡게
        paper = MakeWind("OpeningWindPaper", origin, dir, 0.05f, 0.09f, new Color(0.62f, 0.6f, 0.56f, 0.75f), Texture2D.whiteTexture, 3f, true);   // 흰 종이 → 누런 회색
    }
    ParticleSystem MakeWind(string n, Vector3 pos, Vector3 dir, float sizeMin, float sizeMax, Color c, Texture tex, float life, bool spin)
    {
        var go = new GameObject(n); go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Vector3.up));
        var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.loop = true; main.startLifetime = life; main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startColor = c; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 500; main.gravityModifier = spin ? 0.15f : 0.02f;
        if (spin) { main.startRotation3D = false; main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f); }
        var em = ps.emission; em.rateOverTime = 0f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(3f, 1.4f, 1f); sh.randomDirectionAmount = 0.12f;   // 승강장 폭만큼 넓게, 앞(+Z = 바람 방향)으로
        var noise = ps.noise; noise.enabled = true; noise.strength = spin ? 1.2f : 0.5f; noise.frequency = 0.6f;
        if (spin) { var rol = ps.rotationOverLifetime; rol.enabled = true; rol.z = new ParticleSystem.MinMaxCurve(-6f, 6f); }
        var col = ps.colorOverLifetime; col.enabled = true;
        var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;
        var r = go.GetComponent<ParticleSystemRenderer>();
        var m = new Material(Canvas.GetDefaultCanvasMaterial()) { mainTexture = tex, renderQueue = 3100 };   // 빌드에 항상 들어 있는 UI 셰이더 사용
        r.sharedMaterial = m; r.renderMode = ParticleSystemRenderMode.Billboard;
        ps.Play();
        return ps;
    }
    void Play2D(AudioClip c, float vol)
    {
        var g = new GameObject("OpeningAnnounce"); g.transform.SetParent(head, false);
        var a = g.AddComponent<AudioSource>(); a.clip = c; a.volume = vol; a.spatialBlend = 0f; a.spatialize = false; a.Play(); Destroy(g, c.length + 0.2f);
    }

    // ───────── 상황 문구 (깜깜한 화면 위)
    IEnumerator Lines()
    {
        var go = new GameObject("OpeningLines", typeof(RectTransform));
        var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 100;
        ((RectTransform)go.transform).sizeDelta = new Vector2(1600f, 400f); go.transform.localScale = Vector3.one * 0.0012f;
        Vector3 fwd = Flat(head.forward); go.transform.SetPositionAndRotation(head.position + fwd * 2f, Quaternion.LookRotation(fwd));
        // 12/03: 세 줄을 1·2·3 순서로
        var lines = new List<string>(); foreach (var l in new[] { line1, line2, line3 }) if (!string.IsNullOrEmpty(l)) lines.Add(l);
        var mat = new Material(Canvas.GetDefaultCanvasMaterial()) { renderQueue = 4995 }; mat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
        var ts = new List<Text>();
        for (int i = 0; i < lines.Count; i++)
        {
            var tx = MakeText(go.transform, lines[i], 72, (lines.Count - 1) * 60f - i * 120f);
            tx.material = mat; tx.color = new Color(1f, 1f, 1f, 0f); ts.Add(tx);   // 블랙아웃 위에 보이게
        }
        float step = lineFade + lineGap;
        for (float t = 0f; t < step * (ts.Count - 1) + lineFade + linesHold; t += Time.deltaTime)
        {
            for (int i = 0; i < ts.Count; i++) ts[i].color = new Color(1f, 1f, 1f, Mathf.Clamp01((t - step * i) / lineFade));
            yield return null;
        }
        for (float t = 0f; t < 1f; t += Time.deltaTime) { float a = 1f - t; foreach (var tx in ts) tx.color = new Color(1f, 1f, 1f, a); yield return null; }
        Destroy(go);
    }

    // ───────── 도움
    Material onTop;
    Material OnTopMat()   // 깊이 비교 '항상' → 기둥·벽 뒤로 가도 보임 (블랙아웃 4990보다는 아래)
    {
        if (onTop != null) return onTop;
        onTop = new Material(Canvas.GetDefaultCanvasMaterial()) { renderQueue = 3900 };
        onTop.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
        return onTop;
    }
    Text MakeText(Transform parent, string s, int size, float y = 0f)
    {
        var g = new GameObject("Text", typeof(RectTransform)); g.transform.SetParent(parent, false);
        var r = (RectTransform)g.transform; r.sizeDelta = new Vector2(1600f, 120f); r.anchoredPosition = new Vector2(0f, y);
        var tx = g.AddComponent<Text>(); tx.font = sc.bodyFont != null ? sc.bodyFont : (sc.titleFont != null ? sc.titleFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        tx.text = s; tx.fontSize = size; tx.alignment = TextAnchor.MiddleCenter; tx.horizontalOverflow = HorizontalWrapMode.Overflow; tx.raycastTarget = false;
        return tx;
    }
    AudioSource MakeSource(string n, Transform parent, bool spatial)
    {
        var g = new GameObject(n); g.transform.SetParent(parent, false);
        var a = g.AddComponent<AudioSource>(); a.spatialBlend = spatial ? 1f : 0f; a.playOnAwake = false; return a;
    }
    void PlayAt(AudioClip c, Vector3 pos, float vol, float minDist = 1f, bool boost = true)
    {
        if (c == null) return;
        var g = new GameObject("OpeningSfx"); g.transform.position = pos;
        var a = g.AddComponent<AudioSource>(); a.clip = c; a.volume = vol; a.spatialBlend = 1f; a.minDistance = minDist; a.maxDistance = 50f;
        var mix = SubwayAudioMix.Instance; a.spatialize = mix == null || mix.metaXRAudio; if (boost && mix != null) mix.ApplyBoost(a);
        a.Play(); Destroy(g, c.length + 0.2f);
    }
    IEnumerator DuckAmbience(float sec)
    {
        if (amb == null) yield break;
        for (float t = 0f; t < sec + 0.8f; t += Time.deltaTime) { amb.volume = ambienceVolume * (t < sec ? 0.25f : Mathf.Lerp(0.25f, 1f, (t - sec) / 0.8f)); yield return null; }
    }
    static IEnumerator FadeAudio(AudioSource a, float sec)
    {
        if (a == null) yield break; float v = a.volume;
        for (float t = 0f; t < sec && a != null; t += Time.deltaTime) { a.volume = v * (1f - t / sec); yield return null; }
        if (a != null) a.Stop();
    }
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }


    /// 임시 소리 (파일이 없을 때) — 코드로 합성
    public static class Synth
    {
        const int SR = 44100;
        static AudioClip Make(string n, float[] d) { var c = AudioClip.Create(n, d.Length, 1, SR, false); c.SetData(d, 0); return c; }
        /// "쉬-이" — 높은 쉿 소리(밝은 잡음), 짧게 커졌다 길게 사라짐
        public static AudioClip Shush()
        {
            int n = (int)(SR * 1.1f); var d = new float[n]; float lp = 0f, hp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR, w = Random.value * 2f - 1f;
                lp += (w - lp) * 0.55f; hp = 0.92f * (hp + lp - prev); prev = lp;   // 3~7kHz 쯤만 남김
                float env = Mathf.Clamp01(t / 0.06f) * Mathf.Clamp01((1.1f - t) / 0.55f);
                d[i] = hp * env * 0.9f;
            }
            return Make("Shush_Temp", d);
        }
        public static AudioClip Whoosh()
        {
            int n = (int)(SR * 0.7f); var d = new float[n]; float lp = 0f;
            for (int i = 0; i < n; i++) { float t = i / (float)n, env = Mathf.Sin(t * Mathf.PI); env *= env; lp += ((Random.value * 2f - 1f) - lp) * Mathf.Lerp(0.04f, 0.3f, t); d[i] = lp * env * 1.8f; }
            return Make("Whoosh_Temp", d);
        }
        public static AudioClip RoomTone()
        {
            int n = SR * 4; var d = new float[n]; float lp = 0f;
            for (int i = 0; i < n; i++) { lp += ((Random.value * 2f - 1f) - lp) * 0.02f; d[i] = lp * 0.6f; }
            for (int i = 0; i < SR / 5; i++) { float k = i / (SR / 5f); d[i] = d[i] * k + d[n - SR / 5 + i] * (1f - k); }   // 이음새 없게
            return Make("RoomTone_Temp", d);
        }
        /// 열차 진입 — 낮은 굉음이 점점 커지고, 끝에 쇳소리(브레이크)
        public static AudioClip Arrival(float sec)
        {
            int n = (int)(SR * sec); var d = new float[n]; float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR, k = t / sec, w = Random.value * 2f - 1f;
                lp += (w - lp) * 0.012f; lp2 += (lp - lp2) * 0.05f;
                float rumble = lp * 6f * (0.15f + 0.85f * k * k) * (1f + 0.25f * Mathf.Sin(t * 2f * Mathf.PI * (2f + 6f * k)));   // 덜컹
                float squeal = k > 0.7f ? Mathf.Sin(t * 2f * Mathf.PI * (2600f + 200f * Mathf.Sin(t * 7f))) * 0.06f * Mathf.Clamp01((k - 0.7f) / 0.1f) * Mathf.Clamp01((1f - k) / 0.1f) : 0f;
                d[i] = Mathf.Clamp(rumble + lp2 * 3f * k + squeal, -1f, 1f);
            }
            return Make("Arrival_Temp", d);
        }
        /// 카메라 셔터 '찰칵' — 짧은 두 번의 딸깍
        public static AudioClip Shutter()
        {
            int n = (int)(SR * 0.25f); var d = new float[n];
            foreach (var (at, amp) in new[] { (0f, 0.9f), (0.085f, 0.6f) })
            {
                int s = (int)(at * SR);
                for (int i = 0; i < SR / 25 && s + i < n; i++) { float t = i / (float)SR; d[s + i] += ((Random.value * 2f - 1f) * Mathf.Exp(-t * 300f) + Mathf.Sin(t * 2f * Mathf.PI * 1800f) * Mathf.Exp(-t * 500f) * 0.6f) * amp; }
            }
            return Make("Shutter_Temp", d);
        }
        static Texture2D glow;
        public static Texture2D Glow()
        {
            if (glow != null) return glow;
            int n = 64; glow = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float r = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude / (n / 2f); float a = Mathf.Clamp01(1f - r); glow.SetPixel(x, y, new Color(1f, 1f, 1f, a * a)); }
            glow.Apply(); return glow;
        }
    }
}
