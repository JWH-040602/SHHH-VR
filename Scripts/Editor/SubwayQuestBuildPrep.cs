using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// 18단계 (10/25): 퀘스트 빌드 준비 — 클릭 한 번으로 빌드 전 설정 정리.
/// ① 빌드에 들어갈 씬: Subway를 맨 앞에 (SampleScene은 끔)
/// ② 앱 패키지 이름: 템플릿 기본값(com.UnityTechnologies...)을 우리 이름으로 — 다른 테스트 앱과 겹치지 않게
/// ③ 객차·역 텍스처: 안드로이드용 최대 2048 + ASTC 압축 (4K 원본은 그대로 두고 퀘스트 빌드에서만 줄임)
/// ④ 그림자 거리 50m → 15m (객차 안이라 멀리까지 필요 없음)
public static class SubwayQuestBuildPrep
{
    const string SubwayScene = "Assets/_Project/_Scenes/Subway.unity";
    const string PackageId = "com.cau.team26.subway";
    const string UrpAsset = "Assets/Settings/Mobile_RPAsset.asset";
    static readonly string[] TexFolders = { "Assets/_Project/Models/Environments", "Assets/_Project/Models/Characters", "Assets/_Project/Models/Props" };   // 11/16 인물·소품도
    // 11/16: 렌더 배율 1.6 → 1.2 (화면 끊김 주원인 — 1.6은 그려야 할 픽셀이 2.56배, 1.2는 1.44배). 흐리면 1.3까지
    public const float QuestRenderScale = 1.2f;

    [MenuItem("Tools/Subway Setup/18. 퀘스트 빌드 준비 (빌드 전 한 번)")]
    public static void Run()
    {
        // ① 씬 목록
        var list = EditorBuildSettings.scenes.Where(s => s.path != SubwayScene)
            .Select(s => new EditorBuildSettingsScene(s.path, false)).ToList();
        list.Insert(0, new EditorBuildSettingsScene(SubwayScene, true));
        EditorBuildSettings.scenes = list.ToArray();

        // ② 패키지 이름
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageId);

        // ③ 텍스처
        EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
        int changed = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", TexFolders))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
            var s = ti.GetPlatformTextureSettings("Android");
            int target = Mathf.Min(ti.maxTextureSize, 2048);
            if (s.overridden && s.maxTextureSize <= target && s.format == TextureImporterFormat.ASTC_6x6) continue;
            s.overridden = true; s.maxTextureSize = target; s.format = TextureImporterFormat.ASTC_6x6;
            ti.SetPlatformTextureSettings(s);
            ti.SaveAndReimport(); changed++;
        }

        // ④ 그림자 거리
        var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAsset);
        if (urp != null) { urp.shadowDistance = 15f; urp.renderScale = QuestRenderScale; EditorUtility.SetDirty(urp); }

        AssetDatabase.SaveAssets();
        Debug.Log($"[Subway Setup] 18 완료 — 빌드 씬: Subway / 패키지: {PackageId} / 안드로이드 텍스처 {changed}장 2048·ASTC로 / 그림자 거리 15m / 렌더 배율 {QuestRenderScale}. 이제 File → Build Profiles에서 Android로 빌드");
    }
}
