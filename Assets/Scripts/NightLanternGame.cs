using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class NightLanternGame : MonoBehaviour
{
    private enum PlayState
    {
        Menu,
        Playing,
        GameOver
    }

    private const string BestScoreKey = "night_lantern_best_v1";
    private const string SoundKey = "night_lantern_sound_v1";

    private static NightLanternGame instance;

    private readonly List<FallingLanternObject> fallingObjects = new List<FallingLanternObject>();

    private Canvas canvas;
    private RectTransform canvasRect;
    private Image backgroundImage;
    private Image lanternImage;
    private RectTransform lanternRect;
    private Image targetRing;
    private RectTransform targetRingRect;
    private Text scoreText;
    private Text bestText;
    private Text livesText;
    private Text stateText;
    private Text actionButtonText;
    private Text soundButtonText;
    private Text feedbackText;
    private Text toastText;
    private Text finalScoreText;
    private Text finalBestText;
    private Button actionButton;
    private Button soundButton;
    private GameObject menuPanel;
    private GameObject gameOverPanel;
    private RectTransform menuCardRect;
    private RectTransform gameOverCardRect;
    private RectTransform hintRect;
    private RectTransform actionRect;
    private RectTransform stateRect;
    private PointerClickRelay tapRelay;

    private Sprite backgroundSprite;
    private Sprite lanternSprite;
    private Sprite fireflySprite;
    private Sprite rainSprite;
    private Sprite buttonSprite;
    private Sprite whiteSprite;
    private Sprite ringSprite;
    private Sprite glowSprite;
    private Font uiFont;

    private AudioSource audioSource;
    private AudioClip flipClip;
    private AudioClip catchClip;
    private AudioClip blockClip;
    private AudioClip missClip;
    private AudioClip endClip;

    private PlayState state = PlayState.Menu;
    private int score;
    private int bestScore;
    private int lives = 3;
    private bool lanternOpen;
    private bool soundEnabled = true;
    private bool lastWasFirefly;
    private int sameTypeStreak;
    private float spawnTimer;
    private float targetY;
    private float spawnY;
    private float lampY;
    private float previousCanvasHeight = -1f;
    private Coroutine feedbackRoutine;
    private Coroutine toastRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureGameExists()
    {
        if (FindObjectOfType<NightLanternGame>() != null)
        {
            return;
        }

        GameObject root = new GameObject("Night Lantern Game");
        root.AddComponent<NightLanternGame>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        Application.targetFrameRate = 60;
        bestScore = PlayerPrefs.GetInt(BestScoreKey, 0);
        soundEnabled = PlayerPrefs.GetInt(SoundKey, 1) == 1;
        uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

        LoadArt();
        CreateAudio();
        CreateEventSystemIfNeeded();
        BuildInterface();
        RefreshHud();
        SetLanternOpen(false);
        ShowMenu();
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    private void Update()
    {
        UpdateResponsiveLayout();

        if (Input.GetKeyDown(KeyCode.Space))
        {
            if (state == PlayState.Playing)
            {
                ToggleLantern();
            }
            else
            {
                StartGame();
            }
        }
        else if (Input.GetKeyDown(KeyCode.Return) && state == PlayState.Menu)
        {
            StartGame();
        }

        if (state != PlayState.Playing)
        {
            return;
        }

        spawnTimer -= Time.deltaTime;
        if (spawnTimer <= 0f)
        {
            SpawnFallingObject();
            int difficultyTier = score / 9;
            spawnTimer = Mathf.Max(0.72f, 1.32f - difficultyTier * 0.105f);
        }
    }

    private void LoadArt()
    {
        backgroundSprite = Resources.Load<Sprite>("Art/night-garden-background");
        lanternSprite = Resources.Load<Sprite>("Art/lantern-character");
        fireflySprite = Resources.Load<Sprite>("Art/firefly");
        rainSprite = Resources.Load<Sprite>("Art/raindrop-hazard");
        buttonSprite = Resources.Load<Sprite>("Art/ui-button");
        whiteSprite = CreateWhiteSprite();
        ringSprite = CreateRingSprite(128, 5);
        glowSprite = CreateGlowSprite(96);
    }

    private void CreateAudio()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 0f;
        audioSource.volume = 0.65f;

        if (FindObjectOfType<AudioListener>() == null)
        {
            gameObject.AddComponent<AudioListener>();
        }

        flipClip = CreateTone("Lantern Flip", 430f, 0.07f);
        catchClip = CreateTone("Firefly Catch", 760f, 0.12f);
        blockClip = CreateTone("Rain Block", 520f, 0.1f);
        missClip = CreateTone("Miss", 205f, 0.17f);
        endClip = CreateTone("Shift End", 155f, 0.28f);
    }

    private AudioClip CreateTone(string clipName, float frequency, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.Max(256, Mathf.RoundToInt(sampleRate * duration));
        float[] samples = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float normalized = i / (float)sampleCount;
            float attack = Mathf.Clamp01(normalized * 28f);
            float envelope = attack * Mathf.Exp(-normalized * 5.5f);
            samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * t) * envelope * 0.28f;
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void PlayClip(AudioClip clip)
    {
        if (soundEnabled && audioSource != null && clip != null)
        {
            audioSource.PlayOneShot(clip);
        }
    }

    private void CreateEventSystemIfNeeded()
    {
        if (EventSystem.current != null)
        {
            return;
        }

        GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        eventSystem.name = "Night Lantern Event System";
    }

    private void BuildInterface()
    {
        GameObject canvasObject = new GameObject(
            "Night Lantern Canvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 0;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(720f, 1280f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        scaler.referencePixelsPerUnit = 100f;
        canvasRect = canvasObject.GetComponent<RectTransform>();

        backgroundImage = CreateImage("Night Garden Background", canvasRect, backgroundSprite, Color.white, true);
        SetStretch(backgroundImage.rectTransform);
        tapRelay = backgroundImage.gameObject.AddComponent<PointerClickRelay>();
        tapRelay.Clicked = ToggleLantern;

        targetRing = CreateImage("Lantern Arrival Ring", canvasRect, ringSprite, new Color(1f, 0.83f, 0.47f, 0.68f), false);
        targetRingRect = targetRing.rectTransform;
        targetRingRect.anchorMin = targetRingRect.anchorMax = new Vector2(0.5f, 0.5f);
        targetRingRect.pivot = new Vector2(0.5f, 0.5f);
        targetRingRect.sizeDelta = new Vector2(170f, 48f);

        lanternImage = CreateImage("Lantern Character", canvasRect, lanternSprite, Color.white, false);
        lanternRect = lanternImage.rectTransform;
        lanternRect.anchorMin = lanternRect.anchorMax = new Vector2(0.5f, 0.5f);
        lanternRect.pivot = new Vector2(0.5f, 0.5f);
        lanternRect.sizeDelta = new Vector2(205f, 205f);
        lanternImage.preserveAspect = true;

        CreateTopUi();
        CreateHud();
        CreateGameplayControls();
        CreateFeedbackUi();
        CreateMenuPanel();
        CreateGameOverPanel();
    }

    private void CreateTopUi()
    {
        CreateText("Shift Eyebrow", canvasRect, "СМЕНА ДО РАССВЕТА", 13, new Color(0.88f, 0.82f, 0.68f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -29f), new Vector2(430f, 26f), true);

        Text title = CreateText("Game Title", canvasRect, "НОЧНОЙ ФОНАРЩИК", 35, new Color(1f, 0.92f, 0.72f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -71f), new Vector2(620f, 60f), true);
        title.fontStyle = FontStyle.Bold;

        soundButton = CreateButton("Sound Toggle", canvasRect, new Vector2(0.5f, 1f), new Vector2(1f, 1f),
            new Vector2(1f, 1f), new Vector2(-38f, -35f), new Vector2(125f, 46f), "", 12, false, ToggleSound);
        soundButtonText = CreateText("Sound Toggle Label", soundButton.transform, "", 12, Color.white, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, false);
        RefreshSoundLabel();
    }

    private void CreateHud()
    {
        scoreText = CreateText("Score", canvasRect, "СЧЁТ\n0", 19, new Color(1f, 0.92f, 0.72f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-210f, -151f), new Vector2(150f, 74f), true);
        bestText = CreateText("Best Score", canvasRect, "РЕКОРД\n0", 19, new Color(0.78f, 0.9f, 1f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -151f), new Vector2(150f, 74f), true);
        livesText = CreateText("Lantern Lives", canvasRect, "ОГОНЬКИ\n● ● ●", 18, new Color(1f, 0.84f, 0.54f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(210f, -151f), new Vector2(170f, 74f), true);
        stateText = CreateText("Lantern State", canvasRect, "ФОНАРЬ ЗАКРЫТ", 14, new Color(0.94f, 0.92f, 0.84f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320f, 36f), true);
        stateRect = stateText.rectTransform;
    }

    private void CreateGameplayControls()
    {
        hintRect = CreateText("Gameplay Hint", canvasRect, "СВЕТЛЯЧОК — ОТКРОЙ  •  ДОЖДЬ — ЗАКРОЙ", 13,
            new Color(0.88f, 0.93f, 1f, 0.9f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 146f), new Vector2(600f, 35f), true).rectTransform;

        actionButton = CreateButton("Lantern Toggle", canvasRect,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 24f), new Vector2(520f, 112f), "", 15, true, ToggleLantern);
        actionRect = actionButton.GetComponent<RectTransform>();
        actionButtonText = CreateText("Lantern Toggle Label", actionButton.transform, "ОТКРЫТЬ ФОНАРЬ", 16,
            new Color(1f, 0.93f, 0.76f), TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);
        actionButtonText.fontStyle = FontStyle.Bold;
        actionButton.gameObject.SetActive(false);
    }

    private void CreateFeedbackUi()
    {
        feedbackText = CreateText("Feedback", canvasRect, "", 19, Color.white, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 45f), new Vector2(560f, 48f), true);
        feedbackText.fontStyle = FontStyle.Bold;
        feedbackText.gameObject.SetActive(false);

        toastText = CreateText("Toast", canvasRect, "", 13, new Color(1f, 0.91f, 0.68f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(400f, 38f), true);
        toastText.gameObject.SetActive(false);
    }

    private void CreateMenuPanel()
    {
        menuPanel = CreateOverlayPanel("Main Menu Panel", new Color(0.025f, 0.05f, 0.12f, 0.72f));
        Image card = CreateImage("Main Menu Card", menuPanel.transform, whiteSprite, new Color(0.055f, 0.095f, 0.19f, 0.97f), false);
        menuCardRect = card.rectTransform;
        SetCentered(menuCardRect, Vector2.zero, new Vector2(590f, 640f));
        Outline outline = card.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 0.81f, 0.45f, 0.34f);
        outline.effectDistance = new Vector2(1f, -1f);
        card.raycastTarget = false;

        CreateText("Menu Spark", card.transform, "✦", 32, new Color(1f, 0.83f, 0.46f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 248f), new Vector2(60f, 46f), true);
        CreateText("Menu Kicker", card.transform, "ТИХАЯ НОЧЬ. ВАЖНАЯ СМЕНА.", 12, new Color(0.91f, 0.81f, 0.6f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 197f), new Vector2(480f, 30f), true);
        CreateText("Menu Headline", card.transform, "Сохрани\nтёплый свет", 48, new Color(1f, 0.93f, 0.75f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 102f), new Vector2(500f, 128f), true);
        CreateText("Menu Instructions", card.transform, "Открой фонарь для светлячка.\nЗакрой его, когда летит капля.", 18, new Color(0.87f, 0.91f, 0.98f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -22f), new Vector2(500f, 76f), true);
        CreateText("Menu Rule", card.transform, "✦  ЛОВИМ        •        ЗАСЛОНЯЕМ  ●", 15, new Color(1f, 0.86f, 0.58f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -112f), new Vector2(500f, 38f), true);

        Button startButton = CreateButton("Start Shift", card.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -204f), new Vector2(500f, 98f), "НАЧАТЬ СМЕНУ", 15, true, StartGame);
        CreateText("Menu Footnote", card.transform, "Касание, мышь или клавиша ПРОБЕЛ", 12, new Color(0.75f, 0.82f, 0.94f, 0.72f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -276f), new Vector2(500f, 30f), true);
        startButton.interactable = true;
    }

    private void CreateGameOverPanel()
    {
        gameOverPanel = CreateOverlayPanel("Game Over Panel", new Color(0.025f, 0.05f, 0.12f, 0.76f));
        Image card = CreateImage("Game Over Card", gameOverPanel.transform, whiteSprite, new Color(0.055f, 0.095f, 0.19f, 0.98f), false);
        gameOverCardRect = card.rectTransform;
        SetCentered(gameOverCardRect, Vector2.zero, new Vector2(590f, 610f));
        Outline outline = card.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.56f, 0.84f, 0.95f, 0.32f);
        outline.effectDistance = new Vector2(1f, -1f);
        card.raycastTarget = false;

        CreateText("End Spark", card.transform, "✦", 30, new Color(0.68f, 0.9f, 0.96f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 232f), new Vector2(60f, 42f), true);
        CreateText("End Kicker", card.transform, "СОЛНЫШКО УЖЕ БЛИЗКО", 12, new Color(0.68f, 0.85f, 0.91f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 184f), new Vector2(480f, 30f), true);
        CreateText("End Title", card.transform, "Смена окончена", 38, new Color(1f, 0.93f, 0.75f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 112f), new Vector2(520f, 68f), true);
        CreateText("End Description", card.transform, "Фонарь отдохнёт —\nа ты можешь попробовать ещё раз.", 16, new Color(0.87f, 0.91f, 0.98f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(500f, 62f), true);
        finalScoreText = CreateText("Final Score", card.transform, "СЧЁТ\n0", 22, new Color(1f, 0.92f, 0.72f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-125f, -62f), new Vector2(170f, 76f), true);
        finalBestText = CreateText("Final Best", card.transform, "РЕКОРД\n0", 22, new Color(0.78f, 0.9f, 1f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(125f, -62f), new Vector2(170f, 76f), true);
        CreateButton("Try Again", card.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -174f), new Vector2(500f, 98f), "ЕЩЁ ОДНУ СМЕНУ", 15, true, StartGame);
        CreateButton("Return to Menu", card.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -250f), new Vector2(260f, 58f), "В ГЛАВНОЕ МЕНЮ", 12, false, ShowMenu);
    }

    private GameObject CreateOverlayPanel(string name, Color color)
    {
        Image panel = CreateImage(name, canvasRect, whiteSprite, color, true);
        SetStretch(panel.rectTransform);
        return panel.gameObject;
    }

    private Image CreateImage(string name, Transform parent, Sprite sprite, Color color, bool raycastTarget)
    {
        GameObject imageObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        imageObject.transform.SetParent(parent, false);
        Image image = imageObject.GetComponent<Image>();
        image.sprite = sprite != null ? sprite : whiteSprite;
        image.color = color;
        image.raycastTarget = raycastTarget;
        image.preserveAspect = false;
        return image;
    }

    private Text CreateText(
        string name,
        Transform parent,
        string content,
        int fontSize,
        Color color,
        TextAnchor alignment,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 position,
        Vector2 size,
        bool bold)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        Text text = textObject.GetComponent<Text>();
        text.text = content;
        text.font = uiFont;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = Mathf.Max(8, fontSize - 4);
        text.resizeTextMaxSize = fontSize;
        text.supportRichText = false;
        text.raycastTarget = false;
        return text;
    }

    private Button CreateButton(
        string name,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 position,
        Vector2 size,
        string label,
        int fontSize,
        bool gold,
        Action onClick)
    {
        GameObject buttonObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        Image image = buttonObject.GetComponent<Image>();
        image.sprite = gold && buttonSprite != null ? buttonSprite : whiteSprite;
        image.color = gold && buttonSprite != null ? Color.white : new Color(0.12f, 0.2f, 0.36f, 0.94f);
        image.raycastTarget = true;

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.95f, 0.82f, 1f);
        colors.pressedColor = new Color(0.84f, 0.91f, 1f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.7f);
        colors.colorMultiplier = 1f;
        button.colors = colors;
        button.onClick.AddListener(() => onClick?.Invoke());

        if (!string.IsNullOrEmpty(label))
        {
            Text labelText = CreateText("Label", buttonObject.transform, label, fontSize,
                new Color(1f, 0.94f, 0.79f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);
            labelText.raycastTarget = false;
        }

        return button;
    }

    private static void SetStretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetCentered(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private void UpdateResponsiveLayout()
    {
        if (canvasRect == null)
        {
            return;
        }

        float height = canvasRect.rect.height;
        float width = canvasRect.rect.width;
        if (height <= 0f || Mathf.Abs(height - previousCanvasHeight) < 1f)
        {
            return;
        }

        previousCanvasHeight = height;
        bool compact = height < 820f;
        spawnY = height * (compact ? 0.19f : 0.24f);
        targetY = -height * (compact ? 0.19f : 0.2f);
        lampY = -height * (compact ? 0.29f : 0.31f);

        if (targetRingRect != null)
        {
            targetRingRect.anchoredPosition = new Vector2(0f, targetY);
            targetRingRect.sizeDelta = compact ? new Vector2(130f, 36f) : new Vector2(170f, 48f);
        }
        if (lanternRect != null)
        {
            lanternRect.anchoredPosition = new Vector2(0f, lampY);
            float lampSize = compact ? Mathf.Clamp(width * 0.3f, 104f, 165f) : Mathf.Clamp(width * 0.32f, 185f, 230f);
            lanternRect.sizeDelta = new Vector2(lampSize, lampSize);
        }
        if (stateRect != null)
        {
            stateRect.anchoredPosition = new Vector2(0f, targetY + (compact ? 72f : 94f));
        }
        if (hintRect != null)
        {
            hintRect.anchoredPosition = new Vector2(0f, compact ? 112f : 146f);
        }
        if (actionRect != null)
        {
            actionRect.sizeDelta = new Vector2(Mathf.Min(520f, width - 52f), compact ? 94f : 112f);
            actionRect.anchoredPosition = new Vector2(0f, compact ? 18f : 24f);
        }

        float cardScale = Mathf.Clamp(Mathf.Min((width - 40f) / 590f, (height - 50f) / 650f), 0.55f, 1f);
        if (menuCardRect != null) menuCardRect.localScale = Vector3.one * cardScale;
        if (gameOverCardRect != null) gameOverCardRect.localScale = Vector3.one * cardScale;
    }

    private void SpawnFallingObject()
    {
        bool firefly = UnityEngine.Random.value < 0.64f;
        if (sameTypeStreak >= 2 && firefly == lastWasFirefly)
        {
            firefly = !lastWasFirefly;
        }

        sameTypeStreak = firefly == lastWasFirefly ? sameTypeStreak + 1 : 1;
        lastWasFirefly = firefly;

        LanternObjectKind kind = firefly ? LanternObjectKind.Firefly : LanternObjectKind.Rain;
        Sprite sprite = firefly ? fireflySprite : rainSprite;
        float distance = Mathf.Max(100f, spawnY - targetY);
        float baseSpeed = Mathf.Max(65f, distance / 2.65f);
        float speed = baseSpeed + Mathf.Min(score, 55) * 1.35f;

        GameObject objectRoot = new GameObject(
            firefly ? "Falling Firefly" : "Falling Raindrop",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(FallingLanternObject));
        FallingLanternObject falling = objectRoot.GetComponent<FallingLanternObject>();
        falling.Initialize(canvasRect, kind, sprite, spawnY, targetY, speed, ResolveObject);
        fallingObjects.Add(falling);
    }

    private void ResolveObject(FallingLanternObject falling)
    {
        if (falling == null || state != PlayState.Playing)
        {
            return;
        }

        falling.MarkResolved();
        fallingObjects.Remove(falling);
        bool objectNeedsOpenLantern = falling.Kind == LanternObjectKind.Firefly;
        bool correct = lanternOpen == objectNeedsOpenLantern;
        PlayPulse(correct ? (objectNeedsOpenLantern ? new Color(1f, 0.78f, 0.31f, 0.75f) : new Color(0.45f, 0.86f, 0.95f, 0.7f)) : new Color(1f, 0.38f, 0.3f, 0.8f));
        Destroy(falling.gameObject);

        if (correct)
        {
            score += 1;
            bool isNewRecord = score > bestScore;
            if (isNewRecord)
            {
                bestScore = score;
                PlayerPrefs.SetInt(BestScoreKey, bestScore);
                PlayerPrefs.Save();
            }

            RefreshHud();
            ShowFeedback(objectNeedsOpenLantern ? "ПОЙМАНО!" : "КАПЛЯ ОТСКОЧИЛА", objectNeedsOpenLantern ? new Color(1f, 0.9f, 0.6f) : new Color(0.62f, 0.93f, 1f));
            PlayClip(objectNeedsOpenLantern ? catchClip : blockClip);
            if (isNewRecord && score > 2)
            {
                ShowToast("НОВЫЙ РЕКОРД!");
            }
        }
        else
        {
            lives -= 1;
            RefreshHud();
            string message = objectNeedsOpenLantern ? "СВЕТЛЯЧОК УЛЕТЕЛ" : "КАПЛЯ ПОГАСИЛА ОГОНЁК";
            ShowFeedback(message, new Color(1f, 0.69f, 0.61f));
            PlayClip(missClip);
            if (lives <= 0)
            {
                EndGame();
            }
        }
    }

    private void StartGame()
    {
        ClearFallingObjects();
        StopFeedbackCoroutines();
        score = 0;
        lives = 3;
        sameTypeStreak = 0;
        lastWasFirefly = false;
        spawnTimer = 0.65f;
        state = PlayState.Playing;
        SetLanternOpen(false);
        if (menuPanel != null) menuPanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (actionButton != null) actionButton.gameObject.SetActive(true);
        if (feedbackText != null) feedbackText.gameObject.SetActive(false);
        if (toastText != null) toastText.gameObject.SetActive(false);
        RefreshHud();
        PlayClip(flipClip);
    }

    private void EndGame()
    {
        if (state != PlayState.Playing)
        {
            return;
        }

        state = PlayState.GameOver;
        ClearFallingObjects();
        if (actionButton != null) actionButton.gameObject.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(true);
        if (finalScoreText != null) finalScoreText.text = "ТВОЙ СЧЁТ\n" + score;
        if (finalBestText != null) finalBestText.text = "РЕКОРД\n" + bestScore;
        PlayClip(endClip);
    }

    private void ShowMenu()
    {
        ClearFallingObjects();
        state = PlayState.Menu;
        if (menuPanel != null) menuPanel.SetActive(true);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (actionButton != null) actionButton.gameObject.SetActive(false);
        RefreshHud();
    }

    private void ToggleLantern()
    {
        if (state != PlayState.Playing)
        {
            return;
        }

        SetLanternOpen(!lanternOpen);
        PlayClip(flipClip);
    }

    private void SetLanternOpen(bool open)
    {
        lanternOpen = open;
        if (stateText != null)
        {
            stateText.text = open ? "ФОНАРЬ ОТКРЫТ" : "ФОНАРЬ ЗАКРЫТ";
            stateText.color = open ? new Color(1f, 0.87f, 0.55f) : new Color(0.82f, 0.91f, 0.98f);
        }
        if (actionButtonText != null)
        {
            actionButtonText.text = open ? "ЗАКРЫТЬ ФОНАРЬ" : "ОТКРЫТЬ ФОНАРЬ";
        }
        if (targetRing != null)
        {
            targetRing.color = open ? new Color(1f, 0.78f, 0.35f, 0.76f) : new Color(0.5f, 0.86f, 0.94f, 0.62f);
        }
        if (lanternImage != null)
        {
            lanternImage.color = open ? Color.white : new Color(0.9f, 0.94f, 1f, 0.92f);
        }
    }

    private void ToggleSound()
    {
        soundEnabled = !soundEnabled;
        PlayerPrefs.SetInt(SoundKey, soundEnabled ? 1 : 0);
        PlayerPrefs.Save();
        RefreshSoundLabel();
        if (soundEnabled)
        {
            PlayClip(flipClip);
        }
    }

    private void RefreshSoundLabel()
    {
        if (soundButtonText != null)
        {
            soundButtonText.text = soundEnabled ? "ЗВУК: ВКЛ" : "ЗВУК: ВЫКЛ";
        }
    }

    private void RefreshHud()
    {
        if (scoreText != null) scoreText.text = "СЧЁТ\n" + score;
        if (bestText != null) bestText.text = "РЕКОРД\n" + bestScore;
        if (livesText != null)
        {
            string icons = string.Empty;
            for (int i = 0; i < 3; i++)
            {
                icons += i < lives ? "●" : "○";
                if (i < 2) icons += " ";
            }
            livesText.text = "ОГОНЬКИ\n" + icons;
        }
        if (finalScoreText != null) finalScoreText.text = "ТВОЙ СЧЁТ\n" + score;
        if (finalBestText != null) finalBestText.text = "РЕКОРД\n" + bestScore;
    }

    private void ShowFeedback(string message, Color color)
    {
        if (feedbackText == null)
        {
            return;
        }

        if (feedbackRoutine != null) StopCoroutine(feedbackRoutine);
        feedbackText.text = message;
        feedbackText.color = color;
        feedbackText.gameObject.SetActive(true);
        feedbackRoutine = StartCoroutine(FadeFeedback());
    }

    private IEnumerator FadeFeedback()
    {
        float duration = 0.62f;
        float elapsed = 0f;
        Color start = feedbackText.color;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float alpha = 1f - Mathf.Clamp01(elapsed / duration);
            feedbackText.color = new Color(start.r, start.g, start.b, alpha);
            yield return null;
        }
        feedbackText.gameObject.SetActive(false);
        feedbackRoutine = null;
    }

    private void ShowToast(string message)
    {
        if (toastText == null)
        {
            return;
        }
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastText.text = message;
        toastText.gameObject.SetActive(true);
        toastRoutine = StartCoroutine(HideToast());
    }

    private IEnumerator HideToast()
    {
        yield return new WaitForSeconds(1.1f);
        if (toastText != null) toastText.gameObject.SetActive(false);
        toastRoutine = null;
    }

    private void StopFeedbackCoroutines()
    {
        if (feedbackRoutine != null) StopCoroutine(feedbackRoutine);
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        feedbackRoutine = null;
        toastRoutine = null;
    }

    private void PlayPulse(Color tint)
    {
        if (canvasRect == null || glowSprite == null)
        {
            return;
        }
        GameObject pulseObject = new GameObject("Lantern Hit Glow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        pulseObject.transform.SetParent(canvasRect, false);
        Image image = pulseObject.GetComponent<Image>();
        image.sprite = glowSprite;
        image.color = tint;
        image.raycastTarget = false;
        RectTransform rect = pulseObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, targetY);
        rect.sizeDelta = new Vector2(150f, 150f);
        StartCoroutine(AnimatePulse(rect, image));
    }

    private IEnumerator AnimatePulse(RectTransform rect, Image image)
    {
        float duration = 0.38f;
        float elapsed = 0f;
        Color start = image.color;
        Vector3 startScale = Vector3.one * 0.65f;
        Vector3 endScale = Vector3.one * 1.45f;
        rect.localScale = startScale;
        while (elapsed < duration && rect != null && image != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            rect.localScale = Vector3.Lerp(startScale, endScale, t);
            image.color = new Color(start.r, start.g, start.b, start.a * (1f - t));
            yield return null;
        }
        if (rect != null) Destroy(rect.gameObject);
    }

    private void ClearFallingObjects()
    {
        for (int i = fallingObjects.Count - 1; i >= 0; i--)
        {
            FallingLanternObject falling = fallingObjects[i];
            if (falling != null) Destroy(falling.gameObject);
        }
        fallingObjects.Clear();
    }

    private static Sprite CreateWhiteSprite()
    {
        Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        texture.name = "Runtime White Sprite Texture";
        texture.hideFlags = HideFlags.HideAndDontSave;
        texture.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
        texture.Apply(false, true);
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, 2f, 2f), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = "Runtime White Sprite";
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    private static Sprite CreateRingSprite(int size, int thickness)
    {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Runtime Arrival Ring Texture";
        texture.hideFlags = HideFlags.HideAndDontSave;
        Color32[] pixels = new Color32[size * size];
        float center = (size - 1) * 0.5f;
        float outer = size * 0.48f;
        float inner = outer - thickness;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                byte alpha = distance <= outer && distance >= inner ? (byte)255 : (byte)0;
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        sprite.name = "Runtime Arrival Ring";
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    private static Sprite CreateGlowSprite(int size)
    {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Runtime Glow Texture";
        texture.hideFlags = HideFlags.HideAndDontSave;
        Color32[] pixels = new Color32[size * size];
        float center = (size - 1) * 0.5f;
        float radius = size * 0.48f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - center) / radius;
                float dy = (y - center) / radius;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(1f - distance);
                alpha = alpha * alpha * 0.68f;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        sprite.name = "Runtime Glow";
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}
