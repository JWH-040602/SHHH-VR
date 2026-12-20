using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 56단계 (12/11): 흰옷 모브가 고개를 돌릴 때 입술 쪽이 따로 떨어져 보이는 문제
///  원인 후보: 얼굴(입술) 정점 일부가 머리 뼈(spine.006)가 아닌 목 뼈(spine.004·005) 등에 묶여 있어
///           NpcReactor가 머리를 돌리면 그 정점만 제자리에 남음
///  수정: 목보다 위(머리 쪽) 정점에서 '머리 뼈와 그 자식 뼈가 아닌 뼈'에 걸린 가중치를 머리 뼈로 옮김 (머리 자식 뼈 가중치는 그대로)
///        → 수정한 메시를 따로 저장(원본 FBX는 그대로)하고 씬의 흰옷 모브가 그 메시를 쓰게 함
public static class Subway1211FaceFix
{
    [MenuItem("Tools/Subway Setup/56. 12-11 흰옷 모브 고개 돌릴 때 입술 분리 수정")]
    public static void Run()
    {
        var log = new List<string>();
        Fix("NPC_Snack_Mob2_White", "Assets/_Project/Models/Characters/Snack/Snack_Mob2_White", log);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[Subway Setup] 56 완료\n" + string.Join("\n", log) + "\nCtrl+S");
    }

    static void Fix(string objName, string dir, List<string> log)
    {
        GameObject go = null;
        foreach (var r in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == objName) { go = t.gameObject; break; }
        if (go == null) { log.Add($"⚠ {objName} 못 찾음"); return; }
        foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var src = smr.sharedMesh; if (src == null) continue;
            var bones = smr.bones;
            int head = System.Array.FindIndex(bones, b => b != null && b.name == "spine.006");
            int neck = System.Array.FindIndex(bones, b => b != null && b.name == "spine.004");
            if (head < 0 || neck < 0) { log.Add($"{smr.name}: 머리·목 뼈 없음 — 건너뜀"); continue; }
            if (!src.isReadable)
            {
                string p = AssetDatabase.GetAssetPath(src);
                if (AssetImporter.GetAtPath(p) is ModelImporter mi && !mi.isReadable) { mi.isReadable = true; mi.SaveAndReimport(); src = smr.sharedMesh; }
                if (src == null || !src.isReadable) { log.Add($"{smr.name}: ⚠ 메시를 읽을 수 없음"); continue; }
            }
            // 머리 뼈와 그 자식 뼈 (얼굴 뼈 등) — 이 뼈들에 걸린 가중치는 그대로 둠
            var headSet = new HashSet<int>();
            for (int i = 0; i < bones.Length; i++) if (bones[i] != null && (i == head || bones[i].IsChildOf(bones[head]))) headSet.Add(i);
            var faceBone = bones.FirstOrDefault(b => b != null && b.name == "face");
            log.Add($"{smr.name}: 머리 자식 뼈 {headSet.Count - 1}개 · face 뼈 {(faceBone == null ? "없음" : (faceBone.IsChildOf(bones[head]) ? "머리 아래" : "⚠ 머리 아래 아님 (" + faceBone.parent?.name + " 아래)"))}");

            var mesh = Object.Instantiate(src); mesh.name = src.name + "_FaceFix";
            var bp = mesh.bindposes;
            Vector3 hp = bp[head].inverse.MultiplyPoint3x4(Vector3.zero), np = bp[neck].inverse.MultiplyPoint3x4(Vector3.zero);
            Vector3 up = hp - np; float neckLen = up.magnitude; up /= Mathf.Max(1e-6f, neckLen);
            var v = mesh.vertices; var bw = mesh.boneWeights; int changed = 0; var from = new Dictionary<string, int>();
            for (int i = 0; i < v.Length; i++)
            {
                if (Vector3.Dot(v[i] - hp, up) < -0.25f * neckLen) continue;   // 목 아래쪽은 그대로
                var w = bw[i];
                var idx = new[] { w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3 };
                var wt = new[] { w.weight0, w.weight1, w.weight2, w.weight3 };
                float moved = 0f;
                for (int k = 0; k < 4; k++)
                    if (wt[k] > 0f && !headSet.Contains(idx[k]))
                    {
                        moved += wt[k]; string bn = bones[idx[k]] != null ? bones[idx[k]].name : "?";
                        from[bn] = from.TryGetValue(bn, out var c) ? c + 1 : 1; wt[k] = 0f;
                    }
                if (moved <= 0f) continue;
                // 머리 뼈 칸에 더하기 (없으면 빈 칸에)
                int slot = System.Array.IndexOf(idx, head); if (slot >= 0 && wt[slot] <= 0f) slot = -1;
                if (slot < 0) { slot = System.Array.FindIndex(wt, x => x <= 0f); idx[slot] = head; }
                wt[slot] += moved;
                // 큰 순서로 정리
                var pairs = Enumerable.Range(0, 4).Select(k => (b: idx[k], w: wt[k])).OrderByDescending(p => p.w).ToArray();
                float sum = pairs.Sum(p => p.w);
                bw[i] = new BoneWeight
                {
                    boneIndex0 = pairs[0].b, weight0 = pairs[0].w / sum, boneIndex1 = pairs[1].b, weight1 = pairs[1].w / sum,
                    boneIndex2 = pairs[2].b, weight2 = pairs[2].w / sum, boneIndex3 = pairs[3].b, weight3 = pairs[3].w / sum,
                };
                changed++;
            }
            if (changed == 0) { log.Add($"{smr.name}: 고칠 정점 없음 (머리 위 정점이 모두 머리 뼈에 묶여 있음)"); continue; }
            mesh.boneWeights = bw;
            string outPath = $"{dir}/{src.name}_FaceFix.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(outPath) != null) AssetDatabase.DeleteAsset(outPath);
            AssetDatabase.CreateAsset(mesh, outPath);
            Undo.RecordObject(smr, "face fix"); smr.sharedMesh = mesh; PrefabUtility.RecordPrefabInstancePropertyModifications(smr);
            log.Add($"{smr.name}: 머리 쪽 정점 {changed}개를 머리 뼈로 옮김 (원래 뼈: {string.Join(", ", from.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}"))}) → {outPath}");
        }
    }
}
