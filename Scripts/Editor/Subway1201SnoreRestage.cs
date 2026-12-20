using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 49단계 (12/01): 코골이 세트 새 배치 — 47·48을 대신함 (몇 번 눌러도 같은 결과)
///  · 자리(-X쪽 의자): 가방 모브 z=1.45(씬 1 플레이어 자리) · 코골이 아저씨 1.95(가운데 빈자리) · 고개 모브 2.45
///  · 등장: 가방·고개 모브는 씬 3부터(기본 자세 + 지하철 흔들림), 코골이 아저씨는 씬 4부터
///  · 씬 4 플레이어 자리: +X z=1.30 (과자 씬 흰옷 모브 옆) — 맞은편 코골이 세트가 정면으로 보임
///  · 크기: 등뼈 사슬 길이(엉덩이→머리 뼈를 하나씩 이은 길이 — 자세와 상관없음)를 과자 모브(책·흰옷) 비율에 맞춤
///  · 앉히기: 보이는 몸의 엉덩이 아랫면을 의자 윗면에, 엉덩이 가운데를 의자 깊이 가운데에 (에디터에서 한 번, Play 중 SeatSnap 안 씀)
///  · SnoreVillain은 늘 켜진 Prop_SnorePuzzle로 옮김 (씬 3에서 아저씨 없이도 모브를 다룸)
///  · 확인 로그: 아저씨 무릎 근처 봉·물체, 가방 모브 '불편' 동작에서 가방이 움직이는 거리·아저씨 무릎까지 거리
public static class Subway1201SnoreRestage
{
    const float Side = -1f, PlayerSide = 1f, PlayerZ = 1.30f;
    // 12/01 3차: 자리 — 바닥 기둥(z=2.0)이 코골이 아저씨와 고개 모브 사이에 오게 전체를 -z(가방 모브 쪽 의자 끝)로
    //  아저씨: 벌린 무릎·발목 바깥이 기둥에서 PoleClear만큼 떨어지는 자리(재서 정함, SnoreMinZ~SnoreTryZ) / 가방 모브: 아저씨에서 BagGap, 의자 끝(0.96)에 붙게 / 고개 모브: NeckZ
    // 12/01 5차: 아저씨·가방 모브를 고개 모브 쪽으로 +8cm (무릎 바깥이 기둥에 4cm까지 걸쳐도 됨), 고개 모브는 아저씨 쪽으로 2.26→2.20
    const float PoleZ = 2.0f, PoleClear = -0.04f, SnoreTryZ = 1.78f, SnoreMinZ = 1.55f, BagGap = 0.48f, SeatEndZ = 0.96f, BagMinZ = 1.20f, NeckZ = 2.11f;   /* 12/03 2차: 2.18→2.15 / 3차: 2.15→2.11 */   // 12/01 6차: 서로 겹쳐서 살짝 벌림 (가방 모브 -4cm) / 7차: 고개 모브는 반전 뒤 다리가 바깥을 향해 아저씨 쪽으로 다시 4cm (2.25→2.21)
    // 12/01 5차: 의자 안쪽으로 더 깊이 앉힘 (엉덩이를 의자 깊이 가운데에서 등받이 쪽으로, 전엔 0.05라 의자 끝에 걸터앉은 듯 보였음)
    const float HipBack = 0.11f;   // 12/01 4차: 고개 모브 2.40→2.26 (아저씨와 너무 멀어 보여서 — 왼쪽 엉덩이가 기둥 바로 건너편)
    // 12/01 3차: 높이 보정(m) — 가방 모브 엉덩이·발이 의자·바닥에 살짝 파묻혀서 올림 (고개 모브는 덜)
    const float BagLift = 0.05f, NeckLift = 0.03f, NoiseLift = 0f;
    // 12/01 5차: 키 기준 크기 — 고개 모브 1.62→1.69(다른 모브보다 작아 보여서), 아저씨 1.70→1.735(아주 살짝)
    const float NoiseHeight = 1.735f, NeckHeight = 1.69f;
    const float SizeTweak = 1f;   // 크기 미세 조정 (1 = 과자 모브 기준 그대로)
    const float SeatSink = 0.01f, ButtBack = 0.04f;
    const string A = "Assets/_Project/AudioSFX/";
    static AudioClip Clip(string rel) => AssetDatabase.LoadAssetAtPath<AudioClip>(A + rel);
    static readonly (string model, string obj, float z, float height)[] Set =
    {
        ("Snore_Mob1_Bag", "NPC_Snore_Mob1_Bag", 0f, 1.75f),
        ("Snore_Noise", "NPC_Snore_Noise", 0f, 1.70f),
        ("Snore_Mob2_Neck", "NPC_Snore_Mob2_Neck", NeckZ, 1.62f),
    };

    [MenuItem("Tools/Subway Setup/49. 코골이 세트 새 배치 (씬 3 모브 등장·씬 4 아저씨·크기·앉히기)")]
    public static void Run()
    {
        var carGo = GameObject.Find("SubwayCar_Root"); if (carGo == null) { Debug.LogError("[Subway Setup] SubwayCar_Root 필요"); return; }
        var car = carGo.transform; var pivot = car.Find("SwayPivot") ?? car;
        var log = new List<string>();
        // 옛것 지우기
        foreach (var n in Set.Select(s => s.obj).Concat(new[] { "Prop_SnorePuzzle" }))
            for (var t = FindT(pivot, n); t != null; t = FindT(pivot, n)) Undo.DestroyObjectImmediate(t.gameObject);

        // 기준 비율 (과자 모브: 등뼈 사슬 길이 ÷ 키)
        var refs = new List<float>();
        foreach (var (n, h) in new[] { ("NPC_Snack_Mob1_Book", 1.74f), ("NPC_Snack_Mob2_White", 1.62f) })
        {
            var t = FindT(pivot, n); float c = t != null ? Chain(t) : float.NaN;
            if (!float.IsNaN(c)) { refs.Add(c / h); log.Add($"기준 {n}: 등뼈 사슬 {c:F3}m / 키 {h}m"); }
        }
        float ratio = refs.Count > 0 ? refs.Average() : float.NaN;
        if (float.IsNaN(ratio)) log.Add("⚠ 과자 모브 기준을 못 재서 크기는 그대로");

        // 12/01 3차: 메시 읽기를 '배치 전에' 켬 — 전에는 배치 뒤 FixUnweighted가 FBX를 다시 가져오면서
        //  세 사람의 자리·방향·애니메이터 연결이 지워짐 → 셋이 객차 가운데 한곳에 겹쳐 선 채(동작 없음)로 나왔음
        foreach (var (model, _, _, _) in Set)
        {
            var mi = AssetImporter.GetAtPath(SubwayNpcKit.Fbx(SubwayNpcKit.Get(model))) as ModelImporter;
            if (mi != null && !mi.isReadable) { mi.isReadable = true; mi.SaveAndReimport(); log.Add($"{model}: 메시 읽기 켬(다시 가져옴)"); }
        }

        var made = new Dictionary<string, GameObject>();
        GameObject PlaceOne(string model, string obj, float z, float height, float lift)
        {
            var go = SubwaySnackSetup.PlaceSeated(car, pivot, model, obj, Side, z, log, hipBack: HipBack);
            if (go == null) return null;
            Vector3 keepPos = go.transform.position; Quaternion keepRot = go.transform.rotation;
            var keepCtrl = go.GetComponent<Animator>() != null ? go.GetComponent<Animator>().runtimeAnimatorController : null;
            log.Add(Subway1129SnoreSetup.FixUnweighted(go));
            // 확인: 다시 가져오기로 자리·애니메이터가 지워졌으면 되돌림
            var anim = go.GetComponent<Animator>();
            if ((go.transform.position - keepPos).sqrMagnitude > 1e-6f || anim == null || anim.runtimeAnimatorController == null)
            {
                go.transform.SetPositionAndRotation(keepPos, keepRot);
                if (anim == null) anim = go.AddComponent<Animator>();
                if (anim.runtimeAnimatorController == null) anim.runtimeAnimatorController = keepCtrl;
                anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                log.Add($"⚠ {obj}: 다시 가져오기로 자리·애니메이터가 지워져서 되돌림");
            }
            if (anim != null) PrefabUtility.RecordPrefabInstancePropertyModifications(anim);
            foreach (var sv in go.GetComponents<SnoreVillain>()) Object.DestroyImmediate(sv);
            foreach (var sn in go.GetComponents<SeatSnap>()) Object.DestroyImmediate(sn);   // 에디터에서 맞춤 — Play 중 다시 옮기지 않음
            foreach (var sf in go.GetComponents<SeatFit>()) Object.DestroyImmediate(sf);    // 12/01 3차: Play 중 맞춤은 '엉덩이 아래 몸을 못 찾음'으로 늘 실패해서 뺌 → 높이는 lift로
            // 크기
            float chain = Chain(go.transform);
            float k = !float.IsNaN(ratio) && !float.IsNaN(chain) && chain > 0.05f ? ratio * height / chain * SizeTweak : 1f;
            float u = Mathf.Abs(go.transform.localScale.y) * k;
            // 좌우 반전: 가방 모브 = 가방을 아저씨 쪽 손으로
            bool mirror = obj == "NPC_Snore_Mob1_Bag" || obj == "NPC_Snore_Mob2_Neck";   // 12/01 6차: 고개 모브도 다시 반전 (다리를 아저씨 반대쪽으로)
            go.transform.localScale = new Vector3((mirror ? -1f : 1f) * u, u, u);
            go.transform.position += car.up * lift;
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            log.Add($"{obj}: z={z:F2} · 크기 ×{k:F2} (등뼈 사슬 {chain:F3}→{chain * k:F3}m){(mirror ? " · 좌우 반전" : "")}{(lift != 0f ? $" · 높이 +{lift:F2}m" : "")}");
            // 몸통 충돌체를 새 크기·자리에 다시 맞춤 (PlaceSeated와 같은 계산)
            var cap = go.GetComponent<CapsuleCollider>();
            if (cap != null)
            {
                var st = SubwaySeatFinder.Find(car, Side, z);
                Vector3 hipTarget = car.TransformPoint(new Vector3(st.local.x + Side * 0.05f, (st.found ? st.height : 0.45f) + 0.10f + lift, z));
                float ls = Mathf.Max(1e-4f, Mathf.Abs(go.transform.lossyScale.y));
                cap.center = go.transform.InverseTransformPoint(hipTarget + car.up * 0.32f); cap.height = 0.75f / ls; cap.radius = 0.18f / ls;
            }
            made[obj] = go;
            return go;
        }

        // ① 코골이 아저씨: 일단 놓고 벌린 다리가 기둥 쪽(+z)으로 얼마나 나오는지 잰 뒤 자리 다시 정함
        float snoreZ = SnoreTryZ;
        var noise = PlaceOne("Snore_Noise", "NPC_Snore_Noise", snoreZ, NoiseHeight, NoiseLift);
        if (noise == null) { Debug.LogError("[Subway Setup] 49 실패 —\n  " + string.Join("\n  ", log)); return; }
        float reach = KneeReach(car, noise, snoreZ);
        if (!float.IsNaN(reach))
        {
            float want = Mathf.Clamp(PoleZ - PoleClear - reach, SnoreMinZ, SnoreTryZ);
            log.Add($"아저씨 벌린 다리(무릎·발목 바깥)가 몸 가운데에서 +z로 {reach:F2}m → 기둥(z={PoleZ})에서 {PoleClear:F2}m(음수 = 그만큼 걸침) 띄우려면 z={PoleZ - PoleClear - reach:F2} → {want:F2}{(want <= SnoreMinZ + 1e-3f ? " (⚠ 더 못 옮김 — 가방 모브 자리 부족, 무릎이 기둥에 닿을 수 있음)" : "")}");
            if (Mathf.Abs(want - snoreZ) > 0.005f) { made.Remove("NPC_Snore_Noise"); Undo.DestroyObjectImmediate(noise); snoreZ = want; noise = PlaceOne("Snore_Noise", "NPC_Snore_Noise", snoreZ, NoiseHeight, NoiseLift); }
        }
        else log.Add($"⚠ 아저씨 다리 폭을 못 재서 z={snoreZ:F2} 그대로");
        // ② 가방 모브: 아저씨 옆, 의자 끝 쪽으로 붙게 / ③ 고개 모브: 기둥 건너편
        float bagZ = Mathf.Clamp(snoreZ - BagGap, BagMinZ, 1.45f);
        var bagPlaced = PlaceOne("Snore_Mob1_Bag", "NPC_Snore_Mob1_Bag", bagZ, 1.75f, BagLift);
        var neckPlaced = PlaceOne("Snore_Mob2_Neck", "NPC_Snore_Mob2_Neck", NeckZ, NeckHeight, NeckLift);
        if (noise == null || bagPlaced == null || neckPlaced == null) { Debug.LogError("[Subway Setup] 49 실패 —\n  " + string.Join("\n  ", log)); return; }
        log.Add($"자리: 가방 모브 z={bagZ:F2} (의자 끝 {SeatEndZ}) · 아저씨 {snoreZ:F2} · 기둥 {PoleZ} · 고개 모브 {NeckZ:F2}");
        // 가방 각도 (Play 중 [BagTurn] 로그)
        var bt = bagPlaced.GetComponent<BagTurn>(); if (bt == null) bt = bagPlaced.AddComponent<BagTurn>();
        // 12/03: 가방 안 든 손(hand.L)만 무릎 위에 — 씬 3 기본 자세·해결 뒤 (SnoreVillain이 켜고 끔)
        var hik = bagPlaced.GetComponent<HandIK>(); if (hik == null) hik = bagPlaced.AddComponent<HandIK>();
        hik.hands = HandIK.Hands.LeftOnly; hik.kneeEach = true; hik.palmsDown = true; hik.kneeUp = 0.08f; hik.kneeBack = 0.06f; hik.SetMode(HandIK.Mode.Off);
        // 12/03: 해결 뒤 눈 뜬 무표정 모델(조원 unSnoring)로 바꿔 끼울 몸
        log.Add(AddAwakeBody(noise));
        // 해결 뒤 '조용히 잠' 동작에서 다리가 다 모인 시점
        float calmAt = CalmLegsClosed(car, noise, log);

        // 최종 확인: 세 사람 자리·동작 연결
        foreach (var kv in made)
        {
            var an = kv.Value.GetComponent<Animator>(); var lp = car.InverseTransformPoint(kv.Value.transform.position);
            log.Add($"확인 {kv.Key}: 객차 기준 자리 ({lp.x:F2}, {lp.y:F2}, {lp.z:F2}) · 애니메이터 {(an != null && an.runtimeAnimatorController != null ? an.runtimeAnimatorController.name : "⚠ 없음")}");
        }
        var snoreGo = made["NPC_Snore_Noise"]; var bagGo = made["NPC_Snore_Mob1_Bag"]; var neckGo = made["NPC_Snore_Mob2_Neck"];

        // 반응 설정
        var sigh = Clip("Mob/Mob_Sigh.wav");
        var rs = snoreGo.GetComponent<NpcReactor>(); var rb = bagGo.GetComponent<NpcReactor>(); var rn = neckGo.GetComponent<NpcReactor>();
        Transform sHead = FindIn(snoreGo.transform, "spine.006"), sShin = FindIn(snoreGo.transform, "shin.L");
        if (rs != null) { rs.voicePitch = 0.85f; rs.startState = "Snore"; rs.faceForward = false; rs.lookWeight = 0f; rs.trainSway = 1.2f; rs.legsTogether = 0f; }
        if (rb != null)   // 가방 모브(남): 가끔 아저씨의 벌린 다리를 흘겨보고 한숨
        {
            rb.voicePitch = 0.9f; rb.startState = "Calm"; rb.faceForward = true; rb.forwardWeight = 0.8f; rb.lookWeight = 0.85f; rb.maxLookAngle = 75f; rb.trainSway = 1.2f;
            rb.idleGlance = sShin ?? snoreGo.transform; rb.glanceInterval = new Vector2(6f, 10f); rb.glanceSeconds = 2f; rb.glanceSigh = sigh; rb.glanceSighChance = 0.6f;
        }
        if (rn != null)   // 고개 모브(여): 아저씨 머리 쪽을 자주 흘겨보고 한숨
        {
            rn.voicePitch = 1.08f; rn.startState = "Calm"; rn.faceForward = true; rn.forwardWeight = 0.8f; rn.lookWeight = 0.85f; rn.maxLookAngle = 75f; rn.trainSway = 1.2f;
            rn.idleGlance = sHead ?? snoreGo.transform; rn.glanceInterval = new Vector2(10f, 15f);   /* 12/03: 5~8초 → 10~15초 (반응이 너무 잦아서) */ rn.glanceSeconds = 2f; rn.glanceSigh = sigh; rn.glanceSighChance = 0.7f;
        }
        // 인터랙션 (늘 켜진 물체)
        var puzzleGo = new GameObject("Prop_SnorePuzzle"); Undo.RegisterCreatedObjectUndo(puzzleGo, "snore puzzle");
        puzzleGo.transform.SetParent(pivot, false); puzzleGo.transform.position = snoreGo.transform.position;
        var v = puzzleGo.AddComponent<SnoreVillain>();
        v.snorer = rs; v.mobBag = rb; v.mobNeck = rn;
        v.snoreLoop = Clip("Snore/Snore_Loop.wav"); v.clothClip = Clip("Snore/Snore_Cloth.wav"); v.coughClip = Clip("Snore/Snore_Cough.wav");
        v.creakClips = new[] { Clip("Snore/Seat_Creak_1.wav"), Clip("Snore/Seat_Creak_2.wav"), Clip("Snore/Seat_Creak_3.wav") }.Where(c => c != null).ToArray();
        v.laughMale = Clip("Mob/Mob_Laugh_Male.wav"); v.laughFemale = Clip("Mob/Mob_Laugh_Female.wav");
        v.calmStartSeconds = calmAt;
        v.nodRepeat = 8f; v.nodGap = 1.5f;   // 12/03: 고개 쓰러짐(→ 고개 모브 움찔·흘겨봄) 간격 4.5→8초, 시작 연출 사이 0.7→1.5초
        // 12/03: 씬 4 시작 때 두 모브가 몸을 돌려 앉은 자세 — '불편' 동작에서 가장 많이 돌린 시점
        v.bagAnnoyedTime = AnnoyedPeak(car, bagGo, "Snore_Mob1_Bag", log);
        v.neckAnnoyedTime = AnnoyedPeak(car, neckGo, "Snore_Mob2_Neck", log);
        log.Add($"Prop_SnorePuzzle(SnoreVillain): 코골이 {(v.snoreLoop != null ? "OK" : "⚠")} · 웃음 {(v.laughMale != null && v.laughFemale != null ? "OK" : "⚠")}");

        // 씬 4 플레이어 자리
        var seatRoot = car.Find("SceneSeats");
        var seat = seatRoot != null ? seatRoot.Find("Seat_4_Snore") : null;
        if (seatRoot != null && seat == null) { seat = new GameObject("Seat_4_Snore").transform; seat.SetParent(seatRoot, false); Undo.RegisterCreatedObjectUndo(seat.gameObject, "seat4"); }
        if (seat != null)
        {
            var s = SubwaySeatFinder.Find(car, PlayerSide, PlayerZ);
            Undo.RecordObject(seat, "seat4");
            seat.position = car.TransformPoint(new Vector3(s.local.x, 0f, PlayerZ)); seat.rotation = car.rotation * Quaternion.LookRotation(new Vector3(s.faceSign, 0f, 0f));
            log.Add($"Seat_4_Snore: +X z={PlayerZ} (흰옷 모브 옆) {(s.found ? "의자 찾음" : "⚠ 의자 못 찾음(기본 위치)")}");
        }
        // 씬 3·4 등록
        var sc = Object.FindFirstObjectByType<SubwayScenes>();
        if (sc != null && sc.scenes.Count >= 3)
        {
            Undo.RecordObject(sc, "snore scenes");
            var s3 = sc.scenes[2];
            var list3 = (s3.appearFromThisScene ?? new GameObject[0]).Where(g => g != null && !g.name.StartsWith("NPC_Snore")).ToList();
            list3.Add(bagGo); list3.Add(neckGo); s3.appearFromThisScene = list3.ToArray();
            string mission = sc.scenes.Count >= 4 && !string.IsNullOrEmpty(sc.scenes[3].mission) ? sc.scenes[3].mission
                : SubwayTexts.Missions[3];
            var def = sc.scenes.Count >= 4 ? sc.scenes[3] : new SubwayScenes.SceneDef();
            def.title = string.IsNullOrEmpty(def.title) || def.title == "#1" ? "#4  코골이" : def.title;
            def.mission = mission; def.seat = seat; def.seated = true; def.fromStation = 3; def.puzzle = v;
            def.muteWhenInactive = new[] { snoreGo.transform, bagGo.transform, neckGo.transform };
            def.appearFromThisScene = new[] { snoreGo };
            def.reactionSeconds = 4f; def.endHoldSeconds = 3f; def.maxSeconds = 90f;
            if (sc.scenes.Count >= 4) sc.scenes[3] = def; else sc.scenes.Add(def);
            EditorUtility.SetDirty(sc);
            log.Add("씬 3: 가방·고개 모브 등장 / 씬 4: 코골이 아저씨 등장 · 인터랙션 = Prop_SnorePuzzle");
        }
        else log.Add("⚠ SubwayScenes 없음");
        log.Add(PoleProbe(car, snoreGo.transform, snoreZ));
        log.Add("가방 동작 확인: 씬 4 Play 중 [Snore] 가방 로그로 (에디터 측정은 동작이 안 들어가서 뺌)");
        // 시작 전엔 꺼 둠 (오프닝 동안 보이지 않게) — 씬 진행이 씬 3·4에서 켬
        foreach (var g in new[] { snoreGo, bagGo, neckGo }) { Undo.RecordObject(g, "hide"); g.SetActive(false); }
        EditorSceneManager.MarkSceneDirty(car.gameObject.scene);
        Selection.activeGameObject = puzzleGo;
        Debug.Log("[Subway Setup] 49 완료 —\n  " + string.Join("\n  ", log) + "\nCtrl+S → Play → 3 키(씬 3: 모브 둘), 4 키(씬 4). 씬 4 테스트 키: H 고개 · J 양 다리 · K 왼다리 · L 오른다리 · N 해결");
    }

    // ───────── 12/01 3차: 시작 동작(코골이) 첫 장면에서 무릎·발목 뼈가 몸 가운데(z)에서 +z(기둥 쪽)로 얼마나 나오나 (다리 두께 6cm 더함)
    static float KneeReach(Transform car, GameObject go, float z)
    {
        var clip = StateClip("Snore_Noise", null); if (clip == null) return float.NaN;
        var bones = new[] { "shin.L", "shin.R", "foot.L", "foot.R" }.Select(n => FindIn(go.transform, n)).Where(t => t != null).ToList();
        if (bones.Count < 2) return float.NaN;
        float maxZ = float.MinValue;
        AnimationMode.StartAnimationMode();
        try
        {
            AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(go, clip, 0f); AnimationMode.EndSampling();
            foreach (var b in bones) maxZ = Mathf.Max(maxZ, car.InverseTransformPoint(b.position).z);
        }
        finally { if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode(); }
        float r = maxZ - z + 0.06f;
        return r > 0.05f && r < 0.7f ? r : float.NaN;
    }
    // ───────── 12/01 3차: 해결 뒤 '조용히 잠'(Calm) 동작에서 두 무릎 사이가 거의 다 좁혀진 첫 시점(초)
    static float CalmLegsClosed(Transform car, GameObject go, List<string> log)
    {
        var clip = StateClip("Snore_Noise", "Calm");
        var kl = FindIn(go.transform, "shin.L"); var kr = FindIn(go.transform, "shin.R");
        if (clip == null || kl == null || kr == null) { log.Add("⚠ 해결 뒤 동작 시작 시점을 못 잼 (처음부터)"); return 0f; }
        var ds = new List<float>(); int n = Mathf.Max(10, Mathf.CeilToInt(clip.length / 0.05f));
        AnimationMode.StartAnimationMode();
        try
        {
            for (int i = 0; i <= n; i++)
            {
                AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(go, clip, clip.length * i / n); AnimationMode.EndSampling();
                Vector3 a = car.InverseTransformPoint(kl.position), b = car.InverseTransformPoint(kr.position);
                ds.Add(new Vector2(a.x - b.x, a.z - b.z).magnitude);
            }
        }
        finally { if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode(); }
        float min = ds.Min(), first = ds[0]; int at = ds.FindIndex(d => d <= min + 0.015f);
        float t = Mathf.Min(clip.length * at / n, clip.length * 0.85f);
        log.Add($"해결 뒤 동작 Calm({clip.length:F1}초): 무릎 사이 처음 {first * 100f:F0}cm → 가장 좁을 때 {min * 100f:F0}cm, {t:F2}초부터 재생 (다리가 다시 벌어지지 않게)");
        return t;
    }

    // ───────── 12/03: '불편'(Annoyed) 동작에서 무릎·머리가 첫 장면보다 가장 많이 움직인(=몸을 가장 많이 돌린) 시점(초)
    static float AnnoyedPeak(Transform car, GameObject go, string model, List<string> log)
    {
        var clip = StateClip(model, "Annoyed");
        var parts = new[] { "shin.L", "shin.R", "spine.006", "mixamorig:LeftLeg", "mixamorig:RightLeg", "mixamorig:Head" }.Select(bn => FindIn(go.transform, bn)).Where(bt => bt != null).ToList();
        if (clip == null || parts.Count < 2) { log.Add($"⚠ {go.name}: 불편 자세 시점을 못 잼 (첫 장면 사용)"); return -1f; }
        int n = Mathf.Max(10, Mathf.CeilToInt(clip.length / 0.05f));
        var first = new List<Vector3>(); float best = 0f, bestT = 0f, last = 0f;
        bool was = go.activeSelf; go.SetActive(true);
        AnimationMode.StartAnimationMode();
        try
        {
            for (int i = 0; i <= n; i++)
            {
                float t = clip.length * i / n;
                AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(go, clip, t); AnimationMode.EndSampling();
                var pts = parts.Select(pt => car.InverseTransformPoint(pt.position)).ToList();
                if (i == 0) { first = pts; continue; }
                float d = 0f; for (int k = 0; k < pts.Count; k++) d += Vector3.Distance(pts[k], first[k]);
                if (d > best) { best = d; bestT = t; }
                last = d;
            }
        }
        finally { if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode(); go.SetActive(was); }
        log.Add($"{go.name}: 불편 동작({clip.length:F1}초) 중 몸을 가장 많이 돌린 시점 {bestT:F2}초 (첫 장면 대비 {best * 100f:F0}cm, 끝 장면 {last * 100f:F0}cm) → 씬 4 시작부터 이 자세");
        return bestT;
    }

    // ───────── 12/03: 눈 뜬 무표정 몸 — @Calm 파일(=조원 unSnoring.fbx)의 몸 메시를 지금 아저씨 뼈대에 붙임 (처음엔 꺼 둠)
    const string NoiseDir = "Assets/_Project/Models/Characters/Snore/Snore_Noise";
    const string AwakeTexSrc = "_Incoming/Model_1129/코골이/코골이/unSnoring_Baked.png";
    static string AddAwakeBody(GameObject noise)
    {
        string texPath = NoiseDir + "/Snore_Noise_AwakeBake.png", matPath = NoiseDir + "/Snore_Noise_Awake_Mat.mat", fbxPath = NoiseDir + "/Snore_Noise@Calm.fbx";
        // 텍스처: 원본을 복사하고 지금 몸 텍스처와 같은 가져오기 설정(Quest 압축 등)
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) == null)
        {
            if (!System.IO.File.Exists(AwakeTexSrc)) return "⚠ 눈 뜬 모델 텍스처(" + AwakeTexSrc + ")를 못 찾음";
            System.IO.File.Copy(AwakeTexSrc, texPath, true); AssetDatabase.ImportAsset(texPath);
            var srcTi = AssetImporter.GetAtPath(NoiseDir + "/Snore_Noise_Bake.png") as TextureImporter; var ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (srcTi != null && ti != null)
            {
                ti.maxTextureSize = srcTi.maxTextureSize; ti.sRGBTexture = srcTi.sRGBTexture; ti.mipmapEnabled = srcTi.mipmapEnabled;
                foreach (var plat in new[] { "Android", "Standalone" }) { var ps = srcTi.GetPlatformTextureSettings(plat); ps.name = plat; ti.SetPlatformTextureSettings(ps); }
                ti.SaveAndReimport();
            }
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        // 재질: 지금 몸 재질을 복사해 텍스처만 바꿈
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            var baseMat = AssetDatabase.LoadAssetAtPath<Material>(NoiseDir + "/Snore_Noise_Mat.mat");
            mat = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        if (tex != null) { if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex); mat.mainTexture = tex; EditorUtility.SetDirty(mat); }
        // 몸 메시: @Calm 파일 안의 몸
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        var src = fbx != null ? fbx.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
        var sleep = noise.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name != "AwakeBody");
        if (src == null || sleep == null) return "⚠ 눈 뜬 모델 몸(@Calm 파일)을 못 찾음";
        var byName = new Dictionary<string, Transform>();
        foreach (var t in noise.GetComponentsInChildren<Transform>(true)) if (!byName.ContainsKey(t.name)) byName[t.name] = t;
        var bones = new Transform[src.bones.Length]; int missing = 0;
        for (int i = 0; i < bones.Length; i++) { if (src.bones[i] != null && byName.TryGetValue(src.bones[i].name, out var b)) bones[i] = b; else missing++; }
        if (missing > 0) return $"⚠ 눈 뜬 모델 뼈 {missing}개를 지금 뼈대에서 못 찾음 — 바꿔 끼우기 안 함";
        var go = new GameObject("AwakeBody"); go.transform.SetParent(sleep.transform.parent, false);
        go.transform.localPosition = src.transform.localPosition; go.transform.localRotation = src.transform.localRotation; go.transform.localScale = src.transform.localScale;
        var smr = go.AddComponent<SkinnedMeshRenderer>();
        smr.sharedMesh = src.sharedMesh; smr.sharedMaterials = new[] { mat }; smr.bones = bones;
        smr.rootBone = src.rootBone != null && byName.TryGetValue(src.rootBone.name, out var rb) ? rb : sleep.rootBone;
        smr.updateWhenOffscreen = true; smr.enabled = false;
        var fs = noise.GetComponent<FaceSwap>(); if (fs == null) fs = noise.AddComponent<FaceSwap>();
        fs.sleepBody = sleep; fs.awakeBody = smr;
        return $"눈 뜬 무표정 몸(AwakeBody, 정점 {src.sharedMesh.vertexCount}) 준비 — 해결 뒤 '조용히 잠'으로 바뀔 때 바꿔 끼움 · 텍스처 {(tex != null ? "OK" : "⚠ 없음")}";
    }

    // ───────── 크기: 엉덩이(spine) → 머리(spine.006) 뼈를 하나씩 이은 길이 (자세와 상관없음)
    static float Chain(Transform root)
    {
        var head = FindIn(root, "spine.006", "mixamorig:Head"); var hips = FindIn(root, "spine", "mixamorig:Hips");
        if (head == null || hips == null) return float.NaN;
        float L = 0f; for (var t = head; t != null && t != hips; t = t.parent) { if (t.parent == null) return float.NaN; L += Vector3.Distance(t.position, t.parent.position); }
        return L;
    }

    // ───────── 앉히기: 시작 동작 첫 장면에서 보이는 몸의 엉덩이 아랫면·가운데를 잼
    static string FitToSeat(Transform car, GameObject go, string model, float side, float z)
    {
        var seat = SubwaySeatFinder.Find(car, side, z);
        if (!seat.found) { var m = SubwaySeatFinder.Find(car, -side, z); if (m.found) { seat.height = m.height; seat.local = new Vector3(-m.local.x, 0f, z); seat.found = true; } }
        var clip = StateClip(model, null);
        var hips = FindIn(go.transform, "spine", "mixamorig:Hips");
        if (clip == null || hips == null) return "⚠ 앉히기 실패(동작·엉덩이 뼈 없음)";
        Vector3 delta;
        AnimationMode.StartAnimationMode();
        try
        {
            AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(go, clip, 0f); AnimationMode.EndSampling();
            var pts = BodyPoints(go);
            Vector3 hp = hips.position;
            var near = pts.Where(p => p.y < hp.y && new Vector2(p.x - hp.x, p.z - hp.z).magnitude < 0.16f).Select(p => p).ToList();
            if (near.Count < 20) return "⚠ 엉덩이 아래 몸을 못 찾음";
            var ys = near.Select(p => p.y).OrderBy(y => y).ToList();
            float low = ys[Mathf.Min(ys.Count - 1, ys.Count / 25)];   // 아래 4% (가방·손이 섞여도 덜 흔들림)
            var bottom = near.Where(p => p.y < low + 0.04f).ToList();
            Vector3 c = bottom.Aggregate(Vector3.zero, (a, b) => a + b) / bottom.Count;
            Vector3 cl = car.InverseTransformPoint(c);
            float topY = seat.height;
            Vector3 wantL = new Vector3(seat.local.x + side * ButtBack, topY - SeatSink, cl.z);
            Vector3 haveL = new Vector3(cl.x, car.InverseTransformPoint(new Vector3(c.x, low, c.z)).y, cl.z);
            delta = car.TransformVector(wantL - haveL);
        }
        finally { if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode(); }
        go.transform.position += delta;
        return $"엉덩이를 의자 위에 (옮김 {car.InverseTransformVector(delta).ToString("F3")}{(seat.found ? "" : ", ⚠ 의자 못 찾음")})";
    }
    static List<Vector3> BodyPoints(GameObject go, Material only = null)
    {
        var pts = new List<Vector3>(); var mesh = new Mesh();
        foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            smr.BakeMesh(mesh, true);
            var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            var v = mesh.vertices;
            if (only == null) { foreach (var p in v) pts.Add(m.MultiplyPoint3x4(p)); continue; }
            var mats = smr.sharedMaterials;
            for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
                if (mats[s] == only) foreach (var i in mesh.GetTriangles(s).Distinct()) pts.Add(m.MultiplyPoint3x4(v[i]));
        }
        Object.DestroyImmediate(mesh);
        return pts;
    }
    static AnimationClip StateClip(string model, string state)
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(SubwayNpcKit.Ctrl(model)); if (ctrl == null) return null;
        var sm = ctrl.layers[0].stateMachine;
        var st = state == null ? sm.defaultState : sm.states.Select(x => x.state).FirstOrDefault(x => x.name == state);
        var motion = st != null ? st.motion : null;
        if (motion is BlendTree tree && tree.children.Length > 0) motion = tree.children[0].motion;
        return motion as AnimationClip;
    }

    // ───────── 확인: 아저씨 무릎 근처(벌린 다리 범위)에 봉·물체가 있나
    static string PoleProbe(Transform car, Transform snorer, float snoreZ)
    {
        Vector3 c = car.TransformPoint(new Vector3(car.InverseTransformPoint(snorer.position).x + 0.35f, 0.5f, snoreZ));
        var b = new Bounds(c, car.rotation * new Vector3(0.5f, 0.5f, 0.8f));
        var hits = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Where(r => r.enabled && !(r is SkinnedMeshRenderer) && r.bounds.size.magnitude < 3f && r.bounds.Intersects(b) && r.GetComponentInParent<NpcReactor>() == null)
            .Select(r => r.name).Distinct().Take(6).ToList();
        return hits.Count == 0 ? "아저씨 무릎 앞(벌린 다리 범위)에 봉·물체 없음" : "⚠ 아저씨 무릎 앞에 물체: " + string.Join(", ", hits) + " — 겹치면 알려 주세요";
    }

    // ───────── 확인: 가방 모브 '불편'(Annoyed) 동작에서 가방이 어떻게 움직이나
    static string BagMotion(Transform car, GameObject bag, GameObject snorer)
    {
        Material bagMat = null;
        foreach (var smr in bag.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            foreach (var m in smr.sharedMaterials)
                if (m != null && (m.name.Contains("09cb2a7a") || m.mainTexture != null && m.mainTexture.name.Contains("_Bag"))) bagMat = m;
        if (bagMat == null) return "가방 동작 확인: ⚠ 가방 재질을 못 찾음 (가방이 몸과 같은 재질)";
        var clip = StateClip("Snore_Mob1_Bag", "Annoyed"); var sClip = StateClip("Snore_Noise", "Snore");
        if (clip == null) return "가방 동작 확인: ⚠ Annoyed 동작 없음";
        bool wasOn = bag.activeSelf, sOn = snorer.activeSelf; bag.SetActive(true); snorer.SetActive(true);
        var kneeL = FindIn(snorer.transform, "shin.L"); var kneeR = FindIn(snorer.transform, "shin.R");
        var cs = new List<Vector3>(); float minKnee = float.MaxValue;
        AnimationMode.StartAnimationMode();
        try
        {
            for (int i = 0; i <= 10; i++)
            {
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(bag, clip, clip.length * i / 10f);
                if (sClip != null) AnimationMode.SampleAnimationClip(snorer, sClip, 0f);
                AnimationMode.EndSampling();
                var pts = BodyPoints(bag, bagMat); if (pts.Count == 0) continue;
                var c = pts.Aggregate(Vector3.zero, (a, b) => a + b) / pts.Count; cs.Add(c);
                foreach (var k in new[] { kneeL, kneeR }) if (k != null) minKnee = Mathf.Min(minKnee, pts.Min(p => Vector3.Distance(p, k.position)));
            }
        }
        finally { if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode(); bag.SetActive(wasOn); snorer.SetActive(sOn); }
        if (cs.Count == 0) return "가방 동작 확인: ⚠ 가방 정점 없음";
        float move = 0f; foreach (var a in cs) foreach (var b in cs) move = Mathf.Max(move, Vector3.Distance(a, b));
        var first = car.InverseTransformPoint(cs[0]); var far = cs.OrderBy(x => -Vector3.Distance(x, cs[0])).First();
        var dz = car.InverseTransformPoint(far).z - first.z;
        return $"가방 동작 확인: 불편 동작 {clip.length:F1}초 동안 가방이 최대 {move * 100f:F0}cm 움직임 (아저씨 쪽(+z)으로 {dz * 100f:F0}cm) · 가방~아저씨 무릎 가장 가까울 때 {minKnee * 100f:F0}cm";
    }

    static Transform FindT(Transform pivot, string n) { foreach (Transform t in pivot) if (t.name == n) return t; return null; }
    static Transform FindIn(Transform root, params string[] names)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) foreach (var n in names) if (t.name == n) return t;
        return null;
    }
}
