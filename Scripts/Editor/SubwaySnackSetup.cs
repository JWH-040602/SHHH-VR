using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 24·25단계 (11/12): NPC 배치 — 의자에 앉히고(엉덩이를 의자 위에 자동으로 맞춤) 반응 틀(NpcReactor) 연결
///  24. 과자 소음원 세트: 학생(가운데) + 책 모브(오른쪽 끝) + 흰옷 모브(왼쪽), 임시 과자봉지·책 소품, SnackVillain
///  25. 잡상인 모브: 임산부(앉음) + 할아버지(앉음, 서 있는 동작은 조원 수정본 오면)
///  자리 바꾸기: 아래 z 값(객차 앞뒤 위치, m)만 고치고 메뉴 다시 실행. 좌석 z 범위: -3.04~-0.96, 0.96~3.04 (z=±2.0엔 기둥)
public static class SubwaySnackSetup
{
    // 과자 세트: 플레이어(-X쪽 z=1.45) 맞은편 +X쪽 의자. 학생 기준 오른쪽(봉지 든 손 쪽, +z) = 책 모브, 왼쪽(-z) = 흰옷 모브
    public const float SnackSide = 1f, StudentZ = 2.24f, BookZ = 2.75f, WhiteZ = 1.75f;   // 11/12: 0.3m 간격은 몸이 겹쳐서 넓힘. 흰옷은 기둥(2.0) 건너편
    // 잡상인 모브
    public const float StudentRaise = 0.04f;   // 11/21
    public const float PregnantSide = 1f, PregnantZ = -1.62f,   /* 11/21: -1.50 → -1.62 (씬 3 플레이어 좌석과 간격) */   /* 11/12: 기둥(-2.0)과 문 쪽 칸막이(-1.0) 사이 */ GrandpaSide = -1f, GrandpaZ = -2.60f;

    const string MatDir = "Assets/_Project/Materials/Snack";
    const string BagFbx = "Assets/_Project/Models/Props/Snack/Prop_SnackBag/Prop_SnackBag.fbx";
    const string CookieFbx = "Assets/_Project/Models/Props/Snack/Prop_Cookie/Prop_Cookie.fbx";

    [MenuItem("Tools/Subway Setup/28. 과자 새 모델 반영 (봉지·과자 1개·놀람·몰래 먹기) + 24 다시")]
    public static void RunSnackUpdate()
    {
        var log = new System.Collections.Generic.List<string>
        {
            SubwayNpcKit.ImportProp(BagFbx, "Assets/_Project/Models/Props/Snack/Prop_SnackBag/Prop_SnackBag_Bake.png", 0.30f),
            SubwayNpcKit.ImportProp(CookieFbx, "Assets/_Project/Models/Props/Snack/Prop_Cookie/Prop_Cookie_Bake.png", 0.045f),
            SubwayNpcKit.ImportCharacter(SubwayNpcKit.Get("Snack_Noise_Student")),
            SubwayNpcKit.ImportCharacter(SubwayNpcKit.Get("Snack_Mob2_White")),   // 11/14: 웃음(Calm) 한 번만
        };
        AssetDatabase.SaveAssets();
        Debug.Log("[Subway Setup] 28 가져오기 —\n  " + string.Join("\n  ", log));
        RunSnack();
    }
    const string Sfx = "Assets/_Project/AudioSFX/Subway/";

    [MenuItem("Tools/Subway Setup/24. 과자 소음원 배치 (학생·책 모브·흰옷 모브)")]
    public static void RunSnack()
    {
        if (!Car(out var car, out var pivot)) return;
        Clear(pivot, "NPC_Snack_Student", "NPC_Snack_Mob1_Book", "NPC_Snack_Mob2_White", "Prop_SnackBag", "Prop_Book");
        // 같은 의자에 있던 휴대폰 빌런(옛 모델)은 끔 — 새 휴대폰 소음원 모델 오면 메뉴 20·21로 다시
        foreach (var n in new[] { "NPC_PhoneVillain", "Prop_Smartphone" }) { var t = pivot.Find(n); if (t != null && t.gameObject.activeSelf) { Undo.RecordObject(t.gameObject, "off"); t.gameObject.SetActive(false); } }

        var log = new System.Collections.Generic.List<string>();
        var student = PlaceSeated(car, pivot, "Snack_Noise_Student", "NPC_Snack_Student", SnackSide, StudentZ, log, hipUp: 0.10f + StudentRaise);   // 11/21: 패딩이 의자에 겹쳐서 올림
        var mBook = PlaceSeated(car, pivot, "Snack_Mob1_Book", "NPC_Snack_Mob1_Book", SnackSide, BookZ, log);
        var mWhite = PlaceSeated(car, pivot, "Snack_Mob2_White", "NPC_Snack_Mob2_White", SnackSide, WhiteZ, log);
        if (student == null || mBook == null || mWhite == null) { Debug.LogError("[Subway Setup] 24 실패 — 메뉴 23 먼저\n  " + string.Join("\n  ", log)); return; }

        System.IO.Directory.CreateDirectory(MatDir);
        var crumbMat = Mat("Snack_Crumb_Mat", new Color(0.96f, 0.55f, 0.12f), 0.35f);
        crumbMat.SetFloat("_Cull", 0f);   // 울퉁불퉁 조각이 어느 쪽에서 봐도 보이게
        var bagMat = Mat("Prop_SnackBag_Temp_Mat", new Color(0.88f, 0.28f, 0.10f), 0.55f);

        // 임시 과자봉지 (조원 수정본 오면 Visual만 교체)
        var bag = new GameObject("Prop_SnackBag"); Undo.RegisterCreatedObjectUndo(bag, "bag");
        bag.transform.SetParent(pivot, false);
        var mouth = new GameObject("Mouth").transform; mouth.SetParent(bag.transform, false); mouth.localPosition = new Vector3(0f, 0.11f, 0f);
        var bagFbx = AssetDatabase.LoadAssetAtPath<GameObject>(BagFbx);
        if (bagFbx != null)   // 11/14 조원 Cheetos_Deci (원점이 97cm 아래라 가운데로 옮김, 입구 = 윗면)
        {
            var vis = (GameObject)PrefabUtility.InstantiatePrefab(bagFbx, bag.transform); vis.name = "Visual";
            vis.transform.localPosition = Vector3.zero; vis.transform.localRotation = Quaternion.identity;
            var rs = vis.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                vis.transform.position += bag.transform.position - b.center;
                mouth.localPosition = new Vector3(0f, b.extents.y * 0.9f, 0f);
            }
        }
        else
        {
            var vis = GameObject.CreatePrimitive(PrimitiveType.Cube); vis.name = "Visual_Temp";
            UnityEngine.Object.DestroyImmediate(vis.GetComponent<Collider>());
            vis.transform.SetParent(bag.transform, false); vis.transform.localScale = new Vector3(0.15f, 0.22f, 0.05f);
            vis.GetComponent<Renderer>().sharedMaterial = bagMat;
        }
        bag.AddComponent<AudioSource>();
        var crunch = bag.AddComponent<NoiseSource>();
        crunch.loopClip = A("Snack/Snack_Crunch_Loop.wav"); crunch.volume = 1f; crunch.maxDistance = 6f; crunch.silenceOnImpact = false;   // 11/12 조원 과자씹는소리
        var bagHold = bag.AddComponent<PropHolder>();
        bagHold.npc = student.GetComponent<NpcReactor>(); bagHold.mode = PropHolder.Mode.OneHand; bagHold.handBone = "hand.R"; bagHold.otherHandBone = "hand.L";
        bagHold.positionOffset = new Vector3(0.08f, 0.09f, 0.08f); bagHold.eulerOffset = new Vector3(4f, 9f, -110f);   // 11/14 지우가 Play로 맞춘 값 (먹는 중)   // 11/12 조원 확인: 봉지 오른손, 집어먹는 손 왼손
        bag.transform.position = student.transform.position + Vector3.up * 0.9f;

        // 책 (책 모브 두 손 사이)
        var bookPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SubwayNpcKit.BookFbx);
        PropHolder bookHold = null;
        if (bookPrefab != null)
        {
            var book = (GameObject)PrefabUtility.InstantiatePrefab(bookPrefab, pivot); book.name = "Prop_Book";
            Undo.RegisterCreatedObjectUndo(book, "book");
            book.transform.position = mBook.transform.position + Vector3.up * 0.9f;
            bookHold = book.AddComponent<PropHolder>();
            bookHold.npc = mBook.GetComponent<NpcReactor>(); bookHold.mode = PropHolder.Mode.OneHand; bookHold.handBone = "hand.R"; bookHold.otherHandBone = "hand.L"; bookHold.autoFit = false;
            bookHold.positionOffset = new Vector3(0.0004337f, 0.216646f, 0.065f); bookHold.eulerOffset = new Vector3(280.9447f, 332.2802f, 220.0296f);   // 11/12 지우가 Play로 맞춘 값   // 11/12: 동작 분석 — 왼손이 책장 넘김, 오른손이 책을 쥠
        }
        else log.Add("⚠ 책 모델 없음");

        var sv = student.AddComponent<SnackVillain>();
        sv.student = student.GetComponent<NpcReactor>(); sv.mobBook = mBook.GetComponent<NpcReactor>(); sv.mobWhite = mWhite.GetComponent<NpcReactor>();
        sv.bag = bagHold; sv.bagMouth = mouth; sv.crunch = crunch; sv.book = bookHold; sv.crumbMaterial = crumbMat;
        // 11/12 조원 사운드: 봉지 바스락 3종, 넣을 때 바스락(쏙 효과음 오면 교체), 몰래 한 입, 모브 한숨
        sv.rustleClips = new[] { A("Snack/Snack_Bag_Rustle_1.wav"), A("Snack/Snack_Bag_Rustle_2.wav"), A("Snack/Snack_Bag_Rustle_3.wav") };
        sv.rustleClip = sv.rustleClips[0]; sv.insertClip = A("Snack/Snack_Bag_Rustle_2.wav"); sv.sneakClip = A("Snack/Snack_Crunch_One.wav");
        sv.sighClip = A("Mob/Mob_Sigh.wav");
        // 11/14 조원 효과음·모델
        sv.collectClip = A("Snack/Snack_Collect.wav"); sv.completeClip = A("Snack/Snack_CookiePop.wav"); sv.insertClip = A("Snack/Snack_Insert.wav");
        sv.rustleClips = new[] { A("Snack/Snack_Bag_Rustle_1.wav"), A("Snack/Snack_Bag_Rustle_2.wav"), A("Snack/Snack_Bag_Rustle_3.wav"), A("Snack/Snack_Bag_Rustle_4.wav") };
        sv.startleClip = A("Snack/Snack_Student_Startle.wav"); sv.laughMale = A("Mob/Mob_Laugh_Male.wav"); sv.laughFemale = A("Mob/Mob_Laugh_Female.wav");
        sv.clothBrushClips = new[] { A("Mob/Cloth_Brush_1.wav"), A("Mob/Cloth_Brush_2.wav"), A("Mob/Cloth_Brush_3.wav"), A("Mob/Cloth_Brush_4.wav") };
        sv.cookieModel = AssetDatabase.LoadAssetAtPath<GameObject>(CookieFbx);
        var stDir = SubwayNpcKit.ModelRoot + "Characters/Snack/Snack_Noise_Student/";
        var cs = SubwayNpcKit.FirstClip(stDir + "Snack_Noise_Student@Surprised.fbx"); if (cs != null) sv.surprisedSeconds = cs.length;
        var cq = SubwayNpcKit.FirstClip(stDir + "Snack_Noise_Student@SneakEat.fbx"); if (cq != null) sv.sneakSeconds = cq.length;
        sv.student.voicePitch = 1.1f; sv.mobBook.voicePitch = 0.88f; sv.mobWhite.voicePitch = 1.08f;
        var flip = mBook.AddComponent<PageFlipSound>();   // 책장 넘기는 손에 맞춰 소리
        flip.npc = sv.mobBook; flip.book = bookHold != null ? bookHold.transform : null;
        flip.clips = new[] { A("Snack/Book_Page_1.wav"), A("Snack/Book_Page_2.wav"), A("Snack/Book_Page_3.wav"), A("Snack/Book_Page_4.wav") };

        EditorSceneManager.MarkSceneDirty(car.gameObject.scene);
        Selection.activeGameObject = student;
        Debug.Log("[Subway Setup] 24 완료 —\n  " + string.Join("\n  ", log) +
                  "\n테스트: Play → NPC_Snack_Student의 SnackVillain ⋮ → '테스트 1: 부스러기 전부 모으기' → '테스트 2: 과자를 봉지에 넣기'. 모브 반응만: 각 NPC의 NpcReactor ⋮. Ctrl+S");
    }

    [MenuItem("Tools/Subway Setup/25. 잡상인 모브 배치 (임산부·할아버지)")]
    public static void RunSellerMobs()
    {
        if (!Car(out var car, out var pivot)) return;
        var log = new System.Collections.Generic.List<string> { SubwayNpcKit.ImportCharacter(SubwayNpcKit.Get("Seller_Mob1_Pregnant")) };   // 임산부 모델·동작 다시 가져오기
        AssetDatabase.SaveAssets();
        Clear(pivot, "NPC_Seller_Mob1_Pregnant", "NPC_Seller_Mob2_Grandpa");
        PlaceSeated(car, pivot, "Seller_Mob1_Pregnant", "NPC_Seller_Mob1_Pregnant", PregnantSide, PregnantZ, log, hipUp: 0.15f, hipBack: -0.04f);   // 의자 앞쪽으로 9cm   // 11/12: 의자에 살짝 묻혀서 +5cm
        PlaceSeated(car, pivot, "Seller_Mob2_Grandpa", "NPC_Seller_Mob2_Grandpa", GrandpaSide, GrandpaZ, log,
                    "Assets/_Project/Models/Characters/Seller/Seller_Mob2_Grandpa/Seller_Mob2_Grandpa.fbx");
        // 평소엔 가만히, 잡상인이 가까이 오면 불편 동작·쳐다봄
        foreach (var n in new[] { "NPC_Seller_Mob1_Pregnant", "NPC_Seller_Mob2_Grandpa" })
        {
            var t = pivot.Find(n); if (t == null) continue;
            var nm = t.GetComponent<NearbyMood>(); if (nm == null) nm = t.gameObject.AddComponent<NearbyMood>();
            nm.sighClip = A("Mob/Mob_Sigh.wav");
            if (n.Contains("Pregnant")) { nm.targetName = "Prop_SellerCart"; nm.radius = 0.9f; }   // 11/15: 임산부는 카트가 가까이 올 때만
            var r = t.GetComponent<NpcReactor>(); if (r != null) r.voicePitch = n.Contains("Grandpa") ? 0.82f : 1.05f;
        }
        EditorSceneManager.MarkSceneDirty(car.gameObject.scene);
        Debug.Log("[Subway Setup] 25 완료 —\n  " + string.Join("\n  ", log) + "\n잡상인 본체·카트는 조원 수정본 오면. Ctrl+S");
    }

    // 잡상인: 할아버지 쪽 끝 연결문 앞 통로에 서서 객차 안쪽을 봄. 카트는 조원 수정본 오면
    public const float SellerX = 0f, SellerFromEndDoor = 0.8f;   // 연결문에서 떨어진 거리(m)

    [MenuItem("Tools/Subway Setup/26. 잡상인 가져오기·배치 (통로에 서 있음, 동작 테스트용)")]
    public static void RunSeller()
    {
        if (!Car(out var car, out var pivot)) return;
        string imp = SubwayNpcKit.ImportCharacter(SubwayNpcKit.Get("Seller_Noise"));
        AssetDatabase.SaveAssets();
        Clear(pivot, "NPC_Seller_Noise");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SubwayNpcKit.Fbx(SubwayNpcKit.Get("Seller_Noise")));
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(SubwayNpcKit.Ctrl("Seller_Noise"));
        if (prefab == null || ctrl == null) { Debug.LogError("[Subway Setup] 26 실패 — " + imp); return; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pivot);
        go.name = "NPC_Seller_Noise"; Undo.RegisterCreatedObjectUndo(go, "seller");
        // 연결문(객차 끝 벽) 찾기: 통로 가운데에서 -Z 쪽으로 광선 (사람·옆문 구간 제외)
        float endZ = -5.5f;
        foreach (var h in Physics.RaycastAll(car.TransformPoint(new Vector3(SellerX, 1.0f, 0f)), -car.forward, 12f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            if (h.distance > 4.6f && h.collider.GetComponentInParent<NpcReactor>() == null) { endZ = car.InverseTransformPoint(h.point).z; break; }
        float SellerZ = endZ + SellerFromEndDoor;
        // 바닥 높이 찾기 (사람 충돌체 제외)
        Vector3 top = car.TransformPoint(new Vector3(SellerX, 1.2f, SellerZ));
        float floorY = car.position.y;
        foreach (var h in Physics.RaycastAll(top, -car.up, 2f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            if (h.collider.GetComponentInParent<NpcReactor>() == null) { floorY = h.point.y; break; }
        go.transform.position = new Vector3(top.x, floorY, top.z);
        go.transform.rotation = car.rotation * Quaternion.LookRotation(Vector3.forward);   // 객차 안쪽(+Z)을 봄
        var anim = go.GetComponent<Animator>(); if (anim == null) anim = go.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var cap = go.AddComponent<CapsuleCollider>(); cap.center = new Vector3(0f, 0.86f, 0f); cap.height = 1.72f; cap.radius = 0.2f;
        var rx = go.AddComponent<NpcReactor>(); rx.startState = "Call";
        EditorSceneManager.MarkSceneDirty(car.gameObject.scene);
        Selection.activeGameObject = go;
        Debug.Log($"[Subway Setup] 26 완료 —\n  {imp}\n  NPC_Seller_Noise: 연결문 z={endZ:F2} 앞 {SellerFromEndDoor}m (z={SellerZ:F2}), 바닥 높이 {floorY:F2}\n" +
                  "동작 바꿔 보기: Play → NPC_Seller_Noise의 NpcReactor에서 '테스트 동작'에 Run/Pant/PushCart/Call 입력 → ⋮ '테스트: 동작 재생'. Ctrl+S");
    }

    // 배치된 NPC·소품의 위치·크기·동작 상태를 Console에 출력 (Play 중에도 실행 가능)
    [MenuItem("Tools/Subway Setup/27. NPC 상태 점검 (Play 중에도 가능)")]
    public static void Diagnose()
    {
        if (!Car(out var car, out var pivot)) return;
        var sb = new System.Text.StringBuilder("[Subway Setup] 27 NPC 점검 " + (Application.isPlaying ? "(Play 중)" : "(편집 중)") + "\n");
        foreach (Transform t in pivot)
        {
            if (!(t.name.StartsWith("NPC_") || t.name.StartsWith("Prop_"))) continue;
            var rs = t.GetComponentsInChildren<Renderer>(true);
            string bnd = "-";
            if (rs.Length > 0)
            {
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                bnd = $"중심 {F(car.InverseTransformPoint(b.center))} 크기 {F(b.size)}";
            }
            var an = t.GetComponent<Animator>();
            string a = "";
            if (an != null)
            {
                a = $" | 아바타 {(an.avatar == null ? "없음" : (an.avatar.isValid ? (an.avatar.isHuman ? "사람형" : "Generic") : "⚠무효"))}";
                if (an.isHuman) { a += $" humanScale {an.humanScale:F2}"; var hp = an.GetBoneTransform(HumanBodyBones.Hips); if (hp != null) a += $" 엉덩이 {F(car.InverseTransformPoint(hp.position))} 엉덩이배율 {hp.lossyScale.x:F3}"; }
                if (Application.isPlaying && an.isActiveAndEnabled) { var ci = an.GetCurrentAnimatorClipInfo(0); if (ci.Length > 0) a += $" 동작 {ci[0].clip.name}"; }
            }
            sb.Append($"  {t.name}{(t.gameObject.activeInHierarchy ? "" : " (꺼짐)")}: 위치 {F(t.localPosition)} 배율 {t.lossyScale.x:F3} | {bnd}{a}\n");
        }
        Debug.Log(sb.ToString());
    }
    static string F(Vector3 v) => $"({v.x:F2},{v.y:F2},{v.z:F2})";

    // 11/15: 잡상인 인터랙션 — 임시 카트(상자) + SellerVillain. 카트 모델 오면 Prop_SellerCart/Visual_Temp만 교체
    [MenuItem("Tools/Subway Setup/30. 잡상인 인터랙션 배치 (임시 카트·선전·뺏기·쫓아오기·내리기)")]
    public static void RunSellerInteraction()
    {
        if (!Car(out var car, out var pivot)) return;
        var sellerT = pivot.Find("NPC_Seller_Noise");
        if (sellerT == null) { Debug.LogError("[Subway Setup] NPC_Seller_Noise 없음 — 메뉴 26 먼저"); return; }
        Clear(pivot, "Prop_SellerCart");
        foreach (var old in sellerT.GetComponents<SellerVillain>()) Undo.DestroyObjectImmediate(old);

        // 임시 카트: 바구니 + 바닥판 + 손잡이(뒤쪽, 높이 0.95m)
        System.IO.Directory.CreateDirectory(MatDir);
        var cartMat = Mat("Prop_SellerCart_Temp_Mat", new Color(0.35f, 0.42f, 0.55f), 0.5f);
        var handleMat = Mat("Prop_SellerCart_Handle_Mat", new Color(0.85f, 0.25f, 0.2f), 0.4f);
        var cart = new GameObject("Prop_SellerCart"); Undo.RegisterCreatedObjectUndo(cart, "cart");
        cart.transform.SetParent(pivot, false);
        var vis = new GameObject("Visual_Temp"); vis.transform.SetParent(cart.transform, false);
        GameObject Box(string n, Vector3 pos, Vector3 size, Material m, PrimitiveType t = PrimitiveType.Cube)
        {
            var g = GameObject.CreatePrimitive(t); g.name = n; UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(vis.transform, false); g.transform.localPosition = pos; g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m; return g;
        }
        Box("Basket", new Vector3(0f, 0.62f, 0f), new Vector3(0.48f, 0.42f, 0.62f), cartMat);
        Box("Base", new Vector3(0f, 0.18f, 0f), new Vector3(0.44f, 0.04f, 0.58f), cartMat);
        foreach (var x in new[] { -0.2f, 0.2f }) foreach (var z in new[] { -0.26f, 0.26f })
            { Box("Leg", new Vector3(x, 0.25f, z), new Vector3(0.03f, 0.5f, 0.03f), cartMat); Box("Wheel", new Vector3(x, 0.05f, z), new Vector3(0.08f, 0.04f, 0.08f), handleMat, PrimitiveType.Cylinder).transform.localRotation = Quaternion.Euler(0f, 0f, 90f); }
        var bar = Box("HandleBar", new Vector3(0f, 0.95f, -0.38f), new Vector3(0.03f, 0.26f, 0.03f), handleMat, PrimitiveType.Cylinder);
        bar.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        var handle = new GameObject("Handle").transform; handle.SetParent(cart.transform, false); handle.localPosition = new Vector3(0f, 0.95f, -0.38f);
        cart.transform.position = sellerT.position + sellerT.forward * 0.62f;
        cart.transform.rotation = sellerT.rotation;

        var sv = Undo.AddComponent<SellerVillain>(sellerT.gameObject);
        sv.seller = sellerT.GetComponent<NpcReactor>(); sv.cart = cart.transform; sv.cartHandle = handle;
        sv.sellTargets = new[] { pivot.Find("NPC_Seller_Mob2_Grandpa"), pivot.Find("NPC_Seller_Mob1_Pregnant") }.Where(t => t != null).ToArray();
        sv.voiceLoop = A("Seller/Seller_Voice_Loop.wav"); sv.startleClip = A("Seller/Seller_Startle.wav"); sv.coughClip = A("Seller/Seller_Cough.wav");
        sv.pantLoop = A("Seller/Seller_Pant_Loop.wav"); sv.footstepLoop = A("Seller/Seller_Footsteps_Loop.wav"); sv.runLoop = A("Seller/Seller_Run_Loop.wav");
        sv.cartRollLoop = A("Seller/Cart_Roll_Loop.wav"); sv.cartBumpClip = A("Seller/Cart_Bump.wav");
        sv.crowdLaughs = new[] { A("Mob/Mob_Laugh_Male.wav"), A("Mob/Mob_Laugh_Female.wav") };
        var rx = sellerT.GetComponent<NpcReactor>(); if (rx != null) { rx.startState = "Push"; rx.voicePitch = 1f; }
        Debug.Log("[Subway Setup] 30 → 32 " + Subway1121Setup.ApplyCartModel(cart.transform, sv));   // 11/21: 카트 모델이 있으면 자동 교체
        EditorSceneManager.MarkSceneDirty(car.gameObject.scene);
        Selection.activeGameObject = sellerT.gameObject;
        Debug.Log($"[Subway Setup] 30 완료 — 잡상인: 선전 대상 {sv.sellTargets.Length}명, 임시 카트(손잡이 높이 0.95m)\n" +
                  "테스트: Play → NPC_Seller_Noise의 SellerVillain ⋮ → '테스트 1: 카트 뺏기' → (쫓아오는 것 보기) → '테스트 2: 카트 놓기' → 헐떡임·훑어보기 → '테스트 3: 문 열림' 또는 실제 정차 때 내림. " +
                  "이동 거리: ⋮ '거리 출력'. 상태 바뀔 때마다 Console에 [Seller] 시간 로그. Ctrl+S");
    }

    // 11/15: 휴대폰 소음원(스피커 아저씨) — 모델·동작 확인용 임시 배치. 자리는 정해지면 PhoneSide/PhoneZ만 고침
    public const float PhoneSide = -1f, PhoneZ = -1.21f;   // 11/15: 문 쪽 칸막이 봉 옆 끝자리 — 놀랄 때 팔이 봉을 뚫어서 봉에서 20cm 떨어뜨림
    // 모브 자리 (모델 오면 사용): 모브2 = 소음원 옆(할아버지 쪽), 모브1 = 칸막이 봉 옆 통로에 기대 서 있기
    public const float PhoneMob2Z = -1.70f;
    public static readonly Vector3 PhoneMob1Pos = new Vector3(-0.50f, 0f, -0.85f);
    [Tooltip("앉아서 폰 볼 때 팔 들기(도) — 서서 폰 보는 상체를 앉은 하체에 합쳐서 손이 허벅지 아래로 들어가던 문제")]
    public const float PhoneArmLift = 5f;   // 팔 벌리기·앞으로는 동작 굽기에서(SubwayRetarget) — 여기는 남은 높이만
    [MenuItem("Tools/Subway Setup/29. 휴대폰 소음원 가져오기·배치 (스피커 아저씨, 동작 확인용)")]
    public static void RunPhone()
    {
        if (!Car(out var car, out var pivot)) return;
        var log = new System.Collections.Generic.List<string> { SubwayNpcKit.ImportCharacter(SubwayNpcKit.Get("Phone_Noise_Speaker")) };
        AssetDatabase.SaveAssets();
        Clear(pivot, "NPC_Phone_Speaker", "Prop_Phone");
        var go = PlaceSeated(car, pivot, "Phone_Noise_Speaker", "NPC_Phone_Speaker", PhoneSide, PhoneZ, log, hipUp: 0.10f);   // 11/15: 높이는 그대로, 발은 무릎 굽히기(SubwayRetarget.SitKneeBend)로
        if (go != null) { var r = go.GetComponent<NpcReactor>(); if (r != null) { r.voicePitch = 0.9f; r.armLift = 0f; } go.AddComponent<HandIK>(); log.Add(FixHeadWeights(go, "Assets/_Project/Models/Characters/Phone/Phone_Noise_Speaker/Phone_Noise_Speaker_HeadFix.asset")); }   // 11/15: 손 위치는 IK로 (가슴 앞 가로 폰)
        // 휴대폰: 예전 스마트폰 모델 재사용, 두 손 사이에 가로로 (각도는 Play 중 Prop_Phone의 PropHolder로 맞춤)
        var phonePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Props/Phone/Smartphone/Smartphone.fbx");
        if (go != null && phonePrefab != null)
        {
            var ph = (GameObject)PrefabUtility.InstantiatePrefab(phonePrefab, pivot); ph.name = "Prop_Phone";
            Undo.RegisterCreatedObjectUndo(ph, "phone");
            ph.transform.position = go.transform.position + Vector3.up * 0.8f;
            var hold = ph.AddComponent<PropHolder>();
            hold.npc = go.GetComponent<NpcReactor>(); hold.mode = PropHolder.Mode.BetweenHands; hold.handBone = "hand.L"; hold.otherHandBone = "hand.R";
            hold.positionOffset = new Vector3(0.06f, -0.04f, 0.07f); hold.eulerOffset = new Vector3(-70f, 0f, 90f);   // 11/15 지우가 맞춘 값 (가로)
            ph.AddComponent<AudioSource>();
            var noise = ph.AddComponent<NoiseSource>();
            noise.loopClip = A("Phone/Phone_News_Long.wav"); noise.volume = 1f; noise.maxDistance = 7f; noise.silenceOnImpact = false;   // 임시: 인터랙션 만들 때 문장 클립 무작위 재생으로
            var hp = ph.AddComponent<AudioHighPassFilter>(); hp.cutoffFrequency = 450f;   // 폰 스피커처럼
            var lp = ph.AddComponent<AudioLowPassFilter>(); lp.cutoffFrequency = 6500f;
            log.Add("Prop_Phone: 두 손 사이(가로), 뉴스 소리");
        }
        EditorSceneManager.MarkSceneDirty(car.gameObject.scene);
        if (go != null) Selection.activeGameObject = go;
        Debug.Log("[Subway Setup] 29 완료 —\n  " + string.Join("\n  ", log) +
                  "\n시작 동작 SitText(앉아서 폰 보기). 놀람 보기: NpcReactor '테스트 동작'에 SitScared → ⋮ '테스트: 동작 재생'. 팔 높이는 NpcReactor Arm Lift. Ctrl+S");
    }

    // 11/15: 머리 높이(목 위)의 정점은 전부 머리 뼈(spine.006)에만 붙임 — 조원 리깅에서 뒷머리 일부가 목·어깨 뼈에 붙어
    //        고개를 움직이면 머리카락 조각이 따로 놀던 문제. 원본 FBX는 그대로 두고 고친 메시 사본을 씀
    static string FixHeadWeights(GameObject npc, string outPath)
    {
        var smr = npc.GetComponentInChildren<SkinnedMeshRenderer>();
        if (smr == null || smr.sharedMesh == null || !smr.sharedMesh.isReadable) return "머리 가중치 수정: ⚠ 메시를 읽을 수 없음";
        var bones = smr.bones;
        int head = System.Array.FindIndex(bones, b => b != null && b.name == "spine.006");
        int neck = System.Array.FindIndex(bones, b => b != null && b.name == "spine.004");
        if (head < 0 || neck < 0) return "머리 가중치 수정: ⚠ 머리·목 뼈 없음";
        var src = smr.sharedMesh;
        var mesh = UnityEngine.Object.Instantiate(src); mesh.name = src.name + "_HeadFix";
        var bp = mesh.bindposes;
        Vector3 hp = bp[head].inverse.MultiplyPoint3x4(Vector3.zero), np = bp[neck].inverse.MultiplyPoint3x4(Vector3.zero);
        Vector3 up = (hp - np); float neckLen = up.magnitude; up /= Mathf.Max(1e-6f, neckLen);
        var v = mesh.vertices; var bw = mesh.boneWeights; int n = 0;
        for (int i = 0; i < v.Length; i++)
            if (Vector3.Dot(v[i] - hp, up) > -0.25f * neckLen) { bw[i] = new BoneWeight { boneIndex0 = head, weight0 = 1f }; n++; }
        mesh.boneWeights = bw;
        if (AssetDatabase.LoadAssetAtPath<Mesh>(outPath) != null) AssetDatabase.DeleteAsset(outPath);
        AssetDatabase.CreateAsset(mesh, outPath);
        smr.sharedMesh = mesh;
        return $"머리 가중치 수정: 목 위 정점 {n}개를 머리 뼈에 고정";
    }

    // ───────── 공통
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

    /// 의자에 앉히기: 시작 동작 첫 장면의 엉덩이 위치를 재서 의자 윗면(+10cm), 깊이 뒤쪽에 오게 몸 전체를 옮김
    public static GameObject PlaceSeated(Transform car, Transform pivot, string model, string objName, float side, float z,
                                         System.Collections.Generic.List<string> log, string fbxOverride = null, float yaw = 0f, float hipUp = 0.10f, float hipBack = 0.05f)
    {
        string fbx = fbxOverride ?? SubwayNpcKit.Fbx(SubwayNpcKit.Get(model));
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(SubwayNpcKit.Ctrl(model));
        if (prefab == null || ctrl == null) { log.Add($"{objName}: ⚠ 모델 또는 애니메이터 없음 — 메뉴 23"); return null; }

        var seat = SubwaySeatFinder.Find(car, side, z);
        if (!seat.found)
        {
            var mirror = SubwaySeatFinder.Find(car, -side, z);
            if (mirror.found) { seat.local = new Vector3(-mirror.local.x, 0f, z); seat.height = mirror.height; seat.found = true; seat.faceSign = -side; }
        }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pivot);
        go.name = objName; Undo.RegisterCreatedObjectUndo(go, objName);
        go.transform.rotation = car.rotation * Quaternion.LookRotation(new Vector3(seat.faceSign, 0f, 0f)) * Quaternion.Euler(0f, yaw, 0f);
        go.transform.position = car.TransformPoint(seat.local);
        var anim = go.GetComponent<Animator>(); if (anim == null) anim = go.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        // 시작 동작 첫 장면에서 엉덩이 위치 재기
        var motion = ctrl.layers[0].stateMachine.defaultState != null ? ctrl.layers[0].stateMachine.defaultState.motion : null;
        var clip = motion as AnimationClip;
        if (clip == null && motion is BlendTree tree && tree.children.Length > 0) clip = tree.children[0].motion as AnimationClip;   // Mood(평온↔불편) → 평온 기준
        Transform hip = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
        if (hip == null) hip = go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "spine" || t.name == "mixamorig:Hips");
        string fit = "엉덩이 자동 맞춤 실패(기본 위치)";
        if (clip != null && hip != null)
        {
            AnimationMode.StartAnimationMode();
            try
            {
                AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(go, clip, 0f); AnimationMode.EndSampling();
                Vector3 hipW = hip.position;
                Vector3 target = car.TransformPoint(new Vector3(seat.local.x + side * hipBack, seat.height + hipUp, z));
                AnimationMode.StopAnimationMode();
                go.transform.position += target - hipW;
                fit = "엉덩이를 의자 위로 맞춤";
            }
            finally { if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode(); }
        }

        // 몸통 충돌체 (플레이어가 몸을 통과하지 못하게) — 엉덩이부터 가슴까지
        var cap = go.AddComponent<CapsuleCollider>();
        Vector3 hipTarget = car.TransformPoint(new Vector3(seat.local.x + side * 0.05f, seat.height + 0.10f, z));
        Vector3 lc = go.transform.InverseTransformPoint(hipTarget + car.up * 0.32f);
        float sc = Mathf.Max(1e-4f, go.transform.lossyScale.y);
        cap.center = lc; cap.height = 0.75f / sc; cap.radius = 0.18f / sc; cap.direction = 1;

        PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);   // 12/01: 모델을 다시 가져와도 자리·애니메이터 유지
        PrefabUtility.RecordPrefabInstancePropertyModifications(anim);
        var rx = go.AddComponent<NpcReactor>();
        rx.startState = ctrl.layers[0].stateMachine.defaultState != null ? ctrl.layers[0].stateMachine.defaultState.name : "";
        log.Add($"{objName}: {(side > 0 ? "+X" : "-X")}쪽 의자 z={z} {(seat.found ? $"(의자 높이 {seat.height:F2}m)" : "(⚠ 의자 못 찾음)")} · {fit} · 시작 동작 {rx.startState}");
        return go;
    }

    static AudioClip Clip(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + file);
    static AudioClip A(string rel) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/AudioSFX/" + rel);
    static Material Mat(string name, Color c, float smooth)
    {
        string p = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }
}
