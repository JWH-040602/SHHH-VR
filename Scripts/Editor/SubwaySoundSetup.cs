using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 11단계: 지하철 1막 사운드 배치.
///  ① 사운드 가져오기 설정 (모노·압축 — Quest용)
///  ② 옛 사운드 정리: LastStationAnouncement·SubwayAmbience 파일은 휴지통으로, Ambience_Train 끄기, 옛 SubwayAmbience 스크립트 끄기
///  ③ SubwayCar_Root 아래 SubwaySound 생성: 천장 스피커 3 · 문 3곳 · 바닥 소리 위치 + SubwaySoundDirector에 파일 연결
///  ④ SubwayJourney에 노선(홍대입구→합정→당산→영등포구청→문래)·방송 파일·타이밍 값 입력
/// 다시 실행해도 됨 (SubwaySound는 지우고 새로 만듦). 실행 후 Ctrl+S 저장.
/// 값만 바꾸고 싶으면 메뉴를 다시 누르지 말고 SubwaySound / SubwayJourney 인스펙터에서 직접 수정.
/// </summary>
public static class SubwaySoundSetup
{
    const string AnnDir = "Assets/_Project/AudioVoice/Subway/Announcements/";
    const string SfxDir = "Assets/_Project/AudioSFX/Subway/Train/";
    const string BedDir = "Assets/_Project/AudioAmbience/Subway/";
    const string DoorOpenPath = "Assets/_Project/AudioSFX/Subway/DoorOpenClose.mp3";
    static readonly string[] TrashPaths = {
        "Assets/_Project/AudioSFX/Subway/LastStationAnouncement.mp3",
        "Assets/_Project/AudioAmbience/Subway/SubwayAmbience.wav" };

    [MenuItem("Tools/Subway Setup/11. 사운드 배치 (방송·문·주행음)")]
    public static void Run()
    {
        var car = GameObject.Find("SubwayCar_Root");
        var journey = Object.FindFirstObjectByType<SubwayJourney>();
        if (car == null || journey == null) { Debug.LogError("[Subway Setup] SubwayCar_Root / SubwayJourney 필요"); return; }

        // ① 가져오기 설정
        foreach (var dir in new[] { AnnDir, SfxDir, BedDir })
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { dir.TrimEnd('/') }))
                ConfigureImport(AssetDatabase.GUIDToAssetPath(guid));
        ConfigureImport(DoorOpenPath);

        // ② 옛 사운드 정리
        var amb = GameObject.Find("Ambience_Train");
        if (amb != null) { Undo.RecordObject(amb, "Disable Ambience_Train"); amb.SetActive(false); }
        foreach (var old in Object.FindObjectsByType<SubwayAmbience>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { Undo.RecordObject(old, "Disable SubwayAmbience"); old.enabled = false; }
        foreach (var p in TrashPaths)
            if (AssetDatabase.LoadAssetAtPath<Object>(p) != null && AssetDatabase.MoveAssetToTrash(p))
                Debug.Log($"[Subway Setup] 휴지통으로 이동: {p}");

        // ③ 위치 계산 — 객차 모델 크기 · 열리는 문 쪽
        var carT = car.transform;
        var model = carT.GetComponentsInChildren<Renderer>(true)
            .Where(r => r.name.StartsWith("Door_") || (!r.name.Contains("Video") && !r.name.StartsWith("Handle") && r.GetComponentInParent<SubwayHandles>() == null && r.transform.parent?.name != "Videos"))
            .ToList();
        var b = model[0].bounds; foreach (var r in model) b.Encapsulate(r.bounds);
        float floorY = carT.position.y, carX = carT.position.x;
        float ceilY = Mathf.Min(b.max.y - 0.12f, floorY + 2.3f);

        var doorRs = model.Where(r => r.name.StartsWith("Door_")).ToList();
        var doorL = doorRs.FirstOrDefault(r => r.name == "Door_L");
        float side = doorL != null ? Mathf.Sign(doorL.bounds.center.x - carX) : 1f;
        var doorZs = new List<float>();
        foreach (var r in doorRs.Where(r => Mathf.Sign(r.bounds.center.x - carX) == side).OrderBy(r => r.bounds.center.z))
        {
            float z = r.bounds.center.z;
            int k = doorZs.FindIndex(v => Mathf.Abs(v - z) < 1.2f);
            if (k < 0) doorZs.Add(z); else doorZs[k] = (doorZs[k] + z) * 0.5f;
        }
        if (doorZs.Count == 0) { doorZs.AddRange(new[] { -4.05f, 0f, 4.05f }); Debug.LogWarning("[Subway Setup] 문 위치를 못 찾아 기본값(z = -4.05, 0, 4.05) 사용"); }

        // ③ SubwaySound 생성
        var oldRoot = carT.Find("SubwaySound");
        if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot.gameObject);
        var root = new GameObject("SubwaySound");
        Undo.RegisterCreatedObjectUndo(root, "SubwaySound");
        root.transform.SetParent(carT, false);

        var floor = new GameObject("FloorPoint").transform;
        floor.SetParent(root.transform, false);
        floor.position = new Vector3(b.center.x, floorY + 0.3f, b.center.z);

        var speakers = new List<AudioSource>();
        float len = b.size.z;
        foreach (float f in new[] { -0.3f, 0f, 0.3f })
        {
            var s = MakeSource(root.transform, $"CeilingSpeaker_{speakers.Count + 1}", new Vector3(b.center.x, ceilY, b.center.z + f * len), 1.5f, 14f);
            var hp = s.gameObject.AddComponent<AudioHighPassFilter>(); hp.cutoffFrequency = 320f;   // 작은 천장 스피커 음색
            var lp = s.gameObject.AddComponent<AudioLowPassFilter>();  lp.cutoffFrequency = 6000f;
            speakers.Add(s);
        }
        var doors = new List<AudioSource>();
        foreach (float z in doorZs)
            doors.Add(MakeSource(root.transform, $"DoorSound_{doors.Count + 1}", new Vector3(carX + side * 1.2f, floorY + 1.1f, z), 1f, 10f));

        var d = root.AddComponent<SubwaySoundDirector>();
        d.journey = journey; d.sway = Object.FindFirstObjectByType<SubwaySway>();
        d.ceilingSpeakers = speakers.ToArray(); d.doorSources = doors.ToArray(); d.floorPoint = floor;
        d.runLoop = Clip(BedDir + "SFX_Run_Loop.wav");
        d.tunnelLoop = Clip(BedDir + "SFX_Tunnel_Loop.wav");
        d.idleLoop = Clip(BedDir + "SFX_Stop_Idle_Loop.wav");
        d.departAccel = Clip(SfxDir + "SFX_Depart_Accel.wav");
        d.brakeArrive = Clip(SfxDir + "SFX_Brake_Arrive.wav");
        d.doorOpen = Clip(DoorOpenPath);
        d.doorClose = Clip(SfxDir + "SFX_Door_Close.wav");
        d.doorClosingSequence = Clip(AnnDir + "Ann_Common_DoorClosingSeq.wav");   // 차임+'출입문 닫습니다' (문 닫힐 때)
        d.doorOpenChime = Clip(AnnDir + "Ann_Common_DoorOpenChime.wav");
        d.doorClosingVoice = Clip(AnnDir + "Ann_Common_DoorClosingVoice.wav");
        d.doorCloseWarning = Clip(AnnDir + "Ann_Common_DoorCloseWarning.wav");

        // ④ 운행 노선·타이밍
        Undo.RecordObject(journey, "SubwayJourney sound timing");
        journey.stations = new List<SubwayJourney.StationInfo>
        {
            Station("홍대입구", null, null),                       // 시작 시 막 떠난 역
            Station("합정", "Ann_01_Hapjeong_Depart", "Ann_01_Hapjeong_Arrive"),
            Station("당산", "Ann_02_Dangsan_Depart", "Ann_02_Dangsan_Arrive"),          // Depart = 다음 역 안내 아닌 안전 안내
            Station("영등포구청", "Ann_03_Yeongdeungpo_Depart", "Ann_03_Yeongdeungpo_Arrive"), // 〃
            Station("문래", null, "Ann_04_Mullae_Arrive"),           // 한국어+영어 한 파일
        };
        journey.departedStationIndex = 0;
        journey.sessionSeconds = 300f;      // 목표값. 당산 구간 방송 때문에 실제 약 5분 20초 (콘솔에 출력)
        journey.runSeconds = 60f;
        journey.runJitter = 0f;             // 방송 싱크를 매번 같게
        journey.dwellSeconds = 20f;
        journey.accelSeconds = 6f;
        journey.brakeSeconds = 10f;
        journey.doorOpenDelay = 1f;
        journey.doorWarningSeconds = 1f;
        journey.doorCloseSeconds = 2f;
        journey.nextAnnounceAfterDepart = 3f;
        journey.arrivalEndBeforeDoorOpen = 0.8f;
        journey.announceGap = 2f;
        journey.fitRunToAnnouncements = true;
        journey.closingAnnounceBeforeWarning = 8f;
        EditorUtility.SetDirty(journey);

        EditorSceneManager.MarkSceneDirty(car.scene);
        EditorGUIUtility.PingObject(root);   // 선택을 바꾸지 않고 위치만 표시 (인스펙터 다시 그리기 경고 방지)
        Debug.Log($"[Subway Setup] 11 완료 — 천장 스피커 {speakers.Count}개(높이 {ceilY - floorY:0.00}m), 문 소리 {doors.Count}곳(z = {string.Join(", ", doorZs.Select(z => z.ToString("0.00")))}). Ctrl+S 저장 후 Play");
    }

    /// <summary>12: 음량 균형만 다시 적용 (배치·타이밍은 그대로). 값은 이후 인스펙터에서 자유롭게 조절</summary>
    [MenuItem("Tools/Subway Setup/12. 사운드 음량·문 닫힘 순서 적용")]
    public static void ApplyMix()
    {
        var d = Object.FindFirstObjectByType<SubwaySoundDirector>();
        if (d == null) { Debug.LogError("[Subway Setup] SubwaySoundDirector 없음 — 먼저 메뉴 11 실행"); return; }
        Undo.RecordObject(d, "Sound mix");
        d.runVolume = 1f;               // 0.8 → 1.0
        d.announceVolume = 0.6f;        // 0.9 → 0.6 (주행음 대비 약 5dB 덜 튀게)
        d.tunnelVolume = 0.9f;          // 0.5 → 0.9
        d.runDuckInTunnel = 0.3f;       // 터널에서도 주행음 바탕은 남김
        d.tunnelAnnounceDuckDb = 3f;    // 터널에서 방송 추가로 -3dB (10/15 확정)
        d.tunnelAnnounceLowpass = 2500f;// + 고음 깎아서 먹먹하게
        // 문 닫힘 순서 수정 (10/15): 차임은 문 열릴 때가 아니라 닫히기 전 → 차임+방송 묶음 파일, 방송 뒤 1초 텀 후 경고음
        ConfigureImport(AnnDir + "Ann_Common_DoorClosingSeq.wav");
        d.doorClosingSequence = Clip(AnnDir + "Ann_Common_DoorClosingSeq.wav");
        var j = Object.FindFirstObjectByType<SubwayJourney>();
        if (j != null) { Undo.RecordObject(j, "Closing timing"); j.closingAnnounceBeforeWarning = 8f; EditorUtility.SetDirty(j); }
        EditorUtility.SetDirty(d);
        EditorSceneManager.MarkSceneDirty(d.gameObject.scene);
        Debug.Log("[Subway Setup] 12 완료 — 주행 1.0 / 방송 0.6 / 터널 0.9, 터널 속 방송 -3dB·2.5kHz, 문 닫힘: 차임→방송→1초→경고음→닫힘. Ctrl+S 저장");
    }

    static SubwayJourney.StationInfo Station(string name, string dep, string arr) => new SubwayJourney.StationInfo
    {
        name = name, doorsOnRight = true,
        nextAnnouncement = dep != null ? Clip(AnnDir + dep + ".wav") : null,
        arrivalAnnouncement = arr != null ? Clip(AnnDir + arr + ".wav") : null,
    };

    static AudioClip Clip(string path)
    {
        var c = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (c == null) Debug.LogWarning($"[Subway Setup] 사운드 없음: {path}");
        return c;
    }

    static AudioSource MakeSource(Transform parent, string name, Vector3 worldPos, float minD, float maxD)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = worldPos;
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false; s.loop = false;
        s.spatialBlend = 1f; s.minDistance = minD; s.maxDistance = maxD;
        s.rolloffMode = AudioRolloffMode.Logarithmic; s.dopplerLevel = 0f;
        return s;
    }

    static void ConfigureImport(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as AudioImporter;
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (imp == null || clip == null) return;
        var st = imp.defaultSampleSettings;
        st.compressionFormat = AudioCompressionFormat.Vorbis;
        st.quality = 0.6f;
        st.loadType = clip.length > 20f ? AudioClipLoadType.Streaming
                    : clip.length > 3f ? AudioClipLoadType.CompressedInMemory
                    : AudioClipLoadType.DecompressOnLoad;
        st.preloadAudioData = st.loadType != AudioClipLoadType.Streaming;
        imp.defaultSampleSettings = st;
        imp.forceToMono = true;
        imp.loadInBackground = clip.length > 10f;
        imp.SaveAndReimport();
    }
}
