using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>점검용: 객차 안으로 들어온 승강장 형상을 찾아 Console에 목록으로 출력한다 (아무것도 수정하지 않음)</summary>
public static class SubwayOverlapCheck
{
    [MenuItem("Tools/Subway Setup/9. (점검) 객차 안 겹침 검사")]
    public static void Run()
    {
        var car = GameObject.Find("SubwayCar_Root");
        var station = GameObject.Find("StationRoot");
        if (car == null || station == null) { Debug.LogError("SubwayCar_Root / StationRoot 없음"); return; }
        Bounds carB = new Bounds(car.transform.position, Vector3.zero);
        int nInterior = 0;
        foreach (var r in car.GetComponentsInChildren<MeshRenderer>())
            if (r.name.StartsWith("Interior")) { carB.Encapsulate(r.bounds); nInterior++; }
        var sb = new StringBuilder();
        sb.AppendLine($"[점검] 객차 렌더러 {nInterior}개, 객차 범위 min {carB.min} max {carB.max}");
        foreach (var mf in station.GetComponentsInChildren<MeshFilter>(true))
        {
            var m = mf.sharedMesh; if (m == null) continue;
            var v = m.vertices; var t = m.triangles; int inside = 0;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 c = (mf.transform.TransformPoint(v[t[i]]) + mf.transform.TransformPoint(v[t[i + 1]]) + mf.transform.TransformPoint(v[t[i + 2]])) / 3f;
                if (carB.Contains(c) && c.y > car.transform.position.y + 0.05f) inside++;
            }
            if (inside > 0)
                sb.AppendLine($"  {mf.name}  활성:{mf.gameObject.activeInHierarchy}  메시:{m.name}  객차안 면:{inside}  위치:{mf.transform.position}");
        }
        Debug.Log(sb.ToString());
    }
}
