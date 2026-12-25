using UnityEngine;

namespace SisterDemo
{
    internal sealed class GameSound : MonoBehaviour
    {
        private AudioSource music, tail, actions, loop, phone, paper;
        private float lastStroke;
        private readonly AudioClip[] cues = new AudioClip[16];
        private DemoVoice voice;
        private float fade, duck = 1;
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
            paper = Channel(true);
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
                case "OpenSettings": case "CloseSettings":
                case "PlayAgain": Cue(3); break;
                case "Pen": case "Eraser": case "Undo": case "Clear": case "DrawingSettings":
                    Cue(9, .32f); break;
                default: Cue(1, .26f); break;
            }
        }

        public void Scene(string scene)
        {
            phone.Stop();
            loop.Stop();
            StopStroke();
            drawing = scene == "Drawing";
            ticking = scene == "Search";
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

        public void Stroke(bool erase)
        {
            var clip = cues[erase ? 8 : 7];
            if (!drawing || !clip) return;
            lastStroke = Time.unscaledTime;
            if (paper.isPlaying && paper.clip == clip) return;
            paper.clip = clip;
            paper.volume = 0;
            paper.Play();
        }

        public void StopStroke()
        {
            paper.Stop();
            paper.volume = 0;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) StopStroke();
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
            if (paper.isPlaying)
            {
                // Bridge gaps between move events, then fade if held still.
                float age = Time.unscaledTime - lastStroke;
                float gain = Mathf.InverseLerp(.105f, .065f, age);
                if (gain == 0) StopStroke();
                else paper.volume = actions.volume * .32f * gain;
            }
            float target = ticking ? .115f : 0;
            loop.volume = Mathf.MoveTowards(loop.volume, target * actions.volume, dt * 2);
        }
    }
}
