using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 39단계 (11/25): Quest 테스트(11/24) 반영 — 씬에 저장된 값 갱신 + 인물 텍스처 Quest 압축 개선
///  · 휴대폰: 화면 누르기 범위↑, 던지는 힘↑, 돌려주기 범위↑, 돌려주기 대기 8초
///  · 잡상인: 손으로 미는 기준 속도↑(스치기만 해도 밀리던 문제), 굴러가는 거리 거의 일정
///  · 과자 UI: 더 가까이·덜 위로(중앙 쪽)·크기 맞춤
///  · 인물 텍스처(Models/Characters 아래 png·jpg): Android ASTC 6x6 → 4x4 (작은 손 조각에 옆 색이 섞이던 문제)
public static class Subway1125Setup
{
    [MenuItem("Tools/Subway Setup/39. 11월 25일 수정 값 적용 (휴대폰·잡상인·과자 UI·인물 텍스처)")]
    public static void Run()
    {
        int n = 0;
        foreach (var p in Object.FindObjectsByType<PhoneSpeakerVillain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Undo.RecordObject(p, "11/25");
            p.tapDepth = 0.045f; p.tapThrough = 0.05f; p.tapMargin = 0.025f;
            p.throwBoost = 1.6f; p.throwWindow = 0.2f; p.throwFastSpeed = 1.3f;
            p.returnRadius = 0.45f; p.returnWait = 8f; p.reachOutDistance = 1.1f; p.takeRadius = 0.16f; p.takeSeconds = 0.35f; p.reachMax = 0.45f; p.reachHandGap = 0.23f; p.catchRadius = 0.4f;
            EditorUtility.SetDirty(p); n++;
        }
        foreach (var s in Object.FindObjectsByType<SellerVillain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Undo.RecordObject(s, "11/25");
            s.pushMinSpeed = 1.0f; s.pushSpeedMin = 3.6f; s.pushSpeedMax = 5.2f; s.bodyClear = 0.36f;
            EditorUtility.SetDirty(s); n++;
        }
        foreach (var u in Object.FindObjectsByType<SnackProgressUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Undo.RecordObject(u, "11/25");
            u.distance = 0.6f; u.up = 0.05f; u.size = 0.1f; u.drawOnTop = true; u.flySeconds = 1.1f;
            EditorUtility.SetDirty(u); n++;
        }
        foreach (var b in Object.FindObjectsByType<PlayerBodyBlocker>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Undo.RecordObject(b, "11/25");
            b.chairFreeRadius = 0.7f; b.wallMargin = 0.22f;
            EditorUtility.SetDirty(b); n++;
        }
        // 임산부: 손이 배에 묻히지 않게 동작의 손 위치에서 몸 앞으로 3cm
        foreach (var r in Object.FindObjectsByType<NpcReactor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!r.name.Contains("Pregnant")) continue;
            var ik = r.GetComponent<HandIK>(); if (ik == null) ik = Undo.AddComponent<HandIK>(r.gameObject);
            Undo.RecordObject(ik, "11/25");
            ik.mode = HandIK.Mode.Offset; ik.weight = 1f; ik.offsetForward = 0.03f; ik.offsetUp = 0f; ik.offsetOut = 0f;
            EditorUtility.SetDirty(ik); n++;
            Debug.Log($"[Subway Setup] 39: {r.name} 손 앞으로 3cm (HandIK Offset)");
        }
        // 임시 카트(꺼 둔 상자) 삭제 — 진짜 카트 모델(Visual_Model)만 남김
        foreach (var c in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.name == "Visual_Temp" && c.parent != null && c.parent.name == "Prop_SellerCart") { Undo.DestroyObjectImmediate(c.gameObject); Debug.Log("[Subway Setup] 39: 임시 카트(Visual_Temp) 삭제"); break; }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        // 인물 텍스처
        int t = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Project/Models/Characters" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter; if (imp == null) continue;
            var a = imp.GetPlatformTextureSettings("Android");
            if (a.overridden && a.format == TextureImporterFormat.ASTC_4x4) continue;
            a.overridden = true; a.format = TextureImporterFormat.ASTC_4x4; a.maxTextureSize = 2048;
            imp.SetPlatformTextureSettings(a);
            imp.SaveAndReimport(); t++;
        }
        Debug.Log($"[Subway Setup] 39 완료 — 씬 값 {n}개 갱신, 인물 텍스처 {t}개 ASTC 4x4로 (Quest 빌드 때 적용). Ctrl+S 로 씬 저장");
    }
}
