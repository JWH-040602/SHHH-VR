using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// 11/12: 소음 빌런 #2 '과자 먹는 학생'
///  먹는 중: 봉지에서 부스러기가 튀어 책·흰옷·바닥에 쌓임, 모브는 불편 동작 + 가끔 흘겨봄
///  플레이어: 손으로 부스러기를 쓸면 손바닥에 모여 과자 모양이 점점 커짐 → 다 모이면 온전한 과자 1개
///           (모브 몸·책 위 부스러기를 털면 그 모브가 움찔하고 플레이어를 봄)
///  과자를 봉지 입구에 가져가면 쏙 들어감 → 학생 당황(움찔·플레이어 봄) → 봉지 품에 안고 얌전히
///           모브: 플레이어 보고 → 가볍게 웃고 → 편안한 동작으로
///  안긴 뒤: 가끔 주변 눈치를 보고 아주 조용히 한 개 먹음
public class SnackVillain : MonoBehaviour, ISubwayPuzzle
{
    public enum State { Eating, Busted, Hugging }
    public State CurrentState { get; private set; }

    [Header("연결 (메뉴 24가 채움)")]
    public NpcReactor student;
    public NpcReactor mobBook, mobWhite;
    public PropHolder bag;
    public Transform bagMouth;
    public Transform BagMouth => bagMouth;
    public bool Inserting => inserting;   // 11/22: 과자를 봉지에 넣는 중 (UI가 봉지로 날아가는 신호)
    public NoiseSource crunch;
    public PropHolder book;
    public Material crumbMaterial;
    [Tooltip("조원 '과자 1개' 모델(비우면 임시 모양)")] public GameObject cookieModel;

    [Header("부스러기")]
    public int startCrumbs = 8;
    public int maxCrumbs = 18;
    [Tooltip("새 부스러기가 튀는 간격(초)")] public Vector2 dropInterval = new Vector2(1.2f, 2.4f);
    [Tooltip("튀는 비율: 흰옷 모브 (나머지는 책)")] [Range(0f, 1f)] public float whiteShare = 0.55f;
    [Tooltip("튀는 비율: 책")] [Range(0f, 1f)] public float bookShare = 0.45f;
    [Tooltip("바닥에도 튀게 (11/12: 끔 — 두 모브에게만)")] public bool floorCrumbs = false;
    [Tooltip("과자 1개가 완성되는 부스러기 수")] public int crumbsForCookie = 10;
    [Tooltip("손이 이 거리 안을 지나가면 부스러기를 쓸어 모음(m)")] public float brushRadius = 0.11f;
    [Tooltip("이보다 빠르게 손을 움직여야 '털기'로 봄(m/s)")] public float brushMinSpeed = 0.12f;
    [Tooltip("손 기준 손바닥 위치 보정(m)")] public Vector3 palmOffset = new Vector3(0f, 0f, 0.05f);

    [Header("봉지에 넣기")]
    [Tooltip("넣은 뒤 봉지를 안는 위치(학생 기준, m) — 조원 uneat 파일의 봉지 위치(무릎 위 배 앞)")] public Vector3 hugBagOffset = new Vector3(0.016f, 0.974f, 0.204f);
    [Tooltip("넣은 뒤 움츠림(도)")] public float hugHunch = 12f;
    [Header("넣은 뒤 봉지 위치 (놀람·몰래 먹기·움츠림) — 먹는 중과 따로")]
    [Tooltip("넣은 뒤 봉지 위치 보정(오른손 기준) — Play 중 봉지에 넣은 뒤 Prop_SnackBag의 PropHolder 값을 맞추고 여기 옮겨 적기")]
    public Vector3 bagAfterOffset = new Vector3(0.08f, 0.09f, 0.08f);
    public Vector3 bagAfterEuler = new Vector3(4f, 9f, -110f);   // 11/14 지우가 맞춘 값
    [Tooltip("과자를 봉지 입구 이 거리 안에 가져가면 들어감(m)")] public float insertRadius = 0.15f;

    [Header("소리")]
    public AudioClip collectClip;
    public AudioClip completeClip;
    public AudioClip insertClip;
    public AudioClip rustleClip;
    [Tooltip("부스러기 튈 때 바스락(여러 개 중 무작위)")] public AudioClip[] rustleClips;
    [Tooltip("모브 몸·책에 부스러기가 떨어질 때 가끔 한숨")] public AudioClip sighClip;
    [Range(0f, 1f)] public float sighChance = 0.35f;
    readonly Dictionary<NpcReactor, float> sighCool = new Dictionary<NpcReactor, float>();
    readonly Dictionary<NpcReactor, float> clothCool = new Dictionary<NpcReactor, float>();
    [Tooltip("안긴 뒤 몰래 한 개 먹는 소리")] public AudioClip sneakClip;
    [Tooltip("학생 놀람 '헙'")] public AudioClip startleClip;
    public AudioClip laughMale, laughFemale;
    [Tooltip("12/08: 해결 뒤 책 모브(man-laughs)·흰옷 모브(girl-laughing) 웃음")] public AudioClip bookChuckleClip, whiteChuckleClip; public float resolveLaughVolume = 0.6f;
    static Vector3 Head(NpcReactor r) => r.Head != null ? r.Head.position : r.transform.position + Vector3.up * 1.1f;
    [Tooltip("흰옷 모브 옷·가방의 부스러기를 털 때 옷 스치는 소리")] public AudioClip[] clothBrushClips;
    [Tooltip("새 동작 길이(초) — 메뉴가 채움")] public float surprisedSeconds = 4.75f, sneakSeconds = 8.21f;
    [Range(0f, 1f)] public float sfxVolume = 0.7f;
    public float sneakInterval = 14f;

    public UnityEvent onCookieComplete = new UnityEvent();
    public UnityEvent onInserted = new UnityEvent();

    // ───────── 내부
    class Spot
    {
        public Transform anchor; public Vector3 local; public Quaternion rot; public NpcReactor owner; public Crumb crumb;
        public bool twoSided; public Vector3 back;   // 11/12: 책처럼 양면인 자리 — 매번 읽는 사람 얼굴 쪽 면을 고름 (책 아래로 붙던 문제)
        public Vector3 World
        {
            get
            {
                Vector3 a = anchor.TransformPoint(local);
                if (!twoSided || owner == null || owner.Head == null) return a;
                Vector3 b = anchor.TransformPoint(back);
                return (owner.Head.position - a).sqrMagnitude <= (owner.Head.position - b).sqrMagnitude ? a : b;
            }
        }
    }
    class Crumb { public Transform t; public Spot spot; public int phase; public float time; public Vector3 from; }   // phase 0 날아감 1 쌓임 2 모이는 중 3 끝
    readonly List<Spot> spots = new List<Spot>();
    readonly List<Crumb> crumbs = new List<Crumb>();
    readonly List<Transform> hands = new List<Transform>();
    readonly Dictionary<Transform, Vector3> lastPalm = new Dictionary<Transform, Vector3>();
    readonly Dictionary<NpcReactor, float> reactCool = new Dictionary<NpcReactor, float>();
    readonly List<Mesh> crumbMeshes = new List<Mesh>();
    Mesh cookieMesh;
    [Tooltip("부스러기 크기(m) — 손으로 집어 볼 수 있게 2.5~4cm")] public Vector2 crumbSize = new Vector2(0.025f, 0.04f);
    Transform cookie, cookieHand;
    int collected; bool cookieReady, inserting, ready, mobsEngaged;
    float nextDrop, cookiePunch;
    readonly HashSet<NpcReactor> cleaned = new HashSet<NpcReactor>();   // 11/16: 플레이어가 다 털어 준 모브 — 다시 안 튐

    IEnumerator Start()
    {
        CurrentState = State.Eating;
        if (crunch != null) { var cs = crunch.GetComponent<AudioSource>(); if (cs != null) { cs.minDistance = 1.0f; cs.priority = 40; cs.volume = 0.7f; } }   // 11/15 볼륨 1→0.7 (약 -26.5)   // 11/15: 다른 소음원과 같은 기준(1m 안은 최대 크기)
        for (int i = 0; i < 4; i++) crumbMeshes.Add(ChunkMesh());
        cookieMesh = PrimitiveMesh(PrimitiveType.Capsule);
        foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (t.name == "LeftHandAnchor" || t.name == "RightHandAnchor") hands.Add(t);
        if (hands.Count == 0) Debug.LogWarning("[SnackVillain] 손(Left/RightHandAnchor)을 못 찾음 — ⋮ 테스트 메뉴로 확인하세요");
        // 모브: 평소엔 정면, 가끔 학생 쪽을 흘겨봄 (11/12: 계속 학생 쪽으로 고개가 고정돼 보이던 문제)
        foreach (var m in new[] { mobBook, mobWhite })
            if (m != null) { m.faceForward = true; m.forwardWeight = 0.85f; m.glanceSeconds = 1.4f; m.lookWeight = 0.55f; m.maxLookAngle = 45f; if (student != null) m.idleGlance = student.Head; }   // 11/12: 흘겨볼 때 덜 돌아가게
        if (mobBook != null) mobBook.glanceInterval = new Vector2(4f, 7f);
        if (mobWhite != null) mobWhite.glanceInterval = new Vector2(6f, 10f);
        yield return null; yield return null;   // 동작이 몸에 적용된 뒤 자리 계산
        BuildSpots();
        for (int i = 0; i < startCrumbs; i++) { var s = FreeSpot(); if (s != null) Land(NewCrumb(s), s); }
        nextDrop = Time.time + Random.Range(dropInterval.x, dropInterval.y);
        ready = true;
    }

    // ───────── 부스러기 자리: 책 위·모브 무릎·가슴·학생 발 앞 바닥
    void BuildSpots()
    {
        if (book != null)
        {
            var mf = book.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                var b = mf.sharedMesh.bounds; var s = b.size;
                int thin = s.x < s.y ? (s.x < s.z ? 0 : 2) : (s.y < s.z ? 1 : 2);
                Vector3 n = Vector3.zero; n[thin] = 1f;
                for (int i = 0; i < 6; i++)
                {
                    Vector3 p = b.center;
                    for (int a = 0; a < 3; a++) if (a != thin) p[a] += Random.Range(-0.32f, 0.32f) * s[a];
                    Vector3 lift = n * (s[thin] * 0.5f + 0.012f / Mathf.Max(1e-4f, ScaleAlong(mf.transform, n)));   // 표지 위로 1.2cm (부스러기 두께)
                    spots.Add(new Spot { anchor = mf.transform, local = p + lift, back = p - lift, twoSided = true, rot = Random.rotation, owner = mobBook });
                }
            }
        }
        // 11/12: 흰옷 모브는 가방 위·하반신(무릎) 위주, 바닥에는 안 튐
        if (mobWhite != null) { LapSpots(mobWhite, 5); BagSpots(mobWhite, 3); ChestSpots(mobWhite, 1); }
        if (mobBook != null) LapSpots(mobBook, 1);
        if (floorCrumbs && student != null)
        {
            var car = student.transform.parent != null ? student.transform.parent : student.transform;
            var f = Vector3.ProjectOnPlane(student.transform.forward, Vector3.up).normalized;
            var r = Vector3.Cross(Vector3.up, f);
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = student.transform.position + f * Random.Range(0.25f, 0.6f) + r * Random.Range(-0.45f, 0.45f) + Vector3.up * 0.8f;
                var hits = Physics.RaycastAll(p, Vector3.down, 1.6f, ~0, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
                foreach (var hit in hits)
                {
                    if (hit.collider.GetComponentInParent<NpcReactor>() != null) continue;   // 사람 몸 충돌체는 건너뜀
                    spots.Add(new Spot { anchor = car, local = car.InverseTransformPoint(hit.point + Vector3.up * 0.004f), rot = Random.rotation });
                    break;
                }
            }
        }
    }
    static float ScaleAlong(Transform t, Vector3 localDir) => t.TransformVector(localDir.normalized).magnitude;

    // 흰옷 모브 가방(몸과 따로 된 메시) 윗면
    // 11/12: 어림잡은 자리를 실제 몸·가방 표면(위를 향한 면)의 가장 가까운 점으로 붙임 — 옷 위에서 떠 보이던 문제
    readonly Dictionary<NpcReactor, (Vector3[] v, Vector3[] n)> surf = new Dictionary<NpcReactor, (Vector3[] v, Vector3[] n)>();
    Vector3 Snap(NpcReactor npc, Vector3 guess)
    {
        if (!surf.TryGetValue(npc, out var sf))
        {
            var vs = new List<Vector3>(); var ns = new List<Vector3>();
            var tmp = new Mesh();
            foreach (var smr in npc.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                smr.BakeMesh(tmp, true);
                var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                var tv = tmp.vertices; var tn = tmp.normals;
                for (int i = 0; i < tv.Length; i++) { vs.Add(m.MultiplyPoint3x4(tv[i])); ns.Add(i < tn.Length ? m.MultiplyVector(tn[i]).normalized : Vector3.up); }
            }
            foreach (var mf in npc.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                var tv = mf.sharedMesh.vertices; var tn = mf.sharedMesh.normals;
                for (int i = 0; i < tv.Length; i++) { vs.Add(mf.transform.TransformPoint(tv[i])); ns.Add(i < tn.Length ? mf.transform.TransformDirection(tn[i]).normalized : Vector3.up); }
            }
            Destroy(tmp);
            sf = (vs.ToArray(), ns.ToArray()); surf[npc] = sf;
        }
        int best = -1; float bd = 0.25f * 0.25f;
        for (int i = 0; i < sf.v.Length; i++)
        {
            if (sf.n[i].y < 0.35f) continue;   // 위를 향한 면만 (부스러기가 얹힐 수 있는 곳)
            float d = (sf.v[i] - guess).sqrMagnitude;
            if (d < bd) { bd = d; best = i; }
        }
        return best >= 0 ? sf.v[best] + sf.n[best] * 0.008f : guess;
    }

    void BagSpots(NpcReactor npc, int n)
    {
        MeshFilter bagMf = null;
        foreach (var mf in npc.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null && mf.GetComponent<MeshRenderer>() != null) { bagMf = mf; break; }
        if (bagMf == null) { LapSpots(npc, n); return; }
        var wb = bagMf.GetComponent<Renderer>().bounds;
        for (int i = 0; i < n; i++)
        {
            Vector3 p = new Vector3(wb.center.x + Random.Range(-0.3f, 0.3f) * wb.size.x, wb.max.y + 0.01f, wb.center.z + Random.Range(-0.3f, 0.3f) * wb.size.z);
            p = Snap(npc, p);
            spots.Add(new Spot { anchor = bagMf.transform, local = bagMf.transform.InverseTransformPoint(p), rot = Random.rotation, owner = npc });
        }
    }

    void LapSpots(NpcReactor npc, int n)
    {
        var tl = npc.Bone(HumanBodyBones.LeftUpperLeg, "thigh.L", "mixamorig:LeftUpLeg"); var sl = npc.Bone(HumanBodyBones.LeftLowerLeg, "shin.L", "mixamorig:LeftLeg");
        var tr = npc.Bone(HumanBodyBones.RightUpperLeg, "thigh.R", "mixamorig:RightUpLeg"); var sr = npc.Bone(HumanBodyBones.RightLowerLeg, "shin.R", "mixamorig:RightLeg");
        for (int i = 0; i < n; i++)
        {
            bool left = i % 2 == 0; var t = left ? tl : tr; var s = left ? sl : sr;
            if (t == null || s == null) continue;
            Vector3 p = Snap(npc, Vector3.Lerp(t.position, s.position, Random.Range(0.35f, 0.8f)) + Vector3.up * 0.075f);
            spots.Add(new Spot { anchor = t, local = t.InverseTransformPoint(p), rot = Random.rotation, owner = npc });
        }
    }
    void ChestSpots(NpcReactor npc, int n)
    {
        var c = npc.Bone(HumanBodyBones.Chest, "spine.002", "mixamorig:Spine1");
        if (c == null) return;
        for (int i = 0; i < n; i++)
        {
            Vector3 p = Snap(npc, c.position + npc.transform.forward * 0.11f + Vector3.up * Random.Range(-0.06f, 0.08f) + npc.transform.right * Random.Range(-0.08f, 0.08f));
            spots.Add(new Spot { anchor = c, local = c.InverseTransformPoint(p), rot = Random.rotation, owner = npc });
        }
    }

    Spot FreeSpot()
    {
        var free = spots.FindAll(s => s.crumb == null && (s.owner == null || !cleaned.Contains(s.owner)));
        if (free.Count == 0) return null;
        // 11/12: 흰옷 55% · 책 45% (바닥 없음). 이전엔 책 쪽 자리가 많아 책으로 몰림
        float r = Random.value;
        NpcReactor want = r < whiteShare ? mobWhite : r < whiteShare + bookShare ? mobBook : null;
        var pool = free.FindAll(s => s.owner == want);
        if (pool.Count == 0) pool = free;
        return pool[Random.Range(0, pool.Count)];
    }

    Crumb NewCrumb(Spot s)
    {
        var go = new GameObject("Crumb");
        go.AddComponent<MeshFilter>().sharedMesh = crumbMeshes[Random.Range(0, crumbMeshes.Count)];
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = crumbMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        float L = Random.Range(crumbSize.x, crumbSize.y);
        go.transform.localScale = new Vector3(L, L * Random.Range(0.45f, 0.65f), L * Random.Range(0.45f, 0.65f));
        var c = new Crumb { t = go.transform, spot = s };
        s.crumb = c; crumbs.Add(c);
        return c;
    }
    void Land(Crumb c, Spot s) { c.phase = 1; c.t.SetPositionAndRotation(s.World, s.anchor.rotation * s.rot); }

    void Drop()
    {
        var s = FreeSpot(); if (s == null || bagMouth == null) return;
        if (crumbs.FindAll(c => c.phase <= 1).Count >= maxCrumbs) return;
        var c = NewCrumb(s); c.phase = 0; c.time = 0f; c.from = bagMouth.position;
        c.t.position = c.from;
        var rc = rustleClips != null && rustleClips.Length > 0 ? rustleClips[Random.Range(0, rustleClips.Length)] : rustleClip;
        if (rc != null && Random.value < 0.35f) SubwayAudioMix.PlayAt(rc, bagMouth.position, sfxVolume * 0.45f);
    }

    // ───────── 11/21: 씬 진행(SubwayScenes)용
    public bool Solved => CurrentState != State.Eating;
    public float Progress => Mathf.Clamp01((float)collected / Mathf.Max(1, crumbsForCookie));
    /// 과자 1개가 완성돼서 봉지에 넣을 수 있음 (UI용)
    public bool CookieReady => cookieReady;
    bool sceneActive = true;
    public void SetSceneActive(bool active)
    {
        sceneActive = active;
        if (crunch != null) { var cs = crunch.GetComponent<AudioSource>(); if (cs != null) cs.mute = !active; }
    }
    public void ForceSolve() { if (ready && CurrentState == State.Eating && !inserting) TestInsert(); }
    /// 12/01: 해결 못 한 채 씬 1이 끝남 → 봉지에 넣은 뒤의 마지막 모습으로 (소리·웃음 없이)
    ///  학생: 움츠린 채 '몰래 먹기' 마지막 자세·봉지는 넣은 뒤 위치 / 부스러기 사라짐 / 두 모브 평온
    public void Settle()
    {
        if (!ready || Solved) return;
        StopAllCoroutines();
        if (cookie != null) { Destroy(cookie.gameObject); cookie = null; }
        inserting = false;
        if (crunch != null) crunch.Silence();
        foreach (var c in crumbs) { if (c.spot != null) c.spot.crumb = null; if (c.t != null) c.t.localScale = Vector3.zero; c.phase = 3; }
        foreach (var m in new[] { mobBook, mobWhite }) if (m != null) { m.idleGlance = null; m.StopSighing(); }
        bool newAnims = student != null && student.Anim != null && student.Anim.HasState(0, Animator.StringToHash("SneakEat"));
        if (student != null)
        {
            if (newAnims) { student.Anim.Play("SneakEat", 0, 0.98f); student.armLift = studentArmLift; student.hunch = hugHunch * 0.6f; }
            else { student.Play("Hug", 0f); student.hunch = hugHunch; }
        }
        if (bag != null)
        {
            if (newAnims) { bag.mode = PropHolder.Mode.OneHand; bag.positionOffset = bagAfterOffset; bag.eulerOffset = bagAfterEuler; }
            else { bag.mode = PropHolder.Mode.Body; bag.positionOffset = hugBagOffset; bag.eulerOffset = Vector3.zero; }
        }
        if (mobWhite != null && mobWhite.Anim != null && mobWhite.Anim.HasState(0, Animator.StringToHash("Calm"))) mobWhite.Anim.Play("Calm", 0, 0.98f);   // 웃음 동작은 건너뛰고 끝 자세
        if (mobBook != null) mobBook.Play("Calm", 0f);
        CurrentState = State.Hugging;
        Debug.Log("[Snack] (해결 못 함) 정리 — 봉지 넣은 뒤 모습으로");
    }

    // ───────── 매 프레임
    void LateUpdate()
    {
        if (!ready) return;
        float dt = Time.deltaTime;
        // 12/08: 부스러기를 하나라도 모으기 시작하면 → 끝날 때까지 두 모브가 플레이어를 보고, 흘겨보기·한숨 멈춤 (씬 4와 같게)
        if (mobsEngaged && sceneActive && !Solved && Time.frameCount % 10 == 0)
            foreach (var m in new[] { mobBook, mobWhite }) if (m != null) m.LookAtPlayer(0.5f);
        if (sceneActive && CurrentState == State.Eating && !cookieReady && collected == 0 && Time.time > nextDrop)   /* 11/22: 모으기 시작하면 더 안 튐 — 모을수록 줄어드는 게 보이게 (남은 걸 다 털면 과자 완성) */ { Drop(); nextDrop = Time.time + Random.Range(dropInterval.x, dropInterval.y); }   // 11/12: 과자 1개를 다 모은 뒤엔 더 안 튐

        // 손 속도
        var palms = new List<(Transform h, Vector3 p, float v)>();
        foreach (var h in hands)
        {
            if (h == null || !h.gameObject.activeInHierarchy) continue;
            Vector3 p = h.position + h.rotation * palmOffset;
            float v = lastPalm.TryGetValue(h, out var lp) && dt > 0f ? (p - lp).magnitude / dt : 0f;
            lastPalm[h] = p; palms.Add((h, p, v));
        }

        foreach (var c in crumbs)
        {
            if (c.phase == 0)        // 봉지에서 튀어나와 포물선으로 날아감
            {
                c.time += dt; float k = Mathf.Clamp01(c.time / 0.45f);
                Vector3 to = c.spot.World;
                c.t.position = Vector3.Lerp(c.from, to, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.12f);
                c.t.Rotate(400f * dt, 300f * dt, 0f);
                if (k >= 1f)
                {
                    Land(c, c.spot);
                    var o = c.spot.owner;   // 떨어진 자리 주인이 가끔 한숨 (6초에 한 번 이하)
                    if (o != null && sighClip != null && !mobsEngaged && Random.value < sighChance && (!sighCool.TryGetValue(o, out var sc) || Time.time > sc))
                    { o.Say(sighClip, 0.8f); sighCool[o] = Time.time + 6f; }
                }
            }
            else if (c.phase == 1)   // 쌓여 있음 → 손으로 쓸면 모음
            {
                c.t.SetPositionAndRotation(c.spot.World, c.spot.anchor.rotation * c.spot.rot);
                if (CurrentState != State.Eating) continue;
                foreach (var pm in palms)
                    if (pm.v > brushMinSpeed && (pm.p - c.t.position).sqrMagnitude < brushRadius * brushRadius) { Collect(c, pm.h); break; }
            }
            else if (c.phase == 2)   // 손바닥의 과자로 빨려 들어감
            {
                c.time += dt; float k = Mathf.Clamp01(c.time / 0.22f);
                if (c.time < 0f) continue;   // 11/23: 완성 순간 남은 부스러기는 살짝 시차를 두고 차례로
                Vector3 to = cookie != null ? cookie.position : c.from;
                c.t.position = Vector3.Lerp(c.from, to, k * k);
                c.t.localScale *= 1f - dt * 3f;
                if (k >= 1f) { c.phase = 3; c.t.gameObject.SetActive(false); }
            }
        }
        crumbs.RemoveAll(c => { if (c.phase == 3) { Destroy(c.t.gameObject); return true; } return false; });

        // 과자: 손바닥을 따라다니며 점점 커짐
        if (cookie != null && !inserting)
        {
            if (cookieHand != null) cookie.position = cookieHand.position + cookieHand.rotation * (palmOffset + new Vector3(0f, 0.03f, 0f));
            cookiePunch = Mathf.MoveTowards(cookiePunch, 0f, dt * 3f);
            float prog = Mathf.Clamp01((float)collected / crumbsForCookie);
            cookie.localScale = Vector3.one * (Mathf.Lerp(0.35f, 1f, prog) * (1f + cookiePunch * 0.35f));
            if (cookieReady && CurrentState == State.Eating && bagMouth != null && (cookie.position - bagMouth.position).sqrMagnitude < insertRadius * insertRadius)
                StartCoroutine(Insert());
        }
    }

    void Collect(Crumb c, Transform hand)
    {
        c.phase = 2; c.time = 0f; c.from = c.t.position;
        var owner = c.spot.owner; c.spot.crumb = null; c.spot = new Spot { anchor = c.t, local = Vector3.zero };
        if (cookie == null) MakeCookie(hand);
        collected++;
        if (!mobsEngaged)
        {
            mobsEngaged = true;
            foreach (var m in new[] { mobBook, mobWhite }) if (m != null) { m.idleGlance = null; m.StopSighing(); }
            Debug.Log("[Snack] 모으기 시작 → 두 모브가 플레이어를 봄, 한숨 멈춤");
        }
        // 11/16: 이 모브 몸·책에 남은 부스러기가 없으면 '털어 줌' → 그 모브에게는 다시 안 튐. 두 모브 다 털어 주면 과자 완성
        if (owner != null && !cleaned.Contains(owner) && !crumbs.Exists(o => o.phase <= 1 && o.spot != null && o.spot.owner == owner))
        {
            cleaned.Add(owner);
            bool allClean = (mobWhite == null || cleaned.Contains(mobWhite)) && (mobBook == null || cleaned.Contains(mobBook));
            if (allClean && collected < crumbsForCookie) collected = crumbsForCookie;
        }
        if (collectClip != null) SubwayAudioMix.PlayAt(collectClip, c.from, sfxVolume * 0.6f);
        if (owner != null && owner == mobWhite && clothBrushClips != null && clothBrushClips.Length > 0 && (!clothCool.TryGetValue(owner, out var cc) || Time.time > cc))
        { var cb = clothBrushClips[Random.Range(0, clothBrushClips.Length)]; if (cb != null) SubwayAudioMix.PlayAt(cb, c.from, sfxVolume * 0.6f); clothCool[owner] = Time.time + 0.5f; }
        if (owner != null && (!reactCool.TryGetValue(owner, out var t) || Time.time > t))   // 몸·책을 털면 움찔하고 쳐다봄
        {
            owner.Flinch(); owner.LookAtPlayer(1.6f); reactCool[owner] = Time.time + 2f;
        }
        if (!cookieReady && collected >= crumbsForCookie)
        {
            cookieReady = true; cookiePunch = 1f;
            // 11/23: 과자 1개가 완성되면 모브 몸·책·바닥에 남은 부스러기도 전부 과자로 빨려 들어감 (완성됐는데 부스러기가 남아 있던 문제)
            foreach (var r in crumbs)
                if (r.phase <= 1) { if (r.spot != null) r.spot.crumb = null; r.phase = 2; r.time = -Random.Range(0f, 0.25f); r.from = r.t.position; }
            // 11/14: 조원 과자 모델은 처음부터 사용 (교체 없음)
            if (completeClip != null) PlayNear(completeClip, cookie.position, 1f);   // 11/14: 주행음에 묻혀서 크게·가깝게
            onCookieComplete.Invoke();
        }
    }

    void MakeCookie(Transform hand)
    {
        cookieHand = hand;
        cookie = new GameObject("Cookie").transform;
        if (cookieModel != null)   // 11/14 조원 Cheetos_Puff — 처음부터 진짜 과자 모양이 점점 커짐
        {
            var m = Instantiate(cookieModel, cookie, false); m.transform.localPosition = Vector3.zero;
            CenterAndClean(m.transform);
            cookie.position = hand.position;
            return;
        }
        var vis = new GameObject("Visual"); vis.transform.SetParent(cookie, false);
        vis.AddComponent<MeshFilter>().sharedMesh = cookieMesh;
        vis.AddComponent<MeshRenderer>().sharedMaterial = crumbMaterial;
        vis.transform.localScale = new Vector3(0.016f, 0.022f, 0.016f);   // 임시 과자 모양(길쭉한 치토스) — 조원 모델 오면 교체
        vis.transform.localRotation = Quaternion.Euler(0f, 0f, 70f);
        cookie.position = hand.position;
    }
    // 모델 원점이 어긋나 있어도 가운데로, 블렌더 기본 큐브('큐브'/'Cube')는 숨김
    // 플레이어 귀에 가깝게 들리는 효과음 (공간감 절반 — 보상 소리용)
    static void PlayNear(AudioClip clip, Vector3 pos, float vol)
    {
        var g = new GameObject("Sfx_" + clip.name); g.transform.position = pos;
        var a = g.AddComponent<AudioSource>(); a.clip = clip; a.volume = vol; a.spatialBlend = 0.4f; a.priority = 32; a.Play();   // (공간 40% — Meta XR Audio 대상 아님)
        Destroy(g, clip.length + 0.1f);
    }

    static void CenterAndClean(Transform m)
    {
        foreach (var r in m.GetComponentsInChildren<Renderer>(true))
            if (r.name.Contains("큐브") || r.name.StartsWith("Cube")) r.gameObject.SetActive(false);
        var rs = m.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        m.position += m.parent.position - b.center;
    }
    void SwapCookieModel()
    {
        foreach (Transform ch in cookie) Destroy(ch.gameObject);
        var m = Instantiate(cookieModel, cookie, false); m.transform.localPosition = Vector3.zero;
    }

    IEnumerator Insert()
    {
        inserting = true;
        Vector3 a = cookie.position; float t = 0f;
        while (t < 0.25f) { t += Time.deltaTime; cookie.position = Vector3.Lerp(a, bagMouth.position, t / 0.25f); cookie.localScale *= 0.93f; yield return null; }
        Destroy(cookie.gameObject); cookie = null;
        yield return Busted();
    }

    IEnumerator Busted()
    {
        CurrentState = State.Busted;
        if (crunch != null) crunch.Silence();
        if (insertClip != null && bagMouth != null) SubwayAudioMix.PlayAt(insertClip, bagMouth.position, sfxVolume);
        onInserted.Invoke();
        if (mobBook != null) mobBook.idleGlance = null;
        if (mobWhite != null) mobWhite.idleGlance = null;
        // 11/14: 학생 = 조원 새 동작 '놀람(Surprised)' → '눈치 보며 몰래 먹기(SneakEat)' → 마지막 자세로 멈춤 + 움츠림
        //        (새 동작이 없으면 11/12 방식: Hug + 품에 안기)
        bool newAnims = student != null && student.Anim != null && student.Anim.HasState(0, Animator.StringToHash("Surprised"));
        if (student != null) { student.Flinch(); student.lookWeight = 0.5f; student.LookAtPlayer(1.0f); student.Say(startleClip, 1f); }
        yield return new WaitForSeconds(0.2f);
        if (newAnims)
        {
            student.Play("Surprised", 0.25f); student.armLift = studentArmLift; StartCoroutine(SneakAfter(surprisedSeconds));
            if (bag != null) { bag.mode = PropHolder.Mode.OneHand; bag.positionOffset = bagAfterOffset; bag.eulerOffset = bagAfterEuler; }   // 11/14: 움츠릴 때 몸을 뚫지 않게 따로 맞춘 위치
        }
        else
        {
            if (student != null) { student.Play("Hug", 0.5f); student.hunch = hugHunch; }
            if (bag != null) { bag.mode = PropHolder.Mode.Body; bag.positionOffset = hugBagOffset; bag.eulerOffset = Vector3.zero; }
        }
        // 남은 부스러기는 사라짐
        foreach (var c in crumbs) if (c.phase <= 1) StartCoroutine(Fade(c));
        // 모브: 플레이어 보고 → 웃고 → 편안히
        foreach (var m in new[] { mobBook, mobWhite }) if (m != null) m.LookAtPlayer(1.4f);
        yield return new WaitForSeconds(1.5f);
        if (mobBook != null) { if (bookChuckleClip != null) mobBook.LaughOnce(bookChuckleClip, resolveLaughVolume); else { mobBook.Chuckle(1.2f); mobBook.Say(laughMale, 0.9f); } }       // 책 모브: 남자 웃음 (12/08 2차: man-laughs 한 번 — 소리 크기만큼 어깨가 들썩임)
        if (mobWhite != null) { mobWhite.Play("Calm", 0.6f); if (whiteChuckleClip != null) SubwayAudioMix.PlayAt(whiteChuckleClip, Head(mobWhite), resolveLaughVolume); else mobWhite.Say(laughFemale, 0.9f); }   // 흰옷 모브: 웃음 동작 + 여자 웃음 (12/08: girl-laughing)
        yield return new WaitForSeconds(1.2f);
        if (mobBook != null) mobBook.Play("Calm", 0.8f);
        CurrentState = State.Hugging;   // 11/12: 눈치 보기는 Hug 동작에 들어 있어 한 번으로 끝 (반복 없음)
    }

    // 놀람이 끝나면 몰래 먹기 → 왼손이 입 근처에 오면 아주 작게 '바삭' 한 번 → 끝나면 움츠린 채 멈춤
    IEnumerator SneakAfter(float wait)
    {
        yield return new WaitForSeconds(Mathf.Max(0.5f, wait - 0.3f));
        if (student == null) yield break;
        student.Play("SneakEat", 0.3f);
        var handL = student.Bone(HumanBodyBones.LeftHand, "hand.L", "mixamorig:LeftHand");
        bool ate = false; float t = 0f;
        while (t < sneakSeconds)
        {
            t += Time.deltaTime;
            if (!ate && handL != null && student.Head != null && (handL.position - student.Head.position).sqrMagnitude < 0.16f * 0.16f && t > 1f)
            { ate = true; if (sneakClip != null) SubwayAudioMix.PlayAt(sneakClip, student.Head.position, sfxVolume * 0.5f, SubwayAudioMix.Cat.SnackChew); Chew(2.5f, 0.6f); }   // 11/21: 집어먹은 뒤 씹는 소리
            yield return null;
        }
        student.hunch = hugHunch * 0.6f;
    }
    [Tooltip("놀람·몰래 먹기 동안 팔을 들어 손이 다리를 뚫지 않게(도) — Play 중 NPC_Snack_Student의 NpcReactor Arm Lift로 조절")] public float studentArmLift = 10f;

    IEnumerator Fade(Crumb c)
    {
        c.phase = 4; if (c.spot != null) c.spot.crumb = null;   // 4 = 사라지는 중 (끝나면 3 → 삭제)
        Vector3 s0 = c.t.localScale; float t = 0f;
        while (t < 0.8f && c.t != null) { t += Time.deltaTime; c.t.localScale = s0 * (1f - t / 0.8f); yield return null; }
        c.phase = 3;
    }

    // 안고 있다가 가끔: 양옆 눈치 → 아주 조용히 한 개
    IEnumerator SneakLoop()
    {
        while (CurrentState == State.Hugging && student != null)
        {
            yield return new WaitForSeconds(sneakInterval * Random.Range(0.8f, 1.2f));
            if (!sceneActive) continue;   // 11/21: 다른 씬 동안엔 몰래 먹지 않음(소리 안 남)
            if (mobBook != null && mobBook.Head != null) student.LookAt(mobBook.Head, 1.0f);
            yield return new WaitForSeconds(1.1f);
            if (mobWhite != null && mobWhite.Head != null) student.LookAt(mobWhite.Head, 1.0f);
            yield return new WaitForSeconds(1.2f);
            if (sneakClip != null && bagMouth != null) SubwayAudioMix.PlayAt(sneakClip, bagMouth.position, sfxVolume * 0.5f, SubwayAudioMix.Cat.SnackChew);   // 11/21: 0.35→0.5
            yield return new WaitForSeconds(0.5f);
            Chew(1.8f, 0.55f);   // 11/21: 0.35→0.55 (조금 더 크게)
        }
    }

    // 11/21: 몰래 먹은 뒤 조심스럽게 씹는 소리 — 원래 먹는 소리(크런치 반복)를 머리에서 작게 잠깐, 끝은 서서히 줄임
    void Chew(float seconds, float volume)
    {
        var clip = crunch != null ? crunch.loopClip : null;
        if (clip == null || student == null || !sceneActive) return;
        StartCoroutine(ChewRoutine(clip, seconds, volume));
    }
    IEnumerator ChewRoutine(AudioClip clip, float seconds, float volume)
    {
        var g = new GameObject("Sfx_Chew"); g.transform.SetParent(student.Head != null ? student.Head : student.transform, false);
        var a = g.AddComponent<AudioSource>(); a.clip = clip; a.loop = true; a.spatialBlend = 1f; a.minDistance = 1f; a.maxDistance = 6f;
        { var mix = SubwayAudioMix.Instance; if (mix != null) { a.spatialize = mix.metaXRAudio; mix.ApplyBoost(a); } }
        a.rolloffMode = AudioRolloffMode.Logarithmic; a.time = Random.Range(0f, Mathf.Max(0f, clip.length - seconds - 0.1f)); a.volume = volume; a.Play();
        float fade = Mathf.Min(0.8f, seconds * 0.4f);
        for (float t = 0f; t < seconds; t += Time.deltaTime) { a.volume = volume * Mathf.Clamp01((seconds - t) / fade); yield return null; }
        Destroy(g);
    }

    // ───────── 기기 없이 확인용 (Play 중 SnackVillain ⋮)
    Transform testHand;
    Transform TestHand()
    {
        if (testHand == null)
        {
            testHand = new GameObject("TestHand").transform;
            var cam = Camera.main != null ? Camera.main.transform : transform;
            testHand.position = cam.position + cam.forward * 0.35f - cam.up * 0.25f; testHand.rotation = cam.rotation;
        }
        return testHand;
    }
    // 11/22: 과자 완성도 UI 확인용 — Play 중 C 키: 부스러기 1개 모으기 / V 키: 봉지에 넣기 (에디터에서만, 과자 씬 진행 중에만)
    void Update()
    {
#if UNITY_EDITOR
        if (!ready || !sceneActive || CurrentState != State.Eating) return;
        bool c = false, v = false;
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current; if (kb != null) { c = kb.cKey.wasPressedThisFrame; v = kb.vKey.wasPressedThisFrame; }
#else
        c = Input.GetKeyDown(KeyCode.C); v = Input.GetKeyDown(KeyCode.V);
#endif
        if (c) TestCollectOne();
        if (v && cookieReady && cookie != null && !inserting) StartCoroutine(InsertLater());
#endif
    }
    [ContextMenu("테스트 0: 부스러기 1개 모으기 (C 키)")]
    void TestCollectOne()
    {
        if (!Application.isPlaying || !ready || cookieReady) return;
        var h = cookieHand != null ? cookieHand : TestHand();
        Crumb pick = null;
        foreach (var cr in crumbs) if (cr.phase == 1 && cr.spot != null && cr.spot.owner != null) { pick = cr; break; }   // 모브 몸·책에 있는 것부터
        if (pick == null) foreach (var cr in crumbs) if (cr.phase == 1) { pick = cr; break; }
        if (pick == null) { var s = FreeSpot(); if (s == null) return; pick = NewCrumb(s); Land(pick, s); }
        Collect(pick, h);
        int left = 0; foreach (var cr in crumbs) if (cr.phase == 1) left++;
        Debug.Log($"[Snack] (테스트) 부스러기 모음 {collected}/{crumbsForCookie} · 모브·책에 남은 부스러기 {left}개{(cookieReady ? " · 과자 완성 → V 키로 봉지에" : "")}");
    }

    [ContextMenu("테스트 1: 부스러기 전부 모으기")]
    void TestCollect()
    {
        if (!Application.isPlaying || !ready) return;
        var h = cookieHand != null ? cookieHand : TestHand();
        int need = crumbsForCookie - collected;
        foreach (var c in crumbs.ToArray()) if (c.phase == 1) { Collect(c, h); need--; }
        while (need-- > 0) { var s = FreeSpot(); if (s == null) break; var c = NewCrumb(s); Land(c, s); Collect(c, h); }
    }
    [ContextMenu("테스트 2: 과자를 봉지에 넣기")]
    void TestInsert()
    {
        if (!Application.isPlaying || !ready || CurrentState != State.Eating) return;
        if (!cookieReady) TestCollect();
        StartCoroutine(InsertLater());
    }
    IEnumerator InsertLater() { yield return new WaitForSeconds(0.4f); if (cookie != null && !inserting) StartCoroutine(Insert()); }

    // 울퉁불퉁한 과자 조각(정육면체 꼭짓점을 흔든 모양) — 별도 모델 없이
    static Mesh ChunkMesh()
    {
        var c = new Vector3[8];
        for (int i = 0; i < 8; i++)
            c[i] = new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? -0.5f : 0.5f, (i & 4) == 0 ? -0.5f : 0.5f) * Random.Range(0.7f, 1.05f)
                   + Random.insideUnitSphere * 0.12f;
        int[][] faces = { new[] { 0, 2, 3, 1 }, new[] { 4, 5, 7, 6 }, new[] { 0, 1, 5, 4 }, new[] { 2, 6, 7, 3 }, new[] { 0, 4, 6, 2 }, new[] { 1, 3, 7, 5 } };
        var v = new List<Vector3>(); var t = new List<int>();
        foreach (var f in faces)
        {
            int b = v.Count; foreach (var i in f) v.Add(c[i]);
            t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
        }
        var m = new Mesh { name = "Crumb" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    static Mesh PrimitiveMesh(PrimitiveType t)
    {
        var g = GameObject.CreatePrimitive(t); var m = g.GetComponent<MeshFilter>().sharedMesh;
        DestroyImmediate(g.GetComponent<Collider>()); Destroy(g);
        return m;
    }
}
