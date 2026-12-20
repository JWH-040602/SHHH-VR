using System.Collections;
using UnityEngine;

/// 11/12: 소음원·모브 공통 반응 틀 (4개 상황 모두 같이 사용)
///  · Play("Calm") 처럼 애니메이터 상태 이름으로 동작 전환
///  · LookAtPlayer / LookAt: 동작 위에 고개만 덧입혀 돌아보기
///  · Flinch: 움찔(상체가 뒤로 살짝 젖혀짐) / Chuckle: 웃음(어깨·가슴 들썩)
///  · idleGlance: 평소에 가끔 대상(소음원 등)을 흘겨봄
[RequireComponent(typeof(Animator))]
public class NpcReactor : MonoBehaviour
{
    [Tooltip("시작 동작(애니메이터 상태 이름). 비우면 애니메이터 기본 상태")] public string startState = "";
    [Range(0f, 1f)] public float lookWeight = 0.8f;
    [Tooltip("고개를 돌릴 수 있는 최대 각도")] public float maxLookAngle = 70f;
    [Tooltip("움찔 세기(도)")] public float flinchAngle = 10f;
    [Tooltip("웃을 때 들썩임 세기(도)")] public float chuckleAngle = 2.5f;

    [Tooltip("움츠림(도) — 가슴·고개를 앞으로 숙임 (0이면 없음)")] public float hunch = 0f;
    float hunchNow;
    [Header("목소리 (한숨·웃음 등)")]
    [Tooltip("목소리 높낮이 — 남자 0.85~0.9, 여자 1.05~1.1")] public float voicePitch = 1f;
    [Range(0f, 1f)] public float voiceVolume = 0.8f;
    AudioSource voice;
    /// 머리 위치에서 소리 (공간음향)
    /// 11/26: 소음원이 해결되면 — 남아 있던(예약된) 한숨도 취소하고 더 이상 한숨 안 쉼
    public void StopSighing() { sighAt = 0f; glanceSigh = null; }
    public void Say(AudioClip clip, float volume = 1f)
    {
        if (clip == null) return;
        if (!SubwayScenes.SoundAllowed(this)) { if (clip.name.Contains("Sigh")) Debug.Log($"[Voice] {name} 한숨 막음 (지금 씬 아님)"); return; }   // 12/08: 다른 씬 인물은 소리 안 냄
        if (clip.name.Contains("Sigh")) Debug.Log($"[Voice] {name} 한숨");   // 12/08: 누가 한숨 쉬는지 확인용
        if (voice == null)
        {
            var g = new GameObject("Voice"); g.transform.SetParent(head != null ? head : transform, false);
            voice = g.AddComponent<AudioSource>(); voice.spatialBlend = 1f; voice.minDistance = 0.6f; voice.maxDistance = 7f;
            voice.rolloffMode = AudioRolloffMode.Logarithmic; voice.playOnAwake = false;
            var mix = SubwayAudioMix.Instance; if (mix != null) { voice.spatialize = mix.metaXRAudio; mix.ApplyBoost(voice); }   // 11/26: 처음 소리부터 Meta XR Audio·증폭
        }
        // 12/03: 웃음 소리(이름에 Laugh)는 모든 씬 공통으로 더 크게·더 오래 — 몸 들썩임도 그만큼 이어감
        if (clip.name.Contains("Laugh"))
        {
            var mx = SubwayAudioMix.Instance;
            float gain = mx != null ? mx.laughGain : 1.8f, secs = mx != null ? mx.laughSeconds : 2.6f;
            if (laughRun != null) StopCoroutine(laughRun);
            laughRun = StartCoroutine(LaughLoop(clip, voiceVolume * volume * gain, secs));
            if (Time.time < chuckleUntil) chuckleUntil = Mathf.Max(chuckleUntil, Time.time + secs); else Chuckle(secs);
            return;
        }
        voice.pitch = voicePitch * Random.Range(0.96f, 1.04f);
        voice.PlayOneShot(clip, voiceVolume * volume);
    }
    Coroutine laughRun;
    System.Collections.IEnumerator LaughLoop(AudioClip clip, float vol, float secs)
    {
        float t = 0f; int i = 0;
        while (t < secs && voice != null)
        {
            voice.pitch = voicePitch * Random.Range(0.94f, 1.06f);
            float v = i == 0 ? vol : vol * Mathf.Lerp(0.95f, 0.6f, t / secs);   // 뒤로 갈수록 조금씩 잦아듦
            voice.PlayOneShot(clip, v);
            float step = Mathf.Max(0.25f, clip.length * Random.Range(0.8f, 1.0f));
            yield return new WaitForSeconds(step);
            t += step; i++;
        }
        laughRun = null;
    }
    [Header("평소 시선")]
    [Tooltip("평소엔 고개를 정면(통로 쪽)으로 — 동작이 고개를 옆으로 돌리고 있어도 앞을 보게")] public bool faceForward = false;
    [Range(0f, 1f)] public float forwardWeight = 0.8f;
    [Header("평소 흘겨보기")]
    [Tooltip("가끔 쳐다볼 대상(비우면 안 함)")] public Transform idleGlance;
    public Vector2 glanceInterval = new Vector2(5f, 9f);
    public float glanceSeconds = 1.3f;
    [Tooltip("11/21: 쳐다볼 때 상체(가슴)도 그쪽으로 트는 최대 각도(도, 0이면 고개만)")] public float glanceChestTwist = 0f;
    [Tooltip("11/21: 쳐다보다가 고개를 원위치로 돌릴 때 한숨 소리 (비우면 없음)")] public AudioClip glanceSigh;
    [Range(0f, 1f)] public float glanceSighChance = 0.5f;
    [Header("고개 돌리기 배분")]
    [Tooltip("11/21: 목이 맡는 비율 (기본 0.4)")] [Range(0f, 1f)] public float neckShare = 0.4f;
    [Tooltip("11/21: 머리가 맡는 비율 (기본 0.7) — 목 0.5·머리 1이면 대상을 정확히 봄, 평소 앞보기도 동작 속 고개 움직임을 거의 다 누름")] [Range(0f, 1f)] public float headShare = 0.7f;

    Animator anim;
    Transform head, neck, chest, playerHead, armL, armR, legL, legR;
    [Header("11/21 앉은 자세 보정")]
    [Tooltip("무릎 모으기(도) — 허벅지를 안쪽으로 (0이면 없음)")] public float legsTogether = 0f;
    [Tooltip("지하철 흔들림에 따라 상체가 아주 살짝 흔들림(도) — 0이면 없음")] public float trainSway = 0f;
    SubwaySway swayRef; float swaySeed;
    [Tooltip("팔 들기(도) — 동작 중 손이 다리를 뚫으면 위팔을 앞·위로 살짝 들어 올림 (0이면 없음)")] public float armLift = 0f;
    [Tooltip("팔 벌리기(도) — 팔이 몸통을 뚫으면 위팔을 바깥쪽으로 (0이면 없음)")] public float armSpread = 0f;
    float armLiftNow;
    Vector3 headFwd, neckFwd;
    Transform lookTarget; Vector3 lookPoint; bool usePoint; float lookUntil, lookBlend; Vector3 lastLook;
    float flinchT = 99f, chuckleT, chuckleUntil, nextGlance, sighAt;
    bool ready;

    public Animator Anim => anim;
    /// 11/21: 멈춘 장면(카드) 동안 — 흘겨보기·한숨 같은 진행만 멈추고, 자세 보정(무릎 모으기 등)은 그대로
    [System.NonSerialized] public bool paused;
    /// 12/01: 왼·오른 허벅지를 따로 안쪽으로 더 돌림(도) — legsTogether에 더해짐 (스크립트가 매 프레임 정함)
    [System.NonSerialized] public float legInL, legInR;
    /// 11/22: 흘겨본 횟수·마지막 시각 — '주변 사람이 불편해하는 걸 한 번 본 뒤' 안내를 띄우는 데 사용
    public int GlanceCount { get; private set; }
    public float LastGlanceTime { get; private set; } = -99f;
    public Transform Head => head;
    public Transform PlayerHead => playerHead;

    void Awake()
    {
        anim = GetComponent<Animator>();
        head = Bone(HumanBodyBones.Head, "spine.006", "mixamorig:Head", "Head", "head");
        neck = Bone(HumanBodyBones.Neck, "spine.004", "mixamorig:Neck", "Neck", "neck");
        chest = Bone(HumanBodyBones.Chest, "spine.002", "mixamorig:Spine1", "Chest", "chest");
        armL = Bone(HumanBodyBones.LeftUpperArm, "upper_arm.L", "mixamorig:LeftArm");
        armR = Bone(HumanBodyBones.RightUpperArm, "upper_arm.R", "mixamorig:RightArm");
        legL = Bone(HumanBodyBones.LeftUpperLeg, "thigh.L", "mixamorig:LeftUpLeg");
        legR = Bone(HumanBodyBones.RightUpperLeg, "thigh.R", "mixamorig:RightUpLeg");
        swaySeed = Random.value * 100f;
        // 동작이 적용되기 전(기본 자세)에 '얼굴 정면' 방향을 기억 — 11/12: 동작 중 자세로 재면 고개가 이미 돌아가 있어 기준이 틀어짐
        if (head != null) headFwd = Quaternion.Inverse(head.rotation) * transform.forward;
        if (neck != null) neckFwd = Quaternion.Inverse(neck.rotation) * transform.forward;
    }

    IEnumerator Start()
    {
        var cam = Camera.main; if (cam != null) playerHead = cam.transform;
        if (!string.IsNullOrEmpty(startState)) Play(startState, 0f);
        if (anim != null && anim.layerCount > 0) anim.Update(0f);
        // 같은 동작을 하는 사람끼리 박자가 똑같지 않게 시작 위치를 섞음
        if (anim != null) { var st = anim.GetCurrentAnimatorStateInfo(0); anim.Play(st.fullPathHash, 0, Random.value); }
        nextGlance = Time.time + Random.Range(glanceInterval.x, glanceInterval.y);
        yield return null;
        ready = true;
    }

    // ───── 외부에서 부르는 것들
    /// 11/25: 멈춘 장면(카드)용 — 동작 클립에서 두 손이 가장 아래로 내려간 순간을 찾아 그 자세로 세움 (팔을 앞으로 뻗은 첫 프레임이 '카트 미는 자세'처럼 보이던 문제)
    public void StandRelaxed(string state)
    {
        if (anim == null || string.IsNullOrEmpty(state)) return;
        int h = Animator.StringToHash(state); if (!anim.HasState(0, h)) return;
        var hl = Bone(HumanBodyBones.LeftHand, "hand.L", "mixamorig:LeftHand"); var hr = Bone(HumanBodyBones.RightHand, "hand.R", "mixamorig:RightHand");
        var hips = Bone(HumanBodyBones.Hips, "spine", "mixamorig:Hips");
        if (hl == null || hr == null || hips == null) { anim.Play(h, 0, 0.5f); anim.Update(0f); return; }
        float best = 0f, bestScore = float.MaxValue;
        for (float t = 0f; t < 1f; t += 0.04f)
        {
            anim.Play(h, 0, t); anim.Update(0f);
            Vector3 f = transform.forward;
            // 손이 낮을수록, 몸 앞으로 덜 나올수록 좋음
            float score = (hl.position.y + hr.position.y) - 2f * hips.position.y
                          + 0.6f * Mathf.Max(0f, Vector3.Dot(hl.position - hips.position, f)) + 0.6f * Mathf.Max(0f, Vector3.Dot(hr.position - hips.position, f));
            if (score < bestScore) { bestScore = score; best = t; }
        }
        anim.Play(h, 0, best); anim.Update(0f);
        Debug.Log($"[NpcReactor] {name}: 멈춘 장면 자세 — '{state}' {best:0.00} 지점 (손을 내린 순간)");
    }

    public void Play(string state, float fade = 0.4f)
    {
        if (anim == null || string.IsNullOrEmpty(state)) return;
        int h = Animator.StringToHash(state);
        if (!anim.HasState(0, h)) { Debug.LogWarning($"[NpcReactor] {name}: 동작 '{state}' 없음"); return; }
        if (fade <= 0f) anim.Play(h, 0, 0f); else anim.CrossFadeInFixedTime(h, fade, 0);
    }
    public void LookAtPlayer(float seconds) { if (playerHead != null) LookAt(playerHead, seconds); }
    public void LookAt(Transform t, float seconds) { lookTarget = t; usePoint = false; lookUntil = Time.time + seconds; }
    public void LookAtPoint(Vector3 p, float seconds) { lookPoint = p; usePoint = true; lookTarget = null; lookUntil = Time.time + seconds; }
    public void Flinch() { flinchT = 0f; }
    public void Chuckle(float seconds) { chuckleUntil = Time.time + seconds; chuckleT = 0f; chuckleScale = 1f; }
    /// 11/21: 길고 작게 키득거림 (이미 웃는 중이면 이어서 늘림 — 처음부터 다시 시작하지 않음)
    public void Giggle(float seconds, float scale = 0.5f)
    {
        bool on = Time.time < chuckleUntil;
        chuckleUntil = Mathf.Max(chuckleUntil, Time.time + seconds);
        if (!on) { chuckleT = 0f; chuckleScale = scale; } else chuckleScale = Mathf.Max(scale, Mathf.Min(chuckleScale, 1f));
    }
    float chuckleScale = 1f;

    // ───────── 12/08: 웃음 소리 + 어깨 들썩임 맞추기
    //  · 웃음 파일을 반복 재생하면서(반복될 때마다 음높이를 살짝 바꿔 같은 소리처럼 안 들리게) 소리 크기 = 지금 들리는 웃음 크기로 어깨가 들썩임
    //  · 시간이 갈수록 소리·들썩임이 함께 조금씩 줄고, 멈출 땐 둘이 같이 서서히 사그라듦
    AudioSource laughSrc; float laughBase, laughT0, laughRelT0 = -1f, laughRelDur = 1f, laughMaxUntil, laughLastTime;
    static readonly System.Collections.Generic.Dictionary<AudioClip, float[]> envCache = new System.Collections.Generic.Dictionary<AudioClip, float[]>();
    const float EnvStep = 0.05f;
    public bool IsLaughing => laughSrc != null && laughSrc.isPlaying;
    /// 계속 웃기 시작 (LaughRelease로 멈춤, 안전장치로 maxSeconds 뒤 저절로 멈춤)
    public void LaughStart(AudioClip clip, float volume, float maxSeconds = 25f)
    {
        if (clip == null) return;
        if (laughSrc == null)
        {
            var g = new GameObject("Laugh"); g.transform.SetParent(head != null ? head : transform, false);
            laughSrc = g.AddComponent<AudioSource>(); laughSrc.spatialBlend = 1f; laughSrc.minDistance = 0.6f; laughSrc.maxDistance = 8f;
            laughSrc.rolloffMode = AudioRolloffMode.Logarithmic; laughSrc.playOnAwake = false; laughSrc.loop = true;
            var mix = SubwayAudioMix.Instance; if (mix != null) { laughSrc.spatialize = mix.metaXRAudio; mix.ApplyBoost(laughSrc); }
        }
        laughSrc.loop = true; laughSrc.clip = clip; laughSrc.pitch = Random.Range(0.97f, 1.03f); laughSrc.volume = 0f; laughSrc.mute = false;   // 씬이 바뀔 때 꺼 둔(mute) 소리여도 이건 일부러 부른 웃음
        laughSrc.time = clip.length > 4f ? Random.Range(0f, clip.length * 0.5f) : 0f;   // 긴 파일은 사람마다 다른 지점부터
        laughSrc.Play();
        laughBase = volume; laughT0 = Time.time; laughRelT0 = -1f; laughMaxUntil = Time.time + maxSeconds; laughLastTime = laughSrc.time;
        chuckleT = 0f; Env(clip);
    }
    /// 파일을 한 번만 끝까지 — 들썩임은 소리 크기 그대로 따라감
    public void LaughOnce(AudioClip clip, float volume)
    {
        LaughStart(clip, volume, clip != null ? clip.length + 1f : 1f);
        if (laughSrc != null) { laughSrc.loop = false; laughSrc.time = 0f; laughSrc.pitch = 1f; }
    }
    /// 정해진 시간만 웃음 — 앞부분은 그대로, 뒤로 갈수록 서서히 사그라듦
    public void LaughFor(AudioClip clip, float seconds, float volume)
    {
        LaughStart(clip, volume, seconds + 1f);
        laughRelT0 = Time.time + seconds * 0.45f; laughRelDur = Mathf.Max(0.4f, seconds * 0.55f);
    }
    /// 서서히 멈춤
    public void LaughRelease(float fadeSeconds)
    {
        if (!IsLaughing) return;
        if (laughRelT0 < 0f || laughRelT0 > Time.time) { laughRelT0 = Time.time; laughRelDur = Mathf.Max(0.2f, fadeSeconds); }
    }
    static float[] Env(AudioClip c)
    {
        if (c == null) return null;
        if (envCache.TryGetValue(c, out var e)) return e;
        try
        {
            if (c.loadType == AudioClipLoadType.Streaming || c.loadState != AudioDataLoadState.Loaded) { envCache[c] = null; return null; }
            int ch = Mathf.Max(1, c.channels), n = c.samples, win = Mathf.Max(1, Mathf.RoundToInt(c.frequency * EnvStep));
            var data = new float[n * ch]; if (!c.GetData(data, 0)) { envCache[c] = null; return null; }
            int m = Mathf.CeilToInt(n / (float)win); e = new float[m]; float mx = 1e-5f;
            for (int i = 0; i < m; i++)
            {
                double s = 0; int k0 = i * win * ch, k1 = Mathf.Min(data.Length, (i + 1) * win * ch);
                for (int k = k0; k < k1; k++) s += data[k] * data[k];
                e[i] = Mathf.Sqrt((float)(s / Mathf.Max(1, k1 - k0))); mx = Mathf.Max(mx, e[i]);
            }
            for (int i = 0; i < m; i++) e[i] = Mathf.Pow(Mathf.Clamp01(e[i] / mx), 0.6f);
        }
        catch { e = null; }
        envCache[c] = e; return e;
    }
    void UpdateLaugh()
    {
        if (laughSrc == null || !laughSrc.isPlaying) return;
        float now = Time.time, t = now - laughT0;
        if (now > laughMaxUntil && laughRelT0 < 0f) { laughRelT0 = now; laughRelDur = 1.5f; }
        float gain = Mathf.Clamp01(t / 0.08f) * Mathf.Lerp(1f, 0.6f, Mathf.Clamp01(t / 14f));   // 오래 웃을수록 조금씩 작아짐
        if (laughRelT0 >= 0f && now >= laughRelT0) { float r = 1f - (now - laughRelT0) / laughRelDur; if (r <= 0f) { laughSrc.Stop(); chuckleUntil = 0f; return; } gain *= r * r; }
        laughSrc.volume = laughBase * gain;
        if (laughSrc.time < laughLastTime - 0.05f) laughSrc.pitch = Random.Range(0.95f, 1.05f);   // 한 바퀴 돌 때마다 살짝 다르게
        laughLastTime = laughSrc.time;
        var e = Env(laughSrc.clip); float amp = 1f;
        if (e != null && e.Length > 0) { int i = Mathf.Clamp((int)(laughSrc.time / EnvStep), 0, e.Length - 1); amp = e[i]; }
        chuckleUntil = now + 0.35f; chuckleScale = Mathf.Clamp01(amp * Mathf.Min(1f, gain * 1.3f));   // 들리는 만큼 들썩임
    }

    [Header("테스트")]
    [Tooltip("⋮ '테스트: 동작 재생'으로 바꿔 볼 동작 이름")] public string testState = "";
    [ContextMenu("테스트: 동작 재생")] void TestPlay() { Play(testState, 0.3f); }
    [ContextMenu("테스트: 움찔 + 플레이어 쳐다보기")] void TestFlinch() { Flinch(); LookAtPlayer(2f); }
    [ContextMenu("테스트: 웃음")] void TestChuckle() { Chuckle(1.5f); }

    public Transform Bone(HumanBodyBones hb, params string[] names)
    {
        if (anim != null && anim.isHuman) { var t = anim.GetBoneTransform(hb); if (t != null) return t; }
        foreach (var n in names) { var t = FindDeep(n); if (t != null) return t; }
        return null;
    }
    public Transform FindDeep(string n)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }

    void Update()
    {
        flinchT += Time.deltaTime;
        if (sighAt > 0f && Time.time >= sighAt) { sighAt = 0f; Say(glanceSigh, 0.8f); }
        if (Time.time < chuckleUntil) chuckleT += Time.deltaTime;
        if (paused) { nextGlance = Time.time + Random.Range(glanceInterval.x, glanceInterval.y); return; }   // 11/22: 멈춘 장면이 끝나면 간격만큼 지난 뒤 첫 흘겨보기 (예전엔 1초 만에 바로 흘겨봄)
        if (ready && idleGlance != null && Time.time > nextGlance && Time.time > lookUntil)
        {
            LookAt(idleGlance, glanceSeconds); GlanceCount++; LastGlanceTime = Time.time;
            if (glanceSigh != null && Random.value < glanceSighChance) sighAt = lookUntil;   // 11/21: 다 쳐다보고 고개 돌릴 때
            nextGlance = Time.time + glanceSeconds + Random.Range(glanceInterval.x, glanceInterval.y);
        }
    }

    // 동작이 적용된 뒤에 덧입힘
    // 11/12: 동작 파일에 곡선이 없는 뼈는 애니메이터가 매 프레임 되돌리지 않음 → 덧입힌 회전이 쌓여 상체가 빙빙 돌던 문제
    //        지난 프레임에 내가 바꾼 값이 그대로 남아 있으면 바꾸기 전 값으로 되돌린 뒤 다시 덧입힘
    Transform[] touched; Quaternion[] baseRot, setRot;
    void RestoreUntouched()
    {
        if (touched == null) { touched = new[] { chest, neck, head, armL, armR, legL, legR }; baseRot = new Quaternion[7]; setRot = new Quaternion[7]; for (int i = 0; i < 7; i++) setRot[i] = new Quaternion(0f, 0f, 0f, 0f); }
        for (int i = 0; i < 7; i++)
        {
            var b = touched[i]; if (b == null) continue;
            if (b.localRotation == setRot[i]) b.localRotation = baseRot[i];   // 애니메이터가 안 건드림 → 원래 값으로
            baseRot[i] = b.localRotation;
        }
    }
    void RememberTouched() { if (touched != null) for (int i = 0; i < 7; i++) if (touched[i] != null) setRot[i] = touched[i].localRotation; }

    void LateUpdate()
    {
        if (!ready) return;
        RestoreUntouched();
        LateApply();
        RememberTouched();
    }

    void LateApply()
    {
        // 11/21: 무릎 모으기 — 앉은 자세에서 허벅지를 몸 안쪽으로 (왼다리는 오른쪽으로, 오른다리는 왼쪽으로)
        //  12/01: 다리마다 따로 더 모으기(legInL/legInR) — 코골이 아저씨 무릎을 한쪽씩 밀 때
        float inL = legsTogether + legInL, inR = legsTogether + legInR;
        if (Mathf.Abs(inL) > 0.01f && legL != null) legL.rotation = Quaternion.AngleAxis(inL, transform.up) * legL.rotation;
        if (Mathf.Abs(inR) > 0.01f && legR != null) legR.rotation = Quaternion.AngleAxis(-inR, transform.up) * legR.rotation;
        // 11/21: 지하철 흔들림에 맞춰 상체가 아주 살짝 (달릴 때만, 느린 노이즈)
        if (trainSway > 0.01f && chest != null)
        {
            if (swayRef == null) swayRef = FindFirstObjectByType<SubwaySway>();
            float run = swayRef != null ? swayRef.RunAmount : 0.3f;
            float t = Time.time * 0.9f + swaySeed;
            float pitch = (Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 2f * trainSway, roll = (Mathf.PerlinNoise(0.7f, t * 1.3f) - 0.5f) * 2f * trainSway * 0.8f;
            float k = 0.35f + 0.65f * run;   // 정차 중에도 숨쉬듯 조금
            chest.rotation = Quaternion.AngleAxis(pitch * k, transform.right) * Quaternion.AngleAxis(roll * k, transform.forward) * chest.rotation;
        }
        // 움찔: 0.08초 만에 뒤로 젖혔다가 0.5초에 걸쳐 돌아옴
        if (chest != null && flinchT < 0.6f)
        {
            float k = flinchT < 0.08f ? flinchT / 0.08f : 1f - Mathf.SmoothStep(0f, 1f, (flinchT - 0.08f) / 0.52f);
            chest.rotation = Quaternion.AngleAxis(-flinchAngle * k, transform.right) * chest.rotation;
        }
        // 팔 들기: 위팔을 앞·위로 (손이 허벅지를 뚫지 않게)
        armLiftNow = Mathf.MoveTowards(armLiftNow, armLift, Time.deltaTime * 30f);
        if (armLiftNow > 0.01f)
        {
            if (armL != null) armL.rotation = Quaternion.AngleAxis(-armLiftNow, transform.right) * armL.rotation;
            if (armR != null) armR.rotation = Quaternion.AngleAxis(-armLiftNow, transform.right) * armR.rotation;
        }
        if (Mathf.Abs(armSpread) > 0.01f)   // 왼팔은 왼쪽, 오른팔은 오른쪽으로
        {
            if (armL != null) armL.rotation = Quaternion.AngleAxis(-armSpread, transform.forward) * armL.rotation;
            if (armR != null) armR.rotation = Quaternion.AngleAxis(armSpread, transform.forward) * armR.rotation;
        }
        // 움츠림: 서서히 가슴을 앞으로, 고개를 아래로
        hunchNow = Mathf.MoveTowards(hunchNow, hunch, Time.deltaTime * 20f);
        if (hunchNow > 0.01f)
        {
            if (chest != null) chest.rotation = Quaternion.AngleAxis(hunchNow, transform.right) * chest.rotation;
            if (neck != null) neck.rotation = Quaternion.AngleAxis(hunchNow * 0.3f, transform.right) * neck.rotation;   // 11/12: 고개는 덜 숙이게
        }
        UpdateLaugh();   // 12/08
        // 웃음: 가슴이 빠르게 작게 들썩
        if (chest != null && Time.time < chuckleUntil)
        {
            float env = Mathf.Clamp01(chuckleT / 0.15f) * Mathf.Clamp01((chuckleUntil - Time.time) / 0.3f);
            float a = Mathf.Abs(Mathf.Sin(chuckleT * Mathf.PI * 4.5f)) * chuckleAngle * env * chuckleScale;
            chest.rotation = Quaternion.AngleAxis(a, transform.right) * chest.rotation;
        }
        // 고개 돌리기
        if (head == null) return;
        bool active = Time.time < lookUntil && (usePoint || lookTarget != null);
        if (active) lastLook = usePoint ? lookPoint : lookTarget.position;
        lookBlend = Mathf.MoveTowards(lookBlend, active ? lookWeight : 0f, Time.deltaTime * 3f);
        // 평소 정면 보기 → 흘겨볼 때는 그쪽으로 부드럽게 넘어감
        Vector3 front = head.position + transform.forward * 2f;
        float fw = faceForward ? forwardWeight : 0f;
        float w = Mathf.Max(lookBlend, fw);
        if (w <= 0.001f) return;
        float toLook = lookBlend > 0f ? Mathf.Clamp01(lookBlend / Mathf.Max(0.001f, lookWeight)) : 0f;
        Vector3 target = Vector3.Lerp(front, lastLook, toLook);
        if (chest != null && glanceChestTwist > 0.01f && toLook > 0.001f)   // 11/21: 상체도 대상 쪽으로 살짝 틀기
        {
            Vector3 d = Vector3.ProjectOnPlane(lastLook - chest.position, transform.up);
            float a = Mathf.Clamp(Vector3.SignedAngle(transform.forward, d, transform.up), -glanceChestTwist, glanceChestTwist);
            chest.rotation = Quaternion.AngleAxis(a * toLook, transform.up) * chest.rotation;
        }
        if (neck != null) Turn(neck, neckFwd, target, w * neckShare);
        Turn(head, headFwd, target, w * headShare);
    }

    void Turn(Transform bone, Vector3 localFwd, Vector3 target, float w)
    {
        Vector3 cur = bone.rotation * localFwd;
        Vector3 want = (target - bone.position).normalized;
        float ang = Vector3.Angle(cur, want);
        if (ang > maxLookAngle) want = Vector3.Slerp(cur, want, maxLookAngle / ang);
        bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, want), w) * bone.rotation;
    }
}
