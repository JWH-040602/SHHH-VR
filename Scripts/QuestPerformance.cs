using System;
using System.Linq;
using UnityEngine;

/// 10/27: 퀘스트에서 고개를 숙여 바닥을 볼 때 화면 가장자리가 검게 가려지던 문제(프레임 저하) 대응.
/// 씬에 붙일 필요 없이 게임 시작 때 자동 실행 — 시선 바깥쪽(화면 가장자리)을 낮은 해상도로 그리는 '고정 포비티드 렌더링'을 높음+자동으로.
/// (Meta XR 버전 차이에 안전하도록 이름으로 찾아서 설정, 에디터·시뮬레이터에선 아무 일 없음)
public static class QuestPerformance
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Apply()
    {
        if (!Application.isMobilePlatform) return;
        // 11/16: 기기에서는 Console 로그를 끔 (로그 한 줄마다 기록 비용이 커서 상태가 자주 바뀔 때 프레임이 끊김). Development Build로 뽑으면 켜짐
        Debug.unityLogger.logEnabled = Debug.isDebugBuild;
        var t = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("OVRManager")).FirstOrDefault(x => x != null);
        if (t == null) return;
        try
        {
            var level = t.GetProperty("foveatedRenderingLevel");
            if (level != null) level.SetValue(null, Enum.Parse(level.PropertyType, "High"));
            var dyn = t.GetProperty("useDynamicFoveatedRendering");
            if (dyn != null) dyn.SetValue(null, true);
            Debug.Log("[QuestPerformance] 고정 포비티드 렌더링: High + 자동");
        }
        catch (Exception e) { Debug.LogWarning("[QuestPerformance] 포비티드 설정 실패: " + e.Message); }
    }
}
