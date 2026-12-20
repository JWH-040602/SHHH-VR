using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 45단계 (11/26): 휴대폰 아저씨 단추가 몸에서 떠 보이는 문제 — 몸과 떨어진 작은 조각(단추 등)이 몸과 다른 뼈 가중치를 갖고 있어서
///  움직이면 따로 노는 것. 작은 조각마다 '가장 가까운 몸 표면'과 같은 가중치로 맞춰 몸에 딱 붙어 움직이게 함
///  · 지금 쓰는 메시(머리 가중치 수정본)를 복사해 고침 → *_IslandFix.asset. 마음에 안 들면 Ctrl+Z
public static class Subway1126IslandFix
{
    [MenuItem("Tools/Subway Setup/45. 휴대폰 아저씨 단추 등 작은 조각 몸에 붙이기")]
    public static void Run()
    {
        Transform npc = null;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (t.name == "NPC_Phone_Speaker") { npc = t; break; }
        if (npc == null) { Debug.LogError("[Subway Setup] 45: NPC_Phone_Speaker 없음"); return; }
        var smr = npc.GetComponentInChildren<SkinnedMeshRenderer>();
        if (smr == null || smr.sharedMesh == null) { Debug.LogError("[Subway Setup] 45: 메시 없음"); return; }
        var src = smr.sharedMesh;
        string srcPath = AssetDatabase.GetAssetPath(src);
        ModelImporter mi = null; bool restore = false;
        if (!src.isReadable) { mi = AssetImporter.GetAtPath(srcPath) as ModelImporter; if (mi != null) { mi.isReadable = true; mi.SaveAndReimport(); restore = true; src = smr.sharedMesh; } }
        var mesh = Object.Instantiate(src); mesh.name = src.name.Replace("_IslandFix", "") + "_IslandFix";
        if (restore) { mi.isReadable = false; mi.SaveAndReimport(); }

        var v = mesh.vertices; var bw = mesh.boneWeights; var tri = mesh.triangles; int n = v.Length;
        if (bw == null || bw.Length != n) { Debug.LogError("[Subway Setup] 45: 뼈 가중치 없음"); return; }
        // 같은 자리 정점은 하나로 (UV 이음새로 갈라진 정점 묶기)
        var parent = new int[n]; for (int i = 0; i < n; i++) parent[i] = i;
        int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
        void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) parent[a] = b; }
        var key = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < n; i++) { var k = Vector3Int.RoundToInt(v[i] * 20000f); if (key.TryGetValue(k, out int j)) Union(i, j); else key[k] = i; }
        for (int t = 0; t < tri.Length; t += 3) { Union(tri[t], tri[t + 1]); Union(tri[t + 1], tri[t + 2]); }
        var groups = new Dictionary<int, List<int>>();
        for (int i = 0; i < n; i++) { int r = Find(i); if (!groups.TryGetValue(r, out var l)) groups[r] = l = new List<int>(); l.Add(i); }
        int biggest = 0; foreach (var g in groups.Values) biggest = Mathf.Max(biggest, g.Count);
        int smallMax = Mathf.Max(30, (int)(n * 0.02f));
        var isSmall = new bool[n]; var smallGroups = new List<List<int>>();
        foreach (var g in groups.Values) if (g.Count <= smallMax) { smallGroups.Add(g); foreach (int i in g) isSmall[i] = true; }
        int fixedGroups = 0, fixedVerts = 0;
        foreach (var g in smallGroups)
        {
            Vector3 c = Vector3.zero; foreach (int i in g) c += v[i]; c /= g.Count;
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < n; i++) { if (isSmall[i]) continue; float d = (v[i] - c).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
            if (best < 0 || Mathf.Sqrt(bd) > 0.15f) continue;   // 몸에서 15cm 넘게 떨어진 조각은 건드리지 않음 (소품일 수 있음)
            foreach (int i in g) bw[i] = bw[best];
            fixedGroups++; fixedVerts += g.Count;
        }
        mesh.boneWeights = bw;
        string dir = System.IO.Path.GetDirectoryName(srcPath.EndsWith(".asset") ? srcPath : "Assets/_Project/Models/Characters/Phone/Phone_Noise_Speaker/x").Replace('\\', '/');
        string outPath = dir + "/" + mesh.name + ".asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(outPath) != null) AssetDatabase.DeleteAsset(outPath);
        AssetDatabase.CreateAsset(mesh, outPath);
        Undo.RecordObject(smr, "island fix"); smr.sharedMesh = mesh; EditorUtility.SetDirty(smr);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[Subway Setup] 45 완료 — 정점 {n}개 중 조각 {groups.Count}개(가장 큰 것 {biggest}), 작은 조각 {smallGroups.Count}개 중 {fixedGroups}개({fixedVerts}정점)를 가까운 몸에 붙임 → {outPath}. Ctrl+S (이상하면 Ctrl+Z)");
    }
}
