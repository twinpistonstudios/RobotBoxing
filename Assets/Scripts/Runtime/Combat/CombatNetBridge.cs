using System.Collections.Generic;
using System.IO;
using IronKnuckle.Core;
using IronKnuckle.Data;
using UnityEngine;

namespace IronKnuckle.Combat
{
    /// <summary>Everything a remote screen needs to draw one fighter.</summary>
    public struct NetFighterState
    {
        public Vector3 position;
        public float yaw;
        public FighterState state;
        public PunchType punch;
        public float progress, duration;
        public float hp, stamina, guard, overdrive;
        public int combo, knockdowns;
        public bool overheated;
        public Vector3 velocity;

        public void Write(BinaryWriter w)
        {
            w.Write(position.x); w.Write(position.z); w.Write(yaw);
            w.Write((byte)state); w.Write((byte)punch);
            w.Write(progress); w.Write(duration);
            w.Write(hp); w.Write(stamina); w.Write(guard); w.Write(overdrive);
            w.Write((byte)Mathf.Clamp(combo, 0, 255)); w.Write((byte)Mathf.Clamp(knockdowns, 0, 255));
            w.Write(overheated);
            w.Write(velocity.x); w.Write(velocity.z);
        }

        public static NetFighterState Read(BinaryReader r)
        {
            var s = new NetFighterState();
            float x = r.ReadSingle(), z = r.ReadSingle();
            s.position = new Vector3(x, 0f, z);
            s.yaw = r.ReadSingle();
            s.state = (FighterState)r.ReadByte();
            s.punch = (PunchType)r.ReadByte();
            s.progress = r.ReadSingle(); s.duration = r.ReadSingle();
            s.hp = r.ReadSingle(); s.stamina = r.ReadSingle(); s.guard = r.ReadSingle(); s.overdrive = r.ReadSingle();
            s.combo = r.ReadByte(); s.knockdowns = r.ReadByte();
            s.overheated = r.ReadBoolean();
            float vx = r.ReadSingle(), vz = r.ReadSingle();
            s.velocity = new Vector3(vx, 0f, vz);
            return s;
        }
    }

    /// <summary>
    /// Connects a running fight to <see cref="NetSession"/>.
    ///  Host:   applies the remote player's input to the opponent fighter and streams snapshots + events.
    ///  Client: drives both fighters from snapshots and replays hit effects, banners and the result.
    /// In both cases the local player's robot is <see cref="CombatManager.playerFighter"/>.
    /// </summary>
    public class CombatNetBridge : MonoBehaviour
    {
        private enum Evt : byte { Hit = 1, Whiff = 2, Banner = 3, Result = 4, Overheat = 5, Knockdown = 6 }

        private struct PendingEvent
        {
            public ushort id;
            public byte[] data;
        }

        private CombatManager manager;
        private NetSession net;

        // host
        private readonly List<PendingEvent> recentEvents = new List<PendingEvent>();
        private ushort nextEventId = 1;
        private float snapshotTimer;

        // client
        private ushort lastEventSeen;
        private NetFighterState targetHost, targetClient;
        private bool haveSnapshot;
        private bool resultShown;

        public bool IsHost => net != null && net.IsHost;
        public bool IsClient => net != null && net.IsClient;

        public void Bind(CombatManager m, NetSession session)
        {
            manager = m;
            net = session;
            if (IsHost)
            {
                manager.playerFighter.OnAttackLanded += (a, d, p, r) => QueueHit(a, p, r);
                manager.opponentFighter.OnAttackLanded += (a, d, p, r) => QueueHit(a, p, r);
                manager.playerFighter.OnAttackWhiffed += (a, p) => QueueSimple(Evt.Whiff, a == manager.playerFighter, (byte)p);
                manager.opponentFighter.OnAttackWhiffed += (a, p) => QueueSimple(Evt.Whiff, a == manager.playerFighter, (byte)p);
                manager.playerFighter.OnOverheated += f => QueueSimple(Evt.Overheat, true, 0);
                manager.opponentFighter.OnOverheated += f => QueueSimple(Evt.Overheat, false, 0);
                manager.playerFighter.OnKnockedDown += f => QueueSimple(Evt.Knockdown, true, 0);
                manager.opponentFighter.OnKnockedDown += f => QueueSimple(Evt.Knockdown, false, 0);
            }
        }

        // ------------------------------------------------------------------ host

        public void QueueBanner(string text, float duration)
        {
            if (!IsHost) return;
            Queue(w =>
            {
                w.Write((byte)Evt.Banner);
                w.Write(text ?? "");
                w.Write(duration);
            });
        }

        public void QueueResult(bool hostWon, bool byKO)
        {
            if (!IsHost) return;
            Queue(w =>
            {
                w.Write((byte)Evt.Result);
                w.Write(hostWon);
                w.Write(byKO);
            });
        }

        private void QueueHit(FighterController attacker, PunchType punch, HitResolution res)
        {
            bool hostAttacked = attacker == manager.playerFighter;
            Queue(w =>
            {
                w.Write((byte)Evt.Hit);
                w.Write(hostAttacked);
                w.Write((byte)punch);
                byte flags = 0;
                if (res.wasBlocked) flags |= 1;
                if (res.wasParried) flags |= 2;
                if (res.wasDodged) flags |= 4;
                if (res.wasCrit) flags |= 8;
                if (res.wasCounter) flags |= 16;
                if (res.brokeGuard) flags |= 32;
                w.Write(flags);
                w.Write(res.finalDamage);
            });
        }

        private void QueueSimple(Evt type, bool hostSide, byte arg)
        {
            Queue(w =>
            {
                w.Write((byte)type);
                w.Write(hostSide);
                w.Write(arg);
            });
        }

        private void Queue(System.Action<BinaryWriter> write)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                write(w);
                recentEvents.Add(new PendingEvent { id = nextEventId++, data = ms.ToArray() });
            }
            // the last 24 events ride along with every snapshot, so a lost packet never loses an event
            if (recentEvents.Count > 24) recentEvents.RemoveAt(0);
        }

        private void HostUpdate()
        {
            var remote = manager.opponentFighter;
            if (manager.MatchActive && !manager.IsInputLocked)
            {
                remote.SetMoveDirection(new Vector3(net.RemoteMove.x, 0f, net.RemoteMove.y));
                remote.SetGuardHeld(net.RemoteGuard);
                while (net.TryDequeueRemoteAction(out var a)) ApplyRemoteAction(remote, a);
            }
            else
            {
                remote.SetMoveDirection(Vector3.zero);
                while (net.TryDequeueRemoteAction(out _)) { }
            }

            snapshotTimer -= Time.unscaledDeltaTime;
            if (snapshotTimer > 0f) return;
            snapshotTimer = 1f / 30f;

            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                byte flags = 0;
                if (manager.MatchActive) flags |= 1;
                if (manager.MatchOver) flags |= 2;
                w.Write(flags);
                w.Write((byte)manager.CurrentRound);
                w.Write(manager.RoundTimer);
                manager.playerFighter.CaptureNetState().Write(w);
                manager.opponentFighter.CaptureNetState().Write(w);
                w.Write((byte)recentEvents.Count);
                foreach (var e in recentEvents)
                {
                    w.Write(e.id);
                    w.Write((ushort)e.data.Length);
                    w.Write(e.data);
                }
                net.SendSnapshot(ms.ToArray());
            }
        }

        private static void ApplyRemoteAction(FighterController f, NetAction a)
        {
            switch (a)
            {
                case NetAction.Jab: f.PressPunch(PunchType.LeftJab); break;
                case NetAction.Cross: f.PressPunch(PunchType.RightCross); break;
                case NetAction.LeftHook: f.PressPunch(PunchType.LeftHook); break;
                case NetAction.RightHook: f.PressPunch(PunchType.RightHook); break;
                case NetAction.Uppercut: f.PressPunch(PunchType.Uppercut); break;
                case NetAction.SlipLeft: f.TrySlip(true); break;
                case NetAction.SlipRight: f.TrySlip(false); break;
                case NetAction.Special1: f.TryStartPunch(PunchType.Special1); break;
                case NetAction.Special2: f.TryStartPunch(PunchType.Special2); break;
            }
        }

        // ------------------------------------------------------------------ client

        private void ClientUpdate()
        {
            var payload = net.TakeSnapshot();
            if (payload != null) ReadSnapshot(payload);
            if (!haveSnapshot) return;

            float dt = Time.unscaledDeltaTime;
            // host fighter is our opponent; our own robot is the host's "opponent"
            manager.opponentFighter.ApplyNetState(targetHost, dt);
            manager.playerFighter.ApplyNetState(targetClient, dt);
        }

        private void ReadSnapshot(byte[] payload)
        {
            using (var r = new BinaryReader(new MemoryStream(payload)))
            {
                byte flags = r.ReadByte();
                int round = r.ReadByte();
                float timer = r.ReadSingle();
                targetHost = NetFighterState.Read(r);
                targetClient = NetFighterState.Read(r);
                manager.ClientSync(round, timer, (flags & 1) != 0);
                if (!haveSnapshot)
                {
                    haveSnapshot = true;
                    manager.opponentFighter.ApplyNetState(targetHost, 1f);
                    manager.playerFighter.ApplyNetState(targetClient, 1f);
                }

                int count = r.ReadByte();
                for (int i = 0; i < count; i++)
                {
                    ushort id = r.ReadUInt16();
                    int len = r.ReadUInt16();
                    byte[] data = r.ReadBytes(len);
                    if ((ushort)(id - lastEventSeen) == 0 || (ushort)(id - lastEventSeen) >= 32768) continue;
                    lastEventSeen = id;
                    PlayEvent(data);
                }
            }
        }

        private void PlayEvent(byte[] data)
        {
            using (var r = new BinaryReader(new MemoryStream(data)))
            {
                var type = (Evt)r.ReadByte();
                switch (type)
                {
                    case Evt.Hit:
                    {
                        bool hostAttacked = r.ReadBoolean();
                        var punch = (PunchType)r.ReadByte();
                        byte f = r.ReadByte();
                        var res = new HitResolution
                        {
                            wasBlocked = (f & 1) != 0, wasParried = (f & 2) != 0, wasDodged = (f & 4) != 0,
                            wasCrit = (f & 8) != 0, wasCounter = (f & 16) != 0, brokeGuard = (f & 32) != 0,
                            finalDamage = r.ReadSingle()
                        };
                        var attacker = hostAttacked ? manager.opponentFighter : manager.playerFighter;
                        var defender = hostAttacked ? manager.playerFighter : manager.opponentFighter;
                        if (!res.wasDodged && !res.wasParried)
                        {
                            Vector3 dir = defender.transform.position - attacker.transform.position;
                            dir.y = 0f;
                            float impact = CombatCalculator.GetPunchBaseMultiplier(punch) * 0.55f * (res.wasBlocked ? 0.35f : 1f);
                            defender.Visuals?.ApplyImpact(dir.normalized, impact, punch);
                            defender.Visuals?.TriggerHitFlash(res.wasBlocked ? 0.35f : 1f);
                        }
                        manager.PlayHitFeedback(attacker, defender, punch, res);
                        break;
                    }
                    case Evt.Whiff:
                    {
                        bool hostSide = r.ReadBoolean();
                        var punch = (PunchType)r.ReadByte();
                        manager.PlayWhiffFeedback(hostSide ? manager.opponentFighter : manager.playerFighter, punch);
                        break;
                    }
                    case Evt.Overheat:
                    {
                        bool hostSide = r.ReadBoolean();
                        manager.PlayOverheatFeedback(hostSide ? manager.opponentFighter : manager.playerFighter);
                        break;
                    }
                    case Evt.Knockdown:
                        manager.PlayKnockdownFeedback();
                        break;
                    case Evt.Banner:
                    {
                        string text = r.ReadString();
                        float dur = r.ReadSingle();
                        manager.fightHUD?.ShowBanner(text, dur);
                        break;
                    }
                    case Evt.Result:
                    {
                        bool hostWon = r.ReadBoolean();
                        bool byKO = r.ReadBoolean();
                        if (!resultShown)
                        {
                            resultShown = true;
                            manager.ClientFinish(!hostWon, byKO);
                        }
                        break;
                    }
                }
            }
        }

        private void Update()
        {
            if (manager == null || net == null) return;
            if (net.ConnectionLost)
            {
                manager.HandleConnectionLost(net.Status);
                enabled = false;
                return;
            }
            if (IsHost) HostUpdate();
            else if (IsClient) ClientUpdate();
        }
    }
}
