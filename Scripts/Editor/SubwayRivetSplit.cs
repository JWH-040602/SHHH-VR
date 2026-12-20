using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// 10/25: 객차 모델에서 리벳(지름 1cm 정도의 작은 점)들이 광고 재질 "AD1"과 같은 칸에 묶여 있어서
/// 광고 이미지 색(하양)으로 빛나 보이는 문제. 모델을 불러올 때 작은 점들만 따로 떼어 새 재질 칸(무광 나사)으로 옮긴다.
/// 원본 FBX는 건드리지 않음 — 불러오는 단계에서만 처리하므로 조원 PC에서도 똑같이 적용됨.
public class SubwayRivetSplit : AssetPostprocessor
{
    public const string ModelPath = "Assets/_Project/Models/Environments/SubwayCar/Subway_Ani.fbx";
    public const string MattePath = "Assets/_Project/Models/Environments/SubwayCar/Materials/Screws_Matte.mat";
    const float TinyLimit = 0.03f;   // m — 이보다 작은 덩어리를 리벳으로 봄 (광고판은 1m 이상)

    void OnPostprocessModel(GameObject root)
    {
        if (assetPath.Replace('\\', '/') != ModelPath) return;
        var matte = AssetDatabase.LoadAssetAtPath<Material>(MattePath);
        int moved = 0;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var r = mf.GetComponent<MeshRenderer>(); var mesh = mf.sharedMesh;
            if (r == null || mesh == null) continue;
            var mats = new List<Material>(r.sharedMaterials);
            float sc = Mathf.Max(Mathf.Abs(mf.transform.lossyScale.x), Mathf.Abs(mf.transform.lossyScale.y), Mathf.Abs(mf.transform.lossyScale.z));
            var v = mesh.vertices;
            int n = mesh.subMeshCount;
            var rivetsAll = new List<int>();
            for (int sm = 0; sm < n && sm < mats.Count; sm++)
            {
                if (mats[sm] == null || mats[sm].name != "AD1") continue;
                var tris = mesh.GetTriangles(sm);
                var rest = new List<int>(); var riv = new List<int>();
                Split(tris, v, sc, rest, riv);
                if (riv.Count == 0) continue;
                mesh.SetTriangles(rest.ToArray(), sm);
                rivetsAll.AddRange(riv); moved += riv.Count / 3;
            }
            if (rivetsAll.Count == 0) continue;
            mesh.subMeshCount = n + 1;
            mesh.SetTriangles(rivetsAll.ToArray(), n);
            while (mats.Count < n) mats.Add(null);
            mats.Add(matte);
            r.sharedMaterials = mats.ToArray();
        }
        if (moved > 0) Debug.Log($"[Subway] 객차 모델 불러오기: 리벳 삼각형 {moved}개를 광고(AD1) 칸에서 나사 칸으로 분리");
    }

    static void Split(int[] tris, Vector3[] v, float scale, List<int> rest, List<int> riv)
    {
        int nt = tris.Length / 3; if (nt == 0) return;
        var key = new Dictionary<Vector3Int, int>();
        var vid = new int[tris.Length];
        for (int i = 0; i < tris.Length; i++)
        {
            var p = v[tris[i]] * 10000f;
            var k = new Vector3Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z));
            if (!key.TryGetValue(k, out var id)) { id = key.Count; key[k] = id; }
            vid[i] = id;
        }
        var par = new int[key.Count]; for (int i = 0; i < par.Length; i++) par[i] = i;
        int Find(int x) { while (par[x] != x) { par[x] = par[par[x]]; x = par[x]; } return x; }
        for (int t = 0; t < nt; t++) { int a = Find(vid[3 * t]); par[Find(vid[3 * t + 1])] = a; par[Find(vid[3 * t + 2])] = a; }
        var mn = new Dictionary<int, Vector3>(); var mx = new Dictionary<int, Vector3>();
        for (int i = 0; i < tris.Length; i++)
        {
            int r = Find(vid[i]); var p = v[tris[i]];
            if (!mn.ContainsKey(r)) { mn[r] = p; mx[r] = p; } else { mn[r] = Vector3.Min(mn[r], p); mx[r] = Vector3.Max(mx[r], p); }
        }
        for (int t = 0; t < nt; t++)
        {
            int r = Find(vid[3 * t]); var e = (mx[r] - mn[r]) * scale;
            bool tiny = Mathf.Max(e.x, Mathf.Max(e.y, e.z)) < TinyLimit;
            var dst = tiny ? riv : rest;
            dst.Add(tris[3 * t]); dst.Add(tris[3 * t + 1]); dst.Add(tris[3 * t + 2]);
        }
    }
}
