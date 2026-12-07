using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Effects, using the particle systems and text template under the FX
/// object in the Hierarchy: bursts, expanding rings and floating "+5" text.
/// Tweak the look on those child objects.
/// </summary>
public class FxManager : MonoBehaviour
{
    public static FxManager Instance { get; private set; }

    [Header("Particle Systems (children)")]
    public ParticleSystem dots;
    public ParticleSystem sparks;
    public ParticleSystem rings;

    [Header("Floating Text")]
    [Tooltip("Inactive template that gets copied for each floating label.")]
    public TextMeshPro floatingTextTemplate;
    public float floatTime = 0.9f;
    public float floatRise = 1.1f;

    private class Floater
    {
        public TextMeshPro text;
        public float life;
        public Vector3 start;
        public Color color;
    }

    private readonly List<Floater> floaters = new List<Floater>();
    private readonly Stack<Floater> floaterPool = new Stack<Floater>();

    private void Awake()
    {
        Instance = this;
        if (floatingTextTemplate != null) floatingTextTemplate.gameObject.SetActive(false);
    }

    // ---------------- API ----------------

    public static void Burst(Vector3 pos, Color color, int count = 12, float speed = 4f)
    {
        if (Instance == null) return;

        for (int i = 0; i < count; i++)
        {
            bool spark = i % 3 == 0;
            ParticleSystem ps = spark ? Instance.sparks : Instance.dots;
            if (ps == null) continue;

            float ang = Random.Range(0f, Mathf.PI * 2f);
            float spd = speed * Random.Range(0.4f, 1f);

            var p = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f) * spd,
                startColor = Color.Lerp(color, Color.white, Random.Range(0f, 0.4f)),
                applyShapeToPosition = false
            };
            ps.Emit(p, 1);
        }
    }

    public static void Ring(Vector3 pos, Color color, float size = 2.2f)
    {
        if (Instance == null || Instance.rings == null) return;

        var p = new ParticleSystem.EmitParams
        {
            position = pos,
            velocity = Vector3.zero,
            startColor = color,
            startSize = size
        };
        Instance.rings.Emit(p, 1);
    }

    public static void FloatText(Vector3 pos, string text, Color color, float size = 5f)
    {
        if (Instance == null || Instance.floatingTextTemplate == null) return;

        Floater f = Instance.floaterPool.Count > 0 ? Instance.floaterPool.Pop() : Instance.CreateFloater();
        f.text.gameObject.SetActive(true);
        f.text.text = text;
        f.text.fontSize = size;
        f.text.color = color;
        f.start = pos + new Vector3(0f, 0.4f, 0f);
        f.text.transform.position = f.start;
        f.text.transform.localScale = Vector3.one;
        f.life = Instance.floatTime;
        f.color = color;
        Instance.floaters.Add(f);
    }

    // ---------------- INTERNALS ----------------

    private Floater CreateFloater()
    {
        TextMeshPro tmp = Instantiate(floatingTextTemplate, floatingTextTemplate.transform.parent);
        tmp.name = "FloatingText (live)";
        return new Floater { text = tmp };
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        for (int i = floaters.Count - 1; i >= 0; i--)
        {
            Floater f = floaters[i];
            f.life -= dt;

            if (f.life <= 0f)
            {
                f.text.gameObject.SetActive(false);
                floaters.RemoveAt(i);
                floaterPool.Push(f);
                continue;
            }

            float k = 1f - f.life / floatTime;
            float pop = k < 0.15f ? Mathf.Lerp(0.5f, 1.15f, k / 0.15f) : Mathf.Lerp(1.15f, 1f, (k - 0.15f) * 4f);

            f.text.transform.position = f.start + new Vector3(0f, floatRise * (1f - (1f - k) * (1f - k)), 0f);
            f.text.transform.localScale = Vector3.one * pop;
            f.text.color = f.color.WithAlpha(k > 0.6f ? 1f - (k - 0.6f) / 0.4f : 1f);
        }
    }
}
