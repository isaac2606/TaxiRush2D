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
        [SerializeField, Range(0f, 1f)] private float bgmVolume = 0.35f;
        [SerializeField, Range(0f, 1f)] private float rushBgmVolume = 0.4f;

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
        private float targetBgmVolume = 0.35f;
        private float duckUntilTime;
        private int lastTickSecond = -1;
        private AudioClip tickClip;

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
            sfxSource.PlayOneShot(tickClip, 0.35f * SfxVolume);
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
            if (clip == null) return;
            EnsureAudioSources();
            sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume * SfxVolume));
            if (clip != buttonClickClip)
            {
                duckUntilTime = Time.unscaledTime + 0.35f;
            }
        }

        public void PlayCrash() => PlaySFX(crashClip, crashVolume);
        public void PlayPickup() => PlaySFX(pickupClip, pickupVolume);
        public void PlayCash() => PlaySFX(cashClip, cashVolume);
        public void PlayNitro() => PlaySFX(nitroClip, nitroVolume);
        public void PlayHorn() => PlaySFX(hornClip, hornVolume);
        public void PlaySiren() => PlaySFX(sirenClip, sirenVolume);
        public void PlayButtonClick() => PlaySFX(buttonClickClip, buttonClickVolume);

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
