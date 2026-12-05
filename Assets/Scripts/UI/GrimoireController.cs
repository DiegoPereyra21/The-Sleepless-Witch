using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Unity.Cinemachine;

// Grimorio que se abre con K. Arranca en la portada y cada hoja muestra un ingrediente, una poción o una nota.
// Las hojas salen de los templates de UI/Grimoire; acá solo se llenan con los datos de cada SO.
public class GrimoireController : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private InputActionReference openBookAction;

    [Header("Hojas")]
    [Tooltip("UI/Grimoire/Pages/GrimoireCover.uxml")]
    [SerializeField] private VisualTreeAsset coverTemplate;
    [Tooltip("UI/Grimoire/IngredientTemplate/IngredientTemplates.uxml")]
    [SerializeField] private VisualTreeAsset ingredientTemplates;
    [Tooltip("UI/Grimoire/PotionTemplate/PotionTemplate.uxml")]
    [SerializeField] private VisualTreeAsset potionTemplate;
    [Tooltip("UI/HUD/GrimoireNotes.uxml: cada hijo NotesPage es una hoja")]
    [SerializeField] private VisualTreeAsset notesTemplate;

    [Header("Tamaño")]
    [Tooltip("Ancho con el que se diseñaron los templates en el UI Builder. Cada hoja se arma a ese tamaño y se achica para entrar en la página.")]
    [SerializeField, Min(100f)] private float designPageWidth = 820f;

    [Header("Texto")]
    [SerializeField] private Font textFont;
    [SerializeField] private float textSize = 26f;
    [SerializeField] private Color textColor = new Color32(75, 54, 42, 255);

    [Header("Dibujos de la portada y las recetas")]
    [SerializeField] private Sprite coverImage;
    [SerializeField] private Sprite recipeArrow;
    [SerializeField] private Sprite recipeCauldron;
    [Tooltip("Proceso de los ingredientes molidos")]
    [SerializeField] private Sprite grindIcon;
    [Tooltip("Proceso de los ingredientes cortados")]
    [SerializeField] private Sprite cutIcon;

    [Header("Dibujos de las pestañas (vacío = queda el texto)")]
    [SerializeField] private Sprite startTabImage;
    [SerializeField] private Sprite ingredientsTabImage;
    [SerializeField] private Sprite potionsTabImage;
    [SerializeField] private Sprite notesTabImage;

    [Header("Relleno cuando un SO no tiene dibujo")]
    [SerializeField] private Sprite missingIngredientImage;
    [SerializeField] private Sprite missingCutImage;
    [SerializeField] private Sprite missingHarvestImage;
    [SerializeField] private Sprite missingPotionImage;

    private Button closeButton;

    public static GrimoireController Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.isOpen;

    private UIDocument uiDocument;
    private VisualElement grimoire;
    private VisualElement bookContainer;
    private VisualElement leftContent;
    private VisualElement rightContent;
    private VisualElement cover;
    private Button nextButton;
    private Button previousButton;
    private Button startTab;
    private Button ingredientsTab;
    private Button potionsTab;
    private Button notesTab;

    private readonly List<Func<VisualElement>> pages = new List<Func<VisualElement>>();
    private int ingredientsSpread;
    private int potionsSpread;
    private int notesSpread;
    private const bool showNotes = false;
    private int currentSpread;
    private bool isOpen;
    private readonly Dictionary<PotionData, int> potionPages = new Dictionary<PotionData, int>();

    private float timeScaleBeforeBook = 1f;
    private bool pausedByBook;
    private bool cursorUnlockedByBook;
    private CinemachineInputAxisController lookController;

    // La portada ocupa la primera doble página; después van de a dos hojas.
    private int SpreadCount => 1 + (pages.Count + 1) / 2;

    private void Awake()
    {
        uiDocument = GetComponent<UIDocument>();
    }

    private void OnEnable()
    {
        Instance = this;

        VisualElement root = uiDocument.rootVisualElement;
        grimoire = root.Q<VisualElement>("Grimoire");
        bookContainer = root.Q<VisualElement>("BookContainer");
        leftContent = root.Q<VisualElement>("LeftPageContent");
        rightContent = root.Q<VisualElement>("RightPageContent");
        nextButton = root.Q<Button>("NextPageButton");
        previousButton = root.Q<Button>("PreviousPageButton");
        startTab = root.Q<Button>("StartTab");
        ingredientsTab = root.Q<Button>("IngredientsTab");
        potionsTab = root.Q<Button>("PotionsTab");
        notesTab = root.Q<Button>("NotesTab");
        closeButton = root.Q<Button>("CloseButton");
        if (closeButton != null)
        {
            closeButton.text = GameText.Pick("Cerrar  ·  K / Esc", "Close  ·  K / Esc");
            closeButton.clicked += CloseBook;
        }
        if (notesTab != null)
            notesTab.style.display = DisplayStyle.None;

        nextButton?.RegisterCallback<ClickEvent>(OnNextClicked);
        previousButton?.RegisterCallback<ClickEvent>(OnPreviousClicked);
        startTab?.RegisterCallback<ClickEvent>(OnStartClicked);
        ingredientsTab?.RegisterCallback<ClickEvent>(OnIngredientsClicked);
        potionsTab?.RegisterCallback<ClickEvent>(OnPotionsClicked);
        notesTab?.RegisterCallback<ClickEvent>(OnNotesClicked);

        SetTabImage(startTab, startTabImage);
        SetTabImage(ingredientsTab, ingredientsTabImage);
        SetTabImage(potionsTab, potionsTabImage);
        SetTabImage(notesTab, notesTabImage);

        BuildCover();

        leftContent?.RegisterCallback<GeometryChangedEvent>(OnPageGeometryChanged);
        rightContent?.RegisterCallback<GeometryChangedEvent>(OnPageGeometryChanged);

        if (grimoire != null)
            grimoire.style.display = DisplayStyle.None;

        isOpen = false;

        if (openBookAction != null)
        {
            openBookAction.action.Enable();
            openBookAction.action.performed += OnOpenBookPerformed;
        }
    }

    private void OnDisable()
    {
        if (Instance == this) Instance = null;

        RestoreCursor();
        ResumeGame();

        nextButton?.UnregisterCallback<ClickEvent>(OnNextClicked);
        previousButton?.UnregisterCallback<ClickEvent>(OnPreviousClicked);
        startTab?.UnregisterCallback<ClickEvent>(OnStartClicked);
        ingredientsTab?.UnregisterCallback<ClickEvent>(OnIngredientsClicked);
        potionsTab?.UnregisterCallback<ClickEvent>(OnPotionsClicked);
        notesTab?.UnregisterCallback<ClickEvent>(OnNotesClicked);
        if (closeButton != null) closeButton.clicked -= CloseBook;
        leftContent?.UnregisterCallback<GeometryChangedEvent>(OnPageGeometryChanged);
        rightContent?.UnregisterCallback<GeometryChangedEvent>(OnPageGeometryChanged);

        if (openBookAction != null)
        {
            openBookAction.action.performed -= OnOpenBookPerformed;
            openBookAction.action.Disable();
        }
    }

    private void Update()
    {
        if (!isOpen || Keyboard.current == null) return;

        if (Keyboard.current.rightArrowKey.wasPressedThisFrame || Keyboard.current.dKey.wasPressedThisFrame)
            ShowSpread(currentSpread + 1);
        else if (Keyboard.current.leftArrowKey.wasPressedThisFrame || Keyboard.current.aKey.wasPressedThisFrame)
            ShowSpread(currentSpread - 1);
    }

    private void OnOpenBookPerformed(InputAction.CallbackContext context)
    {
        if (isOpen)
        {
            CloseBook();
            return;
        }

        if (Time.timeScale == 0f) return;

        OpenBook();
    }

    public void OpenBook()
    {
        if (grimoire == null) return;

        BuildPages();
        grimoire.style.display = DisplayStyle.Flex;
        isOpen = true;

        PauseGame();
        UnlockCursor();
        ShowSpread(0);
    }

    // Abre el libro directo en la hoja de una poción; false si esa poción no tiene hoja
    public bool OpenAtPotion(PotionData potion)
    {
        if (grimoire == null || potion == null || isOpen) return false;

        BuildPages();
        if (!potionPages.TryGetValue(potion, out int pageIndex)) return false;

        grimoire.style.display = DisplayStyle.Flex;
        isOpen = true;

        PauseGame();
        UnlockCursor();
        ShowSpread(SpreadOf(pageIndex));
        return true;
    }

    public void CloseBook()
    {
        if (grimoire == null) return;

        grimoire.style.display = DisplayStyle.None;
        isOpen = false;
        leftContent?.Clear();
        rightContent?.Clear();

        ResumeGame();
        RestoreCursor();
    }

    // ---------- Navegación ----------

    private void OnNextClicked(ClickEvent evt) => ShowSpread(currentSpread + 1);
    private void OnPreviousClicked(ClickEvent evt) => ShowSpread(currentSpread - 1);
    private void OnStartClicked(ClickEvent evt) => ShowSpread(0);
    private void OnIngredientsClicked(ClickEvent evt) => ShowSpread(ingredientsSpread);
    private void OnPotionsClicked(ClickEvent evt) => ShowSpread(potionsSpread);
    private void OnNotesClicked(ClickEvent evt) => ShowSpread(notesSpread);

    private void ShowSpread(int spread)
    {
        currentSpread = Mathf.Clamp(spread, 0, SpreadCount - 1);

        leftContent?.Clear();
        rightContent?.Clear();

        bool onCover = currentSpread == 0;
        if (cover != null)
            cover.style.display = onCover ? DisplayStyle.Flex : DisplayStyle.None;

        if (!onCover)
        {
            int left = (currentSpread - 1) * 2;
            AddPage(leftContent, left);
            AddPage(rightContent, left + 1);
        }

        if (previousButton != null)
            previousButton.style.visibility = onCover ? Visibility.Hidden : Visibility.Visible;

        if (nextButton != null)
            nextButton.style.visibility = currentSpread >= SpreadCount - 1 ? Visibility.Hidden : Visibility.Visible;
    }

    private void AddPage(VisualElement container, int index)
    {
        if (container == null || index < 0 || index >= pages.Count || pages[index] == null) return;

        VisualElement page = pages[index]();
        if (page == null) return;

        page.style.position = Position.Absolute;
        page.style.left = 0;
        page.style.top = 0;
        page.style.transformOrigin = new TransformOrigin(0, 0);
        container.Add(page);
        FitPage(container, page);
    }

    // Los templates tienen medidas en px pensadas para una hoja más grande que la del juego:
    // se arman al tamaño de diseño, con la proporción de la página, y se escalan para que entren justo.
    private void FitPage(VisualElement container, VisualElement page)
    {
        Rect area = container.contentRect;
        if (float.IsNaN(area.width) || area.width <= 0f || area.height <= 0f) return;

        float scale = area.width / designPageWidth;
        page.style.width = designPageWidth;
        page.style.height = area.height / scale;
        page.style.scale = new Scale(new Vector2(scale, scale));
    }

    private void OnPageGeometryChanged(GeometryChangedEvent evt)
    {
        VisualElement container = (VisualElement)evt.currentTarget;
        foreach (VisualElement page in container.Children())
            FitPage(container, page);
    }

    // ---------- Armado ----------

    // Se arma al abrir, así toma los ingredientes y pociones que haya en ese momento.
    private void BuildPages()
    {
        pages.Clear();
        potionPages.Clear();
        GameDatabase database = GameDatabase.Instance;

        ingredientsSpread = SpreadOf(pages.Count);
        if (database != null)
        {
            foreach (ItemData item in database.Items)
            {
                if (item == null) continue;
                ItemData captured = item;
                pages.Add(() => BuildIngredientPage(captured));
            }
        }
        PadToSpread();

        potionsSpread = SpreadOf(pages.Count);
        if (database != null)
        {
            foreach (PotionData potion in database.Potions)
            {
                if (potion == null) continue;
                PotionData captured = potion;
                potionPages[captured] = pages.Count;
                pages.Add(() => BuildPotionPage(captured));
            }
        }
        PadToSpread();

        // Las notas están ocultas por ahora: no se arman sus hojas.
        notesSpread = SpreadOf(pages.Count);
        if (showNotes && notesTemplate != null)
        {
            int noteCount = notesTemplate.Instantiate().Query<VisualElement>("NotesPage").ToList().Count;
            for (int i = 0; i < noteCount; i++)
            {
                int captured = i;
                pages.Add(() => BuildNotesPage(captured));
            }
        }
        PadToSpread();
    }

    private static int SpreadOf(int pageIndex) => 1 + pageIndex / 2;

    // Cada sección empieza en una hoja izquierda.
    private void PadToSpread()
    {
        if (pages.Count % 2 == 1)
            pages.Add(null);
    }

    private void BuildCover()
    {
        if (coverTemplate == null || bookContainer == null || cover != null) return;

        cover = coverTemplate.Instantiate();
        cover.style.position = Position.Absolute;
        cover.style.left = 0;
        cover.style.top = 0;
        cover.style.width = Length.Percent(100);
        cover.style.height = Length.Percent(100);

        // Encima de las hojas pero sin tapar los botones
        cover.pickingMode = PickingMode.Ignore;
        cover.Query<VisualElement>().ForEach(e => e.pickingMode = PickingMode.Ignore);

        SetBackground(cover.Q<VisualElement>("CoverImage"), coverImage);

        VisualElement rightPage = bookContainer.Q<VisualElement>("RightPage");
        int index = rightPage != null ? bookContainer.IndexOf(rightPage) + 1 : bookContainer.childCount;
        bookContainer.Insert(index, cover);
    }

    private VisualElement BuildIngredientPage(ItemData item)
    {
        if (ingredientTemplates == null) return null;

        TemplateContainer page = ingredientTemplates.Instantiate();
        string suffix = item.GrimoireTemplate.ToString();

        foreach (string variant in new[] { "A", "B", "C" })
        {
            VisualElement template = page.Q<VisualElement>("IngredientTemplate" + variant);
            if (template == null) continue;

            bool active = variant == suffix;
            template.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
            template.EnableInClassList("active-template", active);
        }

        VisualElement root = page.Q<VisualElement>("IngredientTemplate" + suffix);
        if (root == null) return page;

        SetLabel(root, "IngredientTitle" + suffix, item.DisplayName);
        SetImage(root.Q<Image>("IngredientImage" + suffix), item.GrimoireImage, missingIngredientImage);
        Image harvestImage = root.Q<Image>("HarvestImage" + suffix);
        SetImage(harvestImage, item.HarvestImage, missingHarvestImage);
        // Las fotos son cuadradas y las cajas no: se recortan para llenarlas
        if (harvestImage != null)
            harvestImage.scaleMode = ScaleMode.ScaleAndCrop;
        string harvestText = string.IsNullOrEmpty(item.HarvestNote) ? item.HarvestDescription : item.HarvestNote;
        SetBoxText(root.Q<VisualElement>("HarvestText" + suffix), harvestText);

        switch (item.GrimoireTemplate)
        {
            case GrimoireTemplate.A:
                SetBoxText(root.Q<VisualElement>("IntroductionTextA"), item.Description);
                SetBoxText(root.Q<VisualElement>("DetailTextA"), item.OfeliaNote, true);
                SetImage(root.Q<Image>("DetailImageA"), item.GrimoireCutImage, missingCutImage);
                Label processed = root.Q<Label>("ProcessedDetail");
                if (processed != null)
                {
                    processed.text = item.ProcessedNote;
                    processed.style.whiteSpace = WhiteSpace.Normal;
                }
                break;

            case GrimoireTemplate.B:
                SetBoxText(root.Q<VisualElement>("IntroductionTextB"), item.Description);
                // B no tiene caja propia para la nota de Ofelia: va debajo de la nota de procesado
                VisualElement detailB = root.Q<VisualElement>("DetailTextB");
                SetBoxText(detailB, ProcessedText(item.ProcessedNote));
                AddBoxText(detailB, item.OfeliaNote, true);
                break;

            case GrimoireTemplate.C:
                SetBoxText(root.Q<VisualElement>("DetailTextC"), item.Description);
                SetBoxText(root.Q<VisualElement>("SecondaryDetailTextC"), item.OfeliaNote, true);
                SetImage(root.Q<Image>("SecondaryDetailImageC"), item.GrimoireCutImage, missingCutImage);
                AddProcessedNoteC(root, item.ProcessedNote);
                break;
        }

        return page;
    }

    // El template C no tiene lugar para la nota de procesado: va entre la nota de Ofelia y la recolección.
    private void AddProcessedNoteC(VisualElement root, string text)
    {
        if (string.IsNullOrEmpty(text)) return;

        Label label = CreateText(ProcessedText(text));
        label.style.position = Position.Absolute;
        label.style.left = Length.Percent(6);
        label.style.width = Length.Percent(88);
        label.style.top = 540;
        label.style.height = 56;
        label.style.unityTextAlign = TextAnchor.MiddleLeft;
        root.Add(label);
    }

    private VisualElement BuildPotionPage(PotionData potion)
    {
        if (potionTemplate == null) return null;

        TemplateContainer page = potionTemplate.Instantiate();

        SetLabel(page, "PotionTitle", potion.SpanishName);

        Label subtitle = page.Q<Label>("PotionSubTitle");
        if (subtitle != null)
        {
            subtitle.text = potion.LatinName;
            subtitle.style.visibility = string.IsNullOrEmpty(potion.LatinName) ? Visibility.Hidden : Visibility.Visible;
        }

        SetImage(page.Q<Image>("PotionImage"), potion.Image, missingPotionImage);
        SetBoxText(page.Q<VisualElement>("PotionDescription"), potion.Description);
        SetBoxText(page.Q<VisualElement>("OfeliaNoteText"), potion.OfeliaNote, true);
        SetImage(page.Q<Image>("RecipePotionImage"), recipeCauldron, null);

        BuildRecipe(page, potion);
        return page;
    }

    // Cada ingrediente va en su fila: el dibujo, la cantidad, el sello del proceso (molido o cortado) y una flecha
    // que apunta al caldero. Las filas se apilan y ocupan todo el alto de la receta.
    private void BuildRecipe(VisualElement page, PotionData potion)
    {
        VisualElement list = page.Q<VisualElement>("RecipeIngredients");
        VisualElement content = page.Q<VisualElement>("RecipeContent");
        VisualElement result = page.Q<VisualElement>("RecipeResult");
        VisualElement firstRow = page.Q<VisualElement>("RecipeIngredientRow1");
        if (list == null || firstRow == null) return;

        List<PotionIngredient> ingredients = new List<PotionIngredient>();
        foreach (PotionIngredient ingredient in potion.Ingredients)
        {
            if (ingredient != null && ingredient.Item != null)
                ingredients.Add(ingredient);
        }

        if (ingredients.Count == 0)
        {
            firstRow.style.visibility = Visibility.Hidden;
            return;
        }

        // La receta sube un poco y le quita altura al título para que los dibujos sean más grandes
        VisualElement section = page.Q<VisualElement>("RecipeSection");
        if (section != null)
        {
            section.style.top = Length.Percent(50f);
            section.style.height = Length.Percent(49f);
        }

        // Para darle lugar a la receta, la descripción y las notas ocupan un poco menos
        VisualElement introduction = page.Q<VisualElement>("PotionIntroduction");
        if (introduction != null)
        {
            introduction.style.top = Length.Percent(12f);
            introduction.style.height = Length.Percent(22f);
        }
        VisualElement notes = page.Q<VisualElement>("OfeliaNoteSection");
        if (notes != null)
        {
            notes.style.top = Length.Percent(36f);
            notes.style.height = Length.Percent(13f);
        }
        VisualElement recipeTitle = page.Q<VisualElement>("RecipeTitle");
        if (recipeTitle != null) recipeTitle.style.height = Length.Percent(12f);
        if (content != null) content.style.height = Length.Percent(88f);
        if (result != null) result.style.width = Length.Percent(24f);

        list.Clear();
        list.style.width = Length.Percent(73);
        list.style.height = Length.Percent(100);
        list.style.flexDirection = FlexDirection.Column;
        list.style.justifyContent = Justify.Center;
        list.style.alignItems = Align.Stretch;

        List<RecipeRow> rows = new List<RecipeRow>();
        foreach (PotionIngredient ingredient in ingredients)
        {
            RecipeRow row = FillRecipeRow(ingredient);
            list.Add(row.root);
            rows.Add(row);
        }

        list.RegisterCallback<GeometryChangedEvent>(evt => SizeRecipeRows(list, rows));
    }

    private class RecipeRow
    {
        public VisualElement root;
        public Image icon;
        public Label amount;
        public Image process;
        public Image arrow;
    }

    private RecipeRow FillRecipeRow(PotionIngredient ingredient)
    {
        RecipeRow row = new RecipeRow();

        row.root = new VisualElement();
        row.root.pickingMode = PickingMode.Ignore;
        row.root.style.flexDirection = FlexDirection.Row;
        row.root.style.alignItems = Align.Center;

        Image icon = new Image();
        icon.pickingMode = PickingMode.Ignore;
        icon.AddToClassList("recipe-ingredient-image");
        icon.style.flexShrink = 0;
        SetImage(icon, ingredient.Item.GrimoireImage, missingIngredientImage);
        row.root.Add(icon);
        row.icon = icon;

        Label amount = CreateText(ingredient.Amount > 1 ? "x" + ingredient.Amount : "");
        amount.pickingMode = PickingMode.Ignore;
        amount.style.unityFontStyleAndWeight = FontStyle.Bold;
        amount.style.unityTextAlign = TextAnchor.MiddleLeft;
        amount.style.flexShrink = 0;
        amount.style.marginLeft = 8;
        row.root.Add(amount);
        row.amount = amount;

        // Siempre ocupa su lugar, así las flechas de todas las filas quedan alineadas
        Image process = new Image();
        process.pickingMode = PickingMode.Ignore;
        process.style.flexShrink = 0;
        Sprite processSprite = null;
        if (ingredient.State == ItemState.Processed)
            processSprite = ingredient.Item.IsGrindable ? grindIcon : ingredient.Item.IsCuttable ? cutIcon : null;
        SetImage(process, processSprite, null);
        row.root.Add(process);
        row.process = process;

        Image arrow = new Image();
        arrow.pickingMode = PickingMode.Ignore;
        arrow.style.flexGrow = 1;
        arrow.style.flexShrink = 1;
        arrow.style.marginLeft = 6;
        SetImage(arrow, recipeArrow, null);
        row.root.Add(arrow);
        row.arrow = arrow;

        return row;
    }

    private void SizeRecipeRows(VisualElement list, List<RecipeRow> rows)
    {
        float width = list.resolvedStyle.width;
        float height = list.resolvedStyle.height;
        if (float.IsNaN(width) || float.IsNaN(height) || width <= 0f || height <= 0f) return;

        float rowHeight = Mathf.Min(height / rows.Count, width * 0.3f);
        float size = Mathf.Max(rowHeight - 10f, 40f);
        float amountSize = Mathf.Max(textSize + 6f, size * 0.36f);

        foreach (RecipeRow row in rows)
        {
            row.root.style.height = rowHeight;
            row.icon.style.width = size;
            row.icon.style.height = size;

            row.amount.style.fontSize = amountSize;
            row.amount.style.width = amountSize * 1.6f;

            row.process.style.width = size * 0.8f;
            row.process.style.height = size * 0.8f;

            row.arrow.style.height = size * 0.55f;
        }
    }

    // Se devuelve el template entero (con su estilo) mostrando solo la hoja pedida.
    private VisualElement BuildNotesPage(int index)
    {
        if (notesTemplate == null) return null;

        TemplateContainer page = notesTemplate.Instantiate();
        List<VisualElement> notes = page.Query<VisualElement>("NotesPage").ToList();
        for (int i = 0; i < notes.Count; i++)
            notes[i].style.display = i == index ? DisplayStyle.Flex : DisplayStyle.None;

        return page;
    }

    // ---------- Ayudas ----------

    private static void SetLabel(VisualElement root, string name, string text)
    {
        Label label = root.Q<Label>(name);
        if (label != null)
            label.text = text;
    }

    // Las cajas de texto de los templates vienen vacías: se les pone un Label adentro.
    // Las notas de Ofelia van en cursiva en todas las hojas.
    private void SetBoxText(VisualElement box, string text, bool ofelia = false)
    {
        if (box == null) return;

        box.Clear();
        AddBoxText(box, text, ofelia);
    }

    private void AddBoxText(VisualElement box, string text, bool ofelia)
    {
        if (box == null || string.IsNullOrEmpty(text)) return;

        Label label = CreateText(text);
        if (ofelia)
        {
            label.style.unityFontStyleAndWeight = FontStyle.Italic;
            if (box.childCount > 0)
                label.style.marginTop = 6;
        }
        box.Add(label);
    }

    // La nota de procesado se ve igual que en el template A: "Nota:" y el texto.
    private static string ProcessedText(string text) =>
        string.IsNullOrEmpty(text) ? text : "<b>Nota:</b> " + text;

    private Label CreateText(string text)
    {
        Label label = new Label(text);
        label.pickingMode = PickingMode.Ignore;
        label.style.whiteSpace = WhiteSpace.Normal;
        label.style.fontSize = textSize;
        label.style.color = textColor;
        label.style.unityTextAlign = TextAnchor.UpperLeft;
        if (textFont != null)
            label.style.unityFontDefinition = FontDefinition.FromFont(textFont);
        return label;
    }

    private static void SetImage(Image image, Sprite sprite, Sprite fallback)
    {
        if (image == null) return;

        image.sprite = sprite != null ? sprite : fallback;
        image.scaleMode = ScaleMode.ScaleToFit;
    }

    private static void SetBackground(VisualElement element, Sprite sprite)
    {
        if (element == null || sprite == null) return;

        element.style.backgroundImage = new StyleBackground(sprite);
        element.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
        element.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
    }

    private static void SetTabImage(Button tab, Sprite sprite)
    {
        if (tab == null || sprite == null) return;

        SetBackground(tab, sprite);
        // El dibujo conserva su proporción: se escala por igual y queda separado del borde del libro
        const float fill = 0.86f;
        float aspect = sprite.rect.width / sprite.rect.height;
        tab.RegisterCallback<GeometryChangedEvent>(_ =>
        {
            float box = Mathf.Min(tab.resolvedStyle.width, tab.resolvedStyle.height) * fill;
            if (float.IsNaN(box) || box <= 0f) return;
            float w = aspect >= 1f ? box : box * aspect;
            float h = aspect >= 1f ? box / aspect : box;
            tab.style.backgroundSize = new BackgroundSize(new Length(w, LengthUnit.Pixel), new Length(h, LengthUnit.Pixel));
        });
        tab.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center, new Length(-14f, LengthUnit.Percent));
        tab.text = "";
    }

    // ---------- Pausa y cursor ----------

    private void PauseGame()
    {
        if (pausedByBook) return;

        pausedByBook = true;
        timeScaleBeforeBook = Time.timeScale;
        Time.timeScale = 0f;
    }

    private void ResumeGame()
    {
        if (!pausedByBook) return;

        pausedByBook = false;
        Time.timeScale = timeScaleBeforeBook;
    }

    // Solo con el cursor bloqueado (caminando): libera el mouse y frena el giro de cámara mientras el libro está abierto.
    private void UnlockCursor()
    {
        if (UnityEngine.Cursor.lockState != CursorLockMode.Locked) return;

        cursorUnlockedByBook = true;
        UnityEngine.Cursor.lockState = CursorLockMode.None;
        UnityEngine.Cursor.visible = true;

        if (lookController == null)
            lookController = FindFirstObjectByType<CinemachineInputAxisController>();

        if (lookController != null)
            lookController.enabled = false;
    }

    private void RestoreCursor()
    {
        if (!cursorUnlockedByBook) return;

        cursorUnlockedByBook = false;
        UnityEngine.Cursor.lockState = CursorLockMode.Locked;
        UnityEngine.Cursor.visible = false;

        if (lookController != null)
            lookController.enabled = true;
    }
}
