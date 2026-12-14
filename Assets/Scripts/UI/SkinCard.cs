using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One skin in the shop grid.</summary>
public class SkinCard : MonoBehaviour
{
    [Tooltip("Which skin in GameConfig this card shows.")]
    public string skinId;

    public Image background;
    public SkinPreview preview;
    public TMP_Text nameText;
    public Button actionButton;
    public TMP_Text actionLabel;
    public GameObject coinIcon;
    public GameObject lockIcon;

    public SkinData Skin { get; private set; }

    private SkinShopUI shop;

    public void Setup(SkinShopUI owner)
    {
        Skin = GameConfig.Instance.GetSkin(skinId);
        shop = owner;
        nameText.text = Skin.displayName.ToUpperInvariant();
        actionButton.onClick.AddListener(() => shop.OnCardPressed(this));
        Refresh();
    }

    public void Refresh()
    {
        bool unlocked = SaveData.IsUnlocked(Skin);
        bool selected = unlocked && GameConfig.Instance.SelectedSkin.id == Skin.id;
        bool affordable = SaveData.Coins >= Skin.price;

        preview.Show(Skin, !unlocked);
        lockIcon.SetActive(!unlocked);
        coinIcon.SetActive(!unlocked);

        background.color = selected ? Theme.SurfaceLight : Theme.Surface;

        if (selected)
        {
            actionLabel.text = "EQUIPPED";
            actionButton.image.color = Theme.Mint.WithAlpha(0.25f);
            actionLabel.color = Theme.Mint;
        }
        else if (unlocked)
        {
            actionLabel.text = "EQUIP";
            actionButton.image.color = Theme.Mint;
            actionLabel.color = Theme.Ink;
        }
        else
        {
            actionLabel.text = Skin.price.ToString();
            actionButton.image.color = affordable ? Theme.Yellow : Theme.SurfaceLight;
            actionLabel.color = affordable ? Theme.Ink : Theme.TextDim;
        }
    }

    private Coroutine shake;
    private Vector2 shakeHome;

    public void Shake()
    {
        // Tapped again mid-shake: start over from the button's real place,
        // so it can't drift away from it.
        StopShake();
        shakeHome = ((RectTransform)actionButton.transform).anchoredPosition;
        shake = StartCoroutine(ShakeRoutine());
    }

    private void OnDisable() => StopShake();

    private void StopShake()
    {
        if (shake == null) return;
        StopCoroutine(shake);
        shake = null;
        ((RectTransform)actionButton.transform).anchoredPosition = shakeHome;
    }

    private IEnumerator ShakeRoutine()
    {
        var rt = (RectTransform)actionButton.transform;
        Vector2 start = shakeHome;

        for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
        {
            rt.anchoredPosition = start + new Vector2(Mathf.Sin(t * 60f) * 14f * (1f - t / 0.3f), 0f);
            yield return null;
        }

        rt.anchoredPosition = start;
        shake = null;
    }
}
