using UnityEngine;

/// 11/12: 평소엔 가만히(Calm) 있다가, 대상(잡상인)이 가까이 오면 불편 동작 쪽으로 섞고 가끔 쳐다봄
///  · 애니메이터에 'Mood' 값(0 평온 ~ 1 불편)이 있으면 섞고, 없으면(할아버지) 쳐다보기만
///  · 불편 동작이 과하면 annoyedAmount를 낮추면 됨 (0.6 = 불편 동작 60%만)
[RequireComponent(typeof(Animator))]
public class NearbyMood : MonoBehaviour
{
    [Tooltip("다가오면 반응할 대상(비우면 이름으로 찾음)")] public Transform target;
    [Tooltip("이름으로 찾을 대상들(쉼표로 구분) — 11/15: 잡상인 + 세워 둔 카트")] public string targetName = "NPC_Seller_Noise,Prop_SellerCart";
    readonly System.Collections.Generic.List<Transform> targets = new System.Collections.Generic.List<Transform>();
    [Tooltip("이 거리(m) 안으로 오면 반응")] public float radius = 1.6f;
    [Range(0f, 1f)] public float annoyedAmount = 0.6f;
    [Tooltip("평온↔불편 바뀌는 속도")] public float speed = 1.2f;
    [Tooltip("가까이 있을 때 가끔 쳐다보기")] public bool glanceAtTarget = true;
    public Vector2 glanceInterval = new Vector2(3f, 6f);
    [Tooltip("다가왔을 때 한 번 한숨")] public AudioClip sighClip;
    [Tooltip("12/08: 다가왔을 때 한숨 켜기 (임산부는 이 값과 상관없이 안 함)")] public bool sighOnApproach = true;
    bool wasNear;

    Animator anim; NpcReactor rx; bool hasMood; float mood, nextGlance;
    public bool IsNear { get; private set; }
    [Tooltip("다른 스크립트가 켜면 거리와 상관없이 불편 (11/15: 잡상인이 카트를 임산부 쪽으로 밀기 시작할 때)")] public bool forced;
    [Tooltip("다른 스크립트가 켜면 거리와 상관없이 평온 (11/15: 잡상인이 할아버지 앞에서 선전하는 동안)")] public bool suppressed;
    [Tooltip("불편해진 뒤 이만큼(m) 더 멀어져야 평온으로 — 경계에서 켜졌다 꺼졌다 하며 끊기던 문제")] public float exitMargin = 0.25f;

    /// 12/01: 바로 평온 자세로 (해결 못 한 씬을 정리할 때)
    public void SnapCalm()
    {
        forced = false; mood = 0f; IsNear = false; wasNear = false;
        if (anim == null) anim = GetComponent<Animator>();
        if (anim != null) foreach (var p in anim.parameters) if (p.name == "Mood") anim.SetFloat("Mood", 0f);
    }

    void Start()
    {
        anim = GetComponent<Animator>(); rx = GetComponent<NpcReactor>();
        foreach (var p in anim.parameters) if (p.name == "Mood") hasMood = true;
        if (target != null) targets.Add(target);
        FindTargets();
    }

    // 11/21: 잡상인·카트는 씬 2 전엔 꺼져 있어서 시작할 때 못 찾음(꺼진 오브젝트는 이름으로 안 찾아짐) → 다 찾을 때까지 0.5초마다 다시 찾음
    float refind; int wanted = -1;
    void FindTargets()
    {
        var names = targetName.Split(',');
        if (wanted < 0) wanted = names.Length + (target != null ? 1 : 0);
        foreach (var n in names) { var g = GameObject.Find(n.Trim()); if (g != null && !targets.Contains(g.transform)) targets.Add(g.transform); }
        if (target == null && targets.Count > 0) target = targets[0];
    }

    void Update()
    {
        if (targets.Count < wanted && (refind -= Time.deltaTime) <= 0f) { refind = 0.5f; FindTargets(); }
        bool was = IsNear; IsNear = false;
        float r = was ? radius + exitMargin : radius;
        foreach (var t in targets)
        {
            if (t == null || !t.gameObject.activeInHierarchy) continue;
            Vector3 a = rx != null && rx.Head != null ? rx.Head.position : transform.position, b = t.position; a.y = b.y = 0f;   // 11/15: 몸(머리) 위치 기준
            if ((a - b).sqrMagnitude < r * r) { IsNear = true; target = t; break; }
        }
        if (suppressed) IsNear = false;
        if (forced && !IsNear && targets.Count > 0 && targets[0] != null) { IsNear = true; target = targets[0]; }
        mood = Mathf.MoveTowards(mood, IsNear ? annoyedAmount : 0f, Time.deltaTime * speed);
        if (hasMood) anim.SetFloat("Mood", mood);
        // 12/08: 다가올 때 한숨 뺌 — 임산부(신경 쓰여서), 할아버지(씬 2 시작하자마자 남자 한숨이 들려서)
        if (IsNear != wasNear) Debug.Log($"[Mood] {name}: {(IsNear ? "불편 시작" : "평온")} ({(target != null ? target.name : "-")})");
        wasNear = IsNear;
        if (IsNear && glanceAtTarget && rx != null && Time.time > nextGlance)
        {
            var th = target.GetComponent<NpcReactor>();
            rx.LookAt(th != null && th.Head != null ? th.Head : target, Random.Range(1.0f, 1.8f));
            nextGlance = Time.time + Random.Range(glanceInterval.x, glanceInterval.y);
        }
    }
}
