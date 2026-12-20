using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 37단계 (11/22): 휴대폰 소음원 인터랙션 설치 — 스피커 아저씨에 PhoneSpeakerVillain, 뉴스 소리(문장 무작위), 씬 3 연결
public static class Subway1122Setup
{
    const string A = "Assets/_Project/AudioSFX/";
    static AudioClip Clip(string rel) => AssetDatabase.LoadAssetAtPath<AudioClip>(A + rel);

    [MenuItem("Tools/Subway Setup/37. 휴대폰 인터랙션 설치 (빼앗기·화면 끄기·던지기·돌려주기)")]
    public static void Run()
    {
        var carGo = GameObject.Find("SubwayCar_Root"); if (carGo == null) { Debug.LogError("[Subway Setup] SubwayCar_Root 필요"); return; }
        var pivot = carGo.transform.Find("SwayPivot") ?? carGo.transform;
        var speakerT = pivot.Find("NPC_Phone_Speaker"); var phone = pivot.Find("Prop_Phone");
        if (speakerT == null || phone == null) { Debug.LogError("[Subway Setup] 37: NPC_Phone_Speaker / Prop_Phone 없음 — 메뉴 29 먼저"); return; }
        var pv = speakerT.GetComponent<PhoneSpeakerVillain>(); if (pv == null) pv = Undo.AddComponent<PhoneSpeakerVillain>(speakerT.gameObject);
        Undo.RecordObject(pv, "phone");
        pv.speaker = speakerT.GetComponent<NpcReactor>(); pv.phone = phone; pv.news = phone.GetComponent<NoiseSource>();
        var m1 = pivot.Find("NPC_Phone_Mob1_Headset"); var m2 = pivot.Find("NPC_Phone_Mob2_Office");
        pv.mobHeadset = m1 != null ? m1.GetComponent<NpcReactor>() : null; pv.mobOffice = m2 != null ? m2.GetComponent<NpcReactor>() : null;
        pv.heyClip = Clip("Phone/Phone_Villain_Hey.wav"); pv.coughClip = Clip("Phone/Phone_Villain_Cough.wav");
        pv.laughMale = Clip("Mob/Mob_Laugh_Male.wav"); pv.laughFemale = Clip("Mob/Mob_Laugh_Female.wav"); pv.impactClip = Clip("Seller/Cart_Bump.wav");
        EditorUtility.SetDirty(pv);

        // 뉴스 소리: 문장 4개 무작위 + 가끔 긴 뉴스 한 토막, 다른 소음원처럼 1m 안 최대
        if (pv.news != null)
        {
            Undo.RecordObject(pv.news, "news");
            // 11/22 2차: 문장 클립을 이어 붙이면 문장 사이가 끊겨 들려서 → 끊김 없는 긴 뉴스(103초)를 무작위 지점부터 반복
            pv.news.playlist = new AudioClip[0];
            pv.news.loopClip = Clip("Phone/Phone_News_Long.wav"); pv.news.randomStart = true;
            pv.news.volume = 1f; pv.news.minDistance = 2.0f; pv.news.maxDistance = 10f;   // 11/22 2차: 잘 안 들려서 — 잡상인 선전과 같은 기준(2m 안 최대)
            var hp = phone.GetComponent<AudioHighPassFilter>(); if (hp != null) { Undo.RecordObject(hp, "hp"); hp.cutoffFrequency = 300f; }   // 450→300: 폰 스피커 느낌은 남기고 덜 가늘게
            if (AssetImporter.GetAtPath(A + "Phone/Phone_News_Long.wav") is AudioImporter ai)   // 재생 시작이 늦지 않게 미리 불러 둠
            {
                var st = ai.defaultSampleSettings; st.loadType = AudioClipLoadType.CompressedInMemory; st.preloadAudioData = true; ai.defaultSampleSettings = st;   // Unity 6: 미리 불러오기는 SampleSettings 안으로 옮겨짐
                ai.SaveAndReimport();
            }
            var src = phone.GetComponent<AudioSource>(); if (src != null) { Undo.RecordObject(src, "src"); src.minDistance = 2.0f; src.maxDistance = 10f; src.volume = 1f; src.priority = 40; }
            EditorUtility.SetDirty(pv.news);
        }
        // 씬 3에 연결
        var sc = Object.FindFirstObjectByType<SubwayScenes>();
        string scMsg = "⚠ SubwayScenes 없음 — 메뉴 33 먼저";
        if (sc != null && sc.scenes.Count >= 3)
        {
            Undo.RecordObject(sc, "scene3");
            sc.scenes[2].puzzle = pv; sc.scenes[2].maxSeconds = 90f; sc.scenes[2].reactionSeconds = 5f;
            EditorUtility.SetDirty(sc); scMsg = "씬 3 인터랙션으로 연결 (제한 90초)";
        }
        EditorSceneManager.MarkSceneDirty(carGo.scene);
        Selection.activeGameObject = speakerT.gameObject;
        Debug.Log($"[Subway Setup] 37 완료 — PhoneSpeakerVillain · 뉴스: 긴 뉴스 무작위 지점부터 반복 · 대학생 {(pv.mobHeadset != null ? "OK" : "⚠")} · 직장인 {(pv.mobOffice != null ? "OK" : "⚠")} · {scMsg}\n" +
                  "테스트: Play → 씬 3에서 NPC_Phone_Speaker의 PhoneSpeakerVillain ⋮ '테스트 1'(화면 끄기·돌려주기) / '테스트 2'(던지기), 또는 N 키. Ctrl+S");
    }
}

/// 38단계 (11/22): 과자 완성도 UI 설치 — 이미지가 있으면 자동 연결 (Assets/_Project/UI/Snack/Cookie_Full.png · Cookie_Empty.png)
public static class SubwaySnackUISetup
{
    const string Dir = "Assets/_Project/UI/Snack";
    [MenuItem("Tools/Subway Setup/38. 과자 완성도 UI 설치 (이미지 받으면 다시 실행)")]
    public static void Run()
    {
        System.IO.Directory.CreateDirectory(Dir);
        Sprite Load(string n)
        {
            string p = $"{Dir}/{n}";
            if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) return null;
            // 12/05: 스프라이트 모드가 Multiple로 들어오면 Sprite를 못 불러와서(=임시 주황 원) → Single로 고정
            if (ti.textureType != TextureImporterType.Sprite || ti.spriteImportMode != SpriteImportMode.Single) { ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.alphaIsTransparency = true; ti.mipmapEnabled = false; ti.maxTextureSize = 512; ti.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Sprite>(p);
        }
        var go = GameObject.Find("SnackProgressUI_Manager");
        if (go == null) { go = new GameObject("SnackProgressUI_Manager"); Undo.RegisterCreatedObjectUndo(go, "snack ui"); }
        var ui = go.GetComponent<SnackProgressUI>(); if (ui == null) ui = Undo.AddComponent<SnackProgressUI>(go);
        Undo.RecordObject(ui, "snack ui");
        ui.snack = Object.FindFirstObjectByType<SnackVillain>(FindObjectsInactive.Include);
        ui.fullSprite = Load("Cookie_Full.png"); ui.emptySprite = Load("Cookie_Empty.png");
        EditorUtility.SetDirty(ui); EditorSceneManager.MarkSceneDirty(go.scene);
        Debug.Log($"[Subway Setup] 38 완료 — 과자 {(ui.snack != null ? "OK" : "⚠ 없음")} · 이미지 {(ui.fullSprite != null && ui.emptySprite != null ? "조원 이미지 사용" : "아직 없음 → 임시 원으로 표시")}\n" +
                  $"이미지를 받으면 {Dir}/Cookie_Full.png(채워진 과자) · Cookie_Empty.png(빈 과자·외곽선)로 넣고 이 메뉴 다시 실행. Ctrl+S");
    }
}
