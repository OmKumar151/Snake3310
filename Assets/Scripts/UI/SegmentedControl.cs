using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A row of mutually exclusive buttons (e.g. LOW / MED / HIGH).</summary>
public class SegmentedControl : MonoBehaviour
{
    public Button[] options = Array.Empty<Button>();
    public Color selectedColor = Theme.Mint;
    public Color idleColor = Theme.SurfaceLight;
    public Color selectedText = Theme.Ink;
    public Color idleText = Theme.Text;

    public event Action<int> Changed;

    public int Selected { get; private set; }

    private void Awake()
    {
        for (int i = 0; i < options.Length; i++)
        {
            int index = i;
            options[i].onClick.AddListener(() => Select(index, notify: true));
        }
    }

    public void Select(int index, bool notify = false)
    {
        Selected = Mathf.Clamp(index, 0, options.Length - 1);

        for (int i = 0; i < options.Length; i++)
        {
            bool on = i == Selected;
            options[i].image.color = on ? selectedColor : idleColor;

            var label = options[i].GetComponentInChildren<TMP_Text>();
            if (label != null) label.color = on ? selectedText : idleText;
        }

        if (notify) Changed?.Invoke(Selected);
    }
}
