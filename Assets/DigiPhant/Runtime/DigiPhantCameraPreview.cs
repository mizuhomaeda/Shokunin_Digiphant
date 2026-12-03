using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace DigiPhant
{
    // MediaPipe owns camera capture; Unity displays its local JPEG preview.
    public class DigiPhantCameraPreview : MonoBehaviour
    {
        public bool autoStartBridge = true;
        [Range(0, 8)] public int cameraIndex;
        public bool showPreview = true;

        // Where the preview sits when it is drawn on its own, in the same
        // design pixels the game's display is laid out in, measured from the
        // top left corner. It used to be pinned to the top right, which is
        // where the clock and the plate counts are, so a preview left on
        // during a round covered the two numbers the players need most. Under
        // the stars on the left there is nothing to cover.
        public Vector2 previewCorner = new Vector2(60f, 206f);
        public string Status { get; private set; } = "Starting camera...";
        public bool HasLiveFrame => texture != null && Time.realtimeSinceStartup - lastFrame < 2;
        public Texture2D PreviewTexture => HasLiveFrame ? texture : null;
        DigiPhantController controller;
        UdpClient receiver;
        Process ownedBridge;
        Texture2D texture;
        float lastFrame = -1000;
        float startAfter;
        float nextRead;
        bool startAttempted;
#if UNITY_EDITOR_OSX
        Coroutine cameraStartup;
        WebCamTexture permissionProbe;
#endif
        string bridgeOutput = "";
        readonly object outputLock = new object();

        void OnEnable()
        {
            if (!Application.isPlaying || Application.isBatchMode) return;
            BeginPreview();
        }
        public void BeginPreview()
        {
            StopPreview();
            controller = GetComponent<DigiPhantController>();
            if (controller == null) { Status = "Missing elephant controls"; return; }
            try
            {
                receiver = new UdpClient(new IPEndPoint(IPAddress.Loopback, controller.port + 2));
                receiver.Client.Blocking = false;
                nextRead = 0;
                startAfter = Time.realtimeSinceStartup + 1;
                startAttempted = false;
                Status = "Connecting to camera...";
            }
            catch (Exception e) when (e is SocketException || e is ArgumentOutOfRangeException)
            { Status = "Preview could not start: " + e.Message; }
        }
        public bool AcceptJpeg(byte[] bytes, float now)
        {
            if (bytes == null || bytes.Length < 4 || bytes.Length > 60000 || bytes[0] != 0xff || bytes[1] != 0xd8) return false;
            if (texture == null) texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (!ImageConversion.LoadImage(texture, bytes, false)) return false;
            lastFrame = now;
            Status = "Live camera · mirrored";
            return true;
        }
        public void PollPreview(float now)
        {
            if (receiver == null) return;
            try
            {
                byte[] latest = null;
                var sender = new IPEndPoint(IPAddress.Loopback, 0);
                for (int i = 0; i < 32 && receiver.Available > 0; i++) latest = receiver.Receive(ref sender);
                if (latest != null) AcceptJpeg(latest, now);
            }
            catch (SocketException e) { Status = "Preview connection: " + e.Message; }
        }
        void Update()
        {
            if (receiver == null) return;
            float now = Time.realtimeSinceStartup;
            if (now >= nextRead) { PollPreview(now); nextRead = now + .08f; }
            if (!startAttempted && now >= startAfter)
            {
                startAttempted = true;
                if (autoStartBridge && !HasLiveFrame && !Application.isBatchMode)
                {
#if UNITY_EDITOR_OSX
                    cameraStartup = StartCoroutine(LaunchAfterMacCameraStartup());
#else
                    LaunchBridge();
#endif
                }
            }
            if (ownedBridge != null && ownedBridge.HasExited)
            {
                string detail;
                lock (outputLock) detail = bridgeOutput;
                Status = Application.platform == RuntimePlatform.OSXEditor
                    ? "Camera stopped. Allow Unity in System Settings > Privacy & Security > Camera, then Retry."
                    : "Camera stopped. Check camera permission or close an old tracking window, then Retry.";
                if (!string.IsNullOrWhiteSpace(detail)) UnityEngine.Debug.LogWarning("DigiPhant camera bridge: " + detail);
                ownedBridge.Dispose();
                ownedBridge = null;
            }
            else if (texture != null && !HasLiveFrame) Status = "Camera feed interrupted";
        }
#if UNITY_EDITOR_OSX
        IEnumerator LaunchAfterMacCameraStartup()
        {
            // OpenCV can give up before macOS finishes the Unity camera prompt.
            // Release Unity's temporary capture before MediaPipe opens the webcam.
            Status = "Allow Unity to access the camera if macOS asks.";
            permissionProbe = new WebCamTexture(160, 120, 10);
            permissionProbe.Play();
            float deadline = Time.realtimeSinceStartup + 15f;
            while (!HasLiveFrame && !permissionProbe.didUpdateThisFrame &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;

            ReleasePermissionProbe();
            yield return null;
            cameraStartup = null;
            if (!HasLiveFrame) LaunchBridge();
        }

        void ReleasePermissionProbe()
        {
            if (permissionProbe == null) return;
            permissionProbe.Stop();
            Destroy(permissionProbe);
            permissionProbe = null;
        }
#endif
        void LaunchBridge()
        {
#if UNITY_EDITOR
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../DigiPhantStarter/Tracking"));
            string executable = Path.Combine(folder, Application.platform == RuntimePlatform.WindowsEditor
                ? ".venv/Scripts/python.exe" : ".venv/bin/python");
            if (!File.Exists(executable) || !File.Exists(Path.Combine(folder, "pose_landmarker_full.task")))
            { Status = "Camera setup needed: follow DigiPhantStarter/README.md section 3."; return; }
            try
            {
                lock (outputLock) bridgeOutput = "";
                // WorkingDirectory makes all arguments fixed filenames or validated integers.
                var info = new ProcessStartInfo(executable,
                    "-B -u bridge.py --no-window --people " + controller.performerCount +
                    " --camera " + Mathf.Clamp(cameraIndex, 0, 8) + " --port " + controller.port)
                {
                    WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true
                };
                ownedBridge = new Process { StartInfo = info };
                ownedBridge.OutputDataReceived += CaptureOutput;
                ownedBridge.ErrorDataReceived += CaptureOutput;
                ownedBridge.Start();
                ownedBridge.BeginOutputReadLine();
                ownedBridge.BeginErrorReadLine();
                Status = "Opening webcam — allow camera access if prompted";
            }
            catch (Exception e)
            {
                ownedBridge?.Dispose(); ownedBridge = null;
                Status = "Camera launch failed: " + e.Message;
            }
#else
            Status = "Start the camera bridge on this computer.";
#endif
        }
        void CaptureOutput(object sender, DataReceivedEventArgs args)
        {
            if (args.Data == null) return;
            lock (outputLock)
            {
                bridgeOutput += args.Data + "\n";
                if (bridgeOutput.Length > 4000) bridgeOutput = bridgeOutput.Substring(bridgeOutput.Length - 4000);
            }
        }
        public void StopPreview()
        {
#if UNITY_EDITOR_OSX
            if (cameraStartup != null) StopCoroutine(cameraStartup);
            cameraStartup = null;
            ReleasePermissionProbe();
#endif
            receiver?.Close(); receiver = null;
            if (ownedBridge != null)
            {
                try { if (!ownedBridge.HasExited) ownedBridge.Kill(); }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
                ownedBridge.Dispose(); ownedBridge = null;
            }
            if (texture != null)
            {
                if (Application.isPlaying) Destroy(texture);
                else DestroyImmediate(texture);
            }
            texture = null;
            lastFrame = -1000;
        }
        void OnDisable() => StopPreview();

        void DrawPreview(Rect picture)
        {
            GUI.DrawTexture(picture, Texture2D.blackTexture, ScaleMode.StretchToFill, false);
            if (!HasLiveFrame) return;

            float scale = Mathf.Min(picture.width / texture.width, picture.height / texture.height);
            var size = new Vector2(texture.width * scale, texture.height * scale);
            var fitted = new Rect(picture.center - size * .5f, size);
            GUI.DrawTextureWithTexCoords(fitted, texture, new Rect(1f, 0f, -1f, 1f));
            if (controller != null && controller.UsesRoleZones) DrawPlayerZones(fitted);
        }

        void DrawPlayerZones(Rect picture)
        {
            // Match the bridge's buffer around each divider in the mirrored feed.
            int count = controller.performerCount;
            float buffer = picture.width * .03f;
            float width = picture.width / count;
            const float captionHeight = 20f;
            Color previous = GUI.color;
            float now = Time.realtimeSinceStartup;
            var label = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = 11
            };
            label.normal.textColor = Color.white;

            for (int i = 0; i < count; i++)
            {
                float left = picture.x + i * width;
                if (i > 0)
                {
                    GUI.color = new Color(0.05f, 0.05f, 0.08f, 0.58f);
                    GUI.DrawTexture(new Rect(left - buffer, picture.y, buffer * 2f, picture.height), Texture2D.whiteTexture);
                }

                float leftInset = i == 0 ? 0f : buffer;
                float rightInset = i == count - 1 ? 0f : buffer;
                var caption = new Rect(left + leftInset, picture.yMax - captionHeight,
                    width - leftInset - rightInset, captionHeight);
                bool seen = controller.ZoneRecentlyVisible(i + 1, now);
                string status;
                if (i == 0)
                {
                    GUI.color = new Color(0.22f, 0.08f, 0.32f, 0.92f);
                    status = !seen ? "P1 · LEFT"
                        : controller.CalibrationPending && controller.ClapPerformer == 1 ? "P1 · POSE SEEN"
                        : "P1 · CURL · SEEN";
                }
                else if (i == 1)
                {
                    GUI.color = new Color(0.08f, 0.27f, 0.63f, 0.92f);
                    status = !seen ? (count == 3 ? "P2 · MIDDLE" : "P2 · RIGHT")
                        : controller.P2NeutralPoseSeen || controller.CountVisibleFists(2, now) > 0
                            ? "P2 · FIST SEEN" : "P2 · SHOW FIST";
                }
                else
                {
                    GUI.color = new Color(0.06f, 0.40f, 0.20f, 0.92f);
                    status = seen ? "P3 · PROPS · SEEN" : "P3 · RIGHT";
                }
                GUI.DrawTexture(caption, Texture2D.whiteTexture);
                GUI.color = previous;
                GUI.Label(caption, status, label);
            }
        }

        public void DrawInline(float width)
        {
            if (!showPreview) return;
            GUILayout.Label("CAMERA PREVIEW");
            float height = Mathf.Min(width * .75f, Screen.height * .25f);
            Rect picture = GUILayoutUtility.GetRect(width, height, GUILayout.ExpandWidth(true));
            DrawPreview(picture);
            GUILayout.BeginHorizontal();
            GUILayout.Label(Status, new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 11 });
            if (GUILayout.Button("Retry", GUILayout.Width(54))) BeginPreview();
            GUILayout.EndHorizontal();
        }
        void OnGUI()
        {
            if (!showPreview || (controller != null && controller.showControls)) return;
            float width = Mathf.Clamp(Screen.width * .27f, 180, 350);
            float height = width * .75f;
            // The display is laid out against 1920x1080 and scaled to the
            // window, so the corner is scaled the same way. Taken off the
            // height alone, which is what the display's own scaling follows
            // closely enough at the shapes this game is played at.
            float scale = Screen.height / 1080f;
            var box = new Rect(previewCorner.x * scale, previewCorner.y * scale,
                               width, height + 85);
            GUI.Box(box, GUIContent.none);
            GUI.Label(new Rect(box.x + 10, box.y + 5, width - 20, 22), "CAMERA PREVIEW");
            var picture = new Rect(box.x + 8, box.y + 30, width - 16, height - 12);
            DrawPreview(picture);
            var labelStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 11 };
            GUI.Label(new Rect(box.x + 8, box.y + height + 22, width - 75, 55), Status, labelStyle);
            if (GUI.Button(new Rect(box.xMax - 62, box.y + height + 30, 54, 26), "Retry")) BeginPreview();
        }
    }
}
