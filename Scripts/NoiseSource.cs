using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class NoiseSource : MonoBehaviour
{
    [Header("소음")]
    public AudioClip loopClip;
    public AudioClip silencedClip;
    [Range(0f, 1f)] public float volume = 0.8f;
    public float maxDistance = 6f;
    [Tooltip("이 거리(m) 안은 최대 크기 — 11/16: 0.5는 조금만 떨어져도 확 작아져서(휴대폰 뉴스가 안 들림) 1.5로")] public float minDistance = 1.5f;

    [Header("11/22: 여러 문장을 무작위로 이어 재생 (비우면 loopClip 반복)")]
    public AudioClip[] playlist;
    [Tooltip("문장 사이 쉬는 시간(초)")] public Vector2 playlistGap = new Vector2(0.15f, 0.6f);
    [Tooltip("가끔 loopClip(긴 뉴스)의 한 부분을 끼워 넣을 확률, 길이(초)")] [Range(0f, 1f)] public float longChance = 0.25f;
    public Vector2 longSeconds = new Vector2(5f, 9f);
    int lastPick = -1; float nextAt, stopAt = -1f;
    [Tooltip("11/22: loopClip을 처음부터가 아니라 무작위 지점부터 반복 재생 (긴 뉴스가 매번 같은 문장으로 시작하지 않게)")] public bool randomStart = false;
    [Tooltip("12/08: 무작위 시작 지점의 최대(초) — 0이면 길이의 90%까지")] public float randomStartMax = 0f;

    [Header("제거 조건")]
    public bool silenceOnImpact = true;   // 오브제: true / NPC: false
    public float impactSpeed = 2.5f;

    AudioSource src;
    bool silenced;
    public bool IsSilenced => silenced;   // 10/27: NPC 반응용

    void Awake()
    {
        src = GetComponent<AudioSource>();
        src.clip = loopClip;
        src.loop = true;
        src.playOnAwake = false;
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        src.minDistance = minDistance;
        src.maxDistance = maxDistance;
        src.volume = volume;
    }

    void Start()
    {
        if (playlist != null && playlist.Length > 0) { src.loop = false; nextAt = Time.time + Random.Range(0f, 0.5f); return; }
        if (loopClip) { if (randomStart) src.time = Random.Range(0f, randomStartMax > 0f ? Mathf.Min(randomStartMax, loopClip.length * 0.9f) : loopClip.length * 0.9f); src.Play(); }
    }

    void Update()
    {
        if (silenced || playlist == null || playlist.Length == 0) return;
        if (stopAt > 0f && Time.time > stopAt) { src.Stop(); stopAt = -1f; nextAt = Time.time + Random.Range(playlistGap.x, playlistGap.y); }
        if (src.isPlaying || Time.time < nextAt) return;
        if (loopClip != null && Random.value < longChance)
        {
            float len = Random.Range(longSeconds.x, longSeconds.y);
            src.clip = loopClip; src.time = Random.Range(0f, Mathf.Max(0f, loopClip.length - len - 0.1f)); src.Play(); stopAt = Time.time + len;
            return;
        }
        int i = Random.Range(0, playlist.Length); if (playlist.Length > 1 && i == lastPick) i = (i + 1) % playlist.Length; lastPick = i;
        if (playlist[i] == null) return;
        src.clip = playlist[i]; src.time = 0f; src.Play(); stopAt = -1f;
        nextAt = Time.time + playlist[i].length + Random.Range(playlistGap.x, playlistGap.y);
    }

    public System.Action<float> onImpact;   // 10/27: 부딪힐 때마다 속도 전달 (NPC가 "폰 떨어졌다" 반응용)

    void OnCollisionEnter(Collision c)
    {
        onImpact?.Invoke(c.relativeVelocity.magnitude);
        if (!silenceOnImpact || silenced) return;
        if (c.relativeVelocity.magnitude < impactSpeed) return;
        Silence();
    }

    public void Silence()
    {
        if (silenced) return;
        silenced = true;
        src.Stop();
        if (silencedClip) SubwayAudioMix.PlayAt(silencedClip, transform.position, volume);
        NoiseManager.Instance?.Report(this);
    }
}