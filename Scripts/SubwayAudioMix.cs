using UnityEngine;

/// <summary>
/// 11/26: 소리 크기 한곳에서 조절 + Meta XR Audio(공간음향 HRTF) 켜기
///  · 11/24 Quest 테스트 피드백 기준 시작값: 과자 먹는·씹는 소리·책장·과자 씬 모브 목소리(한숨) ↓ / 휴대폰 뉴스·휴대폰 씬 모브 목소리(웃음·한숨) ↑ / 나머지 그대로
///  · 값 1 = 그대로. 1보다 작으면 음량을 줄이고, 1보다 크면 '최소 거리'를 늘려 멀리서도 크게 들리게 함 (AudioSource 음량은 1을 넘을 수 없어서)
///  · Play 중(Link 포함)에 값을 바꾸면 바로 들림 → 맞는 값을 알려 주면 고정
///  · 실제 적용은 SubwayScenes가 인물(NPC_)·소품(Prop_)·효과음(Sfx_) 소리에 곱해서 함
/// </summary>
public class SubwayAudioMix : MonoBehaviour
{
    public static SubwayAudioMix Instance { get; private set; }

    [Header("Meta XR Audio (공간음향 HRTF — 앞뒤·위아래 구분)")]
    [Tooltip("켜면 3D 소리 전부에 Meta XR Audio 적용 · 끄면 예전처럼 Unity 기본 좌우 패닝 (Play 중 바꿔서 비교 가능)")] public bool metaXRAudio = true;
    [Tooltip("11/26: Meta XR Audio를 켜면 Quest에서 전체가 너무 작게 들려서 — 3D 소리 전부를 이만큼(dB) 키움 (0~20, +6dB ≈ 2배, +12dB ≈ 4배)")] [Range(0f, 20f)] public float metaXRBoostDb = 19f;   // 11/26 2차: 12 → 16 (인물 소리 더 크게)

    /// Meta XR Audio 소리 키우기 (플러그인 자체 증폭 — AudioSource 음량 1의 한계를 넘어 키움)
    public void ApplyBoost(AudioSource a)
    {
        if (a == null || !a.spatialize) return;
        a.SetSpatializerFloat(0, metaXRBoostDb);   // 0 = P_GAIN (MetaXRAudioSource.NativeParameterIndex)
    }

    [Header("씬 1 과자 — 11/24: 크다")]
    [Tooltip("과자 먹는 소리 (과자 봉지)")] public float snackEating = 0.7f;
    [Tooltip("씹는 소리 (몰래 먹기·놀란 뒤)")] public float snackChew = 0.7f;
    [Tooltip("책장 넘기는 소리")] public float pageFlip = 0.65f;
    [Tooltip("과자 씬 모브(책·흰옷) 목소리 — 한숨·웃음")] public float snackMobVoice = 0.7f;

    [Header("씬 3 휴대폰 — 11/24: 작다")]
    [Tooltip("휴대폰 뉴스")] public float phoneNews = 1.5f;
    [Tooltip("휴대폰 씬 모브(헤드셋 대학생·직장인) 목소리 — 웃음·한숨")] public float phoneMobVoice = 1.6f;

    [Header("지하철 소리 (11/26: 조금 더 크게)")]
    [Tooltip("주행음·가속·감속·터널·문 소리를 이만큼(dB) 키움 (0~12, +3dB ≈ 1.4배) — 12/03: 멘토링 '배경 소음이 크다' → 4→0")] [Range(-12f, 12f)] public float trainGainDb = -6f;
    [Tooltip("안내방송(천장 스피커)을 이만큼(dB) 키움 — 12/03: 5→1")] [Range(-12f, 12f)] public float announceGainDb = -5f;

    [Header("웃음 (12/03 멘토링 — 모든 씬의 모브 웃음을 더 크게·더 오래)")]
    [Tooltip("웃음 소리 크기 배율 (1 = 예전)")] [Range(0.5f, 3f)] public float laughGain = 1.8f;
    [Tooltip("웃음이 이어지는 시간(초) — 짧은 웃음 파일을 높낮이를 조금씩 바꿔 이어 붙임 (예전엔 파일 한 번: 남 1.5초·여 0.5초)")] [Range(0.5f, 6f)] public float laughSeconds = 2.6f;

    [Header("그 밖 (11/24: 적당 — 그대로)")]
    public float other = 1f;

    /// 11/26: AudioSource.PlayClipAtPoint 대신 — 같은 일 + Meta XR Audio 적용 + 종류별 크기
    public static void PlayAt(AudioClip clip, Vector3 pos, float volume = 1f, Cat cat = Cat.Other)
    {
        if (clip == null) return;
        var go = new GameObject("One shot audio"); go.transform.position = pos;
        var a = go.AddComponent<AudioSource>();
        float m = Instance != null ? Instance.Gain(cat) : 1f;
        a.clip = clip; a.spatialBlend = 1f; a.volume = Mathf.Clamp01(volume * Mathf.Min(1f, m));
        a.minDistance = Mathf.Max(1f, m); a.maxDistance = 500f; a.rolloffMode = AudioRolloffMode.Logarithmic;   // PlayClipAtPoint 기본값(최소 거리 1)과 같게
        a.spatialize = Instance == null || Instance.metaXRAudio;
        if (Instance != null) Instance.ApplyBoost(a);
        a.Play();
        Destroy(go, clip.length + 0.1f);
    }

    /// 3D 소리의 Meta XR Audio 켜기/끄기 — 반복 재생 중인 소리는 바꾼 뒤 같은 지점부터 다시 재생 (재생 중엔 바뀌지 않을 수 있어서)
    public static void SetSpatialize(AudioSource a, bool on)
    {
        if (a == null || a.spatialize == on) return;
        if (a.isPlaying && a.loop && a.clip != null) { int ts = a.timeSamples; a.Stop(); a.spatialize = on; a.Play(); a.timeSamples = Mathf.Min(ts, a.clip.samples - 1); }
        else a.spatialize = on;
    }

    public enum Cat { Other, SnackEating, SnackChew, PageFlip, SnackMobVoice, PhoneNews, PhoneMobVoice }

    void Awake() { Instance = this; }

    public float Gain(Cat c)
    {
        switch (c)
        {
            case Cat.SnackEating: return snackEating;
            case Cat.SnackChew: return snackChew;
            case Cat.PageFlip: return pageFlip;
            case Cat.SnackMobVoice: return snackMobVoice;
            case Cat.PhoneNews: return phoneNews;
            case Cat.PhoneMobVoice: return phoneMobVoice;
            default: return other;
        }
    }

    /// 소리 출처로 종류 판단 (인물·소품 이름 + 소리 오브젝트 이름)
    public static Cat Classify(AudioSource a)
    {
        if (a == null) return Cat.Other;
        if (a.GetComponentInParent<PageFlipSound>() != null && a.GetComponent<PageFlipSound>() != null) return Cat.PageFlip;
        string self = a.gameObject.name, owner = "";
        for (var t = a.transform; t != null; t = t.parent) if (t.name.StartsWith("NPC_") || t.name.StartsWith("Prop_")) { owner = t.name; break; }
        if (self == "Sfx_Chew") return Cat.SnackChew;
        if (owner == "Prop_SnackBag") return Cat.SnackEating;
        if (owner == "Prop_Phone") return Cat.PhoneNews;
        if (self == "Voice" && owner.StartsWith("NPC_Snack_Mob")) return Cat.SnackMobVoice;
        if (self == "Voice" && owner.StartsWith("NPC_Phone_Mob")) return Cat.PhoneMobVoice;
        if (a.GetComponent<PageFlipSound>() != null) return Cat.PageFlip;
        return Cat.Other;
    }
}
