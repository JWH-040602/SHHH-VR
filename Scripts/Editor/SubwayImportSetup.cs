using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 새 지하철 모델(Subway_Ani.fbx / Subway_Station.fbx) 가져오기 자동 설정.
/// 상단 메뉴 Tools > Subway Setup 에서 1 → 2 → 3 순서로 실행한다.
/// </summary>
public static class SubwayImportSetup
{
    const string CarDir      = "Assets/_Project/Models/Environments/SubwayCar";
    const string StationDir  = "Assets/_Project/Models/Environments/SubwayStation";
    const string CarFbx      = CarDir + "/Subway_Ani.fbx";
    const string StationFbx  = StationDir + "/Subway_Station.fbx";
    const string AnimDir     = "Assets/_Project/Animations";
    const string ControllerPath = AnimDir + "/SubwayDoor_Controller.controller";
    const string PrefabPath  = "Assets/_Project/Prefabs/SubwayCar.prefab";

    // 블렌더 타임라인(24fps) 기준 문 동작 구간 — FBX 분석 결과
    const float ClosedFrom = 0f,    ClosedTo = 1f;     // 닫힌 상태 유지용
    const float OpenFrom   = 2550f, OpenTo   = 2640f;  // 열림
    const float CloseFrom  = 2995f, CloseTo  = 3040f;  // 닫힘

    // ───────────────────────────── 1
    [MenuItem("Tools/Subway Setup/1. 모델·텍스처 가져오기 설정")]
    public static void Step1_ImportSettings()
    {
        // 텍스처: Quest용 최대 2048, 노멀맵 타입 지정
        foreach (var dir in new[] { CarDir, StationDir })
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                string n = Path.GetFileNameWithoutExtension(path).ToLower();
                ti.maxTextureSize = 2048;
                if (n.Contains("normal") || n.Contains("_nor_")) ti.textureType = TextureImporterType.NormalMap;
                if (n.Contains("roughness") || n.Contains("_rough_") || n.Contains("height") || n.Contains("_disp_") || n.Contains("_ao"))
                    ti.sRGBTexture = false;
                ti.SaveAndReimport();
            }
        }

        // 지하철 객차 (문 애니메이션 포함)
        var car = AssetImporter.GetAtPath(CarFbx) as ModelImporter;
        if (car == null) { Debug.LogError("[Subway Setup] " + CarFbx + " 를 찾을 수 없음"); return; }
        car.globalScale = 1f;
        car.useFileUnits = true;          // 블렌더 cm → Unity m 자동 변환
        car.importLights = false;          // 블렌더 Area 라이트 제외
        car.importCameras = false;
        car.addCollider = false;
        car.animationType = ModelImporterAnimationType.Generic;
        car.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        car.importAnimation = true;
        string take = car.defaultClipAnimations.Length > 0 ? car.defaultClipAnimations[0].takeName : "Scene";
        car.clipAnimations = new[]
        {
            MakeClip("Door_ClosedIdle", take, ClosedFrom, ClosedTo),
            MakeClip("Door_Open",       take, OpenFrom,   OpenTo),
            MakeClip("Door_Close",      take, CloseFrom,  CloseTo),
        };
        car.SaveAndReimport();

        // 승강장 (애니메이션 없음)
        var st = AssetImporter.GetAtPath(StationFbx) as ModelImporter;
        if (st != null)
        {
            st.globalScale = 1f;
            st.useFileUnits = true;
            st.importLights = false;
            st.importCameras = false;
            st.addCollider = false;
            st.animationType = ModelImporterAnimationType.None;
            st.importAnimation = false;
            st.SaveAndReimport();
        }
        Debug.Log("[Subway Setup] 1단계 완료: 가져오기 설정 + 문 클립(Door_ClosedIdle / Door_Open / Door_Close) 생성");
    }

    static ModelImporterClipAnimation MakeClip(string name, string take, float first, float last)
    {
        return new ModelImporterClipAnimation
        {
            name = name, takeName = take,
            firstFrame = first, lastFrame = last,
            loopTime = false,
        };
    }

    // ───────────────────────────── 2
    [MenuItem("Tools/Subway Setup/2. 머티리얼 추출")]
    public static void Step2_ExtractMaterials()
    {
        int a = Extract(CarFbx, CarDir + "/Materials");
        int b = Extract(StationFbx, StationDir + "/Materials");
        Debug.Log($"[Subway Setup] 2단계 완료: 머티리얼 추출 (객차 {a}개, 승강장 {b}개)");
    }

    static int Extract(string fbx, string outDir)
    {
        if (AssetImporter.GetAtPath(fbx) == null) return 0;
        Directory.CreateDirectory(outDir);
        int count = 0;
        var mats = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>().ToArray();
        foreach (var m in mats)
        {
            string safe = string.Join("_", m.name.Trim().Split(Path.GetInvalidFileNameChars()));
            string dest = AssetDatabase.GenerateUniqueAssetPath($"{outDir}/{safe}.mat");
            string err = AssetDatabase.ExtractAsset(m, dest);
            if (string.IsNullOrEmpty(err)) count++; else Debug.LogWarning($"[Subway Setup] {m.name}: {err}");
        }
        AssetDatabase.WriteImportSettingsIfDirty(fbx);
        AssetDatabase.ImportAsset(fbx, ImportAssetOptions.ForceUpdate);
        return count;
    }

    // ───────────────────────────── 3
    [MenuItem("Tools/Subway Setup/3. 문 애니메이터 생성 + 씬 배치 + 프리팹")]
    public static void Step3_ControllerSceneAndPrefab()
    {
        if (GameObject.Find("SubwayCar_Root") != null &&
            !EditorUtility.DisplayDialog("3단계 다시 실행?",
                "씬에 SubwayCar_Root가 이미 있다.\n\n다시 실행하면 SubwayCar_Root를 지우고 새로 만들어서, " +
                "흔들림·조명·영상 등 그 아래에 추가한 설정이 전부 사라진다.\n\n" +
                "새 FBX로 교체한 경우에는 1·2·4번만 실행하면 된다.",
                "그래도 다시 만들기", "취소"))
            return;
        var clips = AssetDatabase.LoadAllAssetsAtPath(CarFbx).OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
        if (!clips.ContainsKey("Door_Open") || !clips.ContainsKey("Door_Close") || !clips.ContainsKey("Door_ClosedIdle"))
        { Debug.LogError("[Subway Setup] 문 클립이 없음. 1단계를 먼저 실행할 것"); return; }

        // Animator Controller
        Directory.CreateDirectory(AnimDir);
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null) AssetDatabase.DeleteAsset(ControllerPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ctrl.AddParameter("Open", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Close", AnimatorControllerParameterType.Trigger);
        var sm = ctrl.layers[0].stateMachine;
        var closed = sm.AddState("Closed",     new Vector3(300, 0, 0));   closed.motion = clips["Door_ClosedIdle"];
        var open   = sm.AddState("Door_Open",  new Vector3(300, 120, 0)); open.motion   = clips["Door_Open"];
        var close  = sm.AddState("Door_Close", new Vector3(600, 60, 0));  close.motion  = clips["Door_Close"];
        sm.defaultState = closed;
        var t1 = closed.AddTransition(open);  t1.hasExitTime = false; t1.duration = 0; t1.AddCondition(AnimatorConditionMode.If, 0, "Open");
        var t2 = open.AddTransition(close);   t2.hasExitTime = false; t2.duration = 0; t2.AddCondition(AnimatorConditionMode.If, 0, "Close");
        var t3 = close.AddTransition(closed); t3.hasExitTime = true;  t3.exitTime = 1f; t3.duration = 0;
        AssetDatabase.SaveAssets();

        // 씬 구성: SubwayCar_Root > SwayPivot > Subway_Ani
        var old = GameObject.Find("SubwayCar_Root");
        if (old != null) Object.DestroyImmediate(old);

        var root = new GameObject("SubwayCar_Root");
        var pivot = new GameObject("SwayPivot");
        pivot.transform.SetParent(root.transform, false);

        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CarFbx));
        model.transform.SetParent(pivot.transform, false);
        model.transform.localPosition = new Vector3(-0.036f, 0f, -5.44f); // 객차 중심을 Root 원점에 맞춤
        var anim = model.GetComponent<Animator>();
        if (anim == null) anim = model.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;
        if (model.GetComponent<SubwayDoorController>() == null) model.AddComponent<SubwayDoorController>();

        // 바닥 충돌체 (물건이 바닥을 뚫지 않도록)
        var floor = new GameObject("FloorCollider");
        floor.transform.SetParent(pivot.transform, false);
        var box = floor.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, -0.05f, 0f);
        box.size = new Vector3(2.6f, 0.1f, 10.4f);

        Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
        PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.UserAction);
        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("[Subway Setup] 3단계 완료: SubwayDoor_Controller 생성, 씬 배치, 프리팹 저장(" + PrefabPath + "). Ctrl+S로 씬 저장할 것");
    }
}
