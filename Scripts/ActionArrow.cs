using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 11/29: 행동 지시 화살표 — 연한 회색 꺾쇠(>)가 '여기서 → 저기로' 차례로 흐르듯 깜빡임 (손을 이렇게 움직이라는 뜻)
///  · 3D 두 점 사이에 그림. 늘 플레이어를 향하고, 몸·물건에 가려지지 않게 맨 앞에 그림
///  · 사용: var a = ActionArrow.Create("이름"); 매 프레임 a.Set(시작점, 끝점, 보일지);
/// </summary>
public class ActionArrow : MonoBehaviour
{
    public Color color = new Color(1f, 0.85f, 0.25f, 1f);   // 11/29 2차: 잡상인 카트 화살표와 같은 노란색으로 통일 (처음엔 연한 회색)
    [Tooltip("꺾쇠 크기(m)")] public float size = 0.07f;
    [Tooltip("한 번 흐르는 시간(초)")] public float period = 0.9f;
    Image[] chevrons; RectTransform root; Transform head; float len;
    static Sprite chevron; static Material onTop;

    public static ActionArrow Create(string name, int count = 4)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 70;
        var a = go.AddComponent<ActionArrow>(); a.Build(count);
        go.SetActive(false);
        return a;
    }
    void Build(int count)
    {
        root = (RectTransform)transform; root.sizeDelta = new Vector2(1000f, 200f); transform.localScale = Vector3.one * 0.001f;
        if (chevron == null) chevron = MakeChevron();
        if (onTop == null) { onTop = new Material(Canvas.GetDefaultCanvasMaterial()) { renderQueue = 3950 }; onTop.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always); }
        chevrons = new Image[count];
        for (int i = 0; i < count; i++)
        {
            var g = new GameObject("Chevron" + i, typeof(RectTransform)); g.transform.SetParent(transform, false);
            var im = g.AddComponent<Image>(); im.sprite = chevron; im.material = onTop; im.raycastTarget = false; chevrons[i] = im;
            var o = g.AddComponent<Outline>(); o.effectColor = new Color(0f, 0f, 0f, 0.35f); o.effectDistance = new Vector2(3f, -3f);   // 밝은 곳에서도 보이게 옅은 테두리
        }
        var cam = Camera.main; if (cam != null) head = cam.transform;
    }

    /// 시작점 → 끝점 방향으로 흐르는 화살표 (on=false면 숨김)
    public void Set(Vector3 from, Vector3 to, bool on)
    {
        if (gameObject.activeSelf != on) gameObject.SetActive(on);
        if (!on) return;
        if (head == null) { var cam = Camera.main; if (cam != null) head = cam.transform; else return; }
        Vector3 mid = (from + to) * 0.5f, d = to - from; len = d.magnitude;
        Vector3 view = (mid - head.position).normalized;
        Vector3 x = Vector3.ProjectOnPlane(d, view); if (x.sqrMagnitude < 1e-6f) x = Vector3.Cross(Vector3.up, view);
        x.Normalize();
        Vector3 up = Vector3.Cross(view, x);   // 화면에서 화살표 방향이 +x (오른쪽)이 되게
        transform.SetPositionAndRotation(mid, Quaternion.LookRotation(view, up));
        float lenMm = Mathf.Max(len, size * 2f) * 1000f, s = size * 1000f;
        root.sizeDelta = new Vector2(lenMm, s * 1.4f);
        float cyc = (Time.time / period) % 1f;
        for (int i = 0; i < chevrons.Length; i++)
        {
            var rt = chevrons[i].rectTransform; rt.sizeDelta = new Vector2(s, s);
            float t = chevrons.Length == 1 ? 0.5f : i / (float)(chevrons.Length - 1);
            rt.anchoredPosition = new Vector2(Mathf.Lerp(-lenMm * 0.5f + s * 0.5f, lenMm * 0.5f - s * 0.5f, t), 0f);
            float ph = cyc * 1.6f - t * 0.9f, a = ph > 0f && ph < 1f ? Mathf.Sin(ph * Mathf.PI) : 0f;
            chevrons[i].color = new Color(color.r, color.g, color.b, 0.15f + 0.85f * a);
            rt.localScale = Vector3.one * (0.9f + 0.2f * a);
        }
    }
    public void Hide() { if (gameObject.activeSelf) gameObject.SetActive(false); }

    static Sprite MakeChevron()
    {
        int n = 128; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        Vector2 tip = new Vector2(0.78f, 0.5f), up = new Vector2(0.3f, 0.92f), dn = new Vector2(0.3f, 0.08f);
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            var q = new Vector2((x + 0.5f) / n, (y + 0.5f) / n);
            float dd = Mathf.Min(Seg(q, up, tip), Seg(q, dn, tip));
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((0.085f - dd) * 60f)));
        }
        tex.Apply(); return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }
    static float Seg(Vector2 p, Vector2 a, Vector2 b) { Vector2 ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude); return (p - (a + ab * t)).magnitude; }
}
