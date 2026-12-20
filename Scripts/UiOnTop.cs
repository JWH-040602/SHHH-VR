using UnityEngine;

/// <summary>
/// 12/01: 늘 맨 앞에 그리는 UI 재질 (봉·사람·물건에 가려지지 않음) — Resources/UIOnTop.shader 사용
///  예전 방식(UI 기본 재질 + unity_GUIZTestMode=Always)은 월드 공간 Canvas가 그 값을 덮어써서 가려졌음
/// </summary>
public static class UiOnTop
{
    static Shader shader; static bool warned;
    public static Material Make(int renderQueue)
    {
        if (shader == null) shader = Resources.Load<Shader>("UIOnTop");
        Material m;
        if (shader != null) m = new Material(shader);
        else
        {
            if (!warned) { warned = true; Debug.LogWarning("[UiOnTop] Resources/UIOnTop 셰이더를 못 찾아 UI 기본 재질로 그림 (가려질 수 있음)"); }
            m = new Material(Canvas.GetDefaultCanvasMaterial());
        }
        m.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
        m.renderQueue = renderQueue;
        return m;
    }
}
