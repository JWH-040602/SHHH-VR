using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 5단계: 승강장(Subway_Station.fbx)을 객차 문 쪽에 붙이고, 빠진 재질을 보정한다.
/// 구조: StationRoot (역 도착 연출이 붙을 자리, 위치 고정) > StationModel (교체 가능한 모델)
/// 여러 번 실행해도 같은 결과(기존 StationRoot는 지우고 다시 만듦).
/// </summary>
public static class SubwayStationSetup
{
    const string StDir   = "Assets/_Project/Models/Environments/SubwayStation";
    const string StFbx   = StDir + "/Subway_Station.fbx";
    const string StTex   = StDir + "/Textures";
    const string StMat   = StDir + "/Materials";
    const string CarTex  = "Assets/_Project/Models/Environments/SubwayCar/Textures";
    const string Prefab  = "Assets/_Project/Prefabs/SubwayStation.prefab";

    const float CarHalfWidth = 1.40f;  // 객차 바깥 벽까지 거리(m)
    const float PlatformGap  = 0.08f;  // 객차와 플랫폼 사이 틈(m)
    const float StationHeightAdjust = 0.025f; // 0 → 객차가 높음, 0.05 → 객차가 살짝 낮음 → 중간값(m)
    const float StationModelZ = 3.75f;       // 가운데 문과 승강장 통로가 맞는 위치 (10/15 직접 맞춘 값)
    const float StationModelY = -0.5523626f; // 객차-승강장 높이 (10/15 직접 맞춘 값)

    [MenuItem("Tools/Subway Setup/5. 승강장 배치 + 재질 보정")]
    public static void Run()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(StFbx);
        if (model == null) { Debug.LogError("[Subway Setup] " + StFbx + " 없음"); return; }
        var car = GameObject.Find("SubwayCar_Root");
        if (car == null) { Debug.LogError("[Subway Setup] SubwayCar_Root 없음"); return; }

        FixMaterials();

        // 기존 것 제거 후 새로 생성
        var old = GameObject.Find("StationRoot");
        if (old != null) Object.DestroyImmediate(old);

        var root = new GameObject("StationRoot");
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
        inst.name = "StationModel";
        inst.transform.SetParent(root.transform, false);

        // 플랫폼 바닥(Floor 재질을 쓰는 렌더러) 찾기
        var floorR = inst.GetComponentsInChildren<Renderer>()
            .FirstOrDefault(r => r.sharedMaterials.Any(m => m != null && m.name.Trim() == "Floor"));
        if (floorR == null) { Debug.LogError("[Subway Setup] 플랫폼 바닥(Floor)을 못 찾음"); return; }
        Bounds pb = floorR.bounds;

        // 객차에서 열리는 문(Door_L)이 어느 쪽(+X/-X)에 있는지
        var door = car.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Door_L");
        float side = 1f;
        if (door != null && door.GetComponent<Renderer>() != null)
            side = Mathf.Sign(door.GetComponent<Renderer>().bounds.center.x - car.transform.position.x);

        // 플랫폼 가장자리를 객차 문 쪽 벽 바로 옆에, 플랫폼 높이를 객차 바닥(0)에, 길이 중심을 객차 중심에
        float edgeTarget = car.transform.position.x + side * (CarHalfWidth + PlatformGap);
        float edgeNow = side > 0 ? pb.min.x : pb.max.x;
        var offset = new Vector3(edgeTarget - edgeNow,
                                 car.transform.position.y - pb.max.y + StationHeightAdjust,
                                 car.transform.position.z - pb.center.z);
        inst.transform.position += offset;
        var lp = inst.transform.localPosition; lp.y = StationModelY; lp.z = StationModelZ; inst.transform.localPosition = lp;

        // 승강장 조명 (블렌더 조명은 가져오지 않았으므로)
        var lights = new GameObject("StationLights");
        lights.transform.SetParent(root.transform, false);
        float px = car.transform.position.x + side * (CarHalfWidth + PlatformGap + pb.size.x * 0.5f);
        for (int i = -1; i <= 1; i++)
        {
            var go = new GameObject("PlatformLight_" + (i + 2));
            go.transform.SetParent(lights.transform, false);
            go.transform.position = new Vector3(px, 3.2f, car.transform.position.z + i * 6f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.range = 8f; l.intensity = 2f;
            l.color = new Color(1f, 0.96f, 0.9f); l.shadows = LightShadows.None;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Prefab));
        PrefabUtility.SaveAsPrefabAssetAndConnect(root, Prefab, InteractionMode.UserAction);
        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log($"[Subway Setup] 5단계 완료: 승강장을 객차 {(side > 0 ? "+X" : "-X")}쪽(문 열리는 쪽)에 배치, 이동량 {offset}. Ctrl+S로 저장할 것");
    }

    static void FixMaterials()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { StMat }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m == null || !m.HasProperty("_BaseMap")) continue;
            string n = m.name.Trim();
            switch (n)
            {
                case "Yellow":   // 점자블록: webp → png 로 바꾼 파일 연결
                    SetBase(m, Tex(StTex, "johnson-endura-tactile-tac-button-yellow-30x30cm-500x500.png")); break;
                case "Tiles":    // 흰 타일: 색 텍스처 연결 누락분
                    SetBase(m, Tex(StTex, "WhiteTiles02_3K_BaseColor.png"));
                    SetNormal(m, Tex(StTex, "WhiteTiles02_3K_Normal.png")); break;
                case "Advertisement":
                    Lightbox(m, Tex(StTex, "coffee-to-go-advertisement-composition-vector-20771259.jpg")); break;
                case "Adv2":
                    Lightbox(m, Tex(StTex, "277491b8-19bb-4f7b-b794-3117c075b7e3_2x.jpg")); break;
                case "Map":
                    Lightbox(m, m.GetTexture("_BaseMap")); break;
                case "Light":    // 천장 조명 패널
                    m.SetColor("_EmissionColor", Color.white * 2f);
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; break;
                case "Steel": case "Black Metal": case "GreenRustiron":
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.7f);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f); break;
                default: continue;
            }
            EditorUtility.SetDirty(m);
        }
        AssetDatabase.SaveAssets();
    }

    static Texture Tex(string dir, string file)
    {
        var t = AssetDatabase.LoadAssetAtPath<Texture>(dir + "/" + file);
        if (t == null) Debug.LogWarning("[Subway Setup] 텍스처 없음: " + file);
        return t;
    }
    static void SetBase(Material m, Texture t) { if (t == null) return; m.SetTexture("_BaseMap", t); m.SetColor("_BaseColor", Color.white); }
    static void SetNormal(Material m, Texture t)
    {
        if (t == null || !m.HasProperty("_BumpMap")) return;
        m.SetTexture("_BumpMap", t); m.EnableKeyword("_NORMALMAP");
    }
    static void Lightbox(Material m, Texture t)
    {
        if (t == null) return;
        SetBase(m, t);
        m.SetTexture("_EmissionMap", t);
        m.SetColor("_EmissionColor", Color.white * 0.6f);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
    }
}
