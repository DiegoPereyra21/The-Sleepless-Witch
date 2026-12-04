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
    private const float IconSize = 110f;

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

        GameObject iconGo = new GameObject("Canasto", typeof(RectTransform), typeof(RawImage));
        iconGo.transform.SetParent(transform, false);
        icon = (RectTransform)iconGo.transform;
        icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0f);
        icon.pivot = new Vector2(0.5f, 0.5f);
        icon.anchoredPosition = new Vector2(0f, IconSize + 20f);

        Texture2D tex = Resources.Load<Texture2D>("Icons/icono_inventario");
        RawImage raw = iconGo.GetComponent<RawImage>();
        raw.texture = tex;
        float aspect = tex != null ? (float)tex.width / tex.height : 1f;
        icon.sizeDelta = new Vector2(IconSize * aspect, IconSize);
    }

    private void Update()
    {
        if (icon != null)
            icon.Rotate(0f, 0f, -SpinSpeed * Time.unscaledDeltaTime);
    }

    private IEnumerator LoadRoutine(string sceneName)
    {
        yield return FadeTo(1f);

        float shownAt = Time.unscaledTime;
        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        if (op == null)
        {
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
