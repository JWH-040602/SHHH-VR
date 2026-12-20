using UnityEngine;

/// 11/12: NPC가 소품(책·과자봉지 등)을 들고 있게 함 — 매 프레임 동작이 적용된 뒤 손 위치로 옮김
///  · OneHand: 한 손에 쥠 (handBone 기준 위치·각도 보정)
///  · BetweenHands: 두 손 사이 (책 펼쳐 들기, 봉지 품에 안기) — 면이 얼굴 쪽을 향함
///  · Free: 아무것도 안 함 (던져지거나 내려놓은 상태)
/// Play 중에 위치·각도 보정값을 바꾸면 바로 보임 → 맞는 값을 찾으면 알려 주세요(설정 메뉴에 고정)
[DefaultExecutionOrder(100)]   // NpcReactor(움찔·웃음으로 상체가 움직임) 다음에 손 위치를 읽도록
public class PropHolder : MonoBehaviour
{
    public enum Mode { OneHand, BetweenHands, Free, Body }   // Body: NPC 몸(루트) 기준 고정 위치(무릎·품), positionOffset = NPC 기준 위치
    public Mode mode = Mode.OneHand;
    [Tooltip("소품을 든 NPC")] public NpcReactor npc;
    public string handBone = "hand.L";
    public string otherHandBone = "hand.R";
    [Tooltip("위치 보정(m) — OneHand: 손 기준 / BetweenHands: 두 손 가운데 기준(x 오른쪽, y 얼굴 쪽, z 앞)")]
    public Vector3 positionOffset = Vector3.zero;
    [Tooltip("각도 보정(도) — 모델 방향이 엉뚱하면 90 단위로 돌려 보기")]
    public Vector3 eulerOffset = Vector3.zero;
    [Tooltip("BetweenHands: 몸 쪽으로 당기는 거리(m) — 품에 안기")] public float towardBody = 0f;

    [Tooltip("OneHand: 시작할 때 한 번, 두 손 사이(쥔 손 쪽 가장자리)에 면이 얼굴을 보게 자동으로 맞춘 뒤 쥔 손을 따라감")] public bool autoFit = false;
    [Tooltip("autoFit: 쥔 손에서 다른 손 쪽으로 소품 가운데까지 거리(m)")] public float autoFitSpan = 0.11f;
    Transform h1, h2;

    void Start() { Resolve(); }

    public void Resolve()
    {
        if (npc == null) return;
        h1 = Find(handBone, "mixamorig:LeftHand", HumanBodyBones.LeftHand);
        h2 = Find(otherHandBone, "mixamorig:RightHand", HumanBodyBones.RightHand);
    }
    Transform Find(string metarig, string mixamo, HumanBodyBones hb) => npc.Bone(hb, metarig, mixamo);

    void LateUpdate()
    {
        if (npc == null || mode == Mode.Free) return;
        if (h1 == null) Resolve();
        if (mode == Mode.Body)
        {
            transform.SetPositionAndRotation(npc.transform.TransformPoint(positionOffset), npc.transform.rotation * Quaternion.Euler(eulerOffset));
            return;
        }
        if (mode == Mode.OneHand && autoFit && h1 != null && h2 != null && Time.frameCount > 2)
        {
            autoFit = false;
            Vector3 dir = h2.position - h1.position; float d = dir.magnitude; dir = d > 1e-4f ? dir / d : npc.transform.right;
            Vector3 pos = h1.position + dir * Mathf.Min(autoFitSpan, d * 0.5f);
            Vector3 face = npc.Head != null ? npc.Head.position - pos : npc.transform.up;
            Vector3 up = Vector3.ProjectOnPlane(face, dir).normalized; if (up.sqrMagnitude < 1e-4f) up = npc.transform.up;
            Vector3 fwd = Vector3.Cross(dir, up); if (Vector3.Dot(fwd, npc.transform.forward) < 0f) fwd = -fwd;
            var rot = Quaternion.LookRotation(fwd, up) * Quaternion.Euler(eulerOffset);
            positionOffset = Quaternion.Inverse(h1.rotation) * (pos - h1.position);
            eulerOffset = (Quaternion.Inverse(h1.rotation) * rot).eulerAngles;
        }
        if (mode == Mode.OneHand && h1 != null)
        {
            transform.SetPositionAndRotation(h1.position + h1.rotation * positionOffset, h1.rotation * Quaternion.Euler(eulerOffset));
        }
        else if (mode == Mode.BetweenHands && h1 != null && h2 != null)
        {
            Vector3 mid = (h1.position + h2.position) * 0.5f;
            Vector3 right = (h2.position - h1.position); if (right.sqrMagnitude < 1e-6f) right = npc.transform.right; right.Normalize();
            Vector3 face = npc.Head != null ? npc.Head.position - mid : npc.transform.up;
            Vector3 up = Vector3.ProjectOnPlane(face, right).normalized;          // 면이 얼굴 쪽
            if (up.sqrMagnitude < 1e-4f) up = npc.transform.up;
            Vector3 fwd = Vector3.Cross(right, up);
            if (Vector3.Dot(fwd, npc.transform.forward) < 0f) { fwd = -fwd; right = -right; }
            var rot = Quaternion.LookRotation(fwd, up);
            Vector3 body = -Vector3.ProjectOnPlane(npc.transform.forward, Vector3.up).normalized;
            transform.SetPositionAndRotation(mid + rot * positionOffset + body * towardBody, rot * Quaternion.Euler(eulerOffset));
        }
    }
}
