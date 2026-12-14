using System.Collections.Generic;
using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed class VentAudio
    {
        private readonly Dictionary<string, AudioClip> effects = new Dictionary<string, AudioClip>();
        private readonly AudioSource bed, foley, positional, impeller, shadowSteps, ductLoop, scare;
        private readonly Dictionary<string, AudioClip> ductLoops = new();
        private readonly AudioSource[] channels;
        private static AudioClip ringing;
        private static AudioClip RingTone()
        {
            if (ringing != null) return ringing;
            const int rate = 22050;
            float[] samples = new float[rate * 2];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                samples[i] = .09f * Mathf.Sin(2 * Mathf.PI * 2470 * t) * Mathf.Min(1, t * 50) * Mathf.Exp(-2.5f * t);
            }
            ringing = AudioClip.Create("Brief ringing", samples.Length, 1, rate, false);
            ringing.SetData(samples, 0);
            return ringing;
        }

        internal void Ring() => foley.PlayOneShot(RingTone());
        private float airGain = .42f, fanGain, ductGain;
        private float ambienceLevel = 1, effectsLevel = 1;
        internal bool Listening, BleedQuiet;
        internal int ScareCues { get; private set; }
        private string lastPlayerSound = "switch";

        internal VentAudio(Transform root, Vector3 fan)
        {
            foreach (AudioClip clip in Resources.LoadAll<AudioClip>("Vent/Foley")) effects.Add(clip.name, clip);
            foreach (AudioClip clip in effects.Values) clip.LoadAudioData();
            RingTone();
            bed = Source(root, "Air handler resonance", false);
            foley = Source(root, "Technician equipment", false);
            scare = Source(root, "Jumpscare effects", false);
            positional = Source(root, "Duct impacts", true);
            impeller = Source(root, "High speed exhaust", true);
            shadowSteps = Source(root, "Following movement", true);
            shadowSteps.clip = effects["crawl3"];
            shadowSteps.loop = true;
            shadowSteps.volume = .36f;
            ductLoop = Source(root, "Local air and water", true);
            ductLoop.loop = true;
            ductLoop.maxDistance = 12;
            foreach (AudioClip clip in Resources.LoadAll<AudioClip>("Vent/DuctLoops")) ductLoops.Add(clip.name, clip);
            foreach (AudioClip clip in ductLoops.Values) clip.LoadAudioData();
            channels = new[] { bed, foley, positional, impeller, shadowSteps, ductLoop, scare };
            impeller.transform.position = fan;
            impeller.minDistance = 1.6f;
            impeller.maxDistance = 35;
            Loop(bed, "room", airGain);
            Loop(impeller, "fan", 0);
        }

        private static AudioSource Source(Transform parent, string name, bool spatial)
        {
            var source = new GameObject(name).AddComponent<AudioSource>();
            source.transform.SetParent(parent, false);
            source.playOnAwake = false;
            source.spatialBlend = spatial ? 1 : 0;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.3f;
            source.maxDistance = 18;
            source.dopplerLevel = 0;
            return source;
        }

        private void Loop(AudioSource channel, string key, float volume)
        {
            if (!effects.TryGetValue(key, out AudioClip clip)) return;
            channel.clip = clip;
            channel.loop = true;
            channel.volume = volume;
            channel.Play();
        }

        internal void Clear()
        {
            lastPlayerSound = "switch";
        }

        internal void Suspend(bool paused)
        {
            foreach (AudioSource channel in channels)
            {
                if (paused) channel.Pause();
                else channel.UnPause();
            }
        }

        internal void ResetTestMix()
        {
            foley.Stop();
            positional.Stop();
            scare.Stop();
            airGain = .34f;
            fanGain = 0;
            bed.volume = airGain * ambienceLevel;
            impeller.volume = 0;
            if (!bed.isPlaying) bed.Play();
            if (!impeller.isPlaying) impeller.Play();
        }

        internal void Tick(float dt, bool fan, float tension)
        {
            float mix = Listening ? .35f : BleedQuiet ? .57f : 1;
            airGain = Mathf.Lerp(airGain, (.34f + tension * .13f) * mix, dt * 3);
            fanGain = Mathf.MoveTowards(fanGain, fan ? .76f : 0, dt * .28f);
            bed.volume = airGain * ambienceLevel;
            impeller.volume = fanGain * ambienceLevel;
        }

        internal AudioClip StingSample => effects.TryGetValue("sting",out var clip)?clip:null;
        internal void SetMix(float ambience, float effects, float jumpscares)
        {
            ambienceLevel = ambience;
            effectsLevel = effects;
            bed.volume = airGain * ambienceLevel;
            impeller.volume = fanGain * ambienceLevel;
            ductLoop.volume = ductGain * ambienceLevel;
            foley.volume = positional.volume = effectsLevel;
            shadowSteps.volume = .36f * effectsLevel;
            scare.volume = jumpscares;
        }

        internal void Step(int index, bool loud) => PlayerSound("crawl" + (index % 5), loud ? .48f : .24f);
        internal void Breath() => PlayerSound("breath", .49f);
        internal void ReplayPlayerSound(Vector3 position) => At(lastPlayerSound, position, .72f);

        private void PlayerSound(string key, float volume)
        {
            lastPlayerSound = key;
            Play(foley, key, volume);
        }
        internal void Switch() => Play(foley, "switch", .54f);
        internal void Hit() => Play(scare, "impact", 1);
        internal void Sting()
        {
            ScareCues++;
            Play(scare, "sting", 1);
        }

        internal bool ShadowStepsAudible => shadowSteps.isPlaying;

        internal void FollowWithSteps(bool moving, Vector3 source)
        {
            if (!moving)
            {
                if (shadowSteps.isPlaying) shadowSteps.Stop();
                return;
            }
            shadowSteps.transform.position = source;
            if (!shadowSteps.isPlaying) shadowSteps.Play();
        }

        internal void SetDuctLoop(string key, Vector3 at, float volume)
        {
            if (key == null || !ductLoops.TryGetValue(key, out AudioClip clip))
            {
                if (ductLoop.isPlaying) ductLoop.Stop();
                return;
            }
            ductLoop.transform.position = at;
            ductGain = volume;
            ductLoop.volume = ductGain * ambienceLevel;
            if (ductLoop.clip != clip)
            {
                ductLoop.Stop();
                ductLoop.clip = clip;
            }
            if (!ductLoop.isPlaying) ductLoop.Play();
        }

        internal void At(string key, Vector3 position, float volume)
        {
            positional.transform.position = position;
            Play(positional, key, volume);
        }

        private void Play(AudioSource channel, string key, float volume)
        {
            if (effects.TryGetValue(key, out AudioClip clip))
                channel.PlayOneShot(clip, volume);
        }
    }
}
