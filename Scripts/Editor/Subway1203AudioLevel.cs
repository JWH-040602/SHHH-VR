using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 50단계 (12/03): 12/01 외부 멘토링 피드백 — "지하철 내부 방송·배경 소음이 너무 크다, 조금 줄여도 된다"
///  · 소리 조절판(SubwayAudioMix)의 지하철 소리(주행음·가속·감속·터널·문) +4dB → -3dB, 안내방송 +5dB → -2dB (2차: 처음 0/+1에서 3dB씩 더 줄임)
///  · 인물·소품 소리(소음원·모브 반응)는 그대로 — 멘토링에서 오히려 더 크게 해 달라고 함 (사운드 파일 받은 뒤 작업)
///  · Play 중 SubwayAudioMix의 Train Gain Db / Announce Gain Db를 바꾸면 0.5초 안에 바로 들림 → 맞는 값을 알려 주면 고정
public static class Subway1203AudioLevel
{
    public const float TrainDb = -6f, AnnounceDb = -5f;   // 12/03 2차: 0/+1 → -3/-2 / 3차(Quest 테스트 후): -6/-5
    public const float ModelBoostDb = 19f;                // 3차: 인물·소품 소리(Meta XR Audio 증폭) 16 → 19 (+3dB)

    [MenuItem("Tools/Subway Setup/50. 지하철 방송·배경 소음 줄이기 (12/03 멘토링)")]
    public static void Run()
    {
        var mix = Object.FindFirstObjectByType<SubwayAudioMix>(FindObjectsInactive.Include);
        if (mix == null) { Debug.LogError("[Subway Setup] 50 — SubwayAudioMix(소리 조절판)가 씬에 없음"); return; }
        Undo.RecordObject(mix, "audio level");
        float t0 = mix.trainGainDb, a0 = mix.announceGainDb, m0 = mix.metaXRBoostDb;
        mix.trainGainDb = TrainDb; mix.announceGainDb = AnnounceDb; mix.metaXRBoostDb = ModelBoostDb;
        EditorUtility.SetDirty(mix);
        EditorSceneManager.MarkSceneDirty(mix.gameObject.scene);
        Selection.activeGameObject = mix.gameObject;
        Debug.Log($"[Subway Setup] 50 완료 — 지하철 소리(주행·가속·감속·터널·문) {t0:+0;-0;0}dB → {TrainDb:+0;-0;0}dB, 안내방송 {a0:+0;-0;0}dB → {AnnounceDb:+0;-0;0}dB (각 {TrainDb - t0:+0;-0;0}dB·{AnnounceDb - a0:+0;-0;0}dB)\n" +
                  $"인물·소품 소리(소음원·모브) {m0:F0} → {ModelBoostDb:F0}dB. Ctrl+S → Play에서 들어 보고, 더 줄이거나 키우려면 Play 중 SubwayAudioMix의 Train Gain Db / Announce Gain Db를 바꿔 보세요 (바로 들림)");
    }
}
