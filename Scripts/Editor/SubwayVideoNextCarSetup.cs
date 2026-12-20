using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Video;

/// <summary>
/// 13단계 (10/25): 새 창밖 영상(10/21 촬영, 2호선 당산·한강 철교 구간) 구간 연결 + 객차 사이 연결문 창에 옆 칸 이미지.
///  ① 역마다 창밖 영상 구간 지정 — 역에 서 있는 장면(승강장·사람)은 빼고 달리는 장면만
///     합정행: 183~232초(터널) / 당산행: 124~173초(지상·한강 철교) / 영등포구청행: 174~232초(지상→터널 진입) / 문래행: 183~232초(터널)
///  ② 영상 재생 속도를 열차 속도에 연동 (SubwayJourney.syncVideoToTrain), 비율 유지(양옆 자름)
///  ③ 앞뒤 연결문 유리(Glass / Windows Glass II) 바로 바깥에 옆 칸 렌더 이미지 판 (NextCar_Front/Back)
/// 다시 실행해도 됨 (NextCar 판은 지우고 새로 만듦). 실행 후 Ctrl+S.
/// </summary>
public static class SubwayVideoNextCarSetup
{
    const string TexDir = "Assets/_Project/Models/Environments/SubwayCar/Textures/";
    const string MatDir = "Assets/_Project/Models/Environments/SubwayCar/Materials/";

    static readonly Dictionary<string, Vector2[]> Ranges = new Dictionary<string, Vector2[]>
    {
        { "합정",       new[] { new Vector2(183f, 232f) } },
        { "당산",       new[] { new Vector2(124f, 173f) } },
        { "영등포구청", new[] { new Vector2(174f, 232f) } },
        { "문래",       new[] { new Vector2(183f, 232f) } },
    };

    [MenuItem("Tools/Subway Setup/13. 창밖 영상 구간·속도 연동 + 연결문 옆 칸 이미지")]
    public static void Run()
    {
        var journey = Object.FindFirstObjectByType<SubwayJourney>();
        var car = GameObject.Find("SubwayCar_Root");
        if (journey == null || car == null) { Debug.LogError("[Subway Setup] SubwayJourney / SubwayCar_Root 필요"); return; }

        // ① ② 영상
        Undo.RecordObject(journey, "Video ranges");
        int set = 0;
        foreach (var s in journey.stations)
            if (s != null && Ranges.TryGetValue(s.name, out var r)) { s.videoRanges = r.ToList(); set++; }
        journey.syncVideoToTrain = true;
        journey.videoSpeedRange = new Vector2(0.7f, 1.35f);
        journey.videoAspect = VideoAspectRatio.FitVertically;
        journey.videoLoopStart = 0f; journey.videoLoopEnd = 0f;
        EditorUtility.SetDirty(journey);
        foreach (var vp in Object.FindObjectsByType<VideoPlayer>(FindObjectsSortMode.None))
            if (vp.name.StartsWith("Video_Window")) { Undo.RecordObject(vp, "Video aspect"); vp.aspectRatio = VideoAspectRatio.FitVertically; vp.skipOnDrop = true; EditorUtility.SetDirty(vp); }

        // ③ 연결문 옆 칸 이미지
        var pivot = car.transform.Find("SwayPivot") ?? car.transform;
        var old = pivot.Find("NextCarViews");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        var root = new GameObject("NextCarViews");
        Undo.RegisterCreatedObjectUndo(root, "NextCarViews");
        root.transform.SetParent(pivot, false);

        var interior = car.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name == "Interior_of_NYC_Subway");
        int made = 0;
        if (interior == null) Debug.LogWarning("[Subway Setup] Interior_of_NYC_Subway 렌더러를 못 찾음 — 연결문 이미지 생략");
        else
        {
            var mesh = interior.GetComponent<MeshFilter>().sharedMesh;
            var mats = interior.sharedMaterials;
            Vector3 fwd = journey.travelDirection.normalized;
            Vector3 carCenter = interior.bounds.center;
            for (int i = 0; i < mats.Length && i < mesh.subMeshCount; i++)
            {
                if (mats[i] == null || (mats[i].name != "Glass" && mats[i].name != "Windows Glass II")) continue;
                var lb = mesh.GetSubMesh(i).bounds;
                var wb = new Bounds(interior.transform.TransformPoint(lb.center), Vector3.zero);
                for (int c = 0; c < 8; c++)
                    wb.Encapsulate(interior.transform.TransformPoint(lb.center + Vector3.Scale(lb.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1))));
                bool front = Vector3.Dot(wb.center - carCenter, fwd) > 0f;
                Vector3 outward = front ? fwd : -fwd;
                string tag = front ? "Front" : "Back";
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + $"NextCar_{tag}.png");
                if (tex == null) { Debug.LogWarning($"[Subway Setup] NextCar_{tag}.png 없음"); continue; }

                var mat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + $"NextCar_{tag}.mat");
                if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(mat, MatDir + $"NextCar_{tag}.mat"); }
                mat.SetTexture("_BaseMap", tex);
                mat.SetColor("_BaseColor", new Color(0.85f, 0.85f, 0.85f, 1f));   // 객차 안보다 살짝 어둡게 (어두우면 올리기)
                EditorUtility.SetDirty(mat);

                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = $"NextCar_{tag}";
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.transform.SetParent(root.transform, true);
                q.transform.position = wb.center + outward * 0.03f;                // 유리 바로 바깥 3cm
                q.transform.rotation = Quaternion.LookRotation(outward, Vector3.up); // 앞면이 객차 안쪽을 향함
                float w = Mathf.Abs(Vector3.Dot(wb.size, Vector3.Cross(Vector3.up, outward).normalized));
                q.transform.localScale = new Vector3(Mathf.Max(0.05f, w) * 1.02f, wb.size.y * 1.02f, 1f);
                var mr = q.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                made++;
                Debug.Log($"[Subway Setup] 연결문 {tag}: 유리 크기 {w:0.00}×{wb.size.y:0.00}m (비율 {w / wb.size.y:0.00}), 위치 {wb.center}");
            }
        }

        EditorSceneManager.MarkSceneDirty(car.scene);
        Debug.Log($"[Subway Setup] 13 완료 — 영상 구간 {set}개 역, 연결문 이미지 {made}장. Ctrl+S 저장 후 Play");
    }
}
