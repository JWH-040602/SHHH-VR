using UnityEngine;

/// <summary>
/// 12/03: 코골이 아저씨 — 해결 뒤 '조용히 잠' 자세로 바뀔 때 조원이 따로 만든 모델(unSnoring: 눈 뜬 무표정)로 몸·얼굴을 바꿔 끼움
///  · 두 모델은 같은 뼈대(metarig)라 같은 뼈에 붙어 같이 움직임 — 메뉴 49가 CalmBody를 만들어 둠 (처음엔 꺼져 있음)
/// </summary>
public class FaceSwap : MonoBehaviour
{
    public SkinnedMeshRenderer sleepBody, awakeBody;
    public bool IsAwake { get; private set; }
    public void SetAwake(bool on)
    {
        IsAwake = on;
        if (sleepBody != null) sleepBody.enabled = !on;
        if (awakeBody != null) { awakeBody.gameObject.SetActive(true); awakeBody.enabled = on; }
        Debug.Log($"[FaceSwap] {name}: {(on ? "눈 뜬 모델로" : "코 고는 모델로")}");
    }
    void Start() { if (awakeBody != null) awakeBody.enabled = false; }
}
