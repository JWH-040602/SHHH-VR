using System.Linq;
using UnityEditor;
using UnityEngine;

/// 진단: NPC_PhoneVillain 애니메이션이 왜 안 나오는지 (애니메이터·아바타·동작 경로 점검, 아무것도 바꾸지 않음)
public static class SubwayNpcDiagnose
{
    [MenuItem("Tools/Subway Setup/진단: 빌런 애니메이션 점검")]
    public static void Run()
    {
        var npc = GameObject.Find("NPC_PhoneVillain");
        if (npc == null) { Debug.LogError("[진단] NPC_PhoneVillain 없음(비활성화면 켜고 실행)"); return; }
        var a = npc.GetComponent<Animator>();
        var log = new System.Text.StringBuilder("[진단] ");
        log.Append($"활성:{npc.activeInHierarchy} · 애니메이터:{(a != null && a.enabled)} · 컨트롤러:{(a && a.runtimeAnimatorController ? a.runtimeAnimatorController.name : "없음")} · ");
        log.Append($"아바타:{(a && a.avatar ? $"{a.avatar.name} valid={a.avatar.isValid} human={a.avatar.isHuman}" : "없음")}\n");
        log.Append("자식: " + string.Join(", ", npc.transform.Cast<Transform>().Select(t => t.name)) + "\n");
        if (a && a.runtimeAnimatorController)
            foreach (var clip in a.runtimeAnimatorController.animationClips.Distinct())
            {
                var b = AnimationUtility.GetCurveBindings(clip);
                var paths = b.Select(x => x.path).Distinct().ToList();
                var missing = paths.Where(p => p != "" && npc.transform.Find(p) == null).ToList();
                log.Append($"  {clip.name}: 길이 {clip.length:F1}s, 커브 {b.Length}, 경로 {paths.Count}개 중 못 찾음 {missing.Count}개 {(missing.Count > 0 ? "예: " + string.Join(" | ", missing.Take(3)) : "")}\n");
                if (paths.Count > 0) log.Append("     경로 예: " + string.Join(" | ", paths.Take(3)) + "\n");
            }
        if (Application.isPlaying && a) { var st = a.GetCurrentAnimatorStateInfo(0); log.Append($"재생 중 상태: Texting={st.IsName("Texting")} 시간={st.normalizedTime:F2}"); }
        Debug.Log(log.ToString());
    }
}
