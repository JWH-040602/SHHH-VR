using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 지하철 객차 흔들림. SwayPivot 에 붙인다.
/// 플레이어(카메라)는 건드리지 않고 객차만 아주 작게 움직인다 — VR 멀미 방지.
/// 세 가지를 섞는다: ① 느린 좌우 기울기  ② 레일 이음새 '덜컹'  ③ 미세 주행 진동
/// 역 도착 연출에서 SetRunning(false/true)로 정차·출발을 부드럽게 전환할 수 있다.
/// </summary>
public class SubwaySway : MonoBehaviour
{
    [Header("전체 세기 (멀미 나면 여기부터 줄이기)")]
    [Range(0f, 2f)] public float strength = 1f;

    [Header("주행 상태")]
    public bool runningOnStart = true;
    [Tooltip("출발할 때 흔들림이 최대가 되기까지 걸리는 시간(초) — 가속")]
    public float accelSeconds = 5f;
    [Tooltip("정차할 때 흔들림이 0이 되기까지 걸리는 시간(초) — 감속")]
    public float brakeSeconds = 4f;

    [Header("① 느린 흔들림")]
    public float rollDegrees = 0.3f;     // 좌우 기울기
    public float pitchDegrees = 0.1f;    // 앞뒤 기울기
    public float lateralMeters = 0.008f; // 좌우 이동
    public float swayFrequency = 0.35f;  // 초당 횟수

    [Header("② 레일 이음새 덜컹")]
    public float jointInterval = 1.15f;  // 덜컹 간격(초, 최고 속도 기준)
    public float jointDropMeters = 0.004f;
    public float jointRollDegrees = 0.12f;

    [Header("사운드 연결 — 덜컹 순간마다 호출 (예: 덜컹 AudioSource.Play)")]
    public UnityEvent onRailJoint;

    [Header("③ 미세 진동")]
    public float vibrationMeters = 0.0006f;
    public float vibrationFrequency = 11f;

    float run;          // 0 = 정차, 1 = 최고 속도
    float runTarget;
    float jointTimer;
    float jointKick;    // 덜컹 순간 1 → 감쇠
    float jointSide = 1f;
    float seed;
    Vector3 basePos;
    Quaternion baseRot;

    void Awake()
    {
        basePos = transform.localPosition;
        baseRot = transform.localRotation;
        seed = Random.value * 100f;
        run = runTarget = runningOnStart ? 1f : 0f;
    }

    /// <summary>true = 출발(서서히 흔들림 증가), false = 정차(서서히 멈춤)</summary>
    public void SetRunning(bool running) => runTarget = running ? 1f : 0f;
    public bool IsRunning => runTarget > 0.5f;
    /// <summary>전환 없이 즉시 상태 지정 (시작 시 '정차 상태에서 출발'을 만들 때 사용)</summary>
    public void SetImmediate(bool running) { run = runTarget = running ? 1f : 0f; }
    /// <summary>현재 속도감 0~1 (주행음 볼륨·피치 연동용)</summary>
    public float RunAmount => run;

    [ContextMenu("출발 (Start Running)")] void CtxStart() => SetRunning(true);
    [ContextMenu("정차 (Stop)")] void CtxStop() => SetRunning(false);

    void Update()
    {
        float dt = Time.deltaTime;
        float ramp = runTarget > run ? accelSeconds : brakeSeconds;
        run = Mathf.MoveTowards(run, runTarget, dt / Mathf.Max(0.01f, ramp));
        float k = Mathf.SmoothStep(0f, 1f, run) * strength;
        float t = Time.time;

        // ① 느린 흔들림 (사인 + 펄린 노이즈를 섞어 반복감 제거)
        float w = 2f * Mathf.PI * swayFrequency;
        float n1 = Mathf.PerlinNoise(seed, t * 0.25f) * 2f - 1f;
        float n2 = Mathf.PerlinNoise(seed + 7f, t * 0.2f) * 2f - 1f;
        float roll  = rollDegrees  * (0.6f * Mathf.Sin(w * t) + 0.4f * n1);
        float pitch = pitchDegrees * (0.5f * Mathf.Sin(w * 0.7f * t + 1.3f) + 0.5f * n2);
        float side  = lateralMeters * (0.6f * Mathf.Sin(w * t + 0.4f) + 0.4f * n1);

        // ② 레일 이음새 덜컹 (속도가 빠를수록 자주)
        if (run > 0.05f)
        {
            jointTimer -= dt * run;
            if (jointTimer <= 0f)
            {
                jointTimer = jointInterval * Random.Range(0.85f, 1.15f);
                jointKick = 1f;
                jointSide = Random.value < 0.5f ? -1f : 1f;
                onRailJoint?.Invoke();
            }
        }
        jointKick = Mathf.MoveTowards(jointKick, 0f, dt * 5f);
        float bump = jointKick * jointKick;                       // 빠르게 줄어드는 충격
        float drop = -jointDropMeters * bump * Mathf.Sin(jointKick * Mathf.PI * 3f);
        roll += jointRollDegrees * bump * jointSide;

        // ③ 미세 진동
        float vib = vibrationMeters * Mathf.Sin(2f * Mathf.PI * vibrationFrequency * t)
                  * (0.5f + 0.5f * Mathf.PerlinNoise(seed + 3f, t * 2f));

        transform.localPosition = basePos + new Vector3(side, drop + vib, 0f) * k;
        transform.localRotation = baseRot * Quaternion.Euler(pitch * k, 0f, roll * k);
    }

    void OnDisable()
    {
        transform.localPosition = basePos;
        transform.localRotation = baseRot;
    }
}
