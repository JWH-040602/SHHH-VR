using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 21단계 (10/27 갱신): 소음 빌런 #1 '의자에 앉아 휴대폰 소리 크게 보는 사람'
///  · NPC_PhoneVillain: +X쪽 의자(앞뒤 seatZ)에 앉아 통로를 봄. 동작 Texting → Scared → SittingAngry → SittingIdle
///  · Prop_Smartphone: 시작 시 NPC 오른손에 쥐어짐. 잡기 기능 + 뉴스 소리(폰 스피커처럼 얇게) + 바닥에 세게 부딪히면 꺼짐
public static class SubwayPhoneVillainSetup
{
    const string NpcFbx = "Assets/_Project/Models/Characters/Seller/Seller_Mob2_Grandpa/Seller_Mob2_Grandpa.fbx";
    const string AnimDir = "Assets/_Project/Models/Characters/Seller/Seller_Mob2_Grandpa/Anims";
    const string PhoneFbx = "Assets/_Project/Models/Props/Phone/Smartphone/Smartphone.fbx";
    const string ControllerPath = "Assets/_Project/Animations/PhoneVillain.controller";
    const string NoiseClip = "Assets/_Project/AudioSFX/Subway/NewsAnchor.mp3";
    const string HitClip = "Assets/_Project/AudioSFX/Subway/FallingObject.mp3";
    public const float SeatSide = 1f, SeatZ = 2.45f;   // NPC 자리 (+X쪽 의자) — 10/27: 2.0은 가운데 세로봉과 겹쳐 0.45m 옆으로
    const float SitBack = 0.12f;   // 의자 깊이 가운데보다 등받이 쪽으로 (기대 앉게)

    [MenuItem("Tools/Subway Setup/21. 휴대폰 빌런 배치 (보존용 — 새 모델 오면 경로 바꿔 사용)")]
    public static void Run()
    {
        var car = GameObject.Find("SubwayCar_Root");
        if (car == null) { Debug.LogError("[Subway Setup] SubwayCar_Root 필요"); return; }
        var pivot = car.transform.Find("SwayPivot"); if (pivot == null) pivot = car.transform;

        foreach (var n in new[] { "NPC_PhoneVillain", "Prop_Smartphone" })
        { var t = pivot.Find(n); if (t != null) Undo.DestroyObjectImmediate(t.gameObject); }
        foreach (var go in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                     .Where(t => t.parent == null && (t.name == "Speaker_New" || t.name == "Seller_Mob2_Grandpa" || t.name == "Smartphone")).Select(t => t.gameObject).ToList())
            Undo.DestroyObjectImmediate(go);

        // ── 자리
        var seat = SubwaySeatFinder.Find(car.transform, SeatSide, SeatZ);
        if (!seat.found)   // 이쪽 의자 충돌면을 못 찾으면 맞은편 의자를 좌우 대칭으로 사용 (객차는 좌우 대칭)
        {
            var mirror = SubwaySeatFinder.Find(car.transform, -SeatSide, SeatZ);
            if (mirror.found) { seat.local = new Vector3(-mirror.local.x, 0f, SeatZ); seat.height = mirror.height; seat.found = true; }
        }

        // ── NPC
        var npcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NpcFbx);
        if (npcPrefab == null) { Debug.LogError("[Subway Setup] " + NpcFbx + " 없음 — 메뉴 20 먼저"); return; }
        var npc = (GameObject)PrefabUtility.InstantiatePrefab(npcPrefab, pivot);
        npc.name = "NPC_PhoneVillain";
        Undo.RegisterCreatedObjectUndo(npc, "npc");
        npc.transform.position = car.transform.TransformPoint(seat.local + new Vector3(SeatSide * SitBack, 0f, 0f));
        npc.transform.localPosition = new Vector3(SeatSide * 0.823f, 0.12f, SeatZ);   // 10/27 지우가 Play로 맞춘 값 (등받이에 기대고 엉덩이가 의자 위)
        npc.transform.rotation = car.transform.rotation * Quaternion.LookRotation(new Vector3(seat.faceSign, 0f, 0f));
        var anim = npc.GetComponent<Animator>(); if (anim == null) anim = npc.AddComponent<Animator>();
        string ctrlMsg;
        anim.runtimeAnimatorController = MakeController(out ctrlMsg);
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var cap = npc.AddComponent<CapsuleCollider>();     // 플레이어가 몸을 통과하지 못하게 (앉은 몸통)
        cap.center = new Vector3(0f, 0.75f, 0.05f); cap.height = 1.2f; cap.radius = 0.22f;

        // ── 휴대폰 (시작하면 PhoneVillain이 손에 쥐어 줌)
        var phonePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PhoneFbx);
        if (phonePrefab == null) { Debug.LogError("[Subway Setup] " + PhoneFbx + " 없음 — 메뉴 20 먼저"); return; }
        var phone = (GameObject)PrefabUtility.InstantiatePrefab(phonePrefab, pivot);
        phone.name = "Prop_Smartphone";
        Undo.RegisterCreatedObjectUndo(phone, "phone");
        phone.transform.position = npc.transform.TransformPoint(new Vector3(0f, 0.95f, 0.3f));
        phone.transform.rotation = npc.transform.rotation;
        var rends = phone.GetComponentsInChildren<Renderer>();
        var b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);
        var box = phone.AddComponent<BoxCollider>();
        box.center = phone.transform.InverseTransformPoint(b.center);
        var ls = phone.transform.InverseTransformVector(b.size);
        box.size = new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z));
        var rb = phone.AddComponent<Rigidbody>();
        rb.mass = 0.2f; rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        var src = phone.AddComponent<AudioSource>();
        var noise = phone.AddComponent<NoiseSource>();
        noise.loopClip = AssetDatabase.LoadAssetAtPath<AudioClip>(NoiseClip);
        noise.silencedClip = AssetDatabase.LoadAssetAtPath<AudioClip>(HitClip);
        noise.volume = 1f; noise.maxDistance = 7f; noise.silenceOnImpact = true; noise.impactSpeed = 5f;   // 10/27: 그냥 떨어뜨리면(약 4m/s) 안 꺼지고, 내던져야 꺼짐
        // 폰 스피커 소리처럼: 저음·고음을 깎아 얇고 찢어지게
        var hp = phone.AddComponent<AudioHighPassFilter>(); hp.cutoffFrequency = 450f;
        var lp = phone.AddComponent<AudioLowPassFilter>(); lp.cutoffFrequency = 6500f;
        var dist = phone.AddComponent<AudioDistortionFilter>(); dist.distortionLevel = 0.12f;

        var villain = npc.AddComponent<PhoneVillain>();
        villain.phone = rb; villain.phoneNoise = noise;
        villain.snatchVoice = new[] { AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/AudioSFX/Subway/MaleHurt.mp3") };    // 뺏길 때 (임시 음원)
        villain.angryVoice = new[] { AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/AudioSFX/Subway/MaleHurt2.mp3") };   // 폰이 바닥에 떨어질 때 (임시 음원)
        string grabMsg = AddGrab(phone, rb);

        EditorSceneManager.MarkSceneDirty(car.scene);
        Selection.activeGameObject = npc;
        Debug.Log($"[Subway Setup] 21 완료 — NPC_PhoneVillain: {(SeatSide > 0 ? "+X" : "-X")}쪽 의자 z={SeatZ}m {(seat.found ? $"(의자 높이 {seat.height:F2}m 찾음)" : "(⚠ 의자 못 찾음 — 기본 위치)")} · {ctrlMsg} · 폰: {grabMsg}\n" +
                  "테스트: Play → NPC_PhoneVillain의 PhoneVillain ⋮ → '테스트 1: 뺏기' → '테스트 2: 바닥에 던지기'. 엉덩이가 의자에 묻히거나 뜨면 NPC Y 위치만 조절. Ctrl+S");
    }

    // 10/27: 아래층(Base) = 앉아서 폰 보는 자세(Texting)를 계속 재생 → 엉덩이·다리는 항상 의자 위에 고정
    //        위층(Upper, 상체만) = 놀람·화남·체념 동작 → 허리 위만 움직여 앞뒤로 흔들리거나 의자에서 빠지지 않음
    static RuntimeAnimatorController MakeController(out string msg)
    {
        System.IO.Directory.CreateDirectory("Assets/_Project/Animations");
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null) AssetDatabase.DeleteAsset(ControllerPath);
        var ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimationClip Clip(string n) => AssetDatabase.LoadAssetAtPath<AnimationClip>($"{AnimDir}/{n}.anim");   // 메뉴 20이 만든 경로 맞춘 사본
        var found = new System.Collections.Generic.List<string>();

        var baseSm = ac.layers[0].stateMachine;
        var texting = baseSm.AddState("Texting"); texting.motion = Clip("Texting"); if (texting.motion != null) found.Add("Texting");
        baseSm.defaultState = texting;

        ac.AddLayer("Upper");
        var layers = ac.layers;
        layers[1].avatarMask = MakeUpperMask();
        layers[1].defaultWeight = 0f;   // 시청 중엔 0 → 반응 시작 때 PhoneVillain이 1로 올림
        layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
        ac.layers = layers;
        var up = ac.layers[1].stateMachine;
        var empty = up.AddState("Empty"); up.defaultState = empty;
        AnimatorState S(string n) { var st = up.AddState(n); st.motion = Clip(n); if (st.motion != null) found.Add(n); return st; }
        var scared = S("Scared"); S("SittingAngry"); S("SittingIdle");
        var angry = System.Array.Find(up.states, x => x.state.name == "SittingAngry").state;
        var t = scared.AddTransition(angry); t.hasExitTime = true; t.exitTime = 0.95f; t.duration = 0.4f;   // 놀란 뒤 → 씩씩댐
        AssetDatabase.SaveAssets();
        msg = found.Count == 4 ? "동작 4개 연결(하체 고정·상체 반응)" : $"⚠ 동작 {found.Count}/4개만 연결({string.Join(",", found)}) — 메뉴 20 먼저";
        return ac;
    }

    const string MaskPath = "Assets/_Project/Animations/PhoneVillain_Upper.mask";
    static AvatarMask MakeUpperMask()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(NpcFbx);
        var paths = new System.Collections.Generic.List<string>();
        void Walk(Transform t, string p) { foreach (Transform c in t) { string cp = p == "" ? c.name : p + "/" + c.name; paths.Add(cp); Walk(c, cp); } }
        Walk(model.transform, "");
        var mask = new AvatarMask();
        mask.transformCount = paths.Count;
        for (int i = 0; i < paths.Count; i++)
        {
            mask.SetTransformPath(i, paths[i]);
            mask.SetTransformActive(i, paths[i].Contains("/spine.002"));   // 가슴(spine.002)부터 위: 가슴·어깨·팔·목·머리
        }
        if (AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskPath) != null) AssetDatabase.DeleteAsset(MaskPath);
        AssetDatabase.CreateAsset(mask, MaskPath);
        return mask;
    }

    static string AddGrab(GameObject phone, Rigidbody rb)
    {
        Type T(string n) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(n)).FirstOrDefault(t => t != null);
        var grabbableT = T("Oculus.Interaction.Grabbable");
        var grabT = T("Oculus.Interaction.GrabInteractable");
        var handT = T("Oculus.Interaction.HandGrab.HandGrabInteractable");
        if (grabbableT == null || handT == null)
            return "⚠ 잡기 기능 자동 추가 실패 → Prop_Smartphone 우클릭 → Interaction SDK → Add Grab Interaction";
        var g = phone.AddComponent(grabbableT);
        int ok = Set(g, "_rigidbody", rb) + Set(g, "_targetTransform", phone.transform);
        SetBool(g, "_throwWhenUnselected", true); SetBool(g, "_forceKinematicDisabled", true);   // 놓으면 던져지도록 (손에 쥐어 줄 때 고정 상태였어도)
        if (grabT != null)
        {
            var gi = new GameObject("GrabInteractable"); gi.transform.SetParent(phone.transform, false);
            var c = gi.AddComponent(grabT); ok += Set(c, "_rigidbody", rb) + Set(c, "_pointableElement", g);
        }
        var hi = new GameObject("HandGrabInteractable"); hi.transform.SetParent(phone.transform, false);
        var h = hi.AddComponent(handT); ok += Set(h, "_rigidbody", rb) + Set(h, "_pointableElement", g);
        return ok >= 5 ? "잡기·던지기 기능 추가됨" : $"⚠ 잡기 기능 일부 연결 실패({ok}/6) → 콘솔 보내 주세요";
    }

    static int Set(Component c, string field, UnityEngine.Object v)
    {
        var so = new SerializedObject(c); var p = so.FindProperty(field);
        if (p == null) return 0;
        p.objectReferenceValue = v; so.ApplyModifiedPropertiesWithoutUndo(); return 1;
    }
    static void SetBool(Component c, string field, bool v)
    {
        var so = new SerializedObject(c); var p = so.FindProperty(field);
        if (p != null) { p.boolValue = v; so.ApplyModifiedPropertiesWithoutUndo(); }
    }
}
