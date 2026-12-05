using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Créditos del juego: se arman en código para usarlos igual en el menú de inicio y al cerrar los finales
public static class GameCredits
{
    private struct Member
    {
        public string name;
        public string nick;
        public string portrait;
        public string[] rolesEs;
        public string[] rolesEn;
    }

    private static readonly Member[] Team =
    {
        new Member
        {
            name = "Diego Pereyra", nick = "Diego2K", portrait = "diego",
            rolesEs = new[] { "Desarrollo de Software" },
            rolesEn = new[] { "Software Development" }
        },
        new Member
        {
            name = "Eliana Gimenez", nick = "Furia", portrait = "furia",
            rolesEs = new[] { "Producción", "Desarrollo de Software", "Diseño de Juegos", "Diseño de Sonido", "Arte 2D", "UI" },
            rolesEn = new[] { "Production", "Software Development", "Game Design", "Sound Design", "2D Art", "UI" }
        },
        new Member
        {
            name = "Florencia Daniela Roldan", nick = "Key", portrait = "key",
            rolesEs = new[] { "Arte 3D", "Arte 2D" },
            rolesEn = new[] { "3D Art", "2D Art" }
        },
        new Member
        {
            name = "Sebastian Scaff", nick = "TheLubu", portrait = "sebas",
            rolesEs = new[] { "Arte 3D", "Diseño de Juegos", "Narrativa" },
            rolesEn = new[] { "3D Art", "Game Design", "Narrative" }
        },
        new Member
        {
            name = "Laureano Ruggieri Marin", nick = "Cafecito", portrait = "cafecito",
            rolesEs = new[] { "Diseño de Juegos", "Narrativa" },
            rolesEn = new[] { "Game Design", "Narrative" }
        },
        new Member
        {
            name = "Juan Cruz Ciacci", nick = "Cruijs", portrait = "crujis",
            rolesEs = new[] { "Diseño de Sonido" },
            rolesEn = new[] { "Sound Design" }
        }
    };

    private static readonly Color Gold = new Color(0.92f, 0.84f, 0.67f);
    private static readonly Color Soft = new Color(0.85f, 0.8f, 0.92f, 0.85f);
    private static readonly Color Parchment = new Color(0.93f, 0.87f, 0.74f);

    // Fondo de los créditos, el mismo en el menú y en los finales: la imagen del menú, desenfocada y oscurecida
    public static VisualElement BuildBackground()
    {
        VisualElement bg = new VisualElement();
        bg.style.position = Position.Absolute;
        bg.style.left = 0;
        bg.style.right = 0;
        bg.style.top = 0;
        bg.style.bottom = 0;
        bg.pickingMode = PickingMode.Ignore;
        bg.style.backgroundColor = new Color(0.07f, 0.05f, 0.12f, 1f);

        Texture2D tex = CreditsData.Background();
        if (tex != null)
        {
            bg.style.backgroundImage = new StyleBackground(tex);
            FilterFunction blur = new FilterFunction(FilterFunctionType.Blur);
            blur.AddParameter(new FilterParameter(2f));
            bg.style.filter = new List<FilterFunction> { blur };
            bg.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            bg.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            bg.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
        }

        VisualElement shade = new VisualElement();
        shade.style.position = Position.Absolute;
        shade.style.left = 0;
        shade.style.right = 0;
        shade.style.top = 0;
        shade.style.bottom = 0;
        shade.pickingMode = PickingMode.Ignore;
        shade.style.backgroundColor = new Color(0.17f, 0.1f, 0.22f, 0.86f);
        bg.Add(shade);
        return bg;
    }

    // Una sola pantalla con todos los créditos; font es la tipografía del juego, tomada de quien la muestre
    public static VisualElement Build(StyleFontDefinition font)
    {
        VisualElement screen = new VisualElement();
        screen.style.alignItems = Align.Center;
        screen.style.justifyContent = Justify.SpaceEvenly;
        screen.style.width = Length.Percent(100);
        screen.style.flexGrow = 1;

        VisualElement header = new VisualElement();
        header.style.alignItems = Align.Center;
        header.Add(Text("The Sleepless Witch", 80, Gold, font, 6));
        header.Add(Text(GameText.Pick("Equipo Condena Arcana", "Team Condena Arcana") + "  ·  BAGD Level Up Jam 2026", 32, Soft, font, 0));
        screen.Add(header);

        // Seis integrantes, tres por fila
        VisualElement grid = new VisualElement();
        grid.style.flexDirection = FlexDirection.Row;
        grid.style.flexWrap = Wrap.Wrap;
        grid.style.justifyContent = Justify.Center;
        grid.style.width = 1760;
        foreach (Member m in Team)
            grid.Add(MemberCell(m, font));
        screen.Add(grid);

        VisualElement footer = new VisualElement();
        footer.style.flexDirection = FlexDirection.Row;
        footer.style.justifyContent = Justify.Center;
        footer.style.alignItems = Align.FlexStart;
        footer.style.width = 1760;
        footer.Add(Column(GameText.Pick("Música y sonidos", "Music and sounds"), font,
            "The Night Circus — Cory Alstad", "Wistful Waltz — Theo Gerard", "Pixabay"));
        footer.Add(Column(GameText.Pick("Assets de terceros", "Third-party assets"), font,
            "Fantasy Props MegaKit — Quaternius", "Pandazole Nature Environment",
            "Free Shrubs, Flowers and Mushrooms", "Eye Flowers — Pretty Planets"));
        footer.Add(Column(GameText.Pick("Hecho con", "Made with"), font, "Unity", "Wwise"));
        screen.Add(footer);

        screen.Add(Text(GameText.Pick("Gracias por jugar", "Thanks for playing"), 56, Gold, font, 0));
        return screen;
    }

    private static VisualElement MemberCell(Member m, StyleFontDefinition font)
    {
        VisualElement cell = new VisualElement();
        cell.style.flexDirection = FlexDirection.Row;
        cell.style.alignItems = Align.Center;
        cell.style.width = 560;
        cell.style.marginBottom = 26;

        // Los retratos son línea negra sobre transparente: van sobre una tarjeta clara
        VisualElement card = new VisualElement();
        card.style.width = 150;
        card.style.height = 150;
        card.style.flexShrink = 0;
        card.style.backgroundColor = Parchment;
        card.style.borderTopLeftRadius = card.style.borderTopRightRadius =
            card.style.borderBottomLeftRadius = card.style.borderBottomRightRadius = 20;
        card.style.borderTopWidth = card.style.borderBottomWidth =
            card.style.borderLeftWidth = card.style.borderRightWidth = 3;
        card.style.borderTopColor = card.style.borderBottomColor =
            card.style.borderLeftColor = card.style.borderRightColor = new Color(0.55f, 0.4f, 0.7f, 0.8f);
        card.style.overflow = Overflow.Hidden;

        Sprite sprite = CreditsData.Find(m.portrait);
        if (sprite != null)
        {
            Image image = new Image { sprite = sprite, scaleMode = ScaleMode.ScaleToFit };
            image.style.flexGrow = 1;
            image.style.marginTop = image.style.marginBottom = image.style.marginLeft = image.style.marginRight = 5;
            card.Add(image);
        }
        cell.Add(card);

        VisualElement info = new VisualElement();
        info.style.marginLeft = 22;
        info.style.width = 360;
        info.style.flexShrink = 1;

        Label name = Text(m.name, 34, Gold, font, 0);
        name.style.unityTextAlign = TextAnchor.MiddleLeft;
        info.Add(name);

        Label nick = Text(m.nick, 26, Soft, font, 6);
        nick.style.unityTextAlign = TextAnchor.MiddleLeft;
        info.Add(nick);

        string[] roles = GameText.Pick(string.Join("|", m.rolesEs), string.Join("|", m.rolesEn)).Split('|');
        Label role = Text(string.Join("  ·  ", roles), 24, Color.white, font, 0);
        role.style.unityTextAlign = TextAnchor.MiddleLeft;
        role.style.whiteSpace = WhiteSpace.Normal;
        role.style.opacity = 0.85f;
        info.Add(role);

        cell.Add(info);
        return cell;
    }

    private static VisualElement Column(string title, StyleFontDefinition font, params string[] lines)
    {
        VisualElement box = new VisualElement();
        box.style.alignItems = Align.Center;
        box.style.width = 560;

        box.Add(Text(title, 36, Gold, font, 8));
        foreach (string line in lines)
            box.Add(Text(line, 26, Color.white, font, 3));
        return box;
    }

    private static Label Text(string text, float size, Color color, StyleFontDefinition font, float marginBottom)
    {
        Label label = new Label(text);
        label.style.unityFontDefinition = font;
        label.style.fontSize = size;
        label.style.color = color;
        label.style.unityTextAlign = TextAnchor.MiddleCenter;
        label.style.whiteSpace = WhiteSpace.NoWrap;
        label.style.marginTop = 0;
        label.style.marginBottom = marginBottom;
        return label;
    }
}
