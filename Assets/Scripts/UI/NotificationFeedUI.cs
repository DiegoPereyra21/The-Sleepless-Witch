using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Avisos chicos de lo que se recolecta ("Hongo Rojo +1"). El diseño está en UI/HUD/Notice.uxml
[RequireComponent(typeof(UIDocument))]
public class NotificationFeedUI : MonoBehaviour
{
    private const string HiddenClass = "notice--hidden";
    private const long FadeMilliseconds = 350;

    [SerializeField] private VisualTreeAsset noticeTemplate;
    [Tooltip("Segundos que queda el aviso desde la última vez que sumó")]
    [SerializeField, Min(0.5f)] private float duration = 2.5f;
    [SerializeField, Min(1)] private int maxVisible = 4;

    private class Notice
    {
        public ItemData item;
        public int amount;
        public bool leaving;
        public VisualElement element;
        public Label amountLabel;
        public IVisualElementScheduledItem timer;
    }

    private readonly List<Notice> notices = new List<Notice>();
    private VisualElement feed;

    private void OnEnable()
    {
        feed = GetComponent<UIDocument>().rootVisualElement.Q<VisualElement>("NotificationFeed");
        PlayerCollector.ItemCollected += ShowCollected;
    }

    private void OnDisable()
    {
        PlayerCollector.ItemCollected -= ShowCollected;
        feed?.Clear();
        notices.Clear();
    }

    private void ShowCollected(ItemData item, int amount)
    {
        if (feed == null || item == null || amount <= 0) return;

        // Varios seguidos del mismo ítem se suman en un solo aviso
        Notice notice = notices.Find(n => n.item == item && !n.leaving);

        if (notice == null)
        {
            notice = Create(item);
            notices.Add(notice);
        }

        notice.amount += amount;
        notice.amountLabel.text = "+" + notice.amount;
        notice.timer.ExecuteLater((long)(duration * 1000f)); // cada suma reinicia la cuenta

        // Si hay demasiados, se va el más viejo
        Notice oldest = notices.Find(n => !n.leaving);
        if (notices.FindAll(n => !n.leaving).Count > maxVisible && oldest != null)
            Dismiss(oldest);
    }

    private Notice Create(ItemData item)
    {
        VisualElement element = noticeTemplate.Instantiate().Q<VisualElement>("Notice");

        VisualElement icon = element.Q<VisualElement>("NoticeIcon");
        Sprite sprite = item.GetIcon(ItemState.Raw);
        if (sprite != null) icon.style.backgroundImage = new StyleBackground(sprite);
        else icon.style.display = DisplayStyle.None;

        element.Q<Label>("NoticeName").text = item.DisplayName;

        Notice notice = new Notice
        {
            item = item,
            element = element,
            amountLabel = element.Q<Label>("NoticeAmount")
        };
        notice.timer = element.schedule.Execute(() => Dismiss(notice)).StartingIn((long)(duration * 1000f));

        feed.Add(element);

        // Entra con un fundido: se quita la clase cuando ya tiene su lugar
        element.schedule.Execute(() => element.RemoveFromClassList(HiddenClass)).StartingIn(30);
        return notice;
    }

    private void Dismiss(Notice notice)
    {
        if (notice.leaving) return;

        notice.leaving = true;
        notice.timer.Pause();
        notice.element.AddToClassList(HiddenClass);
        notice.element.schedule.Execute(() =>
        {
            notice.element.RemoveFromHierarchy();
            notices.Remove(notice);
        }).StartingIn(FadeMilliseconds);
    }
}
