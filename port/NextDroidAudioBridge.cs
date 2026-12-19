using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace NextDroid.UnityPort
{
    /// <summary>
    /// Native Unity FMOD/AAudio playback bridge replacing stubbed CRIWARE CriAtom playback on Android.
    /// Streams extracted Vorbis .ogg cues from persistentDataPath/app/Media/StreamingAssets/Audio/<sheet>/<cue>.ogg
    /// with seamless looping BGM, pooled zero-latency SE, and story voice playback.
    /// </summary>
    public sealed class NextDroidAudioBridge : MonoBehaviour
    {
        public static NextDroidAudioBridge Instance { get; private set; }

        private AudioSource _bgmSource;
        private AudioSource _voiceSource;
        private AudioSource[] _sePool;
        private int _sePoolCursor;

        private readonly Dictionary<string, HashSet<string>> _sheetCues = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, AudioClip> _clipCache = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        private string _audioRoot;
        private string _currentBgmKey;
        private Coroutine _bgmLoadCo;
        private Coroutine _voiceLoadCo;

        public static NextDroidAudioBridge Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("NextDroidAudioBridge");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<NextDroidAudioBridge>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            _audioRoot = Path.Combine(Application.persistentDataPath, "app/Media/StreamingAssets/Audio");

            _bgmSource = gameObject.AddComponent<AudioSource>();
            _bgmSource.loop = true;
            _bgmSource.playOnAwake = false;
            _bgmSource.spatialBlend = 0f;
            _bgmSource.volume = 0.65f;

            _voiceSource = gameObject.AddComponent<AudioSource>();
            _voiceSource.loop = false;
            _voiceSource.playOnAwake = false;
            _voiceSource.spatialBlend = 0f;
            _voiceSource.volume = 0.85f;

            _sePool = new AudioSource[8];
            for (int i = 0; i < _sePool.Length; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.loop = false;
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                src.volume = 0.7f;
                _sePool[i] = src;
            }

            ScanAllSheets();
            EnsureAudioListener();
        }

        private void EnsureAudioListener()
        {
            if (FindObjectOfType<AudioListener>() == null && GetComponent<AudioListener>() == null)
            {
                gameObject.AddComponent<AudioListener>();
                Debug.Log("[NextDroidAudio] Added fallback AudioListener");
            }
        }

        public void ScanAllSheets()
        {
            _sheetCues.Clear();
            if (!Directory.Exists(_audioRoot))
            {
                Debug.LogWarning("[NextDroidAudio] Audio root not found yet: " + _audioRoot);
                return;
            }
            int total = 0;
            foreach (string dir in Directory.GetDirectories(_audioRoot))
            {
                string sheet = Path.GetFileName(dir);
                var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string file in Directory.GetFiles(dir, "*.ogg"))
                {
                    set.Add(Path.GetFileNameWithoutExtension(file));
                }
                _sheetCues[sheet] = set;
                total += set.Count;
            }
            Debug.Log(string.Format("[NextDroidAudio] Indexed {0} OGG cues across {1} sheets in {2}", total, _sheetCues.Count, _audioRoot));
        }

        public static bool HasCue(string sheet, string cueName)
        {
            if (string.IsNullOrEmpty(sheet) || string.IsNullOrEmpty(cueName)) return false;
            var inst = Ensure();
            HashSet<string> set;
            if (inst._sheetCues.TryGetValue(sheet, out set))
            {
                return set.Contains(cueName);
            }
            string path = inst.ResolveCuePath(sheet, cueName);
            return File.Exists(path);
        }

        public static HashSet<string> GetCueSet(string sheet)
        {
            var inst = Ensure();
            HashSet<string> set;
            if (inst._sheetCues.TryGetValue(sheet, out set))
            {
                return new HashSet<string>(set, StringComparer.OrdinalIgnoreCase);
            }
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        private string ResolveCuePath(string sheet, string cueName)
        {
            return Path.Combine(_audioRoot, sheet, cueName + ".ogg");
        }

        public static void PlayBgm(string cueName, float volume)
        {
            if (string.IsNullOrEmpty(cueName)) return;
            var inst = Ensure();
            string key = "BGM/" + cueName;
            if (inst._currentBgmKey == key && inst._bgmSource.isPlaying)
            {
                inst._bgmSource.volume = Mathf.Clamp01(volume);
                return;
            }
            inst._currentBgmKey = key;
            if (inst._bgmLoadCo != null)
            {
                inst.StopCoroutine(inst._bgmLoadCo);
            }
            inst._bgmLoadCo = inst.StartCoroutine(inst.LoadAndPlayBgm(cueName, volume));
        }

        public static void StopBgm()
        {
            var inst = Ensure();
            if (inst._bgmLoadCo != null)
            {
                inst.StopCoroutine(inst._bgmLoadCo);
                inst._bgmLoadCo = null;
            }
            inst._currentBgmKey = null;
            inst._bgmSource.Stop();
        }

        public static void PauseBgm(bool pause)
        {
            var inst = Ensure();
            if (pause) inst._bgmSource.Pause();
            else inst._bgmSource.UnPause();
        }

        public static void SetBgmVolume(float volume)
        {
            var inst = Ensure();
            inst._bgmSource.volume = Mathf.Clamp01(volume);
        }

        public static float GetBgmVolume()
        {
            return Ensure()._bgmSource.volume;
        }

        public static bool IsBgmPlaying()
        {
            return Ensure()._bgmSource.isPlaying;
        }

        public static void PlaySe(string sheet, string cueName, float volume)
        {
            if (string.IsNullOrEmpty(cueName)) return;
            var inst = Ensure();
            inst.StartCoroutine(inst.LoadAndPlaySe(sheet, cueName, volume));
        }

        public static void StopSe()
        {
            var inst = Ensure();
            for (int i = 0; i < inst._sePool.Length; i++)
            {
                inst._sePool[i].Stop();
            }
        }

        public static void PlayVoice(string sheet, string cueName, float volume)
        {
            if (string.IsNullOrEmpty(cueName)) return;
            var inst = Ensure();
            if (inst._voiceLoadCo != null)
            {
                inst.StopCoroutine(inst._voiceLoadCo);
            }
            inst._voiceLoadCo = inst.StartCoroutine(inst.LoadAndPlayVoice(sheet, cueName, volume));
        }

        public static void StopVoice()
        {
            var inst = Ensure();
            if (inst._voiceLoadCo != null)
            {
                inst.StopCoroutine(inst._voiceLoadCo);
                inst._voiceLoadCo = null;
            }
            inst._voiceSource.Stop();
        }

        public static bool IsVoicePlaying()
        {
            return Ensure()._voiceSource.isPlaying;
        }

        private IEnumerator LoadClip(string sheet, string cueName, bool cacheClip, Action<AudioClip> onReady)
        {
            string key = sheet + "/" + cueName;
            AudioClip cached;
            if (_clipCache.TryGetValue(key, out cached) && cached != null)
            {
                onReady(cached);
                yield break;
            }

            string path = ResolveCuePath(sheet, cueName);
            if (!File.Exists(path))
            {
                onReady(null);
                yield break;
            }

            string uri = "file://" + path;
            using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(uri, AudioType.OGGVORBIS))
            {
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    AudioClip clip = DownloadHandlerAudioClip.GetContent(req);
                    if (clip != null)
                    {
                        clip.name = key;
                        if (cacheClip && _clipCache.Count < 160)
                        {
                            _clipCache[key] = clip;
                        }
                        onReady(clip);
                        yield break;
                    }
                }
                else
                {
                    Debug.LogWarning("[NextDroidAudio] Failed loading " + key + ": " + req.error);
                }
            }
            onReady(null);
        }

        private IEnumerator LoadAndPlayBgm(string cueName, float volume)
        {
            AudioClip loaded = null;
            yield return LoadClip("BGM", cueName, false, c => loaded = c);
            if (loaded != null && _currentBgmKey == "BGM/" + cueName)
            {
                AudioClip prev = _bgmSource.clip;
                _bgmSource.Stop();
                _bgmSource.clip = loaded;
                _bgmSource.volume = Mathf.Clamp01(volume);
                _bgmSource.loop = true;
                _bgmSource.Play();
                if (prev != null && prev != loaded)
                {
                    Destroy(prev);
                }
                Debug.Log("[NextDroidAudio] Playing BGM: " + cueName);
            }
            _bgmLoadCo = null;
        }

        private IEnumerator LoadAndPlaySe(string sheet, string cueName, float volume)
        {
            AudioClip loaded = null;
            yield return LoadClip(sheet, cueName, true, c => loaded = c);
            if (loaded != null)
            {
                AudioSource src = _sePool[_sePoolCursor];
                _sePoolCursor = (_sePoolCursor + 1) % _sePool.Length;
                src.volume = Mathf.Clamp01(volume);
                src.PlayOneShot(loaded, Mathf.Clamp01(volume));
            }
        }

        private IEnumerator LoadAndPlayVoice(string sheet, string cueName, float volume)
        {
            AudioClip loaded = null;
            yield return LoadClip(sheet, cueName, false, c => loaded = c);
            if (loaded != null)
            {
                AudioClip prev = _voiceSource.clip;
                _voiceSource.Stop();
                _voiceSource.clip = loaded;
                _voiceSource.volume = Mathf.Clamp01(volume);
                _voiceSource.loop = false;
                _voiceSource.Play();
                if (prev != null && prev != loaded)
                {
                    Destroy(prev);
                }
            }
            _voiceLoadCo = null;
        }
    }
}
