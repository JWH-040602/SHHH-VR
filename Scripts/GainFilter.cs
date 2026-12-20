using UnityEngine;

/// <summary>
/// 11/26: 소리를 AudioSource 음량 1보다 더 크게 — 소리 데이터에 직접 곱함 (지하철 주행음·안내방송용)
///  · 너무 커져 찢어지지 않게 부드럽게 눌러 줌(소프트 클립)
///  · SubwayScenes가 SubwayAudioMix 값으로 자동으로 붙이고 값을 맞춤
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class GainFilter : MonoBehaviour
{
    [Range(-12f, 12f)] public float gainDb = 0f;   // 12/03: 음수(줄이기)도 가능
    volatile float g = 1f;
    void Update() { g = Mathf.Pow(10f, gainDb / 20f); }
    void OnAudioFilterRead(float[] data, int channels)
    {
        float k = g; if (k == 1f) return;
        for (int i = 0; i < data.Length; i++)
        {
            float x = data[i] * k;
            data[i] = x > 0.8f ? 0.8f + (x - 0.8f) / (1f + (x - 0.8f) * 5f) : x < -0.8f ? -0.8f + (x + 0.8f) / (1f - (x + 0.8f) * 5f) : x;   // 0.8 넘으면 부드럽게 눌림
        }
    }
}
