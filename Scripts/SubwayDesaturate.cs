using System.Collections.Generic;
using UnityEngine;

/// 12/08: 지금 씬의 인물만 원래 색, 나머지 인물은 채도를 낮춤 (11/21 결정 '해당 씬 인물 외 채도 낮추기')
///  · 인물(NpcReactor) 아래 모든 렌더러의 재질을 '회색 사본'으로 바꿔 끼우는 방식 — 원래 재질은 그대로 보관했다가 되돌림
///  · 회색 사본: 텍스처를 Resources/TabooDesaturate 셰이더로 한 번 구워(Graphics.Blit) 재사용, 색(_BaseColor)도 같이 낮춤
///  · 씬이 바뀔 때(블랙아웃 중) SubwayScenes가 Apply(씬 번호), 엔딩·사진 찍을 땐 잠깐 전부 원래 색
public class SubwayDesaturate : MonoBehaviour
{
    [Tooltip("채도 (0 = 완전 흑백, 1 = 원래 색)")] [Range(0f, 1f)] public float saturation = 0.35f;   // 12/08: 0.25→0.35
    [Tooltip("밝기 (1 = 그대로)")] [Range(0.3f, 1.2f)] public float brightness = 0.9f;   // 12/08: 0.85→0.9
    [Tooltip("12/08: 씬별 채도 (비우면 위 saturation) — 씬 2는 다른 씬 모브도 카트에 반응해서 덜 낮춤")] public float[] sceneSaturation = { 0.35f, 0.6f, 0.35f, 0.35f };   // 12/08: 씬 2 0.75→0.6
    [Tooltip("구운 텍스처 최대 크기 (Quest 메모리 절약)")] public int maxTexSize = 1024;
    [Tooltip("씬별 원래 색으로 둘 인물(이름, 쉼표로) — 엔딩 사진 무리와 같음")]
    public string[] sceneGroups =
    {
        "NPC_Snack_Student,NPC_Snack_Mob1_Book,NPC_Snack_Mob2_White",
        "NPC_Seller_Mob1_Pregnant,NPC_Seller_Mob2_Grandpa,NPC_Seller_Noise",
        "NPC_Phone_Speaker,NPC_Phone_Mob1_Headset,NPC_Phone_Mob2_Office",
        "NPC_Snore_Noise,NPC_Snore_Mob1_Bag,NPC_Snore_Mob2_Neck",
    };

    class Entry { public Renderer r; public Material[] orig, gray; public float graySat = -1f; }
    readonly Dictionary<GameObject, List<Entry>> people = new Dictionary<GameObject, List<Entry>>();
    readonly Dictionary<(Texture, float), RenderTexture> texCache = new Dictionary<(Texture, float), RenderTexture>();
    readonly Dictionary<(Material, float), Material> matCache = new Dictionary<(Material, float), Material>();
    float sat;   // 지금 씬에 쓰는 채도
    readonly HashSet<GameObject> grayNow = new HashSet<GameObject>();
    Material blit; int current = -2;

    static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), MainTex = Shader.PropertyToID("_MainTex"), BaseColor = Shader.PropertyToID("_BaseColor"), Color_ = Shader.PropertyToID("_Color");

    /// index = 지금 씬 (0~3) — 그 씬 인물만 원래 색. -1 = 전부 원래 색
    public void Apply(int index)
    {
        current = index;
        sat = index >= 0 && sceneSaturation != null && index < sceneSaturation.Length ? sceneSaturation[index] : saturation;
        try
        {
            if (index >= 0) Collect();
            var keep = new HashSet<string>();
            if (index >= 0 && sceneGroups != null && index < sceneGroups.Length)
                foreach (var n in sceneGroups[index].Split(',')) keep.Add(n.Trim());
            int g = 0;
            foreach (var kv in people)
            {
                bool gray = index >= 0 && kv.Key != null && !keep.Contains(kv.Key.name);
                Set(kv.Key, gray); if (gray) g++;
            }
            Debug.Log(index >= 0 ? $"[Desat] 씬 {index + 1}: 원래 색 {keep.Count}명, 채도 낮춤 {g}명 (채도 {sat:0.00})" : "[Desat] 전부 원래 색");
        }
        catch (System.Exception e) { Debug.LogWarning($"[Desat] 실패 — 원래 색 유지: {e.Message}"); RestoreAll(); }
    }

    /// 사진 찍는 순간처럼 잠깐 전부 원래 색 → Resume()으로 되돌림
    public void Suspend() { foreach (var kv in people) SetRaw(kv.Value, false); }
    public void Resume() { foreach (var kv in people) SetRaw(kv.Value, grayNow.Contains(kv.Key)); }

    void RestoreAll() { foreach (var kv in people) SetRaw(kv.Value, false); grayNow.Clear(); }

    void Collect()
    {
        foreach (var rx in FindObjectsByType<NpcReactor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (rx == null || people.ContainsKey(rx.gameObject)) continue;
            var list = new List<Entry>();
            foreach (var r in rx.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                list.Add(new Entry { r = r, orig = r.sharedMaterials });
            }
            people[rx.gameObject] = list;
        }
    }

    void Set(GameObject who, bool gray)
    {
        if (!people.TryGetValue(who, out var list)) return;
        if (gray) { foreach (var e in list) if (e.gray == null || !Mathf.Approximately(e.graySat, sat)) { e.gray = MakeGray(e.orig); e.graySat = sat; } grayNow.Add(who); }
        else grayNow.Remove(who);
        SetRaw(list, gray);
    }
    static void SetRaw(List<Entry> list, bool gray)
    {
        foreach (var e in list) if (e.r != null) e.r.sharedMaterials = gray && e.gray != null ? e.gray : e.orig;
    }

    Material[] MakeGray(Material[] src)
    {
        var dst = new Material[src.Length];
        for (int i = 0; i < src.Length; i++) dst[i] = Gray(src[i]);
        return dst;
    }
    Material Gray(Material m)
    {
        if (m == null) return null;
        if (matCache.TryGetValue((m, sat), out var g)) return g;
        g = new Material(m) { name = m.name };   // 이름 그대로 (재질 이름으로 찾는 코드가 있어서)
        int texId = m.HasProperty(BaseMap) ? BaseMap : m.HasProperty(MainTex) ? MainTex : -1;
        if (texId != -1)
        {
            var t = m.GetTexture(texId);
            if (t != null) { var rt = GrayTex(t); if (rt != null) { g.SetTexture(texId, rt); if (texId == BaseMap && g.HasProperty(MainTex)) g.SetTexture(MainTex, rt); } }
        }
        foreach (var cid in new[] { BaseColor, Color_ })
            if (g.HasProperty(cid)) { var c = g.GetColor(cid); float l = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f; var gc = Color.Lerp(new Color(l, l, l, c.a), c, sat); g.SetColor(cid, new Color(gc.r * brightness, gc.g * brightness, gc.b * brightness, c.a)); }
        matCache[(m, sat)] = g; return g;
    }
    RenderTexture GrayTex(Texture t)
    {
        if (texCache.TryGetValue((t, sat), out var rt)) return rt;
        if (blit == null) { var sh = Resources.Load<Shader>("TabooDesaturate"); if (sh == null) sh = Shader.Find("TABOO/Desaturate"); if (sh == null) { Debug.LogWarning("[Desat] TabooDesaturate 셰이더 없음"); return null; } blit = new Material(sh); }
        blit.SetFloat("_Saturation", sat); blit.SetFloat("_Brightness", 1f);   // 밝기는 색(_BaseColor)에서 한 번만
        int w = t.width, h = t.height; float s = Mathf.Min(1f, (float)maxTexSize / Mathf.Max(w, h));
        rt = new RenderTexture(Mathf.Max(4, Mathf.RoundToInt(w * s)), Mathf.Max(4, Mathf.RoundToInt(h * s)), 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = t.name, useMipMap = true, autoGenerateMips = true, wrapMode = t.wrapMode, filterMode = FilterMode.Bilinear };
        Graphics.Blit(t, rt, blit);
        texCache[(t, sat)] = rt; return rt;
    }

    void OnDestroy()
    {
        RestoreAll();
        foreach (var rt in texCache.Values) if (rt != null) rt.Release();
    }
}
