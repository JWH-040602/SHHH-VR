using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 33단계 (11/21): 씬(장면) 단위 진행 설치 — SubwayScenes + 씬별 좌석 + 미션 문구 + 한글 글꼴
///  씬 1 과자(홍대입구→합정) · 씬 2 잡상인(합정→당산) · 씬 3 휴대폰(당산→영등포구청)
///  좌석·문구·제한 시간은 설치 뒤 SubwayScenes 인스펙터에서 바로 고쳐도 됨 (메뉴를 다시 누르면 아래 기본값으로 덮어씀)
public static class SubwayScenesSetup
{
    // 씬별 좌석: (쪽 -1 = -X / +1 = +X, 객차 기준 z)
    static readonly (string name, float side, float z)[] Seats =
    {
        ("Seat_1_Snack", -1f, 1.45f),    // 과자 학생(+X z=2.24) 맞은편 — 기존 시작 자리(메뉴 22)
        ("Seat_2_Seller", -1f, -1.82f),   // 11/21 2차: -1.70은 스피커 아저씨 무릎과 겹쳐 보여서 할아버지 쪽으로 12cm  // 11/21: 임산부(+X z=-1.50) 맞은편 — 스피커 아저씨와 할아버지 사이. 카트가 임산부 앞에 서는 모습이 정면에. (휴대폰 모브2가 오면 이 자리는 씬 3부터 그 사람 자리)
        ("Seat_3_Phone", 1f, -1.03f),   // 11/21: 임산부(-1.62로 옮김)와 간격 넓힘 —    // 스피커 아저씨(-X z=-1.21) 맞은편 (임산부 옆, 칸막이 앞 끝자리)
    };

    [MenuItem("Tools/Subway Setup/33. 씬 단위 진행 설치 (과자 → 잡상인 → 휴대폰)")]
    public static void Run()
    {
        var carGo = GameObject.Find("SubwayCar_Root");
        if (carGo == null) { Debug.LogError("[Subway Setup] SubwayCar_Root 필요"); return; }
        var car = carGo.transform;
        var pivot = car.Find("SwayPivot") ?? car;
        var log = new List<string>();

        // 좌석 표시 (흔들리지 않는 객차 루트 아래)
        var seatRoot = car.Find("SceneSeats");
        if (seatRoot == null) { seatRoot = new GameObject("SceneSeats").transform; seatRoot.SetParent(car, false); Undo.RegisterCreatedObjectUndo(seatRoot.gameObject, "seats"); }
        var seats = new List<Transform>();
        foreach (var (n, side, z) in Seats)
        {
            var t = seatRoot.Find(n);
            if (t == null) { t = new GameObject(n).transform; t.SetParent(seatRoot, false); Undo.RegisterCreatedObjectUndo(t.gameObject, n); }
            var s = SubwaySeatFinder.Find(car, side, z);
            Undo.RecordObject(t, n);
            t.position = car.TransformPoint(new Vector3(s.local.x, 0f, z));
            t.rotation = car.rotation * Quaternion.LookRotation(new Vector3(s.faceSign, 0f, 0f));
            seats.Add(t);
            log.Add($"{n}: {(side > 0 ? "+X" : "-X")}쪽 z={z} {(s.found ? "의자 찾음" : "⚠ 의자 못 찾음(기본 위치)")}");
        }

        // 씬 관리 오브젝트
        var go = GameObject.Find("SubwayScenes");
        if (go == null) { go = new GameObject("SubwayScenes"); Undo.RegisterCreatedObjectUndo(go, "scenes"); }
        var sc = go.GetComponent<SubwayScenes>(); if (sc == null) sc = Undo.AddComponent<SubwayScenes>(go);
        Undo.RecordObject(sc, "scenes");
        sc.journey = Object.FindFirstObjectByType<SubwayJourney>();
        var rig = GameObject.Find("[BuildingBlock] Camera Rig"); sc.rig = rig != null ? rig.transform : null;
        sc.titleFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Fonts/Pretendard-Bold.ttf");
        sc.bodyFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Fonts/Pretendard-SemiBold.ttf");
        if (sc.journey != null)
        {
            Undo.RecordObject(sc.journey, "journey"); sc.journey.sceneDriven = true;
            // 11/21: 짧은 '이번 역은'(한국어 부분) 연결 — 원래 방송 파일 이름의 _Arrive → _ArriveShort
            int nShort = 0;
            foreach (var st in sc.journey.stations)
            {
                if (st.arrivalAnnouncement == null) continue;
                string ap = AssetDatabase.GetAssetPath(st.arrivalAnnouncement).Replace("_Arrive.", "_ArriveShort.");
                var shortClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ap);
                if (shortClip != null) { st.arrivalAnnouncementShort = shortClip; nShort++; }
            }
            log.Add($"짧은 도착 방송 {nShort}개 연결");
            EditorUtility.SetDirty(sc.journey);
        }
        if (rig != null) { Undo.RecordObject(rig.transform, "rig"); var p = rig.transform.position; rig.transform.position = new Vector3(p.x, car.position.y, p.z); }   // 높이 = 객차 바닥

        var snack = Object.FindFirstObjectByType<SnackVillain>(FindObjectsInactive.Include);
        var seller = Object.FindFirstObjectByType<SellerVillain>(FindObjectsInactive.Include);
        var phoneProp = pivot.Find("Prop_Phone");
        var mob1 = pivot.Find("NPC_Phone_Mob1_Headset");
        var mob2 = pivot.Find("NPC_Phone_Mob2_Office");   // 11/21: 씬 3부터 등장
        // 11/21: 씬마다 그 씬 사람·소품 — 자기 씬이 아닐 땐 소리를 끔 (해결한 씬 포함)
        Transform[] Group(params string[] names) => names.Select(n => pivot.Find(n)).Where(t => t != null).ToArray();
        var g1 = Group("NPC_Snack_Student", "NPC_Snack_Mob1_Book", "NPC_Snack_Mob2_White", "Prop_Book", "Prop_SnackBag");
        var g2 = Group("NPC_Seller_Noise", "Prop_SellerCart", "NPC_Seller_Mob1_Pregnant", "NPC_Seller_Mob2_Grandpa");
        var g3 = Group("Prop_Phone", "NPC_Phone_Speaker", "NPC_Phone_Mob1_Headset", "NPC_Phone_Mob2_Office");
        log.Add($"씬별 소리 그룹: 과자 {g1.Length} · 잡상인 {g2.Length} · 휴대폰 {g3.Length}");
        sc.scenes = new List<SubwayScenes.SceneDef>
        {
            new SubwayScenes.SceneDef {
                title = "#1  과자 부스러기",
                mission = SubwayTexts.Missions[0],
                seat = seats[0], seated = true, fromStation = 0, puzzle = snack, muteWhenInactive = g1, reactionSeconds = 4f, endHoldSeconds = 3f, maxSeconds = 90f },
            new SubwayScenes.SceneDef {
                title = "#2  잡상인",
                mission = SubwayTexts.Missions[1],
                seat = seats[1], seated = true, fromStation = 1, puzzle = seller, muteWhenInactive = g2, reactionSeconds = 4f, endHoldSeconds = 6f, maxSeconds = 90f },
            new SubwayScenes.SceneDef {
                title = "#3  휴대폰 스피커",
                mission = SubwayTexts.Missions[2],
                seat = seats[2], seated = true, fromStation = 2, puzzle = Object.FindFirstObjectByType<PhoneSpeakerVillain>(FindObjectsInactive.Include),   // 11/22: 메뉴 37
                muteWhenInactive = g3,
                calmWhenInactive = mob1 != null ? new[] { mob1.GetComponent<NpcReactor>() } : new NpcReactor[0],
                appearFromThisScene = mob2 != null ? new[] { mob2.gameObject } : new GameObject[0],
                reactionSeconds = 5f, endHoldSeconds = 3f, maxSeconds = 90f },
        };
        EditorUtility.SetDirty(sc);
        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeGameObject = go;
        log.Add($"과자 {(snack != null ? "OK" : "⚠ 없음")} · 잡상인 {(seller != null ? "OK" : "⚠ 없음")} · 휴대폰 소리 {(phoneProp != null ? "OK" : "⚠ 없음")} · 헤드셋 대학생 {(mob1 != null ? "OK" : "⚠ 없음")} · 글꼴 {(sc.titleFont != null && sc.bodyFont != null ? "Pretendard" : "⚠ 없음")}");
        Debug.Log("[Subway Setup] 33 완료 —\n  " + string.Join("\n  ", log) +
                  "\nPlay: 블랙아웃+미션 카드 → (에디터는 3초) → 씬 시작. 다음 씬으로 넘기기: N 키 또는 SubwayScenes ⋮ '테스트: 지금 씬 성공 처리'. Ctrl+S");
    }
}
