using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 7단계: 객차의 열리는 문 3개 앞(승강장 쪽)을 막는 난간·가림막을 잘라내 통로를 비운다.
/// 바닥·점자블록·계단·기둥(녹슨 철)은 건드리지 않는다.
/// 승강장 위치(StationModel Z)를 바꾸면 다시 실행할 것. 5단계를 다시 하면 6→7 순서로 다시 실행.
/// </summary>
public static class SubwayDoorCorridor
{
    const string CutDir = "Assets/_Project/Models/Environments/SubwayStation/CutMeshes";
    const float CarHalfWidth = 1.40f;
    const float Depth = 2.0f;      // 문에서 승강장 쪽으로 비울 깊이(m)
    const float HalfWidth = 0.9f;  // 문 중심에서 앞뒤로 비울 폭(m)
    const float MinY = 0.08f, MaxY = 2.3f; // 바닥 위 ~ 사람 키 높이

    // 한국 역에는 없는 U자 난간 — 승강장 양쪽 가장자리 전체 (10/15 확인: Cylinder.006 = 난간 8개)
    static readonly string[] HideWhole = { "Cylinder.006" };

    static readonly string[] Keep = { "floor", "yellow", "tiles", "stairs", "constrete", "greenrustiron", "roof", "light", "black tiles" };

    [MenuItem("Tools/Subway Setup/7. 승강장 가장자리 난간·가림막 제거")]
    public static void Run()
    {
        var car = GameObject.Find("SubwayCar_Root");
        var station = GameObject.Find("StationRoot");
        if (car == null || station == null) { Debug.LogError("[Subway Setup] SubwayCar_Root / StationRoot 필요"); return; }

        // 문 쪽 방향과 문 중심 Z 목록
        var doorRs = car.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("Door_")).ToList();
        var doorL = doorRs.FirstOrDefault(r => r.name == "Door_L");
        float carX = car.transform.position.x;
        float side = doorL != null ? Mathf.Sign(doorL.bounds.center.x - carX) : 1f;
        var zs = new List<float>();
        foreach (var r in doorRs)
        {
            if (Mathf.Sign(r.bounds.center.x - carX) != side) continue;
            // 열린 문/닫힌 문 상관없이 문 한 쌍의 가운데를 구하기 위해 L·R 묶음 평균
            float z = r.bounds.center.z;
            if (!zs.Any(v => Mathf.Abs(v - z) < 1.2f)) zs.Add(z);
        }
        // 같은 문짝 쌍(L/R)이 각각 잡히므로 1.2m 이내는 평균으로 합침
        var centers = new List<float>();
        foreach (var z in zs.OrderBy(v => v))
        {
            var group = doorRs.Where(r => Mathf.Sign(r.bounds.center.x - carX) == side && Mathf.Abs(r.bounds.center.z - z) < 1.2f)
                              .Select(r => r.bounds.center.z).ToList();
            float c = group.Average();
            if (!centers.Any(v => Mathf.Abs(v - c) < 0.5f)) centers.Add(c);
        }

        float floorY = car.transform.position.y;
        float x0 = carX + side * CarHalfWidth, x1 = carX + side * (CarHalfWidth + Depth);
        float xMin = Mathf.Min(x0, x1), xMax = Mathf.Max(x0, x1);

        Directory.CreateDirectory(CutDir);
        int removedTotal = 0, meshes = 0, hiddenWhole = 0;
        foreach (var mf in station.GetComponentsInChildren<MeshFilter>())
        {
            var mr = mf.GetComponent<MeshRenderer>(); var src = mf.sharedMesh;
            if (mr == null || src == null) continue;
            if (mf.name.StartsWith("Text")) continue;              // 기둥 번호 등 글자는 보존
            if (HideWhole.Contains(mf.name))                       // U자 난간(승강장 양쪽 8개)은 통째로 숨김
            { mf.gameObject.SetActive(false); hiddenWhole++; continue; }
            var mats = mr.sharedMaterials;
            var verts = src.vertices.Select(v => mf.transform.TransformPoint(v)).ToArray();
            var m = Object.Instantiate(src);
            int removed = 0;
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tri = src.GetTriangles(s);
                string mn = s < mats.Length && mats[s] ? mats[s].name.ToLower().Trim() : "";
                bool keepAll = Keep.Any(k => mn == k || mn.StartsWith(k));
                if (keepAll) { m.SetTriangles(tri, s); continue; }

                // 서로 붙어 있는 면끼리 묶어 '부품 덩어리'를 만든다 (난간 하나 = 덩어리 하나)
                int tc = tri.Length / 3;
                var parent = new int[tc]; for (int i = 0; i < tc; i++) parent[i] = i;
                int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
                var owner = new Dictionary<Vector3Int, int>();
                for (int t = 0; t < tc; t++)
                    for (int k = 0; k < 3; k++)
                    {
                        var key = Vector3Int.RoundToInt(verts[tri[t * 3 + k]] * 1000f);
                        if (owner.TryGetValue(key, out int o)) { int ra = Find(t), rb = Find(o); if (ra != rb) parent[ra] = rb; }
                        else owner[key] = t;
                    }
                var touch = new HashSet<int>(); var bounds = new Dictionary<int, Bounds>();
                for (int t = 0; t < tc; t++)
                {
                    int r = Find(t);
                    Vector3 a = verts[tri[t * 3]], b = verts[tri[t * 3 + 1]], c3 = verts[tri[t * 3 + 2]];
                    if (!bounds.TryGetValue(r, out var bb)) bb = new Bounds(a, Vector3.zero);
                    bb.Encapsulate(a); bb.Encapsulate(b); bb.Encapsulate(c3); bounds[r] = bb;
                    Vector3 c = (a + b + c3) / 3f;
                    // 승강장 가장자리 줄(객차 쪽 2m) 전체에서 난간·가림막 제거 (문 위치와 무관)
                    if (c.x > xMin && c.x < xMax && c.y > floorY + MinY && c.y < floorY + MaxY) touch.Add(r);
                }
                var keep = new List<int>(tri.Length);
                for (int t = 0; t < tc; t++)
                {
                    int r = Find(t);
                    // 통로에 걸친 덩어리는 통째로 제거 (단, 4m 넘는 큰 구조물은 보호)
                    if (touch.Contains(r) && bounds[r].size.x < 4f && bounds[r].size.z < 4f) { removed++; continue; }
                    keep.Add(tri[t * 3]); keep.Add(tri[t * 3 + 1]); keep.Add(tri[t * 3 + 2]);
                }
                m.SetTriangles(keep, s);
            }
            if (removed == 0) { Object.DestroyImmediate(m); continue; }
            m.RecalculateBounds();
            string path = $"{CutDir}/{Safe(mf.name)}_corridor.asset";
            m.name = Path.GetFileNameWithoutExtension(path);
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path); // 덮어쓰기 대신 새로 생성 (화면 캐시 갱신)
                AssetDatabase.CreateAsset(m, path);
            mf.sharedMesh = m;
            var mc = mf.GetComponent<MeshCollider>();
            if (mc != null) { mc.sharedMesh = null; mc.sharedMesh = m; }
            removedTotal += removed; meshes++;
        }
        AssetDatabase.SaveAssets();
        PrefabUtility.ApplyPrefabInstance(station, InteractionMode.UserAction);
        EditorSceneManager.MarkSceneDirty(station.scene);
        Debug.Log($"[Subway Setup] 7단계 완료: 승강장 가장자리 줄(문 {centers.Count}개 쪽)에서 메시 {meshes}개, 면 {removedTotal}개 제거, U자 난간 오브젝트 {hiddenWhole}개 숨김. Ctrl+S로 저장할 것");
    }

    static string Safe(string s) => string.Join("_", s.Split(Path.GetInvalidFileNameChars())).Replace(' ', '_');
}
