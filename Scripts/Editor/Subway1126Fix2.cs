using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 44단계 (11/26 2차): Quest 테스트 반영 — 할아버지 의자에 붙이기(SeatSnap), 소리 증폭 16dB, 몸 밀어내기 부드럽게
public static class Subway1126Fix2
{
    [MenuItem("Tools/Subway Setup/44. 11월 26일 2차 수정 값 적용 (할아버지·소리·벽)")]
    public static void Run()
    {
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == "NPC_Seller_Mob2_Grandpa" && t.GetComponent<SeatSnap>() == null) { Undo.AddComponent<SeatSnap>(t.gameObject); Debug.Log("[Subway Setup] 44: 할아버지에 SeatSnap — Play 0.6초 뒤 의자에 맞춰 내려감 (로그 [SeatSnap])"); }
        foreach (var m in Object.FindObjectsByType<SubwayAudioMix>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { Undo.RecordObject(m, "mix"); m.metaXRBoostDb = 16f; EditorUtility.SetDirty(m); }
        foreach (var b in Object.FindObjectsByType<PlayerBodyBlocker>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { Undo.RecordObject(b, "blk"); b.pushSmoothing = 0.35f; b.wallFadeRange = 0.25f; EditorUtility.SetDirty(b); }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[Subway Setup] 44 완료 — Ctrl+S");
    }
}
