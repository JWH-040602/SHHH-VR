using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Video;

/// <summary>
/// 4단계: 블렌더에서 FBX로 넘어오지 않은 텍스처·재질·영상·조명을 Unity 쪽에서 보정한다.
/// Tools > Subway Setup > 4. 지하철 재질·영상·조명 보정
/// 여러 번 실행해도 같은 결과가 나온다(기존 Videos/InteriorLights는 지우고 다시 만듦).
/// </summary>
public static class SubwayLookSetup
{
    const string CarDir = "Assets/_Project/Models/Environments/SubwayCar";
    const string MatDir = CarDir + "/Materials";
    const string TexDir = CarDir + "/Textures";
    const string VidDir = CarDir + "/Videos";
    const string RtDir  = CarDir + "/RenderTextures";

    [MenuItem("Tools/Subway Setup/4. 지하철 재질·영상·조명 보정")]
    public static void Run()
    {
        var root = GameObject.Find("SubwayCar_Root");
        if (root == null) { Debug.LogError("[Subway Setup] 씬에 SubwayCar_Root가 없음. 3단계를 먼저 실행할 것"); return; }
        // 프리팹 연결을 잠시 풀고 수정한 뒤 다시 프리팹으로 저장 (재실행해도 안전하게)
        if (PrefabUtility.IsOutermostPrefabInstanceRoot(root))
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
        var pivot = root.transform.Find("SwayPivot");

        // ── 영상용 RenderTexture
        Directory.CreateDirectory(RtDir);
        var rtL  = GetRT("RT_Window_L", 1280, 720);
        var rtR  = GetRT("RT_Window_R", 1280, 720);
        var rtAd = GetRT("RT_AD5", 1280, 720);

        // ── 머티리얼 보정
        int changed = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { MatDir }))
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (mat == null || !mat.HasProperty("_BaseMap")) continue;
            string n = mat.name.ToLower().Trim();

            if (n == "ad1" || n == "ad2" || n == "ad3" || n == "ad4")
                Lightbox(mat, Tex(mat.name.Trim().ToUpper() + ".png"), 0.6f);          // 노선도·광고 라이트박스
            else if (n == "ad5") Lightbox(mat, rtAd, 0.6f);                              // 광고 영상
            else if (n == "windows_l") Lightbox(mat, rtL, 0.9f);                         // 창밖 영상
            else if (n == "windows_r") Lightbox(mat, rtR, 0.9f);
            else if (n == "floor") { mat.SetTexture("_BaseMap", Tex("Metro Floor 4K.jpg")); mat.SetColor("_BaseColor", Color.white); Surface(mat, 0f, 0.35f); }
            else if (n.Contains("glass") || n == "windows glass ii") Transparent(mat, 0.12f, 0.95f);
            else if (n.Contains("lumi") || n.Contains("lamp") || n == "red light")
                Emissive(mat, mat.GetColor("_BaseColor"), n.Contains("red") ? 1.5f : 2.0f);
            else if (n.Contains("chrome") || n.Contains("relings") || n.Contains("alu") || n.Contains("pipes"))
                Surface(mat, 1f, 0.8f);                                                  // 손잡이 봉·크롬
            else if (n.Contains("metal") || n.Contains("screws") || n.Contains("doors"))
                Surface(mat, 0.8f, 0.45f);
            else if (n.Contains("plastic") || n.Contains("white") || n.Contains("ceiling") || n.Contains("chairs"))
                Surface(mat, 0f, 0.4f);
            else continue;
            EditorUtility.SetDirty(mat);
            changed++;
        }
        AssetDatabase.SaveAssets();

        // ── 영상 재생기 (창밖 L/R + 광고)
        Remove(root.transform, "Videos");
        var videos = new GameObject("Videos");
        videos.transform.SetParent(root.transform, false);
        AddVideo(videos, "Video_Window_L", "Subway_L_720p.mp4", rtL);
        AddVideo(videos, "Video_Window_R", "Subway_R_720p.mp4", rtR);
        AddVideo(videos, "Video_AD5", "AD5.mp4", rtAd);

        // ── 실내 조명 + 반사 프로브 (흔들림과 같이 움직이도록 SwayPivot 아래)
        Remove(pivot, "InteriorLights");
        var lights = new GameObject("InteriorLights");
        lights.transform.SetParent(pivot, false);
        foreach (float z in new[] { -3.5f, 0f, 3.5f })
        {
            var go = new GameObject("CeilingLight_" + z);
            go.transform.SetParent(lights.transform, false);
            go.transform.localPosition = new Vector3(0f, 2.05f, z);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.range = 4.5f; l.intensity = 1.6f;
            l.color = new Color(1f, 0.97f, 0.92f); l.shadows = LightShadows.None;
        }
        var probeGo = new GameObject("ReflectionProbe");
        probeGo.transform.SetParent(lights.transform, false);
        probeGo.transform.localPosition = new Vector3(0f, 1.3f, 0f);
        var probe = probeGo.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
        probe.size = new Vector3(2.8f, 2.5f, 10.8f);
        probe.boxProjection = true;

        PrefabUtility.SaveAsPrefabAssetAndConnect(root, "Assets/_Project/Prefabs/SubwayCar.prefab", InteractionMode.UserAction);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log($"[Subway Setup] 4단계 완료: 머티리얼 {changed}개 보정, 영상 3개·조명 3개·반사 프로브 추가, 프리팹 반영. Ctrl+S로 저장할 것");
    }

    static Texture Tex(string file)
    {
        var t = AssetDatabase.LoadAssetAtPath<Texture>(TexDir + "/" + file);
        if (t == null) Debug.LogWarning("[Subway Setup] 텍스처 없음: " + file);
        return t;
    }

    static RenderTexture GetRT(string name, int w, int h)
    {
        string path = $"{RtDir}/{name}.renderTexture";
        var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
        if (rt != null) return rt;
        rt = new RenderTexture(w, h, 0) { name = name };
        AssetDatabase.CreateAsset(rt, path);
        return rt;
    }

    static void Lightbox(Material m, Texture tex, float glow)
    {
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetTexture("_EmissionMap", tex);
        m.SetColor("_EmissionColor", Color.white * glow);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        Surface(m, 0f, 0.6f);
    }

    static void Emissive(Material m, Color c, float intensity)
    {
        m.SetColor("_EmissionColor", c * intensity);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
    }

    static void Surface(Material m, float metallic, float smooth)
    {
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
    }

    static void Transparent(Material m, float alpha, float smooth)
    {
        var c = m.GetColor("_BaseColor"); c.a = alpha; m.SetColor("_BaseColor", c);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        Surface(m, 0f, smooth);
    }

    static void AddVideo(GameObject parent, string name, string file, RenderTexture rt)
    {
        var clip = AssetDatabase.LoadAssetAtPath<VideoClip>(VidDir + "/" + file);
        if (clip == null) { Debug.LogWarning("[Subway Setup] 영상 없음: " + file); return; }
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        var vp = go.AddComponent<VideoPlayer>();
        vp.source = VideoSource.VideoClip;
        vp.clip = clip;
        vp.renderMode = VideoRenderMode.RenderTexture;
        vp.targetTexture = rt;
        vp.isLooping = true;
        vp.playOnAwake = true;
        vp.skipOnDrop = true;
        vp.audioOutputMode = VideoAudioOutputMode.None;
    }

    static void Remove(Transform parent, string child)
    {
        if (parent == null) return;
        var t = parent.Find(child);
        if (t != null) Object.DestroyImmediate(t.gameObject);
    }
}
