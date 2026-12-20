using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// 23단계 (11/12): 새 NPC 모델 가져오기 — 과자 세트(학생·책 모브·흰옷 모브·책 소품) + 잡상인 모브1(임산부)
///  · 키를 실제 크기로 맞춤(조원 파일은 약 1m로 들어옴), 베이크 텍스처 재질, 퀘스트용 텍스처 압축
///  · 동작: 모델 파일 안 동작(eat=불편 중) + 같은 폴더의 '모델이름@동작.fbx'(uneat=해결 후)
///  · 캐릭터마다 애니메이터(Assets/_Project/Animations/NPC/이름.controller) — 상태 이름 = 동작 이름
///  · 새 캐릭터 추가: 아래 Specs에 한 줄 추가 → 메뉴 다시 실행
public static class SubwayNpcKit
{
    public const string ModelRoot = "Assets/_Project/Models/";
    public const string CtrlDir = "Assets/_Project/Animations/NPC";

    public class Spec
    {
        public string dir, name;      // 폴더(ModelRoot 기준), 모델 이름(= fbx 이름)
        public string mainClip;       // 모델 파일 안 동작 이름 (없으면 null)
        public string[] extraClips;   // '이름@동작.fbx' 파일들
        public float height;          // 실제 키(m)
        public bool human;            // true = Mixamo 뼈대(사람형 변환) / false = 블렌더 metarig 그대로
        public string defaultState;   // 시작 동작
        public bool retarget;         // 11/15: 블렌더 metarig 모델 + Mixamo 동작 → 사람형(Humanoid)으로 바꿔 옮겨 붙임 (스피커 아저씨)
        public bool standing;         // 서서 움직이는 캐릭터: 몸이 동작을 따라 걸어 나가지 않고 제자리(무게중심)에
        public string[] matTex;
        public bool noAutoUpright;
        public string[] dampStates; public float damp = 1f;   // 11/21: 이 동작들의 움직임 폭을 damp배로 줄임 (헤드셋 대학생 앞뒤 흔들림 → 봉 뚫음)
        public string annoyedFrom; public float annoyedDamp = 1f;   // 11/21: '불편' 동작을 다른 동작(예: Idle)을 거의 멈춘 것으로 대신 — 원래 불편 동작은 'Uncomfortable'로 남김    // 11/21: '누운 동작 세우기' 보정 끄기 — 앞으로 숙이는 앉은 동작(직장인 uncomfortable)을 잘못 '세워서' 몸이 접히던 문제       // 11/21: 재질이 여러 개인 모델 — { FBX 재질 이름 일부, 텍스처 파일 이름(폴더 안) } 쌍. 나머지 재질은 _Bake.png
    }

    public static readonly Spec[] Specs =
    {
        new Spec { dir = "Characters/Snack/Snack_Noise_Student", name = "Snack_Noise_Student", mainClip = "Eat", extraClips = new[] { "Hug", "Surprised", "SneakEat" }, height = 1.60f, defaultState = "Eat" },
        new Spec { dir = "Characters/Snack/Snack_Mob1_Book", name = "Snack_Mob1_Book", mainClip = "Annoyed", extraClips = new[] { "Calm" }, height = 1.74f, defaultState = "Annoyed" },
        new Spec { dir = "Characters/Snack/Snack_Mob2_White", name = "Snack_Mob2_White", mainClip = "Annoyed", extraClips = new[] { "Calm" }, height = 1.62f, defaultState = "Annoyed" },
        new Spec { dir = "Characters/Seller/Seller_Noise", name = "Seller_Noise", mainClip = null, extraClips = new[] { "Talk", "Walk", "Run", "Push", "Pant", "Dizzy", "LookAround", "Call" }, height = 1.72f, human = true, defaultState = "Talk", standing = true },   // 11/15 조원 Mixamo 직접 받은 동작 추가 (PushCart는 꼬여서 Push로 대체)
        new Spec { dir = "Characters/Phone/Phone_Noise_Speaker", name = "Phone_Noise_Speaker", mainClip = null, extraClips = new[] { "SitIdle", "Text", "Scared" }, height = 1.72f, retarget = true, defaultState = "SitText" },
        // 11/21: 휴대폰 모브1 — 서서 헤드셋 낀 대학생(블렌더 metarig, 동작은 파일 안: Headset=불편 11초 / Headset_unsound=해결 후 4초). 몸 = _Bake.png, 헤드셋 = _Headset.png
        new Spec { dir = "Characters/Phone/Phone_Mob1_Headset", name = "Phone_Mob1_Headset", mainClip = "Annoyed", extraClips = new[] { "Calm" }, height = 1.80f, defaultState = "Annoyed", dampStates = new[] { "Annoyed" }, damp = 0.25f,   /* 11/21: 0.45도 봉에 살짝 겹쳐서 */ matTex = new[] { "b5d19e2c", "Phone_Mob1_Headset_Headset.png" } },
        // 11/21: 휴대폰 모브2 — 스피커 아저씨 옆자리 직장인(Tripo 자동리깅 + Mixamo 동작). Annoyed=uncomfortable(소음 중), Calm=sitting idle(해결 후, 다리 꼼), Idle=다리 안 꼬는 sitting idle
        new Spec { dir = "Characters/Phone/Phone_Mob2_Office", name = "Phone_Mob2_Office", mainClip = null, extraClips = new[] { "Annoyed", "Calm", "Idle" }, height = 1.75f, human = true, defaultState = "Annoyed", noAutoUpright = true, annoyedFrom = "Idle", annoyedDamp = 0.25f },   // 11/21: uncomfortable은 다리를 벌리고 상체를 계속 흔들어서 — 다리 안 꼰 앉은 자세를 거의 멈춘 것을 기본으로, 불편함은 흘겨보기·한숨으로
        new Spec { dir = "Characters/Seller/Seller_Mob1_Pregnant", name = "Seller_Mob1_Pregnant", mainClip = null, extraClips = new[] { "Annoyed", "Calm" }, height = 1.62f, human = true, defaultState = "Annoyed" },
        // 11/29: 코골이 세트 (블렌더 metarig, Tripo) — Snoring=코골이(소음 중) / unSnoring=해결 후(조용히 잠). 코골이 아저씨는 두 파일의 몸 모양이 조금 달라서 해결 후 동작만 가져와 씀
        new Spec { dir = "Characters/Snore/Snore_Noise", name = "Snore_Noise", mainClip = "Snore", extraClips = new[] { "Calm" }, height = 1.70f, defaultState = "Snore" },
        // 가방 모브: 코골이 아저씨가 다리를 벌려 불편해서 가방으로 자기 자리를 지킴 (남자). 가방 = 별도 재질
        new Spec { dir = "Characters/Snore/Snore_Mob1_Bag", name = "Snore_Mob1_Bag", mainClip = "Annoyed", extraClips = new[] { "Calm" }, height = 1.75f, defaultState = "Annoyed", matTex = new[] { "09cb2a7a", "Snore_Mob1_Bag_Bag.png" } },
        // 고개 모브: 코골이 아저씨 고개가 왔다갔다 해서 불편 (여자, 털 코트)
        new Spec { dir = "Characters/Snore/Snore_Mob2_Neck", name = "Snore_Mob2_Neck", mainClip = "Annoyed", extraClips = new[] { "Calm" }, height = 1.62f, defaultState = "Annoyed" },
    };
    public const string BookFbx = ModelRoot + "Props/Snack/Prop_Book/Prop_Book.fbx";
    public const string GrandpaAnimDir = ModelRoot + "Characters/Seller/Seller_Mob2_Grandpa/Anims";

    public static string Fbx(Spec s) => $"{ModelRoot}{s.dir}/{s.name}.fbx";
    public static string Ctrl(string name) => $"{CtrlDir}/{name}.controller";
    public static Spec Get(string name) => Specs.First(s => s.name == name);

    [MenuItem("Tools/Subway Setup/23. 새 NPC 가져오기 (과자 세트·임산부)")]
    public static void Run()
    {
        var log = new List<string>();
        foreach (var s in Specs) log.Add(ImportCharacter(s));
        log.Add(ImportBook());
        log.Add(GrandpaController());
        AssetDatabase.SaveAssets();
        Debug.Log("[Subway Setup] 23 완료 —\n  " + string.Join("\n  ", log) + "\n다음: 메뉴 24(과자 소음원 배치), 25(잡상인 모브 배치)");
    }

    public static string ImportCharacter(Spec s)
    {
        string fbx = Fbx(s), dir = ModelRoot + s.dir;
        if (!(AssetImporter.GetAtPath(fbx) is ModelImporter mi)) return s.name + ": ⚠ 파일 없음";
        string tex = $"{dir}/{s.name}_Bake.png";
        SubwayNpcImportSetup.SetupTexture(tex, s.human ? 2048 : 1024);

        // 11/12: Tripo 자동 리깅 파일(임산부·잡상인)은 사람형(Humanoid)으로 하면 뼈대 크기 기준이 깨짐(humanScale 82~수십억)
        //        → 둘 다 Generic으로 가져오고, Mixamo 동작은 모델 뼈대 경로·방향에 맞춘 사본(.anim)을 만들어 사용 (MixamoToModel)
        mi.useFileUnits = true; mi.globalScale = 1f;
        mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false; mi.addCollider = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.animationType = ModelImporterAnimationType.Generic;   // 11/15: 스피커(metarig)도 Generic — 사람형으로 하면 humanScale 82로 깨짐 → SubwayRetarget로 동작을 구워 옮김
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.motionNodeName = "";
        mi.importAnimation = s.mainClip != null;
        mi.isReadable = s.dir.Contains("/Snack/") || s.dir.Contains("/Phone/") || s.dir.Contains("/Snore/");   // 12/01: 코골이 세트도 — 배치 뒤 FixUnweighted가 FBX를 다시 가져오면 자리·애니메이터가 지워졌음   // 11/15: 스피커는 머리 가중치 고치려고 읽음   // 11/12: 과자 세트는 부스러기를 몸·가방 표면에 붙이려고 메시를 읽음
        mi.SaveAndReimport();

        float h = MeasureHeight(fbx);
        if (h > 1e-4f) { mi.globalScale = s.height / h; mi.SaveAndReimport(); }

        // 재질: 베이크 텍스처 하나 (양면 — 머리 윗면이 뒤집힌 모델이 있어서)
        string matPath = $"{dir}/{s.name}_Mat.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex));
        mat.SetColor("_BaseColor", Color.white); mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", 0.3f);
        mat.SetFloat("_Cull", 0f); mat.doubleSidedGI = true; mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        foreach (var m in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>())
        {
            var use = mat;
            for (int i = 0; s.matTex != null && i + 1 < s.matTex.Length; i += 2)
                if (m.name.Contains(s.matTex[i])) use = ExtraMat(dir, s.name, s.matTex[i + 1]);
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), use);
        }

        if (s.mainClip != null)
        {
            var src = mi.defaultClipAnimations;
            if (src.Length > 0) mi.clipAnimations = new[] { ClipSettings(src[0], s.mainClip, s.standing) };
        }
        mi.SaveAndReimport();

        var avatar = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().FirstOrDefault();
        string avMsg = avatar != null && avatar.isValid ? "뼈대 OK" : "⚠ 뼈대(아바타) 실패";
        var retargetSrc = new Dictionary<string, (AnimationClip clip, GameObject src)>();

        // 동작 파일들
        var clips = new Dictionary<string, AnimationClip>();
        if (s.mainClip != null) { var c = FirstClip(fbx); if (c != null) clips[s.mainClip] = c; }
        foreach (var e in s.extraClips)
        {
            string path = $"{dir}/{s.name}@{e}.fbx";
            if (!(AssetImporter.GetAtPath(path) is ModelImporter ai)) continue;
            ai.useFileUnits = mi.useFileUnits; ai.globalScale = mi.globalScale;   // 모델과 같은 단위·배율 (뼈 길이가 같아야 경고 없이 맞음)   // metarig(Generic)는 모델과 같은 배율이어야 몸 위치가 맞음 / 사람형(Mixamo)은 원래 배율 그대로
            ai.importCameras = false; ai.importLights = false; ai.importBlendShapes = false; ai.addCollider = false;
            ai.materialImportMode = ModelImporterMaterialImportMode.None;
            ai.importAnimation = true;
            ai.animationCompression = ModelImporterAnimationCompression.Optimal;
            // 11/12: 동작 파일 뼈대 = 모델 뼈대(Mixamo 같은 길이) → 모델 아바타를 그대로 씀. 동작 파일 자체로 아바타를 만들면 'Rig mis-match' 경고가 쏟아짐
            if (s.retarget) { ai.animationType = ModelImporterAnimationType.Human; ai.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; }   // Mixamo 원본 그대로 사람형
            else if (s.human) { ai.animationType = ModelImporterAnimationType.Generic; ai.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; ai.motionNodeName = ""; }
            else { ai.animationType = ModelImporterAnimationType.Generic; ai.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; ai.sourceAvatar = avatar; ai.motionNodeName = ""; }
            ai.SaveAndReimport();
            var src = ai.defaultClipAnimations;
            if (src.Length == 0) continue;
            var cset = ClipSettings(src[0], e, s.standing);
            if (s.name == "Snack_Mob2_White" && e == "Calm") { cset.loopTime = false; cset.loopPose = false; }   // 11/14: 흰옷 모브 웃음은 한 번만 하고 멈춤
            ai.clipAnimations = new[] { cset };
            ai.SaveAndReimport();
            var c = FirstClip(path);
            if (s.retarget) { retargetSrc[e] = (c, AssetDatabase.LoadAssetAtPath<GameObject>(path)); continue; }   // 원본은 굽기 재료로만
            if (c != null && s.human) c = MixamoToModel(c, AssetDatabase.LoadAssetAtPath<GameObject>(path), AssetDatabase.LoadAssetAtPath<GameObject>(fbx), $"{dir}/Anims/{s.name}_{e}.anim", s.standing, e == "Pant" ? 0.55f : 1f, !s.noAutoUpright);   // 11/12: 숨 헐떡임은 허리 꺾임을 55%로
            if (c != null) clips[e] = c;
        }

        string bakeMsg = "";
        if (s.retarget)
        {
            var bl = new List<string>();
            foreach (var kv in SubwayRetarget.Bake(fbx, retargetSrc, $"{dir}/Anims", bl)) clips[kv.Key] = kv.Value;
            bakeMsg = " · " + string.Join(" / ", bl);
        }
        if (s.annoyedFrom != null && clips.TryGetValue(s.annoyedFrom, out var baseClip))
        {
            if (clips.TryGetValue("Annoyed", out var orig)) clips["Uncomfortable"] = orig;
            clips["Annoyed"] = DampClip(baseClip, s.annoyedDamp, $"{dir}/Anims/{s.name}_Annoyed_Still.anim");
        }
        if (s.dampStates != null)
            foreach (var st in s.dampStates)
                if (clips.TryGetValue(st, out var dc)) clips[st] = DampClip(dc, s.damp, $"{dir}/Anims/{s.name}_{st}_Damp.anim");
        MakeController(s.name, clips, s.defaultState);
        { var acx = AssetDatabase.LoadAssetAtPath<AnimatorController>(Ctrl(s.name)); if (acx != null) while (acx.layers.Length > 1) acx.RemoveLayer(1); }
        if (clips.ContainsKey("Calm") && clips.ContainsKey("Annoyed") && s.name.StartsWith("Seller_Mob"))
        {
            // 11/15: 불편 동작을 반복하지 않고 한 자세(AnnoyedHoldTime초)로 고정 — 평온 동작과 섞여서 숨쉬기 정도만 움직임
            //  길이를 평온 동작과 같게 → 섞일 때 평온 동작 속도가 느려지며 끊겨 보이던 문제도 해결
            var hold = MakeHoldClip(clips["Annoyed"], AnnoyedHoldTime, clips["Calm"].length, $"{dir}/Anims/{s.name}_AnnoyedHold.anim");
            AddMoodBlend(s.name, clips["Calm"], hold);
            clips["AnnoyedHold"] = hold;
        }
        return $"{s.name}: 키 {h:F2}→{s.height:F2}m · {avMsg} · 동작 {string.Join(", ", clips.Select(kv => $"{kv.Key} {kv.Value.length:F1}초"))}{bakeMsg}";
    }

    // ───── Mixamo 동작 → 모델 뼈대에 맞춘 사본
    //  동작 파일마다 Hips 위에 'Armature'가 있거나(방향 77°/90° 등 제각각) 없음 → 엉덩이(Hips)를 객차 기준 자세로 바꾼 뒤 모델 Armature 기준으로 다시 계산
    //  나머지 뼈는 경로만 모델 쪽(…/Armature/mixamorig:Hips/…)으로 옮김. 크기(Scale) 곡선은 버림
    static AnimationClip MixamoToModel(AnimationClip src, GameObject animGo, GameObject modelGo, string outPath, bool standing, float bend = 1f, bool autoUpright = true)
    {
        if (src == null || animGo == null || modelGo == null) return src;
        Transform aHip = FindDeep(animGo.transform, "mixamorig:Hips"), mHip = FindDeep(modelGo.transform, "mixamorig:Hips");
        if (aHip == null || mHip == null) { Debug.LogWarning($"[Subway Setup] {outPath}: Hips 뼈를 못 찾음"); return src; }
        string aHipPath = Rel(animGo.transform, aHip), mHipPath = Rel(modelGo.transform, mHip);
        Transform aPar = aHip.parent; string aParPath = aPar == animGo.transform ? null : Rel(animGo.transform, aPar);
        // 모델: 루트 → Hips 부모 행렬
        Matrix4x4 mPar = modelGo.transform.worldToLocalMatrix * mHip.parent.localToWorldMatrix;
        Matrix4x4 mParInv = mPar.inverse; Quaternion mParRotInv = Quaternion.Inverse(mPar.rotation);
        // 동작 파일: Hips 부모(Armature)의 부모까지 고정 행렬 + Armature 자체는 곡선이 있으면 시간마다
        Matrix4x4 aGrand = aPar == animGo.transform ? Matrix4x4.identity : animGo.transform.worldToLocalMatrix * aPar.parent.localToWorldMatrix;

        var binds = AnimationUtility.GetCurveBindings(src);
        AnimationCurve G(string path, string prop) { foreach (var b in binds) if (b.path == path && b.propertyName == prop) return AnimationUtility.GetEditorCurve(src, b); return null; }
        var dst = AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath);
        bool isNew = dst == null;
        if (isNew) { System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(outPath)); dst = new AnimationClip(); }
        else dst.ClearCurves();
        dst.frameRate = src.frameRate;
        int n = 0;
        foreach (var b in binds)
        {
            if (b.type != typeof(Transform) || !b.propertyName.StartsWith("m_LocalRotation")) continue;   // 11/12: 회전만 (위치·크기는 파일마다 단위가 달라 몸이 찌그러짐 → 모델 뼈 길이 그대로)
            if (b.path == aHipPath || !b.path.StartsWith(aHipPath + "/")) continue;   // Hips는 아래에서 따로, Armature·바깥 노드는 버림
            var nb = b; nb.path = mHipPath + b.path.Substring(aHipPath.Length);
            AnimationUtility.SetEditorCurve(dst, nb, AnimationUtility.GetEditorCurve(src, b)); n++;
        }
        // Hips: 시간마다 계산
        string[] P = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z" }, R = { "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w" };
        AnimationCurve[] hp = P.Select(p => G(aHipPath, p)).ToArray(), hr = R.Select(p => G(aHipPath, p)).ToArray();
        AnimationCurve[] ap = aParPath != null ? P.Select(p => G(aParPath, p)).ToArray() : new AnimationCurve[3];
        AnimationCurve[] ar = aParPath != null ? R.Select(p => G(aParPath, p)).ToArray() : new AnimationCurve[4];
        AnimationCurve[] asc = aParPath != null ? new[] { "m_LocalScale.x", "m_LocalScale.y", "m_LocalScale.z" }.Select(p => G(aParPath, p)).ToArray() : new AnimationCurve[3];
        var times = new SortedSet<float> { 0f, src.length };
        foreach (var c in hp.Concat(hr).Concat(ap).Concat(ar)) if (c != null) foreach (var k in c.keys) times.Add(k.time);
        float V(AnimationCurve c, float t, float rest) => c != null && c.length > 0 ? c.Evaluate(t) : rest;
        var outP = new[] { new List<Keyframe>(), new List<Keyframe>(), new List<Keyframe>() };
        var outR = new[] { new List<Keyframe>(), new List<Keyframe>(), new List<Keyframe>(), new List<Keyframe>() };
        Vector3 p0 = Vector3.zero, pEnd = Vector3.zero; bool first = true;
        var samples = new List<(float t, Vector3 p, Quaternion q)>();
        Quaternion prev = Quaternion.identity;
        foreach (var t in times)
        {
            Vector3 hpos = new Vector3(V(hp[0], t, aHip.localPosition.x), V(hp[1], t, aHip.localPosition.y), V(hp[2], t, aHip.localPosition.z));
            Quaternion hrot = new Quaternion(V(hr[0], t, aHip.localRotation.x), V(hr[1], t, aHip.localRotation.y), V(hr[2], t, aHip.localRotation.z), V(hr[3], t, aHip.localRotation.w)).normalized;
            Matrix4x4 aParM = Matrix4x4.identity;
            if (aParPath != null)
            {
                Vector3 pp = new Vector3(V(ap[0], t, aPar.localPosition.x), V(ap[1], t, aPar.localPosition.y), V(ap[2], t, aPar.localPosition.z));
                Quaternion pr = new Quaternion(V(ar[0], t, aPar.localRotation.x), V(ar[1], t, aPar.localRotation.y), V(ar[2], t, aPar.localRotation.z), V(ar[3], t, aPar.localRotation.w)).normalized;
                Vector3 ps = new Vector3(V(asc[0], t, aPar.localScale.x), V(asc[1], t, aPar.localScale.y), V(asc[2], t, aPar.localScale.z));
                aParM = aGrand * Matrix4x4.TRS(pp, pr, ps);
            }
            Vector3 rootP = aParM.MultiplyPoint3x4(hpos);
            Quaternion rootQ = aParM.rotation * hrot;
            Vector3 lp = mParInv.MultiplyPoint3x4(rootP);
            Quaternion lq = (mParRotInv * rootQ).normalized;
            if (Quaternion.Dot(prev, lq) < 0f) lq = new Quaternion(-lq.x, -lq.y, -lq.z, -lq.w);
            prev = lq;
            if (first) { p0 = lp; first = false; }
            pEnd = lp;
            samples.Add((t, lp, lq));
        }
        float len = Mathf.Max(1e-4f, src.length);
        // 11/12: 몸이 누워 버리는 파일(오이데: 회전 값에 축 보정이 두 번 들어감) → 첫 장면 척추 방향이 모델 기본 자세와 30° 넘게 다르면 세워 줌
        var mSpine = FindDeep(modelGo.transform, "mixamorig:Spine");
        string fix = "";
        if (mSpine != null && samples.Count > 0)
        {
            Quaternion restRoot = mPar.rotation * mHip.localRotation;
            Vector3 d0 = (modelGo.transform.InverseTransformPoint(mSpine.position) - modelGo.transform.InverseTransformPoint(mHip.position)).normalized;
            Vector3 axis = Quaternion.Inverse(restRoot) * d0;
            Vector3 d = mPar.rotation * samples[0].q * axis;
            float ang = Vector3.Angle(d, d0);
            if (ang > 30f && autoUpright)
            {
                Quaternion C = mParRotInv * Quaternion.FromToRotation(d, d0) * mPar.rotation;   // 부모(Armature) 기준으로 바꾼 보정
                for (int i = 0; i < samples.Count; i++) samples[i] = (samples[i].t, samples[i].p, (C * samples[i].q).normalized);
                fix = $" · 몸 세움 {ang:F0}°";
            }
        }
        if (bend < 0.999f)   // 엉덩이 기울기를 기본 자세 쪽으로 줄임
            for (int i = 0; i < samples.Count; i++) samples[i] = (samples[i].t, samples[i].p, Quaternion.Slerp(mHip.localRotation, samples[i].q, bend));
        if (!standing && samples.Count > 0)   // 11/15: 앉은 동작(임산부)은 엉덩이 위치 고정 — 불편 동작 때 의자 위로 떠오르던 문제
        {
            var p0f = samples[0].p;
            // 11/15: 파일마다 엉덩이 위치 축이 다름(평온 z=0.42 / 불편 y=0.43) → 두 동작이 섞일 때 몸이 옆으로 이동하던 문제. 높이(위쪽)로 통일
            if (Mathf.Abs(p0f.y) < 0.7f * p0f.magnitude) { fix += $" · 엉덩이 위치 축 보정({p0f.x:F2},{p0f.y:F2},{p0f.z:F2})"; p0f = new Vector3(0f, p0f.magnitude, 0f); }
            for (int i = 0; i < samples.Count; i++) samples[i] = (samples[i].t, p0f, samples[i].q);
        }
        foreach (var sm in samples)
        {
            Vector3 lp = sm.p;
            if (standing) { Vector3 drift = (pEnd - p0) * (sm.t / len); lp.x -= drift.x; lp.z -= drift.z; }   // 달리기 등: 앞으로 나아가는 이동만 빼고 제자리에서
            outP[0].Add(new Keyframe(sm.t, lp.x)); outP[1].Add(new Keyframe(sm.t, lp.y)); outP[2].Add(new Keyframe(sm.t, lp.z));
            outR[0].Add(new Keyframe(sm.t, sm.q.x)); outR[1].Add(new Keyframe(sm.t, sm.q.y)); outR[2].Add(new Keyframe(sm.t, sm.q.z)); outR[3].Add(new Keyframe(sm.t, sm.q.w));
        }
        for (int i = 0; i < 3; i++) { var c = new AnimationCurve(outP[i].ToArray()); Smooth(c); dst.SetCurve(mHipPath, typeof(Transform), P[i], c); }
        for (int i = 0; i < 4; i++) { var c = new AnimationCurve(outR[i].ToArray()); Smooth(c); dst.SetCurve(mHipPath, typeof(Transform), R[i], c); }
        var st = AnimationUtility.GetAnimationClipSettings(dst); st.loopTime = true; st.loopBlend = true; AnimationUtility.SetAnimationClipSettings(dst, st);
        dst.EnsureQuaternionContinuity();
        if (bend < 0.999f)   // 허리(척추 3마디) 굽힘도 줄임
            foreach (var bn in new[] { "mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2" })
            {
                var bt = FindDeep(modelGo.transform, bn); if (bt == null) continue;
                string bp = Rel(modelGo.transform, bt);
                var qc = R.Select(p => AnimationUtility.GetEditorCurve(dst, EditorCurveBinding.FloatCurve(bp, typeof(Transform), p))).ToArray();
                if (qc.Any(c => c == null)) continue;
                var ks = new SortedSet<float>(); foreach (var c in qc) foreach (var k in c.keys) ks.Add(k.time);
                var nk = new[] { new List<Keyframe>(), new List<Keyframe>(), new List<Keyframe>(), new List<Keyframe>() };
                foreach (var t in ks)
                {
                    var q = Quaternion.Slerp(bt.localRotation, new Quaternion(qc[0].Evaluate(t), qc[1].Evaluate(t), qc[2].Evaluate(t), qc[3].Evaluate(t)).normalized, bend);
                    nk[0].Add(new Keyframe(t, q.x)); nk[1].Add(new Keyframe(t, q.y)); nk[2].Add(new Keyframe(t, q.z)); nk[3].Add(new Keyframe(t, q.w));
                }
                for (int i = 0; i < 4; i++) AnimationUtility.SetEditorCurve(dst, EditorCurveBinding.FloatCurve(bp, typeof(Transform), R[i]), new AnimationCurve(nk[i].ToArray()));
                fix += $" · {bn.Replace("mixamorig:", "")} {bend * 100f:F0}%";
            }
        if (standing) fix += Ground(dst, modelGo, mHipPath, mParInv);   // 발이 바닥에 닿게
        if (fix != "") Debug.Log($"[Subway Setup] {System.IO.Path.GetFileName(outPath)}{fix}");
        if (isNew) AssetDatabase.CreateAsset(dst, outPath); else EditorUtility.SetDirty(dst);
        return dst;
    }
    // 동작 전체에서 가장 낮은 발끝이 바닥(3cm)에 오도록 엉덩이 높이를 한 번에 올리거나 내림
    static string Ground(AnimationClip clip, GameObject modelPrefab, string hipPath, Matrix4x4 mParInv)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var feet = new[] { "mixamorig:LeftToeBase", "mixamorig:RightToeBase", "mixamorig:LeftFoot", "mixamorig:RightFoot" }.Select(n => FindDeep(go.transform, n)).Where(t => t != null).ToArray();
        float min = float.MaxValue;
        AnimationMode.StartAnimationMode();
        try
        {
            for (float t = 0f; t <= clip.length + 1e-4f; t += Mathf.Max(clip.length / 20f, 0.02f))
            {
                AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(go, clip, t); AnimationMode.EndSampling();
                foreach (var f in feet) min = Mathf.Min(min, f.position.y);
            }
        }
        finally { AnimationMode.StopAnimationMode(); Object.DestroyImmediate(go); }
        if (feet.Length == 0 || min == float.MaxValue) return " · ⚠ 발 뼈 없음";
        float dy = 0.03f - min;
        if (Mathf.Abs(dy) < 0.01f) return "";
        Vector3 local = mParInv.MultiplyVector(Vector3.up * dy);
        foreach (var (prop, add) in new[] { ("m_LocalPosition.x", local.x), ("m_LocalPosition.y", local.y), ("m_LocalPosition.z", local.z) })
        {
            var b = EditorCurveBinding.FloatCurve(hipPath, typeof(Transform), prop);
            var c = AnimationUtility.GetEditorCurve(clip, b); if (c == null) continue;
            var ks = c.keys; for (int i = 0; i < ks.Length; i++) ks[i].value += add; c.keys = ks;
            AnimationUtility.SetEditorCurve(clip, b, c);
        }
        return $" · 바닥 맞춤 {dy * 100f:+0;-0}cm";
    }

    // 11/21: 추가 재질(헤드셋 등) — 텍스처 하나짜리, 베이크 재질과 같은 설정
    static Material ExtraMat(string dir, string model, string texFile)
    {
        string tex = $"{dir}/{texFile}";
        SubwayNpcImportSetup.SetupTexture(tex, 2048);
        string matPath = $"{dir}/{model}_{System.IO.Path.GetFileNameWithoutExtension(texFile).Replace(model + "_", "")}_Mat.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, matPath); }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex));
        m.SetColor("_BaseColor", Color.white); m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", 0.4f);
        m.SetFloat("_Cull", 0f); m.doubleSidedGI = true; m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    // 11/21: 동작의 움직임 폭 줄이기 — 각 곡선을 평균값 쪽으로 amount배만 남김 (0 = 평균 자세로 멈춤, 1 = 원래대로)
    public static AnimationClip DampClip(AnimationClip src, float amount, string outPath)
    {
        if (src == null) return null;
        var dst = AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath);
        bool isNew = dst == null;
        if (isNew) { System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(outPath)); dst = new AnimationClip(); }
        else dst.ClearCurves();
        dst.frameRate = src.frameRate;
        foreach (var b in AnimationUtility.GetCurveBindings(src))
        {
            var c = AnimationUtility.GetEditorCurve(src, b); if (c == null || c.length == 0) continue;
            float mean = 0f; int n = 24;
            for (int i = 0; i < n; i++) mean += c.Evaluate(src.length * i / (n - 1)); mean /= n;
            var ks = c.keys;
            for (int i = 0; i < ks.Length; i++) { ks[i].value = mean + (ks[i].value - mean) * amount; ks[i].inTangent *= amount; ks[i].outTangent *= amount; }
            AnimationUtility.SetEditorCurve(dst, b, new AnimationCurve(ks));
        }
        var st = AnimationUtility.GetAnimationClipSettings(src); AnimationUtility.SetAnimationClipSettings(dst, st);
        dst.EnsureQuaternionContinuity();
        if (isNew) AssetDatabase.CreateAsset(dst, outPath); else EditorUtility.SetDirty(dst);
        return dst;
    }

    static void Smooth(AnimationCurve c) { for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f); }
    static Transform FindDeep(Transform r, string n) { foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }
    static string Rel(Transform root, Transform t) { var parts = new List<string>(); while (t != null && t != root) { parts.Insert(0, t.name); t = t.parent; } return string.Join("/", parts); }

    // 동작: 반복, 몸 위치·방향은 동작 그대로 (앉은 자리에서 미끄러지지 않게)
    static ModelImporterClipAnimation ClipSettings(ModelImporterClipAnimation c, string name, bool standing = false)
    {
        bool once = name == "Hug" || name == "Surprised" || name == "SneakEat" || name == "CalmOnce";   // 11/14: 놀람·몰래 먹기도 한 번만   // 11/12: 봉지 안고 눈치 보기는 한 번만 하고 마지막 자세(안은 채)로 멈춤
        c.name = name; c.loopTime = !once; c.loopPose = !once;
        c.lockRootRotation = true; c.keepOriginalOrientation = true;
        c.lockRootHeightY = true; c.keepOriginalPositionY = true; c.heightFromFeet = false;
        c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = !standing;   // 서 있는 캐릭터는 무게중심 기준(제자리)
        if (standing) { c.keepOriginalPositionY = false; c.heightFromFeet = true; }   // 발이 바닥에 닿게
        return c;
    }

    public static AnimationClip FirstClip(string path) =>
        AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(a => !a.name.StartsWith("__preview"));

    public static void MakeController(string name, Dictionary<string, AnimationClip> clips, string def)
    {
        System.IO.Directory.CreateDirectory(CtrlDir);
        string path = Ctrl(name);
        // 이미 있으면 지우지 않고 안의 상태만 다시 채움 (지우면 씬에 배치된 NPC와 연결이 끊김)
        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (ac == null) ac = AnimatorController.CreateAnimatorControllerAtPath(path);
        var sm = ac.layers[0].stateMachine;
        foreach (var old in sm.states.ToArray()) sm.RemoveState(old.state);
        foreach (var kv in clips)
        {
            var st = sm.AddState(kv.Key); st.motion = kv.Value;
            if (kv.Key == def) sm.defaultState = st;
        }
        EditorUtility.SetDirty(ac);
    }

    // 11/15: 위층(상체만) — 앉은 자세(하체) 위에 서서 폰 보는 동작의 상체만 덮어씌움 → '앉아서 폰 보기'
    public static void AddUpperLayer(string name, string state, AnimationClip clip)
    {
        string path = Ctrl(name);
        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(path); if (ac == null) return;
        while (ac.layers.Length > 1) ac.RemoveLayer(1);
        string maskPath = $"{CtrlDir}/{name}_Upper.mask";
        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(maskPath);
        if (mask == null) { mask = new AvatarMask(); AssetDatabase.CreateAsset(mask, maskPath); }
        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
        {
            var p = (AvatarMaskBodyPart)i;
            bool on = !(p == AvatarMaskBodyPart.Root || p == AvatarMaskBodyPart.LeftLeg || p == AvatarMaskBodyPart.RightLeg || p == AvatarMaskBodyPart.LeftFootIK || p == AvatarMaskBodyPart.RightFootIK);
            mask.SetHumanoidBodyPartActive(p, on);
        }
        EditorUtility.SetDirty(mask);
        ac.AddLayer("Upper");
        var layers = ac.layers;
        layers[1].avatarMask = mask; layers[1].defaultWeight = 1f; layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
        ac.layers = layers;
        var sm = ac.layers[1].stateMachine;
        var empty = sm.AddState("Empty");
        var st = sm.AddState(state); st.motion = clip; sm.defaultState = st;
        EditorUtility.SetDirty(ac); AssetDatabase.SaveAssets();
    }

    // 임산부 불편 자세: 불편 동작(8.9초) 중 이 시각(초)의 자세로 고정. 바꾸고 메뉴 25 다시
    public const float AnnoyedHoldTime = 1.4f;
    public static AnimationClip MakeHoldClip(AnimationClip src, float t, float length, string outPath)
    {
        var dst = AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath);
        bool isNew = dst == null;
        if (isNew) dst = new AnimationClip(); else dst.ClearCurves();
        dst.frameRate = src.frameRate;
        t = Mathf.Clamp(t, 0f, src.length); length = Mathf.Max(0.1f, length);
        foreach (var b in AnimationUtility.GetCurveBindings(src))
        {
            var c = AnimationUtility.GetEditorCurve(src, b); if (c == null) continue;
            float v = c.Evaluate(t);
            AnimationUtility.SetEditorCurve(dst, b, new AnimationCurve(new Keyframe(0f, v), new Keyframe(length, v)));
        }
        var st = AnimationUtility.GetAnimationClipSettings(dst); st.loopTime = true; AnimationUtility.SetAnimationClipSettings(dst, st);
        dst.EnsureQuaternionContinuity();
        if (isNew) AssetDatabase.CreateAsset(dst, outPath); else EditorUtility.SetDirty(dst);
        return dst;
    }

    // 11/12: 평소엔 Calm, 잡상인이 다가오면 Annoyed 쪽으로 섞음 (Mood 0~1) — 동작이 과하면 섞는 비율(NearbyMood.annoyedAmount)로 약하게
    public static void AddMoodBlend(string name, AnimationClip calm, AnimationClip annoyed)
    {
        string path = Ctrl(name);
        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(path); if (ac == null) return;
        foreach (var old in AssetDatabase.LoadAllAssetsAtPath(path).OfType<BlendTree>().ToArray()) Object.DestroyImmediate(old, true);
        if (!ac.parameters.Any(p => p.name == "Mood")) ac.AddParameter("Mood", AnimatorControllerParameterType.Float);
        var bt = new BlendTree { name = "Mood", blendParameter = "Mood", blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(bt, ac);
        bt.AddChild(calm, 0f); bt.AddChild(annoyed, 1f);
        var sm = ac.layers[0].stateMachine;
        var st = sm.AddState("Mood"); st.motion = bt; sm.defaultState = st;
        EditorUtility.SetDirty(ac); AssetDatabase.SaveAssets();
    }

    static float MeasureHeight(string fbx)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (prefab == null) return 0f;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var rs = go.GetComponentsInChildren<SkinnedMeshRenderer>();
        float h = 0f;
        if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); h = b.size.y; }
        Object.DestroyImmediate(go);
        return h;
    }

    // 펼친 책: 폭 30cm, 종이색 재질, 동작은 쓰지 않음(손 사이에 붙여 들고 있게 함)
    static string ImportBook()
    {
        if (!(AssetImporter.GetAtPath(BookFbx) is ModelImporter mi)) return "Prop_Book: ⚠ 파일 없음";
        mi.useFileUnits = true; mi.globalScale = 1f; mi.importAnimation = false;
        mi.animationType = ModelImporterAnimationType.None;
        mi.importCameras = false; mi.importLights = false; mi.addCollider = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.SaveAndReimport();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BookFbx);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var rs = go.GetComponentsInChildren<Renderer>();
        float size = 0f;
        if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); size = Mathf.Max(b.size.x, b.size.y, b.size.z); }
        Object.DestroyImmediate(go);
        if (size > 1e-5f) { mi.globalScale = 0.30f / size; }
        string matPath = System.IO.Path.GetDirectoryName(BookFbx).Replace('\\', '/') + "/Prop_Book_Mat.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
        mat.SetColor("_BaseColor", new Color(0.95f, 0.93f, 0.87f)); mat.SetFloat("_Smoothness", 0.15f); mat.SetFloat("_Cull", 0f);
        EditorUtility.SetDirty(mat);
        foreach (var m in AssetDatabase.LoadAllAssetsAtPath(BookFbx).OfType<Material>())
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), mat);
        mi.SaveAndReimport();
        return $"Prop_Book: 폭 {size:F3}→0.30m";
    }

    // 11/14: 단순 소품(과자봉지·과자 1개) — 베이크 텍스처 재질, 크기 맞춤(가장 긴 변), 퀘스트 압축
    public static string ImportProp(string fbx, string tex, float longest)
    {
        if (!(AssetImporter.GetAtPath(fbx) is ModelImporter mi)) return System.IO.Path.GetFileName(fbx) + ": ⚠ 파일 없음";
        SubwayNpcImportSetup.SetupTexture(tex, 1024);
        mi.useFileUnits = true; mi.globalScale = 1f; mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
        mi.importCameras = false; mi.importLights = false; mi.addCollider = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.SaveAndReimport();
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
        float size = 0f;
        var rs = go.GetComponentsInChildren<Renderer>().Where(r => !(r.name.Contains("큐브") || r.name.StartsWith("Cube"))).ToArray();
        if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); size = Mathf.Max(b.size.x, b.size.y, b.size.z); }
        Object.DestroyImmediate(go);
        if (size > 1e-5f && Mathf.Abs(size - longest) / longest > 0.05f) mi.globalScale = longest / size;
        string dir = System.IO.Path.GetDirectoryName(fbx).Replace('\\', '/');
        string matPath = $"{dir}/{System.IO.Path.GetFileNameWithoutExtension(fbx)}_Mat.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex)); mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", 0.45f); mat.SetFloat("_Cull", 0f); mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        foreach (var m in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>())
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), mat);
        mi.SaveAndReimport();
        return $"{System.IO.Path.GetFileName(fbx)}: 크기 {size:F3}→{longest:F3}m";
    }

    // 할아버지(전 휴대폰 빌런 모델): 메뉴 20이 만든 동작(.anim) 4개로 모브용 애니메이터
    static string GrandpaController()
    {
        var clips = new Dictionary<string, AnimationClip>();
        foreach (var n in new[] { "SittingIdle", "Texting", "Scared", "SittingAngry" })
        {
            var c = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{GrandpaAnimDir}/{n}.anim");
            if (c != null) clips[n] = c;
        }
        if (clips.Count == 0) return "Seller_Mob2_Grandpa: ⚠ 동작(.anim) 없음 — 메뉴 20 먼저 실행";
        MakeController("Seller_Mob2_Grandpa", clips, "SittingIdle");
        return $"Seller_Mob2_Grandpa: 애니메이터 (동작 {clips.Count}개, 시작 SittingIdle) — Stand Idle·놀람은 조원 수정본 오면 추가";
    }
}
