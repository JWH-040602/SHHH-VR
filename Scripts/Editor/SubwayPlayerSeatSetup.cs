using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 22단계 (10/27): 플레이어가 의자에 앉은 채로 시작
///  Camera Rig(바닥 기준)를 소음 빌런 맞은편(-X쪽) 의자로 옮기고 통로(빌런 쪽)를 보게 함.
///  실제로 의자에 앉아서 플레이하면 VR 속에서도 의자에 앉은 높이가 됨.
///  PlayerBodyBlocker는 처음 자리에서 0.45m 벗어날 때까지(텔레포트·일어나 걸어 나가기) 의자와 겹쳐도 밀어내지 않음.
public static class SubwayPlayerSeatSetup
{
    const float PlayerSide = -1f;      // 빌런 맞은편
    const float PlayerZ = 1.45f;       // 빌런(2.0m)과 살짝 엇갈리게 — 정면으로 눈 마주치지 않고 비스듬히 보임

    [MenuItem("Tools/Subway Setup/22. 시작 위치: 의자에 앉아서 시작")]
    public static void Run()
    {
        var car = GameObject.Find("SubwayCar_Root");
        var rig = GameObject.Find("[BuildingBlock] Camera Rig");
        if (car == null || rig == null) { Debug.LogError("[Subway Setup] SubwayCar_Root 또는 [BuildingBlock] Camera Rig 없음"); return; }
        var seat = SubwaySeatFinder.Find(car.transform, PlayerSide, PlayerZ);
        Undo.RecordObject(rig.transform, "player seat");
        var p = car.transform.TransformPoint(seat.local);
        rig.transform.position = new Vector3(p.x, car.transform.position.y, p.z);
        rig.transform.rotation = car.transform.rotation * Quaternion.LookRotation(new Vector3(seat.faceSign, 0f, 0f));
        if (rig.GetComponent<StartFacing>() == null) Undo.AddComponent<StartFacing>(rig);   // 11/12: 헤드셋 방향과 상관없이 맞은편 좌석을 보며 시작
        var blocker = rig.GetComponent<PlayerBodyBlocker>();
        if (blocker != null) { Undo.RecordObject(blocker, "grace"); blocker.seatedStartGrace = 0.45f; }
        EditorSceneManager.MarkSceneDirty(rig.scene);
        Debug.Log($"[Subway Setup] 22 완료 — 시작 위치 {(PlayerSide > 0 ? "+X" : "-X")}쪽 의자 z={PlayerZ}m {(seat.found ? $"(의자 높이 {seat.height:F2}m)" : "(⚠ 의자 못 찾음 — 기본 위치)")}, 통로 쪽을 봄. 실제로 의자에 앉아서 플레이하세요. Ctrl+S");
    }
}
