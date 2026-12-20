using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 12/03: 엔딩 — 목격자가 찍어 SNS에 올린 게시물 (가상 SNS '출근스타그램', 인스타형 한 게시물 + 사진 넘기기)
///  · 사진: 씬을 해결하고 반응이 가장 잘 보일 때(해결 뒤 photoDelay초) 통로에 서 있는 다른 승객 시점에서 세로(4:5)로 찍음
///          소음원과 양옆 모브가 한 화면에 들어오게, 손으로 들고 찍은 듯 살짝 기울임. 해결 못 한 씬은 안 찍음
///  · 엔딩: 마지막 씬 찰칵 플래시 → 어두운 화면에 게시물 → 사진이 자동으로 넘어감(점·1/n), 좋아요가 눌리고 수가 올라감, 댓글이 하나씩
///          → 타이틀·감사 인사 → 시작 화면으로 (씬 다시 불러오기). 하나도 해결 못 했으면 게시물 없이 문구만
///  · 문구는 SubwayTexts(Sns…·EndingNone·EndingThanks), 아이콘·프로필은 코드로 그린 임시 그림 (이미지 받으면 교체)
/// </summary>
public class SubwayEnding : MonoBehaviour
{
    [Header("사진 — 목격자 시점")]
    [Tooltip("씬별 찍을 사람들(이름) — 첫 번째가 소음원")]
    public string[] groupNames =
    {
        "NPC_Snack_Student,NPC_Snack_Mob1_Book,NPC_Snack_Mob2_White",
        "NPC_Seller_Mob1_Pregnant,NPC_Seller_Mob2_Grandpa,NPC_Seller_Noise",
        "NPC_Phone_Speaker,NPC_Phone_Mob1_Headset,NPC_Phone_Mob2_Office",
        "NPC_Snore_Noise,NPC_Snore_Mob1_Bag,NPC_Snore_Mob2_Neck",
    };
    [Tooltip("씬별 찍는 사람이 서 있는 쪽 — 사람들 무리의 앞뒤(객차 z) 중 +1 = 뒤쪽(+z), -1 = 앞쪽(-z)")] public float[] viewSide = { -1f, 1f, 1f, -1f };
    [Tooltip("씬별 해결 뒤 몇 초에 찍을지 (모브가 웃고 소음원이 머쓱해할 때)")] public float[] photoDelay = { 2.5f, 2.2f, 1.8f, 2.3f };
    [Tooltip("무리 끝에서 찍는 사람까지 거리(m, 객차 앞뒤 방향)")] public float viewBack = 1.3f;
    [Tooltip("찍는 사람 위치: 통로 가운데에서 무리 반대쪽으로(m)")] public float viewAcross = 0.15f;
    [Tooltip("찍는 사람 눈높이(m, 바닥 기준)")] public float viewHeight = 1.55f;
    [Tooltip("겨냥: 머리들 가운데보다 아래(m)")] public float aimBelow = 0.2f;
    [Tooltip("세로 화각(도)")] public float fieldOfView = 58f;
    [Tooltip("손으로 든 듯 기울임(도, ±)")] public float handTilt = 7f;   // 12/05: 3→7
    [Header("사진 — 멀리서 몰래 찍은 느낌 (12/05)")]
    [Tooltip("맞은편 의자에 앉아서 찍을 확률 (무리가 한쪽 의자에 모여 있을 때만, 나머지는 통로 멀리서)")] [Range(0f, 1f)] public float seatedChance = 0.5f;
    [Tooltip("맞은편 의자 카메라 위치: 통로 가운데에서 옆으로(m)")] public float seatedX = 0.72f;
    [Tooltip("맞은편 의자: 무리 가운데에서 앞뒤로 흩어짐(±m)")] public float seatedSpreadZ = 0.9f;
    [Tooltip("통로 멀리서: 무리 끝에서 떨어진 거리(m) 최소~최대")] public float farBackMin = 2.4f, farBackMax = 3.6f;
    [Tooltip("통로 멀리서: 화각(도) — 좁을수록 줌으로 당긴 느낌")] public float farFovMin = 36f, farFovMax = 46f;
    [Tooltip("객차 앞뒤 끝(±m) — 카메라가 이 밖으로 안 나감")] public float carHalfLength = 4.6f;
    [Tooltip("다른 승객 머리에서 이만큼(m) 떨어진 자리만")] public float clearRadius = 0.45f;
    [Header("사진 — 매번 조금씩 다르게 (12/05)")]
    [Tooltip("찍는 거리 무작위(±m, 객차 앞뒤)")] public float jitterBack = 0.25f;
    [Tooltip("통로 좌우 무작위(±m) — 통로 안에서만")] public float jitterAcross = 0.12f;
    [Tooltip("눈높이 무작위(±m)")] public float jitterHeight = 0.12f;
    [Tooltip("겨냥 좌우·위아래 무작위(±m)")] public float jitterAim = 0.12f;
    [Tooltip("화각 무작위(±도)")] public float jitterFov = 4f;
    public int photoWidth = 864, photoHeight = 1080;   // 4:5 (12/05: 아래 무작위 비율을 끄면 이 비율)
    [Tooltip("12/05: 사진마다 1:1 또는 3:4(가로:세로) 중 무작위")] public bool randomAspect = true;

    [Header("게시물")]
    [Tooltip("머리 앞 거리(m)")] public float distance = 1.4f;   // 12/05: 1.5→1.4
    [Tooltip("12/08: 객차 안쪽 반폭(m) — 보는 방향이 의자·벽 쪽이면 이 안까지만 (게시물에 다가갈 수 있게)")] public float aisleHalfWidth = 0.6f;
    [Tooltip("12/08: 의자·벽 쪽을 볼 때 최소 거리(m)")] public float minDistance = 0.7f;
    [Tooltip("크기 (1단위 = 이 값 m)")] public float unit = 0.001f;   // 12/05: 0.0008→0.001 (게시물 약 1.34배 크게)
    [Tooltip("12/05: 블랙아웃 뒤 게시물이 나타나기 전 기다림(초)")] public float postDelay = 0.8f;
    [Tooltip("12/05: 게시물이 투명에서 다 보일 때까지(초)")] public float postFadeIn = 2.2f;
    [Tooltip("사진 한 장 보여 주는 시간(초)")] public float perPhoto = 3.2f;
    [Tooltip("게시물을 최소 이만큼 보여 줌(초)")] public float minPostSeconds = 8f;
    [Tooltip("다 보여 준 뒤 머무는 시간(초)")] public float holdSeconds = 2.5f;
    [Tooltip("타이틀·감사 인사 시간(초)")] public float titleSeconds = 5f;
    [Tooltip("끝나고 시작 화면으로 돌아감")] public bool returnToStart = true;
    [Header("엔딩 음악 (12/08)")]
    [Tooltip("씬 4 뒤 게시물이 뜨기 전부터 '체험해 주셔서 감사합니다'가 사라질 때까지 — 끝은 서서히")] public AudioClip endingMusic;
    [Range(0f, 1f)] public float musicVolume = 0.6f;
    [Tooltip("엔딩 시작(찰칵 뒤)부터 음악 시작까지(초)")] public float musicDelay = 0.3f;
    public float musicFadeIn = 1.2f, musicFadeOut = 3f;
    AudioSource music;
    IEnumerator MusicIn()
    {
        if (endingMusic == null) yield break;
        yield return new WaitForSeconds(musicDelay);
        var g = new GameObject("EndingMusic"); music = g.AddComponent<AudioSource>();
        music.clip = endingMusic; music.loop = false; music.spatialBlend = 0f; music.ignoreListenerVolume = true; music.volume = 0f; music.Play();   // 배경 음악이라 방향 없이(2D)
        Debug.Log("[Ending] 엔딩 음악 시작");
        for (float t = 0f; t < musicFadeIn && music != null; t += Time.deltaTime) { music.volume = musicVolume * (t / musicFadeIn); yield return null; }
        if (music != null) music.volume = musicVolume;
    }
    IEnumerator MusicOut()
    {
        if (music == null) yield break;
        float v = music.volume;
        for (float t = 0f; t < musicFadeOut && music != null; t += Time.deltaTime) { float k = t / musicFadeOut; music.volume = v * (1f - k) * (1f - k); yield return null; }   // 끝으로 갈수록 부드럽게
        if (music != null) { music.Stop(); Destroy(music.gameObject); music = null; }
    }

    readonly SortedDictionary<int, RenderTexture> photos = new SortedDictionary<int, RenderTexture>();
    public int PhotoCount => photos.Count;

    // ───────── 사진: 해결 뒤 photoDelay초에 목격자 시점으로
    public void TakePhotoLater(int index) => StartCoroutine(PhotoLater(index));
    IEnumerator PhotoLater(int index)
    {
        yield return new WaitForSeconds(photoDelay != null && index < photoDelay.Length ? photoDelay[index] : 2f);
        TakePhoto(index);
    }
    public void TakePhoto(int index)
    {
        var carGo = GameObject.Find("SubwayCar_Root"); if (carGo == null) return;
        var car = carGo.transform;
        var heads = new List<Vector3>();
        if (groupNames != null && index < groupNames.Length)
            foreach (var n in groupNames[index].Split(','))
            {
                var g = GameObject.Find(n.Trim()); if (g == null || !g.activeInHierarchy) continue;
                var rx = g.GetComponent<NpcReactor>();
                heads.Add(rx != null && rx.Head != null ? rx.Head.position : g.transform.position + Vector3.up * 1.2f);
            }
        if (heads.Count == 0) { Debug.LogWarning($"[Ending] 씬 {index + 1} 사진: 찍을 사람을 못 찾음"); return; }
        Vector3 c = Vector3.zero; float minZ = float.MaxValue, maxZ = float.MinValue;
        foreach (var h in heads) { c += h; float z = car.InverseTransformPoint(h).z; minZ = Mathf.Min(minZ, z); maxZ = Mathf.Max(maxZ, z); }
        c /= heads.Count;
        Vector3 lc = car.InverseTransformPoint(c);
        float side = viewSide != null && index < viewSide.Length ? Mathf.Sign(viewSide[index]) : 1f;
        // 12/05: 멀리서 몰래 찍은 느낌 — 매번 둘 중 하나 (A 맞은편 의자에 앉아서 / B 통로 저 멀리 서서 당겨 찍기)
        var others = new List<Vector3>();   // 다른 승객 머리 — 카메라가 사람 몸 속에 들어가지 않게
        foreach (var rx in FindObjectsByType<NpcReactor>(FindObjectsSortMode.None))
            if (rx != null && rx.isActiveAndEnabled && rx.Head != null) others.Add(car.InverseTransformPoint(rx.Head.position));
        bool sameSide = true; float sgn = Mathf.Sign(lc.x);
        foreach (var h in heads) { float hx = car.InverseTransformPoint(h).x; if (Mathf.Abs(hx) < 0.15f || Mathf.Sign(hx) != sgn) sameSide = false; }
        Vector3 local = Vector3.zero; float fov = fieldOfView; string how = "";
        bool placed = false;
        if (sameSide && Random.value < seatedChance)
        {
            for (int t = 0; t < 8 && !placed; t++)   // A: 통로 건너 맞은편 의자, 앉은 눈높이
            {
                var p = new Vector3(-sgn * seatedX, Random.Range(1.08f, 1.2f), lc.z + Random.Range(-seatedSpreadZ, seatedSpreadZ));
                if (Clear(p, others)) { local = p; placed = true; }
            }
            if (placed) { fov = Random.Range(48f, 56f); how = "맞은편 의자에서"; }
        }
        if (!placed)
        {
            for (int t = 0; t < 8 && !placed; t++)   // B: 무리 끝에서 통로 따라 멀리, 서서 줌으로 당겨 찍기
            {
                float z = (side > 0f ? maxZ : minZ) + side * Random.Range(farBackMin, farBackMax);
                z = Mathf.Clamp(z, -carHalfLength, carHalfLength);
                var p = new Vector3(Mathf.Clamp(-sgn * viewAcross + Random.Range(-jitterAcross, jitterAcross), -0.35f, 0.35f), Mathf.Clamp(viewHeight + Random.Range(-jitterHeight, jitterHeight), 1.3f, 1.8f), z);
                if (Clear(p, others)) { local = p; placed = true; }
            }
            if (!placed)   // 다 막히면 예전처럼 가까이
                local = new Vector3(Mathf.Clamp(-sgn * viewAcross, -0.35f, 0.35f), viewHeight, (side > 0f ? maxZ : minZ) + side * viewBack);
            fov = Random.Range(farFovMin, farFovMax); how = placed ? "통로 멀리서" : "가까이(자리 없음)";
        }
        Vector3 eye = car.TransformPoint(local);
        Vector3 aim = c - car.up * aimBelow + car.right * Random.Range(-jitterAim, jitterAim) + car.up * Random.Range(-jitterAim, jitterAim) * 0.5f;
        var rot = Quaternion.LookRotation(aim - eye, car.up) * Quaternion.Euler(0f, 0f, Random.Range(-handTilt, handTilt));

        var go = new GameObject("WitnessCamera"); go.transform.SetPositionAndRotation(eye, rot);
        var cam = go.AddComponent<Camera>(); cam.enabled = false; cam.fieldOfView = fov + Random.Range(-jitterFov, jitterFov) * 0.5f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 60f;
        cam.stereoTargetEye = StereoTargetEyeMask.None;
        var main = Camera.main; if (main != null) { cam.clearFlags = main.clearFlags; cam.backgroundColor = main.backgroundColor; cam.cullingMask = main.cullingMask; }
        int ph = randomAspect ? (Random.value < 0.5f ? photoWidth : Mathf.RoundToInt(photoWidth * 4f / 3f)) : photoHeight;   // 1:1 또는 3:4
        var rt = new RenderTexture(photoWidth, ph, 24, RenderTextureFormat.ARGB32) { name = $"Photo_{index + 1}", antiAliasing = 2 };
        cam.targetTexture = rt;
        var desat = FindFirstObjectByType<SubwayDesaturate>(); if (desat != null) desat.Suspend();   // 12/08: 사진엔 모두 원래 색
        var hidden = HidePlayerForPhoto();   // 12/08: 플레이어 손(·컨트롤러·화면 위 안내)은 사진에 안 나오게 — 찍는 순간에만 껐다 켬
        try { cam.Render(); }
        catch (System.Exception e) { Debug.LogWarning($"[Ending] 사진 찍기 실패: {e.Message}"); }
        finally { hidden(); }
        if (desat != null) desat.Resume();
        cam.targetTexture = null; Destroy(go);
        if (photos.TryGetValue(index, out var old) && old != null) old.Release();
        photos[index] = rt;
        Debug.Log($"[Ending] 씬 {index + 1} 사진 찍음 (목격자 시점, 사람 {heads.Count}명, {how}, {(ph == photoWidth ? "1:1" : ph > photoWidth ? "3:4" : "4:5")}) — {photos.Count}장");
    }

    bool Clear(Vector3 p, List<Vector3> others)
    {
        foreach (var o in others)
        {
            Vector3 d = o - p; if (new Vector2(d.x, d.z).magnitude < clearRadius && p.y < o.y + 0.3f && p.y > o.y - 1.3f) return false;   // 머리~몸통 높이
        }
        return true;
    }

    // 12/08: 플레이어 쪽 그림(손·컨트롤러·광선 등 카메라 리그·손 추적·상호작용 블록 아래 렌더러) + 시야에 떠 있는 안내 글자·타이머(월드 캔버스)
    static readonly string[] PlayerRoots = { "[BuildingBlock] Camera Rig", "[BuildingBlock] Hand Tracking left", "[BuildingBlock] Hand Tracking right", "[BuildingBlock] OVRInteractionComprehensive" };
    System.Action HidePlayerForPhoto()
    {
        var rs = new List<Renderer>(); var cs = new List<Canvas>();
        try
        {
            var roots = new List<Transform>();
            foreach (var n in PlayerRoots) { var g = GameObject.Find(n); if (g != null) roots.Add(g.transform); }
            foreach (var h in FindObjectsByType<OVRHand>(FindObjectsSortMode.None)) if (h != null) roots.Add(h.transform);
            foreach (var r in roots)
                foreach (var rd in r.GetComponentsInChildren<Renderer>())
                    if (rd != null && rd.enabled && !rs.Contains(rd)) { rd.enabled = false; rs.Add(rd); }
            foreach (var cv in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (cv != null && cv.enabled && cv.renderMode == RenderMode.WorldSpace && cv.isRootCanvas) { cv.enabled = false; cs.Add(cv); }
        }
        catch (System.Exception e) { Debug.LogWarning($"[Ending] 손 숨기기 실패(그대로 찍음): {e.Message}"); }
        return () => { foreach (var r in rs) if (r != null) r.enabled = true; foreach (var c in cs) if (c != null) c.enabled = true; };
    }

    // ───────── 엔딩
    Font font; Material mat; RectTransform root;
    public IEnumerator Play(Transform head, Font f, AudioClip shutter, float shutterVol, Sprite titleSprite)
    {
        font = f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        mat = UiOnTop.Make(4995);   // 블랙아웃(4990) 위
        Debug.Log($"[Ending] 시작 — 사진 {photos.Count}장");
        StartCoroutine(MusicIn());   // 12/08
        var go = new GameObject("Ending", typeof(RectTransform)); root = (RectTransform)go.transform;
        var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 300;
        root.sizeDelta = new Vector2(1400f, 1500f); root.localScale = Vector3.one * unit;
        Vector3 fw = head.forward; fw.y = 0f; fw = fw.sqrMagnitude > 1e-4f ? fw.normalized : Vector3.forward;
        // 12/08 2차: 원래대로 보는 방향 바로 앞에 — 다만 그 자리가 의자·벽 너머면(객차 안쪽 폭 밖) 같은 방향으로 거리만 줄여 객차 안에 둠
        float d = distance;
        var carGo = GameObject.Find("SubwayCar_Root");
        if (carGo != null)
        {
            var car = carGo.transform;
            Vector3 hl = car.InverseTransformPoint(head.position), dl = car.InverseTransformDirection(fw);
            if (Mathf.Abs(dl.x) > 1e-3f) { float room = (Mathf.Sign(dl.x) * aisleHalfWidth - hl.x) / dl.x; if (room > 0f) d = Mathf.Clamp(room, minDistance, distance); }
        }
        root.SetPositionAndRotation(head.position + fw * d, Quaternion.LookRotation(fw, Vector3.up));
        Debug.Log($"[Ending] 게시물 — 보는 방향 앞 {d:0.00}m");

        if (photos.Count > 0) yield return Post(head, shutter, shutterVol);
        else
        {
            var t0 = Txt(root, SubwayTexts.EndingNone, 64, new Vector2(0f, 0f), new Vector2(1400f, 120f), new Color(0.92f, 0.92f, 0.92f, 0f), TextAnchor.MiddleCenter);
            yield return FadeAll(new Graphic[] { t0 }, 0f, 1f, 1f);
            yield return new WaitForSeconds(4f);
            yield return FadeAll(new Graphic[] { t0 }, 1f, 0f, 1f);
        }
        foreach (Transform ch in root) Destroy(ch.gameObject);

        // 타이틀·감사 인사
        Graphic title;
        if (titleSprite != null)
        {
            var ti = Img(root, new Vector2(0f, 130f), new Vector2(1000f, 1000f * titleSprite.rect.height / titleSprite.rect.width), new Color(1f, 1f, 1f, 0f));
            ti.sprite = titleSprite; ti.preserveAspect = true; title = ti;
        }
        else title = Txt(root, "SHHH!", 180, new Vector2(0f, 130f), new Vector2(1400f, 240f), new Color(1f, 1f, 1f, 0f), TextAnchor.MiddleCenter);
        var thanks = Txt(root, SubwayTexts.EndingThanks, 64, new Vector2(0f, -250f), new Vector2(1400f, 100f), new Color(0.9f, 0.9f, 0.9f, 0f), TextAnchor.MiddleCenter);
        yield return FadeAll(new[] { title, (Graphic)thanks }, 0f, 1f, 1.2f);
        yield return new WaitForSeconds(titleSeconds);
        var mo = StartCoroutine(MusicOut());   // 12/08: 감사 인사가 사라지는 것과 함께 음악도 서서히
        yield return FadeAll(new[] { title, (Graphic)thanks }, 1f, 0f, 1.2f);
        while (music != null) yield return null;   // 음악이 다 사그라든 뒤 시작 화면으로
        Destroy(go);
        foreach (var rt in photos.Values) if (rt != null) rt.Release();
        photos.Clear();
        Debug.Log("[Ending] 끝" + (returnToStart ? " → 시작 화면으로" : ""));
        if (returnToStart)
        {
            AudioListener.volume = 1f;
            var s = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            UnityEngine.SceneManagement.SceneManager.LoadScene(s.buildIndex >= 0 ? s.buildIndex : 0);
        }
    }

    // ───────── 게시물 (가로 640, 위에서부터 차례로)
    IEnumerator Post(Transform head, AudioClip shutter, float shutterVol)
    {
        const float W = 640f;
        var keys = new List<int>(photos.Keys);
        var all = new List<Graphic>();
        var post = new GameObject("Post", typeof(RectTransform)); var pr = (RectTransform)post.transform; pr.SetParent(root, false);
        float PW = W + 24f;   // 12/05: 사진이 흰 바탕 가로를 꽉 채움 (양옆 흰 공백 없앰)
        float photoH = 0f;   // 12/05: 사진 칸 높이 = 가장 긴 사진 기준 (사진마다 1:1·3:4가 섞이면 짧은 사진은 위아래 어두운 여백)
        foreach (var k in keys) { var tx = photos[k]; photoH = Mathf.Max(photoH, tx != null && tx.width > 0 ? PW * tx.height / tx.width : PW * photoHeight / photoWidth); }
        // 12/05: 글·댓글은 길이에 따라 줄 수가 달라짐 → 미리 만들어 실제 높이를 재고 그만큼 칸을 잡음 (긴 댓글은 두 줄로)
        var cap = Txt(pr, $"<b>{SubwayTexts.SnsAccount}</b>  {SubwayTexts.SnsCaption}", 28, Vector2.zero, new Vector2(W - 40f, 100f), new Color(0.1f, 0.1f, 0.12f), TextAnchor.UpperLeft);
        cap.supportRichText = true; cap.horizontalOverflow = HorizontalWrapMode.Wrap;
        // 12/05: 해시태그는 따로 — 글 안에 <color> 태그로 넣으면 그 부분만 투명도가 안 먹어서 게시물보다 먼저 나타나고 늦게 사라졌음
        var tags = Txt(pr, SubwayTexts.SnsTags, 28, Vector2.zero, new Vector2(W - 40f, 40f), new Color(0.12f, 0.36f, 0.6f), TextAnchor.UpperLeft);
        tags.horizontalOverflow = HorizontalWrapMode.Wrap;
        float capTextH = cap.preferredHeight, tagsH = tags.preferredHeight;
        float CapH = Mathf.Max(70f, capTextH + 4f + tagsH + 6f);
        var comments = new List<Text>(); var commentH = new List<float>(); float commentsH = 0f;
        int nc = SubwayTexts.SnsComments.GetLength(0);
        for (int i = 0; i < nc && i < 3; i++)
        {
            var ct = Txt(pr, $"<b>{SubwayTexts.SnsComments[i, 0]}</b>  {SubwayTexts.SnsComments[i, 1]}", 27, Vector2.zero, new Vector2(W - 40f, 44f), new Color(0.1f, 0.1f, 0.12f), TextAnchor.MiddleLeft);
            ct.supportRichText = true; ct.horizontalOverflow = HorizontalWrapMode.Wrap;
            float h = Mathf.Max(44f, ct.preferredHeight + 8f); comments.Add(ct); commentH.Add(h); commentsH += h + 2f;
        }
        float H = 8f + 90f + photoH + 96f + 50f + CapH + 8f + commentsH + 40f;
        pr.sizeDelta = new Vector2(W, H);
        float y = H * 0.5f;   // 위 끝에서부터 내려감
        Color ink = new Color(0.1f, 0.1f, 0.12f), gray = new Color(0.55f, 0.55f, 0.58f), blue = new Color(0.12f, 0.36f, 0.6f);

        all.Add(Img(pr, Vector2.zero, new Vector2(W + 24f, H + 24f), new Color(1f, 1f, 1f, 1f)));   // 흰 바탕
        // 12/05: 맨 위 앱 이름 줄("출근스타그램") 뺌 — 계정 줄부터 시작
        y -= 8f;
        // 계정 줄: 프로필(바깥 고리 + 흰 테 + 안쪽 원 + 글자) · 계정 이름 · 시간
        float py = y - 45f;
        all.Add(Img(pr, new Vector2(-W * 0.5f + 46f, py), new Vector2(66f, 66f), Color.white, Shapes.StoryRing));   // 12/05: 스토리 올라온 표시 — 노랑→주황→분홍→보라 그라데이션 테
        all.Add(Img(pr, new Vector2(-W * 0.5f + 46f, py), new Vector2(56f, 56f), Color.white, Shapes.Circle));
        all.Add(Img(pr, new Vector2(-W * 0.5f + 46f, py), new Vector2(50f, 50f), new Color(0.3f, 0.55f, 0.45f), Shapes.Circle));
        all.Add(Txt(pr, "W", 26, new Vector2(-W * 0.5f + 46f, py), new Vector2(50f, 50f), Color.white, TextAnchor.MiddleCenter, FontStyle.Bold));
        all.Add(Txt(pr, SubwayTexts.SnsAccount, 32, new Vector2(30f, py + 12f), new Vector2(W - 140f, 40f), ink, TextAnchor.MiddleLeft, FontStyle.Bold));
        // 12/05: 계정 이름 밑 음악 — 음표 + 가수 · 노래 제목
        all.Add(Img(pr, new Vector2(-W * 0.5f + 112f, py - 18f), new Vector2(24f, 24f), ink, Shapes.Note));
        all.Add(Txt(pr, SubwayTexts.SnsMusicArtist + " · " + SubwayTexts.SnsMusicTitle, 24, new Vector2(48f, py - 18f), new Vector2(W - 176f, 32f), ink, TextAnchor.MiddleLeft));
        all.Add(Txt(pr, "···", 36, new Vector2(W * 0.5f - 40f, py), new Vector2(60f, 50f), ink, TextAnchor.MiddleCenter, FontStyle.Bold));
        y -= 90f;
        // 사진 (넘기기)
        float photoY = y - photoH * 0.5f;
        var photoImgs = new List<RawImage>();
        all.Add(Img(pr, new Vector2(0f, photoY), new Vector2(PW, photoH), new Color(0.06f, 0.06f, 0.07f, 1f)));   // 사진 칸 바탕 (비율이 다른 사진 여백)
        foreach (var k in keys)
        {
            var g = new GameObject("Photo", typeof(RectTransform)); var r = (RectTransform)g.transform; r.SetParent(pr, false);
            var tex = photos[k]; float h1 = tex != null && tex.width > 0 ? PW * tex.height / tex.width : photoH;
            r.sizeDelta = new Vector2(PW, h1); r.anchoredPosition = new Vector2(0f, photoY);
            var ri = g.AddComponent<RawImage>(); ri.texture = photos[k]; ri.material = mat; ri.raycastTarget = false; ri.color = new Color(1f, 1f, 1f, 0f);
            photoImgs.Add(ri);
        }
        Image pill = null; Text counter = null;
        if (keys.Count > 1)
        {
            pill = Img(pr, new Vector2(W * 0.5f - 60f, y - 36f), new Vector2(84f, 42f), new Color(0f, 0f, 0f, 0.55f)); all.Add(pill);
            counter = Txt(pr, "1/" + keys.Count, 26, new Vector2(W * 0.5f - 60f, y - 36f), new Vector2(84f, 42f), Color.white, TextAnchor.MiddleCenter, FontStyle.Bold); all.Add(counter);
        }
        y -= photoH;
        // 12/05: 점(사진 수)은 사진 바로 아래 가운데 / 아이콘 줄: 하트·댓글·리포스트·보내기 + 각 숫자 / 북마크
        var dots = new List<Image>();
        for (int i = 0; i < keys.Count && keys.Count > 1; i++)
        {
            var d = Img(pr, new Vector2((i - (keys.Count - 1) * 0.5f) * 22f, y - 18f), new Vector2(11f, 11f), gray, Shapes.Circle); dots.Add(d); all.Add(d);
        }
        float iy = y - 58f;
        int nComments = SubwayTexts.SnsCommentCount;   // "댓글 N개 모두 보기"와 같은 숫자
        var heart = Img(pr, new Vector2(-W * 0.5f + 30f, iy), new Vector2(46f, 46f), ink, Shapes.HeartOutline); all.Add(heart);
        var heartFull = Img(pr, new Vector2(-W * 0.5f + 30f, iy), new Vector2(46f, 46f), new Color(0.93f, 0.2f, 0.3f, 0f), Shapes.HeartFill);
        int likes0 = SubwayTexts.SnsLikesStart, likesGain = Mathf.Max(0, SubwayTexts.SnsLikes - SubwayTexts.SnsLikesStart);
        var likes = Txt(pr, $"{likes0:N0}", 28, new Vector2(-W * 0.5f + 104f, iy), new Vector2(92f, 44f), ink, TextAnchor.MiddleLeft, FontStyle.Bold); all.Add(likes);
        all.Add(Img(pr, new Vector2(-W * 0.5f + 178f, iy), new Vector2(44f, 44f), ink, Shapes.Bubble));
        all.Add(Txt(pr, $"{nComments:N0}", 28, new Vector2(-W * 0.5f + 240f, iy), new Vector2(70f, 44f), ink, TextAnchor.MiddleLeft, FontStyle.Bold));
        all.Add(Img(pr, new Vector2(-W * 0.5f + 298f, iy), new Vector2(46f, 46f), ink, Shapes.Repost));
        all.Add(Txt(pr, $"{SubwayTexts.SnsReposts:N0}", 28, new Vector2(-W * 0.5f + 360f, iy), new Vector2(70f, 44f), ink, TextAnchor.MiddleLeft, FontStyle.Bold));
        all.Add(Img(pr, new Vector2(-W * 0.5f + 444f, iy), new Vector2(42f, 42f), ink, Shapes.Plane));
        all.Add(Txt(pr, $"{SubwayTexts.SnsShares:N0}", 28, new Vector2(-W * 0.5f + 506f, iy), new Vector2(70f, 44f), ink, TextAnchor.MiddleLeft, FontStyle.Bold));
        all.Add(Img(pr, new Vector2(W * 0.5f - 30f, iy), new Vector2(40f, 46f), ink, Shapes.Bookmark));
        y -= 96f;
        // 12/05: 좋아요 누른 사람 — 작은 프로필 + "아이디님 외 여러 명이 좋아합니다"
        float ly = y - 24f;
        all.Add(Img(pr, new Vector2(-W * 0.5f + 34f, ly), new Vector2(40f, 40f), new Color(0.86f, 0.62f, 0.32f), Shapes.Circle));
        all.Add(Txt(pr, char.ToUpperInvariant(SubwayTexts.SnsLikedBy[0]).ToString(), 20, new Vector2(-W * 0.5f + 34f, ly), new Vector2(40f, 40f), Color.white, TextAnchor.MiddleCenter, FontStyle.Bold));
        var likedBy = Txt(pr, $"<b>{SubwayTexts.SnsLikedBy}</b>님 외 <b>여러 명</b>이 좋아합니다", 27, new Vector2(30f, ly), new Vector2(W - 100f, 40f), ink, TextAnchor.MiddleLeft);
        likedBy.supportRichText = true; all.Add(likedBy);
        y -= 50f;
        // 글 + 해시태그
        cap.rectTransform.sizeDelta = new Vector2(W - 40f, capTextH + 2f); cap.rectTransform.anchoredPosition = new Vector2(0f, y - (capTextH + 2f) * 0.5f);
        cap.transform.SetAsLastSibling(); all.Add(cap);   // 흰 바탕보다 앞에 그려지게
        tags.rectTransform.sizeDelta = new Vector2(W - 40f, tagsH + 2f); tags.rectTransform.anchoredPosition = new Vector2(0f, y - capTextH - 4f - (tagsH + 2f) * 0.5f);
        tags.transform.SetAsLastSibling(); all.Add(tags);
        y -= CapH + 8f;
        // 댓글 (하나씩) — 길면 두 줄
        for (int i = 0; i < comments.Count; i++)
        {
            var ct = comments[i]; float h = commentH[i];
            ct.rectTransform.sizeDelta = new Vector2(W - 40f, h); ct.rectTransform.anchoredPosition = new Vector2(0f, y - h * 0.5f);
            ct.transform.SetAsLastSibling(); ct.color = new Color(ink.r, ink.g, ink.b, 0f);
            y -= h + 2f;
        }
        var more = Txt(pr, $"댓글 {SubwayTexts.SnsCommentCount:N0}개 모두 보기  ·  {SubwayTexts.SnsTime}", 24, new Vector2(0f, y - 20f), new Vector2(W - 40f, 36f), gray, TextAnchor.MiddleLeft); all.Add(more);

        // 나타남: 아래에서 살짝 올라오며
        var targetA = new Dictionary<Graphic, float>();
        foreach (var g in all) { var c = g.color; targetA[g] = c.a; g.color = new Color(c.r, c.g, c.b, 0f); }
        pr.anchoredPosition = new Vector2(0f, -40f);
        if (photoImgs.Count > 0) photoImgs[0].color = new Color(1f, 1f, 1f, 0f);
        yield return new WaitForSeconds(postDelay);   // 12/05: 블랙아웃 뒤 잠깐 깜깜한 채로
        for (float t = 0f; t < postFadeIn; t += Time.deltaTime)   // 12/05: 0.7초 → 투명에서 서서히 나타남
        {
            float k = Mathf.SmoothStep(0f, 1f, t / postFadeIn); pr.anchoredPosition = new Vector2(0f, Mathf.Lerp(-40f, 0f, k));
            foreach (var g in all) { var c = g.color; g.color = new Color(c.r, c.g, c.b, k * targetA[g]); }
            if (photoImgs.Count > 0) photoImgs[0].color = new Color(1f, 1f, 1f, k);
            yield return null;
        }
        pr.anchoredPosition = Vector2.zero;
        // 12/08: 게시물이 나타날 때 찰칵 한 번 더 나던 것 뺌 — 씬 4 끝 카메라 플래시 찰칵만 (두 번 들렸음)

        // 진행: 사진 넘기기 · 좋아요 · 댓글
        float total = Mathf.Max(minPostSeconds, perPhoto * keys.Count), likedAt = 1.2f;
        int cur = 0; float swapT = -1f; bool liked = false; int shownComments = 0;
        for (float t = 0f; t < total; t += Time.deltaTime)
        {
            int want = Mathf.Min(keys.Count - 1, (int)(t / perPhoto));
            if (want != cur) { cur = want; swapT = 0f; }
            if (swapT >= 0f)
            {
                swapT += Time.deltaTime; float k = Mathf.Clamp01(swapT / 0.35f);
                for (int i = 0; i < photoImgs.Count; i++) photoImgs[i].color = new Color(1f, 1f, 1f, i == cur ? k : (i == cur - 1 ? 1f - k : 0f));
                var rr = photoImgs[cur].rectTransform; rr.anchoredPosition = new Vector2(Mathf.Lerp(80f, 0f, k), photoY);
                if (k >= 1f) swapT = -1f;
            }
            if (counter != null) counter.text = $"{cur + 1}/{keys.Count}";
            for (int i = 0; i < dots.Count; i++) dots[i].color = i == cur ? blue : new Color(gray.r, gray.g, gray.b, 0.6f);
            if (!liked && t > likedAt) { liked = true; StartCoroutine(Pop(heartFull)); heart.color = new Color(ink.r, ink.g, ink.b, 0f); }
            int likesNow = likes0 + Mathf.RoundToInt(likesGain * Mathf.Clamp01((t - likedAt) / (total - likedAt)));
            if (liked) likes.text = $"{likesNow:N0}";
            int wantComments = Mathf.Clamp(Mathf.FloorToInt((t - 2f) / 1.6f) + 1, 0, comments.Count);
            while (shownComments < wantComments) { StartCoroutine(FadeAll(new Graphic[] { comments[shownComments] }, 0f, 1f, 0.4f)); shownComments++; }
            yield return null;
        }
        yield return new WaitForSeconds(holdSeconds);
        var fadeList = new List<Graphic>(all); fadeList.AddRange(photoImgs); fadeList.AddRange(comments); fadeList.Add(heartFull);
        yield return FadeAll(fadeList.ToArray(), -1f, 0f, 1f);
    }

    IEnumerator Pop(Image img)
    {
        var rt = img.rectTransform; var c = img.color;
        for (float t = 0f; t < 0.35f; t += Time.deltaTime)
        {
            float k = t / 0.35f; rt.localScale = Vector3.one * (1f + 0.4f * Mathf.Sin(k * Mathf.PI));
            img.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(k * 2f)); yield return null;
        }
        rt.localScale = Vector3.one; img.color = new Color(c.r, c.g, c.b, 1f);
    }
    void Shot(Transform head, AudioClip clip, float vol)
    {
        if (clip == null || head == null) return;
        var a = new GameObject("EndingSfx").AddComponent<AudioSource>(); a.transform.SetParent(head, false); a.spatialBlend = 0f; a.ignoreListenerVolume = true;
        a.PlayOneShot(clip, vol); Destroy(a.gameObject, clip.length + 0.2f);
    }
    // from < 0: 지금 알파에서
    IEnumerator FadeAll(Graphic[] gs, float from, float to, float secs)
    {
        var start = new float[gs.Length]; for (int i = 0; i < gs.Length; i++) start[i] = gs[i] != null ? (from < 0f ? gs[i].color.a : from) : 0f;
        for (float t = 0f; t < secs; t += Time.deltaTime)
        {
            float k = t / secs;
            for (int i = 0; i < gs.Length; i++) if (gs[i] != null) { var c = gs[i].color; gs[i].color = new Color(c.r, c.g, c.b, Mathf.Lerp(start[i], to, k)); }
            yield return null;
        }
        foreach (var g in gs) if (g != null) { var c = g.color; g.color = new Color(c.r, c.g, c.b, to); }
    }

    Text Txt(RectTransform parent, string s, int size, Vector2 pos, Vector2 box, Color c, TextAnchor align, FontStyle st = FontStyle.Normal)
    {
        var g = new GameObject("Text", typeof(RectTransform)); var r = (RectTransform)g.transform; r.SetParent(parent, false);
        r.sizeDelta = box; r.anchoredPosition = pos;
        var tx = g.AddComponent<Text>(); tx.font = font; tx.text = s; tx.fontSize = size; tx.alignment = align; tx.fontStyle = st;
        tx.horizontalOverflow = HorizontalWrapMode.Overflow; tx.verticalOverflow = VerticalWrapMode.Overflow; tx.lineSpacing = 1.15f;
        tx.color = c; tx.material = mat; tx.raycastTarget = false; return tx;
    }
    Image Img(RectTransform parent, Vector2 pos, Vector2 size, Color c, Sprite sp = null)
    {
        var g = new GameObject("Img", typeof(RectTransform)); var r = (RectTransform)g.transform; r.SetParent(parent, false);
        r.sizeDelta = size; r.anchoredPosition = pos;
        var im = g.AddComponent<Image>(); im.sprite = sp; im.color = c; im.material = mat; im.raycastTarget = false; return im;
    }

    // ───────── 코드로 그린 임시 아이콘 (흰색 → Image 색으로 칠함). 이미지 받으면 교체
    static class Shapes
    {
        static Sprite circle, heartO, heartF, bubble, plane, bookmark, story, note, repost;
        // 12/05: 리포스트 — 위 선 끝 오른쪽 화살표, 아래 선 끝 왼쪽 화살표, 서로 엇갈린 사각 고리
        public static Sprite Repost => repost ??= Make(p =>
        {
            const float t = 0.07f;
            bool top = Mathf.Abs(p.y - 0.42f) < t && p.x > -0.62f - t && p.x < 0.5f;
            bool left = Mathf.Abs(p.x + 0.62f) < t && p.y > -0.08f && p.y < 0.42f + t;
            bool bot = Mathf.Abs(p.y + 0.42f) < t && p.x > -0.5f && p.x < 0.62f + t;
            bool right = Mathf.Abs(p.x - 0.62f) < t && p.y < 0.08f && p.y > -0.42f - t;
            bool a1 = InTri(p, new Vector2(0.42f, 0.7f), new Vector2(0.42f, 0.14f), new Vector2(0.84f, 0.42f));
            bool a2 = InTri(p, new Vector2(-0.42f, -0.7f), new Vector2(-0.42f, -0.14f), new Vector2(-0.84f, -0.42f));
            return top || left || bot || right || a1 || a2;
        });
        // 12/05: 스토리 테 — 왼쪽 아래 노랑 → 주황 → 분홍 → 오른쪽 위 보라 (색이 들어 있어서 Image 색은 흰색으로)
        public static Sprite StoryRing => story ??= Make(p => p.magnitude < 0.98f, p =>
        {
            float t = Mathf.Clamp01((p.x + p.y) * 0.3536f + 0.5f);
            Color[] k = { new Color(1f, 0.85f, 0.35f), new Color(0.98f, 0.5f, 0.12f), new Color(0.84f, 0.16f, 0.46f), new Color(0.59f, 0.18f, 0.75f) };
            float f = t * 3f; int i = Mathf.Min(2, (int)f); return Color.Lerp(k[i], k[i + 1], f - i);
        });
        // 12/05: 음표 ♫ — 머리 2개 + 기둥 2개 + 굵은 들보
        public static Sprite Note => note ??= Make(p =>
        {
            bool head1 = Ell(p, new Vector2(-0.5f, -0.62f)), head2 = Ell(p, new Vector2(0.5f, -0.48f));
            bool stem1 = p.x > -0.3f && p.x < -0.16f && p.y > -0.62f && p.y < 0.62f;
            bool stem2 = p.x > 0.7f && p.x < 0.84f && p.y > -0.48f && p.y < 0.78f;
            float by = 0.62f + (p.x + 0.3f) / 1.14f * 0.16f;
            bool beam = p.x > -0.3f && p.x < 0.84f && p.y > by - 0.06f && p.y < by + 0.2f;
            return head1 || head2 || stem1 || stem2 || beam;
        });
        static bool Ell(Vector2 p, Vector2 c) { Vector2 d = p - c; float ca = 0.94f, sa = 0.34f; float x = d.x * ca + d.y * sa, y = -d.x * sa + d.y * ca; return x * x / 0.09f + y * y / 0.045f < 1f; }
        public static Sprite Circle => circle ??= Make(p => p.magnitude < 0.98f);
        public static Sprite HeartFill => heartF ??= Make(p => Heart(p, 1f));
        public static Sprite HeartOutline => heartO ??= Make(p => Heart(p, 1f) && !Heart(p, 0.78f));
        public static Sprite Bubble => bubble ??= Make(p => (p.magnitude < 0.9f && p.magnitude > 0.72f) || InTri(p, new Vector2(-0.75f, -0.45f), new Vector2(-0.95f, -0.95f), new Vector2(-0.35f, -0.78f)) && p.magnitude > 0.72f);
        public static Sprite Plane => plane ??= Make(p => InTri(p, new Vector2(-0.9f, 0.85f), new Vector2(0.9f, 0.85f), new Vector2(0.05f, -0.9f)) && !InTri(p, new Vector2(-0.6f, 0.7f), new Vector2(0.6f, 0.7f), new Vector2(0.03f, -0.55f)));
        public static Sprite Bookmark => bookmark ??= Make(p => Book(p, 0f) && !Book(p, 0.16f));
        static bool Heart(Vector2 p, float s) { float x = p.x / (0.95f * s), y = p.y / (0.95f * s) + 0.1f; float a = x * x + y * y - 1f; return a * a * a - x * x * y * y * y <= 0f; }
        static bool Book(Vector2 p, float inset)
        {
            float l = -0.62f + inset, r = 0.62f - inset, t = 0.9f - inset, b = -0.9f + inset * 1.6f;
            if (p.x < l || p.x > r || p.y > t || p.y < b) return false;
            return p.y > b + (0.5f - inset * 0.3f) * (1f - Mathf.Abs(p.x) / Mathf.Max(0.01f, r));   // 아래 V 홈
        }
        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y), d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y), d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0; return !(neg && pos);
        }
        static Sprite Make(System.Func<Vector2, bool> inside, System.Func<Vector2, Color> color = null)
        {
            int n = 96; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                int hit = 0;   // 4×4 표본으로 가장자리 부드럽게
                for (int sy = 0; sy < 4; sy++) for (int sx = 0; sx < 4; sx++)
                    if (inside(new Vector2((x + (sx + 0.5f) / 4f) / n * 2f - 1f, (y + (sy + 0.5f) / 4f) / n * 2f - 1f))) hit++;
                Color cc = color != null ? color(new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f)) : Color.white; cc.a = hit / 16f;
                tex.SetPixel(x, y, cc);
            }
            tex.Apply(); return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }
    }
}
