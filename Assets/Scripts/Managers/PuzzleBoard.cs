using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PuzzleBoard : MonoBehaviour
{
    private const int ClickParticleCount = 6;

    private PuzzleStageRepository stageRepository;
    private PuzzleStageData currentStageData;

    [SerializeField] private PuzzleTile tilePrefab;
    [SerializeField] private UI_MainGame ui;
    [SerializeField] private Camera camera;
    [SerializeField] private Transform board;
    [SerializeField] private float tileSpacing = 125f;
    [SerializeField] private float stageTransitionHalfRotateDuration = 0.25f;
    [SerializeField] private TileScriptableObject[] tileInfoObjects;
    
    [Header("UI")]
    [SerializeField] private UI_StarNotification starNotification;
    [SerializeField] private Transform clearNotification;
    [SerializeField] private TMP_Text continueText;
    [SerializeField] private Button hintButton;
    [SerializeField] private ButtonKey undoButtonKey;
    [SerializeField] private ButtonKey redoButtonKey;
    [SerializeField] private ButtonKey resetButtonKey;
    [SerializeField] private Color enabledColor;
    [SerializeField] private Color disabledColor;

    [Header("Inputs")]
    [SerializeField] private InputActionReference confirm;
    [SerializeField] private InputActionReference click;

    [Header("Particles")]
    [SerializeField] private ParticleSystem successParticle;
    [SerializeField] private ParticleSystem clickParticle;

    private InputAction confirmInputAction;
    private InputAction clickInputAction;
    
    private int width;
    private int height;

    private PuzzleTile[] puzzleTiles;
    private PuzzleTile hintTile;
    private bool isHintShown;
    private TileInfo[,] stageInfo;
    private readonly Stack<char[]> undoHistory = new ();
    private readonly Stack<char[]> redoHistory = new ();

    private bool CanAcceptTileClick => isClickable && !isTileClickInProgress;
    private bool isClickable = true;
    private bool isTileClickInProgress;
    private bool isStageTransitionInProgress;
    private bool canLoadNextStage;

    private Color tileColor;
    private Definitions.GameMode currentMode;
    private int currentChapter = 1;
    private int currentStage = 1;
    private int maxClicks = 1;
    private int currentClicks = 0;
    private bool acquiredStar;
    private bool unlockedNextStage;
    private bool unlockedHardChapter;

    private void Awake()
    {
        confirmInputAction = confirm.action.Clone();
        clickInputAction = click.action.Clone();
        StartGame(GameManager.Instance.StageSelection);
    }

    private void OnEnable()
    {
        undoButtonKey.InputAction.action.performed += OnUndoAction;
        undoButtonKey.InputAction.action.Enable();

        redoButtonKey.InputAction.action.performed += OnRedoAction;
        redoButtonKey.InputAction.action.Enable();

        resetButtonKey.InputAction.action.performed += OnResetAction;
        resetButtonKey.InputAction.action.Enable();

        confirmInputAction.performed += OnConfirmAction;
        confirmInputAction.Enable();

        clickInputAction.performed += OnClickAction;
        clickInputAction.Enable();
    }

    private void OnDisable()
    {
        StopSuccessParticle();

        undoButtonKey.InputAction.action.performed -= OnUndoAction;
        undoButtonKey.InputAction.action.Disable();

        redoButtonKey.InputAction.action.performed -= OnRedoAction;
        redoButtonKey.InputAction.action.Disable();

        resetButtonKey.InputAction.action.performed -= OnResetAction;
        resetButtonKey.InputAction.action.Disable();

        confirmInputAction.performed -= OnConfirmAction;
        confirmInputAction.Disable();

        clickInputAction.performed -= OnClickAction;
        clickInputAction.Disable();
    }

    private void OnUndoAction(InputAction.CallbackContext context)
    {
        if (undoButtonKey.Button.interactable)
        {
            Undo();
        }
    }

    private void OnRedoAction(InputAction.CallbackContext context)
    {
        if (redoButtonKey.Button.interactable)
        {
            Redo();
        }
    }

    private void OnResetAction(InputAction.CallbackContext context)
    {
        if (resetButtonKey.Button.interactable)
        {
            Retry();
        }
    }

    private void OnConfirmAction(InputAction.CallbackContext context)
    {
        TryLoadNextStage();
    }

    private void OnClickAction(InputAction.CallbackContext context)
    {
        var pointer = (Pointer)context.control.device;
        var ray = camera.ScreenPointToRay(pointer.position.ReadValue());
        var distance = -ray.origin.y / ray.direction.y;
        clickParticle.transform.position = ray.GetPoint(distance);
        clickParticle.Emit(ClickParticleCount);

        TryLoadNextStage();
    }

    private void TryLoadNextStage()
    {
        if (canLoadNextStage)
        {
            LoadNextStage();
        }
    }

    private void StartGame(StageSelectionState stageSelection)
    {
        currentMode = stageSelection.Mode;
        stageRepository = new PuzzleStageRepository(currentMode);
        currentChapter = stageSelection.Chapter;
        currentStage = stageSelection.Stage;

        if (currentMode == Definitions.GameMode.Normal)
        {
            SteamManager.SetNormalStageProgress(GetHighestNormalProgressStage());
        }

        starNotification.Hide();
        clearNotification.gameObject.SetActive(false);
        
        hintButton.onClick.AddListener(ShowHint);

        if (DisplayModeManager.IsMobile)
        {
            undoButtonKey.KeyImage.enabled = false;
            redoButtonKey.KeyImage.enabled = false;
            resetButtonKey.KeyImage.enabled = false;
        }

        resetButtonKey.Button.onClick.AddListener(Retry);
        OnOffResetButton(false);

        undoButtonKey.Button.onClick.AddListener(Undo);
        OnOffUndoButton(false);

        redoButtonKey.Button.onClick.AddListener(Redo);
        OnOffRedoButton(false);

        LoadStage();
    }

    private void LoadStage()
    {
        canLoadNextStage = false;
        CancelInvoke(nameof(SetNextButtonActive));
        CancelInvoke(nameof(PlaySuccessParticle));
        CancelInvoke(nameof(SetStarNotificationActive));
        StopSuccessParticle();
        starNotification.Hide();
        clearNotification.gameObject.SetActive(false);
        OnOffResetButton(false);

        currentStageData = stageRepository.Load(currentChapter, currentStage);
        currentChapter = currentStageData.Chapter;
        currentStage = currentStageData.Stage;
        maxClicks = currentStageData.MaxClicks;
        currentClicks = 0;
        acquiredStar = false;
        unlockedNextStage = false;
        unlockedHardChapter = false;
        undoHistory.Clear();
        redoHistory.Clear();
        stageInfo = currentStageData.Tiles;
        width = currentStageData.Width;
        height = currentStageData.Height;
        var chapterData = GameManager.Instance.GetChapterData(currentChapter);
        GameManager.Instance.Sound.PlayBGM(chapterData.Bgm);
        tileColor = chapterData.TileColor;
        camera.backgroundColor = chapterData.BackgroundColor;
        
        ui.Init(currentChapter, currentStage, maxClicks, currentClicks, currentStageData.TutorialLkey, chapterData.BackgroundSprites);

        CreatePuzzle();
    }

#if UNITY_EDITOR
    private void OnGUI()
    {
        PuzzleDevelopmentGUI.Draw(this);
    }

    public void ReloadLevelInfo()
    {
        stageRepository.Reload();
        LoadStage();
        isClickable = true;
        isTileClickInProgress = false;
        isStageTransitionInProgress = false;
    }
#endif

    private float GetDistanceFromCenter(int x, int length)
    {
        return x - (length - 1) / 2.0f;
    }

    private void CreatePuzzle()
    {
        HideHint();

        foreach (Transform child in board)
        {
            Destroy(child.gameObject);
        }

        puzzleTiles = new PuzzleTile[width * height];

        for (var row = 0; row < width; row++)
        {
            for (var col = 0; col < height; col++)
            {
                var type = stageInfo[row, col].Type;
                var color = stageInfo[row, col].Color;

                var x = GetDistanceFromCenter(col, width) * tileSpacing;
                var y = -GetDistanceFromCenter(row, height) * tileSpacing;
                var pos = new Vector3(x, 0, y);

                var tile = Instantiate(tilePrefab, board);
                tile.transform.SetLocalPositionAndRotation(pos, Quaternion.identity);
                tile.Init(this, row, col, type, color, tileInfoObjects[GetIndexByType(type)], tileColor);
                puzzleTiles[row * width + col] = tile;
            }
        }

        hintButton.interactable = true;
        OnOffUndoButton(false);
        OnOffRedoButton(false);

        if (currentStageData.ShowHint)
        {
            ShowHint(false);
        }
    }

    public bool CanChangeTileColor(int row, int col)
    {
        return row >= 0 && row < width && col >= 0 && col < height;
    }

    public bool TryBeginTileClick()
    {
        if (!CanAcceptTileClick)
        {
            return false;
        }

        isTileClickInProgress = true;
        return true;
    }

    public void CompleteTileClick()
    {
        isTileClickInProgress = false;
    }

    public async Task ChangeTileColor(int row, int col, float delay)
    {
        if (!CanChangeTileColor(row, col))
        {
            return;
        }

        if (stageInfo[row, col].Type == '!')
        {
            return;
        }

        stageInfo[row, col].Color = stageInfo[row, col].Color == 'W' ? 'B' : 'W';

        var tile = puzzleTiles[row * width + col];
        tile.color = stageInfo[row, col].Color;
        tile.type = stageInfo[row, col].Type;

        await Task.WhenAll(
            tile.StartRotate(delay),
            tile.RefreshColorWithDelay(delay)
        );
    }

    public Task ChangeLinkTiles(char linkType, float delayInterval)
    {
        var tasks = new List<Task>();
        var delay = 0f;

        foreach (var tile in puzzleTiles)
        {
            if (tile.type != linkType)
            {
                continue;
            }

            tasks.Add(ChangeTileColor(tile.row, tile.col, delay));
            delay += delayInterval;
        }

        return Task.WhenAll(tasks);
    }

    public Task ChangeAllTiles(float delayInterval)
    {
        var tasks = new List<Task>();
        var delay = 0f;

        for (var index = 0; index < puzzleTiles.Length; index++)
        {
            var tile = puzzleTiles[index];
            tasks.Add(ChangeTileColor(tile.row, tile.col, delay));
            delay += delayInterval;
        }

        return Task.WhenAll(tasks);
    }

    public static bool IsLinkType(char type)
    {
        return type == '(' || type == ')';
    }

    private int GetIndexByType(char type)
    {
        return type switch
        {
            '.' => 0,
            '+' => 1,
            '*' => 2,
            '!' => 3,
            '(' => 4,
            ')' => 5,
            '@' => 6,
            _ => -1
        };
    }

    private bool CheckStageClear()
    {
        return puzzleTiles.All(tile => tile.color == 'W');
    }

    public void RecordUndoState()
    {
        redoHistory.Clear();
        undoHistory.Push(CaptureTileColors());
        OnOffUndoButton(true);
        OnOffRedoButton(false);
    }

    private void OnOffUndoButton(bool isOn)
    {
        undoButtonKey.Button.interactable = isOn;
        undoButtonKey.KeyImage.color = isOn ? enabledColor : disabledColor;
    }

    private void OnOffRedoButton(bool isOn)
    {
        redoButtonKey.Button.interactable = isOn;
        redoButtonKey.KeyImage.color = isOn ? enabledColor : disabledColor;
    }

    private void OnOffResetButton(bool isOn)
    {
        resetButtonKey.Button.interactable = isOn;
        resetButtonKey.KeyImage.color = isOn ? enabledColor : disabledColor;
    }

    private char[] CaptureTileColors()
    {
        var colors = new char[width * height];
        for (var row = 0; row < width; row++)
        {
            for (var col = 0; col < height; col++)
            {
                colors[row * width + col] = puzzleTiles[row * width + col].color;
            }
        }

        return colors;
    }

    private async Task RestoreTileColors(char[] colors, bool isUndo)
    {
        var tasks = new List<Task>();
        var delay = 0f;
        const float delayInterval = 0.02f;

        for (var row = 0; row < width; row++)
        {
            for (var col = 0; col < height; col++)
            {
                var color = colors[row * width + col];
                var tile = puzzleTiles[row * width + col];
                if (tile.color != color)
                {
                    var tileDelay = delay;
                    tasks.Add(isUndo ? tile.StartUndoRotate(tileDelay) : tile.StartRotate(tileDelay));
                    tasks.Add(tile.SetColorWithDelay(color, tileDelay));
                    delay += delayInterval;
                }

                stageInfo[row, col].Color = color;
            }
        }

        await Task.WhenAll(tasks);
    }

    public void TileClicked()
    {
        if (!isClickable)
        {
            return;
        }

        OnOffResetButton(true);
        HideHint();
        hintButton.interactable = false;
        currentClicks++;
        GameManager.Instance.Sound.PlaySFX(Definitions.SoundType.Flip);
        ui.UpdateClicks(currentClicks, maxClicks);

        if (CheckStageClear())
        {
            CompleteStage();
        }
    }

    private void CompleteStage()
    {
        isClickable = false;
        OnOffUndoButton(false);
        OnOffRedoButton(false);
        OnOffResetButton(false);
        acquiredStar = TryUnlockStageStar();
        unlockedNextStage = TryUnlockNextStage();
        TryUnlockChapterAchievements();
        Invoke(nameof(PlaySuccessParticle), 0.3f);
        Invoke(nameof(SetNextButtonActive), 0.5f);
        if (acquiredStar)
        {
            Invoke(nameof(SetStarNotificationActive), 1.5f);
        }
    }

    private bool TryUnlockStageStar()
    {
        if (currentClicks > maxClicks)
        {
            return false;
        }

        return SaveManager.UnlockStar(currentMode, currentChapter, currentStage);
    }

    private bool TryUnlockNextStage()
    {
        var clearedStageCount = SaveManager.GetClearedStageCount(currentMode, currentChapter);
        var clearedNewStage = currentStage > clearedStageCount;
        if (clearedNewStage)
        {
            SaveManager.SetClearedStageCount(currentMode, currentChapter, currentStage);
            if (currentMode == Definitions.GameMode.Normal &&
                currentStage == stageRepository.GetStageCount(currentChapter))
            {
                SaveManager.UnlockHardMode();
                unlockedHardChapter = true;
            }

            if (currentMode == Definitions.GameMode.Normal)
            {
                SteamManager.SetNormalStageProgress(stageRepository.GetProgressStage(currentChapter, currentStage));
            }
        }

        var nextProgressStage = stageRepository.GetProgressStage(currentChapter, currentStage) + 1;
        if (nextProgressStage > stageRepository.TotalStageCount)
        {
            return false;
        }

        var nextChapter = stageRepository.GetChapter(nextProgressStage);
        if (currentMode == Definitions.GameMode.Hard && nextChapter != currentChapter)
        {
            var normalStageRepository = new PuzzleStageRepository(Definitions.GameMode.Normal);
            return SaveManager.IsChapterCleared(
                Definitions.GameMode.Normal,
                nextChapter,
                normalStageRepository.GetStageCount(nextChapter));
        }

        return clearedNewStage;
    }

    private int GetHighestNormalProgressStage()
    {
        var highestProgressStage = 0;
        for (var chapter = 1; chapter <= stageRepository.TotalChapterCount; chapter++)
        {
            var clearedStageCount = SaveManager.GetClearedStageCount(Definitions.GameMode.Normal, chapter);
            if (clearedStageCount > 0)
            {
                highestProgressStage = Mathf.Max(
                    highestProgressStage,
                    stageRepository.GetFirstProgressStage(chapter) + clearedStageCount - 1);
            }
        }

        return highestProgressStage;
    }

    private void TryUnlockChapterAchievements()
    {
        var stageCount = stageRepository.GetStageCount(currentChapter);
        for (var stage = 1; stage <= stageCount; stage++)
        {
            if (!SaveManager.HasStar(currentMode, currentChapter, stage))
            {
                return;
            }
        }

        var achievementId = currentMode == Definitions.GameMode.Normal
            ? $"ACHIEVEMENT_CHAPTER_{currentChapter}_PERFECT"
            : $"ACHIEVEMENT_HARD_{currentChapter}_PERFECT";
        SteamManager.UnlockAchievement(achievementId);
    }

    private void SetNextButtonActive()
    {
        continueText.gameObject.SetActive(false);
        GameManager.Instance.Sound.PlaySFX(Definitions.SoundType.StageClear);
        
        clearNotification.transform.rotation = Quaternion.Euler(0, 270, 0);
        clearNotification.transform.DORotate(Vector3.zero, 0.5f)
            .OnComplete(() => canLoadNextStage = !acquiredStar);
        clearNotification.gameObject.SetActive(true);
        if (!acquiredStar)
        {
            ShowContinueText();
        }

        OnOffUndoButton(false);
        OnOffRedoButton(false);
        OnOffResetButton(false);
    }

    private void PlaySuccessParticle()
    {
        StopSuccessParticle();
        successParticle.Play();
    }

    private void StopSuccessParticle()
    {
        successParticle.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private void SetStarNotificationActive()
    {
        starNotification.Play(() =>
        {
            ShowContinueText();
            canLoadNextStage = true;
        });
    }

    private void ShowContinueText()
    {
        continueText.DOKill();
        continueText.alpha = 0f;
        continueText.gameObject.SetActive(true);
        continueText.DOFade(1f, 0.3f)
            .SetUpdate(true)
            .SetLink(continueText.gameObject, LinkBehaviour.KillOnDisable);
    }

    public void Retry()
    {
        if (isTileClickInProgress || currentClicks <= 0)
        {
            return;
        }
        
        GameManager.Instance.Sound.PlaySFX(Definitions.SoundType.Reset);
        currentClicks = 0;
        undoHistory.Clear();
        redoHistory.Clear();
        LoadStage();
        isClickable = true;
    }

    private async void Undo()
    {
        if (isTileClickInProgress || currentClicks <= 0 || undoHistory.Count <= 0)
        {
            return;
        }

        CancelInvoke(nameof(SetNextButtonActive));
        CancelInvoke(nameof(PlaySuccessParticle));
        CancelInvoke(nameof(SetStarNotificationActive));

        GameManager.Instance.Sound.PlaySFX(Definitions.SoundType.Undo);
        isClickable = false;
        OnOffUndoButton(false);
        OnOffRedoButton(false);
        currentClicks--;
        acquiredStar = false;
        ui.UpdateClicks(currentClicks, maxClicks);
        redoHistory.Push(CaptureTileColors());
        await RestoreTileColors(undoHistory.Pop(), true);

        starNotification.Hide();
        clearNotification.gameObject.SetActive(false);
        hintButton.interactable = currentClicks == 0;
        OnOffResetButton(currentClicks > 0);
        OnOffUndoButton(undoHistory.Count > 0);
        OnOffRedoButton(redoHistory.Count > 0);
        isClickable = true;
    }

    private async void Redo()
    {
        if (isTileClickInProgress || redoHistory.Count <= 0)
        {
            return;
        }

        GameManager.Instance.Sound.PlaySFX(Definitions.SoundType.Undo);
        isClickable = false;
        OnOffUndoButton(false);
        OnOffRedoButton(false);
        currentClicks++;
        ui.UpdateClicks(currentClicks, maxClicks);
        undoHistory.Push(CaptureTileColors());
        await RestoreTileColors(redoHistory.Pop(), false);

        hintButton.interactable = false;
        OnOffResetButton(true);
        OnOffUndoButton(undoHistory.Count > 0);
        OnOffRedoButton(redoHistory.Count > 0);
        isClickable = true;

        if (CheckStageClear())
        {
            CompleteStage();
        }
    }

    private async void LoadNextStage()
    {
        if (isStageTransitionInProgress)
        {
            return;
        }

        canLoadNextStage = false;
        StopSuccessParticle();

        var progressStage = stageRepository.GetProgressStage(currentChapter, currentStage) + 1;
        if (progressStage > stageRepository.TotalStageCount)
        {
            isStageTransitionInProgress = true;
            CancelInvoke(nameof(SetStarNotificationActive));
            starNotification.Hide();
            clearNotification.gameObject.SetActive(false);
            if (unlockedHardChapter)
            {
                await ui.PlayChapterUnlock(currentChapter, false);
            }
            GameManager.Instance.SetChapter(currentChapter);
            SceneManager.LoadScene(Definitions.ChapterSelectSceneName);
            return;
        }

        var nextChapter = stageRepository.GetChapter(progressStage);

        isStageTransitionInProgress = true;
        starNotification.Hide();
        clearNotification.gameObject.SetActive(false);
        hintButton.interactable = false;
        OnOffResetButton(false);
        OnOffUndoButton(false);
        OnOffRedoButton(false);

        isClickable = false;

        if (currentMode == Definitions.GameMode.Hard && nextChapter != currentChapter)
        {
            GameManager.Instance.SetChapter(unlockedNextStage ? nextChapter : currentChapter);
            if (unlockedNextStage)
            {
                UI_ChapterSelect.OpenStageSelectOnAwake = true;
            }

            SceneManager.LoadScene(Definitions.ChapterSelectSceneName);
            return;
        }

        if (nextChapter != currentChapter && unlockedNextStage)
        {
            CancelInvoke(nameof(SetStarNotificationActive));
            await ui.PlayChapterUnlock(currentChapter, true);
            GameManager.Instance.SetChapter(nextChapter);
            UI_ChapterSelect.OpenStageSelectOnAwake = true;
            SceneManager.LoadScene(Definitions.ChapterSelectSceneName);
            return;
        }

        await board.DOLocalRotate(Vector3.forward * 90f, stageTransitionHalfRotateDuration).SetEase(Ease.InQuad).AsyncWaitForCompletion();

        currentChapter = nextChapter;
        currentStage = stageRepository.GetStage(progressStage);
        GameManager.Instance.SetStage(currentChapter, currentStage);

        currentClicks = 0;
        undoHistory.Clear();
        redoHistory.Clear();
        LoadStage();

        board.localRotation = Quaternion.Euler(0f, 0f, -90f);
        await board.DOLocalRotate(Vector3.zero, stageTransitionHalfRotateDuration).SetEase(Ease.OutQuad).AsyncWaitForCompletion();
        board.localRotation = Quaternion.identity;

        isStageTransitionInProgress = false;
        isClickable = true;
    }

    private void ShowHint()
    {
        ShowHint(true);
    }

    private void ShowHint(bool playSfx)
    {
        hintTile = puzzleTiles[currentStageData.HintPosition.x * width + currentStageData.HintPosition.y];
        hintTile.ShowHint();
        if (playSfx)
        {
            GameManager.Instance.Sound.PlaySFX(Definitions.SoundType.Hint);
        }

        isHintShown = true;
        hintButton.interactable = false;
    }

    private void HideHint()
    {
        if (!isHintShown)
        {
            return;
        }

        hintTile.HideHint();
        isHintShown = false;
    }

    private void OnDestroy()
    {
        confirmInputAction.Dispose();
        clickInputAction.Dispose();
    }
}

[Serializable]
public struct ButtonKey
{
    public InputActionReference InputAction;
    public Button Button;
    public Image KeyImage;
}
