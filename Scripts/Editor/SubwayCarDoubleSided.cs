using UnityEditor;
using UnityEngine;

/// <summary>
/// 8단계: 객차 모델은 '내부 전용' 에셋이라 바깥면이 없다.
/// 벽·문·천장 재질을 양면 렌더링으로 바꿔서 승강장에서 봐도 객차가 뚫려 보이지 않게 한다.
/// (근본 해결은 블렌더에서 Solidify로 두께를 주는 것)
/// </summary>
public static class SubwayCarDoubleSided
{
    const string MatDir = "Assets/_Project/Models/Environments/SubwayCar/Materials";
    static readonly string[] Skip = { "glass", "windows_l", "windows_r", "ad", "poster", "lumi", "lamp", "text", "red light" };

    [MenuItem("Tools/Subway Setup/8. 객차 벽 양면 표시 (밖에서 안 뚫려 보이게)")]
    public static void Run()
    {
        int n = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { MatDir }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m == null || !m.HasProperty("_Cull")) continue;
            string name = m.name.ToLower();
            bool skip = false;
            foreach (var k in Skip) if (name.StartsWith(k) || name.Contains(k)) { skip = true; break; }
            if (skip) continue;
            m.SetFloat("_Cull", 0f);          // 0 = Both (양면)
            m.doubleSidedGI = true;
            EditorUtility.SetDirty(m); n++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Subway Setup] 8단계 완료: 객차 재질 {n}개를 양면 렌더링으로 변경");
    }
}
