using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 51단계 (12/03): 문구 확정 반영 — SubwayTexts.cs의 문구로 씬에 저장된 값을 모두 덮어씀 (몇 번 눌러도 같은 결과)
///  시작 화면 버튼·안내 / 오프닝 세 줄 / 카드 뒤 시작 안내 / 미션 카드 4개 / 과자·휴대폰·코골이 행동 안내
public static class Subway1203Texts
{
    [MenuItem("Tools/Subway Setup/51. 문구 확정 반영 (12/03)")]
    public static void Run()
    {
        var log = new List<string>();
        T Get<T>() where T : Object => Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);

        var op = Get<SubwayOpening>();
        if (op != null)
        {
            Undo.RecordObject(op, "texts");
            op.startButtonText = SubwayTexts.StartButton; op.startHintText = SubwayTexts.StartHint;
            op.line1 = SubwayTexts.OpeningLine1; op.line2 = SubwayTexts.OpeningLine2; op.line3 = SubwayTexts.OpeningLine3;
            EditorUtility.SetDirty(op); log.Add("시작 화면 버튼·안내, 오프닝 세 줄");
        }
        else log.Add("⚠ SubwayOpening 없음");

        var sc = Get<SubwayScenes>();
        if (sc != null)
        {
            Undo.RecordObject(sc, "texts");
            sc.startPromptText = SubwayTexts.StartPrompt;
            sc.cardMinSeconds = 10f; sc.editorCardSeconds = 5f;   // 문구가 길어져서 카드 시간 늘림 (Quest 7→10초, 에디터 3→5초)
            int n = Mathf.Min(sc.scenes.Count, SubwayTexts.Missions.Length);
            for (int i = 0; i < n; i++) sc.scenes[i].mission = SubwayTexts.Missions[i];
            EditorUtility.SetDirty(sc); log.Add($"카드 뒤 시작 안내, 미션 카드 {n}개");
        }
        else log.Add("⚠ SubwayScenes 없음");

        var snack = Get<SnackProgressUI>();
        if (snack != null) { Undo.RecordObject(snack, "texts"); snack.collectText = SubwayTexts.SnackCollect; snack.collectTextRange = 1.0f; EditorUtility.SetDirty(snack); log.Add("과자 모으기 안내(1.0m 안에서)"); }
        else log.Add("⚠ SnackProgressUI 없음");

        var phone = Get<PhoneSpeakerVillain>();
        if (phone != null) { Undo.RecordObject(phone, "texts"); phone.grabHintText = SubwayTexts.PhoneGrab; phone.screenHintText = SubwayTexts.PhoneScreen; phone.returnHintText = SubwayTexts.PhoneReturn; EditorUtility.SetDirty(phone); log.Add("휴대폰 화면·돌려주기 안내"); }
        else log.Add("⚠ PhoneSpeakerVillain 없음");

        var snore = Get<SnoreVillain>();
        if (snore != null) { Undo.RecordObject(snore, "texts"); snore.headText = SubwayTexts.SnoreHead; snore.legText = SubwayTexts.SnoreLegs; EditorUtility.SetDirty(snore); log.Add("코골이 고개·다리 안내"); }
        else log.Add("⚠ SnoreVillain 없음");

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[Subway Setup] 51 완료 — " + string.Join(" · ", log) + "\n잡상인 '손을 휘둘러 미세요!'는 코드에서 바로 읽음. Ctrl+S 후 Play로 확인");
    }
}
