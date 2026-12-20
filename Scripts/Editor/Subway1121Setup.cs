using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 11/21: 조원 Model_1121 반영
///  31. 휴대폰 모브1(헤드셋 대학생) 가져오기·배치 — 스피커 아저씨 옆 문 쪽 칸막이 앞에 서 있음
///  32. 잡상인 카트 모델 교체 — 임시 상자(Visual_Temp)를 끄고 진짜 카트(Visual_Model)를 붙임. 손잡이 위치·카트 크기 자동 계산
///      (메뉴 30을 다시 누르면 마지막에 자동으로 32도 실행됨)
public static class Subway1121Setup
{
    // ── 휴대폰 모브1: 스피커 아저씨(-X쪽 z=-1.21) 옆 세로 봉에 등을 기대고 섬 (11/21 지우 요청)
    //    봉 위치는 자동으로 찾음(아래 검색 범위 안의 가는 세로 기둥). 못 찾으면 Mob1X·Mob1Z
    //    yaw: 0 = 객차 안쪽(+X, 맞은편 의자)을 봄. +값 = 스피커 아저씨 쪽(-Z), -값 = 문 앞 공간 쪽(+Z)
    public const float Mob1X = -0.75f, Mob1Z = -0.96f, Mob1Yaw = -63f;   // 11/21: 칸막이 난간에 등 대고 문 앞 공간 쪽을 봄(맞은편에서 얼굴이 비스듬히 보이게)
    public const float Mob1AlongRail = 0.24f;
    public const float Mob1ForwardWeight = 0.9f;   // 동작 속 고개 돌리기를 얼마나 누를지(1 = 완전히 앞만)
    static readonly Vector2 Mob1GlanceEvery = new Vector2(8f, 11.5f);   // 11/21: 4~7초는 잦아서 2/3로 줄임   // 휴대폰을 흘겨보는 간격(초)
    public const float Mob1GlanceSeconds = 3f;
    public const float Mob1ChestTwist = 15f;   // 쳐다볼 때 상체도 트는 각도(도)   // 한 번 쳐다보는 시간(초)   // 11/21: 봉에서 문(벽) 쪽으로 이만큼 옮긴 난간 가운데에 기댐(m)
    public const float Mob1FromPole = 0.30f;   // 11/21: 0.22는 등이 봉을 뚫어서   // 봉 중심에서 발(몸 기준점)까지 거리(m) — 기대면 발이 봉보다 앞에 나옴
    public const float Mob1Lean = 5f;   // 뒤로 기대는 각도(도)
    static readonly Vector2 PoleSearchX = new Vector2(-1.05f, -0.30f), PoleSearchZ = new Vector2(-1.45f, -0.55f);

    // ── 카트: 손잡이 꼭대기까지 높이(m)
    public const float CartHeight = 1.0f;
    const string CartDir = "Assets/_Project/Models/Props/Seller/Seller_Cart";
    const string CartFbx = CartDir + "/Seller_Cart.fbx";

    [MenuItem("Tools/Subway Setup/31. 휴대폰 모브1 가져오기·배치 (헤드셋 대학생, 서 있음)")]
    public static void RunPhoneMob1()
    {
        if (!Car(out var car, out var pivot)) return;
        var spec = SubwayNpcKit.Get("Phone_Mob1_Headset");
        string imp = SubwayNpcKit.ImportCharacter(spec);
        AssetDatabase.SaveAssets();
        Clear(pivot, "NPC_Phone_Mob1_Headset");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SubwayNpcKit.Fbx(spec));
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(SubwayNpcKit.Ctrl(spec.name));
        if (prefab == null || ctrl == null) { Debug.LogError("[Subway Setup] 31 실패 — " + imp); return; }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pivot);
        go.name = "NPC_Phone_Mob1_Headset"; Undo.RegisterCreatedObjectUndo(go, go.name);
        // 기댈 봉 찾기 → 봉에서 바라보는 방향으로 Mob1FromPole만큼 앞에 섬
        Vector2 pole; string poleMsg;
        if (FindPole(car, out pole)) { poleMsg = $"봉 ({pole.x:F2}, {pole.y:F2})에서 문 쪽 {Mob1AlongRail}m 난간에 기댐"; pole.x -= Mob1AlongRail; }
        else { pole = new Vector2(Mob1X, Mob1Z); poleMsg = "⚠ 봉을 못 찾아 기본 위치"; }
        float yr = Mob1Yaw * Mathf.Deg2Rad;
        Vector3 face = new Vector3(Mathf.Cos(yr), 0f, -Mathf.Sin(yr));   // 객차 기준 바라보는 방향
        Vector3 standL = new Vector3(pole.x, 0f, pole.y) + face * Mob1FromPole;
        // 바닥 높이 (사람 충돌체 제외)
        Vector3 top = car.TransformPoint(new Vector3(standL.x, 1.2f, standL.z));
        float floorY = car.position.y;
        foreach (var h in Physics.RaycastAll(top, -car.up, 2f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            if (h.collider.GetComponentInParent<NpcReactor>() == null && h.collider.transform.root != go.transform) { floorY = h.point.y; break; }
        go.transform.rotation = car.rotation * Quaternion.LookRotation(Vector3.right) * Quaternion.Euler(0f, Mob1Yaw, 0f) * Quaternion.Euler(-Mob1Lean, 0f, 0f);   // 발 기준으로 뒤로 기댐
        go.transform.position = new Vector3(top.x, floorY, top.z);
        var anim = go.GetComponent<Animator>(); if (anim == null) anim = go.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        // 시작 동작 첫 장면에서 발끝·뒤꿈치 뼈 중 가장 낮은 곳이 바닥(+2cm)에 오게
        string fit = "발 맞춤 실패(기본 위치)";
        var clip = ctrl.layers[0].stateMachine.defaultState != null ? ctrl.layers[0].stateMachine.defaultState.motion as AnimationClip : null;
        var feet = go.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("toe") || t.name.StartsWith("heel") || t.name.StartsWith("foot")).ToArray();
        if (clip != null && feet.Length > 0)
        {
            AnimationMode.StartAnimationMode();
            try
            {
                AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(go, clip, 0f); AnimationMode.EndSampling();
                float min = feet.Min(f => f.position.y);
                AnimationMode.StopAnimationMode();
                float dy = floorY + 0.02f - min;
                go.transform.position += Vector3.up * dy;
                fit = $"발을 바닥에 맞춤({dy * 100f:+0;-0}cm)";
            }
            finally { if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode(); }
        }
        // 몸 충돌체 (플레이어가 통과하지 못하게)
        float sc = Mathf.Max(1e-4f, go.transform.lossyScale.y);
        var cap = go.AddComponent<CapsuleCollider>();
        cap.center = go.transform.InverseTransformPoint(new Vector3(top.x, floorY + spec.height * 0.5f, top.z));
        cap.height = spec.height / sc; cap.radius = 0.2f / sc; cap.direction = 1;
        var rx = go.AddComponent<NpcReactor>(); rx.startState = "Annoyed"; rx.voicePitch = 0.88f;   // 11/21: 책 모브(남자)와 같은 한숨·같은 높이
        // 11/21: 동작 속 고개 돌리기가 너무 잦고 각도가 모자람 → 평소엔 앞을 보게 누르고, 가끔 휴대폰(소음원)을 정확히 흘겨봄
        rx.faceForward = true; rx.forwardWeight = Mob1ForwardWeight;
        var glance = pivot.Find("Prop_Phone"); if (glance == null) glance = pivot.Find("NPC_Phone_Speaker");
        rx.idleGlance = glance; rx.glanceInterval = Mob1GlanceEvery; rx.glanceSeconds = Mob1GlanceSeconds;
        // 11/21 2차: 쳐다볼 땐 확실하게(목 0.5·머리 1 → 정확히 봄, 상체도 15° 틀기), 가끔 한숨
        rx.lookWeight = 1f; rx.neckShare = 0.5f; rx.headShare = 1f; rx.maxLookAngle = 85f;
        rx.glanceChestTwist = Mob1ChestTwist;
        rx.glanceSigh = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/AudioSFX/Mob/Mob_Sigh.wav"); rx.glanceSighChance = 0.7f;   // 11/21: 쳐다보는 횟수가 줄어서 한 번당 확률을 올림 → 시간당 한숨은 약간 늘어남

        RegisterCalm(rx);
        EditorSceneManager.MarkSceneDirty(car.gameObject.scene);
        Selection.activeGameObject = go;
        Debug.Log($"[Subway Setup] 31 완료 —\n  {imp}\n  NPC_Phone_Mob1_Headset: {poleMsg}, 발 위치 ({standL.x:F2}, {standL.z:F2}), 바닥 {floorY:F2}, {fit}\n" +
                  "해결 후 동작 보기: Play → NpcReactor '테스트 동작'에 Calm → ⋮ '테스트: 동작 재생'. 방향·거리·기울기: Subway1121Setup.cs의 Mob1Yaw·Mob1FromPole·Mob1Lean. Ctrl+S");
    }

    // 검색 범위 안에서 높이 1.3m·1.6m 둘 다 막혀 있는 가는 세로 기둥(봉)을 찾음 → 스피커 아저씨 옆 끝(z≈-0.96)에 가장 가까운 것
    static bool FindPole(Transform car, out Vector2 pole)
    {
        Physics.SyncTransforms();
        bool Hit(float x, float y, float z)
        {
            foreach (var c in Physics.OverlapSphere(car.TransformPoint(new Vector3(x, y, z)), 0.012f, ~0, QueryTriggerInteraction.Ignore))
                if (c.GetComponentInParent<NpcReactor>() == null && !c.transform.name.StartsWith("Prop_") && c.GetComponentInParent<SellerVillain>() == null) return true;
            return false;
        }
        var cells = new List<Vector2>();
        for (float x = PoleSearchX.x; x <= PoleSearchX.y; x += 0.015f)
            for (float z = PoleSearchZ.x; z <= PoleSearchZ.y; z += 0.015f)
                if (Hit(x, 1.3f, z) && Hit(x, 1.6f, z)) cells.Add(new Vector2(x, z));
        // 덩어리로 묶고, 폭 12cm 이하(가는 봉)만
        var groups = new List<List<Vector2>>();
        foreach (var c in cells)
        {
            var g = groups.FirstOrDefault(gr => gr.Any(o => (o - c).sqrMagnitude < 0.03f * 0.03f));
            if (g == null) groups.Add(new List<Vector2> { c }); else g.Add(c);
        }
        var poles = groups.Where(g => g.Max(c => c.x) - g.Min(c => c.x) < 0.12f && g.Max(c => c.y) - g.Min(c => c.y) < 0.12f)
                          .Select(g => new Vector2(g.Average(c => c.x), g.Average(c => c.y))).ToList();
        Debug.Log($"[Subway Setup] 31 봉 찾기: 막힌 칸 {cells.Count}개, 봉 후보 {string.Join(", ", poles.Select(p => $"({p.x:F2},{p.y:F2})"))}");
        if (poles.Count == 0) { pole = default; return false; }
        pole = poles.OrderBy(p => (p - new Vector2(Mob1X, Mob1Z)).sqrMagnitude).First();
        return true;
    }

    // ── 휴대폰 모브2(직장인): 스피커 아저씨(-X z=-1.21) 옆자리. 씬 2의 플레이어 좌석(-1.82)과 같은 자리 — 씬 3부터 등장(당산역에서 탄 승객)
    public const float Mob2Z = -1.74f;   // 11/21: -1.82는 스피커 아저씨와 멀어 보여서
    [MenuItem("Tools/Subway Setup/35. 휴대폰 모브2 가져오기·배치 (옆자리 직장인, 씬 3부터 등장)")]
    public static void RunPhoneMob2()
    {
        if (!Car(out var car, out var pivot)) return;
        var log = new List<string> { SubwayNpcKit.ImportCharacter(SubwayNpcKit.Get("Phone_Mob2_Office")) };
        AssetDatabase.SaveAssets();
        Clear(pivot, "NPC_Phone_Mob2_Office");
        var go = SubwaySnackSetup.PlaceSeated(car, pivot, "Phone_Mob2_Office", "NPC_Phone_Mob2_Office", -1f, Mob2Z, log, hipUp: 0.12f);
        if (go == null) { Debug.LogError("[Subway Setup] 35 실패 —\n  " + string.Join("\n  ", log)); return; }
        var hik = go.GetComponent<HandIK>(); if (hik == null) hik = go.AddComponent<HandIK>();
        hik.mode = HandIK.Mode.Knees; hik.elbowHint = new Vector3(0.25f, -0.3f, -0.1f);   // 11/21: 두 손을 무릎 위에 모음
        var rx = go.GetComponent<NpcReactor>();
        if (rx != null)
        {
            rx.voicePitch = 1.08f; rx.startState = "Annoyed";   // 11/21: 여자 직장인 — 흰옷 모브와 같은 높이
            // 11/21: 흰옷 모브처럼 — 평소엔 앞을 보다 가끔 휴대폰을 흘겨보고, 고개를 돌릴 때 한숨
            rx.faceForward = true; rx.forwardWeight = 0.85f; rx.lookWeight = 0.85f; rx.maxLookAngle = 70f;
            var ph = pivot.Find("Prop_Phone"); rx.idleGlance = ph != null ? ph : pivot.Find("NPC_Phone_Speaker");
            rx.glanceInterval = new Vector2(6f, 10f); rx.glanceSeconds = 2f;
            rx.glanceSigh = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/AudioSFX/Mob/Mob_Sigh.wav"); rx.glanceSighChance = 0.6f;
            rx.legsTogether = 18f; rx.trainSway = 1.2f;   // 11/21: 12°는 덜 모여서 18° (종아리가 거의 붙게)   // 11/21: 다리 모으기 · 지하철 흔들림에 따라 상체 살짝
        }
        // 씬 3부터 등장하도록 씬 진행에 등록
        var sc = Object.FindFirstObjectByType<SubwayScenes>();
        if (sc != null && sc.scenes.Count >= 3)
        {
            Undo.RecordObject(sc, "mob2");
            var s3 = sc.scenes[2];
            var list = new List<GameObject>(s3.appearFromThisScene ?? new GameObject[0]); list.RemoveAll(g => g == null || g.name == go.name); list.Add(go);
            s3.appearFromThisScene = list.ToArray();
            EditorUtility.SetDirty(sc);
            log.Add("씬 3 '이 씬부터 나타나는 사람'에 등록");
        }
        else log.Add("⚠ SubwayScenes 없음 — 메뉴 33 먼저");
        EditorSceneManager.MarkSceneDirty(car.gameObject.scene);
        Selection.activeGameObject = go;
        Debug.Log("[Subway Setup] 35 완료 —\n  " + string.Join("\n  ", log) + "\n해결 후 동작 보기: Play → NpcReactor '테스트 동작'에 Calm → ⋮ '테스트: 동작 재생'. Ctrl+S");
    }

    // 11/21: 메뉴 31로 대학생을 다시 만들면 씬 진행(SubwayScenes)의 연결이 끊김 → 씬 3 '평온하게 둘 모브'에 다시 연결
    static void RegisterCalm(NpcReactor rx)
    {
        var sc = Object.FindFirstObjectByType<SubwayScenes>();
        if (sc == null || rx == null || sc.scenes.Count < 3) return;
        Undo.RecordObject(sc, "calm");
        var s3 = sc.scenes[2];
        var list = new List<NpcReactor>(s3.calmWhenInactive ?? new NpcReactor[0]); list.RemoveAll(r => r == null || r.name == rx.name); list.Add(rx);
        s3.calmWhenInactive = list.ToArray();
        EditorUtility.SetDirty(sc);
    }

    // ── 11/21 미세 조정 — 다시 만들지 않고 이미 배치된 사람을 옮김 (몇 번 눌러도 같은 결과)
    [MenuItem("Tools/Subway Setup/36. 11/21 위치 미세 조정 (과자 학생 올림 · 임산부 · 씬 3 좌석 · 대학생 연결)")]
    public static void RunAdjust()
    {
        if (!Car(out var car, out var pivot)) return;
        var log = new List<string>();
        log.Add(FitHip(car, pivot.Find("NPC_Snack_Student"), SubwaySnackSetup.SnackSide, SubwaySnackSetup.StudentZ, 0.10f + SubwaySnackSetup.StudentRaise, 0.05f));
        log.Add(FitHip(car, pivot.Find("NPC_Seller_Mob1_Pregnant"), SubwaySnackSetup.PregnantSide, SubwaySnackSetup.PregnantZ, 0.15f, -0.04f));
        var seat3 = car.Find("SceneSeats/Seat_3_Phone");
        if (seat3 != null) { Undo.RecordObject(seat3, "seat3"); var l = car.InverseTransformPoint(seat3.position); l.z = -1.03f; seat3.position = car.TransformPoint(l); log.Add("Seat_3_Phone: z=-1.03"); }
        var mob1 = pivot.Find("NPC_Phone_Mob1_Headset");
        if (mob1 != null) { RegisterCalm(mob1.GetComponent<NpcReactor>()); log.Add("헤드셋 대학생: 씬 3 전까지 평온하게 두기에 다시 연결"); }
        EditorSceneManager.MarkSceneDirty(car.gameObject.scene);
        Debug.Log("[Subway Setup] 36 완료 —\n  " + string.Join("\n  ", log) + "\nCtrl+S");
    }
    /// 이미 앉혀 둔 사람의 엉덩이를 의자 위(hipUp)·앞뒤(z)에 다시 맞춤 — 시작 동작 첫 장면 기준 (메뉴 24·25의 PlaceSeated와 같은 계산)
    static string FitHip(Transform car, Transform npc, float side, float z, float hipUp, float hipBack)
    {
        if (npc == null) return "⚠ 사람 없음";
        var anim = npc.GetComponent<Animator>(); var ctrl = anim != null ? anim.runtimeAnimatorController as AnimatorController : null;
        var motion = ctrl != null && ctrl.layers[0].stateMachine.defaultState != null ? ctrl.layers[0].stateMachine.defaultState.motion : null;
        var clip = motion as AnimationClip;
        if (clip == null && motion is BlendTree tree && tree.children.Length > 0) clip = tree.children[0].motion as AnimationClip;
        var hip = npc.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "spine" || t.name == "mixamorig:Hips");
        if (clip == null || hip == null) return npc.name + ": ⚠ 동작·엉덩이 뼈 없음";
        var seat = SubwaySeatFinder.Find(car, side, z);
        Undo.RecordObject(npc, "fit");
        AnimationMode.StartAnimationMode();
        try
        {
            AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(npc.gameObject, clip, 0f); AnimationMode.EndSampling();
            Vector3 hipW = hip.position;
            AnimationMode.StopAnimationMode();
            Vector3 target = car.TransformPoint(new Vector3(seat.local.x + side * hipBack, seat.height + hipUp, z));
            npc.position += target - hipW;
        }
        finally { if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode(); }
        return $"{npc.name}: z={z} 엉덩이 높이 의자+{hipUp:F2}m";
    }

    [MenuItem("Tools/Subway Setup/34. 잡상인 카트 밀기 값 적용 (빠르게·멀리, 끝까지 뜀)")]
    public static void RunPushValues()
    {
        var sv = Object.FindFirstObjectByType<SellerVillain>(FindObjectsInactive.Include);
        if (sv == null) { Debug.LogError("[Subway Setup] 34: SellerVillain 없음"); return; }
        Undo.RecordObject(sv, "push values");
        sv.pushMode = true; sv.runSpeed = 2.8f;
        sv.pushSpeedMin = 3.2f; sv.pushSpeedMax = 4.4f; sv.pushFriction = 1.1f; sv.hintAfterAnnoyed = 1.5f;
        sv.startleVolume = 0.55f; sv.voiceFadeSeconds = 2.2f;
        sv.introSeconds = 11f;   // 11/21: 연결문 앞 제자리 선전 6초 → 11초   // 11/21: '어어'가 너무 커서 1→0.55
        EditorUtility.SetDirty(sv); EditorSceneManager.MarkSceneDirty(sv.gameObject.scene);
        Debug.Log("[Subway Setup] 34 완료 — 카트 출발 3.2~4.4m/s, 감속 1.1(약 4.7m 이상), 잡상인 뛰는 속도 2.8m/s, '미세요!'는 임산부 불편 1.5초 뒤. Ctrl+S");
    }

    [MenuItem("Tools/Subway Setup/32. 잡상인 카트 모델 교체 (임시 상자 → 진짜 카트)")]
    public static void RunCart()
    {
        if (!Car(out var car, out var pivot)) return;
        var cart = pivot.Find("Prop_SellerCart");
        var seller = pivot.Find("NPC_Seller_Noise");
        var sv = seller != null ? seller.GetComponent<SellerVillain>() : null;
        if (cart == null || sv == null) { Debug.LogError("[Subway Setup] 32: Prop_SellerCart / SellerVillain 없음 — 메뉴 30 먼저"); return; }
        Debug.Log("[Subway Setup] 32 완료 — " + ApplyCartModel(cart, sv) + "\n확인: 메뉴 30의 테스트(⋮ '테스트 1: 카트 뺏기' 등)로 잡상인 손이 손잡이에 붙는지. Ctrl+S");
        EditorSceneManager.MarkSceneDirty(car.gameObject.scene);
        Selection.activeGameObject = cart.gameObject;
    }

    /// 카트 모델 가져오기(크기·재질) + Prop_SellerCart 아래에 붙이기 + 손잡이(Handle) 위치·카트 크기(SellerVillain) 갱신
    public static string ApplyCartModel(Transform cart, SellerVillain sv)
    {
        if (!(AssetImporter.GetAtPath(CartFbx) is ModelImporter mi)) return "카트 모델 파일 없음 — 임시 상자 유지";
        mi.useFileUnits = true; mi.globalScale = 1f; mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
        mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false; mi.addCollider = false; mi.isReadable = true;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.SaveAndReimport();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CartFbx);
        float h0 = 0f;
        {
            var tmp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            tmp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var rs = tmp.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); h0 = b.size.y; }
            Object.DestroyImmediate(tmp);
        }
        if (h0 > 1e-4f) mi.globalScale = CartHeight / h0;
        // 재질 3개: 카트(상자) · 집게 · 고무장갑
        foreach (var m in AssetDatabase.LoadAllAssetsAtPath(CartFbx).OfType<Material>())
        {
            Material use;
            if (m.name.Contains("Clothespin")) use = PropMat("Seller_Cart_Clothespin", "Seller_Cart_Clothespin.jpg", 0.45f, 1024);
            else if (m.name.Contains("Glove")) use = PropMat("Seller_Cart_Gloves", "Seller_Cart_Gloves.png", 0.55f, 1024);
            else use = PropMat("Seller_Cart_Box", "Seller_Cart_Box.jpg", 0.35f, 2048);
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), use);
        }
        mi.SaveAndReimport();
        prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CartFbx);

        foreach (Transform c in cart.Cast<Transform>().ToArray()) if (c.name == "Visual_Model") Undo.DestroyObjectImmediate(c.gameObject);
        var temp = cart.Find("Visual_Temp"); if (temp != null) { Undo.RecordObject(temp.gameObject, "temp"); temp.gameObject.SetActive(false); }
        var vis = (GameObject)PrefabUtility.InstantiatePrefab(prefab, cart);
        vis.name = "Visual_Model"; Undo.RegisterCreatedObjectUndo(vis, "cart model");
        // 11/21: 모델 맨 위 노드에 축 보정(-90°)·배율(100)이 들어 있음 → 그대로 두고 위치만 0 (배율을 1로 바꾸면 1/100 크기로 사라짐)
        vis.transform.localPosition = Vector3.zero;
        Quaternion baseRot = vis.transform.localRotation;
        foreach (var col in vis.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);

        // 정점(카트 기준)
        List<Vector3> Pts()
        {
            var l = new List<Vector3>();
            foreach (var mf in vis.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null) foreach (var v in mf.sharedMesh.vertices) l.Add(cart.InverseTransformPoint(mf.transform.TransformPoint(v)));
            return l;
        }
        Vector3 HandleCenter(List<Vector3> l, out float top, out float bottom)
        {
            top = l.Max(p => p.y); bottom = l.Min(p => p.y); float t = top, hh = top - bottom;
            var hp = l.Where(p => p.y > t - 0.06f * hh).ToList();
            return new Vector3(hp.Average(p => p.x), hp.Average(p => p.y), hp.Average(p => p.z));
        }
        var pts = Pts();
        if (pts.Count == 0) return "⚠ 카트 정점을 읽지 못함";
        Vector3 hc = HandleCenter(pts, out float maxY, out float minY);
        bool flip = hc.z > 0f;   // 손잡이는 뒤쪽(-Z, 잡상인 쪽)이어야 함
        if (flip) { vis.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * baseRot; pts = Pts(); hc = HandleCenter(pts, out maxY, out minY); }
        float minX = pts.Min(p => p.x), maxX = pts.Max(p => p.x), minZ = pts.Min(p => p.z), maxZ = pts.Max(p => p.z);
        Vector3 off = new Vector3(-(minX + maxX) * 0.5f, -minY, -(minZ + maxZ) * 0.5f);   // 가운데 + 바퀴가 바닥에
        vis.transform.localPosition = off;
        var handle = cart.Find("Handle");
        if (handle == null) { handle = new GameObject("Handle").transform; handle.SetParent(cart, false); Undo.RegisterCreatedObjectUndo(handle.gameObject, "handle"); sv.cartHandle = handle; }
        Undo.RecordObject(handle, "handle");
        handle.localPosition = new Vector3(hc.x + off.x, maxY + off.y - 0.025f, hc.z + off.z);
        Undo.RecordObject(sv, "cart size");
        sv.cartHalfWidth = (maxX - minX) * 0.5f; sv.cartHalfLength = (maxZ - minZ) * 0.5f;
        EditorUtility.SetDirty(sv);
        return $"카트 모델: 높이 {h0:F2}→{CartHeight:F2}m, 폭 {(maxX - minX):F2}m·길이 {(maxZ - minZ):F2}m{(flip ? " (손잡이가 앞쪽이라 180° 돌림)" : "")}, 손잡이 높이 {handle.localPosition.y:F2}m (카트 가운데에서 {(-handle.localPosition.z):F2}m 뒤). 임시 상자는 꺼 둠";
    }

    static Material PropMat(string name, string texFile, float smooth, int max)
    {
        string tex = $"{CartDir}/{texFile}";
        SubwayNpcImportSetup.SetupTexture(tex, max);
        string p = $"{CartDir}/{name}_Mat.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex)); m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", smooth); m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static bool Car(out Transform car, out Transform pivot)
    {
        var c = GameObject.Find("SubwayCar_Root");
        car = c != null ? c.transform : null; pivot = null;
        if (car == null) { Debug.LogError("[Subway Setup] SubwayCar_Root 필요"); return false; }
        pivot = car.Find("SwayPivot"); if (pivot == null) pivot = car;
        return true;
    }
    static void Clear(Transform pivot, params string[] names)
    {
        foreach (var n in names) { var t = pivot.Find(n); while (t != null) { Undo.DestroyObjectImmediate(t.gameObject); t = pivot.Find(n); } }
    }
}
