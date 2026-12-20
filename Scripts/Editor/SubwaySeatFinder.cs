using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// 10/27: 객차 좌석 위치 찾기 (충돌체에 위에서 광선을 쏴 의자 윗면을 찾음)
public static class SubwaySeatFinder
{
    public struct Seat { public bool found; public Vector3 local; public float height; public float faceSign; }

    /// side: +1 = 객차 +X쪽 의자, -1 = -X쪽. z: 객차 기준 앞뒤 위치(m)
    public static Seat Find(Transform car, float side, float z)
    {
        Physics.SyncTransforms();
        var pts = new List<Vector3>();
        for (float dz = -0.3f; dz <= 0.31f; dz += 0.15f)          // 앞뒤로 조금씩 옮겨 가며 (봉·칸막이에 가려도 찾게)
        for (float x = 0.45f; x <= 1.35f; x += 0.02f)
        {
            var origin = car.TransformPoint(new Vector3(side * x, 1.3f, z + dz));
            foreach (var h in Physics.RaycastAll(origin, -car.up, 1.4f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                var lp = car.InverseTransformPoint(h.point);
                if (lp.y < 0.05f) break;                                    // 바닥까지 내려감
                if (Vector3.Dot(h.normal, car.up) < 0.85f) continue;          // 위를 향한 면만
                if (lp.y > 0.30f && lp.y < 0.65f) { pts.Add(new Vector3(lp.x, lp.y, z)); break; }   // 의자 윗면 높이대
                // 그보다 높은 면(등받이 위·봉 등)은 건너뛰고 계속 아래를 봄
            }
        }
        var s = new Seat { faceSign = -side };
        if (pts.Count < 5) { s.local = new Vector3(side * 1.0f, 0f, z); s.height = 0.45f; return s; }
        float minX = pts.Min(p => Mathf.Abs(p.x)), maxX = pts.Max(p => Mathf.Abs(p.x));
        s.found = true;
        s.height = pts.Select(p => p.y).OrderBy(v => v).ElementAt(pts.Count / 2);
        s.local = new Vector3(side * (minX + (maxX - minX) * 0.45f), 0f, z);   // 의자 깊이 가운데(살짝 앞)
        return s;
    }
}
