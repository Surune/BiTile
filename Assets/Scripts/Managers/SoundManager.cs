using System;
using UnityEngine;

public class SoundManager
{
    private const string BgmVolumeKey = "BGM_VOLUME";
    private const string SfxVolumeKey = "SFX_VOLUME";
    private const string BgmMutedKey = "BGM_MUTED";
    private const string SfxMutedKey = "SFX_MUTED";
    private const float DefaultVolume = 0.5f;

    private readonly AudioSource[] audioSources = new AudioSource[(int)Definitions.Sound.MaxCount];
    private SoundDictionary soundDictionary;

    private AudioSource BgmSource => audioSources[(int)Definitions.Sound.Bgm];
    private AudioSource SfxSource => audioSources[(int)Definitions.Sound.Effect];

    public float BgmVolume => BgmSource.volume;
    public float SfxVolume => SfxSource.volume;
    public bool BgmMuted => BgmSource.mute;
    public bool SfxMuted => SfxSource.mute;

    public void Init(SoundDictionary dictionary)
    {
        soundDictionary = dictionary;

        var root = GameObject.Find("@Sound");
        if (root == null)
        {
            root = new GameObject { name = "@Sound" };
            UnityEngine.Object.DontDestroyOnLoad(root);
        }

        if (root.GetComponentInChildren<AudioListener>(true) == null)
        {
            var listener = new GameObject { name = "Listener" };
            listener.AddComponent<AudioListener>();
            listener.transform.SetParent(root.transform);
        }

        var soundNames = Enum.GetNames(typeof(Definitions.Sound));
        for (var i = 0; i < soundNames.Length - 1; i++)
        {
            var sourceTransform = root.transform.Find(soundNames[i]);
            if (sourceTransform == null)
            {
                var sourceObject = new GameObject { name = soundNames[i] };
                sourceObject.transform.SetParent(root.transform);
                sourceTransform = sourceObject.transform;
            }

            audioSources[i] = sourceTransform.GetComponent<AudioSource>();
            if (audioSources[i] == null)
            {
                audioSources[i] = sourceTransform.gameObject.AddComponent<AudioSource>();
            }
        }

        BgmSource.loop = true;
        RestoreSettings(BgmSource, BgmVolumeKey, BgmMutedKey);
        RestoreSettings(SfxSource, SfxVolumeKey, SfxMutedKey);
    }

    private static void RestoreSettings(AudioSource source, string volumeKey, string mutedKey)
    {
        source.volume = PlayerPrefs.GetFloat(volumeKey, DefaultVolume);
        if (DisplayModeManager.IsMobile)
            source.mute = source.volume == 0f || PlayerPrefs.GetInt(mutedKey) == 1;
    }

    public void SetBgmVolume(float volume) => SetVolume(BgmSource, BgmVolumeKey, volume);
    public void SetSfxVolume(float volume) => SetVolume(SfxSource, SfxVolumeKey, volume);

    private static void SetVolume(AudioSource source, string key, float volume)
    {
        source.volume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(key, source.volume);
        PlayerPrefs.Save();
    }

    public void ToggleBgmMute() => ToggleMute(BgmSource, BgmVolumeKey, BgmMutedKey);
    public void ToggleSfxMute() => ToggleMute(SfxSource, SfxVolumeKey, SfxMutedKey);

    private static void ToggleMute(AudioSource source, string volumeKey, string mutedKey)
    {
        // Older saves used zero volume for mute.
        if (source.volume == 0f)
        {
            source.volume = DefaultVolume;
            PlayerPrefs.SetFloat(volumeKey, DefaultVolume);
        }

        source.mute = !source.mute;
        PlayerPrefs.SetInt(mutedKey, source.mute ? 1 : 0);
        PlayerPrefs.Save();
    }

    public void PlayBGM(Definitions.SoundType soundType)
    {
        PlayBGM(soundDictionary.GetClip(soundType));
    }

    public void PlayBGM(AudioClip audioClip)
    {
        if (BgmSource.isPlaying && BgmSource.clip == audioClip)
            return;

        if (BgmSource.isPlaying)
            BgmSource.Stop();

        BgmSource.clip = audioClip;
        BgmSource.Play();
    }

    public void PlaySFX(Definitions.SoundType soundType)
    {
        SfxSource.PlayOneShot(soundDictionary.GetClip(soundType));
    }
}
