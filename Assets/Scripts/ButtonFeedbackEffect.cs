using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Her butona eklenebilir: üstüne gelince büyür, basınca küçülür, ses çalar.
public class ButtonFeedbackEffect : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] private float hoverScale = 1.08f;
    [SerializeField] private float pressedScale = 0.94f;
    [SerializeField] private float scaleSpeed = 14f;
    [SerializeField] private AudioClip hoverClip;
    [SerializeField] private AudioClip clickClip;

    private Selectable selectable;
    private Vector3 baseScale;
    private float targetMultiplier = 1f;
    private bool hovering;

    private void Awake()
    {
        selectable = GetComponent<Selectable>();
        baseScale = transform.localScale;
    }

    private void OnEnable()
    {
        hovering = false;
        targetMultiplier = 1f;
        transform.localScale = baseScale;
    }

    private void OnDisable()
    {
        transform.localScale = baseScale;
    }

    private bool Active => selectable == null || selectable.IsInteractable();

    private void Update()
    {
        Vector3 target = baseScale * targetMultiplier;
        transform.localScale = Vector3.Lerp(transform.localScale, target, scaleSpeed * Time.unscaledDeltaTime);
    }

    public void OnPointerEnter(PointerEventData e)
    {
        if (!Active) return;
        hovering = true;
        targetMultiplier = hoverScale;
        if (AudioController.Instance != null) AudioController.Instance.PlaySfx(hoverClip, 0.6f);
    }

    public void OnPointerExit(PointerEventData e)
    {
        hovering = false;
        targetMultiplier = 1f;
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (!Active) return;
        targetMultiplier = pressedScale;
        if (AudioController.Instance != null) AudioController.Instance.PlaySfx(clickClip);
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (!Active) return;
        targetMultiplier = hovering ? hoverScale : 1f;
    }
}