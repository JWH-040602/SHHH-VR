using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 10단계: 서울 2호선식 손잡이(회색 끈 + 삼각 손잡이)를 좌석 위 가로봉(높이 약 1.89m)에 매단다.
/// 모델 분석 기준(Unity 좌표, 객차 기준):
///   가로봉  x = +0.724(문 쪽 +X 줄) / -0.866(반대 줄), 중심 높이 1.885
///   좌석    z = -3.04 ~ -0.96 , +0.96 ~ +3.04   (문: z = 0, ±4.05 / 폭 ±0.63)
///   피해야 할 봉: 좌석 끝 칸막이(±0.96~1.07, ±2.94~3.11), 바닥 기둥(±2.0), 천장 연결봉(±1.65~1.70, ±2.16~2.35)
/// 위치를 바꾸려면 아래 Zs 배열만 고치고 메뉴를 다시 실행 (기존 Handles는 지우고 새로 만듦).
/// 조원 손잡이 모델로 바꿀 때: Handle_xx 아래 Strap/Grip 대신 모델을 넣으면 됨 (Handle_xx 위치 = 봉에 걸린 점).
/// </summary>
public static class SubwayHandleSetup
{
    static readonly float[] RowX = { 0.724f, -0.866f };
    const float BarY = 1.885f, BarRadius = 0.015f;
    // 좌석 한 칸(7인석)당 6개. 기둥·칸막이·연결봉을 피한 위치
    static readonly float[] Zs = { -2.82f, -2.52f, -2.10f, -1.85f, -1.52f, -1.22f,
                                    1.22f,  1.52f,  1.85f,  2.10f,  2.52f,  2.82f };
    const float StrapLen = 0.14f, StrapWidth = 0.026f;
    const float GripWidth = 0.13f, GripHeight = 0.115f, GripCorner = 0.022f, GripTube = 0.0095f;
    const string Dir = "Assets/_Project/Models/Environments/SubwayCar/Handles";

    [MenuItem("Tools/Subway Setup/10. 손잡이 생성 (좌석 위 가로봉)")]
    public static void Run()
    {
        var car = GameObject.Find("SubwayCar_Root");
        var pivot = car != null ? car.transform.Find("SwayPivot") : null;
        if (pivot == null) { Debug.LogError("[Subway Setup] SubwayCar_Root/SwayPivot 없음"); return; }
        if (!AssetDatabase.IsValidFolder(Dir)) System.IO.Directory.CreateDirectory(Dir);

        // 이전 버전(고리형) 에셋 정리
        AssetDatabase.DeleteAsset(Dir + "/HandleRing.asset");
        AssetDatabase.DeleteAsset(Dir + "/Handle_Ring.mat");

        var grip = BuildGripMesh();
        var strapMat = GetMat("Handle_Strap", new Color(0.42f, 0.43f, 0.45f), 0.25f);
        var gripMat = GetMat("Handle_Grip", new Color(0.86f, 0.87f, 0.88f), 0.55f);
        var clampMat = GetMat("Handle_Clamp", new Color(0.30f, 0.31f, 0.33f), 0.4f);

        var old = pivot.Find("Handles");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var root = new GameObject("Handles");
        root.transform.SetParent(pivot, false);

        int n = 0;
        foreach (float x in RowX)
            foreach (float z in Zs)
            {
                n++;
                // 봉을 감싸는 고정 클립 (흔들리지 않음)
                var clamp = MakeBox($"HandleClamp_{n:00}", root.transform, new Vector3(x, BarY, z),
                                    new Vector3(StrapWidth + 0.008f, BarRadius * 2f + 0.012f, 0.02f), clampMat);

                // 흔들리는 부분 (회전 중심 = 봉 중심)
                var h = new GameObject($"Handle_{n:00}");
                h.transform.SetParent(root.transform, false);
                h.transform.localPosition = new Vector3(x, BarY, z);

                MakeBox("Strap", h.transform, new Vector3(0f, -StrapLen * 0.5f, 0f),
                        new Vector3(StrapWidth, StrapLen, 0.005f), strapMat);

                var g = new GameObject("Grip");
                g.transform.SetParent(h.transform, false);
                g.transform.localPosition = new Vector3(0f, -StrapLen + 0.008f, 0f);
                g.AddComponent<MeshFilter>().sharedMesh = grip;
                g.AddComponent<MeshRenderer>().sharedMaterial = gripMat;
            }

        root.AddComponent<SubwayHandles>();
        if (PrefabUtility.IsPartOfPrefabInstance(car))
            PrefabUtility.ApplyPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(car), InteractionMode.UserAction);
        EditorSceneManager.MarkSceneDirty(car.scene);
        Selection.activeGameObject = root;
        Debug.Log($"[Subway Setup] 10단계 완료: 손잡이 {n}개 생성 (줄당 {Zs.Length}개). Ctrl+S로 저장할 것");
    }

    static GameObject MakeBox(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
    {
        var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(b.GetComponent<Collider>());
        b.name = name;
        b.transform.SetParent(parent, false);
        b.transform.localPosition = pos;
        b.transform.localScale = size;
        b.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return b;
    }

    /// <summary>둥근 삼각형 손잡이 (꼭짓점이 위, 원점 = 꼭짓점). 면이 열차 진행 방향을 향함 (XY 평면)</summary>
    static Mesh BuildGripMesh()
    {
        string path = Dir + "/HandleGrip.asset";
        AssetDatabase.DeleteAsset(path);   // 덮어쓰기 대신 새로 생성 (캐시 문제 방지)

        var corners = new[] { new Vector2(0f, -GripCorner * 0.6f), new Vector2(GripWidth * 0.5f, -GripHeight), new Vector2(-GripWidth * 0.5f, -GripHeight) };
        var pathPts = new List<Vector2>();
        for (int c = 0; c < 3; c++)
        {
            Vector2 P = corners[c], A = corners[(c + 2) % 3], B = corners[(c + 1) % 3];
            Vector2 d1 = (A - P).normalized, d2 = (B - P).normalized;
            float half = Vector2.Angle(d1, d2) * 0.5f * Mathf.Deg2Rad;
            float t = GripCorner / Mathf.Tan(half);
            Vector2 C = P + (d1 + d2).normalized * (GripCorner / Mathf.Sin(half));
            Vector2 T1 = P + d1 * t, T2 = P + d2 * t;
            float a1 = Mathf.Atan2(T1.y - C.y, T1.x - C.x), a2 = Mathf.Atan2(T2.y - C.y, T2.x - C.x);
            float da = Mathf.DeltaAngle(a1 * Mathf.Rad2Deg, a2 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            const int arcSeg = 8;
            for (int i = 0; i <= arcSeg; i++)
            {
                float a = a1 + da * i / arcSeg;
                pathPts.Add(C + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * GripCorner);
            }
        }
        // 위쪽 꼭짓점이 원점에 오도록 이동
        float top = float.MinValue; foreach (var p in pathPts) top = Mathf.Max(top, p.y);
        for (int i = 0; i < pathPts.Count; i++) pathPts[i] -= new Vector2(0f, top - GripTube);

        int seg = pathPts.Count, tube = 10;
        var vs = new List<Vector3>(); var ns = new List<Vector3>(); var ts = new List<int>();
        for (int i = 0; i < seg; i++)
        {
            Vector2 prev = pathPts[(i - 1 + seg) % seg], next = pathPts[(i + 1) % seg];
            Vector2 tan = (next - prev).normalized;
            var nIn = new Vector3(tan.y, -tan.x, 0f);
            var c = new Vector3(pathPts[i].x, pathPts[i].y, 0f);
            for (int j = 0; j < tube; j++)
            {
                float b = j * Mathf.PI * 2f / tube;
                var nrm = nIn * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                vs.Add(c + nrm * GripTube); ns.Add(nrm);
            }
        }
        for (int i = 0; i < seg; i++)
            for (int j = 0; j < tube; j++)
            {
                int i2 = (i + 1) % seg, j2 = (j + 1) % tube;
                int a0 = i * tube + j, a1 = i * tube + j2, b0 = i2 * tube + j, b1 = i2 * tube + j2;
                ts.AddRange(new[] { a0, a1, b0, a1, b1, b0 });
            }
        var m = new Mesh { name = "HandleGrip" };
        m.SetVertices(vs); m.SetNormals(ns); m.SetTriangles(ts, 0); m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material GetMat(string name, Color c, float smooth)
    {
        string path = $"{Dir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Cull", 0f);   // 양면 (와인딩 방향과 무관하게 보이도록)
        EditorUtility.SetDirty(m);
        return m;
    }
}
