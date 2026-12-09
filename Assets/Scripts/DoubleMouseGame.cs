using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace DoubleMouse
{
    public class DoubleMouseGame : MonoBehaviour
    {
        private enum GameState
        {
            GameSelect,
            StarTitle,
            StarPlaying,
            StarResult,
            RhythmMenu,
            RhythmPlaying,
            RhythmResult,
            CardMenu,
            CardPlaying,
            Settings
        }

        private enum CaptureTarget
        {
            None,
            Left,
            Right
        }

        private sealed class ActiveStar
        {
            public RectTransform Rect;
            public Image Image;
            public float SpawnTime;
            public float HitRadius;
        }

        private sealed class PopEffect
        {
            public RectTransform Rect;
            public Image Image;
            public float Elapsed;
            public float Duration;
            public Color BaseColor;
        }

        private const float RefWidth = 1920f;
        private const float RefHeight = 1080f;
        private const float GameDuration = 30f;
        private const float StarSize = 108f;

        private static readonly Color BgColor = new Color32(27, 4, 50, 255);          // #1B0432
        private static readonly Color YellowButtonColor = new Color32(255, 214, 0, 255); // #FFD600
        private static readonly Color YellowStarColor = new Color32(255, 232, 0, 255);
        private static readonly Color DarkTextColor = new Color32(24, 12, 40, 255);
        private static readonly Color BlueMouseColor = new Color32(41, 182, 246, 255); // #29B6F6
        private static readonly Color RedMouseColor = new Color32(239, 68, 68, 255);   // #EF4444
        private static readonly Color SecondaryBtnColor = new Color32(55, 22, 92, 255);
        private static readonly Color PanelColor = new Color32(36, 12, 66, 248);

        private GameState _state = GameState.GameSelect;
        private GameState _settingsReturnState = GameState.StarTitle;
        private CaptureTarget _captureTarget = CaptureTarget.None;

        private Font _uiFont;
        private Sprite _starSprite;
        private Sprite _crosshairSprite;
        private Sprite _roundedRectSprite;
        private Sprite _circleSprite;
        private Sprite _ringSprite;

        private AudioSource _audioSource;
        private AudioSource _musicSource;
        private AudioClip _popClip;
        private AudioClip _finishClip;

        private RectTransform _canvasRect;

        // Panels
        private GameObject _gameSelectPanel;
        private GameObject _titlePanel;
        private GameObject _settingsPanel;
        private GameObject _playPanel;
        private GameObject _resultPanel;
        private GameObject _rhythmMenuPanel;
        private GameObject _rhythmPlayPanel;
        private GameObject _rhythmResultPanel;
        private GameObject _cardMenuPanel;
        private GameObject _cardPlayPanel;

        // Game Select UI
        private Text _selectStatusText;
        private GameObject _selectWarningBox;

        // Star Title UI
        private Text _titleStatusText;
        private GameObject _permissionWarningBox;

        // Rhythm Menu UI
        private RhythmDifficulty _selectedDifficulty = RhythmDifficulty.Hard;
        private Button[] _difficultyButtons;
        private Image[] _difficultyButtonImages;
        private Text[] _difficultyButtonTexts;
        private Text _rhythmSpeedLabel;
        private Slider _rhythmSpeedSlider;
        private Text _rhythmMenuStatusText;
        private GameObject _rhythmWarningBox;

        // Rhythm Result UI
        private Text _rhythmResultTitleText;
        private Text _rhythmResultScoreText;
        private Text _rhythmResultDetailText;
        private Button _rhythmRetryButton;
        private Button _rhythmMenuBackButton;
        private RhythmGameController _rhythmController;

        // Card Menu & Controller
        private Text _cardMenuStatusText;
        private GameObject _cardWarningBox;
        private CardGameController _cardController;

        // Settings UI
        private Text _settingsLeftLabel;
        private Text _settingsRightLabel;
        private Text _settingsCaptureHint;
        private Text _leftSensitivityLabel;
        private Slider _leftSensitivitySlider;
        private Text _rightSensitivityLabel;
        private Slider _rightSensitivitySlider;
        private Image _leftActivityDot;
        private Image _rightActivityDot;
        private float _leftActivityGlow;
        private float _rightActivityGlow;

        // Play UI
        private RectTransform _starsLayer;
        private RectTransform _effectsLayer;
        private Text _timerText;
        private Text _playWarningText;
        private RectTransform _blueCrosshair;
        private RectTransform _redCrosshair;
        private RectTransform _blueLine;
        private RectTransform _redLine;
        private float _bluePulse;
        private float _redPulse;
        private Vector2 _bluePos;
        private Vector2 _redPos;

        // Result UI
        private Text _resultScoreText;
        private Button _retryButton;
        private Button _backTitleButton;
        private float _resultUnlockTimer;

        // Gameplay state
        private const string LeftSensKey = "DM_LeftSens";
        private const string RightSensKey = "DM_RightSens";
        private const string RhythmSpeedKey = "DM_RhythmSpeed";
        private float _leftSensitivity = 1.25f;
        private float _rightSensitivity = 1.25f;
        private float _rhythmApproachSpeed = 1.0f;
        private float _remainingTime;
        private float _spawnTimer;
        private int _score;
        private readonly List<ActiveStar> _stars = new List<ActiveStar>(32);
        private readonly List<PopEffect> _effects = new List<PopEffect>(32);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<DoubleMouseGame>() != null)
            {
                return;
            }
            var go = new GameObject("DoubleMouseGame");
            go.AddComponent<DoubleMouseGame>();
        }

        private void Awake()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                cam.backgroundColor = BgColor;
                cam.clearFlags = CameraClearFlags.SolidColor;
            }

            _uiFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Hiragino Sans", "Hiragino Kaku Gothic ProN", "Yu Gothic UI", "Yu Gothic", "Meiryo", "MS Gothic", "Segoe UI", "Arial" },
                48
            );

            _starSprite = ProceduralSprites.CreateStarSprite(256);
            _crosshairSprite = ProceduralSprites.CreateCrosshairSprite(128);
            _roundedRectSprite = ProceduralSprites.CreateRoundedRectSprite(96, 18);
            _circleSprite = ProceduralSprites.CreateCircleSprite(64);
            _ringSprite = ProceduralSprites.CreateRingSprite(128);

            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.playOnAwake = false;
            _popClip = ProceduralSprites.CreatePopSound();
            _finishClip = ProceduralSprites.CreateFinishSound();

            _leftSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(LeftSensKey, 1.25f), 0.2f, 4.0f);
            _rightSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(RightSensKey, 1.25f), 0.2f, 4.0f);
            _rhythmApproachSpeed = Mathf.Clamp(PlayerPrefs.GetFloat(RhythmSpeedKey, 1.0f), 0.5f, 2.5f);

            EnsureEventSystem();
            BuildCanvasUI();

            MultiMouseInput.Initialize();
            SetState(GameState.GameSelect);
        }

        private void OnDestroy()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            MultiMouseInput.Shutdown();
        }

        private void OnApplicationQuit()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            MultiMouseInput.Shutdown();
        }

        private void Update()
        {
            MultiMouseInput.PollAll();

            if (WasEscapePressedThisFrame())
            {
                if (_captureTarget != CaptureTarget.None)
                {
                    _captureTarget = CaptureTarget.None;
                    UpdateSettingsUI();
                }
                else if (_state == GameState.Settings)
                {
                    SetState(_settingsReturnState);
                }
                else if (_state == GameState.StarPlaying)
                {
                    SetState(GameState.StarTitle);
                }
                else if (_state == GameState.RhythmPlaying)
                {
                    SetState(GameState.RhythmMenu);
                }
                else if (_state == GameState.CardPlaying)
                {
                    SetState(GameState.CardMenu);
                }
                else if (_state == GameState.StarTitle || _state == GameState.RhythmMenu || _state == GameState.CardMenu)
                {
                    SetState(GameState.GameSelect);
                }
            }

            switch (_state)
            {
                case GameState.GameSelect:
                    UpdateStatusAndWarning(_selectStatusText, _selectWarningBox);
                    break;
                case GameState.StarTitle:
                    UpdateTitle();
                    break;
                case GameState.RhythmMenu:
                    UpdateStatusAndWarning(_rhythmMenuStatusText, _rhythmWarningBox);
                    break;
                case GameState.CardMenu:
                    UpdateStatusAndWarning(_cardMenuStatusText, _cardWarningBox);
                    break;
                case GameState.Settings:
                    UpdateSettings();
                    break;
                case GameState.StarPlaying:
                    UpdatePlaying();
                    break;
                case GameState.RhythmPlaying:
                    _rhythmController?.Tick(_leftSensitivity, _rightSensitivity);
                    break;
                case GameState.CardPlaying:
                    _cardController?.Tick(_leftSensitivity, _rightSensitivity);
                    break;
                case GameState.StarResult:
                    if (_resultUnlockTimer > 0f)
                    {
                        _resultUnlockTimer -= Time.deltaTime;
                        if (_resultUnlockTimer <= 0f)
                        {
                            _resultUnlockTimer = 0f;
                            _retryButton.interactable = true;
                            _backTitleButton.interactable = true;
                        }
                    }
                    break;
                case GameState.RhythmResult:
                    if (_resultUnlockTimer > 0f)
                    {
                        _resultUnlockTimer -= Time.deltaTime;
                        if (_resultUnlockTimer <= 0f)
                        {
                            _resultUnlockTimer = 0f;
                            _rhythmRetryButton.interactable = true;
                            _rhythmMenuBackButton.interactable = true;
                        }
                    }
                    break;
            }

            UpdateEffects();
        }

        private static bool WasEscapePressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        private void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null)
            {
                return;
            }
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            esGo.AddComponent<InputSystemUIInputModule>();
#else
            esGo.AddComponent<StandaloneInputModule>();
#endif
        }

        private void BuildCanvasUI()
        {
            var canvasGo = new GameObject("GameCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(RefWidth, RefHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            _canvasRect = canvasGo.GetComponent<RectTransform>();

            // Background image so ScreenSpaceOverlay always renders exact #1B0432 even on aspect ratios
            var bgImg = CreateImage("Background", _canvasRect, null, BgColor);
            StretchFull(bgImg.rectTransform);
            bgImg.raycastTarget = false;

            BuildGameSelectPanel();
            BuildTitlePanel();
            BuildPlayPanel();
            BuildResultPanel();
            BuildRhythmPanels();
            BuildCardPanels();
            BuildSettingsPanel();
        }

        private void BuildGameSelectPanel()
        {
            _gameSelectPanel = CreatePanel("GameSelectPanel", _canvasRect);

            var starGameBtn = CreateStyledButton(
                "SelectStarGameBtn",
                _gameSelectPanel.transform,
                "星集め",
                new Vector2(0f, 165f),
                new Vector2(400f, 118f),
                YellowButtonColor,
                DarkTextColor,
                46
            );
            starGameBtn.onClick.AddListener(() => SetState(GameState.StarTitle));

            var rhythmGameBtn = CreateStyledButton(
                "SelectRhythmGameBtn",
                _gameSelectPanel.transform,
                "音ゲー",
                new Vector2(0f, 15f),
                new Vector2(400f, 118f),
                YellowButtonColor,
                DarkTextColor,
                46
            );
            rhythmGameBtn.onClick.AddListener(() => SetState(GameState.RhythmMenu));

            var cardGameBtn = CreateStyledButton(
                "SelectCardGameBtn",
                _gameSelectPanel.transform,
                "カードゲーム",
                new Vector2(0f, -135f),
                new Vector2(400f, 118f),
                YellowButtonColor,
                DarkTextColor,
                44
            );
            cardGameBtn.onClick.AddListener(() => SetState(GameState.CardMenu));

            _selectStatusText = CreateText(
                "SelectStatus",
                _gameSelectPanel.transform,
                "",
                new Vector2(0f, -285f),
                new Vector2(1400f, 70f),
                24,
                new Color(0.84f, 0.80f, 0.94f, 0.9f),
                FontStyle.Normal,
                TextAnchor.MiddleCenter
            );

            _selectWarningBox = CreatePermissionWarningBox(_gameSelectPanel.transform, new Vector2(0f, -400f));
        }

        private void BuildTitlePanel()
        {
            _titlePanel = CreatePanel("TitlePanel", _canvasRect);

            CreateText(
                "StarTitleHeader",
                _titlePanel.transform,
                "星集め",
                new Vector2(0f, 185f),
                new Vector2(600f, 80f),
                48,
                Color.white,
                FontStyle.Bold,
                TextAnchor.MiddleCenter
            );

            var startBtn = CreateStyledButton(
                "StartButton",
                _titlePanel.transform,
                "スタート",
                new Vector2(0f, 45f),
                new Vector2(360f, 108f),
                YellowButtonColor,
                DarkTextColor,
                46
            );
            startBtn.onClick.AddListener(() => SetState(GameState.StarPlaying));

            var settingsBtn = CreateStyledButton(
                "MouseSettingsButton",
                _titlePanel.transform,
                "マウス設定",
                new Vector2(0f, -80f),
                new Vector2(280f, 70f),
                SecondaryBtnColor,
                Color.white,
                28
            );
            settingsBtn.onClick.AddListener(() => OpenSettings(GameState.StarTitle));

            var backSelectBtn = CreateStyledButton(
                "BackToSelectFromStarBtn",
                _titlePanel.transform,
                "ゲーム選択へ",
                new Vector2(0f, -168f),
                new Vector2(240f, 56f),
                SecondaryBtnColor,
                new Color(0.9f, 0.86f, 1f, 0.9f),
                23
            );
            backSelectBtn.onClick.AddListener(() => SetState(GameState.GameSelect));

            _titleStatusText = CreateText(
                "TitleStatus",
                _titlePanel.transform,
                "",
                new Vector2(0f, -265f),
                new Vector2(1400f, 70f),
                24,
                new Color(0.84f, 0.80f, 0.94f, 0.9f),
                FontStyle.Normal,
                TextAnchor.MiddleCenter
            );

            _permissionWarningBox = CreatePermissionWarningBox(_titlePanel.transform, new Vector2(0f, -385f));
        }

        private GameObject CreatePermissionWarningBox(Transform parent, Vector2 pos)
        {
            var box = new GameObject("PermissionWarning");
            box.transform.SetParent(parent, false);
            var warnRect = box.AddComponent<RectTransform>();
            warnRect.anchoredPosition = pos;
            warnRect.sizeDelta = new Vector2(1060f, 110f);

            var warnBg = box.AddComponent<Image>();
            warnBg.sprite = _roundedRectSprite;
            warnBg.type = Image.Type.Sliced;
            warnBg.color = new Color32(95, 32, 32, 230);

            CreateText(
                "WarnLabel",
                box.transform,
                "「入力監視」権限がありません。システム設定 → プライバシーとセキュリティ → 入力監視 でUnityを許可して再起動してください。",
                new Vector2(-115f, 0f),
                new Vector2(760f, 90f),
                21,
                new Color32(255, 224, 178, 255),
                FontStyle.Bold,
                TextAnchor.MiddleLeft
            );

            var reqBtn = CreateStyledButton(
                "RequestPermBtn",
                box.transform,
                "権限をリクエスト",
                new Vector2(395f, 0f),
                new Vector2(220f, 60f),
                YellowButtonColor,
                DarkTextColor,
                22
            );
            reqBtn.onClick.AddListener(() =>
            {
                MultiMouseInput.RequestPermission();
                MultiMouseInput.Initialize();
            });

            return box;
        }

        private void BuildRhythmPanels()
        {
            // 1. Rhythm Menu Panel
            _rhythmMenuPanel = CreatePanel("RhythmMenuPanel", _canvasRect);

            CreateText(
                "RhythmMenuHeader",
                _rhythmMenuPanel.transform,
                "音ゲー",
                new Vector2(0f, 385f),
                new Vector2(600f, 70f),
                50,
                Color.white,
                FontStyle.Bold,
                TextAnchor.MiddleCenter
            );

            // Difficulty selector rows: 5 preset + 3 custom slots
            string[] diffNames = { "EASY", "NORMAL", "HARD", "EXPERT", "MASTER", "創作譜面 A", "創作譜面 B", "創作譜面 C" };
            _difficultyButtons = new Button[8];
            _difficultyButtonImages = new Image[8];
            _difficultyButtonTexts = new Text[8];

            for (int i = 0; i < 5; i++)
            {
                var diff = (RhythmDifficulty)i;
                var btn = CreateStyledButton(
                    $"DiffBtn_{diffNames[i]}",
                    _rhythmMenuPanel.transform,
                    diffNames[i],
                    new Vector2((i - 2) * 204f, 295f),
                    new Vector2(186f, 64f),
                    SecondaryBtnColor,
                    Color.white,
                    24
                );
                btn.onClick.AddListener(() =>
                {
                    _selectedDifficulty = diff;
                    RefreshDifficultyButtons();
                });
                _difficultyButtons[i] = btn;
                _difficultyButtonImages[i] = btn.GetComponent<Image>();
                _difficultyButtonTexts[i] = btn.GetComponentInChildren<Text>();
            }

            for (int i = 5; i < 8; i++)
            {
                var diff = (RhythmDifficulty)i;
                var btn = CreateStyledButton(
                    $"DiffBtn_Custom{i - 4}",
                    _rhythmMenuPanel.transform,
                    diffNames[i],
                    new Vector2((i - 6) * 255f, 218f),
                    new Vector2(230f, 56f),
                    SecondaryBtnColor,
                    Color.white,
                    22
                );
                btn.onClick.AddListener(() =>
                {
                    _selectedDifficulty = diff;
                    RefreshDifficultyButtons();
                });
                _difficultyButtons[i] = btn;
                _difficultyButtonImages[i] = btn.GetComponent<Image>();
                _difficultyButtonTexts[i] = btn.GetComponentInChildren<Text>();
            }

            // Approach ring speed slider row
            _rhythmSpeedLabel = CreateText(
                "RhythmSpeedLabel",
                _rhythmMenuPanel.transform,
                "",
                new Vector2(-215f, 138f),
                new Vector2(420f, 44f),
                24,
                new Color32(0, 240, 255, 255),
                FontStyle.Bold,
                TextAnchor.MiddleLeft
            );

            _rhythmSpeedSlider = CreateSlider(
                _rhythmMenuPanel.transform,
                new Vector2(185f, 138f),
                new Vector2(340f, 32f),
                0.5f,
                2.5f,
                _rhythmApproachSpeed,
                new Color32(0, 240, 255, 255)
            );
            _rhythmSpeedSlider.onValueChanged.AddListener(val =>
            {
                _rhythmApproachSpeed = val;
                PlayerPrefs.SetFloat(RhythmSpeedKey, _rhythmApproachSpeed);
                UpdateRhythmSpeedLabel();
            });

            RefreshDifficultyButtons();

            CreateText(
                "RhythmRules",
                _rhythmMenuPanel.transform,
                "水色ノーツ = 左マウス（青）  ／  黄色ノーツ = 右マウス（橙）\n" +
                "Tap(○) & Long(▶▶▶): 右マウスは左クリ（左マウスは右クリ）   |   Critical(☆): 反対のクリック",
                new Vector2(0f, 55f),
                new Vector2(1400f, 74f),
                22,
                new Color32(215, 235, 255, 235),
                FontStyle.Normal,
                TextAnchor.MiddleCenter
            );

            var rhythmStartBtn = CreateStyledButton(
                "RhythmStartBtn",
                _rhythmMenuPanel.transform,
                "スタート",
                new Vector2(0f, -62f),
                new Vector2(360f, 102f),
                YellowButtonColor,
                DarkTextColor,
                44
            );
            rhythmStartBtn.onClick.AddListener(() => SetState(GameState.RhythmPlaying));

            var rhythmSettingsBtn = CreateStyledButton(
                "RhythmSettingsBtn",
                _rhythmMenuPanel.transform,
                "マウス設定",
                new Vector2(0f, -168f),
                new Vector2(280f, 66f),
                SecondaryBtnColor,
                Color.white,
                26
            );
            rhythmSettingsBtn.onClick.AddListener(() => OpenSettings(GameState.RhythmMenu));

            var rhythmBackBtn = CreateStyledButton(
                "RhythmBackSelectBtn",
                _rhythmMenuPanel.transform,
                "ゲーム選択へ",
                new Vector2(0f, -244f),
                new Vector2(240f, 54f),
                SecondaryBtnColor,
                new Color(0.9f, 0.86f, 1f, 0.9f),
                22
            );
            rhythmBackBtn.onClick.AddListener(() => SetState(GameState.GameSelect));

            _rhythmMenuStatusText = CreateText(
                "RhythmStatus",
                _rhythmMenuPanel.transform,
                "",
                new Vector2(0f, -322f),
                new Vector2(1400f, 54f),
                23,
                new Color(0.84f, 0.80f, 0.94f, 0.9f),
                FontStyle.Normal,
                TextAnchor.MiddleCenter
            );

            _rhythmWarningBox = CreatePermissionWarningBox(_rhythmMenuPanel.transform, new Vector2(0f, -415f));

            // 2. Rhythm Play Panel & Controller
            _rhythmPlayPanel = CreatePanel("RhythmPlayPanel", _canvasRect);
            _rhythmController = new RhythmGameController(
                _canvasRect,
                _rhythmPlayPanel,
                _uiFont,
                _audioSource,
                _musicSource,
                _crosshairSprite,
                _circleSprite,
                _popClip,
                _finishClip
            );
            _rhythmController.OnFinished += OnRhythmFinished;
            UpdateRhythmSpeedLabel();

            // 3. Rhythm Result Panel
            _rhythmResultPanel = CreatePanel("RhythmResultPanel", _canvasRect);

            _rhythmResultTitleText = CreateText(
                "RhythmResultTitle",
                _rhythmResultPanel.transform,
                "RESULT - NORMAL",
                new Vector2(0f, 250f),
                new Vector2(900f, 70f),
                38,
                new Color32(255, 0, 204, 255),
                FontStyle.Bold,
                TextAnchor.MiddleCenter
            );

            _rhythmResultScoreText = CreateText(
                "RhythmResultScore",
                _rhythmResultPanel.transform,
                "SCORE: 0",
                new Vector2(0f, 150f),
                new Vector2(900f, 100f),
                64,
                Color.white,
                FontStyle.Bold,
                TextAnchor.MiddleCenter
            );

            _rhythmResultDetailText = CreateText(
                "RhythmResultDetail",
                _rhythmResultPanel.transform,
                "",
                new Vector2(0f, 45f),
                new Vector2(1100f, 90f),
                28,
                new Color(0.88f, 0.92f, 1f, 0.95f),
                FontStyle.Normal,
                TextAnchor.MiddleCenter
            );

            _rhythmRetryButton = CreateStyledButton(
                "RhythmRetryBtn",
                _rhythmResultPanel.transform,
                "もう一度",
                new Vector2(0f, -90f),
                new Vector2(360f, 104f),
                YellowButtonColor,
                DarkTextColor,
                42
            );
            _rhythmRetryButton.onClick.AddListener(() => SetState(GameState.RhythmPlaying));

            _rhythmMenuBackButton = CreateStyledButton(
                "RhythmMenuBackBtn",
                _rhythmResultPanel.transform,
                "メニューへ",
                new Vector2(0f, -210f),
                new Vector2(260f, 62f),
                SecondaryBtnColor,
                Color.white,
                26
            );
            _rhythmMenuBackButton.onClick.AddListener(() => SetState(GameState.RhythmMenu));
        }

        private void BuildCardPanels()
        {
            _cardMenuPanel = CreatePanel("CardMenuPanel", _canvasRect);

            CreateText(
                "CardMenuHeader",
                _cardMenuPanel.transform,
                "カードゲーム",
                new Vector2(0f, 265f),
                new Vector2(700f, 80f),
                50,
                Color.white,
                FontStyle.Bold,
                TextAnchor.MiddleCenter
            );

            CreateText(
                "CardRules",
                _cardMenuPanel.transform,
                "両手でカードをつかんで雪だるまへ投げて攻撃！（単発 100 ダメージ）\n" +
                "両手同時投げでコンボ：同属性 300 / 異属性 150×2（1.0s NICE 1.1x / 0.5s GREAT 1.3x / 0.2s SPECIAL 1.5x / 0.1s JUST!! 2.0x）",
                new Vector2(0f, 155f),
                new Vector2(1500f, 90f),
                22,
                new Color32(255, 232, 165, 240),
                FontStyle.Normal,
                TextAnchor.MiddleCenter
            );

            var cardStartBtn = CreateStyledButton(
                "CardStartBtn",
                _cardMenuPanel.transform,
                "スタート",
                new Vector2(0f, 25f),
                new Vector2(360f, 108f),
                YellowButtonColor,
                DarkTextColor,
                46
            );
            cardStartBtn.onClick.AddListener(() => SetState(GameState.CardPlaying));

            var cardSettingsBtn = CreateStyledButton(
                "CardSettingsBtn",
                _cardMenuPanel.transform,
                "マウス設定",
                new Vector2(0f, -95f),
                new Vector2(280f, 70f),
                SecondaryBtnColor,
                Color.white,
                28
            );
            cardSettingsBtn.onClick.AddListener(() => OpenSettings(GameState.CardMenu));

            var cardBackBtn = CreateStyledButton(
                "CardBackSelectBtn",
                _cardMenuPanel.transform,
                "ゲーム選択へ",
                new Vector2(0f, -180f),
                new Vector2(240f, 56f),
                SecondaryBtnColor,
                new Color(0.9f, 0.86f, 1f, 0.9f),
                23
            );
            cardBackBtn.onClick.AddListener(() => SetState(GameState.GameSelect));

            _cardMenuStatusText = CreateText(
                "CardStatus",
                _cardMenuPanel.transform,
                "",
                new Vector2(0f, -275f),
                new Vector2(1400f, 60f),
                24,
                new Color(0.84f, 0.80f, 0.94f, 0.9f),
                FontStyle.Normal,
                TextAnchor.MiddleCenter
            );

            _cardWarningBox = CreatePermissionWarningBox(_cardMenuPanel.transform, new Vector2(0f, -390f));

            _cardPlayPanel = CreatePanel("CardPlayPanel", _canvasRect);
            _cardController = new CardGameController(
                _canvasRect,
                _cardPlayPanel,
                _uiFont,
                _audioSource,
                _crosshairSprite,
                _circleSprite,
                _ringSprite,
                _popClip
            );
        }

        private void RefreshDifficultyButtons()
        {
            for (int i = 0; i < _difficultyButtons.Length; i++)
            {
                bool selected = ((int)_selectedDifficulty == i);
                _difficultyButtonImages[i].color = selected ? YellowButtonColor : SecondaryBtnColor;
                _difficultyButtonTexts[i].color = selected ? DarkTextColor : Color.white;
            }
            UpdateRhythmSpeedLabel();
        }

        private void UpdateRhythmSpeedLabel()
        {
            if (_rhythmSpeedLabel == null) return;
            float baseTime = _rhythmController != null ? _rhythmController.GetBaseApproachTime(_selectedDifficulty) : 1.0f;
            float effTime = Mathf.Clamp(baseTime / Mathf.Clamp(_rhythmApproachSpeed, 0.5f, 2.5f), 0.25f, 2.6f);
            _rhythmSpeedLabel.text = $"輪が縮まる速さ: {_rhythmApproachSpeed:0.00}x ({effTime:0.00}秒)";
        }

        private void OnRhythmFinished(RhythmResultData res)
        {
            _rhythmResultTitleText.text = $"RESULT  -  {res.Difficulty.ToString().ToUpperInvariant()}";
            _rhythmResultScoreText.text = $"SCORE: {res.Score:N0}";
            _rhythmResultDetailText.text =
                $"MAX COMBO: {res.MaxCombo} / {res.TotalNotes}\n" +
                $"PERFECT: {res.PerfectCount}   GREAT: {res.GreatCount}   GOOD: {res.GoodCount}   MISS: {res.MissCount}";
            SetState(GameState.RhythmResult);
        }

        private void OpenSettings(GameState returnTo)
        {
            _settingsReturnState = returnTo;
            SetState(GameState.Settings);
        }

        private void BuildSettingsPanel()
        {
            _settingsPanel = CreatePanel("SettingsPanel", _canvasRect);

            var dim = CreateImage("DimBackdrop", _settingsPanel.transform, null, new Color(0f, 0f, 0f, 0.62f));
            StretchFull(dim.rectTransform);

            var card = CreateImage("SettingsCard", _settingsPanel.transform, _roundedRectSprite, PanelColor);
            card.type = Image.Type.Sliced;
            card.rectTransform.anchoredPosition = Vector2.zero;
            card.rectTransform.sizeDelta = new Vector2(920f, 720f);

            CreateText(
                "Header",
                card.transform,
                "マウス設定",
                new Vector2(0f, 295f),
                new Vector2(600f, 70f),
                40,
                Color.white,
                FontStyle.Bold,
                TextAnchor.MiddleCenter
            );

            // Left mouse row
            CreateText(
                "LeftTitle",
                card.transform,
                "左のマウス（青）",
                new Vector2(-280f, 190f),
                new Vector2(280f, 50f),
                26,
                BlueMouseColor,
                FontStyle.Bold,
                TextAnchor.MiddleLeft
            );
            _leftActivityDot = CreateImage("LeftDot", card.transform, _circleSprite, BlueMouseColor);
            _leftActivityDot.rectTransform.anchoredPosition = new Vector2(-415f, 190f);
            _leftActivityDot.rectTransform.sizeDelta = new Vector2(24f, 24f);

            _settingsLeftLabel = CreateText(
                "LeftDeviceName",
                card.transform,
                "未割り当て",
                new Vector2(30f, 190f),
                new Vector2(340f, 50f),
                22,
                Color.white,
                FontStyle.Normal,
                TextAnchor.MiddleLeft
            );

            var assignLeftBtn = CreateStyledButton(
                "AssignLeftBtn",
                card.transform,
                "変更する",
                new Vector2(310f, 190f),
                new Vector2(170f, 54f),
                BlueMouseColor,
                DarkTextColor,
                22
            );
            assignLeftBtn.onClick.AddListener(() =>
            {
                _captureTarget = CaptureTarget.Left;
                UpdateSettingsUI();
            });

            // Right mouse row
            CreateText(
                "RightTitle",
                card.transform,
                "右のマウス（赤）",
                new Vector2(-280f, 110f),
                new Vector2(280f, 50f),
                26,
                RedMouseColor,
                FontStyle.Bold,
                TextAnchor.MiddleLeft
            );
            _rightActivityDot = CreateImage("RightDot", card.transform, _circleSprite, RedMouseColor);
            _rightActivityDot.rectTransform.anchoredPosition = new Vector2(-415f, 110f);
            _rightActivityDot.rectTransform.sizeDelta = new Vector2(24f, 24f);

            _settingsRightLabel = CreateText(
                "RightDeviceName",
                card.transform,
                "未割り当て",
                new Vector2(30f, 110f),
                new Vector2(340f, 50f),
                22,
                Color.white,
                FontStyle.Normal,
                TextAnchor.MiddleLeft
            );

            var assignRightBtn = CreateStyledButton(
                "AssignRightBtn",
                card.transform,
                "変更する",
                new Vector2(310f, 110f),
                new Vector2(170f, 54f),
                RedMouseColor,
                Color.white,
                22
            );
            assignRightBtn.onClick.AddListener(() =>
            {
                _captureTarget = CaptureTarget.Right;
                UpdateSettingsUI();
            });

            // Capture hint
            _settingsCaptureHint = CreateText(
                "CaptureHint",
                card.transform,
                "",
                new Vector2(0f, 40f),
                new Vector2(820f, 44f),
                24,
                YellowButtonColor,
                FontStyle.Bold,
                TextAnchor.MiddleCenter
            );

            // Swap & Re-init buttons
            var swapBtn = CreateStyledButton(
                "SwapBtn",
                card.transform,
                "左右を入れ替え",
                new Vector2(-150f, -32f),
                new Vector2(260f, 58f),
                SecondaryBtnColor,
                Color.white,
                24
            );
            swapBtn.onClick.AddListener(() =>
            {
                MultiMouseInput.SwapLeftRight();
                UpdateSettingsUI();
            });

            var reinitBtn = CreateStyledButton(
                "ReinitBtn",
                card.transform,
                "マウス再検出",
                new Vector2(150f, -32f),
                new Vector2(260f, 58f),
                SecondaryBtnColor,
                Color.white,
                24
            );
            reinitBtn.onClick.AddListener(() =>
            {
                MultiMouseInput.Initialize();
                UpdateSettingsUI();
            });

            // Left sensitivity slider
            _leftSensitivityLabel = CreateText(
                "LeftSensitivityLabel",
                card.transform,
                $"左（青）の感度: {_leftSensitivity:0.00}",
                new Vector2(-210f, -115f),
                new Vector2(340f, 44f),
                24,
                BlueMouseColor,
                FontStyle.Bold,
                TextAnchor.MiddleLeft
            );

            _leftSensitivitySlider = CreateSlider(card.transform, new Vector2(140f, -115f), new Vector2(360f, 32f), 0.2f, 4.0f, _leftSensitivity, BlueMouseColor);
            _leftSensitivitySlider.onValueChanged.AddListener(val =>
            {
                _leftSensitivity = val;
                PlayerPrefs.SetFloat(LeftSensKey, _leftSensitivity);
                _leftSensitivityLabel.text = $"左（青）の感度: {_leftSensitivity:0.00}";
            });

            // Right sensitivity slider
            _rightSensitivityLabel = CreateText(
                "RightSensitivityLabel",
                card.transform,
                $"右（赤）の感度: {_rightSensitivity:0.00}",
                new Vector2(-210f, -175f),
                new Vector2(340f, 44f),
                24,
                RedMouseColor,
                FontStyle.Bold,
                TextAnchor.MiddleLeft
            );

            _rightSensitivitySlider = CreateSlider(card.transform, new Vector2(140f, -175f), new Vector2(360f, 32f), 0.2f, 4.0f, _rightSensitivity, RedMouseColor);
            _rightSensitivitySlider.onValueChanged.AddListener(val =>
            {
                _rightSensitivity = val;
                PlayerPrefs.SetFloat(RightSensKey, _rightSensitivity);
                _rightSensitivityLabel.text = $"右（赤）の感度: {_rightSensitivity:0.00}";
            });

            // Close button
            var closeBtn = CreateStyledButton(
                "CloseSettingsBtn",
                card.transform,
                "とじる",
                new Vector2(0f, -275f),
                new Vector2(260f, 70f),
                YellowButtonColor,
                DarkTextColor,
                30
            );
            closeBtn.onClick.AddListener(() => SetState(_settingsReturnState));
        }

        private void BuildPlayPanel()
        {
            _playPanel = CreatePanel("PlayPanel", _canvasRect);

            var starsGo = new GameObject("StarsLayer");
            starsGo.transform.SetParent(_playPanel.transform, false);
            _starsLayer = starsGo.AddComponent<RectTransform>();
            StretchFull(_starsLayer);

            var effectsGo = new GameObject("EffectsLayer");
            effectsGo.transform.SetParent(_playPanel.transform, false);
            _effectsLayer = effectsGo.AddComponent<RectTransform>();
            StretchFull(_effectsLayer);

            // Tether lines (drawn behind crosshairs)
            var blueLineImg = CreateImage("BlueTetherLine", _playPanel.transform, null, BlueMouseColor);
            blueLineImg.raycastTarget = false;
            _blueLine = blueLineImg.rectTransform;
            _blueLine.pivot = new Vector2(0f, 0.5f);

            var redLineImg = CreateImage("RedTetherLine", _playPanel.transform, null, RedMouseColor);
            redLineImg.raycastTarget = false;
            _redLine = redLineImg.rectTransform;
            _redLine.pivot = new Vector2(0f, 0.5f);

            // Crosshairs
            var blueCrossImg = CreateImage("BlueCrosshair", _playPanel.transform, _crosshairSprite, BlueMouseColor);
            blueCrossImg.raycastTarget = false;
            _blueCrosshair = blueCrossImg.rectTransform;
            _blueCrosshair.sizeDelta = new Vector2(64f, 64f);

            var redCrossImg = CreateImage("RedCrosshair", _playPanel.transform, _crosshairSprite, RedMouseColor);
            redCrossImg.raycastTarget = false;
            _redCrosshair = redCrossImg.rectTransform;
            _redCrosshair.sizeDelta = new Vector2(64f, 64f);

            // Timer at top center
            _timerText = CreateText(
                "TimerText",
                _playPanel.transform,
                "30",
                new Vector2(0f, 475f),
                new Vector2(260f, 90f),
                64,
                Color.white,
                FontStyle.Bold,
                TextAnchor.MiddleCenter
            );

            _playWarningText = CreateText(
                "PlayWarningText",
                _playPanel.transform,
                "",
                new Vector2(0f, -490f),
                new Vector2(1200f, 50f),
                22,
                new Color32(255, 210, 140, 220),
                FontStyle.Normal,
                TextAnchor.MiddleCenter
            );
        }

        private void BuildResultPanel()
        {
            _resultPanel = CreatePanel("ResultPanel", _canvasRect);

            _resultScoreText = CreateText(
                "ResultScoreText",
                _resultPanel.transform,
                "0個消せた！",
                new Vector2(0f, 90f),
                new Vector2(900f, 120f),
                62,
                Color.white,
                FontStyle.Bold,
                TextAnchor.MiddleCenter
            );

            _retryButton = CreateStyledButton(
                "RetryButton",
                _resultPanel.transform,
                "もう一度",
                new Vector2(0f, -55f),
                new Vector2(360f, 108f),
                YellowButtonColor,
                DarkTextColor,
                44
            );
            _retryButton.onClick.AddListener(() => SetState(GameState.StarPlaying));

            _backTitleButton = CreateStyledButton(
                "BackToTitleButton",
                _resultPanel.transform,
                "タイトルへ",
                new Vector2(0f, -185f),
                new Vector2(240f, 60f),
                SecondaryBtnColor,
                Color.white,
                26
            );
            _backTitleButton.onClick.AddListener(() => SetState(GameState.StarTitle));
        }

        private void SetState(GameState nextState)
        {
            _state = nextState;
            _captureTarget = CaptureTarget.None;

            _gameSelectPanel.SetActive(nextState == GameState.GameSelect);
            _titlePanel.SetActive(nextState == GameState.StarTitle);
            _settingsPanel.SetActive(nextState == GameState.Settings);
            _playPanel.SetActive(nextState == GameState.StarPlaying);
            _resultPanel.SetActive(nextState == GameState.StarResult);
            _rhythmMenuPanel.SetActive(nextState == GameState.RhythmMenu);
            _rhythmPlayPanel.SetActive(nextState == GameState.RhythmPlaying);
            _rhythmResultPanel.SetActive(nextState == GameState.RhythmResult);
            _cardMenuPanel.SetActive(nextState == GameState.CardMenu);
            _cardPlayPanel.SetActive(nextState == GameState.CardPlaying);

            if (nextState != GameState.RhythmPlaying)
            {
                _rhythmController?.StopGame();
            }
            if (nextState != GameState.CardPlaying)
            {
                _cardController?.StopGame();
            }

            if (nextState == GameState.StarPlaying)
            {
                StartGameplay();
            }
            else if (nextState == GameState.RhythmPlaying)
            {
                ClearAllStars();
                _rhythmController?.StartGame(_selectedDifficulty, _rhythmApproachSpeed);
            }
            else if (nextState == GameState.CardPlaying)
            {
                ClearAllStars();
                _cardController?.StartGame();
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                ClearAllStars();

                if (nextState == GameState.Settings)
                {
                    UpdateSettingsUI();
                }
                else if (nextState == GameState.StarResult)
                {
                    _resultScoreText.text = $"{_score}個消せた！";
                    _resultUnlockTimer = 1.0f;
                    _retryButton.interactable = false;
                    _backTitleButton.interactable = false;
                }
                else if (nextState == GameState.RhythmResult)
                {
                    _resultUnlockTimer = 1.0f;
                    _rhythmRetryButton.interactable = false;
                    _rhythmMenuBackButton.interactable = false;
                }
            }
        }

        private void StartGameplay()
        {
            ClearAllStars();
            _score = 0;
            _remainingTime = GameDuration;
            _spawnTimer = 0f;

            // Lock and hide OS cursor while playing so both virtual cursors feel clean
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            _bluePos = new Vector2(-340f, -40f);
            _redPos = new Vector2(340f, -40f);
            _bluePulse = 0f;
            _redPulse = 0f;

            // Spawn 4 initial stars right away
            for (int i = 0; i < 4; i++)
            {
                SpawnStar();
            }

            UpdateCrosshairVisuals();
            _timerText.text = Mathf.CeilToInt(_remainingTime).ToString();
        }

        private void UpdateTitle()
        {
            UpdateStatusAndWarning(_titleStatusText, _permissionWarningBox);
        }

        private static void UpdateStatusAndWarning(Text statusText, GameObject warningBox)
        {
            if (warningBox != null)
            {
                warningBox.SetActive(!MultiMouseInput.HasPermission);
            }
            if (statusText != null)
            {
                int conn = MultiMouseInput.ConnectedCount;
                string leftName = MultiMouseInput.GetDeviceLabel(MultiMouseInput.LeftDeviceId);
                string rightName = MultiMouseInput.GetDeviceLabel(MultiMouseInput.RightDeviceId);
                statusText.text = $"検出マウス: {conn}台   |   左(青): {leftName}   |   右(赤): {rightName}";
            }
        }

        private void UpdateSettings()
        {
            if (_captureTarget != CaptureTarget.None)
            {
                var devices = MultiMouseInput.Devices;
                int capturedId = 0;
                float bestMove = 18f;

                // Prefer explicit click; fall back to clear movement
                for (int i = 0; i < devices.Count; i++)
                {
                    if (!devices[i].Connected) continue;
                    if (devices[i].AnyClickedThisFrame)
                    {
                        capturedId = devices[i].DeviceId;
                        break;
                    }
                    if (devices[i].MovedMagnitude > bestMove)
                    {
                        bestMove = devices[i].MovedMagnitude;
                        capturedId = devices[i].DeviceId;
                    }
                }

                if (capturedId > 0)
                {
                    if (_captureTarget == CaptureTarget.Left)
                    {
                        MultiMouseInput.AssignLeft(capturedId);
                    }
                    else
                    {
                        MultiMouseInput.AssignRight(capturedId);
                    }
                    _captureTarget = CaptureTarget.None;
                    UpdateSettingsUI();
                }
            }

            if (MultiMouseInput.TryGetLeftState(out var leftState) && (leftState.MovedMagnitude > 1f || leftState.AnyClickedThisFrame))
            {
                _leftActivityGlow = 1f;
            }
            if (MultiMouseInput.TryGetRightState(out var rightState) && (rightState.MovedMagnitude > 1f || rightState.AnyClickedThisFrame))
            {
                _rightActivityGlow = 1f;
            }

            _leftActivityGlow = Mathf.Max(0f, _leftActivityGlow - Time.deltaTime * 4f);
            _rightActivityGlow = Mathf.Max(0f, _rightActivityGlow - Time.deltaTime * 4f);

            _leftActivityDot.color = Color.Lerp(new Color(BlueMouseColor.r, BlueMouseColor.g, BlueMouseColor.b, 0.25f), Color.white, _leftActivityGlow);
            _rightActivityDot.color = Color.Lerp(new Color(RedMouseColor.r, RedMouseColor.g, RedMouseColor.b, 0.25f), Color.white, _rightActivityGlow);

            _settingsLeftLabel.text = MultiMouseInput.GetDeviceLabel(MultiMouseInput.LeftDeviceId);
            _settingsRightLabel.text = MultiMouseInput.GetDeviceLabel(MultiMouseInput.RightDeviceId);
        }

        private void UpdateSettingsUI()
        {
            _settingsLeftLabel.text = MultiMouseInput.GetDeviceLabel(MultiMouseInput.LeftDeviceId);
            _settingsRightLabel.text = MultiMouseInput.GetDeviceLabel(MultiMouseInput.RightDeviceId);
            _leftSensitivityLabel.text = $"左（青）の感度: {_leftSensitivity:0.00}";
            _rightSensitivityLabel.text = $"右（赤）の感度: {_rightSensitivity:0.00}";
            _leftSensitivitySlider.SetValueWithoutNotify(_leftSensitivity);
            _rightSensitivitySlider.SetValueWithoutNotify(_rightSensitivity);

            if (_captureTarget == CaptureTarget.Left)
            {
                _settingsCaptureHint.text = "左手で使うマウスをクリック（または大きく動か）してください… (Escで取消)";
            }
            else if (_captureTarget == CaptureTarget.Right)
            {
                _settingsCaptureHint.text = "右手で使うマウスをクリック（または大きく動か）してください… (Escで取消)";
            }
            else
            {
                _settingsCaptureHint.text = $"検出マウス数: {MultiMouseInput.ConnectedCount}台  (それぞれのマウスを動かすと上の丸が光ります)";
            }
        }

        private void UpdatePlaying()
        {
            // Keep warning visible if permission is missing or <2 mice connected
            if (!MultiMouseInput.HasPermission)
            {
                _playWarningText.text = "「入力監視」権限がないためマウスを動かせません (Escで戻る)";
            }
            else if (MultiMouseInput.ConnectedCount < 2)
            {
                _playWarningText.text = $"現在検出されたマウスは {MultiMouseInput.ConnectedCount} 台です (2台接続すると両手で遊べます / Escで戻る)";
            }
            else
            {
                _playWarningText.text = "";
            }

            // Countdown
            _remainingTime -= Time.deltaTime;
            if (_remainingTime <= 0f)
            {
                _remainingTime = 0f;
                _timerText.text = "0";
                if (_finishClip != null)
                {
                    _audioSource.pitch = 1f;
                    _audioSource.PlayOneShot(_finishClip);
                }
                SetState(GameState.StarResult);
                return;
            }
            _timerText.text = Mathf.CeilToInt(_remainingTime).ToString();

            // Half-dimensions of the canvas for clamping
            float halfW = _canvasRect.rect.width * 0.5f - 32f;
            float halfH = _canvasRect.rect.height * 0.5f - 32f;

            // Left mouse (Blue)
            if (MultiMouseInput.TryGetLeftState(out var left))
            {
                _bluePos.x = Mathf.Clamp(_bluePos.x + left.DeltaX * _leftSensitivity, -halfW, halfW);
                _bluePos.y = Mathf.Clamp(_bluePos.y - left.DeltaY * _leftSensitivity, -halfH, halfH);
                if (left.AnyClickedThisFrame)
                {
                    _bluePulse = 1f;
                    TryHitStar(_bluePos, BlueMouseColor);
                }
            }

            // Right mouse (Red)
            if (MultiMouseInput.TryGetRightState(out var right))
            {
                _redPos.x = Mathf.Clamp(_redPos.x + right.DeltaX * _rightSensitivity, -halfW, halfW);
                _redPos.y = Mathf.Clamp(_redPos.y - right.DeltaY * _rightSensitivity, -halfH, halfH);
                if (right.AnyClickedThisFrame)
                {
                    _redPulse = 1f;
                    TryHitStar(_redPos, RedMouseColor);
                }
            }

            _bluePulse = Mathf.Max(0f, _bluePulse - Time.deltaTime * 7f);
            _redPulse = Mathf.Max(0f, _redPulse - Time.deltaTime * 7f);
            UpdateCrosshairVisuals();

            // Ramp up spawn rate over 30s (faster and denser towards the end!)
            float progress = Mathf.Clamp01(1f - _remainingTime / GameDuration);
            float spawnInterval = Mathf.Lerp(0.56f, 0.14f, progress * progress);
            int maxStars = Mathf.RoundToInt(Mathf.Lerp(8f, 24f, progress));

            _spawnTimer += Time.deltaTime;
            if (_spawnTimer >= spawnInterval)
            {
                _spawnTimer = 0f;
                if (_stars.Count < maxStars)
                {
                    SpawnStar();
                    // In the final 10 seconds, sometimes spawn an extra star
                    if (_remainingTime < 10f && _stars.Count < maxStars && Random.value < 0.55f)
                    {
                        SpawnStar();
                    }
                }
            }

            // Animate star pop-in
            float now = Time.time;
            for (int i = 0; i < _stars.Count; i++)
            {
                float age = now - _stars[i].SpawnTime;
                if (age < 0.16f)
                {
                    float t = age / 0.16f;
                    float scale = t < 0.7f
                        ? Mathf.Lerp(0f, 1.15f, t / 0.7f)
                        : Mathf.Lerp(1.15f, 1f, (t - 0.7f) / 0.3f);
                    _stars[i].Rect.localScale = Vector3.one * scale;
                }
                else
                {
                    _stars[i].Rect.localScale = Vector3.one;
                }
            }
        }

        private void UpdateCrosshairVisuals()
        {
            _blueCrosshair.anchoredPosition = _bluePos;
            _redCrosshair.anchoredPosition = _redPos;

            _blueCrosshair.localScale = Vector3.one * (1f + _bluePulse * 0.32f);
            _redCrosshair.localScale = Vector3.one * (1f + _redPulse * 0.32f);

            float w = _canvasRect.rect.width;
            float h = _canvasRect.rect.height;

            Vector2 blueAnchor = new Vector2(-w * 0.22f, -h * 0.5f);
            Vector2 redAnchor = new Vector2(w * 0.22f, -h * 0.5f);

            UpdateLine(_blueLine, blueAnchor, _bluePos, 3f);
            UpdateLine(_redLine, redAnchor, _redPos, 3f);
        }

        private static void UpdateLine(RectTransform line, Vector2 from, Vector2 to, float thickness)
        {
            Vector2 dir = to - from;
            float len = dir.magnitude;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            line.anchoredPosition = from;
            line.sizeDelta = new Vector2(len, thickness);
            line.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void SpawnStar()
        {
            float halfW = Mathf.Max(200f, _canvasRect.rect.width * 0.5f - 120f);
            float minY = -_canvasRect.rect.height * 0.5f + 120f;
            float maxY = _canvasRect.rect.height * 0.5f - 150f;

            Vector2 pos = Vector2.zero;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                pos = new Vector2(Random.Range(-halfW, halfW), Random.Range(minY, maxY));
                bool overlaps = false;
                for (int i = 0; i < _stars.Count; i++)
                {
                    if ((_stars[i].Rect.anchoredPosition - pos).sqrMagnitude < (StarSize * 0.95f) * (StarSize * 0.95f))
                    {
                        overlaps = true;
                        break;
                    }
                }
                if (!overlaps) break;
            }

            var img = CreateImage("Star", _starsLayer, _starSprite, YellowStarColor);
            img.raycastTarget = false;
            img.rectTransform.anchoredPosition = pos;
            img.rectTransform.sizeDelta = new Vector2(StarSize, StarSize);
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-18f, 18f));
            img.rectTransform.localScale = Vector3.zero;

            _stars.Add(new ActiveStar
            {
                Rect = img.rectTransform,
                Image = img,
                SpawnTime = Time.time,
                HitRadius = StarSize * 0.82f
            });
        }

        private void TryHitStar(Vector2 cursorPos, Color effectColor)
        {
            int bestIndex = -1;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < _stars.Count; i++)
            {
                float r = _stars[i].HitRadius;
                float distSq = (_stars[i].Rect.anchoredPosition - cursorPos).sqrMagnitude;
                if (distSq <= r * r && distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    bestIndex = i;
                }
            }

            if (bestIndex >= 0)
            {
                Vector2 hitPos = _stars[bestIndex].Rect.anchoredPosition;
                Destroy(_stars[bestIndex].Rect.gameObject);
                _stars.RemoveAt(bestIndex);

                _score++;
                SpawnPopEffect(hitPos, effectColor);

                if (_popClip != null)
                {
                    _audioSource.pitch = Random.Range(0.95f, 1.15f);
                    _audioSource.PlayOneShot(_popClip);
                }
            }
            else
            {
                SpawnClickMissEffect(cursorPos, effectColor);
            }
        }

        private void SpawnPopEffect(Vector2 pos, Color color)
        {
            var ring = CreateImage("PopRing", _effectsLayer, _ringSprite, color);
            ring.raycastTarget = false;
            ring.rectTransform.anchoredPosition = pos;
            ring.rectTransform.sizeDelta = new Vector2(110f, 110f);
            ring.rectTransform.localScale = Vector3.one * 0.5f;

            _effects.Add(new PopEffect
            {
                Rect = ring.rectTransform,
                Image = ring,
                Elapsed = 0f,
                Duration = 0.24f,
                BaseColor = color
            });
        }

        private void SpawnClickMissEffect(Vector2 pos, Color color)
        {
            var ring = CreateImage("ClickRing", _effectsLayer, _ringSprite, color);
            ring.raycastTarget = false;
            ring.rectTransform.anchoredPosition = pos;
            ring.rectTransform.sizeDelta = new Vector2(46f, 46f);
            ring.rectTransform.localScale = Vector3.one * 0.4f;

            _effects.Add(new PopEffect
            {
                Rect = ring.rectTransform,
                Image = ring,
                Elapsed = 0f,
                Duration = 0.16f,
                BaseColor = new Color(color.r, color.g, color.b, 0.55f)
            });
        }

        private void UpdateEffects()
        {
            for (int i = _effects.Count - 1; i >= 0; i--)
            {
                var fx = _effects[i];
                fx.Elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(fx.Elapsed / fx.Duration);
                if (t >= 1f)
                {
                    Destroy(fx.Rect.gameObject);
                    _effects.RemoveAt(i);
                    continue;
                }
                float scale = Mathf.Lerp(0.45f, 1.65f, 1f - (1f - t) * (1f - t));
                fx.Rect.localScale = Vector3.one * scale;
                var c = fx.BaseColor;
                c.a *= (1f - t);
                fx.Image.color = c;
            }
        }

        private void ClearAllStars()
        {
            for (int i = 0; i < _stars.Count; i++)
            {
                if (_stars[i].Rect != null)
                {
                    Destroy(_stars[i].Rect.gameObject);
                }
            }
            _stars.Clear();
        }

        // UI helper builders
        private static GameObject CreatePanel(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            StretchFull(rect);
            return go;
        }

        private static void StretchFull(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            return img;
        }

        private Text CreateText(
            string name,
            Transform parent,
            string content,
            Vector2 pos,
            Vector2 size,
            int fontSize,
            Color color,
            FontStyle style,
            TextAnchor alignment)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;

            var txt = go.AddComponent<Text>();
            txt.font = _uiFont;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.fontStyle = style;
            txt.alignment = alignment;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        private Button CreateStyledButton(
            string name,
            Transform parent,
            string label,
            Vector2 pos,
            Vector2 size,
            Color bgColor,
            Color textColor,
            int fontSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.sprite = _roundedRectSprite;
            img.type = Image.Type.Sliced;
            img.color = bgColor;

            var btn = go.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
            colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.42f, 0.42f, 0.42f, 0.8f);
            btn.colors = colors;

            var txt = CreateText(
                "Label",
                go.transform,
                label,
                Vector2.zero,
                size,
                fontSize,
                textColor,
                FontStyle.Bold,
                TextAnchor.MiddleCenter
            );
            StretchFull(txt.rectTransform);
            return btn;
        }

        private Slider CreateSlider(Transform parent, Vector2 pos, Vector2 size, float minVal, float maxVal, float initialVal, Color fillColor)
        {
            var root = new GameObject("SensitivitySlider");
            root.transform.SetParent(parent, false);
            var rootRect = root.AddComponent<RectTransform>();
            rootRect.anchoredPosition = pos;
            rootRect.sizeDelta = size;

            var slider = root.AddComponent<Slider>();
            slider.minValue = minVal;
            slider.maxValue = maxVal;
            slider.value = initialVal;

            // Track background
            var bg = CreateImage("Background", root.transform, _roundedRectSprite, new Color32(72, 36, 114, 255));
            bg.type = Image.Type.Sliced;
            bg.rectTransform.anchorMin = new Vector2(0f, 0.32f);
            bg.rectTransform.anchorMax = new Vector2(1f, 0.68f);
            bg.rectTransform.offsetMin = Vector2.zero;
            bg.rectTransform.offsetMax = Vector2.zero;

            // Fill area
            var fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(root.transform, false);
            var fillAreaRect = fillArea.AddComponent<RectTransform>();
            fillAreaRect.anchorMin = new Vector2(0f, 0.32f);
            fillAreaRect.anchorMax = new Vector2(1f, 0.68f);
            fillAreaRect.offsetMin = Vector2.zero;
            fillAreaRect.offsetMax = Vector2.zero;

            var fill = CreateImage("Fill", fillArea.transform, _roundedRectSprite, fillColor);
            fill.type = Image.Type.Sliced;
            StretchFull(fill.rectTransform);
            slider.fillRect = fill.rectTransform;

            // Handle slide area
            var handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(root.transform, false);
            var handleAreaRect = handleArea.AddComponent<RectTransform>();
            StretchFull(handleAreaRect);

            var handle = CreateImage("Handle", handleArea.transform, _circleSprite, Color.white);
            handle.rectTransform.sizeDelta = new Vector2(32f, 32f);
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;

            return slider;
        }
    }
}
