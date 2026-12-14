using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UI_MobileOptions : UI_OptionsBase
{
    [SerializeField] private Button bgmMuteButton;
    [SerializeField] private TMP_Text bgmValue;
    [SerializeField] private Button sfxMuteButton;
    [SerializeField] private TMP_Text sfxValue;

    protected override void InitControls()
    {
        InitMuteButton(bgmMuteButton, Sound.ToggleBgmMute);
        InitMuteButton(sfxMuteButton, Sound.ToggleSfxMute);
        RefreshLabels();
    }

    private void InitMuteButton(Button button, System.Action toggle)
    {
        button.onClick.AddListener(() =>
        {
            toggle();
            RefreshLabels();
            PlaySelectSound();
        });
    }

    private void RefreshLabels()
    {
        bgmValue.text = Sound.BgmMuted ? "OFF" : "ON";
        sfxValue.text = Sound.SfxMuted ? "OFF" : "ON";
    }
}
