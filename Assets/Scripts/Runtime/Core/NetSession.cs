using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using IronKnuckle.Data;
using UnityEngine;

namespace IronKnuckle.Core
{
    /// <summary>A fighter's build as sent over the network (parts, paint, abilities and final stats).</summary>
    [Serializable]
    public class NetLoadout
    {
        public string name = "CHALLENGER";
        public string head, torso, leftArm, rightArm, legs, core, color, skeleton;
        public int finish;
        public string special1, special2, passive;
        public RobotStats stats;

        public static NetLoadout FromSave(GameManager gm)
        {
            var s = gm.SaveData;
            return new NetLoadout
            {
                name = string.IsNullOrWhiteSpace(s.playerName) ? "CHALLENGER" : s.playerName.Trim().ToUpperInvariant(),
                head = s.equippedHeadId, torso = s.equippedTorsoId,
                leftArm = s.equippedLeftArmId, rightArm = s.equippedRightArmId,
                legs = s.equippedLegsId, core = s.equippedCoreId,
                color = s.equippedColorId, finish = s.equippedFinishIndex, skeleton = s.equippedSkeletonId,
                special1 = s.equippedSpecial1Id, special2 = s.equippedSpecial2Id, passive = s.equippedPassiveId,
                stats = gm.Progression.ComputePlayerTotalStats()
            };
        }
    }

    /// <summary>Discrete player actions sent reliably from the client to the host.</summary>
    public enum NetAction : byte
    {
        Jab = 1, Cross, LeftHook, RightHook, Uppercut, SlipLeft, SlipRight, Special1, Special2, RebootTap
    }

    [Serializable]
    internal class NetWelcome
    {
        public NetLoadout host;
        public int arena;
    }

    [Serializable]
    internal class NetHostInfo
    {
        public string name;
        public int arena;
    }

    public struct DiscoveredHost
    {
        public string name;
        public string address;
        public ArenaType arena;
        public float lastSeen;
    }

    /// <summary>
    /// Peer-to-peer UDP session for online versus. No server or account is needed: one player hosts, the other
    /// finds them on the local network (broadcast discovery) or types the host's IP address.
    ///
    /// The host runs the fight simulation. The client sends its stick, guard and button presses (presses are
    /// numbered and re-sent until acknowledged, so none are lost) and renders the snapshots the host streams back.
    /// Everything runs on the main thread by polling the socket in Update.
    /// </summary>
    public class NetSession : MonoBehaviour
    {
        public const int Port = 47777;
        private const byte PktDiscover = 1, PktDiscoverReply = 2, PktHello = 3, PktWelcome = 4, PktInput = 5, PktSnapshot = 6, PktBye = 7;
        private const float TimeoutSeconds = 6f;
        private static readonly byte[] Magic = { (byte)'I', (byte)'K', 2 };

        public enum Role { None, Host, Client }

        public static NetSession Instance { get; private set; }

        public Role CurrentRole { get; private set; } = Role.None;
        public bool IsHost => CurrentRole == Role.Host;
        public bool IsClient => CurrentRole == Role.Client;
        /// <summary>Handshake finished and a match can be (or is being) played.</summary>
        public bool IsConnected { get; private set; }
        public bool ConnectionLost { get; private set; }
        public string Status { get; private set; } = "";

        public NetLoadout LocalLoadout { get; private set; }
        public NetLoadout RemoteLoadout { get; private set; }
        public ArenaType Arena { get; private set; }

        public readonly List<DiscoveredHost> Discovered = new List<DiscoveredHost>();

        /// <summary>Raised once when both sides know each other's robots; the arena should load now.</summary>
        public event Action OnMatchReady;

        // ---- host side: what the remote player is doing
        public Vector2 RemoteMove { get; private set; }
        public bool RemoteGuard { get; private set; }
        private readonly Queue<NetAction> remoteActions = new Queue<NetAction>();
        private ushort lastProcessedActionId;

        // ---- client side: newest snapshot from the host
        private byte[] latestSnapshot;
        private bool snapshotFresh;
        private readonly List<KeyValuePair<ushort, NetAction>> pendingActions = new List<KeyValuePair<ushort, NetAction>>();
        private ushort nextActionId = 1;
        private Vector2 localMove;
        private bool localGuard;
        private float inputSendTimer;

        private UdpClient udp;
        private IPEndPoint remoteEp;
        private float lastReceiveTime;
        private float helloTimer;
        private float discoveryTimer;
        private bool discovering;

        public static NetSession Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("[NetSession]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<NetSession>();
            return Instance;
        }

        private void OnDestroy()
        {
            CloseSocket();
            if (Instance == this) Instance = null;
        }

        private void OnApplicationQuit() => Shutdown();

        // ------------------------------------------------------------------ public API

        public bool StartHost(NetLoadout me, ArenaType arena)
        {
            Shutdown();
            try
            {
                udp = new UdpClient(AddressFamily.InterNetwork);
                udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, Port));
                udp.EnableBroadcast = true;
            }
            catch (Exception e)
            {
                Status = "Could not open port " + Port + ": " + e.Message;
                CloseSocket();
                return false;
            }
            CurrentRole = Role.Host;
            LocalLoadout = me;
            Arena = arena;
            Status = "Waiting for a challenger on " + string.Join(" / ", LocalAddresses()) + "  (port " + Port + ")";
            return true;
        }

        /// <summary>Starts listening for hosts on the local network. Results appear in <see cref="Discovered"/>.</summary>
        public bool StartDiscovery(NetLoadout me)
        {
            if (!EnsureClientSocket()) return false;
            LocalLoadout = me;
            discovering = true;
            discoveryTimer = 0f;
            Status = "Searching the local network...";
            return true;
        }

        public bool StartJoin(string address, NetLoadout me)
        {
            if (!IPAddress.TryParse(address.Trim(), out var ip))
            {
                try
                {
                    var entries = Dns.GetHostAddresses(address.Trim());
                    ip = Array.Find(entries, a => a.AddressFamily == AddressFamily.InterNetwork);
                }
                catch { ip = null; }
            }
            if (ip == null)
            {
                Status = "Invalid address: " + address;
                return false;
            }
            if (!EnsureClientSocket()) return false;
            discovering = false;
            CurrentRole = Role.Client;
            LocalLoadout = me;
            remoteEp = new IPEndPoint(ip, Port);
            helloTimer = 0f;
            lastReceiveTime = Time.unscaledTime;
            Status = "Connecting to " + ip + "...";
            return true;
        }

        public void Shutdown()
        {
            if (udp != null && remoteEp != null && IsConnected)
            {
                try { Send(new[] { PktBye }); } catch { /* best effort */ }
            }
            CloseSocket();
            CurrentRole = Role.None;
            IsConnected = false;
            ConnectionLost = false;
            discovering = false;
            remoteEp = null;
            RemoteLoadout = null;
            remoteActions.Clear();
            pendingActions.Clear();
            Discovered.Clear();
            latestSnapshot = null;
            snapshotFresh = false;
            lastProcessedActionId = 0;
            nextActionId = 1;
            Status = "";
        }

        // ---- client gameplay
        public void SetLocalMove(Vector2 move) => localMove = Vector2.ClampMagnitude(move, 1f);
        public void SetLocalGuard(bool held) => localGuard = held;

        public void SendAction(NetAction action)
        {
            if (!IsClient) return;
            pendingActions.Add(new KeyValuePair<ushort, NetAction>(nextActionId++, action));
            inputSendTimer = 0f; // send right away
        }

        /// <summary>Client: returns the newest snapshot payload once (null if nothing new arrived).</summary>
        public byte[] TakeSnapshot()
        {
            if (!snapshotFresh) return null;
            snapshotFresh = false;
            return latestSnapshot;
        }

        // ---- host gameplay
        public bool TryDequeueRemoteAction(out NetAction action)
        {
            if (remoteActions.Count > 0)
            {
                action = remoteActions.Dequeue();
                return true;
            }
            action = 0;
            return false;
        }

        /// <summary>Host: streams one simulation snapshot (also acknowledges the client's actions).</summary>
        public void SendSnapshot(byte[] payload)
        {
            if (!IsHost || !IsConnected) return;
            var buf = new byte[payload.Length + 3];
            buf[0] = PktSnapshot;
            buf[1] = (byte)(lastProcessedActionId & 0xff);
            buf[2] = (byte)(lastProcessedActionId >> 8);
            Buffer.BlockCopy(payload, 0, buf, 3, payload.Length);
            Send(buf);
        }

        public static List<string> LocalAddresses()
        {
            var list = new List<string>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork) list.Add(ua.Address.ToString());
                    }
                }
            }
            catch { /* some platforms restrict interface enumeration */ }
            if (list.Count == 0) list.Add("127.0.0.1");
            return list;
        }

        // ------------------------------------------------------------------ socket plumbing

        private bool EnsureClientSocket()
        {
            if (udp != null && CurrentRole != Role.Host) return true;
            Shutdown();
            try
            {
                udp = new UdpClient(0, AddressFamily.InterNetwork) { EnableBroadcast = true };
            }
            catch (Exception e)
            {
                Status = "Network unavailable: " + e.Message;
                CloseSocket();
                return false;
            }
            return true;
        }

        private void CloseSocket()
        {
            if (udp == null) return;
            try { udp.Close(); } catch { /* ignore */ }
            udp = null;
        }

        private void Send(byte[] payload, IPEndPoint to = null)
        {
            if (udp == null) return;
            var target = to ?? remoteEp;
            if (target == null) return;
            var buf = new byte[payload.Length + Magic.Length];
            Buffer.BlockCopy(Magic, 0, buf, 0, Magic.Length);
            Buffer.BlockCopy(payload, 0, buf, Magic.Length, payload.Length);
            try { udp.Send(buf, buf.Length, target); }
            catch (Exception e) { Status = "Send failed: " + e.Message; }
        }

        private static byte[] Json(byte type, object obj)
        {
            var body = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(obj));
            var buf = new byte[body.Length + 1];
            buf[0] = type;
            Buffer.BlockCopy(body, 0, buf, 1, body.Length);
            return buf;
        }

        private static T FromJson<T>(byte[] data, int offset)
        {
            return JsonUtility.FromJson<T>(System.Text.Encoding.UTF8.GetString(data, offset, data.Length - offset));
        }

        private void Update()
        {
            if (udp == null) return;
            float now = Time.unscaledTime;

            // receive everything waiting
            int guard = 0;
            while (udp != null && guard++ < 64)
            {
                byte[] data;
                IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                try
                {
                    if (udp.Available <= 0) break;
                    data = udp.Receive(ref from);
                }
                catch (SocketException) { break; } // e.g. ICMP port unreachable on Windows; keep going
                catch (ObjectDisposedException) { return; }
                if (data.Length < Magic.Length + 1 || data[0] != Magic[0] || data[1] != Magic[1] || data[2] != Magic[2]) continue;
                Handle(data, Magic.Length, from, now);
            }

            if (discovering)
            {
                discoveryTimer -= Time.unscaledDeltaTime;
                if (discoveryTimer <= 0f)
                {
                    discoveryTimer = 1f;
                    Send(new[] { PktDiscover }, new IPEndPoint(IPAddress.Broadcast, Port));
                }
                Discovered.RemoveAll(h => now - h.lastSeen > 4f);
            }

            if (IsClient && !IsConnected)
            {
                helloTimer -= Time.unscaledDeltaTime;
                if (helloTimer <= 0f)
                {
                    helloTimer = 0.5f;
                    Send(Json(PktHello, LocalLoadout));
                }
                if (now - lastReceiveTime > 10f) Status = "No answer from host yet. Same Wi-Fi? Port " + Port + " open?";
            }

            if (IsClient && IsConnected)
            {
                inputSendTimer -= Time.unscaledDeltaTime;
                if (inputSendTimer <= 0f)
                {
                    inputSendTimer = 1f / 30f;
                    SendInputPacket();
                }
            }

            if (IsConnected && !ConnectionLost && now - lastReceiveTime > TimeoutSeconds)
            {
                ConnectionLost = true;
                Status = "Connection lost";
            }
        }

        private void SendInputPacket()
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(PktInput);
                w.Write(localMove.x);
                w.Write(localMove.y);
                w.Write(localGuard);
                int n = Mathf.Min(pendingActions.Count, 16);
                w.Write((byte)n);
                for (int i = 0; i < n; i++)
                {
                    w.Write(pendingActions[i].Key);
                    w.Write((byte)pendingActions[i].Value);
                }
                Send(ms.ToArray());
            }
        }

        private void Handle(byte[] d, int o, IPEndPoint from, float now)
        {
            byte type = d[o];
            switch (type)
            {
                case PktDiscover:
                    if (IsHost && !IsConnected)
                    {
                        Send(Json(PktDiscoverReply, new NetHostInfo { name = LocalLoadout != null ? LocalLoadout.name : "HOST", arena = (int)Arena }), from);
                    }
                    break;

                case PktDiscoverReply:
                    if (discovering)
                    {
                        var info = FromJson<NetHostInfo>(d, o + 1);
                        string addr = from.Address.ToString();
                        int idx = Discovered.FindIndex(h => h.address == addr);
                        var entry = new DiscoveredHost { name = info.name, address = addr, arena = (ArenaType)info.arena, lastSeen = now };
                        if (idx >= 0) Discovered[idx] = entry; else Discovered.Add(entry);
                    }
                    break;

                case PktHello:
                    if (IsHost)
                    {
                        if (IsConnected && remoteEp != null && !remoteEp.Equals(from)) break; // already have an opponent
                        bool first = !IsConnected;
                        remoteEp = from;
                        RemoteLoadout = FromJson<NetLoadout>(d, o + 1);
                        lastReceiveTime = now;
                        Send(Json(PktWelcome, new NetWelcome { host = LocalLoadout, arena = (int)Arena }));
                        if (first)
                        {
                            IsConnected = true;
                            Status = RemoteLoadout.name + " joined!";
                            OnMatchReady?.Invoke();
                        }
                    }
                    break;

                case PktWelcome:
                    if (IsClient && !IsConnected)
                    {
                        var wel = FromJson<NetWelcome>(d, o + 1);
                        RemoteLoadout = wel.host;
                        Arena = (ArenaType)wel.arena;
                        lastReceiveTime = now;
                        IsConnected = true;
                        Status = "Connected to " + RemoteLoadout.name;
                        OnMatchReady?.Invoke();
                    }
                    break;

                case PktInput:
                    if (IsHost && IsConnected && from.Equals(remoteEp))
                    {
                        lastReceiveTime = now;
                        using (var r = new BinaryReader(new MemoryStream(d, o + 1, d.Length - o - 1)))
                        {
                            RemoteMove = new Vector2(r.ReadSingle(), r.ReadSingle());
                            RemoteGuard = r.ReadBoolean();
                            int n = r.ReadByte();
                            for (int i = 0; i < n; i++)
                            {
                                ushort id = r.ReadUInt16();
                                var act = (NetAction)r.ReadByte();
                                // ids wrap at 65535; treat anything "ahead" within half the range as new
                                if ((ushort)(id - lastProcessedActionId) != 0 && (ushort)(id - lastProcessedActionId) < 32768)
                                {
                                    remoteActions.Enqueue(act);
                                    lastProcessedActionId = id;
                                }
                            }
                        }
                    }
                    break;

                case PktSnapshot:
                    if (IsClient && IsConnected)
                    {
                        lastReceiveTime = now;
                        ushort ack = (ushort)(d[o + 1] | (d[o + 2] << 8));
                        pendingActions.RemoveAll(p => (ushort)(ack - p.Key) < 32768);
                        int len = d.Length - o - 3;
                        if (latestSnapshot == null || latestSnapshot.Length != len) latestSnapshot = new byte[len];
                        Buffer.BlockCopy(d, o + 3, latestSnapshot, 0, len);
                        snapshotFresh = true;
                    }
                    break;

                case PktBye:
                    if (IsConnected && remoteEp != null && from.Equals(remoteEp))
                    {
                        ConnectionLost = true;
                        Status = "Opponent left the match";
                    }
                    break;
            }
        }
    }
}
