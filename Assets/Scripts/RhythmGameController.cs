using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DoubleMouse
{
    public class RhythmGameController
    {
        private sealed class LongMidMarker
        {
            public float Time;
            public GameObject RootObj;
            public RectTransform ApproachRect;
            public Image ApproachImage;
        }

        private sealed class LiveNote
        {
            public RhythmNoteData Data;
            public GameObject Root;
            public RectTransform ApproachRect;
            public Image ApproachImage;

            // Tap / Crit visual
            public RectTransform HeadRect;
            public Image HeadImage;

            // Long visual
            public GameObject LongOuterObj;
            public GameObject LongInnerObj;
            public GameObject LongChevronsObj;
            public readonly List<Image> OuterImages = new List<Image>(2);
            public readonly List<Image> ChevronImages = new List<Image>(16);
            public readonly List<LongMidMarker> MidMarkers = new List<LongMidMarker>(4);
            public RectTransform TrackOrbRect;
            public Image TrackOrbImage;

            public bool JudgedStart;
            public bool Holding;
            public bool Finished;
            public float HoldBreakTimer;
            public float HoldTickAccum;
        }

        private sealed class FloatingJudge
        {
            public RectTransform Rect;
            public Text Text;
            public float Elapsed;
            public float Duration;
            public Vector2 StartPos;
        }

        private sealed class BurstRing
        {
            public RectTransform Rect;
            public Image Image;
            public float Elapsed;
            public float Duration;
            public Color BaseColor;
        }

        private sealed class SimPairLine
        {
            public LiveNote NoteA;
            public LiveNote NoteB;
            public bool AllowWhileNoteAHolding;
            public RectTransform LineRect;
            public Image LineImage;
        }

        private sealed class LiveLongSpan
        {
            public int LongId;
            public int Hand;
            public float StartTime;
            public float EndTime;
            public readonly List<RhythmNoteData> Nodes = new List<RhythmNoteData>(8);
            public GameObject OuterObj;
            public GameObject InnerObj;
            public GameObject ChevronsObj;
            public readonly List<Image> OuterImages = new List<Image>(8);
            public readonly List<Image> ChevronImages = new List<Image>(32);
            public RectTransform TrackOrbRect;
            public Image TrackOrbImage;
        }

        // Visual palette matching Image 1
        private static readonly Color PlayfieldBlack = Color.black;
        private static readonly Color NeonMagenta = new Color32(255, 0, 204, 255);     // #FF00CC
        private static readonly Color CyanNoteColor = new Color32(0, 240, 255, 255);   // #00F0FF
        private static readonly Color YellowNoteColor = new Color32(255, 232, 0, 255); // #FFE800
        private static readonly Color BlueCursorColor = new Color32(46, 155, 255, 255); // #2E9BFF
        private static readonly Color OrangeCursorColor = new Color32(255, 145, 36, 255); // #FF9124

        private static readonly Color PerfectColor = new Color32(255, 240, 90, 255);
        private static readonly Color CritColor = new Color32(110, 255, 255, 255);
        private static readonly Color GreatColor = new Color32(130, 255, 140, 255);
        private static readonly Color GoodColor = new Color32(160, 210, 255, 255);
        private static readonly Color MissColor = new Color32(255, 95, 120, 255);

        private const float PerfectWindow = 0.095f;
        private const float GreatWindow = 0.175f;
        private const float GoodWindow = 0.265f;
        private const float HitRadius = 174f;
        private const float LongFollowRadius = 192f;
        private const float LongOuterWidth = 119f;
        private const float LongInnerWidth = 84f;

        private readonly RectTransform _canvasRect;
        private readonly GameObject _panel;
        private readonly Font _font;
        private readonly AudioSource _sfxSource;
        private readonly AudioSource _musicSource;
        private readonly AudioClip _popClip;
        private readonly AudioClip _critClip;
        private readonly AudioClip _finishClip;

        private readonly Sprite _crosshairSprite;
        private readonly Sprite _thickRingSprite;
        private readonly Sprite _thinRingSprite;
        private readonly Sprite _hollowStarSprite;
        private readonly Sprite _triangleSprite;
        private readonly Sprite _cornerTriangleSprite;
        private readonly Sprite _capsuleSprite;
        private readonly Sprite _circleSprite;

        private RectTransform _longOuterLayer;
        private RectTransform _longInnerLayer;
        private RectTransform _longChevronsLayer;
        private RectTransform _simLinesLayer;
        private RectTransform _notesLayer;
        private RectTransform _effectsLayer;

        private RectTransform _blueCrosshair;
        private RectTransform _orangeCrosshair;
        private RectTransform _blueLine;
        private RectTransform _orangeLine;

        private Text _hudDifficultyText;
        private Text _hudScoreText;
        private Text _hudComboText;
        private Text _hudHintText;
        private RectTransform _progressFill;

        private AudioClip _songClip;
        private RhythmChartCollection _chartCollection;
        private DifficultyChart _currentChart;
        private RhythmDifficulty _currentDifficulty;

        private readonly List<LiveNote> _liveNotes = new List<LiveNote>(32);
        private readonly List<LiveLongSpan> _liveLongSpans = new List<LiveLongSpan>(16);
        private readonly List<SimPairLine> _simLines = new List<SimPairLine>(16);
        private readonly List<FloatingJudge> _judges = new List<FloatingJudge>(24);
        private readonly List<BurstRing> _bursts = new List<BurstRing>(24);
        private readonly List<Vector2> _tmpPathPoints = new List<Vector2>(8);

        private int _nextSpawnIdx;
        private float _songTime;
        private float _effectiveApproachTime = 1.0f;
        private float _lastNoteEndTime;
        private bool _songStarted;
        private bool _isPlaying;

        private Vector2 _bluePos;
        private Vector2 _orangePos;
        private float _bluePulse;
        private float _orangePulse;

        private int _score;
        private int _combo;
        private int _maxCombo;
        private int _perfectCount;
        private int _greatCount;
        private int _goodCount;
        private int _missCount;

        public event Action<RhythmResultData> OnFinished;

        public RhythmGameController(
            RectTransform canvasRect,
            GameObject panel,
            Font font,
            AudioSource sfxSource,
            AudioSource musicSource,
            Sprite crosshairSprite,
            Sprite circleSprite,
            AudioClip popClip,
            AudioClip finishClip)
        {
            _canvasRect = canvasRect;
            _panel = panel;
            _font = font;
            _sfxSource = sfxSource;
            _musicSource = musicSource;
            _crosshairSprite = crosshairSprite;
            _circleSprite = circleSprite;
            _popClip = popClip;
            _finishClip = finishClip;

            _thickRingSprite = ProceduralSprites.CreateThickRingSprite(160, 0.255f, 0.455f);
            _thinRingSprite = ProceduralSprites.CreateThinRingSprite(160);
            _hollowStarSprite = ProceduralSprites.CreateHollowStarSprite(256);
            _triangleSprite = ProceduralSprites.CreateTriangleSprite(64);
            _cornerTriangleSprite = ProceduralSprites.CreateCornerTriangleSprite(128);
            _capsuleSprite = ProceduralSprites.CreateCapsuleSprite(128);
            _critClip = ProceduralSprites.CreateCritSound();

            _songClip = Resources.Load<AudioClip>("Audio/RhythmSong");
            var chartAsset = Resources.Load<TextAsset>("Charts/RhythmSongCharts");
            if (chartAsset != null)
            {
                _chartCollection = JsonUtility.FromJson<RhythmChartCollection>(chartAsset.text);
            }

            BuildPlayfield();
        }

        private void BuildPlayfield()
        {
            var bg = CreateImage("PlayfieldBlack", _panel.transform, null, PlayfieldBlack);
            StretchFull(bg.rectTransform);
            bg.raycastTarget = false;

            _longOuterLayer = CreateLayer("LongOuterLayer", _panel.transform);
            _longInnerLayer = CreateLayer("LongInnerLayer", _panel.transform);
            _longChevronsLayer = CreateLayer("LongChevronsLayer", _panel.transform);
            _simLinesLayer = CreateLayer("SimLinesLayer", _panel.transform);
            _notesLayer = CreateLayer("NotesLayer", _panel.transform);
            _effectsLayer = CreateLayer("EffectsLayer", _panel.transform);

            // Tether lines & crosshairs (Blue left, Orange right matching Image 1)
            var blueLineImg = CreateImage("BlueTether", _panel.transform, null, BlueCursorColor);
            blueLineImg.raycastTarget = false;
            _blueLine = blueLineImg.rectTransform;
            _blueLine.pivot = new Vector2(0f, 0.5f);

            var orangeLineImg = CreateImage("OrangeTether", _panel.transform, null, OrangeCursorColor);
            orangeLineImg.raycastTarget = false;
            _orangeLine = orangeLineImg.rectTransform;
            _orangeLine.pivot = new Vector2(0f, 0.5f);

            var blueCrossImg = CreateImage("BlueCrosshair", _panel.transform, _crosshairSprite, BlueCursorColor);
            blueCrossImg.raycastTarget = false;
            _blueCrosshair = blueCrossImg.rectTransform;
            _blueCrosshair.sizeDelta = new Vector2(68f, 68f);

            var orangeCrossImg = CreateImage("OrangeCrosshair", _panel.transform, _crosshairSprite, OrangeCursorColor);
            orangeCrossImg.raycastTarget = false;
            _orangeCrosshair = orangeCrossImg.rectTransform;
            _orangeCrosshair.sizeDelta = new Vector2(68f, 68f);

            // Neon magenta border (18px) + corner triangles matching Image 1
            CreateBorderEdge("BorderTop", 0f, 1f, 1f, 1f, new Vector2(0f, -9f), new Vector2(0f, 18f));
            CreateBorderEdge("BorderBottom", 0f, 0f, 1f, 0f, new Vector2(0f, 9f), new Vector2(0f, 18f));
            CreateBorderEdge("BorderLeft", 0f, 0f, 0f, 1f, new Vector2(9f, 0f), new Vector2(18f, 0f));
            CreateBorderEdge("BorderRight", 1f, 0f, 1f, 1f, new Vector2(-9f, 0f), new Vector2(18f, 0f));

            var blTri = CreateImage("CornerBL", _panel.transform, _cornerTriangleSprite, NeonMagenta);
            blTri.raycastTarget = false;
            blTri.rectTransform.anchorMin = Vector2.zero;
            blTri.rectTransform.anchorMax = Vector2.zero;
            blTri.rectTransform.pivot = Vector2.zero;
            blTri.rectTransform.anchoredPosition = new Vector2(28f, 28f);
            blTri.rectTransform.sizeDelta = new Vector2(96f, 96f);

            var trTri = CreateImage("CornerTR", _panel.transform, _cornerTriangleSprite, NeonMagenta);
            trTri.raycastTarget = false;
            trTri.rectTransform.anchorMin = Vector2.one;
            trTri.rectTransform.anchorMax = Vector2.one;
            trTri.rectTransform.pivot = Vector2.zero;
            trTri.rectTransform.anchoredPosition = new Vector2(-28f, -28f);
            trTri.rectTransform.sizeDelta = new Vector2(96f, 96f);
            trTri.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);

            // Top HUD
            _hudDifficultyText = CreateText("DiffHud", _panel.transform, "NORMAL", new Vector2(-720f, 475f), new Vector2(280f, 50f), 28, NeonMagenta, FontStyle.Bold, TextAnchor.MiddleLeft);
            _hudScoreText = CreateText("ScoreHud", _panel.transform, "000000", new Vector2(0f, 475f), new Vector2(420f, 56f), 40, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
            _hudComboText = CreateText("ComboHud", _panel.transform, "0 COMBO", new Vector2(700f, 475f), new Vector2(320f, 50f), 30, CyanNoteColor, FontStyle.Bold, TextAnchor.MiddleRight);
            _hudHintText = CreateText("HintHud", _panel.transform, "青(左): 右クリでTap/Long・左クリで☆  |  橙(右): 左クリでTap/Long・右クリで☆  |  Escで戻る", new Vector2(0f, -490f), new Vector2(1500f, 40f), 20, new Color(1f, 1f, 1f, 0.55f), FontStyle.Normal, TextAnchor.MiddleCenter);

            // Subtle progress bar under top border
            var progBg = CreateImage("ProgressBg", _panel.transform, null, new Color(1f, 1f, 1f, 0.14f));
            progBg.raycastTarget = false;
            progBg.rectTransform.anchorMin = new Vector2(0f, 1f);
            progBg.rectTransform.anchorMax = new Vector2(1f, 1f);
            progBg.rectTransform.pivot = new Vector2(0f, 1f);
            progBg.rectTransform.anchoredPosition = new Vector2(18f, -18f);
            progBg.rectTransform.sizeDelta = new Vector2(-36f, 5f);

            var progFill = CreateImage("ProgressFill", progBg.transform, null, CyanNoteColor);
            progFill.raycastTarget = false;
            _progressFill = progFill.rectTransform;
            _progressFill.anchorMin = new Vector2(0f, 0f);
            _progressFill.anchorMax = new Vector2(0f, 1f);
            _progressFill.offsetMin = Vector2.zero;
            _progressFill.offsetMax = Vector2.zero;
        }

        private void CreateBorderEdge(string name, float axMin, float ayMin, float axMax, float ayMax, Vector2 pos, Vector2 size)
        {
            var img = CreateImage(name, _panel.transform, null, NeonMagenta);
            img.raycastTarget = false;
            var r = img.rectTransform;
            r.anchorMin = new Vector2(axMin, ayMin);
            r.anchorMax = new Vector2(axMax, ayMax);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        public float GetBaseApproachTime(RhythmDifficulty difficulty)
        {
            var chart = FindChart(difficulty);
            return chart != null ? Mathf.Max(0.45f, chart.approachTime) : 1.0f;
        }

        public void StartGame(RhythmDifficulty difficulty, float approachSpeedMultiplier = 1.0f)
        {
            CleanupLiveObjects();

            _currentDifficulty = difficulty;
            _currentChart = FindChart(difficulty);

            float baseApproach = GetBaseApproachTime(difficulty);
            float mult = Mathf.Clamp(approachSpeedMultiplier, 0.5f, 2.5f);
            _effectiveApproachTime = Mathf.Clamp(baseApproach / mult, 0.25f, 2.6f);

            _score = 0;
            _combo = 0;
            _maxCombo = 0;
            _perfectCount = 0;
            _greatCount = 0;
            _goodCount = 0;
            _missCount = 0;

            _nextSpawnIdx = 0;
            _songTime = -Mathf.Max(1.4f, _effectiveApproachTime + 0.2f);
            _songStarted = false;
            _isPlaying = true;
            _lastNoteEndTime = 10f;

            if (_currentChart != null && _currentChart.notes != null && _currentChart.notes.Count > 0)
            {
                for (int i = 0; i < _currentChart.notes.Count; i++)
                {
                    float endT = Mathf.Max(_currentChart.notes[i].time, _currentChart.notes[i].endTime);
                    if (endT > _lastNoteEndTime) _lastNoteEndTime = endT;
                }
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            _bluePos = new Vector2(-360f, -40f);
            _orangePos = new Vector2(360f, -40f);
            _bluePulse = 0f;
            _orangePulse = 0f;
            UpdateCrosshairVisuals();

            _hudDifficultyText.text = FormatDifficultyName(difficulty);
            UpdateHud();

            _musicSource.Stop();
            _musicSource.clip = _songClip;
            _musicSource.loop = false;
        }

        public void StopGame()
        {
            _isPlaying = false;
            _musicSource.Stop();
            CleanupLiveObjects();
        }

        public void Tick(float leftSensitivity, float rightSensitivity)
        {
            if (!_isPlaying) return;

            // Advance song time (1.4s lead-in before audio starts, then sample-accurate sync)
            if (!_songStarted)
            {
                _songTime += Time.deltaTime;
                if (_songTime >= 0f)
                {
                    _songStarted = true;
                    if (_songClip != null)
                    {
                        _musicSource.Play();
                    }
                    _songTime = 0f;
                }
            }
            else if (_songClip != null && _musicSource.isPlaying)
            {
                _songTime = _musicSource.timeSamples / (float)_songClip.frequency;
            }
            else
            {
                _songTime += Time.deltaTime;
            }

            // Update cursors & process clicks
            float halfW = _canvasRect.rect.width * 0.5f - 46f;
            float halfH = _canvasRect.rect.height * 0.5f - 46f;

            bool hasLeft = MultiMouseInput.TryGetLeftState(out var leftState);
            bool hasRight = MultiMouseInput.TryGetRightState(out var rightState);

            if (hasLeft)
            {
                _bluePos.x = Mathf.Clamp(_bluePos.x + leftState.DeltaX * leftSensitivity, -halfW, halfW);
                _bluePos.y = Mathf.Clamp(_bluePos.y - leftState.DeltaY * leftSensitivity, -halfH, halfH);

                // Left mouse (Cyan): Right click = Tap/Long, Left click = Critical
                if (leftState.RightClickedThisFrame)
                {
                    _bluePulse = 1f;
                    TryHitHand(0, _bluePos, false);
                }
                if (leftState.LeftClickedThisFrame)
                {
                    _bluePulse = 1f;
                    TryHitHand(0, _bluePos, true);
                }
            }

            if (hasRight)
            {
                _orangePos.x = Mathf.Clamp(_orangePos.x + rightState.DeltaX * rightSensitivity, -halfW, halfW);
                _orangePos.y = Mathf.Clamp(_orangePos.y - rightState.DeltaY * rightSensitivity, -halfH, halfH);

                // Right mouse (Yellow): Left click = Tap/Long, Right click = Critical
                if (rightState.LeftClickedThisFrame)
                {
                    _orangePulse = 1f;
                    TryHitHand(1, _orangePos, false);
                }
                if (rightState.RightClickedThisFrame)
                {
                    _orangePulse = 1f;
                    TryHitHand(1, _orangePos, true);
                }
            }

            _bluePulse = Mathf.Max(0f, _bluePulse - Time.deltaTime * 7f);
            _orangePulse = Mathf.Max(0f, _orangePulse - Time.deltaTime * 7f);
            UpdateCrosshairVisuals();

            // Spawn approaching notes
            if (_currentChart != null && _currentChart.notes != null)
            {
                float approach = _effectiveApproachTime;
                while (_nextSpawnIdx < _currentChart.notes.Count)
                {
                    var n = _currentChart.notes[_nextSpawnIdx];
                    if (_songTime >= n.time - approach)
                    {
                        SpawnLiveNote(n);
                        _nextSpawnIdx++;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            // Update active notes (approach rings, long holds, misses)
            UpdateLiveNotes(hasLeft && leftState.RightDown, hasRight && rightState.LeftDown);
            UpdateVisualEffects();
            UpdateHud();

            // Check completion
            float endTarget = _songClip != null ? Mathf.Min(_songClip.length - 0.1f, _lastNoteEndTime + 2.2f) : (_lastNoteEndTime + 2.0f);
            if (_songStarted && ((_songClip != null && !_musicSource.isPlaying && _songTime > 5f) || _songTime >= endTarget))
            {
                FinishSong();
            }
        }

        private void TryHitHand(int hand, Vector2 cursorPos, bool isOppositeCritClick)
        {
            LiveNote best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < _liveNotes.Count; i++)
            {
                var ln = _liveNotes[i];
                if (ln.JudgedStart || ln.Finished || ln.Data.hand != hand) continue;

                var ntype = (RhythmNoteType)ln.Data.type;
                bool noteIsCrit = (ntype == RhythmNoteType.Critical || ntype == RhythmNoteType.LongEndCritical);
                if (noteIsCrit != isOppositeCritClick) continue;

                float dt = Mathf.Abs(ln.Data.time - _songTime);
                if (dt > GoodWindow) continue;

                Vector2 notePos = new Vector2(ln.Data.x, ln.Data.y);
                float dist = (cursorPos - notePos).magnitude;
                if (dist > HitRadius) continue;

                // Prefer earliest note in timing window
                float rank = ln.Data.time + dist * 0.0001f;
                if (rank < bestScore)
                {
                    bestScore = rank;
                    best = ln;
                }
            }

            if (best == null)
            {
                Color c = hand == 0 ? BlueCursorColor : OrangeCursorColor;
                SpawnBurst(cursorPos, new Color(c.r, c.g, c.b, 0.45f), 44f, 0.16f);
                return;
            }

            float absDt = Mathf.Abs(best.Data.time - _songTime);
            Color noteColor = hand == 0 ? CyanNoteColor : YellowNoteColor;
            var hitType = (RhythmNoteType)best.Data.type;
            bool isCritType = (hitType == RhythmNoteType.Critical || hitType == RhythmNoteType.LongEndCritical);
            bool isLegacyLong = (hitType == RhythmNoteType.Long && best.Data.longId <= 0);
            Vector2 hitPos = new Vector2(best.Data.x, best.Data.y);

            best.JudgedStart = true;

            if (absDt <= PerfectWindow)
            {
                if (isCritType)
                {
                    RegisterJudge(hitPos, "CRITICAL!", CritColor, 500, ref _perfectCount, true);
                }
                else
                {
                    RegisterJudge(hitPos, "PERFECT!", PerfectColor, 300, ref _perfectCount, false);
                }
            }
            else if (absDt <= GreatWindow)
            {
                RegisterJudge(hitPos, isCritType ? "CRIT GREAT" : "GREAT", GreatColor, isCritType ? 350 : 200, ref _greatCount, isCritType);
            }
            else
            {
                RegisterJudge(hitPos, "GOOD", GoodColor, isCritType ? 200 : 100, ref _goodCount, isCritType);
            }

            SpawnBurst(hitPos, noteColor, 130f, 0.24f);

            if (isLegacyLong)
            {
                best.Holding = true;
                if (best.ApproachRect != null) best.ApproachRect.gameObject.SetActive(false);
                if (best.TrackOrbImage != null) best.TrackOrbImage.gameObject.SetActive(true);
                SetLongNoteBrightness(best, 1.0f);
            }
            else
            {
                best.Finished = true;
            }
        }

        private void UpdateLiveNotes(bool leftPrimaryHeld, bool rightPrimaryHeld)
        {
            float approach = _effectiveApproachTime;

            for (int i = _liveNotes.Count - 1; i >= 0; i--)
            {
                var ln = _liveNotes[i];
                if (ln.Finished)
                {
                    DestroyLiveNote(ln);
                    _liveNotes.RemoveAt(i);
                    continue;
                }

                var n = ln.Data;
                var ntype = (RhythmNoteType)n.type;
                bool isLegacyLong = (ntype == RhythmNoteType.Long && n.longId <= 0);
                Color noteColor = n.hand == 0 ? CyanNoteColor : YellowNoteColor;

                if (!ln.JudgedStart)
                {
                    // Auto-judge LongMid (3) and LongEnd (4) when holding primary button over the point at its time
                    if (ntype == RhythmNoteType.LongMid || ntype == RhythmNoteType.LongEnd)
                    {
                        bool held = n.hand == 0 ? leftPrimaryHeld : rightPrimaryHeld;
                        Vector2 cursorPos = n.hand == 0 ? _bluePos : _orangePos;
                        Vector2 notePos = new Vector2(n.x, n.y);
                        if (held && Mathf.Abs(n.time - _songTime) <= 0.065f && (cursorPos - notePos).magnitude <= HitRadius)
                        {
                            ln.JudgedStart = true;
                            ln.Finished = true;
                            RegisterJudge(notePos, "PERFECT!", PerfectColor, 300, ref _perfectCount, false);
                            SpawnBurst(notePos, noteColor, 130f, 0.24f);
                            DestroyLiveNote(ln);
                            _liveNotes.RemoveAt(i);
                            continue;
                        }
                    }

                    float remain = n.time - _songTime;
                    if (remain < -GoodWindow)
                    {
                        ln.JudgedStart = true;
                        ln.Finished = true;
                        RegisterMiss(new Vector2(n.x, n.y));
                        DestroyLiveNote(ln);
                        _liveNotes.RemoveAt(i);
                        continue;
                    }

                    if (ln.ApproachRect != null)
                    {
                        float t = Mathf.Clamp01(1f - remain / approach);
                        float scale = Mathf.Lerp(2.35f, 1.0f, t);
                        ln.ApproachRect.localScale = Vector3.one * scale;
                        var ac = noteColor;
                        ac.a = Mathf.Lerp(0.25f, 0.95f, t);
                        ln.ApproachImage.color = ac;
                    }
                    if (isLegacyLong)
                    {
                        UpdateLegacyLongMidMarkers(ln, noteColor, approach);
                    }
                }
                else if (isLegacyLong && ln.Holding)
                {
                    UpdateLegacyLongMidMarkers(ln, noteColor, approach);
                    float totalDur = Mathf.Max(0.1f, n.endTime - n.time);
                    float progress = Mathf.Clamp01((_songTime - n.time) / totalDur);
                    Vector2 orbPos = SampleLongPath(n, progress);

                    if (ln.TrackOrbRect != null)
                    {
                        ln.TrackOrbRect.anchoredPosition = orbPos;
                    }

                    bool buttonHeld = n.hand == 0 ? leftPrimaryHeld : rightPrimaryHeld;
                    Vector2 cursorPos = n.hand == 0 ? _bluePos : _orangePos;
                    bool inRange = (cursorPos - orbPos).magnitude <= LongFollowRadius;

                    if (buttonHeld && inRange)
                    {
                        ln.HoldBreakTimer = 0f;
                        ln.HoldTickAccum += Time.deltaTime;
                        if (ln.HoldTickAccum >= 0.12f)
                        {
                            ln.HoldTickAccum -= 0.12f;
                            _score += 25;
                        }
                        SetLongNoteBrightness(ln, 1.0f);
                    }
                    else
                    {
                        ln.HoldBreakTimer += Time.deltaTime;
                        SetLongNoteBrightness(ln, 0.45f);
                        if (ln.HoldBreakTimer > 0.24f)
                        {
                            ln.Holding = false;
                            ln.Finished = true;
                            RegisterMiss(orbPos);
                            DestroyLiveNote(ln);
                            _liveNotes.RemoveAt(i);
                            continue;
                        }
                    }

                    if (_songTime >= n.endTime)
                    {
                        ln.Holding = false;
                        ln.Finished = true;
                        GetLongPoints(n, _tmpPathPoints);
                        Vector2 endPos = _tmpPathPoints[_tmpPathPoints.Count - 1];
                        RegisterJudge(endPos, "PERFECT!", PerfectColor, 300, ref _perfectCount, false);
                        SpawnBurst(endPos, noteColor, 160f, 0.26f);
                        DestroyLiveNote(ln);
                        _liveNotes.RemoveAt(i);
                    }
                }
            }

            UpdateLiveLongSpans(leftPrimaryHeld, rightPrimaryHeld);
            UpdateSimLines(approach);
        }

        private void UpdateLiveLongSpans(bool leftPrimaryHeld, bool rightPrimaryHeld)
        {
            for (int i = _liveLongSpans.Count - 1; i >= 0; i--)
            {
                var span = _liveLongSpans[i];
                if (_songTime > span.EndTime + GoodWindow)
                {
                    DestroyLongSpan(span);
                    _liveLongSpans.RemoveAt(i);
                    continue;
                }

                bool activeHold = (_songTime >= span.StartTime - 0.05f && _songTime <= span.EndTime + 0.05f)
                    && (span.Hand == 0 ? leftPrimaryHeld : rightPrimaryHeld);
                float factor = activeHold ? 1.0f : 0.72f;
                Color baseCol = span.Hand == 0 ? CyanNoteColor : YellowNoteColor;
                Color outerCol = new Color(baseCol.r * factor, baseCol.g * factor, baseCol.b * factor, 1f);
                Color chevCol = new Color(baseCol.r * factor, baseCol.g * factor, baseCol.b * factor, 0.95f);

                for (int k = 0; k < span.OuterImages.Count; k++) span.OuterImages[k].color = outerCol;
                for (int k = 0; k < span.ChevronImages.Count; k++) span.ChevronImages[k].color = chevCol;

                if (span.TrackOrbImage != null)
                {
                    bool showOrb = _songTime >= span.StartTime && _songTime <= span.EndTime;
                    span.TrackOrbImage.gameObject.SetActive(showOrb);
                    if (showOrb)
                    {
                        span.TrackOrbRect.anchoredPosition = SampleSpanPosition(span.Nodes, _songTime);
                    }
                }
            }
        }

        private void UpdateSimLines(float approach)
        {
            for (int i = _simLines.Count - 1; i >= 0; i--)
            {
                var sl = _simLines[i];
                bool invalid = sl.NoteB == null || sl.NoteB.JudgedStart || sl.NoteB.Finished;
                if (!invalid && sl.NoteA != null)
                {
                    invalid = sl.AllowWhileNoteAHolding ? sl.NoteA.Finished : (sl.NoteA.JudgedStart || sl.NoteA.Finished);
                }

                if (invalid)
                {
                    if (sl.LineRect != null) UnityEngine.Object.Destroy(sl.LineRect.gameObject);
                    _simLines.RemoveAt(i);
                    continue;
                }

                float refTime = sl.NoteA != null && !sl.AllowWhileNoteAHolding
                    ? Mathf.Min(sl.NoteA.Data.time, sl.NoteB.Data.time)
                    : sl.NoteB.Data.time;
                float remain = refTime - _songTime;
                float t = Mathf.Clamp01(1f - remain / approach);
                sl.LineImage.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.30f, 0.92f, t));
            }
        }

        private void SpawnLiveNote(RhythmNoteData n)
        {
            Color noteColor = n.hand == 0 ? CyanNoteColor : YellowNoteColor;
            var ntype = (RhythmNoteType)n.type;
            bool isLegacyLong = (ntype == RhythmNoteType.Long && n.longId <= 0);

            var ln = new LiveNote
            {
                Data = n
            };

            if (isLegacyLong)
            {
                BuildLongNoteVisual(ln, n, noteColor);
            }
            else
            {
                if (n.longId > 0)
                {
                    EnsureLongSpanVisual(n.longId, n.hand, noteColor);
                }

                var root = new GameObject($"Note_{ntype}");
                root.transform.SetParent(_notesLayer, false);
                var rootRect = root.AddComponent<RectTransform>();
                rootRect.anchoredPosition = new Vector2(n.x, n.y);
                rootRect.sizeDelta = Vector2.zero;
                ln.Root = root;

                bool isStar = (ntype == RhythmNoteType.Critical || ntype == RhythmNoteType.LongEndCritical);
                Sprite headSprite = isStar ? _hollowStarSprite : _thickRingSprite;
                float headSize = isStar ? 141f : 124f;

                var headImg = CreateImage("Head", root.transform, headSprite, noteColor);
                headImg.raycastTarget = false;
                headImg.rectTransform.sizeDelta = new Vector2(headSize, headSize);
                ln.HeadRect = headImg.rectTransform;
                ln.HeadImage = headImg;

                if (ntype == RhythmNoteType.LongStart)
                {
                    var dot = CreateImage("CenterDot", root.transform, _circleSprite, noteColor);
                    dot.raycastTarget = false;
                    dot.rectTransform.sizeDelta = new Vector2(32f, 32f);
                }
                else if (ntype == RhythmNoteType.LongEnd)
                {
                    var innerRing = CreateImage("EndInnerRing", root.transform, _thinRingSprite, noteColor);
                    innerRing.raycastTarget = false;
                    innerRing.rectTransform.sizeDelta = new Vector2(72f, 72f);
                }

                var appImg = CreateImage("Approach", root.transform, _thinRingSprite, noteColor);
                appImg.raycastTarget = false;
                float appSize = 126f;
                appImg.rectTransform.sizeDelta = new Vector2(appSize, appSize);
                ln.ApproachRect = appImg.rectTransform;
                ln.ApproachImage = appImg;
            }

            // Connect simultaneous notes with a crisp white line
            for (int i = 0; i < _liveNotes.Count; i++)
            {
                var other = _liveNotes[i];
                if (other.Data.hand == n.hand || other.Finished) continue;

                // 1. Exact simultaneous onset
                if (!other.JudgedStart && Mathf.Abs(other.Data.time - n.time) <= 0.02f)
                {
                    AddSimLine(other, ln, false, new Vector2(other.Data.x, other.Data.y), new Vector2(n.x, n.y));
                }
                // 2. Tap/Crit arriving during an opposite-hand legacy Long Note
                else if ((ntype == RhythmNoteType.Tap || ntype == RhythmNoteType.Critical)
                    && other.Data.type == (int)RhythmNoteType.Long && other.Data.longId <= 0
                    && n.time > other.Data.time + 0.02f && n.time <= other.Data.endTime + 0.02f)
                {
                    float frac = Mathf.Clamp01((n.time - other.Data.time) / Mathf.Max(0.01f, other.Data.endTime - other.Data.time));
                    Vector2 lPos = SampleLongPath(other.Data, frac);
                    AddSimLine(other, ln, true, lPos, new Vector2(n.x, n.y));
                }
            }

            // 3. Tap/Crit arriving during an opposite-hand node-based Long Note (longId > 0)
            if (ntype == RhythmNoteType.Tap || ntype == RhythmNoteType.Critical)
            {
                for (int s = 0; s < _liveLongSpans.Count; s++)
                {
                    var span = _liveLongSpans[s];
                    if (span.Hand == n.hand) continue;
                    if (n.time > span.StartTime + 0.02f && n.time <= span.EndTime + 0.02f)
                    {
                        Vector2 lPos = SampleSpanPosition(span.Nodes, n.time);
                        AddSimLine(null, ln, false, lPos, new Vector2(n.x, n.y));
                    }
                }
            }

            _liveNotes.Add(ln);
        }

        private void AddSimLine(LiveNote noteA, LiveNote noteB, bool allowHolding, Vector2 posA, Vector2 posB)
        {
            var lineImg = CreateImage("SimLine", _simLinesLayer, null, new Color(1f, 1f, 1f, 0.7f));
            lineImg.raycastTarget = false;
            var lineRect = lineImg.rectTransform;
            lineRect.pivot = new Vector2(0f, 0.5f);
            UpdateLine(lineRect, posA, posB, 6f);
            _simLines.Add(new SimPairLine
            {
                NoteA = noteA,
                NoteB = noteB,
                AllowWhileNoteAHolding = allowHolding,
                LineRect = lineRect,
                LineImage = lineImg
            });
        }

        private void EnsureLongSpanVisual(int longId, int hand, Color noteColor)
        {
            for (int i = 0; i < _liveLongSpans.Count; i++)
            {
                if (_liveLongSpans[i].LongId == longId) return;
            }
            if (_currentChart == null || _currentChart.notes == null) return;

            var span = new LiveLongSpan
            {
                LongId = longId,
                Hand = hand
            };

            for (int i = 0; i < _currentChart.notes.Count; i++)
            {
                var item = _currentChart.notes[i];
                if (item.longId == longId)
                {
                    span.Nodes.Add(item);
                }
            }
            if (span.Nodes.Count < 2) return;

            span.Nodes.Sort((a, b) => a.time.CompareTo(b.time));
            span.StartTime = span.Nodes[0].time;
            span.EndTime = span.Nodes[span.Nodes.Count - 1].time;

            span.OuterObj = new GameObject($"LongSpanOuter_{longId}");
            span.OuterObj.transform.SetParent(_longOuterLayer, false);
            StretchFull(span.OuterObj.AddComponent<RectTransform>());

            span.InnerObj = new GameObject($"LongSpanInner_{longId}");
            span.InnerObj.transform.SetParent(_longInnerLayer, false);
            StretchFull(span.InnerObj.AddComponent<RectTransform>());

            span.ChevronsObj = new GameObject($"LongSpanChevrons_{longId}");
            span.ChevronsObj.transform.SetParent(_longChevronsLayer, false);
            StretchFull(span.ChevronsObj.AddComponent<RectTransform>());

            Color mutedCol = new Color(noteColor.r * 0.72f, noteColor.g * 0.72f, noteColor.b * 0.72f, 1f);
            Color chevronCol = new Color(noteColor.r * 0.65f, noteColor.g * 0.65f, noteColor.b * 0.65f, 0.95f);

            for (int i = 0; i < span.Nodes.Count - 1; i++)
            {
                Vector2 a = new Vector2(span.Nodes[i].x, span.Nodes[i].y);
                Vector2 b = new Vector2(span.Nodes[i + 1].x, span.Nodes[i + 1].y);
                AddCapsuleSegment(span.OuterObj.transform, a, b, LongOuterWidth, mutedCol, span.OuterImages);
                AddCapsuleSegment(span.InnerObj.transform, a, b, LongInnerWidth, PlayfieldBlack, null);
                AddChevronsAlongSegment(span.ChevronsObj.transform, a, b, chevronCol, span.ChevronImages);
            }

            var orbImg = CreateImage($"LongSpanOrb_{longId}", _effectsLayer, _circleSprite, Color.white);
            orbImg.raycastTarget = false;
            orbImg.rectTransform.sizeDelta = new Vector2(60f, 60f);
            orbImg.rectTransform.anchoredPosition = new Vector2(span.Nodes[0].x, span.Nodes[0].y);
            orbImg.gameObject.SetActive(false);
            span.TrackOrbRect = orbImg.rectTransform;
            span.TrackOrbImage = orbImg;

            _liveLongSpans.Add(span);
        }

        private static Vector2 SampleSpanPosition(List<RhythmNoteData> nodes, float targetTime)
        {
            if (nodes.Count == 0) return Vector2.zero;
            if (targetTime <= nodes[0].time) return new Vector2(nodes[0].x, nodes[0].y);
            for (int i = 0; i < nodes.Count - 1; i++)
            {
                var a = nodes[i];
                var b = nodes[i + 1];
                if (targetTime <= b.time + 1e-4f)
                {
                    float t = Mathf.Clamp01((targetTime - a.time) / Mathf.Max(0.001f, b.time - a.time));
                    return Vector2.Lerp(new Vector2(a.x, a.y), new Vector2(b.x, b.y), t);
                }
            }
            var last = nodes[nodes.Count - 1];
            return new Vector2(last.x, last.y);
        }

        private void BuildLongNoteVisual(LiveNote ln, RhythmNoteData n, Color noteColor)
        {
            GetLongPoints(n, _tmpPathPoints);
            Vector2 p0 = _tmpPathPoints[0];

            var outerObj = new GameObject("LongOuter");
            outerObj.transform.SetParent(_longOuterLayer, false);
            StretchFull(outerObj.AddComponent<RectTransform>());
            ln.LongOuterObj = outerObj;

            var innerObj = new GameObject("LongInner");
            innerObj.transform.SetParent(_longInnerLayer, false);
            StretchFull(innerObj.AddComponent<RectTransform>());
            ln.LongInnerObj = innerObj;

            var chevObj = new GameObject("LongChevrons");
            chevObj.transform.SetParent(_longChevronsLayer, false);
            StretchFull(chevObj.AddComponent<RectTransform>());
            ln.LongChevronsObj = chevObj;

            Color mutedCol = new Color(noteColor.r * 0.72f, noteColor.g * 0.72f, noteColor.b * 0.72f, 1f);
            Color chevronCol = new Color(noteColor.r * 0.65f, noteColor.g * 0.65f, noteColor.b * 0.65f, 0.95f);

            for (int s = 0; s < _tmpPathPoints.Count - 1; s++)
            {
                Vector2 a = _tmpPathPoints[s];
                Vector2 b = _tmpPathPoints[s + 1];
                AddCapsuleSegment(outerObj.transform, a, b, LongOuterWidth, mutedCol, ln.OuterImages);
                AddCapsuleSegment(innerObj.transform, a, b, LongInnerWidth, PlayfieldBlack, null);
                AddChevronsAlongSegment(chevObj.transform, a, b, chevronCol, ln.ChevronImages);
            }

            // Start head ring & approach ring
            var root = new GameObject("LongHead");
            root.transform.SetParent(_notesLayer, false);
            var rootRect = root.AddComponent<RectTransform>();
            rootRect.anchoredPosition = Vector2.zero;
            rootRect.sizeDelta = Vector2.zero;
            ln.Root = root;

            var startRing = CreateImage("StartRing", root.transform, _thickRingSprite, noteColor);
            startRing.raycastTarget = false;
            startRing.rectTransform.anchoredPosition = p0;
            startRing.rectTransform.sizeDelta = new Vector2(115f, 115f);

            var appImg = CreateImage("Approach", root.transform, _thinRingSprite, noteColor);
            appImg.raycastTarget = false;
            appImg.rectTransform.anchoredPosition = p0;
            appImg.rectTransform.sizeDelta = new Vector2(117f, 117f);
            ln.ApproachRect = appImg.rectTransform;
            ln.ApproachImage = appImg;

            float totalLen = 0f;
            for (int s = 0; s < _tmpPathPoints.Count - 1; s++)
            {
                totalLen += (_tmpPathPoints[s + 1] - _tmpPathPoints[s]).magnitude;
            }
            if (_tmpPathPoints.Count >= 3)
            {
                float accum = 0f;
                for (int m = 1; m < _tmpPathPoints.Count - 1; m++)
                {
                    accum += (_tmpPathPoints[m] - _tmpPathPoints[m - 1]).magnitude;
                    float frac = totalLen > 0.01f ? Mathf.Clamp01(accum / totalLen) : (m / (float)(_tmpPathPoints.Count - 1));
                    float midTime = Mathf.Lerp(n.time, n.endTime, frac);
                    AddLegacyMidMarker(ln, root.transform, _tmpPathPoints[m], midTime, noteColor);
                }
            }
            else if (_tmpPathPoints.Count == 2)
            {
                Vector2 midPos = Vector2.Lerp(_tmpPathPoints[0], _tmpPathPoints[1], 0.5f);
                float midTime = (n.time + n.endTime) * 0.5f;
                AddLegacyMidMarker(ln, root.transform, midPos, midTime, noteColor);
            }
            if (_tmpPathPoints.Count >= 2)
            {
                AddLegacyMidMarker(ln, root.transform, _tmpPathPoints[_tmpPathPoints.Count - 1], n.endTime, noteColor);
            }

            var orbImg = CreateImage("TrackOrb", root.transform, _circleSprite, Color.white);
            orbImg.raycastTarget = false;
            orbImg.rectTransform.anchoredPosition = p0;
            orbImg.rectTransform.sizeDelta = new Vector2(60f, 60f);
            orbImg.gameObject.SetActive(false);
            ln.TrackOrbRect = orbImg.rectTransform;
            ln.TrackOrbImage = orbImg;
        }

        private void AddLegacyMidMarker(LiveNote ln, Transform parent, Vector2 pos, float midTime, Color noteColor)
        {
            var midRoot = new GameObject("LongMidMarker");
            midRoot.transform.SetParent(parent, false);
            var midRootRect = midRoot.AddComponent<RectTransform>();
            midRootRect.anchoredPosition = pos;
            midRootRect.sizeDelta = Vector2.zero;

            var midHead = CreateImage("MidRing", midRoot.transform, _thickRingSprite, noteColor);
            midHead.raycastTarget = false;
            midHead.rectTransform.sizeDelta = new Vector2(124f, 124f);

            var midApp = CreateImage("MidApproach", midRoot.transform, _thinRingSprite, noteColor);
            midApp.raycastTarget = false;
            midApp.rectTransform.sizeDelta = new Vector2(126f, 126f);
            midApp.gameObject.SetActive(false);

            ln.MidMarkers.Add(new LongMidMarker
            {
                Time = midTime,
                RootObj = midRoot,
                ApproachRect = midApp.rectTransform,
                ApproachImage = midApp
            });
        }

        private void UpdateLegacyLongMidMarkers(LiveNote ln, Color noteColor, float approach)
        {
            for (int m = 0; m < ln.MidMarkers.Count; m++)
            {
                var marker = ln.MidMarkers[m];
                if (marker.RootObj == null) continue;
                float remain = marker.Time - _songTime;
                if (remain < -0.05f)
                {
                    marker.RootObj.SetActive(false);
                    continue;
                }
                marker.RootObj.SetActive(true);
                if (remain <= approach)
                {
                    marker.ApproachRect.gameObject.SetActive(true);
                    float t = Mathf.Clamp01(1f - remain / approach);
                    marker.ApproachRect.localScale = Vector3.one * Mathf.Lerp(2.35f, 1.0f, t);
                    var ac = noteColor;
                    ac.a = Mathf.Lerp(0.25f, 0.95f, t);
                    marker.ApproachImage.color = ac;
                }
                else
                {
                    marker.ApproachRect.gameObject.SetActive(false);
                }
            }
        }

        private void AddCapsuleSegment(Transform parent, Vector2 a, Vector2 b, float thickness, Color color, List<Image> outImages)
        {
            Vector2 delta = b - a;
            float len = delta.magnitude;
            Vector2 mid = (a + b) * 0.5f;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;

            var img = CreateImage("Seg", parent, _capsuleSprite, color);
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            img.rectTransform.anchoredPosition = mid;
            img.rectTransform.sizeDelta = new Vector2(len + thickness, thickness);
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
            if (outImages != null) outImages.Add(img);
        }

        private void AddChevronsAlongSegment(Transform parent, Vector2 a, Vector2 b, Color color, List<Image> outImages)
        {
            Vector2 delta = b - a;
            float len = delta.magnitude;
            if (len < 30f) return;

            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            int count = Mathf.Max(1, Mathf.FloorToInt(len / 56f));
            for (int i = 1; i <= count; i++)
            {
                float t = i / (float)(count + 1);
                Vector2 pos = Vector2.Lerp(a, b, t);
                var tri = CreateImage("Chevron", parent, _triangleSprite, color);
                tri.raycastTarget = false;
                tri.rectTransform.anchoredPosition = pos;
                tri.rectTransform.sizeDelta = new Vector2(49f, 49f);
                tri.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
                outImages.Add(tri);
            }
        }

        private static void SetLongNoteBrightness(LiveNote ln, float factor)
        {
            Color baseCol = ln.Data.hand == 0 ? CyanNoteColor : YellowNoteColor;
            Color outerCol = new Color(baseCol.r * factor, baseCol.g * factor, baseCol.b * factor, 1f);
            Color chevCol = new Color(baseCol.r * factor, baseCol.g * factor, baseCol.b * factor, 0.95f);

            for (int i = 0; i < ln.OuterImages.Count; i++)
            {
                ln.OuterImages[i].color = outerCol;
            }
            for (int i = 0; i < ln.ChevronImages.Count; i++)
            {
                ln.ChevronImages[i].color = chevCol;
            }
        }

        private static void GetLongPoints(RhythmNoteData n, List<Vector2> outPoints)
        {
            outPoints.Clear();
            if (n.pathX != null && n.pathY != null && n.pathX.Length >= 2 && n.pathX.Length == n.pathY.Length)
            {
                for (int i = 0; i < n.pathX.Length; i++)
                {
                    outPoints.Add(new Vector2(n.pathX[i], n.pathY[i]));
                }
                return;
            }
            outPoints.Add(new Vector2(n.x, n.y));
            outPoints.Add(new Vector2(n.midX, n.midY));
            outPoints.Add(new Vector2(n.endX, n.endY));
        }

        private Vector2 SampleLongPath(RhythmNoteData n, float t)
        {
            GetLongPoints(n, _tmpPathPoints);
            if (_tmpPathPoints.Count == 0) return Vector2.zero;
            if (_tmpPathPoints.Count == 1) return _tmpPathPoints[0];

            float total = 0f;
            for (int i = 0; i < _tmpPathPoints.Count - 1; i++)
            {
                total += (_tmpPathPoints[i + 1] - _tmpPathPoints[i]).magnitude;
            }
            if (total < 1f) return _tmpPathPoints[0];

            float targetDist = Mathf.Clamp01(t) * total;
            float accum = 0f;
            for (int i = 0; i < _tmpPathPoints.Count - 1; i++)
            {
                Vector2 a = _tmpPathPoints[i];
                Vector2 b = _tmpPathPoints[i + 1];
                float segLen = (b - a).magnitude;
                if (accum + segLen >= targetDist && segLen > 0.01f)
                {
                    return Vector2.Lerp(a, b, (targetDist - accum) / segLen);
                }
                accum += segLen;
            }
            return _tmpPathPoints[_tmpPathPoints.Count - 1];
        }

        private void RegisterJudge(Vector2 pos, string label, Color color, int basePoints, ref int counter, bool isCrit)
        {
            counter++;
            _combo++;
            if (_combo > _maxCombo) _maxCombo = _combo;

            float comboMult = 1f + Mathf.Min(0.5f, _combo * 0.01f);
            _score += Mathf.RoundToInt(basePoints * comboMult);

            SpawnJudgeText(pos + new Vector2(0f, 45f), label, color);

            var clip = isCrit && _critClip != null ? _critClip : _popClip;
            if (clip != null)
            {
                _sfxSource.pitch = isCrit ? 1.0f : UnityEngine.Random.Range(0.96f, 1.12f);
                _sfxSource.PlayOneShot(clip);
            }
        }

        private void RegisterMiss(Vector2 pos)
        {
            _missCount++;
            _combo = 0;
            SpawnJudgeText(pos + new Vector2(0f, 35f), "MISS", MissColor);
        }

        private void SpawnJudgeText(Vector2 pos, string label, Color color)
        {
            var txt = CreateText("Judge", _effectsLayer, label, pos, new Vector2(280f, 60f), 32, color, FontStyle.Bold, TextAnchor.MiddleCenter);
            _judges.Add(new FloatingJudge
            {
                Rect = txt.rectTransform,
                Text = txt,
                Elapsed = 0f,
                Duration = 0.48f,
                StartPos = pos
            });
        }

        private void SpawnBurst(Vector2 pos, Color color, float size, float duration)
        {
            var ring = CreateImage("Burst", _effectsLayer, _thinRingSprite, color);
            ring.raycastTarget = false;
            ring.rectTransform.anchoredPosition = pos;
            ring.rectTransform.sizeDelta = new Vector2(size, size);
            ring.rectTransform.localScale = Vector3.one * 0.5f;
            _bursts.Add(new BurstRing
            {
                Rect = ring.rectTransform,
                Image = ring,
                Elapsed = 0f,
                Duration = duration,
                BaseColor = color
            });
        }

        private void UpdateVisualEffects()
        {
            for (int i = _judges.Count - 1; i >= 0; i--)
            {
                var j = _judges[i];
                j.Elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(j.Elapsed / j.Duration);
                if (t >= 1f)
                {
                    UnityEngine.Object.Destroy(j.Rect.gameObject);
                    _judges.RemoveAt(i);
                    continue;
                }
                j.Rect.anchoredPosition = j.StartPos + new Vector2(0f, t * 38f);
                var c = j.Text.color;
                c.a = 1f - t * t;
                j.Text.color = c;
            }

            for (int i = _bursts.Count - 1; i >= 0; i--)
            {
                var b = _bursts[i];
                b.Elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(b.Elapsed / b.Duration);
                if (t >= 1f)
                {
                    UnityEngine.Object.Destroy(b.Rect.gameObject);
                    _bursts.RemoveAt(i);
                    continue;
                }
                b.Rect.localScale = Vector3.one * Mathf.Lerp(0.55f, 1.55f, 1f - (1f - t) * (1f - t));
                var c = b.BaseColor;
                c.a *= (1f - t);
                b.Image.color = c;
            }
        }

        private void UpdateCrosshairVisuals()
        {
            _blueCrosshair.anchoredPosition = _bluePos;
            _orangeCrosshair.anchoredPosition = _orangePos;

            _blueCrosshair.localScale = Vector3.one * (1f + _bluePulse * 0.30f);
            _orangeCrosshair.localScale = Vector3.one * (1f + _orangePulse * 0.30f);

            float w = _canvasRect.rect.width;
            float h = _canvasRect.rect.height;

            UpdateLine(_blueLine, new Vector2(-w * 0.25f, -h * 0.5f), _bluePos, 3f);
            UpdateLine(_orangeLine, new Vector2(w * 0.25f, -h * 0.5f), _orangePos, 3f);
        }

        private void UpdateHud()
        {
            _hudScoreText.text = _score.ToString("D6");
            _hudComboText.text = _combo > 0 ? $"{_combo} COMBO" : "";

            float totalLen = _songClip != null ? _songClip.length : _lastNoteEndTime;
            float frac = totalLen > 0.1f ? Mathf.Clamp01(_songTime / totalLen) : 0f;
            _progressFill.anchorMax = new Vector2(frac, 1f);
        }

        private void FinishSong()
        {
            _isPlaying = false;
            _musicSource.Stop();
            CleanupLiveObjects();

            if (_finishClip != null)
            {
                _sfxSource.pitch = 1f;
                _sfxSource.PlayOneShot(_finishClip);
            }

            int total = _currentChart != null && _currentChart.notes != null ? _currentChart.notes.Count : 0;
            OnFinished?.Invoke(new RhythmResultData
            {
                Difficulty = _currentDifficulty,
                Score = _score,
                MaxCombo = _maxCombo,
                PerfectCount = _perfectCount,
                GreatCount = _greatCount,
                GoodCount = _goodCount,
                MissCount = _missCount,
                TotalNotes = total
            });
        }

        private DifficultyChart FindChart(RhythmDifficulty difficulty)
        {
            if (difficulty == RhythmDifficulty.CustomA || difficulty == RhythmDifficulty.CustomB || difficulty == RhythmDifficulty.CustomC)
            {
                string suffix = difficulty == RhythmDifficulty.CustomA ? "A" : (difficulty == RhythmDifficulty.CustomB ? "B" : "C");
                string fileName = $"CustomChart_{suffix}";
                string diskPath = System.IO.Path.Combine(Application.dataPath, "Resources", "Charts", fileName + ".json");
                if (System.IO.File.Exists(diskPath))
                {
                    return JsonUtility.FromJson<DifficultyChart>(System.IO.File.ReadAllText(diskPath));
                }
                var customAsset = Resources.Load<TextAsset>("Charts/" + fileName);
                if (customAsset != null)
                {
                    return JsonUtility.FromJson<DifficultyChart>(customAsset.text);
                }
                return null;
            }

            if (_chartCollection == null || _chartCollection.difficulties == null || _chartCollection.difficulties.Count == 0)
            {
                return null;
            }

            string target = difficulty.ToString().ToUpperInvariant();
            for (int i = 0; i < _chartCollection.difficulties.Count; i++)
            {
                if (string.Equals(_chartCollection.difficulties[i].difficulty, target, StringComparison.OrdinalIgnoreCase))
                {
                    return _chartCollection.difficulties[i];
                }
            }
            return _chartCollection.difficulties[0];
        }

        private static string FormatDifficultyName(RhythmDifficulty difficulty)
        {
            switch (difficulty)
            {
                case RhythmDifficulty.CustomA: return "創作譜面 A";
                case RhythmDifficulty.CustomB: return "創作譜面 B";
                case RhythmDifficulty.CustomC: return "創作譜面 C";
                default: return difficulty.ToString().ToUpperInvariant();
            }
        }

        private static void DestroyLiveNote(LiveNote ln)
        {
            if (ln.Root != null) UnityEngine.Object.Destroy(ln.Root);
            if (ln.LongOuterObj != null) UnityEngine.Object.Destroy(ln.LongOuterObj);
            if (ln.LongInnerObj != null) UnityEngine.Object.Destroy(ln.LongInnerObj);
            if (ln.LongChevronsObj != null) UnityEngine.Object.Destroy(ln.LongChevronsObj);
        }

        private static void DestroyLongSpan(LiveLongSpan span)
        {
            if (span.OuterObj != null) UnityEngine.Object.Destroy(span.OuterObj);
            if (span.InnerObj != null) UnityEngine.Object.Destroy(span.InnerObj);
            if (span.ChevronsObj != null) UnityEngine.Object.Destroy(span.ChevronsObj);
            if (span.TrackOrbImage != null) UnityEngine.Object.Destroy(span.TrackOrbImage.gameObject);
        }

        private void CleanupLiveObjects()
        {
            for (int i = 0; i < _liveNotes.Count; i++)
            {
                DestroyLiveNote(_liveNotes[i]);
            }
            _liveNotes.Clear();

            for (int i = 0; i < _liveLongSpans.Count; i++)
            {
                DestroyLongSpan(_liveLongSpans[i]);
            }
            _liveLongSpans.Clear();

            for (int i = 0; i < _simLines.Count; i++)
            {
                if (_simLines[i].LineRect != null) UnityEngine.Object.Destroy(_simLines[i].LineRect.gameObject);
            }
            _simLines.Clear();

            for (int i = 0; i < _judges.Count; i++)
            {
                if (_judges[i].Rect != null) UnityEngine.Object.Destroy(_judges[i].Rect.gameObject);
            }
            _judges.Clear();

            for (int i = 0; i < _bursts.Count; i++)
            {
                if (_bursts[i].Rect != null) UnityEngine.Object.Destroy(_bursts[i].Rect.gameObject);
            }
            _bursts.Clear();
        }

        private static RectTransform CreateLayer(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            StretchFull(rect);
            return rect;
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
            txt.font = _font;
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

        private static void UpdateLine(RectTransform line, Vector2 from, Vector2 to, float thickness)
        {
            Vector2 dir = to - from;
            float len = dir.magnitude;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            line.anchoredPosition = from;
            line.sizeDelta = new Vector2(len, thickness);
            line.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
