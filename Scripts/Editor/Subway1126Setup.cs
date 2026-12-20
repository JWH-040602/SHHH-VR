using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 41단계 (11/26): 소리 크기 조절판(SubwayAudioMix) 설치 + Meta XR Audio 켜기
///  · SubwayScenes 오브젝트에 SubwayAudioMix를 붙임 — 인스펙터에서 종류별 크기·Meta XR Audio 켜기/끄기
///  · 시작값은 11/24 Quest 테스트 피드백 기준 (이미 붙어 있으면 값은 건드리지 않음)
public static class Subway1126Setup
{
    [MenuItem("Tools/Subway Setup/41. 소리 크기 조절판 설치 (Meta XR Audio·종류별 크기)")]
    public static void Run()
    {
        var sc = Object.FindFirstObjectByType<SubwayScenes>();
        if (sc == null) { Debug.LogError("[Subway Setup] 41: SubwayScenes 없음 (메뉴 33 먼저)"); return; }
        var mix = sc.GetComponent<SubwayAudioMix>();
        if (mix == null) { mix = Undo.AddComponent<SubwayAudioMix>(sc.gameObject); Debug.Log("[Subway Setup] 41: SubwayAudioMix 추가 — 시작값: 과자 먹기 0.7 · 씹기 0.7 · 책장 0.65 · 과자 모브 목소리 0.7 · 뉴스 1.5 · 휴대폰 모브 목소리 1.6"); }
        else Debug.Log("[Subway Setup] 41: SubwayAudioMix 이미 있음 — 값 유지");
        Selection.activeGameObject = sc.gameObject;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[Subway Setup] 41 완료 — Ctrl+S. Play 중 SubwayAudioMix 값을 바꾸면 바로 들림 (Meta XR Audio 체크로 켜고 끄며 비교)");
    }
}
