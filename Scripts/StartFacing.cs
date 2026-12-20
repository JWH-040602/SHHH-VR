using System.Collections;
using UnityEngine;

/// 11/12: 시작할 때 헤드셋이 어느 쪽을 보고 있든, 플레이어가 맞은편 좌석(Camera Rig가 보는 방향)을 보게 맞춤
///  Camera Rig에 붙임. 시작 후 잠깐 기다렸다가(트래킹 시작) 머리 방향 차이만큼 Rig를 머리 위치 기준으로 돌림
public class StartFacing : MonoBehaviour
{
    [Tooltip("트래킹이 잡힐 때까지 기다리는 시간(초)")] public float delay = 0.3f;
    Quaternion wanted;

    IEnumerator Start()
    {
        wanted = transform.rotation;   // 메뉴 22가 맞춰 둔 방향 = 맞은편 좌석
        yield return new WaitForSeconds(delay);
        Face();
    }

    [ContextMenu("지금 다시 맞추기")]
    public void Face()
    {
        var head = FindHead(); if (head == null) return;
        Vector3 want = wanted * Vector3.forward; want.y = 0f;
        Vector3 now = head.forward; now.y = 0f;
        if (want.sqrMagnitude < 1e-4f || now.sqrMagnitude < 1e-4f) return;
        float yaw = Vector3.SignedAngle(now, want, Vector3.up);
        transform.RotateAround(head.position, Vector3.up, yaw);
    }

    Transform FindHead()
    {
        foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == "CenterEyeAnchor") return t;
        return Camera.main != null ? Camera.main.transform : null;
    }
}
