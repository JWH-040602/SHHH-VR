using UnityEngine;
using System.Collections.Generic;

public class NoiseManager : MonoBehaviour
{
    public static NoiseManager Instance;
    public AudioSource ambientTrain;
    public float ambientBoostPerSource = 0.1f;

    readonly List<NoiseSource> sources = new();

    void Awake()
    {
        Instance = this;
        sources.AddRange(FindObjectsByType<NoiseSource>(FindObjectsSortMode.None));
    }

    public void Report(NoiseSource s)
    {
        sources.Remove(s);
        if (ambientTrain)
            ambientTrain.volume = Mathf.Min(1f, ambientTrain.volume + ambientBoostPerSource);
        Debug.Log($"남은 소음원: {sources.Count}");
        if (sources.Count == 0) Debug.Log("모든 소음 제거!");
    }
}