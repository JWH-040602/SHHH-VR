using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 17단계 (10/25): 나사·리벳이 하얀 점처럼 보이는 문제 정리.
/// ① Screws / Screws Black 재질 칸 → 무광 금속(Screws_Matte)
/// ② 광고 재질(AD1) 칸에 섞여 있던 리벳은 SubwayRivetSplit이 모델 불러올 때 따로 떼어 냄 → 그 칸에도 Screws_Matte
public static class SubwayScrewFix
{
    static bool AlreadySplit(Material matte)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(SubwayRivetSplit.ModelPath);
        if (model == null) return false;
        foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            foreach (var m in r.sharedMaterials) if (m == matte) return true;
        return false;
    }

    [MenuItem("Tools/Subway Setup/17. 나사 반짝임 없애기")]
    public static void Run()
    {
        var car = GameObject.Find("SubwayCar_Root");
        if (car == null) { Debug.LogError("[Subway Setup] SubwayCar_Root 필요"); return; }

        var mat = AssetDatabase.LoadAssetAtPath<Material>(SubwayRivetSplit.MattePath);
        bool fresh = mat == null;
        if (fresh) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, SubwayRivetSplit.MattePath); }
        mat.SetColor("_BaseColor", new Color(0.6f, 0.6f, 0.6f, 1f));
        mat.SetFloat("_Metallic", 0.3f);   // 10/25 지우가 맞춘 값 (색 999999, 메탈릭 0.3)
        mat.SetFloat("_Smoothness", 0.25f);
        mat.SetFloat("_SpecularHighlights", 0f); mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        mat.SetFloat("_EnvironmentReflections", 0f); mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();

        // 리벳 분리(SubwayRivetSplit)가 아직 안 된 경우에만 모델을 다시 불러옴 (이미 됐으면 건너뜀 → 빠르고 경고 없음)
        if (fresh || !AlreadySplit(mat))
            AssetDatabase.ImportAsset(SubwayRivetSplit.ModelPath, ImportAssetOptions.ForceUpdate);
        car = GameObject.Find("SubwayCar_Root");   // 다시 불러온 뒤 참조 갱신
        if (car == null) { Debug.LogError("[Subway Setup] 17 — 모델 다시 불러온 뒤 SubwayCar_Root를 못 찾음. 메뉴 17을 한 번 더 눌러 주세요"); return; }

        int slots = 0, rends = 0;
        foreach (var r in car.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mf = r.GetComponent<MeshFilter>(); var mesh = mf ? mf.sharedMesh : null;
            var mats = r.sharedMaterials; bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || mats[i] == mat) continue;
                var n = mats[i].name;
                if (n == "Screws" || n == "Screws Black") { mats[i] = mat; changed = true; slots++; }
            }
            // 리벳 칸이 새로 생겼는데 씬 쪽 재질 목록이 짧으면 → 끝에 무광 나사 추가
            if (mesh != null && mats.Length < mesh.subMeshCount)
            {
                var list = new System.Collections.Generic.List<Material>(mats);
                while (list.Count < mesh.subMeshCount - 1) list.Add(null);
                list.Add(mat); mats = list.ToArray(); changed = true; slots++;
            }
            if (changed) { Undo.RecordObject(r, "screw mats"); r.sharedMaterials = mats; rends++; }
        }
        EditorSceneManager.MarkSceneDirty(car.scene);
        Debug.Log($"[Subway Setup] 17 완료 — 나사·리벳 {slots}칸({rends}개 오브젝트)에 Screws_Matte 적용. 밝기는 Materials/Screws_Matte의 Base Color. Ctrl+S");
    }

}
