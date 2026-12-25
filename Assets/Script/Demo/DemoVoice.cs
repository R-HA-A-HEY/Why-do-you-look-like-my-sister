using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace SisterDemo
{
    [RequireComponent(typeof(AudioSource))]
    internal sealed class DemoVoice : MonoBehaviour
    {
        // Pass dialogue over stdin. Only this fixed script is interpreted by PowerShell.
        private const string SpeechScript = @"
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Speech
$line = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String([Console]::ReadLine()))
$path = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String([Console]::ReadLine()))
$speaker = New-Object System.Speech.Synthesis.SpeechSynthesizer
try {
    $voices = @($speaker.GetInstalledVoices() | Where-Object { $_.Enabled -and $_.VoiceInfo.Culture.Name -like 'zh-*' })
    $voice = $voices | Where-Object { $_.VoiceInfo.Name -eq 'Microsoft Zhiwei' } | Select-Object -First 1
    if (-not $voice) { $voice = $voices | Where-Object { $_.VoiceInfo.Culture.Name -eq 'zh-TW' } | Select-Object -First 1 }
    if (-not $voice) { $voice = $voices | Select-Object -First 1 }
    if (-not $voice) { throw 'No Chinese Windows voice installed.' }
    $speaker.SelectVoice($voice.VoiceInfo.Name)
    $speaker.Rate = -2
    $speaker.SetOutputToWaveFile($path)
    $speaker.Speak($line)
} finally { $speaker.Dispose() }";

        private AudioSource source;
        private AudioClip clip;
        private Coroutine playback;
        private Process synthesizer;
        private string waveFile;
        private bool ownsClip;
        public bool IsSpeaking => source != null && source.isPlaying;
        private Dictionary<string, string> recordings;

        public static Dictionary<string, string> RecordingPaths()
        {
            var catalog = JsonUtility.FromJson<CaseCatalog>(Resources.Load<TextAsset>("Demo/Cases").text);
            const string folder = "Demo/VoiceB/";
            var paths = new Dictionary<string, string>
            {
                { "這就是我妹妹！", folder + "success" },
                { "這真的是我妹妹嗎？", folder + "failure" }
            };
            for (int i = 0; i < catalog.opening.Length; i++)
                paths.Add(catalog.opening[i], folder + "opening_" + (i + 1));
            foreach (var group in catalog.groups)
                foreach (var option in group.options)
                    paths.Add(option.line, folder + option.id);
            return paths;
        }

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            recordings = RecordingPaths();
        }

        public void SetVolume(float volume) => source.volume = volume;

        public void Speak(string line, Action unavailable = null, Action finished = null)
        {
            StopSpeech();
            playback = StartCoroutine(PlayLine(line, unavailable, finished));
        }

        private IEnumerator PlayLine(string line, Action unavailable, Action finished)
        {
            if (recordings.TryGetValue(line, out string path))
                clip = Resources.Load<AudioClip>(path);
            if (clip == null && (Application.platform == RuntimePlatform.WindowsPlayer ||
                Application.platform == RuntimePlatform.WindowsEditor))
                yield return Synthesize(line);

            if (clip != null)
            {
                source.clip = clip;
                source.Play();
                while (source.isPlaying)
                    yield return null;
            }
            else
            {
                unavailable?.Invoke();
                yield return new WaitForSecondsRealtime(Mathf.Max(2f, line.Length / 5f));
            }
            playback = null;
            finished?.Invoke();
        }

        private IEnumerator Synthesize(string line)
        {
            waveFile = Path.Combine(Application.temporaryCachePath, $"sister-voice-{Guid.NewGuid():N}.wav");
            if (!StartSynthesizer(line))
            {
                StopProcess();
                RemoveWaveFile();
                yield break;
            }

            float deadline = Time.realtimeSinceStartup + 12;
            while (!synthesizer.HasExited && Time.realtimeSinceStartup < deadline)
                yield return null;
            bool succeeded = synthesizer.HasExited && synthesizer.ExitCode == 0 && File.Exists(waveFile);
            StopProcess();
            if (!succeeded)
            {
                RemoveWaveFile();
                yield break;
            }

            using var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(waveFile).AbsoluteUri, AudioType.WAV);
            yield return request.SendWebRequest();
            if (request.result == UnityWebRequest.Result.Success)
            {
                clip = DownloadHandlerAudioClip.GetContent(request);
                ownsClip = true;
            }
            RemoveWaveFile();
        }

        private bool StartSynthesizer(string line)
        {
            try
            {
                string command = Convert.ToBase64String(Encoding.Unicode.GetBytes(SpeechScript));
                synthesizer = Process.Start(new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell/v1.0/powershell.exe"),
                    Arguments = "-NoLogo -NoProfile -NonInteractive -EncodedCommand " + command,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true
                });
                using StreamWriter input = synthesizer.StandardInput;
                input.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(line)));
                input.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(waveFile)));
                return true;
            }
            catch (Exception error)
            {
                UnityEngine.Debug.LogWarning("SisterDemo voice: " + error.Message);
                return false;
            }
        }

        public void StopSpeech()
        {
            if (playback != null)
            {
                StopCoroutine(playback);
                playback = null;
            }
            StopProcess();
            RemoveWaveFile();
            if (source != null)
            {
                source.Stop();
                source.clip = null;
            }
            if (ownsClip && clip != null)
                Destroy(clip);
            ownsClip = false;
            clip = null;
        }

        private void StopProcess()
        {
            if (synthesizer == null)
                return;
            try
            {
                if (!synthesizer.HasExited)
                    synthesizer.Kill();
            }
            catch (InvalidOperationException) { }
            finally
            {
                synthesizer.Dispose();
                synthesizer = null;
            }
        }

        private void RemoveWaveFile()
        {
            if (waveFile == null)
                return;
            try { File.Delete(waveFile); }
            catch (IOException) { }
            waveFile = null;
        }

        private void OnDisable() => StopSpeech();
    }
}
