using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 46단계 (11/26): 오프닝 소리 파일 연결 (_Incoming/Sound_1126 → AudioSFX/Opening, 자르기·크기 맞춤 완료본)
///  · Meta XR Audio(방향감) 판단: 쉬-이(타이틀 위치에서 나는 사람 목소리)·휙(타이틀이 달려옴)·열차 진입(터널에서 다가옴)·찰칵 X
///    → 3D + Meta XR: 쉬-이, 휙, 열차 진입 / 2D(방향 없음): 승강장 웅성임(배경), 진입 멜로디(승강장 전체 스피커), 찰칵(화면 효과음)
///  · 진입 멜로디 = '서울 지하철 진입음' 처음 7초
public static class Subway1126OpeningSound
{
    const string D = "Assets/_Project/AudioSFX/Opening/";

    [MenuItem("Tools/Subway Setup/46. 오프닝 소리 파일 연결 (쉬-이·휙·찰칵·진입 멜로디·열차·승강장)")]
    public static void Run()
    {
        Imp("Opening_Shush.wav", true, AudioClipLoadType.DecompressOnLoad);
        Imp("Opening_Whoosh.wav", true, AudioClipLoadType.DecompressOnLoad);
        Imp("Opening_Shutter.wav", true, AudioClipLoadType.DecompressOnLoad);
        Imp("Opening_ApproachMelody.wav", false, AudioClipLoadType.CompressedInMemory);
        Imp("Opening_TrainArrive.wav", true, AudioClipLoadType.CompressedInMemory);
        Imp("Opening_PlatformAmbience.ogg", false, AudioClipLoadType.Streaming);
        var op = Object.FindFirstObjectByType<SubwayOpening>();
        if (op == null) { Debug.LogError("[Subway Setup] 46: SubwayOpening 없음 (메뉴 42 먼저)"); return; }
        Undo.RecordObject(op, "opening sound");
        op.shushClip = C("Opening_Shush.wav"); op.shushVolume = 1f;
        op.titleWhooshClip = C("Opening_Whoosh.wav"); op.whooshVolume = 0.65f; op.shushDelay = 0.5f; op.shushPuff = 0.25f; op.shushMinDistance = 6f; op.afterShush = 1f; op.lightMax = 16f;
        op.shutterClip = C("Opening_Shutter.wav"); op.shutterVolume = 0.9f;
        op.arrivalAnnounceClip = C("Opening_ApproachMelody.wav"); op.announceVolume = 0.7f;
        op.arrivalClip = C("Opening_TrainArrive.wav"); op.arrivalVolume = 1f;
        op.platformAmbienceClip = C("Opening_PlatformAmbience.ogg"); op.ambienceVolume = 0.45f;
        op.arrivalSeconds = 10.5f; op.trainDelay = 1.2f; op.lightFrom = 30f; op.lightTo = 9f; op.tunnelMouth = 14.5f; op.windStrength = 0.6f;   // B안
        EditorUtility.SetDirty(op);
        // 11/26: 지하철 안 소리 조금 더 크게 — 방송 음량 0.6→0.8 (+ SubwayAudioMix의 증폭: 주행음 +4dB, 방송 +5dB)
        foreach (var d in Object.FindObjectsByType<SubwaySoundDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { Undo.RecordObject(d, "vol"); d.announceVolume = 0.8f; EditorUtility.SetDirty(d); }
        foreach (var m in Object.FindObjectsByType<SubwayAudioMix>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { Undo.RecordObject(m, "vol"); m.trainGainDb = 4f; m.announceGainDb = 5f; EditorUtility.SetDirty(m); }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[Subway Setup] 46 완료 — 오프닝 소리 6개 연결 + 열차 진입 B안(터널 빛·바람) 값 + 지하철 주행음 +4dB·방송 0.8 & +5dB. Ctrl+S");
    }
    static AudioClip C(string f) { var c = AssetDatabase.LoadAssetAtPath<AudioClip>(D + f); if (c == null) Debug.LogWarning("[Subway Setup] 46: 없음 " + f); return c; }
    static void Imp(string f, bool mono, AudioClipLoadType load)
    {
        var imp = AssetImporter.GetAtPath(D + f) as AudioImporter; if (imp == null) return;
        imp.forceToMono = mono;
        var s = imp.defaultSampleSettings; s.loadType = load; s.compressionFormat = load == AudioClipLoadType.DecompressOnLoad ? AudioCompressionFormat.ADPCM : AudioCompressionFormat.Vorbis; s.quality = 0.7f;
        s.preloadAudioData = load != AudioClipLoadType.Streaming;
        imp.defaultSampleSettings = s; imp.SaveAndReimport();
    }
}
