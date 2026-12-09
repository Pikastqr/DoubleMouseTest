using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DoubleMouse
{
    public class CardGameController
    {
        public enum ElementType
        {
            Fire = 0,
            Water = 1,
            Thunder = 2,
            Ice = 3,
            Grass = 4
        }

        private enum CardState
        {
            SlidingIn,
            Idle,
            Held,
            Returning,
            Flying
        }

        private sealed class CardInstance
        {
            public int SlotIndex;
            public ElementType Element;
            public CardState State;
            public int HeldByHand; // -1 none, 0 left, 1 right

            public RectTransform Rect;
            public Image FrameImage;
            public Image IconImage;

            public Vector2 StartPos;
            public Vector2 TargetPos;
            public float AnimElapsed;
            public float AnimDuration;

            public Vector2 Velocity;
            public float ThrowTime;
            public bool ComboPaired;
            public bool ComboWaitMerge;
            public ElementType ComboPartnerElement;
            public float ComboTimeDelta;
        }

        private sealed class FloatingTextFx
        {
            public RectTransform Rect;
            public Text Text;
            public Vector2 StartPos;
            public float RiseY;
            public float Elapsed;
            public float Duration;
            public float BaseAlpha;
            public float StartScale;
        }

        private sealed class BurstFx
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 Velocity;
            public float Elapsed;
            public float Duration;
            public float StartScale;
            public float EndScale;
            public Color BaseColor;
        }

        private static readonly Color PlayfieldOlive = new Color32(51, 37, 4, 255);     // #332504
        private static readonly Color GoldBorderColor = new Color32(165, 126, 26, 255); // #A57E1A
        private static readonly Color BossBodyGray = new Color32(214, 214, 214, 255);
        private static readonly Color BossHatRed = new Color32(255, 16, 16, 255);
        private static readonly Color BlueMouseColor = new Color32(41, 182, 246, 255);
        private static readonly Color RedMouseColor = new Color32(239, 68, 68, 255);

        private static readonly Color FireColor = new Color32(255, 92, 20, 255);
        private static readonly Color WaterColor = new Color32(24, 110, 255, 255);
        private static readonly Color ThunderColor = new Color32(255, 198, 0, 255);
        private static readonly Color IceColor = new Color32(145, 244, 255, 255);
        private static readonly Color GrassColor = new Color32(42, 255, 24, 255);

        private static readonly Color NiceGreen = new Color32(57, 230, 91, 255);
        private static readonly Color GreatBlue = new Color32(56, 182, 255, 255);
        private static readonly Color SpecialPink = new Color32(255, 79, 216, 255);
        private static readonly Color JustYellow = new Color32(255, 232, 0, 255);

        private static readonly Vector2 BossCenter = new Vector2(0f, 195f);
        private const float CardWidth = 185f;
        private const float CardHeight = 247f;
        private const float GrabHalfW = 108f;
        private const float GrabHalfH = 140f;
        private const float AutoHitBossRadius = 185f;
        private const float ThrowNearBossRadius = 275f;
        private const float ThrowFlickSpeed = 420f;
        private const float FlightDuration = 0.16f;

        // 10 card slots spaced cleanly for 1.2x cards around the snowman boss
        private static readonly Vector2[] SlotPositions =
        {
            new Vector2(-640f,  275f),
            new Vector2(-725f,    0f),
            new Vector2(-725f, -275f),
            new Vector2(-395f,  125f),
            new Vector2(-355f, -240f),
            new Vector2(   0f, -260f),
            new Vector2( 395f,  125f),
            new Vector2( 355f, -240f),
            new Vector2( 725f,    0f),
            new Vector2( 725f, -275f)
        };

        private readonly RectTransform _canvasRect;
        private readonly GameObject _panel;
        private readonly Font _font;
        private readonly AudioSource _sfxSource;
        private readonly AudioClip _popClip;
        private readonly AudioClip _comboClip;
        private readonly AudioClip _critClip;

        private readonly Sprite _crosshairSprite;
        private readonly Sprite _circleSprite;
        private readonly Sprite _ringSprite;
        private readonly Sprite _cornerTriangleSprite;
        private readonly Sprite _cardFrameSprite;
        private readonly Sprite[] _elementSprites = new Sprite[5];

        private RectTransform _cardsLayer;
        private RectTransform _effectsLayer;
        private RectTransform _bossRoot;
        private Image _screenFlashImage;
        private float _screenFlashAlpha;
        private Text _totalDamageText;

        private RectTransform _blueCrosshair;
        private RectTransform _redCrosshair;
        private RectTransform _blueLine;
        private RectTransform _redLine;

        private readonly CardInstance[] _slotCards = new CardInstance[SlotPositions.Length];
        private readonly float[] _slotRefillTimers = new float[SlotPositions.Length];
        private readonly List<CardInstance> _flyingCards = new List<CardInstance>(8);
        private readonly List<FloatingTextFx> _textEffects = new List<FloatingTextFx>(24);
        private readonly List<BurstFx> _burstEffects = new List<BurstFx>(64);

        private Vector2 _bluePos;
        private Vector2 _redPos;
        private Vector2 _blueVel;
        private Vector2 _redVel;
        private bool _prevLeftDown;
        private bool _prevRightDown;
        private bool _leftLockGrabUntilRelease;
        private bool _rightLockGrabUntilRelease;
        private float _bluePulse;
        private float _redPulse;

        private CardInstance _heldLeftCard;
        private CardInstance _heldRightCard;

        private float _bossShakeTimer;
        private float _bossShakeStrength;
        private int _totalDamage;
        private bool _isPlaying;

        // Tracks a recent solo throw so a second hand throwing within 1.0s upgrades into a combo
        private bool _hasPendingSingle;
        private int _pendingSingleHand;
        private ElementType _pendingSingleElement;
        private float _pendingSingleTime;
        private bool _pendingSingleConsumed;

        public CardGameController(
            RectTransform canvasRect,
            GameObject panel,
            Font font,
            AudioSource sfxSource,
            Sprite crosshairSprite,
            Sprite circleSprite,
            Sprite ringSprite,
            AudioClip popClip)
        {
            _canvasRect = canvasRect;
            _panel = panel;
            _font = font;
            _sfxSource = sfxSource;
            _crosshairSprite = crosshairSprite;
            _circleSprite = circleSprite;
            _ringSprite = ringSprite;
            _popClip = popClip;

            _comboClip = ProceduralSprites.CreateComboSound();
            _critClip = ProceduralSprites.CreateCritSound();
            _cornerTriangleSprite = ProceduralSprites.CreateCornerTriangleSprite(128);
            _cardFrameSprite = ProceduralSprites.CreateCardFrameSprite(180, 240);

            _elementSprites[(int)ElementType.Fire] = ProceduralSprites.CreateFlameSprite(160);
            _elementSprites[(int)ElementType.Water] = ProceduralSprites.CreateWaterDropSprite(160);
            _elementSprites[(int)ElementType.Thunder] = ProceduralSprites.CreateLightningSprite(160);
            _elementSprites[(int)ElementType.Ice] = ProceduralSprites.CreateSnowflakeSprite(160);
            _elementSprites[(int)ElementType.Grass] = ProceduralSprites.CreateGrassSprite(160);

            BuildPlayfield();
        }

        private void BuildPlayfield()
        {
            var bg = CreateImage("OliveBg", _panel.transform, null, PlayfieldOlive);
            StretchFull(bg.rectTransform);
            bg.raycastTarget = false;

            // Golden-ochre 28px border + chamfered corners matching mockup
            CreateBorderEdge("BorderTop", 0f, 1f, 1f, 1f, new Vector2(0f, -14f), new Vector2(0f, 28f));
            CreateBorderEdge("BorderBottom", 0f, 0f, 1f, 0f, new Vector2(0f, 14f), new Vector2(0f, 28f));
            CreateBorderEdge("BorderLeft", 0f, 0f, 0f, 1f, new Vector2(14f, 0f), new Vector2(28f, 0f));
            CreateBorderEdge("BorderRight", 1f, 0f, 1f, 1f, new Vector2(-14f, 0f), new Vector2(28f, 0f));

            var blTri = CreateImage("CornerBL", _panel.transform, _cornerTriangleSprite, GoldBorderColor);
            blTri.raycastTarget = false;
            blTri.rectTransform.anchorMin = Vector2.zero;
            blTri.rectTransform.anchorMax = Vector2.zero;
            blTri.rectTransform.pivot = Vector2.zero;
            blTri.rectTransform.anchoredPosition = new Vector2(28f, 28f);
            blTri.rectTransform.sizeDelta = new Vector2(110f, 110f);

            var trTri = CreateImage("CornerTR", _panel.transform, _cornerTriangleSprite, GoldBorderColor);
            trTri.raycastTarget = false;
            trTri.rectTransform.anchorMin = Vector2.one;
            trTri.rectTransform.anchorMax = Vector2.one;
            trTri.rectTransform.pivot = Vector2.zero;
            trTri.rectTransform.anchoredPosition = new Vector2(-28f, -28f);
            trTri.rectTransform.sizeDelta = new Vector2(110f, 110f);
            trTri.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);

            // Snowman Boss
            var bossGo = new GameObject("SnowmanBoss");
            bossGo.transform.SetParent(_panel.transform, false);
            _bossRoot = bossGo.AddComponent<RectTransform>();
            _bossRoot.anchoredPosition = BossCenter;
            _bossRoot.sizeDelta = Vector2.zero;

            var bodyImg = CreateImage("BossBody", _bossRoot, _circleSprite, BossBodyGray);
            bodyImg.raycastTarget = false;
            bodyImg.rectTransform.anchoredPosition = new Vector2(0f, -52f);
            bodyImg.rectTransform.sizeDelta = new Vector2(190f, 190f);

            var headImg = CreateImage("BossHead", _bossRoot, _circleSprite, BossBodyGray);
            headImg.raycastTarget = false;
            headImg.rectTransform.anchoredPosition = new Vector2(0f, 70f);
            headImg.rectTransform.sizeDelta = new Vector2(136f, 136f);

            var hatImg = CreateImage("BossHat", _bossRoot, null, BossHatRed);
            hatImg.raycastTarget = false;
            hatImg.rectTransform.anchoredPosition = new Vector2(0f, 146f);
            hatImg.rectTransform.sizeDelta = new Vector2(54f, 54f);

            // Layers
            _cardsLayer = CreateLayer("CardsLayer", _panel.transform);
            _effectsLayer = CreateLayer("EffectsLayer", _panel.transform);

            _screenFlashImage = CreateImage("ScreenFlash", _panel.transform, null, new Color(1f, 0.96f, 0.72f, 0f));
            StretchFull(_screenFlashImage.rectTransform);
            _screenFlashImage.raycastTarget = false;

            // Tether lines & crosshairs
            var blueLineImg = CreateImage("BlueTether", _panel.transform, null, BlueMouseColor);
            blueLineImg.raycastTarget = false;
            _blueLine = blueLineImg.rectTransform;
            _blueLine.pivot = new Vector2(0f, 0.5f);

            var redLineImg = CreateImage("RedTether", _panel.transform, null, RedMouseColor);
            redLineImg.raycastTarget = false;
            _redLine = redLineImg.rectTransform;
            _redLine.pivot = new Vector2(0f, 0.5f);

            var blueCrossImg = CreateImage("BlueCrosshair", _panel.transform, _crosshairSprite, BlueMouseColor);
            blueCrossImg.raycastTarget = false;
            _blueCrosshair = blueCrossImg.rectTransform;
            _blueCrosshair.sizeDelta = new Vector2(64f, 64f);

            var redCrossImg = CreateImage("RedCrosshair", _panel.transform, _crosshairSprite, RedMouseColor);
            redCrossImg.raycastTarget = false;
            _redCrosshair = redCrossImg.rectTransform;
            _redCrosshair.sizeDelta = new Vector2(64f, 64f);

            // HUD
            _totalDamageText = CreateText(
                "TotalDamageHud",
                _panel.transform,
                "TOTAL DAMAGE: 0",
                new Vector2(-620f, 468f),
                new Vector2(520f, 50f),
                28,
                new Color(1f, 0.94f, 0.72f, 0.92f),
                FontStyle.Bold,
                TextAnchor.MiddleLeft
            );

            CreateText(
                "CardHint",
                _panel.transform,
                "両手でカードをつかんで雪だるまへ投げよう！  同時投げでコンボ倍率UP（1.0s NICE / 0.5s GREAT / 0.2s SPECIAL / 0.1s JUST!!） | Escで戻る",
                new Vector2(0f, -488f),
                new Vector2(1600f, 40f),
                20,
                new Color(1f, 0.95f, 0.8f, 0.7f),
                FontStyle.Normal,
                TextAnchor.MiddleCenter
            );
        }

        private void CreateBorderEdge(string name, float axMin, float ayMin, float axMax, float ayMax, Vector2 pos, Vector2 size)
        {
            var img = CreateImage(name, _panel.transform, null, GoldBorderColor);
            img.raycastTarget = false;
            var r = img.rectTransform;
            r.anchorMin = new Vector2(axMin, ayMin);
            r.anchorMax = new Vector2(axMax, ayMax);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        public void StartGame()
        {
            CleanupAll();

            _totalDamage = 0;
            _totalDamageText.text = "TOTAL DAMAGE: 0";
            _hasPendingSingle = false;
            _pendingSingleConsumed = false;
            _bossShakeTimer = 0f;
            _bossRoot.anchoredPosition = BossCenter;
            _bossRoot.localScale = Vector3.one;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            _bluePos = new Vector2(-340f, -40f);
            _redPos = new Vector2(340f, -40f);
            _blueVel = Vector2.zero;
            _redVel = Vector2.zero;
            _prevLeftDown = false;
            _prevRightDown = false;
            _leftLockGrabUntilRelease = false;
            _rightLockGrabUntilRelease = false;
            _screenFlashAlpha = 0f;
            if (_screenFlashImage != null)
            {
                _screenFlashImage.color = new Color(1f, 0.96f, 0.72f, 0f);
            }
            _bluePulse = 0f;
            _redPulse = 0f;
            _heldLeftCard = null;
            _heldRightCard = null;
            _isPlaying = true;

            for (int i = 0; i < SlotPositions.Length; i++)
            {
                SpawnCardForSlot(i, immediate: true);
            }

            UpdateCrosshairVisuals();
        }

        public void StopGame()
        {
            _isPlaying = false;
            CleanupAll();
        }

        public void Tick(float leftSensitivity, float rightSensitivity)
        {
            if (!_isPlaying) return;

            float dt = Mathf.Max(0.0001f, Time.deltaTime);
            float halfW = _canvasRect.rect.width * 0.5f - 32f;
            float halfH = _canvasRect.rect.height * 0.5f - 32f;

            // Update Left Hand (Blue)
            if (MultiMouseInput.TryGetLeftState(out var leftState))
            {
                Vector2 prev = _bluePos;
                _bluePos.x = Mathf.Clamp(_bluePos.x + leftState.DeltaX * leftSensitivity, -halfW, halfW);
                _bluePos.y = Mathf.Clamp(_bluePos.y - leftState.DeltaY * leftSensitivity, -halfH, halfH);
                Vector2 instantVel = (_bluePos - prev) / dt;
                _blueVel = Vector2.Lerp(_blueVel, instantVel, Mathf.Min(1f, dt * 18f));

                bool down = leftState.LeftDown || leftState.RightDown;
                if (!down)
                {
                    _leftLockGrabUntilRelease = false;
                }
                if (down && !_prevLeftDown && !_leftLockGrabUntilRelease)
                {
                    _bluePulse = 1f;
                    TryGrabCard(0, _bluePos);
                }
                else if (down && _heldLeftCard == null && !_leftLockGrabUntilRelease)
                {
                    // Allow grabbing if user started holding slightly before moving over card
                    TryGrabCard(0, _bluePos);
                }
                else if (!down && _heldLeftCard != null)
                {
                    ReleaseHeldCard(0, _blueVel);
                }
                _prevLeftDown = down;
            }

            // Update Right Hand (Red)
            if (MultiMouseInput.TryGetRightState(out var rightState))
            {
                Vector2 prev = _redPos;
                _redPos.x = Mathf.Clamp(_redPos.x + rightState.DeltaX * rightSensitivity, -halfW, halfW);
                _redPos.y = Mathf.Clamp(_redPos.y - rightState.DeltaY * rightSensitivity, -halfH, halfH);
                Vector2 instantVel = (_redPos - prev) / dt;
                _redVel = Vector2.Lerp(_redVel, instantVel, Mathf.Min(1f, dt * 18f));

                bool down = rightState.LeftDown || rightState.RightDown;
                if (!down)
                {
                    _rightLockGrabUntilRelease = false;
                }
                if (down && !_prevRightDown && !_rightLockGrabUntilRelease)
                {
                    _redPulse = 1f;
                    TryGrabCard(1, _redPos);
                }
                else if (down && _heldRightCard == null && !_rightLockGrabUntilRelease)
                {
                    TryGrabCard(1, _redPos);
                }
                else if (!down && _heldRightCard != null)
                {
                    ReleaseHeldCard(1, _redVel);
                }
                _prevRightDown = down;
            }

            _bluePulse = Mathf.Max(0f, _bluePulse - dt * 7f);
            _redPulse = Mathf.Max(0f, _redPulse - dt * 7f);
            UpdateCrosshairVisuals();

            // Update held card positions & auto-attack if brought close to Boss (no release needed)
            if (_heldLeftCard != null)
            {
                _heldLeftCard.Rect.anchoredPosition = _bluePos;
                _heldLeftCard.Velocity = _blueVel;
                if ((_bluePos - BossCenter).magnitude <= AutoHitBossRadius)
                {
                    var card = _heldLeftCard;
                    _heldLeftCard = null;
                    _leftLockGrabUntilRelease = true;
                    card.Rect.localScale = Vector3.one;
                    card.FrameImage.color = Color.white;
                    ThrowCard(card, 0);
                }
            }
            if (_heldRightCard != null)
            {
                _heldRightCard.Rect.anchoredPosition = _redPos;
                _heldRightCard.Velocity = _redVel;
                if ((_redPos - BossCenter).magnitude <= AutoHitBossRadius)
                {
                    var card = _heldRightCard;
                    _heldRightCard = null;
                    _rightLockGrabUntilRelease = true;
                    card.Rect.localScale = Vector3.one;
                    card.FrameImage.color = Color.white;
                    ThrowCard(card, 1);
                }
            }

            // Update slot cards & refill timers
            for (int i = 0; i < _slotCards.Length; i++)
            {
                var card = _slotCards[i];
                if (card == null)
                {
                    _slotRefillTimers[i] -= dt;
                    if (_slotRefillTimers[i] <= 0f)
                    {
                        SpawnCardForSlot(i, immediate: false);
                    }
                    continue;
                }

                if (card.State == CardState.SlidingIn || card.State == CardState.Returning)
                {
                    card.AnimElapsed += dt;
                    float t = Mathf.Clamp01(card.AnimElapsed / card.AnimDuration);
                    float ease = 1f - Mathf.Pow(1f - t, 3f);
                    card.Rect.anchoredPosition = Vector2.Lerp(card.StartPos, card.TargetPos, ease);
                    if (t >= 1f)
                    {
                        card.State = CardState.Idle;
                        card.Rect.anchoredPosition = card.TargetPos;
                    }
                }
            }

            // Update flying cards & impacts
            UpdateFlyingCards(dt);
            UpdateBossAnimation(dt);
            UpdateVisualEffects(dt);
        }

        private void TryGrabCard(int hand, Vector2 cursorPos)
        {
            CardInstance best = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < _slotCards.Length; i++)
            {
                var c = _slotCards[i];
                if (c == null || c.HeldByHand != -1 || c.State == CardState.Flying) continue;

                Vector2 diff = cursorPos - c.Rect.anchoredPosition;
                if (Mathf.Abs(diff.x) <= GrabHalfW && Mathf.Abs(diff.y) <= GrabHalfH)
                {
                    float dSq = diff.sqrMagnitude;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        best = c;
                    }
                }
            }

            if (best == null) return;

            best.HeldByHand = hand;
            best.State = CardState.Held;
            best.Rect.SetAsLastSibling();
            best.Rect.localScale = Vector3.one * 1.12f;
            best.FrameImage.color = hand == 0 ? new Color32(170, 235, 255, 255) : new Color32(255, 195, 195, 255);

            if (hand == 0) _heldLeftCard = best;
            else _heldRightCard = best;
        }

        private void ReleaseHeldCard(int hand, Vector2 releaseVel)
        {
            CardInstance card = hand == 0 ? _heldLeftCard : _heldRightCard;
            if (card == null) return;

            if (hand == 0) _heldLeftCard = null;
            else _heldRightCard = null;

            card.HeldByHand = -1;
            card.Rect.localScale = Vector3.one;
            card.FrameImage.color = Color.white;

            Vector2 curPos = card.Rect.anchoredPosition;
            Vector2 toBoss = BossCenter - curPos;
            float distToBoss = toBoss.magnitude;
            float speed = releaseVel.magnitude;
            bool flickedTowardBoss = speed >= ThrowFlickSpeed && toBoss.sqrMagnitude > 1f && Vector2.Dot(releaseVel.normalized, toBoss.normalized) >= 0.30f && curPos.y > -360f;

            if (distToBoss <= ThrowNearBossRadius || flickedTowardBoss)
            {
                ThrowCard(card, hand);
            }
            else
            {
                card.State = CardState.Returning;
                card.StartPos = curPos;
                card.TargetPos = SlotPositions[card.SlotIndex];
                card.AnimElapsed = 0f;
                card.AnimDuration = 0.20f;
            }
        }

        private void ThrowCard(CardInstance card, int hand)
        {
            // Detach from slot and schedule quick edge refill
            _slotCards[card.SlotIndex] = null;
            _slotRefillTimers[card.SlotIndex] = 0.30f;

            float now = Time.time;
            card.HeldByHand = hand;
            card.State = CardState.Flying;
            card.StartPos = card.Rect.anchoredPosition;
            card.TargetPos = BossCenter;
            card.AnimElapsed = 0f;
            card.AnimDuration = FlightDuration;
            card.ThrowTime = now;
            card.ComboPaired = false;
            card.ComboWaitMerge = false;

            // Check if opposite hand has an unpaired flying card
            CardInstance flyingPartner = null;
            for (int i = 0; i < _flyingCards.Count; i++)
            {
                var f = _flyingCards[i];
                if (!f.ComboPaired && f.HeldByHand != hand)
                {
                    flyingPartner = f;
                    break;
                }
            }

            if (flyingPartner != null)
            {
                float dt = Mathf.Abs(now - flyingPartner.ThrowTime);
                if (dt <= 1.0f)
                {
                    flyingPartner.ComboPaired = true;
                    flyingPartner.ComboWaitMerge = true;

                    card.ComboPaired = true;
                    card.ComboWaitMerge = false;
                    card.ComboPartnerElement = flyingPartner.Element;
                    card.ComboTimeDelta = dt;
                    _hasPendingSingle = false;
                }
            }
            else if (_hasPendingSingle && !_pendingSingleConsumed && _pendingSingleHand != hand && (now - _pendingSingleTime) <= 1.0f)
            {
                // Opposite hand threw a lone card that just hit within 1.0s: upgrade into combo!
                _pendingSingleConsumed = true;
                card.ComboPaired = true;
                card.ComboWaitMerge = false;
                card.ComboPartnerElement = _pendingSingleElement;
                card.ComboTimeDelta = now - _pendingSingleTime;
            }

            _flyingCards.Add(card);
        }

        private void UpdateFlyingCards(float dt)
        {
            for (int i = _flyingCards.Count - 1; i >= 0; i--)
            {
                var card = _flyingCards[i];
                card.AnimElapsed += dt;
                float t = Mathf.Clamp01(card.AnimElapsed / card.AnimDuration);
                float ease = t * t * (3f - 2f * t);

                card.Rect.anchoredPosition = Vector2.Lerp(card.StartPos, card.TargetPos, ease);
                card.Rect.localScale = Vector3.one * Mathf.Lerp(1.05f, 0.55f, t);

                if (t < 1f) continue;

                _flyingCards.RemoveAt(i);
                UnityEngine.Object.Destroy(card.Rect.gameObject);

                if (card.ComboWaitMerge)
                {
                    // First card merges into the second card's combo resolution
                    continue;
                }

                if (card.ComboPaired)
                {
                    ResolveComboHit(card.ComboPartnerElement, card.Element, card.ComboTimeDelta);
                }
                else
                {
                    ResolveSingleHit(card.HeldByHand, card.Element, card.ThrowTime);
                }
            }
        }

        private void ResolveSingleHit(int hand, ElementType elem, float throwTime)
        {
            const int dmg = 100;
            AddTotalDamage(dmg);

            Color col = GetElementColor(elem);
            SpawnDamageText(BossCenter + new Vector2(UnityEngine.Random.Range(-24f, 24f), 0f), dmg.ToString(), col, 58, 0.78f, 55f, 0.85f);
            SpawnSingleElementVfx(elem, col);
            TriggerBossHit(8f);

            if (_popClip != null)
            {
                _sfxSource.pitch = UnityEngine.Random.Range(0.95f, 1.10f);
                _sfxSource.PlayOneShot(_popClip);
            }

            _hasPendingSingle = true;
            _pendingSingleHand = hand;
            _pendingSingleElement = elem;
            _pendingSingleTime = throwTime;
            _pendingSingleConsumed = false;
        }

        private void ResolveComboHit(ElementType elemA, ElementType elemB, float dt)
        {
            GetTimingTier(dt, out string rankLabel, out Color rankColor, out float mult);
            bool isJust = dt <= 0.1f;

            // Timing callout right above boss
            SpawnDamageText(
                BossCenter + new Vector2(0f, isJust ? 190f : 175f),
                rankLabel,
                rankColor,
                isJust ? 68 : 46,
                0.98f,
                isJust ? 48f : 34f,
                isJust ? 1.15f : 0.95f,
                isJust ? 1.75f : 1.25f
            );

            if (elemA == elemB)
            {
                // Same element: 300 * timing multiplier
                int dmg = Mathf.RoundToInt(300f * mult);
                // If elemA already landed as a solo 100-dmg hit earlier, add the upgrade difference cleanly
                int addDmg = _pendingSingleConsumed ? Mathf.Max(0, dmg - 100) : dmg;
                AddTotalDamage(addDmg);

                Color col = GetElementColor(elemA);
                SpawnDamageText(BossCenter, dmg.ToString(), col, isJust ? 98 : 80, 0.82f, isJust ? 80f : 65f, isJust ? 1.25f : 1.05f, isJust ? 1.55f : 1.25f);
                SpawnMegaSameElementVfx(elemA, col);
                TriggerBossHit(isJust ? 34f : 22f);
                if (isJust) SpawnJustComboExtraVfx(col, col);
            }
            else
            {
                // Different elements: 150 * timing multiplier each, stacked vertically in each element's color
                int dmgA = Mathf.RoundToInt(150f * mult);
                int dmgB = Mathf.RoundToInt(150f * mult);
                int addDmg = _pendingSingleConsumed ? Mathf.Max(0, dmgA + dmgB - 100) : (dmgA + dmgB);
                AddTotalDamage(addDmg);

                Color colA = GetElementColor(elemA);
                Color colB = GetElementColor(elemB);
                int dmgSize = isJust ? 76 : 62;
                SpawnDamageText(BossCenter + new Vector2(0f, 48f), dmgA.ToString(), colA, dmgSize, 0.80f, 56f, isJust ? 1.20f : 1.0f, isJust ? 1.50f : 1.25f);
                SpawnDamageText(BossCenter + new Vector2(0f, -42f), dmgB.ToString(), colB, dmgSize, 0.80f, 56f, isJust ? 1.20f : 1.0f, isJust ? 1.50f : 1.25f);
                SpawnDualDifferentElementVfx(elemA, colA, elemB, colB);
                TriggerBossHit(isJust ? 32f : 18f);
                if (isJust) SpawnJustComboExtraVfx(colA, colB);
            }

            _pendingSingleConsumed = false;

            if (_comboClip != null)
            {
                _sfxSource.pitch = isJust ? 1.18f : (mult >= 1.5f ? 1.10f : 1.0f);
                _sfxSource.PlayOneShot(_comboClip);
            }
            if (isJust && _critClip != null)
            {
                _sfxSource.pitch = 1.0f;
                _sfxSource.PlayOneShot(_critClip);
            }
        }

        private void SpawnJustComboExtraVfx(Color colA, Color colB)
        {
            _screenFlashAlpha = 0.42f;
            SpawnRingBurst(BossCenter, JustYellow, 340f, 0.45f, 2.8f, 0.50f);
            SpawnRingBurst(BossCenter, Color.white, 240f, 0.40f, 2.4f, 0.36f);
            SpawnParticles(BossCenter, JustYellow, 14, 480f, 0.55f);
            SpawnParticles(BossCenter, colA, 6, 420f, 0.50f);
            SpawnParticles(BossCenter, colB, 6, 420f, 0.50f);
        }

        private static void GetTimingTier(float dt, out string label, out Color color, out float mult)
        {
            if (dt <= 0.1f)
            {
                label = "JUST!!";
                color = JustYellow;
                mult = 2.0f;
            }
            else if (dt <= 0.2f)
            {
                label = "SPECIAL";
                color = SpecialPink;
                mult = 1.5f;
            }
            else if (dt <= 0.5f)
            {
                label = "GREAT";
                color = GreatBlue;
                mult = 1.3f;
            }
            else
            {
                label = "NICE";
                color = NiceGreen;
                mult = 1.1f;
            }
        }

        private void AddTotalDamage(int amount)
        {
            _totalDamage += amount;
            _totalDamageText.text = $"TOTAL DAMAGE: {_totalDamage:N0}";
        }

        private void TriggerBossHit(float strength)
        {
            _bossShakeTimer = 0.22f;
            _bossShakeStrength = Mathf.Max(_bossShakeStrength, strength);
        }

        private void UpdateBossAnimation(float dt)
        {
            if (_bossShakeTimer > 0f)
            {
                _bossShakeTimer -= dt;
                float t = Mathf.Clamp01(_bossShakeTimer / 0.22f);
                Vector2 jitter = UnityEngine.Random.insideUnitCircle * (_bossShakeStrength * t);
                _bossRoot.anchoredPosition = BossCenter + jitter;
                float squash = 1f + 0.10f * t;
                _bossRoot.localScale = new Vector3(squash, 1f / squash, 1f);
            }
            else
            {
                _bossShakeStrength = 0f;
                _bossRoot.anchoredPosition = BossCenter;
                _bossRoot.localScale = Vector3.one;
            }
        }

        private void SpawnSingleElementVfx(ElementType elem, Color col)
        {
            SpawnRingBurst(BossCenter, col, 160f, 0.7f, 1.8f, 0.32f);
            SpawnIconBurst(BossCenter, elem, col, 120f, 0.55f, 1.25f, 0.28f);
            SpawnParticles(BossCenter, col, 6, 220f, 0.35f);
        }

        private void SpawnMegaSameElementVfx(ElementType elem, Color col)
        {
            // Powerful amplified single-element blast
            SpawnRingBurst(BossCenter, col, 230f, 0.5f, 2.5f, 0.42f);
            SpawnRingBurst(BossCenter, Color.white, 175f, 0.4f, 2.0f, 0.30f);
            SpawnIconBurst(BossCenter, elem, col, 200f, 0.65f, 1.65f, 0.40f);
            SpawnParticles(BossCenter, col, 14, 380f, 0.48f);
        }

        private void SpawnDualDifferentElementVfx(ElementType elemA, Color colA, ElementType elemB, Color colB)
        {
            // Layered simultaneous dual-element attack
            SpawnRingBurst(BossCenter + new Vector2(-24f, 0f), colA, 200f, 0.55f, 2.2f, 0.38f);
            SpawnRingBurst(BossCenter + new Vector2(24f, 0f), colB, 200f, 0.55f, 2.2f, 0.38f);
            SpawnIconBurst(BossCenter + new Vector2(-42f, 26f), elemA, colA, 150f, 0.65f, 1.45f, 0.36f);
            SpawnIconBurst(BossCenter + new Vector2(42f, -26f), elemB, colB, 150f, 0.65f, 1.45f, 0.36f);
            SpawnParticles(BossCenter, colA, 7, 320f, 0.44f);
            SpawnParticles(BossCenter, colB, 7, 320f, 0.44f);
        }

        private void SpawnRingBurst(Vector2 pos, Color col, float size, float startScale, float endScale, float dur)
        {
            var img = CreateImage("RingFx", _effectsLayer, _ringSprite, col);
            img.raycastTarget = false;
            img.rectTransform.anchoredPosition = pos;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.rectTransform.localScale = Vector3.one * startScale;

            _burstEffects.Add(new BurstFx
            {
                Rect = img.rectTransform,
                Image = img,
                Velocity = Vector2.zero,
                Elapsed = 0f,
                Duration = dur,
                StartScale = startScale,
                EndScale = endScale,
                BaseColor = col
            });
        }

        private void SpawnIconBurst(Vector2 pos, ElementType elem, Color col, float size, float startScale, float endScale, float dur)
        {
            Color tint = elem == ElementType.Fire ? Color.white : col;
            var img = CreateImage("ElemFx", _effectsLayer, _elementSprites[(int)elem], tint);
            img.raycastTarget = false;
            img.rectTransform.anchoredPosition = pos;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.rectTransform.localScale = Vector3.one * startScale;

            _burstEffects.Add(new BurstFx
            {
                Rect = img.rectTransform,
                Image = img,
                Velocity = Vector2.zero,
                Elapsed = 0f,
                Duration = dur,
                StartScale = startScale,
                EndScale = endScale,
                BaseColor = tint
            });
        }

        private void SpawnParticles(Vector2 pos, Color col, int count, float speed, float dur)
        {
            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.25f, 0.25f);
                float spd = speed * UnityEngine.Random.Range(0.7f, 1.2f);
                var img = CreateImage("SparkFx", _effectsLayer, _circleSprite, col);
                img.raycastTarget = false;
                img.rectTransform.anchoredPosition = pos;
                img.rectTransform.sizeDelta = new Vector2(28f, 28f);

                _burstEffects.Add(new BurstFx
                {
                    Rect = img.rectTransform,
                    Image = img,
                    Velocity = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * spd,
                    Elapsed = 0f,
                    Duration = dur,
                    StartScale = 1.0f,
                    EndScale = 0.15f,
                    BaseColor = col
                });
            }
        }

        private void SpawnDamageText(Vector2 pos, string label, Color color, int fontSize, float baseAlpha, float riseY, float dur, float startScale = 1.25f)
        {
            Color c = new Color(color.r, color.g, color.b, baseAlpha);
            var txt = CreateText("DmgText", _effectsLayer, label, pos, new Vector2(540f, 130f), fontSize, c, FontStyle.Bold, TextAnchor.MiddleCenter);
            _textEffects.Add(new FloatingTextFx
            {
                Rect = txt.rectTransform,
                Text = txt,
                StartPos = pos,
                RiseY = riseY,
                Elapsed = 0f,
                Duration = dur,
                BaseAlpha = baseAlpha,
                StartScale = startScale
            });
        }

        private void UpdateVisualEffects(float dt)
        {
            if (_screenFlashAlpha > 0f && _screenFlashImage != null)
            {
                _screenFlashAlpha = Mathf.Max(0f, _screenFlashAlpha - dt * 1.45f);
                _screenFlashImage.color = new Color(1f, 0.95f, 0.65f, _screenFlashAlpha);
            }
            for (int i = _textEffects.Count - 1; i >= 0; i--)
            {
                var fx = _textEffects[i];
                fx.Elapsed += dt;
                float t = Mathf.Clamp01(fx.Elapsed / fx.Duration);
                if (t >= 1f)
                {
                    UnityEngine.Object.Destroy(fx.Rect.gameObject);
                    _textEffects.RemoveAt(i);
                    continue;
                }
                fx.Rect.anchoredPosition = fx.StartPos + new Vector2(0f, t * fx.RiseY);
                float pop = t < 0.15f ? Mathf.Lerp(fx.StartScale, 1f, t / 0.15f) : 1f;
                fx.Rect.localScale = Vector3.one * pop;
                var c = fx.Text.color;
                c.a = fx.BaseAlpha * (1f - t * t);
                fx.Text.color = c;
            }

            for (int i = _burstEffects.Count - 1; i >= 0; i--)
            {
                var fx = _burstEffects[i];
                fx.Elapsed += dt;
                float t = Mathf.Clamp01(fx.Elapsed / fx.Duration);
                if (t >= 1f)
                {
                    UnityEngine.Object.Destroy(fx.Rect.gameObject);
                    _burstEffects.RemoveAt(i);
                    continue;
                }
                fx.Rect.anchoredPosition += fx.Velocity * dt;
                float ease = 1f - (1f - t) * (1f - t);
                fx.Rect.localScale = Vector3.one * Mathf.Lerp(fx.StartScale, fx.EndScale, ease);
                var c = fx.BaseColor;
                c.a *= (1f - t);
                fx.Image.color = c;
            }
        }

        private void SpawnCardForSlot(int slotIndex, bool immediate)
        {
            ElementType elem = (ElementType)UnityEngine.Random.Range(0, 5);
            Vector2 targetPos = SlotPositions[slotIndex];
            Vector2 startPos = immediate ? targetPos : GetEdgeSpawnPos(targetPos);

            var go = new GameObject($"Card_{slotIndex}_{elem}");
            go.transform.SetParent(_cardsLayer, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchoredPosition = startPos;
            rect.sizeDelta = new Vector2(CardWidth, CardHeight);

            var frameImg = go.AddComponent<Image>();
            frameImg.sprite = _cardFrameSprite;
            frameImg.raycastTarget = false;

            Color iconTint = elem == ElementType.Fire ? Color.white : GetElementColor(elem);
            var iconImg = CreateImage("Icon", go.transform, _elementSprites[(int)elem], iconTint);
            iconImg.raycastTarget = false;
            iconImg.rectTransform.sizeDelta = new Vector2(CardWidth * 0.72f, CardWidth * 0.72f);

            var card = new CardInstance
            {
                SlotIndex = slotIndex,
                Element = elem,
                State = immediate ? CardState.Idle : CardState.SlidingIn,
                HeldByHand = -1,
                Rect = rect,
                FrameImage = frameImg,
                IconImage = iconImg,
                StartPos = startPos,
                TargetPos = targetPos,
                AnimElapsed = 0f,
                AnimDuration = 0.36f
            };

            _slotCards[slotIndex] = card;
        }

        private static Vector2 GetEdgeSpawnPos(Vector2 targetPos)
        {
            if (targetPos.x < -140f) return new Vector2(-1150f, targetPos.y);
            if (targetPos.x > 140f) return new Vector2(1150f, targetPos.y);
            return new Vector2(targetPos.x, -720f);
        }

        private static Color GetElementColor(ElementType elem)
        {
            switch (elem)
            {
                case ElementType.Fire: return FireColor;
                case ElementType.Water: return WaterColor;
                case ElementType.Thunder: return ThunderColor;
                case ElementType.Ice: return IceColor;
                case ElementType.Grass: return GrassColor;
                default: return Color.white;
            }
        }

        private void UpdateCrosshairVisuals()
        {
            _blueCrosshair.anchoredPosition = _bluePos;
            _redCrosshair.anchoredPosition = _redPos;

            _blueCrosshair.localScale = Vector3.one * (1f + _bluePulse * 0.28f);
            _redCrosshair.localScale = Vector3.one * (1f + _redPulse * 0.28f);

            float w = _canvasRect.rect.width;
            float h = _canvasRect.rect.height;

            UpdateLine(_blueLine, new Vector2(-w * 0.22f, -h * 0.5f), _bluePos, 3f);
            UpdateLine(_redLine, new Vector2(w * 0.22f, -h * 0.5f), _redPos, 3f);
        }

        private void CleanupAll()
        {
            _heldLeftCard = null;
            _heldRightCard = null;

            for (int i = 0; i < _slotCards.Length; i++)
            {
                if (_slotCards[i] != null && _slotCards[i].Rect != null)
                {
                    UnityEngine.Object.Destroy(_slotCards[i].Rect.gameObject);
                }
                _slotCards[i] = null;
                _slotRefillTimers[i] = 0f;
            }

            for (int i = 0; i < _flyingCards.Count; i++)
            {
                if (_flyingCards[i].Rect != null) UnityEngine.Object.Destroy(_flyingCards[i].Rect.gameObject);
            }
            _flyingCards.Clear();

            for (int i = 0; i < _textEffects.Count; i++)
            {
                if (_textEffects[i].Rect != null) UnityEngine.Object.Destroy(_textEffects[i].Rect.gameObject);
            }
            _textEffects.Clear();

            for (int i = 0; i < _burstEffects.Count; i++)
            {
                if (_burstEffects[i].Rect != null) UnityEngine.Object.Destroy(_burstEffects[i].Rect.gameObject);
            }
            _burstEffects.Clear();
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
