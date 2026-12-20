using UnityEngine;
using System.Collections;

public class SubwayAmbience : MonoBehaviour
{
    [Header("소스")]
    public AudioSource doorSource;
    public AudioSource announceSource;

    [Header("클립")]
    public AudioClip doorChime;       // 출발 전 "띠리링"
    public AudioClip doorClose;       // 문 닫힘
    public AudioClip announceStart;   // 출발 안내
    public AudioClip announceNext;    // 다음 역 안내 (선택)

    [Header("타이밍(초)")]
    public float startDelay = 1.5f;       // 씬 시작 후 안내까지
    public float doorAfterAnnounce = 2f;  // 안내 끝나고 문 닫힘까지
    public float nextAnnounceAt = 60f;    // 다음 역 안내 시점 (0이면 안 함)

    void Start() => StartCoroutine(Sequence());

    IEnumerator Sequence()
    {
        yield return new WaitForSeconds(startDelay);

        if (announceStart) { announceSource.PlayOneShot(announceStart); yield return new WaitForSeconds(announceStart.length); }
        yield return new WaitForSeconds(doorAfterAnnounce);

        if (doorChime) { doorSource.PlayOneShot(doorChime); yield return new WaitForSeconds(doorChime.length); }
        if (doorClose) doorSource.PlayOneShot(doorClose);

        if (nextAnnounceAt > 0 && announceNext)
        {
            yield return new WaitForSeconds(nextAnnounceAt);
            announceSource.PlayOneShot(announceNext);
        }
    }
}