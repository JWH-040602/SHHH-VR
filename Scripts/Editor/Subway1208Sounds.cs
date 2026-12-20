using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 54단계 (12/08): 새 소리 연결 (_Incoming/Sound_1208 → AudioSFX, 잘라서·음량 맞춤)
///  · 휴대폰: 아저씨 '어흠'(양쪽 둘러본 뒤) / 헤드셋 대학생 휘파람(폰 돌려주거나 바닥에 던졌을 때)
///  · 잡상인: 카트가 밀려 굴러갈 때 헤드셋 대학생 박수
///  · 코골이: '컹!' 깨는 소리(눈 뜬 모델로 바뀔 때) / 헛기침(모브들 정자세 뒤) / 가방 모브 몰래 웃음(작게)
public static class Subway1208Sounds
{
    const string A = "Assets/_Project/AudioSFX";
    [MenuItem("Tools/Subway Setup/54. 12-08 새 소리 연결 (어흠·휘파람·박수·컹·헛기침·몰래 웃음)")]
    public static void Run()
    {
        var log = new System.Collections.Generic.List<string>();
        AudioClip C(string p) { var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"{A}/{p}"); if (c == null) log.Add("⚠ 없음: " + p); return c; }
        var phone = Object.FindFirstObjectByType<PhoneSpeakerVillain>(FindObjectsInactive.Include);
        if (phone != null) { Undo.RecordObject(phone, "sounds"); phone.ahemClip = C("Phone/Phone_Noise_Ahem.wav"); phone.whistleClip = C("Mob/Mob_Headset_Whistle.wav"); phone.officeGiggleClip = C("Mob/Mob_Office_Giggle.wav"); EditorUtility.SetDirty(phone); log.Add("휴대폰: 어흠·휘파람·직장인 웃음"); }
        // 12/08: 휴대폰 소리 교체 — '휴대폰 소음.mp3'의 1:00~7:00을 잘라 Phone_Video_Long.ogg로 (크기는 예전 뉴스와 같게), 시작은 원본 1:00~5:00 사이 무작위
        if (phone != null && phone.news != null)
        {
            const string vp = A + "/Phone/Phone_Video_Long.ogg";
            if (AssetImporter.GetAtPath(vp) is AudioImporter vi)
            {
                var st = vi.defaultSampleSettings; st.loadType = AudioClipLoadType.CompressedInMemory; st.preloadAudioData = true; vi.defaultSampleSettings = st; vi.forceToMono = true; vi.SaveAndReimport();
            }
            Undo.RecordObject(phone.news, "news");
            var vc = C("Phone/Phone_Video_Long.ogg");
            if (vc != null) { phone.news.loopClip = vc; phone.news.randomStart = true; phone.news.randomStartMax = 240f; EditorUtility.SetDirty(phone.news); log.Add("휴대폰 소리 → Phone_Video_Long (시작 0~240초 무작위)"); }
        }
        var seller = Object.FindFirstObjectByType<SellerVillain>(FindObjectsInactive.Include);
        if (seller != null)
        {
            Undo.RecordObject(seller, "sounds"); seller.clapClip = C("Mob/Mob_Headset_Clap.wav");
            GameObject hs = null;
            foreach (var r in Object.FindObjectsByType<NpcReactor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (r.name == "NPC_Phone_Mob1_Headset") hs = r.gameObject;
            seller.clapper = hs != null ? hs.GetComponent<NpcReactor>() : null;
            EditorUtility.SetDirty(seller); log.Add($"잡상인: 박수 ({(seller.clapper != null ? "헤드셋 대학생" : "⚠ 헤드셋 대학생 못 찾음")})");
        }
        var snore = Object.FindFirstObjectByType<SnoreVillain>(FindObjectsInactive.Include);
        if (snore != null) { Undo.RecordObject(snore, "sounds"); snore.wakeSnortClip = C("Snore/Snore_Noise_WakeSnort.wav"); snore.clearThroatClip = C("Snore/Snore_Noise_ClearThroat.wav"); snore.bagSnickerClip = C("Snore/Snore_Mob1_Snicker.wav"); EditorUtility.SetDirty(snore); log.Add("코골이: 컹·헛기침·몰래 웃음"); }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[Subway Setup] 54 완료 — " + string.Join(" / ", log) + ". Ctrl+S");
    }
}
