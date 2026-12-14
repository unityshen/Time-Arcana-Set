using System;
using UnityEngine;

namespace ChaosFlame
{
    public sealed class ChronoStopEffect : MonoBehaviour
    {
        private static AudioClip attack, release, tick;
        private AudioSource sound;
        private Player caster,partner;
        internal bool Paired=>partner!=null;
        internal Vector3 OtherOrigin {get;private set;}
        internal bool EchoCast {get;private set;}
        private ChronoPalettePass screen;
        private RainbowTrailController afterimages;
        private float began, ended, nextTick;
        internal bool Releasing { get; private set; }
        internal Vector3 WaveOrigin { get; private set; }
        internal float Age { get { return (Time.time - (Releasing ? ended : began)) * (EchoCast ? .5f : 1f); } }

        internal void StartEffect(Player owner,Player other=null,bool echoCast=false)
        {
            caster=owner;partner=other;EchoCast=echoCast;
            began = Time.time;
            nextTick = began + 1f;
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0f;
            if (SoundManager.Instance != null && SoundManager.Instance.masterMixer != null)
            {
                var groups = SoundManager.Instance.masterMixer.FindMatchingGroups("Master/SFX/Game");
                if (groups.Length > 0) sound.outputAudioMixerGroup = groups[0];
            }
            if (attack == null)
            {
                attack = Synthesize(0, 0.85f);
                release = Synthesize(1, 0.51f);
                tick = Synthesize(2, 0.14f);
            }
            Play(attack, EchoCast?.70f:.52f);
            BindCamera();

            // Multicolor afterimages (cyan/emerald/blue/violet) while caster moves during Time Stop.
            if(!EchoCast)afterimages = RainbowTrailController.Attach(caster, 0.055f, 0.24f);
            ArcanaPulse(true);
        }

        private void ArcanaPulse(bool opening)
        {
            if (caster == null) return;
            WaveOrigin = caster.transform.position + Vector3.up * 0.45f;
            PulseAt(WaveOrigin,opening);
            if(Paired){
                OtherOrigin=partner.transform.position+Vector3.up*.45f;
                PulseAt(OtherOrigin,opening);
            }
            CameraController.ShakeCamera(opening ? 0.23f : 0.14f);
        }
        private static void PulseAt(Vector3 point,bool opening){
            PoolManager.GetPoolItem<AnimEffect>("ChaosPortal")?.Play(point,
                opening ? "Depart" : "Spawn", 0f, default(Vector2), opening ? 1.25f : 1.45f, 1f);
            PoolManager.GetPoolItem<ParticleEffect>("ChaosLightningBurst")?.Emit(opening ? 4 : 2, point);
            ChaosBurst.Spawn(point, opening ? 7 : 4);
        }

        internal void FinishEffect()
        {
            Releasing = true;
            ended = Time.time;
            if (afterimages != null) { afterimages.StopAndDestroy(); afterimages = null; }
            ArcanaPulse(false);
            Play(release, 0.45f);
        }

        private void BindCamera()
        {
            var camera = Camera.main;
            if (camera == null || (screen != null && screen.gameObject == camera.gameObject)) return;
            DetachCamera();
            screen = camera.GetComponent<ChronoPalettePass>() ?? camera.gameObject.AddComponent<ChronoPalettePass>();
            screen.Owner = this;
        }

        private void DetachCamera()
        {
            if (screen != null && screen.Owner == this)
            {
                screen.Owner = null;
                Destroy(screen);
            }
            screen = null;
        }

        private void Update()
        {
            if (Releasing)
            {
                if (Age > 0.58f) Destroy(gameObject);
            }
            else
            {
                BindCamera();
                if (Time.time >= nextTick && (EchoCast || ChaosTimeStop.Remaining > 0.1f))
                {
                    nextTick += 1f;
                    Play(tick, EchoCast?.40f:.22f);
                }
            }
        }

        private void OnDestroy() { if (afterimages != null) { afterimages.StopAndDestroy(); afterimages = null; } DetachCamera(); }

        private void Play(AudioClip clip, float volume)
        {
            if (!SoundManager.muteAudio && sound != null && clip != null) sound.PlayOneShot(clip, volume);
        }

        // Original metallic impulse, falling sub-bass, and a separate upward release sweep.
        private static AudioClip Synthesize(int kind, float duration)
        {
            const int hz = 22050;
            int count = Mathf.RoundToInt(duration * hz);
            var samples = new float[count];
            double phase = 0, whine = 0;
            uint seed = 42711;
            for (int i = 0; i < count; i++)
            {
                double t = (double)i / hz, u = t / duration;
                seed = unchecked(seed * 1664525u + 1013904223u);
                double noise = (seed / (double)uint.MaxValue) * 2.0 - 1.0;
                double freq = kind == 1 ? 48 + 530 * u * u : 34 + 340 * Math.Exp(-9 * t);
                phase += 2 * Math.PI * freq / hz;
                whine += 2 * Math.PI * (kind == 1 ? 1300 - 420 * u : 420 + 1600 * Math.Exp(-5 * t)) / hz;
                double metal = Math.Sin(whine + 1.9 * Math.Sin(1.39 * whine));
                double value = kind == 2
                    ? (0.60 * Math.Sin(t * 2 * Math.PI * 1260) + 0.4 * noise) * Math.Exp(-44 * t)
                    : 0.62 * Math.Sin(phase) * Math.Exp(-2.8 * t) + 0.22 * metal * Math.Exp(-6 * t)
                        + 0.18 * noise * Math.Exp(-30 * t);
                double env = Math.Min(t / 0.004, 1.0) * Math.Min((duration - t) / 0.07, 1.0);
                samples[i] = (float)(value * env);
            }
            var clip = AudioClip.Create("Chaos clock " + kind, count, 1, hz, false);
            clip.SetData(samples, 0);
            return clip;
        }

    }
}
