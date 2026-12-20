using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 47단계 (11/29): 씬 4 코골이 — 코골이 아저씨 + 가방 모브 + 고개 모브 가져오기·배치, SnoreVillain, 씬 4(영등포구청→문래) 추가
///  · 자리: -X쪽 의자(과자 씬 맞은편 줄) 가방 z=2.35 · 코골이 2.85 · 고개 3.35 / 플레이어 씬 4 자리: +X z=3.30 (책 모브 옆)
///  · 다시 누르면 세 사람을 다시 만들고 씬 4도 다시 설정
public static class Subway1129SnoreSetup
{
    public const float Side = -1f, BagZ = 2.35f, SnoreZ = 2.85f, NeckZ = 3.35f, PlayerSide = 1f, PlayerZ = 3.30f;
    const string A = "Assets/_Project/AudioSFX/";
    static AudioClip Clip(string rel) => AssetDatabase.LoadAssetAtPath<AudioClip>(A + rel);

    // 12/01: 메뉴에서 뺌 — 49번(새 배치)을 쓰세요 (다시 누르면 옛 자리로 돌아가서)
    public static void Run()
    {
        var carGo = GameObject.Find("SubwayCar_Root"); if (carGo == null) { Debug.LogError("[Subway Setup] SubwayCar_Root 필요"); return; }
        var car = carGo.transform; var pivot = car.Find("SwayPivot") ?? car;
        var log = new List<string>();
        foreach (var n in new[] { "Snore_Noise", "Snore_Mob1_Bag", "Snore_Mob2_Neck" }) log.Add(SubwayNpcKit.ImportCharacter(SubwayNpcKit.Get(n)));
        AssetDatabase.SaveAssets();
        foreach (var n in new[] { "NPC_Snore_Noise", "NPC_Snore_Mob1_Bag", "NPC_Snore_Mob2_Neck" }) { var t = pivot.Find(n); while (t != null) { Undo.DestroyObjectImmediate(t.gameObject); t = pivot.Find(n); } }
        var snoreGo = SubwaySnackSetup.PlaceSeated(car, pivot, "Snore_Noise", "NPC_Snore_Noise", Side, SnoreZ, log);
        var bagGo = SubwaySnackSetup.PlaceSeated(car, pivot, "Snore_Mob1_Bag", "NPC_Snore_Mob1_Bag", Side, BagZ, log);
        var neckGo = SubwaySnackSetup.PlaceSeated(car, pivot, "Snore_Mob2_Neck", "NPC_Snore_Mob2_Neck", Side, NeckZ, log);
        if (snoreGo == null || bagGo == null || neckGo == null) { Debug.LogError("[Subway Setup] 47 실패 —\n  " + string.Join("\n  ", log)); return; }
        foreach (var g in new[] { snoreGo, bagGo, neckGo }) if (g.GetComponent<SeatSnap>() == null) g.AddComponent<SeatSnap>();   // 의자에 딱 붙게 (할아버지와 같은 방식)
        foreach (var g in new[] { snoreGo, bagGo, neckGo }) log.Add(FixUnweighted(g));   // 11/29: 뼈 가중치가 없는 정점(FBX 경고) → 가까운 몸과 같이 움직이게

        var sigh = Clip("Mob/Mob_Sigh.wav");
        var rs = snoreGo.GetComponent<NpcReactor>(); var rb = bagGo.GetComponent<NpcReactor>(); var rn = neckGo.GetComponent<NpcReactor>();
        if (rs != null) { rs.voicePitch = 0.85f; rs.startState = "Snore"; rs.faceForward = false; rs.lookWeight = 0f; }
        if (rb != null)   // 가방 모브(남): 가끔 코골이 아저씨의 벌린 다리를 흘겨보고 한숨
        {
            rb.voicePitch = 0.9f; rb.startState = "Annoyed"; rb.faceForward = true; rb.forwardWeight = 0.8f; rb.lookWeight = 0.85f; rb.maxLookAngle = 75f;
            rb.idleGlance = Find(snoreGo.transform, "shin.L", "shin.R") ?? snoreGo.transform; rb.glanceInterval = new Vector2(6f, 10f); rb.glanceSeconds = 2f;
            rb.glanceSigh = sigh; rb.glanceSighChance = 0.6f;
        }
        if (rn != null)   // 고개 모브(여): 코골이 아저씨 머리 쪽을 자주 흘겨보고 한숨
        {
            rn.voicePitch = 1.08f; rn.startState = "Annoyed"; rn.faceForward = true; rn.forwardWeight = 0.8f; rn.lookWeight = 0.85f; rn.maxLookAngle = 75f;
            rn.idleGlance = rs != null && rs.Head != null ? rs.Head : Find(snoreGo.transform, "spine.006") ?? snoreGo.transform; rn.glanceInterval = new Vector2(5f, 8f); rn.glanceSeconds = 2f;
            rn.glanceSigh = sigh; rn.glanceSighChance = 0.7f;
        }
        var sv = snoreGo.GetComponent<SnoreVillain>(); if (sv == null) sv = snoreGo.AddComponent<SnoreVillain>();
        sv.snorer = rs; sv.mobBag = rb; sv.mobNeck = rn;
        sv.snoreLoop = Clip("Snore/Snore_Loop.wav"); sv.clothClip = Clip("Snore/Snore_Cloth.wav"); sv.coughClip = Clip("Snore/Snore_Cough.wav");
        sv.creakClips = new[] { Clip("Snore/Seat_Creak_1.wav"), Clip("Snore/Seat_Creak_2.wav"), Clip("Snore/Seat_Creak_3.wav") }.Where(c => c != null).ToArray();
        sv.laughMale = Clip("Mob/Mob_Laugh_Male.wav"); sv.laughFemale = Clip("Mob/Mob_Laugh_Female.wav");
        log.Add($"SnoreVillain: 코골이 {(sv.snoreLoop != null ? "OK" : "⚠")} · 웃음 {(sv.laughMale != null && sv.laughFemale != null ? "OK" : "⚠ 웃음 파일 이름 확인")}");

        // 씬 4 좌석
        var seatRoot = car.Find("SceneSeats");
        var seat = seatRoot != null ? seatRoot.Find("Seat_4_Snore") : null;
        if (seatRoot != null && seat == null) { seat = new GameObject("Seat_4_Snore").transform; seat.SetParent(seatRoot, false); Undo.RegisterCreatedObjectUndo(seat.gameObject, "seat4"); }
        if (seat != null)
        {
            var s = SubwaySeatFinder.Find(car, PlayerSide, PlayerZ);
            Undo.RecordObject(seat, "seat4");
            seat.position = car.TransformPoint(new Vector3(s.local.x, 0f, PlayerZ)); seat.rotation = car.rotation * Quaternion.LookRotation(new Vector3(s.faceSign, 0f, 0f));
            log.Add($"Seat_4_Snore: +X z={PlayerZ} {(s.found ? "의자 찾음" : "⚠ 의자 못 찾음(기본 위치)")}");
        }
        // 씬 4 등록
        var sc = Object.FindFirstObjectByType<SubwayScenes>();
        if (sc != null && sc.scenes.Count >= 3)
        {
            Undo.RecordObject(sc, "scene4");
            var def = new SubwayScenes.SceneDef
            {
                title = "#4  코골이",
                mission = "맞은편 아저씨가 고개를 뒤로 젖힌 채 코를 골며\n다리를 쩍 벌리고 자고 있다.\n\n젖혀진 고개를 손으로 받쳐 세우고\n벌어진 무릎을 안쪽으로 모아 주자.",   // 11/30 문구 확정 예정
                seat = seat, seated = true, fromStation = 3, puzzle = sv,
                muteWhenInactive = new[] { snoreGo.transform, bagGo.transform, neckGo.transform },
                reactionSeconds = 4f, endHoldSeconds = 3f, maxSeconds = 90f
            };
            if (sc.scenes.Count >= 4) sc.scenes[3] = def; else sc.scenes.Add(def);
            EditorUtility.SetDirty(sc);
            log.Add("씬 4(영등포구청 → 문래) 등록 — 씬 3 끝에 카메라 플래시가 자동으로 들어감");
        }
        else log.Add("⚠ SubwayScenes 없음 — 메뉴 33 먼저");
        // 문래 짧은 도착 방송
        var j = Object.FindFirstObjectByType<SubwayJourney>();
        if (j != null)
            foreach (var st in j.stations)
                if (st.arrivalAnnouncement != null && st.arrivalAnnouncementShort == null)
                {
                    var sh = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GetAssetPath(st.arrivalAnnouncement).Replace("_Arrive.", "_ArriveShort."));
                    if (sh != null) { Undo.RecordObject(j, "short"); st.arrivalAnnouncementShort = sh; EditorUtility.SetDirty(j); log.Add("짧은 도착 방송 연결: " + sh.name); }
                }
        EditorSceneManager.MarkSceneDirty(car.gameObject.scene);
        Selection.activeGameObject = snoreGo;
        Debug.Log("[Subway Setup] 47 완료 —\n  " + string.Join("\n  ", log) + "\nPlay → 4 키로 씬 4. 테스트: N 키 = 바로 해결. Ctrl+S");
    }
    // 11/29: FBX 가져올 때 '뼈 가중치 없는 정점 → 0번 뼈에 붙임' 경고가 난 정점들은 몸과 따로 놀 수 있음
    //  → 0번 뼈 하나에만 100% 붙은 정점 중, 0번 뼈를 쓰는 정점이 그것들뿐이면(=원래 가중치가 없던 정점) 가장 가까운 정상 정점의 가중치로 바꿈
    public static string FixUnweighted(GameObject npc)
    {
        var smrs = npc.GetComponentsInChildren<SkinnedMeshRenderer>(true); int total = 0, meshes = 0;
        foreach (var smr in smrs)
        {
            var src = smr.sharedMesh; if (src == null) continue;
            string path = AssetDatabase.GetAssetPath(src);
            var mi = AssetImporter.GetAtPath(path) as ModelImporter; bool restore = false;
            if (!src.isReadable && mi != null) { mi.isReadable = true; mi.SaveAndReimport(); restore = true; src = smr.sharedMesh; }
            var mesh = Object.Instantiate(src); mesh.name = src.name + "_WeightFix";
            if (restore) { mi.isReadable = false; mi.SaveAndReimport(); }
            var v = mesh.vertices; var bw = mesh.boneWeights; if (bw == null || bw.Length != v.Length) continue;
            var bad = new bool[v.Length]; int nb = 0;
            for (int i = 0; i < v.Length; i++) if (bw[i].boneIndex0 == 0 && bw[i].weight0 > 0.999f) { bad[i] = true; nb++; }
            // 0번 뼈를 정상적으로(다른 뼈와 섞여) 쓰는 정점이 많으면 0번 뼈가 실제 몸 뼈 → 건드리지 않음
            int mixed = 0; for (int i = 0; i < v.Length; i++) if (!bad[i] && (bw[i].boneIndex0 == 0 || bw[i].boneIndex1 == 0 && bw[i].weight1 > 0f)) mixed++;
            if (nb == 0 || mixed > nb) { Object.DestroyImmediate(mesh); continue; }
            for (int i = 0; i < v.Length; i++)
            {
                if (!bad[i]) continue;
                int best = -1; float bd = float.MaxValue;
                for (int j = 0; j < v.Length; j++) { if (bad[j]) continue; float d = (v[j] - v[i]).sqrMagnitude; if (d < bd) { bd = d; best = j; } }
                if (best >= 0) bw[i] = bw[best];
            }
            mesh.boneWeights = bw;
            string dir = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            string outPath = $"{dir}/{npc.name}_{smr.name}_WeightFix.asset".Replace(" ", "_");
            if (AssetDatabase.LoadAssetAtPath<Mesh>(outPath) != null) AssetDatabase.DeleteAsset(outPath);
            AssetDatabase.CreateAsset(mesh, outPath);
            smr.sharedMesh = mesh; total += nb; meshes++;
        }
        return $"{npc.name}: 가중치 없던 정점 {total}개를 가까운 몸에 붙임 (메시 {meshes}개)";
    }

    static Transform Find(Transform root, params string[] names)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) foreach (var n in names) if (t.name == n) return t;
        return null;
    }
}
