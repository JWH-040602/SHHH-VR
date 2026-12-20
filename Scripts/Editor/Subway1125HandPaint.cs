using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// 40단계 (11/25): 임산부 손 텍스처 덧칠 — 손 부분에 옷·주황 얼룩이 찍혀 있는 문제(모델 텍스처를 만들 때 손이 배에 붙어 있어 옷 색이 같이 찍힌 것으로 보임)
///  · 손·손가락 뼈에 붙은 면을 찾아 텍스처의 그 자리만 피부색(손에서 가장 흔한 피부 톤)으로 칠함. 밝기 차이는 살짝 남겨 평평해 보이지 않게
///  · 원본은 그대로 두고 *_HandFix.png 를 새로 만들어 재질에 연결 → 마음에 안 들면 메뉴 40 '되돌리기'로 원래 텍스처로
public static class Subway1125HandPaint
{
    const string Dir = "Assets/_Project/Models/Characters/Seller/Seller_Mob1_Pregnant/";
    const string Src = Dir + "Seller_Mob1_Pregnant_Bake.png", Dst = Dir + "Seller_Mob1_Pregnant_Bake_HandFix.png", Mat = Dir + "Seller_Mob1_Pregnant_Mat.mat";

    [MenuItem("Tools/Subway Setup/40. 임산부 손 텍스처 덧칠 (피부색)")]
    public static void Run()
    {
        SkinnedMeshRenderer smr = null;
        foreach (var r in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (r.transform.root != null && HasPregnantParent(r.transform)) { smr = r; break; }
        if (smr == null || smr.sharedMesh == null) { Debug.LogError("[Subway Setup] 40: 임산부 SkinnedMeshRenderer를 못 찾음"); return; }
        var mesh = smr.sharedMesh;

        // 메시 읽기 (Read/Write가 꺼져 있으면 잠깐 켬)
        string meshPath = AssetDatabase.GetAssetPath(mesh);
        var mi = AssetImporter.GetAtPath(meshPath) as ModelImporter; bool restore = false;
        if (mi != null && !mi.isReadable) { mi.isReadable = true; mi.SaveAndReimport(); restore = true; mesh = smr.sharedMesh; }
        Vector2[] uv = mesh.uv; int[] tris = mesh.triangles; BoneWeight[] bw = mesh.boneWeights;
        if (restore) { mi.isReadable = false; mi.SaveAndReimport(); }
        if (uv == null || uv.Length == 0 || bw == null || bw.Length == 0) { Debug.LogError("[Subway Setup] 40: 메시 UV·뼈 가중치를 못 읽음"); return; }

        // 손 뼈
        var bones = smr.bones; var hand = new bool[bones.Length]; int nh = 0;
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] == null) continue; string n = bones[i].name.ToLower();
            if (n.Contains("forearm")) continue;
            if (n.Contains("hand") || n.Contains("thumb") || n.Contains("index") || n.Contains("middle") || n.Contains("ring") || n.Contains("pinky") || n.Contains("finger")) { hand[i] = true; nh++; }
        }
        float HandW(BoneWeight w) => (hand[w.boneIndex0] ? w.weight0 : 0f) + (hand[w.boneIndex1] ? w.weight1 : 0f) + (hand[w.boneIndex2] ? w.weight2 : 0f) + (hand[w.boneIndex3] ? w.weight3 : 0f);

        // 텍스처 (원본 파일을 직접 읽음)
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false); tex.LoadImage(File.ReadAllBytes(Src));
        int W = tex.width, H = tex.height; var px = tex.GetPixels32();
        var mask = new bool[W * H]; int nt = 0;
        for (int t = 0; t < tris.Length; t += 3)
        {
            int a = tris[t], b = tris[t + 1], c = tris[t + 2];
            if (HandW(bw[a]) + HandW(bw[b]) + HandW(bw[c]) < 3f * MinHandWeight) continue;   // 11/25 2차: 0.6씩 → 평균 0.35 (손바닥·손등 가장자리 갈색 얼룩이 남아서)
            nt++; Raster(uv[a], uv[b], uv[c], W, H, mask);
        }
        mask = Grow(mask, W, H, 3);   // 이음새까지
        // 피부색: 손 자리 중 피부처럼 보이는 픽셀(붉은기·적당한 밝기)의 중간값
        var skin = new List<Color32>();
        for (int i = 0; i < mask.Length; i++) if (mask[i]) { var p = px[i]; if (p.r > 120 && p.r > p.g + 12 && p.g > p.b + 5 && p.r - p.b > 35 && p.r - p.b < 120) skin.Add(p); }
        if (skin.Count < 50) { Debug.LogError($"[Subway Setup] 40: 손 피부색을 못 찾음 (손 면 {nt}개, 피부 픽셀 {skin.Count})"); return; }
        byte Med(System.Func<Color32, byte> f) { var l = new List<byte>(); foreach (var s in skin) l.Add(f(s)); l.Sort(); return l[l.Count / 2]; }
        var med = new Color32(Med(s => s.r), Med(s => s.g), Med(s => s.b), 255);
        float medL = Lum(med);
        int painted = 0;
        for (int i = 0; i < mask.Length; i++)
        {
            if (!mask[i]) continue;
            float k = Mathf.Clamp(Lum(px[i]) / medL, 0.94f, 1.04f);   // 11/25 2차: 어두운 얼룩이 남지 않게 밝기 차이는 아주 조금만
            px[i] = new Color32((byte)Mathf.Clamp(med.r * k, 0, 255), (byte)Mathf.Clamp(med.g * k, 0, 255), (byte)Mathf.Clamp(med.b * k, 0, 255), 255); painted++;
        }
        tex.SetPixels32(px); tex.Apply();
        File.WriteAllBytes(Dst, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(Dst);
        // 원본과 같은 가져오기 설정
        var srcImp = (TextureImporter)AssetImporter.GetAtPath(Src); var dstImp = (TextureImporter)AssetImporter.GetAtPath(Dst);
        EditorUtility.CopySerialized(srcImp, dstImp); dstImp.SaveAndReimport();
        var m = AssetDatabase.LoadAssetAtPath<Material>(Mat); var nt2 = AssetDatabase.LoadAssetAtPath<Texture2D>(Dst);
        if (m != null && nt2 != null) { Undo.RecordObject(m, "hand fix"); m.SetTexture("_BaseMap", nt2); m.mainTexture = nt2; EditorUtility.SetDirty(m); AssetDatabase.SaveAssets(); }
        Debug.Log($"[Subway Setup] 40 완료 — 손 뼈 {nh}개, 손 면 {nt}개, 칠한 픽셀 {painted}개, 피부색 ({med.r},{med.g},{med.b}). 재질에 {Path.GetFileName(Dst)} 연결 (원본은 그대로)");
    }

    [MenuItem("Tools/Subway Setup/40-2. 임산부 손 텍스처 되돌리기 (원본)")]
    public static void Revert()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(Mat); var t = AssetDatabase.LoadAssetAtPath<Texture2D>(Src);
        if (m == null || t == null) return;
        Undo.RecordObject(m, "hand revert"); m.SetTexture("_BaseMap", t); m.mainTexture = t; EditorUtility.SetDirty(m); AssetDatabase.SaveAssets();
        Debug.Log("[Subway Setup] 40-2: 임산부 텍스처를 원본으로 되돌림");
    }

    const float MinHandWeight = 0.35f;
    static bool HasPregnantParent(Transform t) { for (; t != null; t = t.parent) if (t.name.Contains("Pregnant")) return true; return false; }
    static float Lum(Color32 c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b + 1f;
    static void Raster(Vector2 a, Vector2 b, Vector2 c, int W, int H, bool[] mask)
    {
        Vector2 A = new Vector2(Frac(a.x) * W, Frac(a.y) * H), B = new Vector2(Frac(b.x) * W, Frac(b.y) * H), C = new Vector2(Frac(c.x) * W, Frac(c.y) * H);
        int x0 = Mathf.Max(0, (int)Mathf.Floor(Mathf.Min(A.x, Mathf.Min(B.x, C.x)))), x1 = Mathf.Min(W - 1, (int)Mathf.Ceil(Mathf.Max(A.x, Mathf.Max(B.x, C.x))));
        int y0 = Mathf.Max(0, (int)Mathf.Floor(Mathf.Min(A.y, Mathf.Min(B.y, C.y)))), y1 = Mathf.Min(H - 1, (int)Mathf.Ceil(Mathf.Max(A.y, Mathf.Max(B.y, C.y))));
        float area = Cross(B - A, C - A); if (Mathf.Abs(area) < 1e-6f) return;
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
        {
            var p = new Vector2(x + 0.5f, y + 0.5f);
            float w0 = Cross(B - p, C - p) / area, w1 = Cross(C - p, A - p) / area, w2 = 1f - w0 - w1;
            if (w0 >= -0.02f && w1 >= -0.02f && w2 >= -0.02f) mask[y * W + x] = true;
        }
    }
    static float Frac(float v) => Mathf.Clamp01(v);   // Tripo UV는 0~1 안
    static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    static bool[] Grow(bool[] m, int W, int H, int r)
    {
        var o = (bool[])m.Clone();
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            if (!m[y * W + x]) continue;
            for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++) { int xx = x + dx, yy = y + dy; if (xx >= 0 && yy >= 0 && xx < W && yy < H) o[yy * W + xx] = true; }
        }
        return o;
    }
}
