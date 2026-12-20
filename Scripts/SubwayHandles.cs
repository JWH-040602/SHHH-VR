using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 지하철 손잡이 흔들림 (진자 운동). 손잡이들의 부모(Handles)에 붙인다. 이름이 Handle_ 로 시작하는 자식을 자동 수집.
/// 주로 열차 진행 방향(앞뒤)으로 흔들림: 출발하면 뒤로, 정차하면 앞으로 쏠리고 레일 덜컹에 살짝 튄다.
/// 손잡이 모양을 조원 모델로 바꿔도 Handle_xx 오브젝트(회전 중심 = 봉에 걸린 점)만 유지하면 그대로 동작.
/// </summary>
public class SubwayHandles : MonoBehaviour
{
    [Header("진자")]
    [Tooltip("걸린 점 ~ 손잡이 무게중심 거리(m)")] public float length = 0.2f;
    [Tooltip("감쇠 (클수록 빨리 멈춤)")] public float damping = 2f;
    [Tooltip("최대 흔들림 각도(도) — 너무 크면 주변 봉과 겹칠 수 있음")] public float maxAngle = 14f;
    [Tooltip("손잡이마다 길이 차이 (0이면 전부 똑같이 움직임)")] [Range(0f, 0.3f)] public float variation = 0.08f;

    [Header("반응 세기")]
    [Tooltip("출발·정차 시 앞뒤 쏠림 세기")] public float speedScale = 5f;
    [Tooltip("좌우 흔들림 반응 배율 (0 = 좌우로는 안 흔들림)")] [Range(0f, 1f)] public float lateralGain = 0.25f;
    [Tooltip("레일 덜컹 때 튀는 세기(도/초)")] public float jointKick = 6f;
    [Tooltip("덜컹 반응이 손잡이끼리 얼마나 비슷한지 (1 = 전부 같은 방향)")] [Range(0f, 1f)] public float coherence = 0.75f;

    [Header("연결 (비우면 자동)")]
    public SubwaySway sway;
    [Tooltip("열차 진행 방향이 객차 기준 +Z면 1, -Z면 -1 (SubwayJourney가 있으면 자동)")] public float forwardSign = 1f;

    class H { public Transform t; public Quaternion baseRot; public float ax, az, vx, vz, len; }
    readonly List<H> hs = new List<H>();
    Transform car;
    Vector3 lastPos, lastVel, smoothAcc; float lastRun; int warm = 2;

    void Start()
    {
        if (sway == null) sway = GetComponentInParent<SubwaySway>();
        if (sway == null) sway = FindFirstObjectByType<SubwaySway>();
        car = sway != null ? sway.transform : transform.parent;
        var journey = FindFirstObjectByType<SubwayJourney>();
        if (journey != null && car != null)
        {
            float f = car.InverseTransformDirection(journey.travelDirection).z;
            if (Mathf.Abs(f) > 0.01f) forwardSign = Mathf.Sign(f);
        }
        foreach (Transform c in GetComponentsInChildren<Transform>())
            if (c != transform && c.name.StartsWith("Handle_"))
                hs.Add(new H { t = c, baseRot = c.localRotation, len = length * (1f + Random.Range(-variation, variation)) });
        if (sway != null) sway.onRailJoint.AddListener(OnJoint);
        if (car != null) lastPos = car.position;
        lastRun = sway != null ? sway.RunAmount : 1f;
    }

    void OnDestroy() { if (sway != null) sway.onRailJoint.RemoveListener(OnJoint); }

    void OnJoint()
    {
        float shared = Random.Range(-1f, 1f);
        foreach (var h in hs)
        {
            float s = Mathf.Lerp(Random.Range(-1f, 1f), shared, coherence);
            h.vx += s * jointKick;
            h.vz += s * jointKick * lateralGain;
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || car == null) return;

        Vector3 p = car.position, v = (p - lastPos) / dt, a = (v - lastVel) / dt;
        float run = sway != null ? sway.RunAmount : 1f;
        float aLong = (run - lastRun) / dt * speedScale * forwardSign;   // 출발(+) / 정차(-) 가감속
        lastPos = p; lastVel = v; lastRun = run;
        if (warm > 0) { warm--; return; }
        smoothAcc = Vector3.Lerp(smoothAcc, a, 1f - Mathf.Exp(-dt / 0.2f));   // 미세 진동 제거
        Vector3 aLocal = car.InverseTransformDirection(smoothAcc) * lateralGain;
        float roll = Mathf.DeltaAngle(0f, car.localEulerAngles.z) * Mathf.Deg2Rad * lateralGain;
        float pitch = Mathf.DeltaAngle(0f, car.localEulerAngles.x) * Mathf.Deg2Rad;
        const float g = 9.81f;
        float lim = maxAngle * Mathf.Deg2Rad;

        foreach (var h in hs)
        {
            float k = g / h.len;
            // 앞뒤 (X축 회전, +각도 = 손잡이가 뒤(-Z)로): 출발하면 뒤로, 정차하면 앞으로
            float accX = -k * (Mathf.Sin(h.ax) + pitch) + aLong / h.len - damping * h.vx;
            // 좌우 (Z축 회전) — 작게
            float accZ = -k * (Mathf.Sin(h.az) + roll) - aLocal.x / h.len - damping * h.vz;
            h.vx += accX * dt; h.vz += accZ * dt;
            h.ax += h.vx * dt; h.az += h.vz * dt;
            if (Mathf.Abs(h.ax) > lim) { h.ax = Mathf.Sign(h.ax) * lim; h.vx *= -0.3f; }
            float limZ = lim * 0.5f;
            if (Mathf.Abs(h.az) > limZ) { h.az = Mathf.Sign(h.az) * limZ; h.vz *= -0.3f; }
            h.t.localRotation = h.baseRot * Quaternion.Euler(h.ax * Mathf.Rad2Deg, 0f, h.az * Mathf.Rad2Deg);
        }
    }
}
