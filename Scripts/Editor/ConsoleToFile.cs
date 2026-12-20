using System.IO;
using UnityEditor;
using UnityEngine;

/// 11/21: Play 중 Console 내용(경고·오류·스택)을 프로젝트 폴더 _Incoming/UnityConsole.log 에 그대로 저장
///  → Claude가 직접 읽고 원인을 찾을 수 있게 (_Incoming은 GitHub에 안 올라감). Play를 누를 때마다 새로 씀
[InitializeOnLoad]
public static class ConsoleToFile
{
    static readonly string PathLog = Path.Combine(Directory.GetCurrentDirectory(), "_Incoming", "UnityConsole.log");
    static readonly object Lock = new object();
    static ConsoleToFile()
    {
        Application.logMessageReceivedThreaded -= OnLog;
        Application.logMessageReceivedThreaded += OnLog;
        EditorApplication.playModeStateChanged -= OnPlay;
        EditorApplication.playModeStateChanged += OnPlay;
    }
    static void OnPlay(PlayModeStateChange s)
    {
        if (s == PlayModeStateChange.ExitingEditMode)
            lock (Lock) { Directory.CreateDirectory(Path.GetDirectoryName(PathLog)); File.WriteAllText(PathLog, $"=== Play {System.DateTime.Now:yyyy-MM-dd HH:mm:ss} ===\n"); }
        if (s == PlayModeStateChange.EnteredEditMode) Write($"=== Play 끝 {System.DateTime.Now:HH:mm:ss} ===\n");
    }
    static void OnLog(string msg, string stack, LogType type)
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode) return;
        string head = type == LogType.Log ? "" : $"[{type}] ";
        string st = type == LogType.Log || type == LogType.Warning ? "" : "\n" + stack;
        Write($"{System.DateTime.Now:HH:mm:ss.f} {head}{msg}{st}\n");
    }
    static void Write(string s) { try { lock (Lock) File.AppendAllText(PathLog, s); } catch { } }
}
