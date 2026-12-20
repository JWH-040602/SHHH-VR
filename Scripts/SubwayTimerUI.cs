using UnityEngine;
using UnityEngine.UI;

/// 12/05: 화면 위쪽 타이머 — 조원 이미지(Resources/UI/Timer_*.png)
///  · 바탕(bg) + 테두리(outline)가 떠 있고, 그 위로 지하철(subway)이 왼쪽 역 → 오른쪽(노란) 역으로 달림
///  · 지하철이 지나간 자리는 초록(fill)으로 채워짐 → 시간이 다 되면 끝까지 꽉 참
///  · 기준: "출입문 닫습니다" 뒤 출발("이제 시작해 주세요"와 동시)부터 제한 시간이 끝날 때까지
///  · 해결하면 그 자리에서 멈춤, 역에 도착해 문이 열리면 사라짐
public class SubwayTimerUI : MonoBehaviour
{
    [Header("위치 (머리 기준)")]
    [Tooltip("머리 앞 거리(m)")] public float distance = 1.1f;
    [Tooltip("눈높이보다 위(m) — 시야 위쪽")] public float above = 0.2f;   // 12/10: 0.3→0.2 (시선 기준, 시야 안쪽으로)
    [Tooltip("타이머 가로 길이(m)")] public float width = 0.9f;   // 12/05: 0.46→0.7→0.9
    [Tooltip("머리를 따라오는 빠르기")] public float follow = 4f;
    [Tooltip("12/05: 타이머 뒤 반투명 띠 색 (알파 = 진하기)")] public Color bandColor = new Color(0f, 0f, 0f, 0.55f);
    [Header("이미지 안 좌표(px, 1265×148 기준)")]
    public float fillLeft = 52f, fillRight = 1220f;   // 초록 막대 시작·끝
    public float subwayFrom = 130f, subwayTo = 1130f; // 지하철 가운데가 움직이는 범위 (양쪽 역 동그라미 사이)

    const float IW = 1265f, IH = 148f;
    RectTransform root, fillRt, subwayRt; RawImage fillImg; CanvasGroup group;
    Transform head;
    float progress; float alpha; bool show;

    public static SubwayTimerUI Create(Transform head)
    {
        var go = new GameObject("SubwayTimerUI", typeof(RectTransform));
        var t = go.AddComponent<SubwayTimerUI>(); t.head = head; t.Build(); return t;
    }

    void Build()
    {
        root = (RectTransform)transform;
        var cv = gameObject.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 10;   // 12/10: 80→10 — 다른 안내 UI(과자 UI 40, 안내 글자 60대 등)보다 뒤에
        group = gameObject.AddComponent<CanvasGroup>(); group.alpha = 0f;
        root.sizeDelta = new Vector2(IW, IH);
        var mat = UiOnTop.Make(3940);   // 봉·사람에 가려지지 않게, 다른 안내 UI(3960~3990)보다는 뒤에 (12/10: 3975→3940)
        RawImage Layer(string n, string res, out RectTransform rt)
        {
            var g = new GameObject(n, typeof(RectTransform)); rt = (RectTransform)g.transform; rt.SetParent(root, false);
            rt.sizeDelta = new Vector2(IW, IH);
            var ri = g.AddComponent<RawImage>(); ri.texture = Resources.Load<Texture2D>(res); ri.material = mat; ri.raycastTarget = false;
            if (ri.texture == null) Debug.LogWarning($"[Timer] Resources/{res}.png 없음");
            return ri;
        }
        {   // 12/05: 뒤 배경에 묻히지 않게 어두운 반투명 띠 ("이제 시작해 주세요" 띠와 같은 느낌)
            var bgo = new GameObject("Band", typeof(RectTransform)); var brt = (RectTransform)bgo.transform; brt.SetParent(root, false);
            brt.sizeDelta = new Vector2(IW + 40f, IH + 20f);
            var band = bgo.AddComponent<Image>(); band.color = bandColor; band.material = mat; band.raycastTarget = false;
        }
        Layer("Bg", "UI/Timer_bg", out _);
        fillImg = Layer("Fill", "UI/Timer_fill", out fillRt);
        fillRt.pivot = new Vector2(0f, 0.5f); fillRt.anchoredPosition = new Vector2(-IW * 0.5f, 0f);
        Layer("Outline", "UI/Timer_outline", out _);
        var sub = Layer("Subway", "UI/Timer_subway", out subwayRt);
        if (sub.texture != null) subwayRt.sizeDelta = new Vector2(sub.texture.width, sub.texture.height);
        subwayRt.anchoredPosition = new Vector2(0f, 0.5f);
        SetProgress(0f);
    }

    public void Show(bool on)
    {
        // 12/05: 안 보이던 상태에서 켜면 그 자리(시야 위쪽)에 바로 놓고 서서히 나타남 — 전엔 처음 만든 자리(원점)에서 날아왔음
        if (on && !show && alpha <= 0.001f && head != null) { root.localScale = Vector3.one * (width / IW); root.position = Want(); root.rotation = Quaternion.LookRotation(root.position - head.position, head.up); }
        show = on;
    }
    public void SetProgress(float p)
    {
        progress = Mathf.Clamp01(p);
        float cx = Mathf.Lerp(subwayFrom, subwayTo, progress);
        float end = progress >= 0.999f ? fillRight : Mathf.Max(fillLeft, cx);   // 지나간 자리 = 지하철 가운데까지, 다 되면 끝까지
        float u = progress <= 0f ? 0f : end / IW;
        fillRt.sizeDelta = new Vector2(IW * u, IH); fillImg.uvRect = new Rect(0f, 0f, u, 1f);
        fillImg.enabled = u > 0f;
        subwayRt.anchoredPosition = new Vector2(cx - IW * 0.5f, 0.5f);
    }

    Vector3 Want()
    {
        // 12/10: 수평 방향만 따라가면 고개를 숙일 때 타이머가 시야 위로 빠져나가서 → 시선(위아래 포함) 기준으로 시야 위쪽에
        return head.position + head.forward * distance + head.up * above;
    }

    void LateUpdate()
    {
        float before = alpha;
        alpha = Mathf.MoveTowards(alpha, show ? 1f : 0f, Time.deltaTime * 2.5f);
        group.alpha = alpha;
        if (head == null) return;
        root.localScale = Vector3.one * (width / IW);
        if (before <= 0f) { root.position = Want(); root.rotation = Quaternion.LookRotation(root.position - head.position, head.up); return; }   // 보이기 시작하는 순간까지는 제자리에 붙여 둠
        root.position = Vector3.Lerp(root.position, Want(), Time.deltaTime * follow);
        root.rotation = Quaternion.LookRotation(root.position - head.position, head.up);
    }
}
