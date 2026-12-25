using UnityEngine;

namespace SisterDemo
{
    internal sealed class GameSound : MonoBehaviour
    {
        private AudioSource music, tail, actions, loop, phone;
        private readonly AudioClip[] cues = new AudioClip[16];
        private DemoVoice voice;
        private float fade, duck = 1, lastMotion, friction;
        private bool drawing, ticking;
        public float MusicVolume { get; set; } = .35f;
        public float EffectsVolume { get; set; } = .45f;

        private AudioSource Channel(bool repeat = false)
        {
            var channel = gameObject.AddComponent<AudioSource>();
            channel.loop = repeat;
            channel.playOnAwake = false;
            channel.volume = 0;
            return channel;
        }

        private void Awake()
        {
            voice = GetComponent<DemoVoice>();
            music = Channel(true);
            tail = Channel(true);
            actions = Channel();
            loop = Channel(true);
            phone = Channel();
            for (int i = 1; i < cues.Length; ++i)
                cues[i] = Resources.Load<AudioClip>("Demo/Sound/fx" + i.ToString("00"));
        }

        public void Cue(int id, float gain = .42f)
        {
            if (cues[id]) actions.PlayOneShot(cues[id], gain);
        }

        public void Button(string id)
        {
            switch (id)
            {
                case "Accept": case "Submit": Cue(2); break;
                case "OpenSettings": case "DrawingSettings": case "CloseSettings":
                case "PlayAgain": Cue(3); break;
                case "Clear": Cue(9, .28f); break;
                default: Cue(1, .26f); break;
            }
        }

        public void Scene(string scene)
        {
            phone.Stop();
            loop.Stop();
            drawing = scene == "Drawing";
            ticking = scene == "Search";
            friction = 0;
            loop.volume = 0;
            if (ticking)
            {
                loop.clip = cues[11];
                loop.Play();
                Cue(10);
            }
            if (drawing) Cue(3, .24f);
            tail.Stop();
            var old = music;
            music = tail;
            tail = old;
            fade = 0;
            music.volume = 0;
            music.clip = Resources.Load<AudioClip>("Demo/Sound/" + scene);
            if (music.clip) music.Play();
        }

        public void Phone(int id)
        {
            phone.Stop();
            phone.clip = cues[id];
            phone.volume = EffectsVolume * .35f;
            phone.Play();
        }

        public void EndCallIntro() => phone.Stop();

        public void PauseSearch()
        {
            ticking = false;
            loop.Stop();
        }

        public void Scratch()
        {
            music.Stop();
            tail.Stop();
            Cue(15);
        }

        public void Stroke(float speed, bool erase)
        {
            if (!drawing || speed < .001f) return;
            lastMotion = Time.unscaledTime;
            friction = Mathf.Clamp(speed * .23f, .045f, .19f);
            var clip = cues[erase ? 8 : 7];
            if (!loop.isPlaying || loop.clip != clip)
            {
                loop.clip = clip;
                loop.Play();
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool speaking = voice.IsSpeaking;
            duck = Mathf.MoveTowards(duck, speaking ? .28f : 1, dt * (speaking ? 14 : 1.35f));
            fade = Mathf.Min(1, fade + dt * 1.7f);
            float level = MusicVolume * .52f * duck;
            music.volume = level * fade;
            tail.volume = level * (1 - fade);
            if (fade >= 1 && tail.isPlaying) tail.Stop();
            actions.volume = EffectsVolume * Mathf.Lerp(.33f, 1, duck);
            phone.volume = EffectsVolume * .35f;
            if (Time.unscaledTime - lastMotion > .055f) friction = 0;
            float target = ticking ? .115f : drawing ? friction : 0;
            loop.volume = Mathf.MoveTowards(loop.volume, target * actions.volume, dt * 2);
            if (loop.volume == 0 && drawing && loop.isPlaying && friction == 0) loop.Stop();
        }
    }
}
