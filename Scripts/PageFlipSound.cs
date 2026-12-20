using UnityEngine;

/// 11/12: 책 모브가 왼손으로 책장을 넘길 때 소리 — 손이 빠르게 움직이는 순간을 찾아 재생 (동작이 바뀌어도 자동으로 맞음)
public class PageFlipSound : MonoBehaviour
{
    public NpcReactor npc;
    public string handBone = "hand.L";
    [Tooltip("소리 낼 위치(책)")] public Transform book;
    public AudioClip[] clips;
    [Range(0f, 1f)] public float volume = 0.6f;
    [Tooltip("최근 가장 빠른 손 속도의 이 비율을 넘으면 '넘김'으로 봄")] [Range(0.3f, 0.95f)] public float threshold = 0.6f;
    public float cooldown = 1.5f;

    Transform hand; Vector3 last; float maxSpeed = 0.2f, next, warm;

    void Start()
    {
        if (npc == null) npc = GetComponent<NpcReactor>();
        if (npc != null) hand = npc.Bone(HumanBodyBones.LeftHand, handBone, "mixamorig:LeftHand");
        if (hand != null) last = transform.InverseTransformPoint(hand.position);
    }

    void LateUpdate()
    {
        if (hand == null || Time.deltaTime <= 0f) return;
        Vector3 p = transform.InverseTransformPoint(hand.position);   // 몸 기준 (객차 흔들림 제외)
        float v = (p - last).magnitude / Time.deltaTime; last = p;
        maxSpeed = Mathf.Max(maxSpeed * (1f - Time.deltaTime * 0.02f), v);   // 천천히 잊는 최대 속도
        warm += Time.deltaTime;
        if (warm > 2f && Time.time > next && v > maxSpeed * threshold && clips != null && clips.Length > 0)
        {
            var c = clips[Random.Range(0, clips.Length)];
            if (c != null) SubwayAudioMix.PlayAt(c, book != null ? book.position : hand.position, volume, SubwayAudioMix.Cat.PageFlip);
            next = Time.time + cooldown;
        }
    }
}
