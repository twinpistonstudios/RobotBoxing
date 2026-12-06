using Cysharp.Threading.Tasks;
using Effekseer;
using NaughtyAttributes;
using UnityEngine;

namespace IronKnuckle.Combat
{
    /// <summary>
    /// Effekseer-driven combat effects layered on top of the particle sparks: impact rings, guard shock waves,
    /// knockout blast and special-move beams. Effects are looked up in Resources/Effects (see CombatFxSetup);
    /// anything missing is skipped silently so the game also runs without the Effekseer render feature.
    /// </summary>
    public class CombatFx : MonoBehaviour
    {
        private static CombatFx instance;
        public static CombatFx Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("[CombatFx]");
                    instance = go.AddComponent<CombatFx>();
                }
                return instance;
            }
        }

        [BoxGroup("Effects")] public EffekseerEffectAsset ring;
        [BoxGroup("Effects")] public EffekseerEffectAsset wave;
        [BoxGroup("Effects")] public EffekseerEffectAsset beam;
        [BoxGroup("Effects")] public EffekseerEffectAsset burst;

        [BoxGroup("Tuning"), Range(0.2f, 3f)] public float scale = 1f;

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            if (ring == null) ring = Resources.Load<EffekseerEffectAsset>("Effects/Fx_Ring");
            if (wave == null) wave = Resources.Load<EffekseerEffectAsset>("Effects/Fx_Wave");
            if (beam == null) beam = Resources.Load<EffekseerEffectAsset>("Effects/Fx_Beam");
            if (burst == null) burst = Resources.Load<EffekseerEffectAsset>("Effects/Fx_Burst");
        }

        private EffekseerHandle? Play(EffekseerEffectAsset asset, Vector3 pos, Color color, float size, Quaternion? rot = null)
        {
            if (asset == null) return null;
            var h = EffekseerSystem.PlayEffect(asset, pos);
            h.SetScale(Vector3.one * size * scale);
            h.SetAllColor(color);
            if (rot.HasValue) h.SetRotation(rot.Value);
            return h;
        }

        /// <summary>Clean hit: a flash, and on heavy hits an expanding ring facing the camera.</summary>
        public void Hit(Vector3 pos, Color color, bool heavy)
        {
            Play(burst, pos, color, heavy ? 1.3f : 0.8f);
            if (heavy) Ring(pos, color, 1.1f);
        }

        public void Block(Vector3 pos, bool guardBreak)
        {
            Ring(pos, guardBreak ? new Color(1f, 0.3f, 0.2f) : new Color(0.55f, 0.8f, 1f), guardBreak ? 1.6f : 0.8f);
            if (guardBreak) Play(wave, pos, Color.white, 1f);
        }

        public void Parry(Vector3 pos)
        {
            Ring(pos, new Color(0.3f, 1f, 0.95f), 1.3f);
            Play(burst, pos, new Color(0.3f, 1f, 0.95f), 1f);
        }

        /// <summary>Special-move strike: beam along the punch direction plus a big ring.</summary>
        public void Special(Vector3 pos, Vector3 fromAttacker, Color color)
        {
            Vector3 dir = pos - fromAttacker;
            dir.y = 0f;
            var rot = dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir.normalized) : Quaternion.identity;
            Play(beam, pos, color, 1f, rot);
            Ring(pos, color, 1.6f);
        }

        /// <summary>Knockout blast. Uses UniTask so the three stages stay in sync even during slow motion.</summary>
        public void Knockout(Vector3 pos)
        {
            KnockoutSequence(pos).Forget();
        }

        private async UniTaskVoid KnockoutSequence(Vector3 pos)
        {
            var token = this.GetCancellationTokenOnDestroy();
            var gold = new Color(1f, 0.8f, 0.3f);
            Play(burst, pos, gold, 2.2f);
            Ring(pos, gold, 2.2f);
            await UniTask.Delay(180, DelayType.UnscaledDeltaTime, cancellationToken: token);
            Play(wave, pos, Color.white, 2.4f);
            await UniTask.Delay(260, DelayType.UnscaledDeltaTime, cancellationToken: token);
            Ring(pos, new Color(1f, 0.45f, 0.15f), 3.2f);
        }

        private void Ring(Vector3 pos, Color color, float size)
        {
            Play(ring, pos, color, size);
        }

        [Button("Test: heavy hit")]
        private void TestHit() => Hit(Vector3.up, new Color(1f, 0.6f, 0.2f), true);

        [Button("Test: knockout")]
        private void TestKnockout() => Knockout(Vector3.up);
    }
}
