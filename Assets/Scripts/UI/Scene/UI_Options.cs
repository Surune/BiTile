using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UI_Options : UI_OptionsBase
{
    [Header("Display")]
    [SerializeField] private GameObject displayModeRow;
    [SerializeField] private Button windowButton;
    [SerializeField] private Button fullscreenButton;
    [SerializeField] private Button resolutionLeftButton;
    [SerializeField] private Button resolutionRightButton;
    [SerializeField] private TMP_Text resolutionValue;
    
    [Header("Sound")]
    [SerializeField] private Slider bgmSlider;
    [SerializeField] private TMP_Text bgmValue;
    [SerializeField] private Slider sfxSlider;
    [SerializeField] private TMP_Text sfxValue;

    protected override void InitControls()
    {
        InitVolumeSlider(bgmSlider, bgmValue, Sound.BgmVolume, Sound.SetBgmVolume);
        InitVolumeSlider(sfxSlider, sfxValue, Sound.SfxVolume, Sound.SetSfxVolume);

#if TAPFUN
        displayModeRow.SetActive(false);
#else
        InitDisplayButton(windowButton, () => DisplayModeManager.SetFullScreen(false));
        InitDisplayButton(fullscreenButton, () => DisplayModeManager.SetFullScreen(true));
#endif
        InitDisplayButton(resolutionLeftButton, DisplayModeManager.SelectPreviousResolution);
        InitDisplayButton(resolutionRightButton, DisplayModeManager.SelectNextResolution);

        DisplayModeManager.Changed += RefreshDisplayModeButtons;
        RefreshDisplayModeButtons();
    }

    private static void InitVolumeSlider(Slider slider, TMP_Text label, float volume, System.Action<float> setVolume)
    {
        void UpdateLabel(float value) => label.text = Mathf.RoundToInt(value * 100f).ToString();

        slider.SetValueWithoutNotify(volume);
        UpdateLabel(volume);
        slider.onValueChanged.AddListener(value =>
        {
            setVolume(value);
            UpdateLabel(value);
        });
    }

    private static void InitDisplayButton(Button button, System.Action apply)
    {
        button.onClick.AddListener(() =>
        {
            PlaySelectSound();
            apply();
        });
    }

    private void RefreshDisplayModeButtons()
    {
#if !TAPFUN
        windowButton.interactable = DisplayModeManager.IsFullScreen;
        fullscreenButton.interactable = !DisplayModeManager.IsFullScreen;
#endif
        resolutionLeftButton.interactable = DisplayModeManager.CanSelectPreviousResolution;
        resolutionRightButton.interactable = DisplayModeManager.CanSelectNextResolution;
        resolutionValue.text = DisplayModeManager.ResolutionLabel;
    }

    protected override void OnDestroy()
    {
        DisplayModeManager.Changed -= RefreshDisplayModeButtons;
        base.OnDestroy();
    }
}
