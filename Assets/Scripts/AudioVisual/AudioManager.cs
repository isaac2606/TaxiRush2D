using UnityEngine;
using UnityEngine.SceneManagement;

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Fares Sellami
    /// Central AudioManager for BGM (menu, daytime, night/rush) and balanced SFX.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        private const float RushTimeThreshold = 20f;
        private const string MasterVolKey = "TaxiRush2D_MasterVol";
        private const string MusicVolKey = "TaxiRush2D_MusicVol";
        private const string SfxVolKey = "TaxiRush2D_SfxVol";

        public float MasterVolume { get; private set; } = 1f;
        public float MusicVolume { get; private set; } = 1f;
        public float SfxVolume { get; private set; } = 1f;

        [Header("Sources")]
        [SerializeField] private AudioSource bgmSource;
        [SerializeField] private AudioSource sfxSource;

        [Header("Background Music")]
        [SerializeField] private AudioClip menuBgmClip;
        [SerializeField] private AudioClip daytimeBgmClip;
        [SerializeField] private AudioClip nightRushBgmClip;
        [SerializeField, Range(0f, 1f)] private float bgmVolume = 0.14f;
        [SerializeField, Range(0f, 1f)] private float rushBgmVolume = 0.18f;

        [Header("SFX Clips")]
        [SerializeField] private AudioClip crashClip;
        [SerializeField] private AudioClip pickupClip;
        [SerializeField] private AudioClip cashClip;
        [SerializeField] private AudioClip nitroClip;
        [SerializeField] private AudioClip hornClip;
        [SerializeField] private AudioClip sirenClip;
        [SerializeField] private AudioClip buttonClickClip;

        [Header("SFX Volumes")]
        [SerializeField, Range(0f, 1f)] private float crashVolume = 0.7f;
        [SerializeField, Range(0f, 1f)] private float pickupVolume = 0.65f;
        [SerializeField, Range(0f, 1f)] private float cashVolume = 0.65f;
        [SerializeField, Range(0f, 1f)] private float nitroVolume = 0.6f;
        [SerializeField, Range(0f, 1f)] private float hornVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] private float sirenVolume = 0.5f;
        [SerializeField, Range(0f, 1f)] private float buttonClickVolume = 0.4f;

        private GameManager subscribedGameManager;
        private bool isRushMusic;
        private float targetBgmVolume = 0.14f;
        private float duckUntilTime;
        private int lastTickSecond = -1;
        private AudioSource[] sfxPool;
        private int sfxPoolIndex;
        private AudioClip tickClip;
        private AudioClip stuntClip;
        private AudioClip whooshClip;
        private AudioClip scareClip;
        private AudioClip bustedClip;
        private AudioClip bonusLostClip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInstance()
        {
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreatePersistentAudioManager()
        {
            if (Instance != null) return;

            var managerObject = new GameObject(nameof(AudioManager));
            managerObject.AddComponent<AudioManager>();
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
            LoadVolumeSettings();
            EnsureAudioSources();
            LoadDefaultClips();
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void LoadVolumeSettings()
        {
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolKey, 1f));
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolKey, 1f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolKey, 1f));
            AudioListener.volume = MasterVolume;
        }

        public void SetMasterVolume(float value)
        {
            MasterVolume = Mathf.Clamp01(value);
            AudioListener.volume = MasterVolume;
            PlayerPrefs.SetFloat(MasterVolKey, MasterVolume);
            PlayerPrefs.Save();
        }

        public void SetMusicVolume(float value)
        {
            MusicVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MusicVolKey, MusicVolume);
            PlayerPrefs.Save();
            if (bgmSource != null)
            {
                bgmSource.volume = targetBgmVolume * MusicVolume;
            }
        }

        public void SetSfxVolume(float value)
        {
            SfxVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(SfxVolKey, SfxVolume);
            PlayerPrefs.Save();
        }

        private void Start()
        {
            HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private void OnDestroy()
        {
            if (Instance != this) return;

            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SubscribeToGameManager(null);
            Instance = null;
        }

        private void EnsureAudioSources()
        {
            if (bgmSource == null)
            {
                bgmSource = gameObject.AddComponent<AudioSource>();
            }

            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
            }

            bgmSource.playOnAwake = false;
            bgmSource.loop = true;
            bgmSource.spatialBlend = 0f;
            sfxSource.playOnAwake = false;
            sfxSource.loop = false;
            sfxSource.spatialBlend = 0f;

            if (sfxPool == null || sfxPool.Length < 3)
            {
                sfxPool = new AudioSource[3];
                sfxPool[0] = sfxSource;
                for (int i = 1; i < 3; i++)
                {
                    AudioSource extra = gameObject.AddComponent<AudioSource>();
                    extra.playOnAwake = false;
                    extra.loop = false;
                    extra.spatialBlend = 0f;
                    sfxPool[i] = extra;
                }
            }
        }

        private AudioSource GetNextSfxSource()
        {
            EnsureAudioSources();
            AudioSource src = sfxPool[sfxPoolIndex % sfxPool.Length];
            sfxPoolIndex = (sfxPoolIndex + 1) % sfxPool.Length;
            return src;
        }

        private void LoadDefaultClips()
        {
            menuBgmClip ??= Resources.Load<AudioClip>("BGM/MenuLoop");
            daytimeBgmClip ??= Resources.Load<AudioClip>("BGM/DaytimeLoop");
            nightRushBgmClip ??= Resources.Load<AudioClip>("BGM/NightRushLoop");

            crashClip ??= Resources.Load<AudioClip>("SFX/Crash");
            pickupClip ??= Resources.Load<AudioClip>("SFX/Pickup");
            cashClip ??= Resources.Load<AudioClip>("SFX/Cash");
            nitroClip ??= Resources.Load<AudioClip>("SFX/Nitro");
            hornClip ??= Resources.Load<AudioClip>("SFX/Horn");
            sirenClip ??= Resources.Load<AudioClip>("SFX/Siren");
            buttonClickClip ??= Resources.Load<AudioClip>("SFX/ButtonClick");
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SubscribeToGameManager(GameManager.Instance);
            isRushMusic = false;

            if (scene.name == "MainMenu")
            {
                PlayBGM(menuBgmClip, bgmVolume);
            }
            else if (scene.name == "Level3_Night")
            {
                PlayBGM(nightRushBgmClip, bgmVolume);
            }
            else
            {
                PlayBGM(daytimeBgmClip, bgmVolume);
            }
        }

        private void SubscribeToGameManager(GameManager gameManager)
        {
            if (subscribedGameManager == gameManager) return;

            if (subscribedGameManager != null)
            {
                subscribedGameManager.OnTimerUpdated -= HandleTimerUpdated;
            }

            subscribedGameManager = gameManager;
            if (subscribedGameManager != null)
            {
                subscribedGameManager.OnTimerUpdated += HandleTimerUpdated;
            }
        }

        private void HandleTimerUpdated(float timeRemaining)
        {
            if (timeRemaining > 0f && timeRemaining <= 10f)
            {
                int sec = Mathf.CeilToInt(timeRemaining);
                if (sec != lastTickSecond)
                {
                    lastTickSecond = sec;
                    PlayCountdownTick();
                }
            }
            else if (timeRemaining > 10f)
            {
                lastTickSecond = -1;
            }

            if (timeRemaining <= RushTimeThreshold && !isRushMusic)
            {
                isRushMusic = true;
                PlayBGM(nightRushBgmClip, rushBgmVolume);
            }
            else if (timeRemaining > RushTimeThreshold && isRushMusic)
            {
                isRushMusic = false;
                string sceneName = SceneManager.GetActiveScene().name;
                AudioClip sceneClip = sceneName == "MainMenu"
                    ? menuBgmClip
                    : sceneName == "Level3_Night"
                        ? nightRushBgmClip
                        : daytimeBgmClip;
                PlayBGM(sceneClip, bgmVolume);
            }
        }

        private void Update()
        {
            if (bgmSource == null) return;
            float desired = (Time.unscaledTime < duckUntilTime ? targetBgmVolume * 0.45f : targetBgmVolume) * MusicVolume;
            bgmSource.volume = Mathf.MoveTowards(bgmSource.volume, desired, Time.unscaledDeltaTime * 1.8f);
        }

        private void PlayCountdownTick()
        {
            if (tickClip == null)
            {
                int sr = 22050;
                int samples = Mathf.RoundToInt(sr * 0.08f);
                float[] data = new float[samples];
                for (int i = 0; i < samples; i++)
                {
                    float env = 1f - (i / (float)samples);
                    data[i] = Mathf.Sin(2f * Mathf.PI * 880f * (i / (float)sr)) * env * 0.35f;
                }
                tickClip = AudioClip.Create("CountdownTick", samples, 1, sr, false);
                tickClip.SetData(data, 0);
            }
            EnsureAudioSources();
            PlayPitchedSFX(tickClip, 0.35f, 1f, duckBgm: false);
        }

        public void PlayBGM(AudioClip clip, float volume = 0.5f)
        {
            if (clip == null) return;
            EnsureAudioSources();
            targetBgmVolume = Mathf.Clamp01(volume);
            if (bgmSource.clip == clip && bgmSource.isPlaying)
            {
                bgmSource.volume = targetBgmVolume * MusicVolume;
                return;
            }

            bgmSource.clip = clip;
            bgmSource.volume = targetBgmVolume * MusicVolume;
            bgmSource.Play();
        }

        public void PlaySFX(AudioClip clip, float volume = 1f)
        {
            PlayPitchedSFX(clip, volume, 1f, duckBgm: clip != buttonClickClip);
        }

        public void PlayPitchedSFX(AudioClip clip, float volume, float pitch, bool duckBgm = true)
        {
            if (clip == null) return;
            AudioSource src = GetNextSfxSource();
            src.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
            src.PlayOneShot(clip, Mathf.Clamp01(volume * SfxVolume));
            if (duckBgm)
            {
                duckUntilTime = Time.unscaledTime + 0.35f;
            }
        }

        public void PlayCrash() => PlaySFX(crashClip, crashVolume);
        public void PlayPickup() => PlaySFX(pickupClip, pickupVolume);
        public void PlayCash() => PlayCash(1);
        public void PlayCash(int comboMultiplier)
        {
            float pitch = 1f + Mathf.Min(Mathf.Max(0, comboMultiplier - 1), 4) * 0.07f;
            PlayPitchedSFX(cashClip, cashVolume, pitch, duckBgm: true);
        }
        public void PlayNitro() => PlaySFX(nitroClip, nitroVolume);
        public void PlayHorn() => PlaySFX(hornClip, hornVolume);
        public void PlaySiren() => PlaySFX(sirenClip, sirenVolume);
        public void PlayButtonClick() => PlayPitchedSFX(buttonClickClip, buttonClickVolume, 1f, duckBgm: false);

        public void PlayStunt(float pitch = 1f)
        {
            if (stuntClip == null) stuntClip = CreateTwoToneClip("StuntChime", 660f, 990f, 0.16f, 0.36f);
            PlayPitchedSFX(stuntClip, 0.65f, pitch, duckBgm: false);
        }

        public void PlayWhoosh()
        {
            if (whooshClip == null) whooshClip = CreateNoiseSweepClip("NearMissWhoosh", 0.18f, 0.34f);
            PlayPitchedSFX(whooshClip, 0.65f, 1f, duckBgm: false);
        }

        public void PlayScare()
        {
            if (scareClip == null) scareClip = CreateTwoToneClip("PedScareChirp", 520f, 840f, 0.11f, 0.30f);
            PlayPitchedSFX(scareClip, 0.55f, 1.05f, duckBgm: false);
        }

        public void PlayBusted()
        {
            if (bustedClip == null) bustedClip = CreateDescendingClip("BustedSting", 540f, 180f, 0.48f, 0.42f);
            PlayPitchedSFX(bustedClip, 0.80f, 1f, duckBgm: true);
        }

        public void PlayBonusLost(float volumeScale = 1f)
        {
            if (bonusLostClip == null) bonusLostClip = CreateDescendingClip("BonusLostBuzz", 360f, 210f, 0.18f, 0.30f);
            PlayPitchedSFX(bonusLostClip, 0.52f * Mathf.Clamp01(volumeScale), 1f, duckBgm: false);
        }

        private static AudioClip CreateTwoToneClip(string name, float f1, float f2, float duration, float amp)
        {
            int sr = 22050;
            int samples = Mathf.RoundToInt(sr * duration);
            int half = samples / 2;
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float freq = i < half ? f1 : f2;
                float localNorm = i < half ? (i / (float)Mathf.Max(1, half)) : ((i - half) / (float)Mathf.Max(1, samples - half));
                float env = Mathf.Sin(Mathf.Clamp01(localNorm) * Mathf.PI);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * amp;
            }
            AudioClip clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateDescendingClip(string name, float startFreq, float endFreq, float duration, float amp)
        {
            int sr = 22050;
            int samples = Mathf.RoundToInt(sr * duration);
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float norm = i / (float)samples;
                float freq = Mathf.Lerp(startFreq, endFreq, norm);
                phase += (2f * Mathf.PI * freq) / sr;
                float env = (1f - norm) * Mathf.Min(1f, norm * 16f);
                data[i] = (Mathf.Sin(phase) * 0.72f + Mathf.Sin(phase * 1.5f) * 0.28f) * env * amp;
            }
            AudioClip clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateNoiseSweepClip(string name, float duration, float amp)
        {
            int sr = 22050;
            int samples = Mathf.RoundToInt(sr * duration);
            float[] data = new float[samples];
            float lp = 0f;
            System.Random rng = new System.Random(1337);
            for (int i = 0; i < samples; i++)
            {
                float norm = i / (float)samples;
                float env = Mathf.Sin(norm * Mathf.PI);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float cutoff = Mathf.Lerp(0.08f, 0.35f, env);
                lp += (white - lp) * cutoff;
                data[i] = lp * env * amp;
            }
            AudioClip clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void PlayMenuBGM() => PlayBGM(menuBgmClip, bgmVolume);
        public void PlayDaytimeBGM() => PlayBGM(daytimeBgmClip, bgmVolume);
        public void PlayNightRushBGM() => PlayBGM(nightRushBgmClip, bgmVolume);

        private void OnApplicationQuit()
        {
            if (Instance == this)
            {
                SceneManager.sceneLoaded -= HandleSceneLoaded;
                SubscribeToGameManager(null);
            }
        }
    }
}
