using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// 11/15: Mixamo 동작 → 블렌더 metarig 모델(스피커 아저씨)로 '구워서' 옮기기
///  · 모델을 사람형(Humanoid)으로 가져오면 metarig 크기(100배) 때문에 humanScale이 82로 깨짐
///  · 그래서 모델은 Generic 그대로 두고, 에디터에서만 사람형 아바타를 만들어(AvatarBuilder)
///    Mixamo 동작의 '사람 자세(근육 값)'를 한 프레임씩 옮겨 → metarig 뼈 회전 곡선(.anim)으로 저장
///  · 앉은 상태 조합: 하체(다리·엉덩이)는 SitIdle, 상체는 Text/Scared → SitText, SitScared
public static class SubwayRetarget
{
    // 11/15: 앉아서 폰 볼 때 팔(근육 값, -1~1) — 팔이 몸통을 뚫으면 키우고 메뉴 29 다시
    //  11/15 3차: 폰을 가로로 두 손에 쥐는 동작이라 팔은 많이 벌리지 않고, 대신 상체를 앞으로 숙여 손이 몸통 앞에 오게
    public const float TextArmSpread = 0.10f, TextArmForward = 0.25f, TextElbowOpen = 0.10f, TextLeanForward = 0.25f;
    //  놀람: 팔 움직임 45%, 고개 50%, 상체 살짝 숙임 → 팔이 몸통·봉을 덜 뚫음
    public const float ScaredArmK = 0.45f, ScaredHeadK = 0.5f, ScaredLean = 0.12f;
    //  앉은 자세 다리: 무릎을 더 굽힘(근육 값) — 엉덩이를 의자에 붙인 채 발이 바닥 위로 보이게. 발이 묻히면 키우고, 발이 뜨면 줄이고 메뉴 29
    public const float SitKneeBend = 0f, SitThighLift = -0.30f;   /* 11/15 5차: +는 허벅지가 뒤로 내려감(방향 반대였음) → 음수로 앞·위로 */   // 11/15 4차: 허벅지를 들어 올려 무릎이 엉덩이 높이와 거의 일직선(의자에 걸터앉은 자세) — 무릎은 원래 각도   // 11/15: 무릎을 굽히면 발이 의자 밑으로 들어가 안 보임 → 반대로 무릎을 펴서(음수) 발을 앞으로 내놓음
    class Job { public string name, upper, lower; public float a, b, spread, fwd, elbow, lean, headK = 1f, armK = 1f; public bool freezeLegs; }
    public static Dictionary<string, AnimationClip> Bake(string modelFbx, Dictionary<string, (AnimationClip clip, GameObject src)> srcs,
                                                         string outDir, List<string> log)
    {
        var result = new Dictionary<string, AnimationClip>();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(modelFbx);
        if (prefab == null) { log.Add("⚠ 모델 없음"); return result; }
        var tgt = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        tgt.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var anim = tgt.GetComponent<Animator>(); if (anim == null) anim = tgt.AddComponent<Animator>();
        try
        {
            // 에디터 전용 사람형 아바타 (지금 장면에 놓인 기본 자세 기준)
            var hd = new HumanDescription
            {
                human = SubwayNpcImportSetup.MetarigMap(),
                skeleton = tgt.GetComponentsInChildren<Transform>(true).Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray(),
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f, armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false
            };
            var avatar = AvatarBuilder.BuildHumanAvatar(tgt, hd);
            if (avatar == null || !avatar.isValid || !avatar.isHuman) { log.Add("⚠ 에디터 사람형 아바타 만들기 실패"); return result; }
            anim.avatar = avatar;
            var tgtHandler = new HumanPoseHandler(avatar, tgt.transform);

            // 옮길 뼈: 사람형에 연결된 metarig 뼈 + 엉덩이 위치
            var map = hd.human.ToDictionary(h => h.boneName, h => h.humanName);
            var bones = tgt.GetComponentsInChildren<Transform>(true).Where(t => map.ContainsKey(t.name)).ToArray();
            var hip = bones.First(t => map[t.name] == "Hips");
            string Path(Transform t) { var p = new List<string>(); while (t != null && t != tgt.transform) { p.Insert(0, t.name); t = t.parent; } return string.Join("/", p); }

            // 원본(Mixamo) 각각 사람 자세 읽기 준비
            var src = new Dictionary<string, (AnimationClip clip, GameObject go, HumanPoseHandler h)>();
            foreach (var kv in srcs)
            {
                if (kv.Value.clip == null || kv.Value.src == null) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(kv.Value.src);
                go.transform.SetPositionAndRotation(new Vector3(10f, 0f, 0f), Quaternion.identity);
                var a = go.GetComponent<Animator>();
                if (a == null || a.avatar == null || !a.avatar.isHuman) { log.Add($"⚠ {kv.Key}: 원본 사람형 아님"); Object.DestroyImmediate(go); continue; }
                src[kv.Key] = (kv.Value.clip, go, new HumanPoseHandler(a.avatar, go.transform));
            }
            int[] legMuscles = Enumerable.Range(0, HumanTrait.MuscleCount).Where(i =>
            {
                string n = HumanTrait.MuscleName[i];
                return n.Contains("Leg") || n.Contains("Foot") || n.Contains("Toes");
            }).ToArray();

            HumanPose Sample(string key, float t)
            {
                var s = src[key];
                AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(s.go, s.clip, t); AnimationMode.EndSampling();
                var p = new HumanPose(); s.h.GetHumanPose(ref p); return p;
            }

            // 만들 동작: (이름, 상체 원본, 하체 원본) — 하체 원본이 null이면 전신 그대로
            // (이름, 상체 원본, 하체 원본, 시작·끝 초(끝 0이면 전체), 팔 벌리기, 팔 앞으로, 고개 움직임 배율)
            //  11/15: SitText = 폰을 든 구간(3~19.5초)만 반복 → 계속 폰을 봄 / 팔을 살짝 벌리고 앞으로 → 팔이 몸통을 뚫지 않게
            //         SitScared = 고개 움직임 50% → 목 쪽 머리카락이 머리와 따로 노는 게 덜 보이게
            string low0 = src.ContainsKey("SitIdle") ? "SitIdle" : null;
            var jobs = new List<Job>();
            if (src.ContainsKey("SitIdle")) jobs.Add(new Job { name = "SitIdle", upper = "SitIdle" });
            if (src.ContainsKey("Text")) jobs.Add(new Job { name = "SitText", upper = "Text", lower = low0, a = 3.0f, b = 19.5f, spread = TextArmSpread, fwd = TextArmForward, elbow = TextElbowOpen, lean = TextLeanForward });
            if (src.ContainsKey("Scared")) jobs.Add(new Job { name = "SitScared", upper = "Scared", lower = low0, headK = ScaredHeadK, armK = ScaredArmK, lean = ScaredLean, freezeLegs = true });   // 11/15: 놀랄 때 다리는 고정

            AnimationMode.StartAnimationMode();
            try
            {
                foreach (var job in jobs)
                {
                    var up = src[job.upper];
                    float t0 = job.a, len = (job.b > job.a ? job.b : up.clip.length) - job.a, fps = 30f;
                    float lowLen = job.lower != null ? src[job.lower].clip.length : len;
                    var rot = bones.ToDictionary(b => b, b => new[] { new List<Keyframe>(), new List<Keyframe>(), new List<Keyframe>(), new List<Keyframe>() });
                    var hipP = new[] { new List<Keyframe>(), new List<Keyframe>(), new List<Keyframe>() };
                    Quaternion[] prev = bones.Select(b => b.localRotation).ToArray();
                    for (int f = 0; f <= Mathf.CeilToInt(len * fps); f++)
                    {
                        float t = Mathf.Min(f / fps, len);
                        var pose = Sample(job.upper, t0 + t);
                        HumanPose low = pose;
                        if (job.lower != null) low = Sample(job.lower, job.freezeLegs ? 0f : (lowLen > 0f ? t % lowLen : 0f));
                        for (int m = 0; m < HumanTrait.MuscleCount; m++)
                        {
                            string mn = HumanTrait.MuscleName[m];
                            bool arm = (mn.Contains("Arm") || mn.Contains("Shoulder") || mn.Contains("Hand")) && !mn.Contains("Leg");
                            if (job.armK != 1f && arm && job.lower != null) pose.muscles[m] = Mathf.Lerp(low.muscles[m], pose.muscles[m], job.armK);   // 팔 움직임 줄이기
                            if (job.spread != 0f && mn.EndsWith("Arm Down-Up")) pose.muscles[m] += job.spread;
                            if (job.fwd != 0f && mn.EndsWith("Arm Front-Back")) pose.muscles[m] += job.fwd;
                            if (job.elbow != 0f && mn.EndsWith("Forearm Stretch")) pose.muscles[m] += job.elbow;   // 팔꿈치를 펴서 폰을 몸에서 떨어뜨림
                            if (job.lean != 0f && mn.EndsWith("Front-Back") && (mn.StartsWith("Spine") || mn.StartsWith("Chest") || mn.StartsWith("UpperChest"))) pose.muscles[m] += job.lean;   // 상체 앞으로
                            if (job.headK != 1f && (mn.StartsWith("Neck") || mn.StartsWith("Head"))) pose.muscles[m] *= job.headK;
                        }
                        if (job.lower != null)   // 다리·엉덩이는 앉은 동작에서
                        {
                            foreach (var i in legMuscles) pose.muscles[i] = low.muscles[i];
                            pose.bodyPosition = low.bodyPosition; pose.bodyRotation = low.bodyRotation;
                        }
                        for (int m = 0; m < HumanTrait.MuscleCount; m++)   // 앉은 동작 셋 다 무릎 더 굽힘
                        {
                            string mn2 = HumanTrait.MuscleName[m];
                            if (mn2.EndsWith("Lower Leg Stretch")) pose.muscles[m] -= SitKneeBend;
                            if (mn2.EndsWith("Upper Leg Front-Back")) pose.muscles[m] += SitThighLift;
                        }
                        tgtHandler.SetHumanPose(ref pose);
                        for (int i = 0; i < bones.Length; i++)
                        {
                            var q = bones[i].localRotation;
                            if (Quaternion.Dot(prev[i], q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                            prev[i] = q;
                            var k = rot[bones[i]];
                            k[0].Add(new Keyframe(t, q.x)); k[1].Add(new Keyframe(t, q.y)); k[2].Add(new Keyframe(t, q.z)); k[3].Add(new Keyframe(t, q.w));
                        }
                        var hp = hip.localPosition;
                        hipP[0].Add(new Keyframe(t, hp.x)); hipP[1].Add(new Keyframe(t, hp.y)); hipP[2].Add(new Keyframe(t, hp.z));
                    }
                    string outPath = $"{outDir}/{job.name}.anim";
                    var dst = AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath);
                    bool isNew = dst == null;
                    if (isNew) { System.IO.Directory.CreateDirectory(outDir); dst = new AnimationClip(); } else dst.ClearCurves();
                    dst.frameRate = fps;
                    string[] R = { "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w" };
                    foreach (var b in bones)
                    {
                        string p = Path(b);
                        // 11/15: 다리 고정 동작(놀람)은 다리 뼈를 첫 프레임 값 하나로 — 확실히 안 움직이게
                        bool leg = job.freezeLegs && (b.name == "spine" || b.name.StartsWith("thigh") || b.name.StartsWith("shin") || b.name.StartsWith("foot") || b.name.StartsWith("toe"));
                        for (int i = 0; i < 4; i++)
                            dst.SetCurve(p, typeof(Transform), R[i], leg ? AnimationCurve.Constant(0f, len, rot[b][i][0].value) : new AnimationCurve(rot[b][i].ToArray()));
                    }
                    if (job.freezeLegs)   // 엉덩이 위치도 고정
                        for (int i = 0; i < 3; i++) { var k0 = hipP[i][0].value; hipP[i].Clear(); hipP[i].Add(new Keyframe(0f, k0)); hipP[i].Add(new Keyframe(len, k0)); }
                    string hpPath = Path(hip);
                    string[] P = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z" };
                    for (int i = 0; i < 3; i++) dst.SetCurve(hpPath, typeof(Transform), P[i], new AnimationCurve(hipP[i].ToArray()));
                    var st = AnimationUtility.GetAnimationClipSettings(dst);
                    st.loopTime = job.name != "SitScared"; st.loopBlend = st.loopTime;   // 놀람은 한 번만
                    AnimationUtility.SetAnimationClipSettings(dst, st);
                    dst.EnsureQuaternionContinuity();
                    if (isNew) AssetDatabase.CreateAsset(dst, outPath); else EditorUtility.SetDirty(dst);
                    result[job.name] = dst;
                }
            }
            finally { AnimationMode.StopAnimationMode(); }
            foreach (var s in src.Values) Object.DestroyImmediate(s.go);
            log.Add($"옮겨 굽기 완료(에디터 아바타 humanScale {anim.humanScale:F2}): {string.Join(", ", result.Select(r => $"{r.Key} {r.Value.length:F1}초"))}");
        }
        finally { Object.DestroyImmediate(tgt); }
        return result;
    }
}
