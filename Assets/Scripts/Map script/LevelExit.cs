using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// A zöld kijárat-téglalapra kerül (Box Collider, Is Trigger). Ha a játékos belép, betölti a főmenüt.
// The map is finished: a congratulations screen is shown (time, kills) with buttons for the main menu,
// playing the map again and choosing another map. Without "Show Congratulations" it loads the scene at once, as before.
[RequireComponent(typeof(Collider))]
public class LevelExit : MonoBehaviour
{
    [SerializeField] string sceneName = "MainMenu";   // pontosan egyezzen a scene nevével

    [Header("Congratulations screen")]
    [SerializeField] bool showCongratulations = true;
    [SerializeField] string title = "CONGRATULATIONS!";
    [SerializeField] string subtitle = "Map complete";
    [Tooltip("Scene of the map picker (the character select screen).")]
    [SerializeField] string mapSelectSceneName = "CharacterSelect";
    [Tooltip("Optional: your own panel instead of the generated one. Its buttons can call MainMenu(), PlayAgain(), ChooseMap().")]
    [SerializeField] GameObject customPanel;
    [SerializeField] Color accentColor = new Color(0.25f, 0.75f, 0.95f, 1f);

    bool used;
    int kills;
    GameObject screen;

    void Reset() => GetComponent<Collider>().isTrigger = true;

    void OnEnable() => EnemyAI.Damaged += CountKill;
    void OnDisable() => EnemyAI.Damaged -= CountKill;

    void CountKill(EnemyAI enemy, bool killed)
    {
        if (killed) kills++;
    }

    void OnTriggerEnter(Collider other)
    {
        if (used) return;

        // A játékost a Player tag vagy a CharacterController alapján ismeri fel
        bool isPlayer = other.CompareTag("Player") || other.GetComponentInParent<CharacterController>() != null;
        if (!isPlayer) return;

        used = true;

        // A menüben kell az egér, és ne maradjon megállítva az idő
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (!showCongratulations)
        {
            SceneManager.LoadScene(sceneName);
            return;
        }
        ShowScreen(other.transform.root);
    }

    void ShowScreen(Transform player)
    {
        float time = Time.timeSinceLevelLoad;

        // The game stops behind the screen: no moving, looking around, shooting or pause menu
        foreach (PauseMenu pause in FindObjectsByType<PauseMenu>(FindObjectsSortMode.None)) pause.enabled = false;
        foreach (MonoBehaviour behaviour in player.GetComponentsInChildren<MonoBehaviour>())
            if (behaviour is PlayerMovement || behaviour is MouseLook || behaviour is WeaponHolder) behaviour.enabled = false;
        Time.timeScale = 0f;

        if (customPanel != null)
        {
            customPanel.SetActive(true);
            screen = customPanel;
        }
        else
        {
            screen = BuildScreen(time);
        }
        if (FindFirstObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    void Update()
    {
        // Other scripts must not lock the mouse while the screen is shown
        if (screen == null) return;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void MainMenu() => Load(sceneName);
    public void PlayAgain() => Load(SceneManager.GetActiveScene().name);
    public void ChooseMap() => Load(mapSelectSceneName);

    void Load(string scene)
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(scene);
    }

    GameObject BuildScreen(float time)
    {
        GameObject canvasObject = new GameObject("Congratulations", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        Image dim = NewImage("Background", canvasObject.transform, new Color(0f, 0f, 0f, 0.75f));
        Stretch(dim.rectTransform);

        Image panel = NewImage("Panel", canvasObject.transform, new Color(0.05f, 0.09f, 0.13f, 0.95f));
        Place(panel.rectTransform, Vector2.zero, new Vector2(820f, 560f));

        Image line = NewImage("Line", panel.transform, accentColor);
        Place(line.rectTransform, new Vector2(0f, 120f), new Vector2(640f, 4f));

        NewText("Title", panel.transform, title, 72f, accentColor, FontStyles.Bold, new Vector2(0f, 190f), new Vector2(780f, 100f));
        NewText("Subtitle", panel.transform, subtitle, 34f, Color.white, FontStyles.Normal, new Vector2(0f, 75f), new Vector2(780f, 50f));

        int minutes = Mathf.FloorToInt(time / 60f);
        int seconds = Mathf.FloorToInt(time % 60f);
        string stats = "Time:  " + minutes.ToString("00") + ":" + seconds.ToString("00") + "\nEnemies killed:  " + kills;
        NewText("Stats", panel.transform, stats, 30f, new Color(0.85f, 0.9f, 0.95f), FontStyles.Normal, new Vector2(0f, -15f), new Vector2(780f, 100f));

        NewButton("PlayAgain", panel.transform, "PLAY AGAIN", new Vector2(-250f, -190f), PlayAgain);
        NewButton("ChooseMap", panel.transform, "CHOOSE MAP", new Vector2(0f, -190f), ChooseMap);
        NewButton("MainMenu", panel.transform, "MAIN MENU", new Vector2(250f, -190f), MainMenu);
        return canvasObject;
    }

    static Image NewImage(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.color = color;
        return image;
    }

    static TMP_Text NewText(string name, Transform parent, string text, float size, Color color, FontStyles style, Vector2 position, Vector2 boxSize)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI label = go.GetComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.fontStyle = style;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        Place(label.rectTransform, position, boxSize);
        return label;
    }

    void NewButton(string name, Transform parent, string text, Vector2 position, UnityEngine.Events.UnityAction onClick)
    {
        Image background = NewImage(name, parent, accentColor);
        Place(background.rectTransform, position, new Vector2(220f, 64f));
        Button button = background.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(0.85f, 0.85f, 0.85f);
        colors.pressedColor = new Color(0.65f, 0.65f, 0.65f);
        button.colors = colors;
        button.onClick.AddListener(onClick);
        NewText("Label", background.transform, text, 26f, Color.white, FontStyles.Bold, Vector2.zero, new Vector2(220f, 64f));
    }

    static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}