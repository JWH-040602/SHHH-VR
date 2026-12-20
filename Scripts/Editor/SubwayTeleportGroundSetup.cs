using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 19단계 (10/27): 퀘스트에서 텔레포트하면 바닥 밑으로 떨어지는 문제.
/// 원인(추정): 텔레포트 착지면이 따로 지정돼 있지 않고, 객차 바닥 충돌체가 흔들림(SwayPivot)과 함께 1~2cm씩 위아래로 움직여
///            착지 순간 발이 바닥 속에 살짝 묻힘 → 몸통 충돌 계산이 그 바닥을 무시하고 아래로 떨어짐.
/// 해결: ① 흔들리지 않는 두꺼운 '텔레포트 바닥'(객차·승강장)을 따로 만들고 텔레포트 대상(TeleportInteractable)으로 지정
///       ② 흔들리는 기존 바닥 충돌체는 Environment 레이어로 옮겨 플레이어 몸이 밟지 않게 (떨어지는 물건은 계속 받아 줌)
public static class SubwayTeleportGroundSetup
{
    const int EnvironmentLayer = 8;
    const float Thick = 0.5f;

    [MenuItem("Tools/Subway Setup/19. 텔레포트 바닥 만들기 (객차·승강장)")]
    public static void Run()
    {
        var car = GameObject.Find("SubwayCar_Root");
        if (car == null) { Debug.LogError("[Subway Setup] SubwayCar_Root 필요"); return; }
        var swayFloor = car.GetComponentsInChildren<BoxCollider>(true).FirstOrDefault(b => b.name == "FloorCollider");
        if (swayFloor == null) { Debug.LogError("[Subway Setup] FloorCollider(객차 바닥 충돌체)를 못 찾음"); return; }

        // ── ① 객차 텔레포트 바닥 (SubwayCar_Root 바로 아래 = 흔들리지 않음)
        Remove(car.transform, "TeleportGround_Car");
        Vector3 topWorld = swayFloor.transform.TransformPoint(swayFloor.center + Vector3.up * swayFloor.size.y * 0.5f);
        var carGround = MakeGround("TeleportGround_Car", car.transform, car.transform.InverseTransformPoint(topWorld),
                                   new Vector3(swayFloor.size.x - 0.1f, Thick, swayFloor.size.z - 0.1f));
        Undo.RecordObject(swayFloor.gameObject, "sway floor layer");
        swayFloor.gameObject.layer = EnvironmentLayer;
        float floorY = topWorld.y;

        // ── ② 승강장 텔레포트 바닥 (StationRoot 아래 = 역과 함께 움직임)
        var station = GameObject.Find("StationRoot");
        string stationMsg = "StationRoot 없음 — 승강장 바닥은 건너뜀";
        if (station != null)
        {
            Remove(station.transform, "TeleportGround_Platform");
            Physics.SyncTransforms();
            var b = new Bounds(station.transform.position, Vector3.zero);
            foreach (var r in station.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);

            // 위에서 아래로 촘촘히 쏴서 '객차 바닥 높이 ±0.35m의 위쪽을 향한 면'만 모음 (선로·천장 제외)
            var pts = new List<Vector3>();
            for (float x = b.min.x; x <= b.max.x; x += 0.25f)
            for (float z = b.min.z; z <= b.max.z; z += 0.25f)
            {
                var hits = Physics.RaycastAll(new Vector3(x, floorY + 1.0f, z), Vector3.down, 1.6f, ~0, QueryTriggerInteraction.Ignore);
                foreach (var h in hits.OrderBy(h => h.distance))
                {
                    if (!h.collider.transform.IsChildOf(station.transform)) continue;
                    if (h.normal.y < 0.9f || Mathf.Abs(h.point.y - floorY) > 0.35f) continue;
                    var local = car.transform.InverseTransformPoint(h.point);
                    if (Mathf.Abs(local.x) < swayFloor.size.x * 0.5f + 0.05f) break;   // 객차 안쪽은 제외
                    pts.Add(h.point); break;
                }
            }
            // 문 쪽(점이 더 많은 쪽)만 사용 — 반대편 선로 위에 바닥이 생기지 않게
            var right = pts.Where(p => car.transform.InverseTransformPoint(p).x > 0).ToList();
            var left = pts.Where(p => car.transform.InverseTransformPoint(p).x <= 0).ToList();
            var side = right.Count >= left.Count ? right : left;
            if (side.Count < 20) stationMsg = $"승강장 바닥 면을 충분히 못 찾음({side.Count}점) — 승강장 바닥은 건너뜀";
            else
            {
                var ls = side.Select(p => station.transform.InverseTransformPoint(p)).ToList();
                var ys = ls.Select(p => p.y).OrderBy(v => v).ToList();
                float y = ys[ys.Count / 2];
                var mn = new Vector3(ls.Min(p => p.x), y, ls.Min(p => p.z));
                var mx = new Vector3(ls.Max(p => p.x), y, ls.Max(p => p.z));
                var lossy = station.transform.lossyScale;
                var size = new Vector3(Mathf.Abs((mx.x - mn.x) * lossy.x) - 0.1f, Thick, Mathf.Abs((mx.z - mn.z) * lossy.z) - 0.1f);
                var g = MakeGround("TeleportGround_Platform", station.transform, (mn + mx) * 0.5f, size, lossy);
                stationMsg = $"승강장 바닥 {size.x:F1}×{size.z:F1}m (높이 차 {(g.transform.position.y - floorY) * 100f:F0}cm, 찾은 점 {side.Count})";
            }
        }

        EditorSceneManager.MarkSceneDirty(car.scene);
        Debug.Log($"[Subway Setup] 19 완료 — 객차 텔레포트 바닥 {carGround.GetComponent<BoxCollider>().size.x:F1}×{carGround.GetComponent<BoxCollider>().size.z:F1}m, {stationMsg}. 흔들리는 바닥(FloorCollider)은 Environment 레이어로 이동. Ctrl+S");
    }

    static void Remove(Transform parent, string name)
    {
        var t = parent.Find(name);
        if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
    }

    // 윗면이 topLocal에 오도록 두께 Thick짜리 상자를 만들고 텔레포트 대상으로 지정
    static GameObject MakeGround(string name, Transform parent, Vector3 topLocal, Vector3 sizeWorld, Vector3? parentScale = null)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = topLocal;
        go.transform.localRotation = Quaternion.identity;
        var s = parentScale ?? parent.lossyScale;
        go.transform.localScale = new Vector3(1f / Mathf.Max(1e-4f, Mathf.Abs(s.x)), 1f / Mathf.Max(1e-4f, Mathf.Abs(s.y)), 1f / Mathf.Max(1e-4f, Mathf.Abs(s.z)));
        go.layer = 0;   // Default — 플레이어 몸·시뮬레이터·텔레포트 모두 이 레이어를 밟음
        var box = go.AddComponent<BoxCollider>();
        box.size = sizeWorld;
        box.center = new Vector3(0f, -sizeWorld.y * 0.5f, 0f);

        // Meta Interaction SDK 텔레포트 대상 (패키지 버전 차이에 안전하도록 이름으로 찾음)
        var surfT = FindType("Oculus.Interaction.Surfaces.ColliderSurface");
        var teleT = FindType("Oculus.Interaction.Locomotion.TeleportInteractable");
        if (surfT != null && teleT != null)
        {
            var surf = go.AddComponent(surfT);
            var so = new SerializedObject(surf); so.FindProperty("_collider").objectReferenceValue = box; so.ApplyModifiedPropertiesWithoutUndo();
            var tele = go.AddComponent(teleT);
            var st = new SerializedObject(tele); st.FindProperty("_surface").objectReferenceValue = surf; st.ApplyModifiedPropertiesWithoutUndo();
        }
        else Debug.LogWarning("[Subway Setup] 19 — Interaction SDK 텔레포트 컴포넌트를 못 찾음(바닥 충돌체만 생성)");
        return go;
    }

    static Type FindType(string full) =>
        AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
}
