using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 11/22: 과자 씬 — 부스러기를 모을 때 시야 위쪽 가운데에 '과자 1개' 완성도 표시
///  · 비어 있는 과자(외곽선) 위에 채워진 과자 그림이 아래에서 위로 차오름 → 다 차면 반짝이며 커졌다 작아짐 (= 이제 봉지에 넣을 수 있음)
///  · 그림 파일이 없으면 임시 원으로 표시. 조원 이미지가 오면 Assets/_Project/UI/Snack/ 에
///    Cookie_Full.png(채워진 과자), Cookie_Empty.png(빈 과자·외곽선) 이름으로 넣고 메뉴 38 다시 실행 → 자동 연결
///  · 첫 부스러기를 모으는 순간부터 보이고, 봉지에 넣으면(해결) 사라짐
/// </summary>
public class SnackProgressUI : MonoBehaviour
{
    public SnackVillain snack;
    public Sprite fullSprite, emptySprite;
    [Header("위치 (머리 기준)")]
    [Tooltip("11/25: 0.9→0.6 — 부스러기를 모으려 모브에 다가가도 모브 앞에 오게")] public float distance = 0.6f;
    [Tooltip("11/25: 항상 맨 앞에 그림 (모브·물건에 가려지지 않음)")] public bool drawOnTop = true;
    [Tooltip("11/25: 봉지로 날아 들어가는 시간(초) — 잘 보이게 천천히")] public float flySeconds = 1.1f;
    [Tooltip("시선보다 위로(m) — 11/25: 너무 위라 잘 안 보여서 0.05 (거리 0.6m 기준 약 5° 위)")] public float up = 0.05f;
    [Tooltip("크기(m)")] public float size = 0.13f;
    [Tooltip("머리를 따라오는 빠르기 (작을수록 느긋하게)")] public float follow = 3f;
    [Header("완성 효과")]
    public Color readyGlow = new Color(1f, 0.85f, 0.3f, 1f);
    public AudioClip readyClip;   // 비우면 소리 없음 (과자 완성 '뽁'은 SnackVillain이 이미 냄)

    [Header("봉지 화살표 (12/01 2차: 가슴 앞에서 시작하는 예전 포물선 + 화살촉은 봉지 입구 위)")]
    [Tooltip("휘어 오르는 높이 = 거리 × 이 값 + 기본 높이 (11/29 값)")] public float bagArcHeight = 0.35f;
    [Tooltip("휘어 오르는 기본 높이(m) (11/29 값)")] public float bagArcLift = 0.12f;
    [Tooltip("화살촉 끝을 봉지 입구보다 이만큼 위에(m) — 화살촉이 봉지 속에 묻히지 않게")] public float bagTipAbove = 0.06f;
    [Tooltip("과자 UI가 화살촉에 닿은 뒤 봉지 속으로 쏙 들어가는 시간(초)")] public float sinkSeconds = 0.3f;

    [Header("부스러기 모으기 안내 글자 (12/03)")]
    [TextArea(1, 3)] public string collectText = SubwayTexts.SnackCollect;
    [Tooltip("학생(봉지)에서 이 거리(m, 바닥 기준) 안으로 오면 보임")] public float collectTextRange = 1.0f;   // 12/03 2차: 1.6→1.0 (너무 미리 나와서)
    [Tooltip("12/03 2차: 화면 가운데 약간 위 — 머리 앞 거리(m) / 시선보다 위(m) / 글자 크기(m)")] public float collectTextDistance = 1.0f, collectTextUp = 0.06f, collectTextHeight = 0.05f;
    [Tooltip("12/10: 봉지 입구 위 높이(m)")] public float collectTextAboveBag = 0.3f;
    Transform collectRoot; Text collectUI; bool collectStarted;
    void CollectText()
    {
        bool mine = SubwayScenes.Instance == null || SubwayScenes.Instance.CurrentPuzzle as Object == snack && SubwayScenes.Instance.Playing;
        if (snack.Progress > 0f) collectStarted = true;   // 12/03: 부스러기를 하나라도 모으기 시작하면 더는 안 띄움
        bool on = false; Vector3 at = Vector3.zero;
        if (mine && !collectStarted && !SubwayScenes.HintsOff && snack.isActiveAndEnabled && !snack.Solved && !snack.CookieReady && snack.BagMouth != null)
        {
            Vector3 d = head.position - snack.BagMouth.position; d.y = 0f;
            on = d.magnitude < collectTextRange;
        }
        if (on && collectRoot == null)
        {
            var go = new GameObject("SnackCollectText", typeof(RectTransform)); collectRoot = go.transform;
            var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 61;
            ((RectTransform)collectRoot).sizeDelta = new Vector2(1000f, 160f);
            var tg = new GameObject("Text", typeof(RectTransform)); tg.transform.SetParent(collectRoot, false); ((RectTransform)tg.transform).sizeDelta = new Vector2(1000f, 160f);
            collectUI = tg.AddComponent<Text>();
            var sc = FindFirstObjectByType<SubwayScenes>();
            collectUI.font = sc != null && sc.titleFont != null ? sc.titleFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            collectUI.fontSize = 56; collectUI.alignment = TextAnchor.MiddleCenter; collectUI.horizontalOverflow = HorizontalWrapMode.Overflow; collectUI.verticalOverflow = VerticalWrapMode.Overflow;
            collectUI.lineSpacing = 1.1f; collectUI.raycastTarget = false; collectUI.material = UiOnTop.Make(3960);
            var ol = tg.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.8f); ol.effectDistance = new Vector2(2f, -2f);
        }
        if (collectRoot == null) return;
        if (collectRoot.gameObject.activeSelf != on) collectRoot.gameObject.SetActive(on);
        if (!on) return;
        collectUI.text = collectText;
        // 시선 방향(위아래 포함) 앞, 약간 위 — 천천히 따라오고, 글자는 기울지 않게 늘 수평
        // 12/10: 머리를 따라다니면 고개 들 때 같이 올라가서 → 다른 씬 안내처럼 과자 학생이 든 봉지 위에 고정 (플레이어 쪽으로 살짝)
        { Vector3 bag = snack.BagMouth.position, toP = head.position - bag; toP.y = 0f; toP = toP.sqrMagnitude > 1e-4f ? toP.normalized : Vector3.forward; at = bag + Vector3.up * collectTextAboveBag + toP * 0.08f; }
        bool justOn = collectRoot.position == Vector3.zero || (collectRoot.position - at).sqrMagnitude > 4f;
        collectRoot.position = justOn ? at : Vector3.Lerp(collectRoot.position, at, 1f - Mathf.Exp(-Time.deltaTime * follow));
        Vector3 fwd = collectRoot.position - head.position;
        collectRoot.rotation = Quaternion.LookRotation(fwd, Vector3.up);
        collectRoot.localScale = Vector3.one * (collectTextHeight / 56f);
        collectUI.color = new Color(1f, 0.92f, 0.5f, 0.7f + 0.3f * (0.5f + 0.5f * Mathf.Sin(Time.time * 5f)));
    }

    ArcArrow toBag;
    Transform head, root; Image fill, back, glow; float shown, pop, flyT, sinkT, flyT0; bool wasReady, logged, flying;
    Vector3 flyFrom, flyCtrl, flyTo, flyScale, flyOffset;

    // 화살표 시작점 = 플레이어 가슴 앞 (봉지 쪽으로 25cm) — 11/29 포물선
    Vector3 ArcStart()
    {
        Vector3 flat = snack.BagMouth.position - head.position; flat.y = 0f; flat = flat.sqrMagnitude > 1e-4f ? flat.normalized : head.forward;
        return head.position - Vector3.up * 0.35f + flat * 0.25f;
    }
    Vector3 ArcEnd() => snack.BagMouth.position + Vector3.up * bagTipAbove;
    Vector3 BagInside() => snack.BagMouth.position - Vector3.up * 0.03f;

    void Start()
    {
        if (snack == null) snack = FindFirstObjectByType<SnackVillain>();
        var cam = Camera.main; if (cam != null) head = cam.transform;
        Build();
    }

    void Build()
    {
        var go = new GameObject("SnackProgressUI", typeof(RectTransform)); root = go.transform;
        var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 40;
        ((RectTransform)root).sizeDelta = new Vector2(200f, 200f);
        Sprite circle = null;
        if (fullSprite == null || emptySprite == null) circle = Circle();
        Image Img(string n, Sprite s, Color c)
        {
            var g = new GameObject(n, typeof(RectTransform)); g.transform.SetParent(root, false);
            ((RectTransform)g.transform).sizeDelta = new Vector2(200f, 200f);
            var im = g.AddComponent<Image>(); im.sprite = s; im.color = c; im.raycastTarget = false; im.preserveAspect = true; return im;
        }
        glow = Img("Glow", circle != null ? circle : (fullSprite != null ? fullSprite : null), new Color(readyGlow.r, readyGlow.g, readyGlow.b, 0f));
        glow.rectTransform.sizeDelta = new Vector2(260f, 260f);
        back = Img("Empty", emptySprite != null ? emptySprite : circle, emptySprite != null ? Color.white : new Color(1f, 1f, 1f, 0.25f));
        fill = Img("Full", fullSprite != null ? fullSprite : circle, fullSprite != null ? Color.white : new Color(0.95f, 0.6f, 0.2f, 0.95f));
        fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Vertical; fill.fillOrigin = (int)Image.OriginVertical.Bottom; fill.fillAmount = 0f;
        if (drawOnTop)
        {
            // UI 기본 셰이더의 깊이 비교를 '항상'으로 → 모브 몸·책·봉지 뒤로 가도 가려지지 않음
            var m = UiOnTop.Make(3990);   // 12/01: 맨 앞 전용 셰이더 — 봉에 가려지던 문제
            glow.material = m; back.material = m; fill.material = m;
        }
        go.SetActive(false);
    }

    static Sprite Circle()
    {
        int n = 128; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float d = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude / (n / 2f);
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 25f)));
        }
        tex.Apply(); return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }

    void LateUpdate()
    {
        if (snack == null || root == null || head == null) return;
        CollectText();
        // 11/29 → 12/01 2차: 과자가 다 모이면 봉지에 넣으라는 포물선 화살표 — 가슴 앞에서 시작해 봉지 입구 '위'에 화살촉
        if (toBag == null) { toBag = ArcArrow.Create("SnackToBagArc"); toBag.arcHeight = bagArcHeight; toBag.lift = bagArcLift; toBag.startTrim = 0f; }
        // 봉지에 넣는 순간 → 화살표를 그 자리에 고정하고, 과자 UI가 화살표 길을 따라 날아감
        //  UI가 지나간 뒤쪽 선은 사라짐(화살표를 '먹으며' 들어감) → 화살촉에 닿으면 봉지 속으로 쏙
        if ((snack.Solved || snack.Inserting) && !flying && shown > 0.5f && fill.fillAmount > 0.9f && snack.BagMouth != null)
        {
            flying = true; flyT = 0f; sinkT = 0f; flyScale = root.localScale;
            Vector3 a = ArcStart(), b = ArcEnd();
            flyFrom = a; flyTo = b; flyCtrl = ArcArrow.UpCtrl(a, b, bagArcHeight, bagArcLift);
            // UI에서 가장 가까운 곡선 위 지점부터 따라감 (UI는 가슴 앞보다 위에 떠 있음)
            float best = float.MaxValue; flyT0 = 0f;
            for (int i = 0; i <= 30; i++) { float t = i / 30f * 0.8f; float d = (ArcArrow.Bez(flyFrom, flyCtrl, flyTo, t) - root.position).sqrMagnitude; if (d < best) { best = d; flyT0 = t; } }
            flyOffset = root.position - ArcArrow.Bez(flyFrom, flyCtrl, flyTo, flyT0);
            toBag.showDot = false;
        }
        if (flying)
        {
            if (snack.BagMouth != null) flyTo = Vector3.Lerp(flyTo, ArcEnd(), 0.2f);   // 봉지가 조금 움직여도 따라감
            if (flyT < 1f)
            {
                // 11/25: 천천히 날아감 — 화살표 위 지점 s를 따라가며, 처음 35% 동안 UI 자리에서 곡선 위로 부드럽게 올라탐
                flyT = Mathf.Min(1f, flyT + Time.deltaTime / Mathf.Max(0.2f, flySeconds));
                float k = Mathf.SmoothStep(0f, 1f, flyT), sPos = Mathf.Lerp(flyT0, 1f, k);
                root.position = ArcArrow.Bez(flyFrom, flyCtrl, flyTo, sPos) + flyOffset * (1f - Mathf.SmoothStep(0f, 1f, flyT / 0.35f));
                root.localScale = flyScale * Mathf.Lerp(1f, 0.6f, k);
                // 화살표: UI 뒤쪽은 지워짐 (처음 0.15초 동안 시작 부분이 UI 쪽으로 줄어들어 붙음)
                toBag.startTrim = Mathf.Lerp(0f, sPos, Mathf.Clamp01(flyT / 0.15f));
                toBag.SetCurve(flyFrom, flyCtrl, flyTo, true);
            }
            else
            {
                // 화살촉에 닿음 → 화살표 사라지고 과자가 봉지 속으로 작아지며 쏙
                toBag.Set(Vector3.zero, Vector3.zero, false);
                sinkT += Time.deltaTime / Mathf.Max(0.05f, sinkSeconds);
                float sink = Mathf.Clamp01(sinkT);
                root.position = Vector3.Lerp(flyTo, snack.BagMouth != null ? BagInside() : flyTo, Mathf.SmoothStep(0f, 1f, sink));
                root.localScale = flyScale * 0.6f * Mathf.Lerp(1f, 0.25f, sink);
                var fc = fill.color; fill.color = new Color(fc.r, fc.g, fc.b, Mathf.Lerp(1f, 0f, sink * sink));
            }
            root.rotation = Quaternion.LookRotation(root.position - head.position, head.up);
            back.color = new Color(back.color.r, back.color.g, back.color.b, Mathf.Lerp(back.color.a, 0f, Time.deltaTime * 10f));
            glow.color = new Color(readyGlow.r, readyGlow.g, readyGlow.b, 0f);
            if (sinkT >= 1f) { root.gameObject.SetActive(false); shown = 0f; toBag.Hide(); enabled = false; }
            return;
        }
        bool showArc = !SubwayScenes.HintsOff && shown > 0.5f && snack.CookieReady && !snack.Inserting && !snack.Solved && snack.BagMouth != null;
        if (showArc) toBag.Set(ArcStart(), ArcEnd(), true);
        else toBag.Set(Vector3.zero, Vector3.zero, false);
        bool active = snack.enabled && snack.isActiveAndEnabled && !snack.Solved && snack.Progress > 0f && !SubwayScenes.HintsOff
                      && (SubwayScenes.Instance == null || SubwayScenes.Instance.CurrentPuzzle as Object == snack && SubwayScenes.Instance.Playing);
        shown = Mathf.MoveTowards(shown, active ? 1f : 0f, Time.deltaTime * 4f);
        if (root.gameObject.activeSelf != shown > 0.01f) root.gameObject.SetActive(shown > 0.01f);
        if (shown <= 0.01f) return;

        // 11/22: 지금 보는 방향(고개 숙임 포함)의 위쪽 가운데 — 천천히 따라옴
        Vector3 want = head.position + head.forward * distance + head.up * up;
        if (root.position == Vector3.zero) root.position = want;
        root.position = Vector3.Lerp(root.position, want, 1f - Mathf.Exp(-Time.deltaTime * follow));
        root.rotation = Quaternion.LookRotation(root.position - head.position, head.up);
        if (!logged) { logged = true; Debug.Log($"[SnackUI] 과자 완성도 표시 시작 — 머리 앞 {distance}m, 위 {up}m"); }

        float p = snack.CookieReady ? 1f : snack.Progress;
        fill.fillAmount = Mathf.MoveTowards(fill.fillAmount, p, Time.deltaTime * 2f);
        bool ready = snack.CookieReady;
        if (ready && !wasReady) { pop = 1f; if (readyClip != null) SubwayAudioMix.PlayAt(readyClip, head.position, 0.6f); }
        wasReady = ready;
        pop = Mathf.MoveTowards(pop, 0f, Time.deltaTime * 2.5f);
        float pulse = ready ? 0.5f + 0.5f * Mathf.Sin(Time.time * 5f) : 0f;
        root.localScale = Vector3.one * (size / 200f) * shown * (1f + pop * 0.35f + pulse * 0.06f);
        glow.color = new Color(readyGlow.r, readyGlow.g, readyGlow.b, ready ? 0.25f + 0.35f * pulse : 0f);
    }
}
