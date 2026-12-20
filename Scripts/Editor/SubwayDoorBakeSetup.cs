using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 15단계 (10/25): 문짝 12장에만 조원 베이크 텍스처(doors_bake.png) 적용.
/// 지금 객차 모델의 문짝에는 UV가 없어서, 문짝 메시만 새 FBX(Baked/Subway_Baked.fbx)의 것으로 바꿔 끼운다.
/// 오브젝트·위치·애니메이션은 그대로 (메시만 교체) → 문 열림/닫힘·사운드·충돌 설정 유지.
/// 문 창 유리(Door_*.006~011)·광고·창밖 영상은 건드리지 않음.
/// 되돌리기: 메뉴 15-되돌리기 (원래 메시·재질 복구).
/// </summary>
public static class SubwayDoorBakeSetup
{
    const string BakedFbx = "Assets/_Project/Models/Environments/SubwayCar/Baked/Subway_Baked.fbx";
    const string TexPath = "Assets/_Project/Models/Environments/SubwayCar/Textures/doors_bake.png";
    const string MatPath = "Assets/_Project/Models/Environments/SubwayCar/Materials/Doors_Baked.mat";
    const string OrigFbx = "Assets/_Project/Models/Environments/SubwayCar/Subway_Ani.fbx";
    static readonly string[] Panels = {
        "Door_L","Door_L.001","Door_L.002","Door_L.003","Door_L.004","Door_L.005",
        "Door_R","Door_R.001","Door_R.002","Door_R.003","Door_R.004","Door_R.005" };

    [MenuItem("Tools/Subway Setup/15. 문짝에 베이크 텍스처 적용")]
    public static void Run()
    {
        var car = GameObject.Find("SubwayCar_Root");
        if (car == null) { Debug.LogError("[Subway Setup] SubwayCar_Root 필요"); return; }

        // 새 FBX 가져오기 설정 (지금 모델과 같은 단위, 애니메이션·조명 제외)
        var imp = AssetImporter.GetAtPath(BakedFbx) as ModelImporter;
        if (imp == null) { Debug.LogError("[Subway Setup] " + BakedFbx + " 없음"); return; }
        imp.globalScale = 1f; imp.useFileUnits = true; imp.importLights = false; imp.importCameras = false;
        imp.importAnimation = false; imp.animationType = ModelImporterAnimationType.None; imp.addCollider = false;
        imp.SaveAndReimport();
        var ti = AssetImporter.GetAtPath(TexPath) as TextureImporter;
        if (ti != null) { ti.maxTextureSize = 2048; ti.SaveAndReimport(); }

        var baked = AssetDatabase.LoadAssetAtPath<GameObject>(BakedFbx);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
        // 베이크에 조명·반사까지 구워져 있어 Unlit(씬 조명에 다시 반응하지 않음)으로
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(mat, MatPath); }
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", new Color(1.6f, 1.6f, 1.6f, 1f));   // 베이크가 어두운 편이라 밝게 — 인스펙터에서 조절
        EditorUtility.SetDirty(mat);

        var glass = car.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).FirstOrDefault(m => m != null && m.name == "Glass");
        int n = 0;
        foreach (var name in Panels)
        {
            var dst = car.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == name);
            var src = baked.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == name);
            if (dst == null || src == null) { Debug.LogWarning($"[Subway Setup] {name}: 문짝을 찾지 못함 (씬 {(dst != null)}, 새 FBX {(src != null)})"); continue; }
            var srcMats = src.GetComponent<MeshRenderer>().sharedMaterials;
            var mr = dst.GetComponent<MeshRenderer>();
            Undo.RecordObject(dst, "door mesh"); Undo.RecordObject(mr, "door mats");
            dst.sharedMesh = src.sharedMesh;
            mr.sharedMaterials = srcMats.Select(m => m != null && m.name.StartsWith("Glass") && glass != null ? glass : mat).ToArray();
            n++;
        }
        EditorSceneManager.MarkSceneDirty(car.scene);
        Debug.Log($"[Subway Setup] 15 완료 — 문짝 {n}/12장에 doors_bake 적용 (Unlit, 밝기 1.6). 밝기는 Materials/Doors_Baked의 Base Color로 조절. Ctrl+S");
    }

    [MenuItem("Tools/Subway Setup/15-되돌리기. 문짝 원래대로")]
    public static void Revert()
    {
        var car = GameObject.Find("SubwayCar_Root");
        var orig = AssetDatabase.LoadAssetAtPath<GameObject>(OrigFbx);
        if (car == null || orig == null) return;
        foreach (var name in Panels)
        {
            var dst = car.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == name);
            var src = orig.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == name);
            if (dst == null || src == null) continue;
            Undo.RecordObject(dst, "door mesh"); dst.sharedMesh = src.sharedMesh;
            // 재질은 메뉴 2에서 추출한 같은 이름 재질로
            var mr = dst.GetComponent<MeshRenderer>(); Undo.RecordObject(mr, "door mats");
            mr.sharedMaterials = src.GetComponent<MeshRenderer>().sharedMaterials
                .Select(m => m == null ? null : (AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Models/Environments/SubwayCar/Materials/{m.name}.mat") ?? m)).ToArray();
        }
        EditorSceneManager.MarkSceneDirty(car.scene);
        Debug.Log("[Subway Setup] 문짝 원래 메시·재질로 복구. Ctrl+S");
    }
}
