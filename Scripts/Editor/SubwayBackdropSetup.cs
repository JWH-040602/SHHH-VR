using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Video;

/// <summary>
/// 14단계 (10/25): 창밖 영상을 유리 → 객차 바깥 판(좌·우)으로. 거리감(창에 붙어 보임)·출발 시 빈 배경 문제 해결용.
///  - 렌더텍스처를 영상 비율(1920×822)로 바꾸고 영상은 꽉 채우기(Stretch)
///  - SubwayCar_Root 아래 WindowBackdrops(Backdrop_L/R) 생성 + SubwayWindowBackdrop
///  - SubwayJourney.useVideoBackdrop = true (창 유리는 항상 투명)
/// 되돌리기: WindowBackdrops 오브젝트를 끄면(체크 해제) 예전처럼 유리에 영상.
/// </summary>
public static class SubwayBackdropSetup
{
    const string RtDir = "Assets/_Project/Models/Environments/SubwayCar/RenderTextures/";
    const string MatDir = "Assets/_Project/Models/Environments/SubwayCar/Materials/";

    [MenuItem("Tools/Subway Setup/14. 창밖 영상 바깥 판으로 (거리감)")]
    public static void Run()
    {
        var car = GameObject.Find("SubwayCar_Root");
        var journey = Object.FindFirstObjectByType<SubwayJourney>();
        if (car == null || journey == null) { Debug.LogError("[Subway Setup] SubwayCar_Root / SubwayJourney 필요"); return; }

        var rtL = Resize(RtDir + "RT_Window_L.renderTexture");
        var rtR = Resize(RtDir + "RT_Window_R.renderTexture");
        foreach (var vp in Object.FindObjectsByType<VideoPlayer>(FindObjectsSortMode.None))
            if (vp.name.StartsWith("Video_Window")) { Undo.RecordObject(vp, "aspect"); vp.aspectRatio = VideoAspectRatio.Stretch; EditorUtility.SetDirty(vp); }

        Undo.RecordObject(journey, "backdrop");
        journey.videoAspect = VideoAspectRatio.Stretch;
        journey.useVideoBackdrop = true;
        journey.windowVideoZoom = 1f; journey.windowVideoOffset = Vector2.zero;
        EditorUtility.SetDirty(journey);

        var old = car.transform.Find("WindowBackdrops");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        var root = new GameObject("WindowBackdrops");
        Undo.RegisterCreatedObjectUndo(root, "WindowBackdrops");
        root.transform.SetParent(car.transform, false);
        var bd = root.AddComponent<SubwayWindowBackdrop>();
        bd.right = MakeQuad(root.transform, "Backdrop_R", Mat("Backdrop_R", rtR));
        bd.left  = MakeQuad(root.transform, "Backdrop_L", Mat("Backdrop_L", rtL));
        bd.Apply();

        EditorSceneManager.MarkSceneDirty(car.scene);
        Selection.activeObject = null;
        EditorGUIUtility.PingObject(root);
        Debug.Log("[Subway Setup] 14 완료 — 창밖 영상이 객차 바깥 판(유리에서 2.5m, 가로 16m)에 나옴. WindowBackdrops에서 거리·크기 조절. Ctrl+S");
    }

    static RenderTexture Resize(string path)
    {
        var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
        if (rt == null) return null;
        if (rt.width != 1920 || rt.height != 822) { rt.Release(); rt.width = 1920; rt.height = 822; EditorUtility.SetDirty(rt); AssetDatabase.SaveAssets(); }
        return rt;
    }

    static Material Mat(string name, Texture tex)
    {
        string p = MatDir + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, p); }
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Renderer MakeQuad(Transform parent, string name, Material m)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false);
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return r;
    }
}
