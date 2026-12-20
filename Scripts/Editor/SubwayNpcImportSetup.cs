using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// 20단계 (10/27): 조원 새 모델 가져오기 설정
///  · 휴대폰 보는 사람(Speaker_New) — 키 1.7m, 휴머노이드(사람형) 뼈대 연결(블렌더 metarig 이름 직접 지정) → 다른 애니메이션을 그대로 입힐 수 있게
///  · 스마트폰(Smartphone) — 길이 15.5cm, 소품
///  · 둘 다 베이크 텍스처(png)로 재질을 만들고, 퀘스트용 텍스처 압축
public static class SubwayNpcImportSetup
{
    const string SpeakerFbx = "Assets/_Project/Models/Characters/Seller/Seller_Mob2_Grandpa/Seller_Mob2_Grandpa.fbx";
    const string SpeakerTex = "Assets/_Project/Models/Characters/Seller/Seller_Mob2_Grandpa/Seller_Mob2_Grandpa_Bake.png";
    const string PhoneFbx = "Assets/_Project/Models/Props/Phone/Smartphone/Smartphone.fbx";
    const string PhoneTex = "Assets/_Project/Models/Props/Phone/Smartphone/Smartphone_Bake.png";

    [MenuItem("Tools/Subway Setup/20. 할아버지 모델·스마트폰 가져오기 (옛 휴대폰 빌런 모델)")]
    public static void Run()
    {
        SetupTexture(SpeakerTex, 2048);
        SetupTexture(PhoneTex, 1024);
        var log = new List<string>();
        log.Add(SetupModel(SpeakerFbx, SpeakerTex, "Seller_Mob2_Grandpa_Mat", 1.70f, false, 0.35f, true));
        log.Add(SetupAnims());
        log.Add(SetupModel(PhoneFbx, PhoneTex, "Smartphone_Mat", 0.155f, false, 0.6f, false));
        Debug.Log("[Subway Setup] 20 완료 —\n  " + string.Join("\n  ", log));
    }

    public static void SetupTexture(string path, int max)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
        ti.maxTextureSize = max; ti.sRGBTexture = true; ti.alphaIsTransparency = false;
        var a = ti.GetPlatformTextureSettings("Android");
        a.overridden = true; a.maxTextureSize = max; a.format = TextureImporterFormat.ASTC_6x6;
        ti.SetPlatformTextureSettings(a);
        ti.SaveAndReimport();
    }

    static string SetupModel(string fbx, string texPath, string matName, float targetSize, bool human, float smooth, bool generic)
    {
        if (!(AssetImporter.GetAtPath(fbx) is ModelImporter mi)) return fbx + " 없음";
        mi.useFileUnits = true; mi.globalScale = 1f;
        mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false;
        mi.importAnimation = false; mi.addCollider = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.animationType = human ? ModelImporterAnimationType.Human : generic ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
        if (human || generic) mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        if (generic) mi.motionNodeName = "";   // 루트 모션 없이 동작 그대로 (의자 위치 차이는 아래 사본 만들 때 맞춤)
        mi.SaveAndReimport();

        // 크기 맞추기: 1배로 불러와 재 보고 → 목표 크기 비율로 다시
        float size = MeasureSize(fbx, human || generic);
        if (size > 1e-4f)
        {
            mi.globalScale = targetSize / size;
            mi.SaveAndReimport();
        }

        // 재질: 베이크 텍스처 하나로
        string matPath = System.IO.Path.GetDirectoryName(fbx).Replace('\\', '/') + "/" + matName + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", smooth);
        mat.enableInstancing = true;
        if (human || generic) { mat.SetFloat("_Cull", 0f); mat.doubleSidedGI = true; }   // 10/27: 사람 모델은 양면 — 머리 윗부분 면이 뒤집혀 있어 위에서 보면 뚫려 보이던 문제
        EditorUtility.SetDirty(mat);
        foreach (var m in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>())
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), mat);

        string humanMsg = "";
        if (human)
        {
            var hd = mi.humanDescription;
            hd.human = MetarigMap();
            mi.humanDescription = hd;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        }
        mi.SaveAndReimport();
        if (human)
        {
            var av = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().FirstOrDefault();
            humanMsg = av != null && av.isValid && av.isHuman ? " · 사람형 뼈대 연결 OK" : " · ⚠ 사람형 뼈대 연결 실패(콘솔 확인)";
        }
        return $"{System.IO.Path.GetFileName(fbx)}: 원래 크기 {size:F2}m → {targetSize:F3}m (배율 {mi.globalScale:F3}){humanMsg}";
    }

    static float MeasureSize(string fbx, bool height)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (prefab == null) return 0f;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity;
        var rs = go.GetComponentsInChildren<Renderer>();
        float s = 0f;
        if (rs.Length > 0)
        {
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            s = height ? b.size.y : Mathf.Max(b.size.x, b.size.y, b.size.z);
        }
        Object.DestroyImmediate(go);
        return s;
    }

    // 블렌더 Rigify metarig 이름 → Unity 사람형 뼈대
    public static HumanBone[] MetarigMap()
    {
        var map = new Dictionary<string, string>
        {
            {"Hips","spine"},{"Spine","spine.001"},{"Chest","spine.002"},{"UpperChest","spine.003"},
            {"Neck","spine.004"},{"Head","spine.006"},
        };
        foreach (var side in new[] { "L", "R" })
        {
            string S = side == "L" ? "Left" : "Right";
            map[S + "Shoulder"] = "shoulder." + side; map[S + "UpperArm"] = "upper_arm." + side;
            map[S + "LowerArm"] = "forearm." + side; map[S + "Hand"] = "hand." + side;
            map[S + "UpperLeg"] = "thigh." + side; map[S + "LowerLeg"] = "shin." + side;
            map[S + "Foot"] = "foot." + side; map[S + "Toes"] = "toe." + side;
            map[S + " Thumb Proximal"] = "thumb.01." + side; map[S + " Thumb Intermediate"] = "thumb.02." + side; map[S + " Thumb Distal"] = "thumb.03." + side;
            foreach (var (u, b) in new[] { ("Index", "f_index"), ("Middle", "f_middle"), ("Ring", "f_ring"), ("Little", "f_pinky") })
            {
                map[$"{S} {u} Proximal"] = $"{b}.01.{side}"; map[$"{S} {u} Intermediate"] = $"{b}.02.{side}"; map[$"{S} {u} Distal"] = $"{b}.03.{side}";
            }
        }
        return map.Select(kv => { var hb = new HumanBone { humanName = kv.Key, boneName = kv.Value }; hb.limit.useDefaultValues = true; return hb; }).ToArray();
    }
    // 10/27 조원 동작 4개 (조원 뼈대 metarig 그대로 → 사람형 변환 없이 Generic으로 바로 재생)
    const string AnimDir = "Assets/_Project/Models/Characters/Seller/Seller_Mob2_Grandpa/Anims";
    static string SetupAnims()
    {
        var model = AssetImporter.GetAtPath(SpeakerFbx) as ModelImporter;
        var avatar = AssetDatabase.LoadAllAssetsAtPath(SpeakerFbx).OfType<Avatar>().FirstOrDefault();
        if (model == null || avatar == null) return "동작: 모델 아바타 없음";
        var names = new List<string>();
        var modelGo = AssetDatabase.LoadAssetAtPath<GameObject>(SpeakerFbx);
        var rigT = modelGo != null ? modelGo.transform.Find("metarig") : null;
        Vector3 bind = rigT != null ? rigT.localPosition : Vector3.zero;   // 모델의 metarig 기본 위치
        hipDelta = Vector3.zero;
        foreach (var (file, clip, loop) in new[] { ("Seller_Mob2_Grandpa@Texting.fbx", "Texting", true), ("Seller_Mob2_Grandpa@SittingIdle.fbx", "SittingIdle", true),
                                                   ("Seller_Mob2_Grandpa@SittingAngry.fbx", "SittingAngry", true), ("Seller_Mob2_Grandpa@Scared.fbx", "Scared", false) })
        {
            string path = AnimDir + "/" + file;
            if (!(AssetImporter.GetAtPath(path) is ModelImporter ai)) continue;
            ai.useFileUnits = model.useFileUnits; ai.globalScale = model.globalScale;   // 모델과 같은 배율이어야 엉덩이 높이가 맞음
            ai.importCameras = false; ai.importLights = false; ai.importBlendShapes = false;
            ai.materialImportMode = ModelImporterMaterialImportMode.None;
            ai.animationType = ModelImporterAnimationType.Generic;
            ai.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; ai.sourceAvatar = avatar;
            ai.motionNodeName = "";
            ai.importAnimation = true;
            ai.animationCompression = ModelImporterAnimationCompression.Optimal;
            ai.SaveAndReimport();
            var src = ai.defaultClipAnimations;
            if (src.Length == 0) { names.Add(clip + "(동작 없음)"); continue; }
            var c = src[0];
            c.name = clip; c.loopTime = loop; c.loopPose = loop;
            c.lockRootRotation = true; c.keepOriginalOrientation = true;     // 회전: 동작 그대로
            c.lockRootHeightY = true; c.keepOriginalPositionY = true;        // 높이: 동작 그대로 (앉은 높이)
            c.lockRootPositionXZ = false; c.keepOriginalPositionXZ = false;  // 앞뒤·좌우: 동작마다 다른 의자 위치를 0으로 맞춤
            ai.clipAnimations = new[] { c };
            ai.SaveAndReimport();
            var ac = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(a => !a.name.StartsWith("__preview"));
            if (ac == null) { names.Add(clip + "(?)"); continue; }
            // 동작 파일은 metarig가 맨 위라 경로가 "spine/…"인데, 모델은 "metarig/spine/…" → 앞에 metarig/를 붙인 사본(.anim)을 만들어 사용 (10/27 진단 결과)
            var dst = new AnimationClip { frameRate = ac.frameRate, name = clip };
            var curves = new Dictionary<EditorCurveBinding, AnimationCurve>();
            foreach (var bnd in AnimationUtility.GetCurveBindings(ac))
                if (bnd.type != typeof(Animator)) curves[bnd] = AnimationUtility.GetEditorCurve(ac, bnd);   // 루트 모션 전용 커브는 제외
            AnimationCurve C(string bonePath, string prop) { foreach (var kv in curves) if (kv.Key.path == bonePath && kv.Key.propertyName == prop) return kv.Value; return null; }

            if (clip == "Texting")
            {
                foreach (var k in curves.Keys.ToList()) curves[k] = Trim(curves[k], 1.5f, 17.4f);   // 처음·끝 팔 내리는 부분 잘라 계속 폰을 들고 보게
                // 시청 자세의 엉덩이 위치(metarig 기준 spine 이동) → 다른 동작들도 이 엉덩이 위치에 맞춤 (10/27: 동작마다 앞뒤 20~30cm 달라 공중에 쪼그려 앉던 문제)
                var sx = C("spine", "m_LocalPosition.x"); var sy = C("spine", "m_LocalPosition.y"); var sz = C("spine", "m_LocalPosition.z");
                var spineT = rigT != null ? rigT.Find("spine") : null;
                if (sx != null && sy != null && sz != null && spineT != null)
                {
                    var root = modelGo.transform;
                    Vector3 textHip = root.InverseTransformPoint(rigT.TransformPoint(new Vector3(sx.Evaluate(0f), sy.Evaluate(0f), sz.Evaluate(0f))));
                    Vector3 bindHip = root.InverseTransformPoint(spineT.position);
                    hipDelta = textHip - bindHip;
                }
            }
            else
            {
                var px = C("", "m_LocalPosition.x"); var py = C("", "m_LocalPosition.y"); var pz = C("", "m_LocalPosition.z");
                bool scared = clip == "Scared";
                if (px != null && pz != null && px.length > 0 && pz.length > 0)
                {
                    float tx = bind.x + hipDelta.x, tz = bind.z + hipDelta.z;
                    float dx = tx - px.keys[0].value, dz = tz - pz.keys[0].value;
                    var kx = px.keys; for (int i = 0; i < kx.Length; i++) kx[i].value = scared ? tx : kx[i].value + dx; px.keys = kx;
                    var kz = pz.keys; for (int i = 0; i < kz.Length; i++) kz[i].value = scared ? tz : kz[i].value + dz; pz.keys = kz;
                }
                if (scared && py != null && py.length > 0)   // 놀람: 들썩이는 높이 절반으로
                { var ky = py.keys; float y0 = ky[0].value; for (int i = 0; i < ky.Length; i++) ky[i].value = y0 + (ky[i].value - y0) * 0.5f; py.keys = ky; }
                if (scared) DampRotation(curves, "", 0.35f);   // 놀람: 몸 전체가 ±60° 도는 걸 35%로 (앉은 채 움찔·돌아보는 정도)
            }

            int n = 0;
            foreach (var kv in curves)
            {
                var nb = kv.Key; nb.path = string.IsNullOrEmpty(nb.path) ? "metarig" : "metarig/" + nb.path;
                AnimationUtility.SetEditorCurve(dst, nb, kv.Value); n++;
            }
            var st = AnimationUtility.GetAnimationClipSettings(ac);
            st.loopTime = loop; st.loopBlend = loop;
            AnimationUtility.SetAnimationClipSettings(dst, st);
            dst.EnsureQuaternionContinuity();
            string animPath = AnimDir + "/" + clip + ".anim";
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(animPath) != null) AssetDatabase.DeleteAsset(animPath);
            AssetDatabase.CreateAsset(dst, animPath);
            names.Add($"{clip} {dst.length:F1}초(커브 {n})");
        }
        return "동작: " + string.Join(", ", names);
    }
    static Vector3 hipDelta;

    // path 뼈의 회전을 첫 프레임 회전 쪽으로 w만큼만 따라가게 (움직임 크기 줄이기)
    static void DampRotation(Dictionary<EditorCurveBinding, AnimationCurve> curves, string path, float w)
    {
        AnimationCurve G(string p) { foreach (var kv in curves) if (kv.Key.path == path && kv.Key.propertyName == p) return kv.Value; return null; }
        var qx = G("m_LocalRotation.x"); var qy = G("m_LocalRotation.y"); var qz = G("m_LocalRotation.z"); var qw = G("m_LocalRotation.w");
        if (qx == null || qy == null || qz == null || qw == null) return;
        var times = new SortedSet<float>();
        foreach (var c in new[] { qx, qy, qz, qw }) foreach (var k in c.keys) times.Add(k.time);
        Quaternion q0 = new Quaternion(qx.Evaluate(0f), qy.Evaluate(0f), qz.Evaluate(0f), qw.Evaluate(0f));
        var nx = new List<Keyframe>(); var ny = new List<Keyframe>(); var nz = new List<Keyframe>(); var nw = new List<Keyframe>();
        foreach (var t in times)
        {
            var q = new Quaternion(qx.Evaluate(t), qy.Evaluate(t), qz.Evaluate(t), qw.Evaluate(t));
            var r = Quaternion.Slerp(q0, q, w);
            nx.Add(new Keyframe(t, r.x)); ny.Add(new Keyframe(t, r.y)); nz.Add(new Keyframe(t, r.z)); nw.Add(new Keyframe(t, r.w));
        }
        qx.keys = nx.ToArray(); qy.keys = ny.ToArray(); qz.keys = nz.ToArray(); qw.keys = nw.ToArray();
    }

    // 커브를 [a, b]초 구간만 남기고 0초부터 시작하게
    static AnimationCurve Trim(AnimationCurve c, float a, float b)
    {
        if (c.length < 2) return c;
        var keys = new List<Keyframe> { new Keyframe(0f, c.Evaluate(a)) };
        foreach (var k in c.keys) if (k.time > a + 1e-4f && k.time < b - 1e-4f) { var nk = k; nk.time -= a; keys.Add(nk); }
        keys.Add(new Keyframe(b - a, c.Evaluate(b)));
        return new AnimationCurve(keys.ToArray());
    }
}
