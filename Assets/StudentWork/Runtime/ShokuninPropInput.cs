using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

/// <summary>
/// Team Shokunin: P3's real input. Listens for the prop label that props.py
/// reads off the webcam and hands it to the rules through HoldProp, which is
/// the only thing this component ever changes.
///
/// It is on a port of its own, 5060. bridge.py already uses the three ports
/// from 5055: 5055 for the body values, 5056 for listening to Unity, and 5057
/// for the camera preview. It only takes charge while props.py is actually sending. When
/// the packets stop, the test panel goes back to holding props up by itself,
/// so the game still plays with no camera at all.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninGame))]
public sealed class ShokuninPropInput : MonoBehaviour
{
    public const int Port = 5060;

    // props.py sends several times a second, so a gap this long means it was
    // closed or crashed, not that a packet was merely late.
    const float SilenceLimit = 1.0f;

    ShokuninGame game;
    DigiPhant.DigiPhantController tracking;
    UdpClient socket;
    float lastPacket = -1000f;
    ShokuninGame.Prop seen = ShokuninGame.Prop.None;

    /// <summary>True while props.py is running and sending labels.</summary>
    public bool IsLive => Time.unscaledTime - lastPacket < SilenceLimit;
    bool HasPropPlayer => tracking == null || tracking.performerCount != 3 ||
        tracking.IsTracked(3, Time.realtimeSinceStartup);
    public bool ControlsProps => IsLive && HasPropPlayer;

    /// <summary>What the camera currently says P3 is holding.</summary>
    public ShokuninGame.Prop Seen => seen;

    public float Score { get; private set; }

    // Added at Play rather than saved into the scene, because the scene file is
    // never committed. This way every member gets P3's input just by pulling,
    // without running a menu command or touching ShokuninGameSetup.cs.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AttachToGame()
    {
        var game = FindAnyObjectByType<ShokuninGame>();
        if (game == null)
        {
            // Only worth saying when props.py is clearly meant to be in use,
            // but there is no cheap way to know that here, and a scene without
            // the game is the usual reason nothing reacts to the props at all.
            Debug.LogWarning("[Shokunin] No 'Shokunin Game' in this scene, so P3's props are not read. " +
                             "Run DigiPhant > Shokunin > Build kitchen stage, then Add game rules.");
            return;
        }
        if (game.GetComponent<ShokuninPropInput>() == null)
            game.gameObject.AddComponent<ShokuninPropInput>();
    }

    void Awake()
    {
        game = GetComponent<ShokuninGame>();
        tracking = FindAnyObjectByType<DigiPhant.DigiPhantController>();
    }

    void OnEnable()
    {
        try
        {
            socket = new UdpClient(new IPEndPoint(IPAddress.Loopback, Port));
            Debug.Log($"[Shokunin] Listening for P3's props on port {Port}. Start props.py to use them.");
        }
        catch (SocketException e)
        {
            Debug.LogWarning($"[Shokunin] Prop input could not open port {Port}: {e.Message}");
            socket = null;
        }
    }

    void OnDisable()
    {
        socket?.Close();
        socket = null;
    }

    void Update()
    {
        ReadPackets();
        if (!ControlsProps) return;

        // The chair is a one-off action rather than something held, so it is
        // only sent when the label first turns to chair. Sending it every
        // frame would put the elephant straight back up every time it got
        // down while P3 was still lowering the picture.
        if (seen == ShokuninGame.Prop.Chair) return;

        // Sent every frame rather than only on a change, because HoldProp is
        // ignored outside cooking: a prop raised on the title screen must
        // still count once the round starts. HoldProp itself ignores a prop
        // that is already held, so this costs nothing.
        if (game.Held != seen) game.HoldProp(seen);
    }

    void ReadPackets()
    {
        if (socket == null) return;
        var from = new IPEndPoint(IPAddress.Any, 0);
        try
        {
            while (socket.Available > 0)
            {
                var json = Encoding.UTF8.GetString(socket.Receive(ref from));
                Accept(json);
            }
        }
        catch (SocketException) { }
    }

    void Accept(string json)
    {
        PropPacket packet;
        try { packet = JsonUtility.FromJson<PropPacket>(json); }
        catch (ArgumentException) { return; }
        if (packet == null || packet.version != 1 || string.IsNullOrEmpty(packet.prop)) return;
        if (!Enum.TryParse(packet.prop, true, out ShokuninGame.Prop prop)) return;

        bool wasLive = IsLive;
        lastPacket = Time.unscaledTime;
        Score = packet.score;
        if (!wasLive) Debug.Log("[Shokunin] Prop camera connected");

        if (!HasPropPlayer)
        {
            seen = ShokuninGame.Prop.None;
            return;
        }

        if (prop == seen) return;
        seen = prop;
        // Nothing on screen says what the camera saw, so without this line a
        // prop that was never recognised and one the rules ignored look the same.
        Debug.Log($"[Shokunin] Prop camera sees: {prop} ({packet.score:P0} sure)");
        if (prop == ShokuninGame.Prop.Chair) game.HoldProp(prop);
    }

    [Serializable]
    class PropPacket
    {
        public int version;
        public string prop;
        public float score;
    }
}
