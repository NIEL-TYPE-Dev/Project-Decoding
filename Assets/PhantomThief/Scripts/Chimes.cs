using System;
using UnityEngine;

namespace PhantomThief
{
    // Quiet struck-glass notes generated once, with a short attack to avoid clicks.
    internal sealed class Chimes : IDisposable
    {
        private readonly AudioSource source;
        private readonly AudioClip tap = Make(.09f, .04f, 660);
        private readonly AudioClip turn = Make(.28f, .07f, 392, 523);
        private readonly AudioClip open = Make(.78f, .105f, 523, 659, 784, 1047);
        private readonly AudioClip wrong = Make(.35f, .095f, 247, 196);
        private readonly AudioClip alarm = Make(1.55f, .21f, 880, 587, 880, 587, 880, 587);
        private readonly AudioClip steps = Make(.84f, .22f, 107, 96, 112);
        private readonly AudioClip escape = Make(1.8f, .18f, 392, 523, 659, 784, 988, 1047, 1568);

        public Chimes(AudioSource audio) { source = audio; }

        public void Key() => Play(tap, .12f, 1.6f);
        public void Turn() => Play(turn, .18f);
        public void Card(int row, bool on) => Play(tap, .23f, on ? .85f + row * .2f : .6f);
        public void Open() => Play(open, .22f);
        public void Wrong() => Play(wrong, .23f);
        public void Alarm() => Play(alarm, .27f);
        public void Patrol() => Play(steps, .38f);
        public void Escape() => Play(escape, .25f);

        private void Play(AudioClip clip, float volume, float pitch = 1)
        {
            source.pitch = pitch;
            source.PlayOneShot(clip, volume);
        }

        private static AudioClip Make(float duration, float delay, params int[] notes)
        {
            const int rate = 24000;
            var data = new float[(int)(rate * duration)];
            for (int n = 0; n < notes.Length; ++n)
            {
                int first = (int)(delay * n * rate);
                for (int i = first; i < data.Length; ++i)
                {
                    float t = (i - first) / (float)rate;
                    float a = 2 * Mathf.PI * notes[n] * t;
                    float envelope = Mathf.Min(1, t * 250) * Mathf.Exp(-7f * t / duration);
                    data[i] += .45f * (Mathf.Sin(a) + .18f * Mathf.Sin(a * 2.01f)) * envelope *
                        Mathf.Min(1, (data.Length - i) / 200f);
                }
            }
            var clip = AudioClip.Create("Chime", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void Dispose()
        {
            foreach (AudioClip clip in new[] { tap, turn, open, wrong, escape, alarm, steps })
                UnityEngine.Object.Destroy(clip);
        }
    }
}
