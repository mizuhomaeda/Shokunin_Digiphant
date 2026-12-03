using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;

/// <summary>
/// Team Shokunin: starts props.py when Play starts and stops it when Play
/// stops, the same way DigiPhantCameraPreview starts bridge.py, so testing
/// and exhibiting need nothing more than the Play button.
///
/// It runs hidden, with no window. If props.py is already running from a
/// terminal, its packets are seen first and nothing is started, so the old
/// way of running it still works.
///
/// Like the bridge, this only happens in the Unity editor. macOS has to have
/// given Unity itself permission to use the camera.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninPropInput))]
public sealed class ShokuninPropCamera : MonoBehaviour
{
    [Tooltip("Start props.py automatically when Play starts.")]
    public bool autoStart = true;

    // Long enough for the bridge, which Unity starts after one second, to
    // have opened the camera first. Two programs reaching for the webcam at
    // the same instant is the one case where sharing it can fail.
    const float StartDelay = 2.5f;

    ShokuninPropInput input;
    Process owned;
    float startAt;
    bool attempted;
    string output = "";
    readonly object outputLock = new object();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AttachToGame()
    {
        // Found through the game rather than through ShokuninPropInput, which
        // attaches itself at this same moment and may not be there yet.
        // Adding this one brings ShokuninPropInput with it if it is missing.
        var game = FindAnyObjectByType<ShokuninGame>();
        if (game != null && game.GetComponent<ShokuninPropCamera>() == null)
            game.gameObject.AddComponent<ShokuninPropCamera>();
    }

    void Awake() => input = GetComponent<ShokuninPropInput>();

    void OnEnable()
    {
        startAt = Time.realtimeSinceStartup + StartDelay;
        attempted = false;
    }

    void Update()
    {
        if (!attempted && Time.realtimeSinceStartup >= startAt)
        {
            attempted = true;
            if (autoStart && !input.IsLive && !Application.isBatchMode) Launch();
        }

        if (owned != null && owned.HasExited)
        {
            string detail;
            lock (outputLock) detail = output;
            UnityEngine.Debug.LogWarning("[Shokunin] The prop camera (props.py) stopped. " +
                "If it says the camera could not open, give Unity camera permission in " +
                "System Settings > Privacy & Security > Camera and restart Unity.\n" + detail);
            owned.Dispose();
            owned = null;
        }
    }

    void Launch()
    {
#if UNITY_EDITOR
        string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string python = Path.Combine(project, "DigiPhantStarter/Tracking",
            Application.platform == RuntimePlatform.WindowsEditor ? ".venv/Scripts/python.exe" : ".venv/bin/python");
        string folder = Path.Combine(project, "TeamTracking/PropTraining");
        if (!File.Exists(python))
        {
            UnityEngine.Debug.LogWarning("[Shokunin] Prop camera not started: the tracking Python is not set up. " +
                                         "See Docs/MediaPipe_Setup_And_P3.md.");
            return;
        }
        if (!File.Exists(Path.Combine(folder, "props_classifier.tflite")))
        {
            UnityEngine.Debug.LogWarning("[Shokunin] Prop camera not started: no trained model. " +
                                         "See TeamTracking/PropTraining/README.md.");
            return;
        }

        try
        {
            lock (outputLock) output = "";
            // The working directory makes every argument a fixed name or a number.
            var info = new ProcessStartInfo(python,
                "-u props.py --no-preview --port " + ShokuninPropInput.Port)
            {
                WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            owned = new Process { StartInfo = info };
            owned.OutputDataReceived += Capture;
            owned.ErrorDataReceived += Capture;
            owned.Start();
            owned.BeginOutputReadLine();
            owned.BeginErrorReadLine();
            UnityEngine.Debug.Log("[Shokunin] Started the prop camera (props.py).");
        }
        catch (Exception e)
        {
            owned?.Dispose();
            owned = null;
            UnityEngine.Debug.LogWarning("[Shokunin] Prop camera could not start: " + e.Message);
        }
#endif
    }

    void Capture(object sender, DataReceivedEventArgs args)
    {
        if (args.Data == null) return;
        // MediaPipe's harmless chatter would bury the one line that matters.
        if (args.Data.Contains("clearcut") || args.Data.StartsWith("W0000") || args.Data.StartsWith("I0000")) return;
        lock (outputLock)
        {
            output += args.Data + "\n";
            if (output.Length > 3000) output = output.Substring(output.Length - 3000);
        }
    }

    void OnDisable() => Stop();
    void OnApplicationQuit() => Stop();

    void Stop()
    {
        if (owned == null) return;
        try { if (!owned.HasExited) owned.Kill(); }
        catch (InvalidOperationException) { }
        owned.Dispose();
        owned = null;
    }
}
