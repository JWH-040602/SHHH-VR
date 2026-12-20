using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 48단계 (11/29): 코골이 세트 크기·자리 보정
///  · 크기: 앉은 자세로 만든 모델은 '키'로 맞추면 너무 커짐(가방 모브·코골이 아저씨) → 엉덩이~머리 길이를 휴대폰 아저씨(키 1.72m) 비율에 맞춤
///  · 가방 모브 좌우 반전 → 가방이 반대 손(코골이 아저씨 쪽)으로 감 (고개 모브 머리 장식 때문에 자리는 그대로)
///  · 의자에 붙이기(SeatSnap) 최대 이동 0.25 → 0.5m (고개 모브가 0.43m 떠 있었음)
///  · 몇 번 눌러도 같은 결과 (크기는 매번 기준에 다시 맞춤, 반전은 한 번만)
public static class Subway1129SnoreFix
{
    static readonly (string name, float height)[] Targets = { ("NPC_Snore_Noise", 1.70f), ("NPC_Snore_Mob1_Bag", 1.75f), ("NPC_Snore_Mob2_Neck", 1.62f) };

    // 12/01: 메뉴에서 뺌 — 49번이 크기·자리를 새로 맞춤
    public static void Run()
    {
        var log = new List<string>();
        var refT = FindT("NPC_Phone_Speaker");
        float refLen = refT != null ? Torso(refT) : float.NaN, refH = 1.72f;
        if (float.IsNaN(refLen) || refLen < 0.2f) { refLen = 0.62f; log.Add("기준(휴대폰 아저씨)을 못 재서 엉덩이~머리 0.62m 기준"); }
        else log.Add($"기준: 휴대폰 아저씨 엉덩이~머리 {refLen:F3}m (키 {refH}m)");
        foreach (var (n, h) in Targets)
        {
            var t = FindT(n); if (t == null) { log.Add($"⚠ {n} 없음 — 메뉴 47 먼저"); continue; }
            float len = Torso(t); if (float.IsNaN(len) || len < 0.05f) { log.Add($"⚠ {n}: 엉덩이·머리 뼈를 못 찾음"); continue; }
            float want = refLen * h / refH, k = want / len;
            Undo.RecordObject(t, "snore scale");
            var s = t.localScale; float sign = Mathf.Sign(s.x);
            float u = Mathf.Abs(s.y) * k;
            bool mirror = n == "NPC_Snore_Mob1_Bag";
            t.localScale = new Vector3((mirror ? -1f : 1f) * u, u, u);
            var snap = t.GetComponent<SeatSnap>(); if (snap != null) { Undo.RecordObject(snap, "snap"); snap.maxMove = 0.5f; EditorUtility.SetDirty(snap); }
            log.Add($"{n}: 엉덩이~머리 {len:F3}→{want:F3}m (크기 ×{k:F2}){(mirror ? " · 좌우 반전(가방 반대 손)" : "")}");
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[Subway Setup] 48 완료 —\n  " + string.Join("\n  ", log) + "\nPlay 0.6초 뒤 의자에 맞춰 내려감([SeatSnap]). Ctrl+S (이상하면 Ctrl+Z)");
    }
    static Transform FindT(string n) { foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (t.name == n) return t; return null; }
    static float Torso(Transform root)
    {
        Transform hips = null, head = null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (hips == null && (t.name == "spine" || t.name == "mixamorig:Hips")) hips = t;
            if (head == null && (t.name == "spine.006" || t.name == "mixamorig:Head")) head = t;
        }
        return hips != null && head != null ? Vector3.Distance(hips.position, head.position) : float.NaN;
    }
}
