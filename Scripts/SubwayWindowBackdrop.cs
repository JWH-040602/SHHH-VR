using UnityEngine;

/// <summary>
/// 창밖 영상을 객차 바깥에 세운 큰 판 2장(좌·우)에 띄운다 (10/25).
/// 유리에 영상을 바로 입히면 '창에 붙어 있는' 느낌이 나지만, 바깥 판에 띄우면 고개를 움직일 때 원근(시차)이 생겨 멀리 있는 풍경처럼 보인다.
/// 역에 서면 승강장 모델이 판 앞을 가리므로 따로 전환할 필요가 없고, 출발할 때 빈 배경이 보이는 문제도 없어진다.
/// 값(거리·크기·높이·밝기)은 플레이 중에도 바로 반영 — 자연스러운 값을 찾은 뒤 플레이를 끄고 같은 값을 다시 입력.
/// SubwayCar_Root 아래(흔들리지 않는 쪽)에 둔다. 메뉴 14가 자동 생성.
/// </summary>
[ExecuteAlways]
public class SubwayWindowBackdrop : MonoBehaviour
{
    [Tooltip("오른쪽(+X, 문 열리는 쪽) 판")] public Renderer right;
    [Tooltip("왼쪽(-X) 판")] public Renderer left;

    [Header("위치·크기 (객차 기준, m)")]
    [Tooltip("객차 중심선에서 유리까지 거리")] public float glassHalfWidth = 1.4f;
    [Tooltip("유리 바깥으로 얼마나 떨어뜨릴지 — 클수록 멀어 보임(시차↑). 터널 벽은 실제로 1~2m")]
    [Range(0.2f, 15f)] public float distanceFromGlass = 2.5f;
    [Tooltip("판 가로 길이 — 클수록 풍경이 크게(가깝게) 보임. 거리와 함께 조절")]
    [Range(4f, 80f)] public float width = 16f;
    [Tooltip("판 가운데 높이 (바닥 기준)")] public float centerHeight = 1.35f;
    [Tooltip("앞뒤 위치 보정")] public float forwardOffset = 0f;
    [Tooltip("영상 가로세로 비율 (새 영상 3840×1644 = 2.336)")] public float aspect = 2.336f;
    [Tooltip("판 길이 = 영상 폭 × 이 값 (홀수). 가운데 한 장만 원래 영상이고 양끝은 가장자리를 번지게 늘림(이음매 없음) — 셰이더 Subway/WindowBackdrop")]
    [Range(1, 9)] public int repeats = 5;
    [Tooltip("판 세로 길이 = 영상 높이 × 이 값 (홀수). 문 가까이서 내려다보거나 올려다볼 때 빈 배경이 안 보이게 — 위아래는 영상 끝 줄을 늘려 채움")]
    [Range(1, 7)] public int verticalRepeats = 3;

    [Header("모양")]
    [Range(0f, 2f)] public float brightness = 0.9f;
    [Header("역 정차 중")]
    [Tooltip("승강장이 창을 가리는 동안 오른쪽(승강장 쪽) 판 숨기기 — 판이 승강장 뒤쪽 벽보다 앞에 오는 경우 대비")]
    public bool hideRightAtStation = false;   // 10/25: 셰이더가 빈 배경에만 그려서 승강장을 가리지 않음 → 숨길 필요 없음
    public bool hideLeftAtStation = false;
    public SubwayJourney journey;

    MaterialPropertyBlock mpb;

    void OnEnable() => Apply();
    void OnValidate() => Apply();
    void Update()
    {
        if (!Application.isPlaying) { Apply(); return; }
        if (journey == null) journey = FindFirstObjectByType<SubwayJourney>();
        // 10/25: 판은 빈 배경에만 그려지므로(셰이더) 승강장에서도 숨기지 않음 — 숨기면 오히려 빈 배경이 보임
        if (right && !right.enabled) right.enabled = true;
        if (left && !left.enabled) left.enabled = true;
    }
#if UNITY_EDITOR
    float lastHash;
    void LateUpdate()
    {
        float h = distanceFromGlass * 3 + width * 7 + centerHeight * 11 + forwardOffset * 13 + brightness * 17 + aspect * 19 + glassHalfWidth * 23 + repeats * 29 + verticalRepeats * 31;
        if (!Mathf.Approximately(h, lastHash)) { lastHash = h; Apply(); }
    }
#endif

    public void Apply()
    {
        Place(right, +1f);
        Place(left, -1f);
    }

    void Place(Renderer r, float side)
    {
        if (r == null) return;
        var t = r.transform;
        float x = side * (glassHalfWidth + distanceFromGlass);
        t.localPosition = new Vector3(x, centerHeight, forwardOffset);
        // 앞면(Quad의 -Z쪽)이 객차 안쪽을 향하도록
        t.localRotation = Quaternion.LookRotation(new Vector3(side, 0f, 0f), Vector3.up);
        int n = Mathf.Max(1, repeats | 1);   // 홀수로 → 가운데 장이 창 정면에 옴
        int nv = Mathf.Max(1, verticalRepeats | 1);
        t.localScale = new Vector3(width * n, width / Mathf.Max(0.1f, aspect) * nv, 1f);
        mpb ??= new MaterialPropertyBlock();
        r.GetPropertyBlock(mpb);
        mpb.SetColor("_BaseColor", new Color(brightness, brightness, brightness, 1f));
        mpb.SetVector("_BaseMap_ST", new Vector4(n, nv, (1 - n) * 0.5f, (1 - nv) * 0.5f));   // 가운데 한 장 = 원래 영상
        var mat = r.sharedMaterial;
        if (mat != null && mat.shader.name != "Subway/WindowBackdrop")
        {
            var sh = Shader.Find("Subway/WindowBackdrop");
            if (sh != null)
            {
                var tx = mat.GetTexture("_BaseMap"); mat.shader = sh; mat.SetTexture("_BaseMap", tx);
#if UNITY_EDITOR
                UnityEditor.EditorUtility.SetDirty(mat);
#endif
            }
        }
        var tex = mat != null ? mat.GetTexture("_BaseMap") : null;
        if (tex != null && tex.wrapMode != TextureWrapMode.Clamp) tex.wrapMode = TextureWrapMode.Clamp;
        r.SetPropertyBlock(mpb);
    }
}
