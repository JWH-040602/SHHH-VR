using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 16단계 (10/25): 객차 전체 질감 보강 — UV 없이(트라이플래너) 긁힘(Map 05)·얼룩(Map 07)·바닥(Metro Floor 4K).
/// 먼저 문짝을 원래 메시로 되돌린 뒤(15-되돌리기), 객차 재질들의 셰이더를 Subway/TriplanarGrime으로 바꾸고 재질 종류별 값을 넣는다.
///   · 문·금속판: 스테인리스 헤어라인(세로로 긴 가는 긁힘), 광택 0.6
///   · 봉·손잡이·알루미늄: 가는 긁힘 조금
///   · 벽·천장·플라스틱·의자: 옅은 얼룩 + 아주 약한 긁힘
///   · 바닥: Metro Floor 텍스처 + 얼룩
/// 광고·창·유리·조명·글자는 건드리지 않음. 색·광택 원래 값 유지. 되돌리기 메뉴 있음.
/// 값 조절: 각 재질 인스펙터에서 얼룩 진하기·긁힘 크기 등 (플레이 중에도 바로 보임 — 재질 값은 플레이를 꺼도 유지됨).
/// </summary>
public static class SubwayGrimeSetup
{
    const string MatDir = "Assets/_Project/Models/Environments/SubwayCar/Materials";
    const string TexDir = "Assets/_Project/Models/Environments/SubwayCar/Textures/";
    const string ShaderName = "Subway/TriplanarGrime";

    static readonly string[] Skip = { "AD", "Poster", "Windows_", "Window_", "Glass", "Lumi", "Red Light", "Text", "Black Display",
                                      "Backdrop", "NextCar", "Doors_Baked", "Grey Clock" };
    static readonly string[] Chrome = { "Chrome Pipes", "Relings", "Relings Alu", "Alu", "Pipes Metal", "Doors Metal Pipes" };

    [MenuItem("Tools/Subway Setup/16. 객차 질감 보강 (긁힘·얼룩·바닥, UV 불필요) — 다시 누르면 값 재적용")]
    public static void Run()
    {
        var sh = Shader.Find(ShaderName);
        if (sh == null) { Debug.LogError("[Subway Setup] 셰이더 Subway/TriplanarGrime 없음 — Assets/_Project/Shaders 컴파일 에러 확인"); return; }

        SubwayDoorBakeSetup.Revert();   // 문짝 베이크 되돌리기 (울퉁불퉁해 보여서 10/25 결정)
        SubwayScrewFix.Run();   // 문짝 되돌리기 때 나사 재질이 원래대로 돌아오므로 다시 무광으로 (10/25)

        var dirt = Tex("Map 07.png"); var scratch = Tex("Map 05.png"); var floorTex = Tex("Metro Floor 4K.jpg");
        int n = 0; var log = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { MatDir }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) continue;
            string name = m.name;
            if (Skip.Any(s => name.StartsWith(s))) continue;
            if (m.shader != sh && m.shader.name != "Universal Render Pipeline/Lit") continue;   // Lit 재질만 대상
            if (m.shader.name == "Universal Render Pipeline/Lit" && m.GetFloat("_Surface") > 0.5f) continue; // 투명 제외

            // 기존 값 보존
            Color col = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
            float met = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
            float sm = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0.5f;
            Color em = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
            if (!m.IsKeywordEnabled("_EMISSION")) em = Color.black;

            Undo.RecordObject(m, "grime");
            m.shader = sh;
            m.SetColor("_BaseColor", col); m.SetFloat("_Metallic", met); m.SetFloat("_Smoothness", sm); m.SetColor("_EmissionColor", em);
            m.SetTexture("_GrimeTex", dirt); m.SetTexture("_ScratchTex", scratch); m.SetTexture("_DetailTex", floorTex);
            m.SetFloat("_DetailStrength", 0f);

            string kind;
            if (name == "Floor")
            {   kind = "바닥";
                m.SetFloat("_DetailStrength", 1f); m.SetFloat("_DetailScale", 1.2f);
                m.SetFloat("_GrimeStrength", 0.35f); m.SetFloat("_GrimeScale", 2.5f);
                m.SetVector("_ScratchSize", new Vector4(0.8f, 0.8f, 0, 0)); m.SetFloat("_ScratchAlbedo", 0.08f); m.SetFloat("_ScratchSmooth", 0.3f); m.SetFloat("_ScratchBoost", 2.5f); }
            else if (Chrome.Contains(name))
            {   kind = "봉·크롬";
                m.SetFloat("_GrimeStrength", 0.15f); m.SetFloat("_GrimeScale", 1.0f);
                m.SetVector("_ScratchSize", new Vector4(0.25f, 0.25f, 0, 0)); m.SetFloat("_ScratchAlbedo", 0.1f); m.SetFloat("_ScratchSmooth", 0.4f); m.SetFloat("_ScratchBoost", 3f); }
            else if (met >= 0.5f || name.StartsWith("Doors") || name.StartsWith("Metal") || name.StartsWith("Screws"))
            {   kind = "스테인리스(헤어라인)";
                if (name == "Doors Rubber") { m.SetFloat("_GrimeStrength", 0.2f); m.SetFloat("_ScratchAlbedo", 0f); m.SetFloat("_ScratchSmooth", 0.2f); }
                else
                {
                    m.SetFloat("_Metallic", Mathf.Max(met, 0.85f)); m.SetFloat("_Smoothness", Mathf.Max(sm, 0.75f));
                    m.SetFloat("_GrimeStrength", 0.25f); m.SetFloat("_GrimeScale", 1.2f);
                    m.SetVector("_ScratchSize", new Vector4(0.05f, 1.5f, 0, 0));   // 가로로 촘촘, 세로로 길게 → 세로 헤어라인
                    m.SetFloat("_ScratchAlbedo", 0.35f); m.SetFloat("_ScratchSmooth", 0.55f); m.SetFloat("_ScratchBoost", 3.5f);
                    m.SetFloat("_BrushStrength", 0.7f); m.SetFloat("_BrushDensity", 220f);   // 절차적 헤어라인 (10/25 추가)
                    if (name.StartsWith("Doors")) { m.SetFloat("_BrushStrength", 0.4f); m.SetFloat("_ScratchAlbedo", 0.2f); }   // 문짝은 결이 빗물처럼 보여서 약하게 (10/25)
                } }
            else
            {   kind = "벽·천장·플라스틱";
                m.SetFloat("_GrimeStrength", name.Contains("Chair") ? 0.45f : 0.6f); m.SetFloat("_GrimeScale", 1.1f);
                m.SetVector("_ScratchSize", new Vector4(0.5f, 0.5f, 0, 0)); m.SetFloat("_ScratchAlbedo", 0.18f); m.SetFloat("_ScratchSmooth", 0.4f); m.SetFloat("_ScratchBoost", 3.5f);
                if (name.Contains("Chair")) m.SetFloat("_Smoothness", Mathf.Max(sm, 0.55f));   // 실제 2호선 의자는 반질한 플라스틱(10/25 사진 확인)
            }
            if (kind != "스테인리스(헤어라인)") m.SetFloat("_BrushStrength", 0f);
            m.SetFloat("_TriBlend", 6f);
            EditorUtility.SetDirty(m);
            log.Add($"{name}({kind})"); n++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Subway Setup] 16 완료 — 재질 {n}개 질감 보강:\n  " + string.Join(", ", log));
    }

    [MenuItem("Tools/Subway Setup/16-되돌리기. 객차 질감 원래대로")]
    public static void Revert()
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        int n = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { MatDir }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m == null || m.shader.name != ShaderName) continue;
            Undo.RecordObject(m, "revert"); m.shader = lit; EditorUtility.SetDirty(m); n++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Subway Setup] 재질 {n}개를 URP Lit으로 되돌림 (색·광택 값 유지)");
    }

    static Texture2D Tex(string file)
    {
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + file);
        if (t == null) Debug.LogWarning("[Subway Setup] 텍스처 없음: " + file);
        return t;
    }
}
