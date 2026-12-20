using UnityEngine;

/// <summary>
/// 지하철 문 열고 닫기. Animator의 Open / Close 트리거를 호출한다.
/// 플레이 중 컴포넌트 우클릭(⋮) → Open / Close 로 바로 테스트할 수 있다.
/// </summary>
[RequireComponent(typeof(Animator))]
public class SubwayDoorController : MonoBehaviour
{
    [Tooltip("문 애니메이션 재생 속도 (1 = 원본, 1.5 = 1.5배 빠르게)")]
    public float doorSpeed = 1.5f;

    Animator anim;

    void Awake()
    {
        anim = GetComponent<Animator>();
        anim.speed = doorSpeed;
    }

    [ContextMenu("Open")]
    public void Open()
    {
        if (!anim) anim = GetComponent<Animator>();
        anim.ResetTrigger("Close");
        anim.SetTrigger("Open");
    }

    [ContextMenu("Close")]
    public void Close()
    {
        if (!anim) anim = GetComponent<Animator>();
        anim.ResetTrigger("Open");
        anim.SetTrigger("Close");
    }
}
