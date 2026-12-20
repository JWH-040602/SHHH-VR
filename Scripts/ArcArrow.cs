using UnityEngine;

/// <summary>
/// 11/29: 포물선 화살표 — 시작점에서 목표까지 위로 휘었다 떨어지는 노란 선 + 끝의 화살촉
///  · 밝은 점이 선을 따라 흘러가며 방향을 보여 주고, 전체가 은은하게 깜빡임. 몸·물건에 가려지지 않게 맨 앞에 그림
///  · 사용: var a = ArcArrow.Create("이름"); 매 프레임 a.Set(시작점, 끝점, 보일지);
///  · 12/01: 화살촉을 원뿔로 (납작한 삼각형은 보는 각도에 따라 안 보였음)
///          SetCurve(시작, 휘는 점, 끝) — 옆으로 휘는 화살표(잡상인 휘두르기)·곧은 화살표(코골이 다리)
///          Point(t) — 같은 곡선 위의 점 (과자 UI가 화살표를 따라 봉지로 날아감)
///  · 12/01 2차: startWidth(시작 쪽 굵기 비율 — 끝으로 갈수록 굵어지는 화살표), tipWidth(화살촉 폭 비율), showDot·showTip
///          width를 Create 뒤에 바꿔도 반영되게 (전에는 처음 값으로 고정돼 있었음)
/// </summary>
public class ArcArrow : MonoBehaviour
{
    public Color color = new Color(1f, 0.85f, 0.25f, 1f);   // 잡상인 카트 화살표와 같은 노란색
    [Tooltip("선 두께(m)")] public float width = 0.012f;
    [Tooltip("휘어 오르는 높이 = 거리 × 이 값 + lift")] public float arcHeight = 0.35f;
    [Tooltip("휘어 오르는 기본 높이(m)")] public float lift = 0.12f;
    [Tooltip("선을 곡선의 어디부터 그릴지 (0=시작점) — 시작 쪽을 조금 비워 짧아 보이게")] [Range(0f, 0.5f)] public float startTrim = 0f;
    [Tooltip("화살촉 크기(m)")] public float tipSize = 0.06f;
    [Tooltip("시작 쪽 선 굵기 비율 (1 = 끝과 같음, 0.25 = 시작이 끝의 1/4 굵기)")] [Range(0.05f, 1f)] public float startWidth = 1f;
    [Tooltip("화살촉 폭 비율 (길이 대비, 1 = 기본)")] public float tipWidth = 1f;
    public bool showDot = true, showTip = true;
    public enum TipStyle { Triangle, Chevron }
    [Tooltip("12/01 3차: 화살촉 모양 — 채운 삼각형 / 꺾쇠(<). 둘 다 늘 카메라를 향한 평면 (원뿔은 위에서 보면 동그랗게 보였음)")] public TipStyle tipStyle = TipStyle.Triangle;
    Mesh tipMesh; Transform cam;
    float appliedStartWidth = -1f;
    public int segments = 24;
    LineRenderer line; Transform tip, dot; Material mat;
    static Mesh dotMesh;
    public Vector3 From { get; private set; }
    public Vector3 Ctrl { get; private set; }
    public Vector3 To { get; private set; }

    public static ArcArrow Create(string name)
    {
        var go = new GameObject(name); var a = go.AddComponent<ArcArrow>(); a.Build(); go.SetActive(false); return a;
    }
    void Build()
    {
        mat = new Material(Canvas.GetDefaultCanvasMaterial()) { renderQueue = 3985 };   // 빌드에 항상 들어 있는 UI 셰이더 — 12/01 3차: 3950→3985 (과자 학생 팔에 가려지던 문제, 과자 UI 3990보다는 아래)
        mat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
        line = gameObject.AddComponent<LineRenderer>(); line.sharedMaterial = mat; line.useWorldSpace = true; line.positionCount = segments + 1;
        line.alignment = LineAlignment.View; line.numCapVertices = 4; line.numCornerVertices = 2; line.widthMultiplier = width;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows = false;
        tipMesh = new Mesh { name = "ArrowTip" }; tipMesh.MarkDynamic();
        tip = Part("Tip", tipMesh, 1f);
        if (dotMesh == null) { var t = GameObject.CreatePrimitive(PrimitiveType.Sphere); dotMesh = t.GetComponent<MeshFilter>().sharedMesh; Destroy(t); }
        dot = Part("Dot", dotMesh, 0.025f);
    }
    Transform Part(string n, Mesh m, float s)
    {
        var g = new GameObject(n); g.transform.SetParent(transform, false); g.transform.localScale = Vector3.one * s;
        g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; return g.transform;
    }

    public static Vector3 Bez(Vector3 a, Vector3 c, Vector3 b, float t) { float u = 1f - t; return u * u * a + 2f * u * t * c + t * t * b; }
    /// 위로 휘는 곡선의 휘는 점 (Set과 같은 계산)
    public static Vector3 UpCtrl(Vector3 from, Vector3 to, float arcHeight, float lift) => (from + to) * 0.5f + Vector3.up * (lift + Vector3.Distance(from, to) * arcHeight);
    /// 마지막으로 그린 곡선 위의 점 (t: 0=시작 ~ 1=끝)
    public Vector3 Point(float t) => Bez(From, Ctrl, To, t);

    public void Set(Vector3 from, Vector3 to, bool on) => SetCurve(from, UpCtrl(from, to, arcHeight, lift), to, on);
    /// 곧은 화살표 (휘지 않음)
    public void SetStraight(Vector3 from, Vector3 to, bool on) => SetCurve(from, (from + to) * 0.5f, to, on);

    public void SetCurve(Vector3 from, Vector3 ctrl, Vector3 to, bool on)
    {
        if (gameObject.activeSelf != on) gameObject.SetActive(on);
        if (!on) return;
        From = from; Ctrl = ctrl; To = to;
        line.widthMultiplier = width;
        if (!Mathf.Approximately(appliedStartWidth, startWidth)) { appliedStartWidth = startWidth; line.widthCurve = AnimationCurve.Linear(0f, startWidth, 1f, 1f); }
        if (tip.gameObject.activeSelf != showTip) tip.gameObject.SetActive(showTip);
        if (dot.gameObject.activeSelf != showDot) dot.gameObject.SetActive(showDot);
        float tipLen = tipStyle == TipStyle.Chevron ? tipSize * 0.12f : tipSize * 0.9f, len = Mathf.Max(0.05f, CurveLength());
        float tEnd = Mathf.Clamp01(1f - tipLen / len);   // 화살촉 밑면에서 선이 끝나게
        // 화살촉이 끝점에 닿게 선은 화살촉 밑면에서 멈춤
        for (int i = 0; i <= segments; i++) line.SetPosition(i, Point(Mathf.Lerp(startTrim, tEnd, i / (float)segments)));
        float k = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
        var c = new Color(color.r, color.g, color.b, 0.55f + 0.45f * k);
        line.startColor = new Color(1f, 1f, 1f, 0.45f); line.endColor = Color.white;   // 색은 재질 색(노랑)으로, 시작 쪽은 옅게
        // 화살촉: 끝점에서 곡선 방향으로 — 화면(카메라) 쪽에서 본 방향으로 납작하게 그림
        BuildTip(to, tipSize * (1f + 0.15f * k));
        // 흐르는 점
        float f = (Time.time / 1.1f) % 1f;
        dot.position = Point(Mathf.Lerp(startTrim, tEnd, f));
        dot.localScale = Vector3.one * 0.025f * Mathf.Sin(f * Mathf.PI);
        mat.color = c;
    }
    void BuildTip(Vector3 apex, float ts)
    {
        if (cam == null && Camera.main != null) cam = Camera.main.transform;
        Vector3 eye = cam != null ? cam.position : apex + Vector3.up;
        Vector3 view = apex - eye; view = view.sqrMagnitude > 1e-8f ? view.normalized : Vector3.forward;
        // 화면에서 보이는 진행 방향: 끝 접선 → (정면으로 다가오면) 더 긴 현 → 전체 현 → 위
        Vector3 d = Vector3.zero;
        foreach (var fp in new[] { Point(0.92f), Point(0.6f), From })
        {
            Vector3 c = apex - fp, pr = Vector3.ProjectOnPlane(c, view);
            if (c.sqrMagnitude > 1e-8f && pr.sqrMagnitude > c.sqrMagnitude * 0.06f) { d = pr.normalized; break; }
        }
        if (d == Vector3.zero) d = Vector3.ProjectOnPlane(Vector3.down, view).sqrMagnitude > 1e-6f ? Vector3.ProjectOnPlane(Vector3.down, view).normalized : Vector3.right;
        Vector3 side = Vector3.Cross(view, d).normalized;
        float hw = ts * tipWidth * 0.5f;
        Vector3 b1 = apex - d * ts + side * hw, b2 = apex - d * ts - side * hw;
        Vector3[] v; int[] t;
        if (tipStyle == TipStyle.Triangle)
        {
            v = new[] { apex, b1, b2 };
            t = new[] { 0, 1, 2 };   // UI 셰이더는 앞·뒷면 다 그림 (두 번 그리면 반투명이 겹쳐 진해짐)
        }
        else
        {
            // 꺾쇠: 꼭짓점에서 두 갈래로 뻗은 굵은 선 2개 (선 굵기 = 화살촉 크기의 28%)
            float th = ts * 0.28f * 0.5f;
            Vector3 u1 = (b1 - apex).normalized, u2 = (b2 - apex).normalized;
            Vector3 p1 = Vector3.Cross(view, u1).normalized * th, p2 = Vector3.Cross(view, u2).normalized * th;
            Vector3 a0 = apex + d * th;   // 꼭짓점을 조금 앞으로 — 두 갈래가 끊김 없이 만나게
            v = new[] { a0 + p1, a0 - p1, b1 - p1, b1 + p1, a0 + p2, a0 - p2, b2 - p2, b2 + p2 };
            t = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
        }
        tip.SetPositionAndRotation(Vector3.zero, Quaternion.identity); tip.localScale = Vector3.one;
        tipMesh.Clear(); tipMesh.vertices = v; tipMesh.triangles = t; tipMesh.RecalculateBounds();
    }
    float CurveLength() { float L = 0f; Vector3 p = From; for (int i = 1; i <= 12; i++) { var q = Point(i / 12f); L += Vector3.Distance(p, q); p = q; } return L; }
    public void Hide() { if (gameObject.activeSelf) gameObject.SetActive(false); }
}
