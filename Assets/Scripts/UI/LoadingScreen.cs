using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Pantalla negra con el canasto girando abajo mientras se carga una escena: tapa el trabón de la carga
public class LoadingScreen : MonoBehaviour
{
    private const float FadeDuration = 0.35f;
    private const float MinVisibleTime = 0.8f;
    // La escena nueva arma todo en sus primeros cuadros: se espera un poco antes de destaparla
    private const float SettleTime = 0.4f;
    private const float SpinSpeed = 140f;
    private const float IconSize = 260f;
    // La espiral que gira es más chica que la mancha para quedar toda adentro
    private const float SpiralFill = 0.74f;

    public static bool IsLoading { get; private set; }

    private CanvasGroup group;
    private RectTransform icon;

    public static void Load(string sceneName)
    {
        if (IsLoading) return;

        GameObject go = new GameObject("LoadingScreen");
        DontDestroyOnLoad(go);
        go.AddComponent<LoadingScreen>().Begin(sceneName);
    }

    private void Begin(string sceneName)
    {
        IsLoading = true;
        Build();
        StartCoroutine(LoadRoutine(sceneName));
    }

    private void Build()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = true;

        GameObject bg = new GameObject("Fondo", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(transform, false);
        RectTransform bgRect = (RectTransform)bg.transform;
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        bg.GetComponent<Image>().color = Color.black;

        // Mancha fija detrás y espiral girando encima, centradas en el mismo punto
        RectTransform back = BuildIcon("Fondo espiral", "Icons/espiral_fondo", IconSize);
        icon = BuildIcon("Espiral", "Icons/icono_espiral_fuera", IconSize * SpiralFill);
        back.anchoredPosition = icon.anchoredPosition = new Vector2(0f, IconSize * 0.5f + 30f);
    }

    private RectTransform BuildIcon(string objectName, string resource, float height)
    {
        GameObject iconGo = new GameObject(objectName, typeof(RectTransform), typeof(RawImage));
        iconGo.transform.SetParent(transform, false);
        RectTransform rect = (RectTransform)iconGo.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);

        Texture2D tex = Resources.Load<Texture2D>(resource);
        iconGo.GetComponent<RawImage>().texture = tex;
        // Las dos imágenes son casi cuadradas; el ancho de la textura importada puede venir cambiado, así que no se usa
        rect.sizeDelta = new Vector2(height, height);
        return rect;
    }

    private void Update()
    {
        if (icon != null)
            icon.Rotate(0f, 0f, -SpinSpeed * Mathf.Min(Time.unscaledDeltaTime, 0.033f));
    }

    private IEnumerator LoadRoutine(string sceneName)
    {
        yield return FadeTo(1f);

        float shownAt = Time.unscaledTime;
        // Carga en segundo plano con poca prioridad: la espiral sigue girando fluida
        ThreadPriority previous = Application.backgroundLoadingPriority;
        Application.backgroundLoadingPriority = ThreadPriority.Low;
        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        if (op == null)
        {
            Application.backgroundLoadingPriority = previous;
            // Escena que no está en el build: no dejar la pantalla tapada para siempre
            IsLoading = false;
            Destroy(gameObject);
            yield break;
        }
        op.allowSceneActivation = false;

        while (op.progress < 0.9f || Time.unscaledTime - shownAt < MinVisibleTime)
            yield return null;

        op.allowSceneActivation = true;
        while (!op.isDone)
            yield return null;
        Application.backgroundLoadingPriority = previous;

        // El reparto de ítems del mapa se hace de a poco: se espera a que termine, con tope por si algo falla
        float waited = 0f;
        while (Game.Collectibles.CollectibleSpawner.Pending > 0 && waited < 8f)
        {
            waited += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            yield return null;
        }

        float settle = 0f;
        while (settle < SettleTime)
        {
            settle += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            yield return null;
        }

        IsLoading = false;
        yield return FadeTo(0f);
        Destroy(gameObject);
    }

    private IEnumerator FadeTo(float target)
    {
        float start = group.alpha;
        float elapsed = 0f;

        while (elapsed < FadeDuration)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            group.alpha = Mathf.Lerp(start, target, elapsed / FadeDuration);
            yield return null;
        }

        group.alpha = target;
    }
}
