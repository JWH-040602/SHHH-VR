using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 53단계 (12/08): 안 쓰는 옛 모델·소리·임시 재질 정리
///  · 씬에서 꺼져 있던 옛 오브젝트 삭제: NPC_PhoneVillain(옛 휴대폰 빌런), Prop_Smartphone(옛 폰), Ambience_Train(옛 배경음)
///  · 씬·Resources 어디에서도 안 쓰는 파일을 _Incoming/_Unused_1208/ 로 옮김 (지우지 않음 — 필요하면 같은 자리로 되돌리면 됨)
///  · 남겨 둔 것: 인물 동작 원본 FBX(@Talk 등)·임산부 원본 텍스처 — 설치 메뉴(23·26·29·40 등)를 다시 돌릴 때 필요
public static class Subway1208Cleanup
{
    static readonly string[] Files =
    {
        "Assets/_Project/Animations/NPC/Phone_Noise_Speaker_Upper.mask",
        "Assets/_Project/AudioSFX/Phone/Phone_News_Clip_1.wav",
        "Assets/_Project/AudioSFX/Phone/Phone_News_Clip_2.wav",
        "Assets/_Project/AudioSFX/Phone/Phone_News_Clip_3.wav",
        "Assets/_Project/AudioSFX/Phone/Phone_News_Clip_4.wav",
        "Assets/_Project/AudioSFX/Subway/CartoonSlap.mp3",
        "Assets/_Project/AudioSFX/Subway/EatingaCrackerMouthOpen.mp3",
        "Assets/_Project/AudioSFX/Subway/FallingCart.mp3",
        "Assets/_Project/AudioSFX/Subway/Newsintro.mp3",
        "Assets/_Project/AudioSFX/Subway/Ouch.mp3",
        "Assets/_Project/AudioSFX/Subway/Slap.mp3",
        "Assets/_Project/AudioSFX/Subway/SnackBagCrinkling.mp3",
        "Assets/_Project/AudioSFX/Subway/oof.mp3",
        "Assets/_Project/AudioVoice/Subway/MaleSnoring.mp3",
        "Assets/_Project/AudioVoice/Subway/StreetSeller.wav",
        "Assets/_Project/Materials/Snack/Prop_SellerCart_Handle_Mat.mat",
        "Assets/_Project/Materials/Snack/Prop_SellerCart_Temp_Mat.mat",
        "Assets/_Project/Materials/Snack/Prop_SnackBag_Temp_Mat.mat",
        "Assets/_Project/Models/Characters/Extra/Client/Client.fbx",
        "Assets/_Project/Models/Characters/Phone/Phone_Noise_Speaker/Phone_Noise_Speaker_HeadFix.asset",
        "Assets/_Project/Models/Characters/Seller/Seller_Noise/Anims/Seller_Noise_PushCart.anim",
        "Assets/_Project/Models/Environments/SubwayCar/Textures/AD6.png",
        "Assets/_Project/Models/Environments/SubwayCar/Textures/Map.jpg",
        "Assets/_Project/Models/Environments/SubwayStation/CutMeshes/Cube.003_Cube.003_cut.asset",
        "Assets/_Project/Models/Environments/SubwayStation/CutMeshes/Cube.006_Cube.006_cut.asset",
        "Assets/_Project/Models/Environments/SubwayStation/CutMeshes/Cube.007_Cube.007_cut.asset",
        "Assets/_Project/Models/Environments/SubwayStation/CutMeshes/Cube.008_Cube.008_cut.asset",
        "Assets/_Project/Models/Environments/SubwayStation/CutMeshes/Cube.035_Cube.035_cut.asset",
        "Assets/_Project/Models/Environments/SubwayStation/CutMeshes/Cube.037_Cube.037_cut.asset",
        "Assets/_Project/Models/Environments/SubwayStation/CutMeshes/Cube.038_Cube.038_cut.asset",
        "Assets/_Project/Models/Environments/SubwayStation/CutMeshes/Cube.041_Cube.041_cut.asset",
        "Assets/_Project/Models/Environments/SubwayStation/CutMeshes/Cylinder.003_Cylinder.003_cut.asset",
        "Assets/_Project/Models/Environments/SubwayStation/CutMeshes/Cylinder.006_corridor.asset",
        "Assets/_Project/Models/Environments/SubwayStation/CutMeshes/Cylinder.017_Cylinder.017_cut.asset",
        "Assets/_Project/Models/Environments/SubwayStation/CutMeshes/Cylinder_Cylinder_cut.asset",
        "Assets/_Project/Models/Environments/SubwayStation/CutMeshes/Text.023_corridor.asset",
        "Assets/_Project/Models/Environments/SubwayStation/Textures/BathroomFloorTiles01_2K_Height.png",
        "Assets/_Project/Models/Environments/SubwayStation/Textures/BathroomFloorTiles01_2K_Normal.png",
        "Assets/_Project/Models/Environments/SubwayStation/Textures/BathroomFloorTiles01_2K_Roughness.png",
        "Assets/_Project/Models/Environments/SubwayStation/Textures/SmallTiles01_2K_Height.png",
        "Assets/_Project/Models/Environments/SubwayStation/Textures/SmallTiles01_2K_Normal.png",
        "Assets/_Project/Models/Environments/SubwayStation/Textures/SmallTiles01_2K_Roughness.png",
        "Assets/_Project/Models/Environments/SubwayStation/Textures/WhiteTiles02_3K_AO.png",
        "Assets/_Project/Models/Environments/SubwayStation/Textures/WhiteTiles02_3K_Height.png",
        "Assets/_Project/Models/Environments/SubwayStation/Textures/WhiteTiles02_3K_Roughness.png",
        "Assets/_Project/Models/Environments/SubwayStation/Textures/fine_grained_wood_rough_2k.jpg",
        "Assets/_Project/Models/Environments/SubwayStation/Textures/gravel_embedded_concrete_disp_2k.png",
        "Assets/_Project/Models/Environments/SubwayStation/Textures/gravel_embedded_concrete_nor_gl_2k.exr",
        "Assets/_Project/Models/Environments/SubwayStation/Textures/gravel_embedded_concrete_rough_2k.exr",
        "Assets/_Project/Models/Environments/SubwayStation/Textures/green_metal_rust_disp_2k.png",
        "Assets/_Project/Models/Environments/SubwayStation/Textures/green_metal_rust_nor_gl_2k.exr",
        "Assets/_Project/Models/Environments/SubwayStation/Textures/green_metal_rust_rough_2k.jpg",
        "Assets/_Project/Models/Environments/SubwayStation/Textures/patterned_brick_floor_disp_2k.png",
        "Assets/_Project/Models/Environments/SubwayStation/Textures/patterned_brick_floor_nor_gl_2k.exr",
        "Assets/_Project/Models/Environments/SubwayStation/Textures/patterned_brick_floor_rough_2k.exr",
        "Assets/_Project/Prefabs/Ambience_Train.prefab"
    };
    [MenuItem("Tools/Subway Setup/53. 12-08 안 쓰는 옛 모델·파일 정리 (_Incoming/_Unused_1208로 옮김)")]
    public static void Run()
    {
        if (!EditorUtility.DisplayDialog("옛 파일 정리", $"씬의 옛 오브젝트 3개를 지우고, 안 쓰는 파일 {Files.Length}개를 _Incoming/_Unused_1208 로 옮깁니다.\n(지우지 않고 옮기기만 함)", "진행", "취소")) return;
        var log = new System.Collections.Generic.List<string>();
        foreach (var name in new[] { "NPC_PhoneVillain", "Prop_Smartphone", "Ambience_Train" })
        {
            GameObject found = null;
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) { found = t.gameObject; break; }
            if (found != null) { Undo.DestroyObjectImmediate(found); log.Add("씬에서 삭제: " + name); }
        }
        string proj = Path.GetDirectoryName(Application.dataPath);
        int moved = 0;
        foreach (var f in Files)
        {
            string src = Path.Combine(proj, f);
            if (!File.Exists(src)) continue;
            string dst = Path.Combine(proj, "_Incoming", "_Unused_1208", f.Substring("Assets/".Length));
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            if (File.Exists(dst)) File.Delete(dst);
            File.Move(src, dst);
            if (File.Exists(src + ".meta")) { if (File.Exists(dst + ".meta")) File.Delete(dst + ".meta"); File.Move(src + ".meta", dst + ".meta"); }
            moved++;
        }
        // 비게 된 폴더 정리 (Extra/Client)
        foreach (var d in new[] { "Assets/_Project/Models/Characters/Extra/Client", "Assets/_Project/Models/Characters/Extra" })
        {
            string full = Path.Combine(proj, d);
            if (Directory.Exists(full) && Directory.GetFileSystemEntries(full).Length == 0) { Directory.Delete(full); if (File.Exists(full + ".meta")) File.Delete(full + ".meta"); }
        }
        AssetDatabase.Refresh();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[Subway Setup] 53 완료 — {string.Join(", ", log)} / 파일 {moved}개 → _Incoming/_Unused_1208. Ctrl+S");
    }
}
