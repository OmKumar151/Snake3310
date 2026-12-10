using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>The skins screen: buy with coins, equip what you own.</summary>
public class SkinShopUI : MonoBehaviour
{
    [Tooltip("Parent of the skin cards. Every SkinCard under it is used.")]
    public RectTransform content;
    public TMP_Text coinsText;

    public event Action<SkinData> SkinEquipped;

    private readonly List<SkinCard> cards = new List<SkinCard>();

    private void Start()
    {
        foreach (SkinCard card in content.GetComponentsInChildren<SkinCard>(true))
        {
            card.Setup(this);
            cards.Add(card);
        }

        SaveData.CoinsChanged += RefreshAll;
        RefreshAll();
    }

    private void OnDestroy() => SaveData.CoinsChanged -= RefreshAll;

    private void OnEnable()
    {
        if (cards.Count > 0) RefreshAll();
    }

    public void OnCardPressed(SkinCard card)
    {
        SkinData skin = card.Skin;

        if (SaveData.IsUnlocked(skin))
        {
            Equip(skin);
            return;
        }

        if (SaveData.TrySpend(skin.price))
        {
            SaveData.Unlock(skin);
            Achievements.Check();
            AudioManager.Play(Sfx.Coin);
            Haptics.Vibrate(30);
            Equip(skin);
        }
        else
        {
            AudioManager.Play(Sfx.Error);
            card.Shake();
        }
    }

    private void Equip(SkinData skin)
    {
        SaveData.SelectedSkin = skin.id;
        RefreshAll();
        SkinEquipped?.Invoke(skin);
    }

    private void RefreshAll()
    {
        if (coinsText != null) coinsText.text = SaveData.Coins.ToString();
        foreach (SkinCard c in cards) c.Refresh();
    }
}
