using UnityEngine;

namespace Lunhui
{
    /// <summary>
    /// Procedural combat one-shots. The project ships no audio assets, so every
    /// clip is synthesised once at boot into a tiny PCM buffer (no files, no
    /// streaming, no allocation after Init).
    /// </summary>
    public sealed class CombatAudio : MonoBehaviour
    {
        private const int SampleRate = 22050;
        public static CombatAudio Instance { get; private set; }

        private AudioSource source;
        private AudioClip hit, heavy, cast, chime, levelUp, shieldBreak, summoned, crit, roar;

        public static void Ensure(Transform parent)
        {
            if (Instance != null) return;
            var go = new GameObject("Combat Audio");
            go.transform.SetParent(parent, false);
            Instance = go.AddComponent<CombatAudio>();
            Instance.Init();
        }

        private void Init()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.volume = 1f;
            hit = Make("Hit", .11f, HitWave);
            heavy = Make("Heavy Hit", .18f, HeavyWave);
            cast = Make("Cast", .22f, CastWave);
            chime = Make("Chime", .30f, ChimeWave);
            levelUp = Make("Level Up", .55f, LevelWave);
            shieldBreak = Make("Shield Break", .26f, ShieldWave);
            summoned = Make("Summon", .34f, SummonWave);
            crit = Make("Critical", .16f, CritWave);
            roar = Make("Roar", .70f, RoarWave);
        }

        private delegate float Wave(float t);

        private static AudioClip Make(string name, float seconds, Wave wave)
        {
            int count = Mathf.Max(16, Mathf.CeilToInt(seconds * SampleRate));
            var data = new float[count];
            for (int i = 0; i < count; i++) data[i] = Mathf.Clamp(wave(i / (float)SampleRate), -.95f, .95f);
            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Noise(int seed)
        {
            unchecked
            {
                seed = seed * 1103515245 + 12345;
                return ((seed >> 16) & 0x7fff) / 16384f - 1f;
            }
        }

        private static float HitWave(float t)
        {
            float env = Mathf.Exp(-t * 38f);
            return Mathf.Sin(2f * Mathf.PI * 150f * t) * env * .55f + Noise((int)(t * SampleRate)) * env * .25f;
        }

        private static float HeavyWave(float t)
        {
            float env = Mathf.Exp(-t * 22f);
            return Mathf.Sin(2f * Mathf.PI * 82f * t) * env * .7f + Noise((int)(t * SampleRate) * 7) * env * .3f;
        }

        private static float CastWave(float t)
        {
            float env = Mathf.Sin(Mathf.Clamp01(t / .22f) * Mathf.PI);
            float sweep = 280f + 900f * (t / .22f);
            return Mathf.Sin(2f * Mathf.PI * sweep * t) * env * .32f + Noise((int)(t * SampleRate) * 3) * env * .1f;
        }

        private static float ChimeWave(float t)
        {
            float env = Mathf.Exp(-t * 9f);
            float a = Mathf.Sin(2f * Mathf.PI * 880f * t);
            float b = Mathf.Sin(2f * Mathf.PI * 1320f * t) * Mathf.Clamp01(t * 12f);
            return (a * .3f + b * .22f) * env;
        }

        private static float LevelWave(float t)
        {
            float env = Mathf.Exp(-t * 5f);
            float f = t < .18f ? 523f : t < .36f ? 659f : 784f;
            return Mathf.Sin(2f * Mathf.PI * f * t) * env * .3f;
        }

        private static float ShieldWave(float t)
        {
            float env = Mathf.Exp(-t * 16f);
            return Mathf.Sin(2f * Mathf.PI * 420f * t) * env * .34f + Noise((int)(t * SampleRate) * 11) * env * .18f;
        }

        private static float SummonWave(float t)
        {
            float env = Mathf.Sin(Mathf.Clamp01(t / .34f) * Mathf.PI);
            float f = 220f + 260f * (t / .34f);
            return Mathf.Sin(2f * Mathf.PI * f * t) * env * .3f;
        }

        private static float CritWave(float t)
        {
            float env = Mathf.Exp(-t * 20f);
            float f = 1200f - 700f * Mathf.Clamp01(t / .16f);
            return Mathf.Sin(2f * Mathf.PI * f * t) * env * .34f + Noise((int)(t * SampleRate) * 5) * env * .14f;
        }

        private static float RoarWave(float t)
        {
            float env = Mathf.Sin(Mathf.Clamp01(t / .70f) * Mathf.PI);
            float f = 70f + 55f * Mathf.Sin(t * 9f);
            return (Mathf.Sin(2f * Mathf.PI * f * t) * .5f + Noise((int)(t * SampleRate) * 13) * .28f) * env;
        }

        private void PlayClip(AudioClip clip, float volume)
        {
            if (clip == null || source == null) return;
            source.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        public static void Hit(bool heavyHit) => Instance?.PlayClip(heavyHit ? Instance.heavy : Instance.hit, heavyHit ? .30f : .20f);
        public static void Cast() => Instance?.PlayClip(Instance.cast, .22f);
        public static void PerfectDodge() => Instance?.PlayClip(Instance.chime, .26f);
        public static void LevelUp() => Instance?.PlayClip(Instance.levelUp, .28f);
        public static void ShieldBreak() => Instance?.PlayClip(Instance.shieldBreak, .24f);
        public static void Summon() => Instance?.PlayClip(Instance.summoned, .24f);
        public static void Critical() => Instance?.PlayClip(Instance.crit, .24f);
        public static void Enrage() => Instance?.PlayClip(Instance.roar, .34f);
    }
}
