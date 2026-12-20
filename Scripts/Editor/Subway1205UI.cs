using UnityEditor;
using UnityEngine;

/// 52단계 (12/05): 조원 UI 이미지 적용
///  · Resources/UI/Timer_*.png, Train_Icon.png — 투명 유지·밉맵 끔·크기 그대로(2의 거듭제곱으로 늘리지 않음)
///  · 과자 UI: UI/Snack/Cookie_Full.png(흰 배경 뺀 과자) · Cookie_Empty.png(회색 반투명) → 메뉴 38 다시 실행해 연결
public static class Subway1205UI
{
    [MenuItem("Tools/Subway Setup/52. 12-05 UI 이미지 적용 (타이머·과자·카드 아이콘)")]
    public static void Run()
    {
        var log = new System.Collections.Generic.List<string>();
        foreach (var n in new[] { "Timer_bg", "Timer_fill", "Timer_outline", "Timer_subway", "Train_Icon" })
        {
            string p = $"Assets/_Project/Resources/UI/{n}.png";
            if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) { log.Add($"⚠ {n} 없음"); continue; }
            ti.textureType = TextureImporterType.Default; ti.alphaIsTransparency = true; ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None; ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.Uncompressed; ti.SaveAndReimport();
            log.Add(n);
        }
        SubwaySnackUISetup.Run();
        Debug.Log("[Subway Setup] 52 완료 — " + string.Join(", ", log) + " / 과자 UI 이미지 연결(메뉴 38). Ctrl+S");
    }
}
