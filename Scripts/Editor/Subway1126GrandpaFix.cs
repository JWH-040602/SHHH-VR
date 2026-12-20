using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 43단계 (11/26): 잡상인 씬 할아버지가 의자에서 떠 있는 문제 — 엉덩이와 의자 사이 간격을 임산부와 같게 맞춰 내림
///  · 지금 자세(멈춘 장면의 첫 동작) 기준으로 엉덩이 뼈 → 아래 좌석까지 거리를 재서 비교
///  · 값이 마음에 안 들면 Ctrl+Z
public static class Subway1126GrandpaFix
{
    [MenuItem("Tools/Subway Setup/43. 할아버지 높이 맞추기 (의자에 붙게)")]
    public static void Run()
    {
        var g = Find("NPC_Seller_Mob2_Grandpa"); var p = Find("NPC_Seller_Mob1_Pregnant");
        if (g == null) { Debug.LogError("[Subway Setup] 43: NPC_Seller_Mob2_Grandpa 없음"); return; }
        float gg = Gap(g), pg = p != null ? Gap(p) : float.NaN;
        if (float.IsNaN(gg)) { Debug.LogError("[Subway Setup] 43: 할아버지 엉덩이 아래 좌석을 못 찾음"); return; }
        float target = float.IsNaN(pg) ? 0.09f : pg;
        float dy = target - gg;
        Debug.Log($"[Subway Setup] 43: 엉덩이~좌석 간격 — 할아버지 {gg:F3}m, 임산부 {(float.IsNaN(pg) ? "-" : pg.ToString("F3"))}m → 할아버지 {dy:+0.000;-0.000}m 이동");
        if (Mathf.Abs(dy) < 0.005f) { Debug.Log("[Subway Setup] 43: 이미 맞음"); return; }
        Undo.RecordObject(g, "grandpa height");
        g.position += Vector3.up * dy;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[Subway Setup] 43 완료 — Scene 뷰에서 확인 후 Ctrl+S (이상하면 Ctrl+Z)");
    }
    static Transform Find(string n) { foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (t.name == n) return t; return null; }
    static float Gap(Transform npc)
    {
        var anim = npc.GetComponent<Animator>(); Transform hips = null;
        if (anim != null && anim.isHuman) hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        if (hips == null) foreach (var t in npc.GetComponentsInChildren<Transform>(true)) if (t.name == "mixamorig:Hips" || t.name == "spine" || t.name == "Hips") { hips = t; break; }
        if (hips == null) return float.NaN;
        var o = hips.position + Vector3.up * 0.05f;
        float best = float.MaxValue, y = float.NaN;
        foreach (var h in Physics.RaycastAll(o, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore))
            if (!h.collider.transform.IsChildOf(npc) && h.distance < best) { best = h.distance; y = h.point.y; }
        return float.IsNaN(y) ? float.NaN : hips.position.y - y;
    }
}
