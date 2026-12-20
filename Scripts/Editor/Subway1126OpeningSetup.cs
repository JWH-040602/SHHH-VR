using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 42단계 (11/26): 오프닝 설치 — SubwayScenes 오브젝트에 SubwayOpening, 타이틀 그림(UI/Opening/Opening_Title.png) 연결
///  · 소리 파일이 오면 SubwayOpening 인스펙터의 '소리' 칸에 넣기 (쉬-이·휙·승강장 웅성임·열차 진입·진입 안내방송·찰칵)
///  · 이미 있으면 값은 그대로 두고 타이틀 그림만 다시 연결
public static class Subway1126OpeningSetup
{
    const string TitlePath = "Assets/_Project/UI/Opening/Opening_Title.png";

    [MenuItem("Tools/Subway Setup/42. 오프닝 설치 (승강장·타이틀·상황 문구·씬 사이 플래시)")]
    public static void Run()
    {
        var sc = Object.FindFirstObjectByType<SubwayScenes>();
        if (sc == null) { Debug.LogError("[Subway Setup] 42: SubwayScenes 없음 (메뉴 33 먼저)"); return; }
        // 타이틀 그림을 스프라이트로
        var imp = AssetImporter.GetAtPath(TitlePath) as TextureImporter;
        if (imp != null)
        {
            imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single; imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true; imp.maxTextureSize = 2048;
            var a = imp.GetPlatformTextureSettings("Android"); a.overridden = true; a.format = TextureImporterFormat.ASTC_4x4; a.maxTextureSize = 2048; imp.SetPlatformTextureSettings(a);
            imp.SaveAndReimport();
        }
        else Debug.LogWarning("[Subway Setup] 42: 타이틀 그림 없음 — " + TitlePath);
        var op = sc.GetComponent<SubwayOpening>();
        if (op == null) op = Undo.AddComponent<SubwayOpening>(sc.gameObject);
        Undo.RecordObject(op, "opening");
        op.titleSprite = AssetDatabase.LoadAssetAtPath<Sprite>(TitlePath);
        // 11/26 2차: 반대편 선로를 봄, 타이틀 크게(3.6m), 밝아지고 3초 뒤 등장
        op.titleWidth = 4.8f; op.hintHeight = 0.3f; op.titleFacePlatform = true; op.titleOnTop = true; op.titleDelay = 3f; op.titleOverTrack = true; op.backFromEdge = 2.3f; op.edgeToTrack = 1.5f;
        EditorUtility.SetDirty(op);
        Selection.activeGameObject = sc.gameObject;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[Subway Setup] 42 완료 — 오프닝 {(op.titleSprite != null ? "타이틀 연결됨" : "⚠ 타이틀 없음")}. 소리 파일은 SubwayOpening '소리' 칸에. Ctrl+S");
    }
}
