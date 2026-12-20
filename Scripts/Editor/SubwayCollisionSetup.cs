using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 6단계: 객차·승강장 충돌체 생성 + 승강장이 객차 안으로 겹치는 부분 잘라내기 + 몸 충돌 스크립트 연결.
/// 5단계(승강장 배치) 다음에 실행. 5단계를 다시 실행했다면 6단계도 다시 실행할 것.
/// </summary>
public static class SubwayCollisionSetup
{
    const string LayerName = "Environment";
    const string CutDir = "Assets/_Project/Models/Environments/SubwayStation/CutMeshes";
    const string CarColDir = "Assets/_Project/Models/Environments/SubwayCar/Collision";

    // 객차 충돌에서 제외할 재질 (천장 장식·조명·광고·손잡이 링·바닥)
    static readonly string[] CarExclude = {
        "aircondition", "air condition", "ceiling", "lumi", "lamp", "text", "ad1", "ad2", "ad3", "ad4", "ad5",
        "poster", "screws", "red light", "black display", "grey clock", "plastic circles", "floor", "relings" };

    [MenuItem("Tools/Subway Setup/6. 충돌체 생성 + 승강장 겹침 제거")]
    public static void Run()
    {
        var car = GameObject.Find("SubwayCar_Root");
        var station = GameObject.Find("StationRoot");
        if (car == null || station == null) { Debug.LogError("[Subway Setup] SubwayCar_Root / StationRoot 가 필요함 (3·5단계 먼저)"); return; }
        // 시뮬레이터 플레이어가 Default 레이어 바닥만 밟으므로 모든 충돌체는 Default(0)에 둔다
        int layer = 0;

        // 문 방향
        var doorL = car.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Door_L");
        float side = 1f;
        if (doorL != null && doorL.GetComponent<Renderer>())
            side = Mathf.Sign(doorL.GetComponent<Renderer>().bounds.center.x - car.transform.position.x);
        float carX = car.transform.position.x;
        // 객차가 차지하는 공간 (길이·높이) — 이 안으로 들어온 승강장 부분만 잘라낸다
        Bounds carB = new Bounds(car.transform.position, Vector3.zero);
        foreach (var r in car.GetComponentsInChildren<MeshRenderer>())
            if (r.name.StartsWith("Interior")) carB.Encapsulate(r.bounds);
        // 객차 '부피' 박스: 이 안에 들어온 승강장 형상은 모두 잘라낸다 (바닥 위 ~ 지붕, 객차 폭·길이 전체)
        // 승강장이 도착·출발하며 앞뒤로 움직이므로, 객차 '단면'(폭×높이)에 걸리는 형상은 승강장 전체 길이에서 제거한다
        // (선로 앞뒤를 막은 벽·반대편 기둥이 객차를 스치고 지나가지 않도록)
        var boxMin = new Vector3(carB.min.x - 0.05f, car.transform.position.y + 0.02f, -10000f);
        var boxMax = new Vector3(carB.max.x + 0.05f, carB.max.y + 0.10f, 10000f);
        // 객차 바닥 '아래' 박스: 바닥 높이 근처 승강장 형상이 출발·도착 때 바닥 위로 비치는 것 방지
        // (객차 폭 안쪽만 — 승강장 가장자리는 건드리지 않음. 바닥 밑이라 원래 안 보이는 부분)
        var underMin = new Vector3(carB.min.x + 0.03f, car.transform.position.y - 5f, -10000f);
        var underMax = new Vector3(carB.max.x - 0.03f, car.transform.position.y + 0.03f, 10000f);

        // ── 1. 승강장: 객차 반대편(문 없는 쪽)으로 넘어오는 부분 잘라내기 + 메시 충돌체
        Directory.CreateDirectory(CutDir);
        int cut = 0, hidden = 0;
        foreach (var mf in station.GetComponentsInChildren<MeshFilter>())
        {
            var src = mf.sharedMesh; if (src == null) continue;
            var m = CutBox(src, mf.transform, boxMin, boxMax, out int removed);
            m = CutBox(m, mf.transform, underMin, underMax, out int removedUnder);
            removed += removedUnder;
            if (CountTris(m) == 0)
            {
                // 통째로 객차 반대편에 있던 부품 → 충돌체 제거 후 비활성화
                var emptyCol = mf.GetComponent<MeshCollider>();
                if (emptyCol != null) Object.DestroyImmediate(emptyCol);
                mf.gameObject.SetActive(false);
                hidden++;
                continue;
            }
            if (removed > 0)
            {
                string path = $"{CutDir}/{Safe(mf.name)}_{Safe(src.name)}_cut.asset";
                m.name = Path.GetFileNameWithoutExtension(path);
                if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path); // 덮어쓰기 대신 새로 생성 (화면 캐시 갱신)
                AssetDatabase.CreateAsset(m, path);
                mf.sharedMesh = m; cut++;
            }
            var mc = mf.GetComponent<MeshCollider>();
            if (mc == null) mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            mf.gameObject.layer = layer;
        }
        var rb = station.GetComponent<Rigidbody>();
            if (rb == null) rb = station.AddComponent<Rigidbody>();
        rb.isKinematic = true; rb.useGravity = false;   // 역 도착 연출로 움직일 때 가볍게

        // ── 2. 객차: 벽·의자·봉 충돌 메시 (흔들림과 무관하게 Root 아래 고정)
        Directory.CreateDirectory(CarColDir);
        var oldCol = car.transform.Find("CarCollision");
        if (oldCol != null) Object.DestroyImmediate(oldCol.gameObject);
        var colGo = new GameObject("CarCollision");
        colGo.transform.SetParent(car.transform, false);
        colGo.layer = layer;
        var colMesh = BuildCarCollision(car.transform, out int tris);
        string colPath = CarColDir + "/CarCollision.asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(colPath) != null) AssetDatabase.DeleteAsset(colPath);
        AssetDatabase.CreateAsset(colMesh, colPath);
        colGo.AddComponent<MeshCollider>().sharedMesh = colMesh;

        // 문: 각 문 판에 박스 충돌체 (문과 같이 움직임)
        int doors = 0;
        foreach (var t in car.GetComponentsInChildren<Transform>())
        {
            if (!t.name.StartsWith("Door_")) continue;
            var f = t.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null) continue;
            var bc = t.GetComponent<BoxCollider>();
            if (bc == null) bc = t.gameObject.AddComponent<BoxCollider>();
            bc.center = f.sharedMesh.bounds.center; bc.size = f.sharedMesh.bounds.size;
            t.gameObject.layer = layer; doors++;
        }
        var floor = car.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "FloorCollider");
        if (floor != null) floor.gameObject.layer = layer;

        // ── 3. 몸 충돌 스크립트를 Camera Rig에 연결
        var rig = GameObject.Find("[BuildingBlock] Camera Rig");
        if (rig != null)
        {
            var blocker = rig.GetComponent<PlayerBodyBlocker>();
            if (blocker == null) blocker = rig.AddComponent<PlayerBodyBlocker>();
            blocker.blockLayers = 1 << layer;
            EditorUtility.SetDirty(blocker);
        }
        else Debug.LogWarning("[Subway Setup] [BuildingBlock] Camera Rig 를 못 찾음 — PlayerBodyBlocker 수동 추가 필요");

        AssetDatabase.SaveAssets();
        PrefabUtility.ApplyPrefabInstance(station, InteractionMode.UserAction);
        PrefabUtility.ApplyPrefabInstance(car, InteractionMode.UserAction);
        EditorSceneManager.MarkSceneDirty(car.scene);
        Debug.Log($"[Subway Setup] 6단계 완료: 승강장 메시 {cut}개 겹침 제거·{hidden}개 숨김, 객차 충돌 삼각형 {tris}개, 문 충돌체 {doors}개, 몸 충돌 연결. Ctrl+S로 저장할 것");
    }

    // 문 반대편 + 객차 지붕 아래에 있는 면 중에서, 객차 길이(zMin~zMax) 안쪽 부분만 정확히 잘라낸다.
    // 객차 길이 밖으로 이어지는 긴 펜스·선은 경계에서 잘려서 바깥 부분은 그대로 남는다.
    struct VR { public Vector3 p, w, n; public Vector4 t; public Vector2 u, u2; }
    static VR Lerp(VR a, VR b, float k) => new VR {
        p = Vector3.Lerp(a.p, b.p, k), w = Vector3.Lerp(a.w, b.w, k), n = Vector3.Lerp(a.n, b.n, k).normalized,
        t = Vector4.Lerp(a.t, b.t, k), u = Vector2.Lerp(a.u, b.u, k), u2 = Vector2.Lerp(a.u2, b.u2, k) };

    // keepBelow=true: z<=plane 쪽 보존 / false: z>=plane 쪽 보존
    static List<VR> ClipZ(List<VR> poly, float plane, bool keepBelow)
    {
        var o = new List<VR>();
        for (int i = 0; i < poly.Count; i++)
        {
            var a = poly[i]; var b = poly[(i + 1) % poly.Count];
            bool ina = keepBelow ? a.w.z <= plane : a.w.z >= plane;
            bool inb = keepBelow ? b.w.z <= plane : b.w.z >= plane;
            if (ina) o.Add(a);
            if (ina != inb) o.Add(Lerp(a, b, (plane - a.w.z) / (b.w.z - a.w.z)));
        }
        return o;
    }

    // 다각형을 축 평면으로 둘로 나눈다: lo = 값보다 작은 쪽, hi = 큰 쪽
    static void SplitAxis(List<VR> poly, int axis, float v, List<VR> lo, List<VR> hi)
    {
        for (int i = 0; i < poly.Count; i++)
        {
            var a = poly[i]; var b = poly[(i + 1) % poly.Count];
            float da = a.w[axis] - v, db = b.w[axis] - v;
            if (da <= 0) lo.Add(a); if (da >= 0) hi.Add(a);
            if ((da < 0 && db > 0) || (da > 0 && db < 0))
            {
                var c = Lerp(a, b, da / (da - db));
                lo.Add(c); hi.Add(c);
            }
        }
    }

    // 객차 부피 박스 안에 들어온 부분만 정확히 잘라내고, 박스 밖 부분은 남긴다
    static Mesh CutBox(Mesh src, Transform tr, Vector3 bmin, Vector3 bmax, out int removed)
    {
        var V = src.vertices; var N = src.normals; var T = src.tangents; var U = src.uv; var U2 = src.uv2;
        bool hN = N.Length == V.Length, hT = T.Length == V.Length, hU = U.Length == V.Length, hU2 = U2.Length == V.Length;
        var outV = new List<VR>(V.Length);
        for (int i = 0; i < V.Length; i++)
            outV.Add(new VR { p = V[i], w = tr.TransformPoint(V[i]), n = hN ? N[i] : Vector3.up,
                              t = hT ? T[i] : Vector4.zero, u = hU ? U[i] : Vector2.zero, u2 = hU2 ? U2[i] : Vector2.zero });
        var subs = new List<List<int>>();
        removed = 0;

        for (int s = 0; s < src.subMeshCount; s++)
        {
            var tri = src.GetTriangles(s); var keep = new List<int>(tri.Length);
            for (int i = 0; i < tri.Length; i += 3)
            {
                var a = outV[tri[i]]; var b = outV[tri[i + 1]]; var c = outV[tri[i + 2]];
                var tmin = Vector3.Min(a.w, Vector3.Min(b.w, c.w)); var tmax = Vector3.Max(a.w, Vector3.Max(b.w, c.w));
                bool overlap = tmax.x > bmin.x && tmin.x < bmax.x && tmax.y > bmin.y && tmin.y < bmax.y && tmax.z > bmin.z && tmin.z < bmax.z;
                if (!overlap) { keep.Add(tri[i]); keep.Add(tri[i + 1]); keep.Add(tri[i + 2]); continue; }
                removed++;

                // 6개 면으로 차례로 잘라 박스 밖 조각만 모은다
                var cur = new List<VR> { a, b, c };
                var pieces = new List<List<VR>>();
                for (int axis = 0; axis < 3 && cur.Count >= 3; axis++)
                {
                    var lo = new List<VR>(); var hi = new List<VR>();
                    SplitAxis(cur, axis, bmin[axis], lo, hi);
                    if (lo.Count >= 3) pieces.Add(lo);
                    cur = hi; if (cur.Count < 3) break;
                    lo = new List<VR>(); hi = new List<VR>();
                    SplitAxis(cur, axis, bmax[axis], lo, hi);
                    if (hi.Count >= 3) pieces.Add(hi);
                    cur = lo;
                }
                foreach (var part in pieces)
                {
                    int b0 = outV.Count; outV.AddRange(part);
                    for (int k = 1; k < part.Count - 1; k++) { keep.Add(b0); keep.Add(b0 + k); keep.Add(b0 + k + 1); }
                }
            }
            subs.Add(keep);
        }

        var m = new Mesh { name = src.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.SetVertices(outV.Select(v => v.p).ToList());
        if (hN) m.SetNormals(outV.Select(v => v.n).ToList());
        if (hT) m.SetTangents(outV.Select(v => v.t).ToList());
        if (hU) m.SetUVs(0, outV.Select(v => v.u).ToList());
        if (hU2) m.SetUVs(1, outV.Select(v => v.u2).ToList());
        m.subMeshCount = subs.Count;
        for (int s = 0; s < subs.Count; s++) m.SetTriangles(subs[s], s);
        m.RecalculateBounds();
        return m;
    }

    static int CountTris(Mesh m)
    {
        int n = 0;
        for (int i = 0; i < m.subMeshCount; i++) n += (int)m.GetIndexCount(i);
        return n / 3;
    }

    static Mesh BuildCarCollision(Transform carRoot, out int triCount)
    {
        var vs = new List<Vector3>(); var ts = new List<int>();
        foreach (var r in carRoot.GetComponentsInChildren<MeshRenderer>())
        {
            if (r.name.StartsWith("Door_")) continue;
            if (!r.name.StartsWith("Interior")) continue;
            var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
            var mesh = mf.sharedMesh; var mats = r.sharedMaterials;
            var v = mesh.vertices;
            int baseIdx = vs.Count;
            foreach (var p in v) vs.Add(carRoot.InverseTransformPoint(r.transform.TransformPoint(p)));
            for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
            {
                string n = mats[s] ? mats[s].name.ToLower() : "";
                if (CarExclude.Any(e => n.Contains(e))) continue;
                foreach (var i in mesh.GetTriangles(s)) ts.Add(baseIdx + i);
            }
        }
        var col = new Mesh { name = "CarCollision", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        col.SetVertices(vs); col.SetTriangles(ts, 0); col.RecalculateBounds();
        triCount = ts.Count / 3;
        return col;
    }

    static int EnsureLayer(string name)
    {
        int existing = LayerMask.NameToLayer(name);
        if (existing >= 0) return existing;
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tm.FindProperty("layers");
        for (int i = 8; i < 32; i++)
        {
            var p = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(p.stringValue)) { p.stringValue = name; tm.ApplyModifiedProperties(); return i; }
        }
        return -1;
    }

    static string Safe(string s) => string.Join("_", s.Split(Path.GetInvalidFileNameChars())).Replace(' ', '_');
}
