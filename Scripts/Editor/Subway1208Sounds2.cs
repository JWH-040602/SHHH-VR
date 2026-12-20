using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 55단계 (12/08 2차): 새 소리 연결
///  · 씬 3: 폰 뺏을 때 대학생 gasp1 / 직장인 gasp2
///  · 씬 2: 임산부 웃음(girl-laughinh scene2) / 카트가 굴러가는 걸 본 때 ~ 잡상인 헐떡임까지 책 모브·헤드셋 대학생(man-laughs2)·흰옷 모브·과자 학생(girl-laughing)
///  · 씬 1: 해결 뒤 책 모브(man-laughs)·흰옷 모브(girl-laughing scene1)
///  · 오프닝: 쉬-이 → old-men-shh, 휙 → car-stop-breaks 앞 1초
public static class Subway1208Sounds2
{
    const string A = "Assets/_Project/AudioSFX";
    [MenuItem("Tools/Subway Setup/55. 12-08 새 소리 연결 2 (헉·웃음·오프닝 쉬잇·브레이크)")]
    public static void Run()
    {
        var log = new System.Collections.Generic.List<string>();
        AudioClip C(string p) { var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"{A}/{p}"); if (c == null) log.Add("⚠ 없음: " + p); return c; }
        var phone = Object.FindFirstObjectByType<PhoneSpeakerVillain>(FindObjectsInactive.Include);
        if (phone != null) { Undo.RecordObject(phone, "s"); phone.headsetGaspClip = C("Mob/Mob_Headset_Gasp.wav"); phone.officeGaspClip = C("Mob/Mob_Office_Gasp.wav"); phone.headsetLaughClip = C("Mob/Crowd_Male_LongChuckle.wav"); if (phone.news != null) { Undo.RecordObject(phone.news, "s"); phone.news.volume = 0.85f; EditorUtility.SetDirty(phone.news); } EditorUtility.SetDirty(phone); log.Add("씬 3 헉·대학생 웃음·휴대폰 소리 0.85"); }   // 12/08 3차: 휴대폰 소리 1→0.85
        var seller = Object.FindFirstObjectByType<SellerVillain>(FindObjectsInactive.Include);
        if (seller != null) { Undo.RecordObject(seller, "s"); seller.pregnantGiggleClip = C("Seller/Seller_Mob1_Pregnant_Giggle.wav"); seller.othersMaleLaugh = C("Mob/Crowd_Male_LongChuckle.wav"); seller.othersFemaleLaugh = C("Mob/Crowd_Female_LongChuckle.wav"); EditorUtility.SetDirty(seller); log.Add("씬 2 임산부·다른 씬 사람들 웃음"); }
        var snack = Object.FindFirstObjectByType<SnackVillain>(FindObjectsInactive.Include);
        if (snack != null) { Undo.RecordObject(snack, "s"); snack.bookChuckleClip = C("Snack/Snack_Mob1_Book_Chuckle.wav"); snack.whiteChuckleClip = C("Snack/Snack_Mob2_White_Chuckle.wav"); EditorUtility.SetDirty(snack); log.Add("씬 1 해결 뒤 웃음"); }
        var op = Object.FindFirstObjectByType<SubwayOpening>(FindObjectsInactive.Include);
        if (op != null)
        {
            foreach (var n in new[] { "Opening/Opening_Shush_OldMan.wav", "Opening/Opening_Brake.wav" })
                if (AssetImporter.GetAtPath($"{A}/{n}") is AudioImporter ai) { var st = ai.defaultSampleSettings; st.loadType = AudioClipLoadType.DecompressOnLoad; st.preloadAudioData = true; ai.defaultSampleSettings = st; ai.SaveAndReimport(); }
            Undo.RecordObject(op, "s"); op.shushClip = C("Opening/Opening_Shush_OldMan.wav"); op.shushVolume = 0.85f; op.titleWhooshClip = C("Opening/Opening_Brake.wav"); op.whooshVolume = 0.72f; EditorUtility.SetDirty(op); log.Add("오프닝 쉬잇 0.85·브레이크 0.72");   // 12/08 3차: 쉬잇 1→0.85, 브레이크 0.6→0.72
        }
        // 엔딩 음악 — SubwayEnding은 Play 때 붙기도 해서, SubwayScenes 오브젝트에 미리 붙여 두고 연결
        var scenes = Object.FindFirstObjectByType<SubwayScenes>(FindObjectsInactive.Include);
        if (scenes != null)
        {
            const string mp = A + "/Opening/Ending_Music.ogg";
            if (AssetImporter.GetAtPath(mp) is AudioImporter mi) { var st = mi.defaultSampleSettings; st.loadType = AudioClipLoadType.Streaming; mi.defaultSampleSettings = st; mi.SaveAndReimport(); }
            var en = scenes.GetComponent<SubwayEnding>(); if (en == null) en = Undo.AddComponent<SubwayEnding>(scenes.gameObject);
            Undo.RecordObject(en, "s"); en.endingMusic = C("Opening/Ending_Music.ogg"); EditorUtility.SetDirty(en); log.Add("엔딩 음악");
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[Subway Setup] 55 완료 — " + string.Join(" / ", log) + ". Ctrl+S");
    }
}
