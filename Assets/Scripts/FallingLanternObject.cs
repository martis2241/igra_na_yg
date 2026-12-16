using System;
using UnityEngine;
using UnityEngine.UI;

public enum LanternObjectKind
{
    Firefly,
    Rain
}

[RequireComponent(typeof(RectTransform), typeof(CanvasRenderer), typeof(Image))]
public sealed class FallingLanternObject : MonoBehaviour
{
    private RectTransform rectTransform;
    private Action<FallingLanternObject> onReachedLantern;
    private float speed;
    private float targetY;
    private float elapsed;
    private float phase;
    private bool resolved;

    public LanternObjectKind Kind { get; private set; }

    public void Initialize(
        RectTransform parent,
        LanternObjectKind kind,
        Sprite sprite,
        float spawnY,
        float arrivalY,
        float fallSpeed,
        Action<FallingLanternObject> reachedLantern)
    {
        rectTransform = GetComponent<RectTransform>();
        rectTransform.SetParent(parent, false);
        rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
        rectTransform.anchoredPosition = new Vector2(0f, spawnY);
        rectTransform.localScale = Vector3.one;

        Kind = kind;
        targetY = arrivalY;
        speed = fallSpeed;
        phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        onReachedLantern = reachedLantern;

        Image image = GetComponent<Image>();
        image.sprite = sprite;
        image.color = Color.white;
        image.preserveAspect = true;
        image.raycastTarget = false;

        float size = kind == LanternObjectKind.Firefly ? 88f : 78f;
        rectTransform.sizeDelta = new Vector2(size, size);
        transform.SetAsLastSibling();
    }

    public void MarkResolved()
    {
        resolved = true;
    }

    private void Update()
    {
        if (resolved || rectTransform == null)
        {
            return;
        }

        elapsed += Time.deltaTime;
        Vector2 position = rectTransform.anchoredPosition;
        position.x = Mathf.Sin(elapsed * 2.4f + phase) * 4f;
        position.y -= speed * Time.deltaTime;
        rectTransform.anchoredPosition = position;

        float angle = Kind == LanternObjectKind.Rain
            ? Mathf.Sin(elapsed * 1.7f + phase) * 3f
            : Mathf.Sin(elapsed * 2.1f + phase) * 2f;
        rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);

        if (position.y <= targetY)
        {
            resolved = true;
            onReachedLantern?.Invoke(this);
        }
    }
}
