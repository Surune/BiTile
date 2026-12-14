using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public abstract class UI_OptionsBase : MonoBehaviour
{
    [SerializeField] private Button closeButton;
    [SerializeField] private InputActionReference backAction;

    [Header("Localization")]
    [SerializeField] private Transform languageButtons;
    [SerializeField] private UI_LanguageButton languageButton;

    [Header("Savefile")]
    [SerializeField] private Button resetButton;
    [SerializeField] private UI_ResetConfirmationPopup resetConfirmationPopupPrefab;

    private UI_ResetConfirmationPopup resetConfirmationPopup;
    private InputAction backInputAction;
    private bool isTransitioning;

    protected static SoundManager Sound => GameManager.Instance.Sound;

    protected static void PlaySelectSound()
    {
        Sound.PlaySFX(Definitions.SoundType.Select);
    }

    protected void Awake()
    {
        closeButton.onClick.AddListener(Close);
        backInputAction = backAction.action.Clone();
        resetButton.onClick.AddListener(OpenResetConfirmation);
        InitControls();
        InitLanguageButtons();
        resetConfirmationPopup = Instantiate(resetConfirmationPopupPrefab, transform);
    }

    protected abstract void InitControls();

    protected void OnEnable()
    {
        backInputAction.Enable();
    }

    protected void OnDisable()
    {
        backInputAction.Disable();
    }

    protected void Update()
    {
        if (!backInputAction.WasPressedThisFrame())
            return;

        if (resetConfirmationPopup.IsOpen)
            resetConfirmationPopup.Close();
        else
            Close();
    }

    private void OpenResetConfirmation()
    {
        PlaySelectSound();
        resetConfirmationPopup.Open(ConfirmReset);
    }

    private void ConfirmReset()
    {
        SaveManager.Reset();
        GameManager.Instance.ResetStageSelection();
        Close();
    }

    private void InitLanguageButtons()
    {
        for (var index = 0; index < Localization.SupportedLocales.Length; index++)
        {
            var button = Instantiate(languageButton, languageButtons);
            button.Init(index);
        }
    }

    private void Close()
    {
        if (isTransitioning)
            return;

        PlaySelectSound();
        if (gameObject.scene.name == Definitions.OptionSceneName)
        {
            isTransitioning = true;
            FindFirstObjectByType<UI_Lobby>().RestoreAfterOptionsClose();
            SceneManager.UnloadSceneAsync(Definitions.OptionSceneName);
            return;
        }

        gameObject.SetActive(false);
    }

    protected virtual void OnDestroy()
    {
        backInputAction.Dispose();
    }
}
