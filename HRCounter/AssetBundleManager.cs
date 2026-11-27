using System;
using System.Reflection;
using HRCounter.Configuration;
using HRCounter.Utils;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zenject;
using Logger = IPA.Logging.Logger;
using Object = UnityEngine.Object;

namespace HRCounter;

internal class AssetBundleManager : IInitializable, IDisposable
{
    private GameObject? CounterPrefab { get; set; }

    [Inject]
    private readonly PluginConfig _config = null!;

    [Inject]
    private readonly Logger _logger = null!;

    [Inject]
    private readonly IconManager _iconManager = null!;

    internal Sprite? DefaultIconSprite { get; private set; }

    public void Initialize()
    {
#if LEGATO_EARLY_STANDARD_MAPS
        try
        {
            CounterPrefab = CreateEarlyCounterPrefab();
            DefaultIconSprite = CounterPrefab.transform.GetChild(0).GetChild(0).GetComponent<Image>().sprite;
            _logger.Info("Counter prefab created");
        }
        catch (Exception e)
        {
            _logger.Error($"Cannot create the counter prefab: {e.Message}");
            _logger.Error(e);
        }
    }

    private static GameObject CreateEarlyCounterPrefab()
    {
        var holder = new GameObject("HRCounter Prefabs");
        holder.SetActive(false);
        Object.DontDestroyOnLoad(holder);

        var root = new GameObject("HRCounter", typeof(RectTransform));
        root.transform.SetParent(holder.transform, false);
        var rootRect = (RectTransform)root.transform;
        rootRect.sizeDelta = new Vector2(900f, 600f);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.referencePixelsPerUnit = 100f;
        scaler.dynamicPixelsPerUnit = 5f;

        var container = CreateRect("Container", rootRect, new Vector2(0f, 240f), new Vector2(400f, 100f), new Vector2(0.5f, 0.5f));
        var icon = CreateRect("Icon", container, new Vector2(-20f, 0f), new Vector2(100f, 100f), new Vector2(1f, 0.5f));
        icon.gameObject.AddComponent<Image>().sprite = LoadSprite("HRCounter.Resources.heart.png");

        var replay = CreateRect("Replay", icon, new Vector2(-5f, 10f), new Vector2(100f, 100f), new Vector2(1f, 0f));
        replay.anchorMin = replay.anchorMax = new Vector2(1f, 0f);
        replay.anchoredPosition = new Vector2(-5f, 10f);
        replay.localPosition = new Vector3(replay.localPosition.x, replay.localPosition.y, -1f);
        replay.localScale = Vector3.one * 0.384f;
        replay.gameObject.AddComponent<Image>().sprite = LoadSprite("HRCounter.Resources.replay.png");

        var numbersRect = CreateRect("Numbers", container, new Vector2(-12f, 0f), new Vector2(200f, 100f), new Vector2(0f, 0.5f));
        var numbers = numbersRect.gameObject.AddComponent<TextMeshProUGUI>();
        numbers.font = TMP_Settings.defaultFontAsset;
        numbers.fontSize = 112.7f;
        numbers.alignment = TextAlignmentOptions.MidlineLeft;
        numbers.enableWordWrapping = false;
        numbers.text = "123";
        return root;
    }

    private static RectTransform CreateRect(string name, Transform parent, Vector2 position, Vector2 size, Vector2 pivot)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = pivot;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    private static Sprite LoadSprite(string resource)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException("Missing embedded resource " + resource);
        var bytes = new byte[stream.Length];
        var read = 0;
        while (read < bytes.Length)
        {
            var count = stream.Read(bytes, read, bytes.Length - read);
            if (count <= 0) throw new InvalidOperationException("Truncated embedded resource " + resource);
            read += count;
        }
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!ImageConversion.LoadImage(texture, bytes))
            throw new InvalidOperationException("Cannot decode embedded resource " + resource);
        texture.wrapMode = TextureWrapMode.Clamp;
        var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = System.IO.Path.GetFileNameWithoutExtension(resource);
        return sprite;
    }
#else
        using var resourceStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("HRCounter.Resources.hrcounter");
        if (resourceStream == null)
        {
            _logger.Error("Failed to find hrcounter AssetBundle from ManifestResourceStream!");
            return;
        }

        try
        {
            // Load the AssetBundle
            var bundle = AssetBundle.LoadFromStream(resourceStream);
            CounterPrefab = bundle.LoadAsset<GameObject>("Assets/HRCounter.prefab");
            bundle.Unload(false);
            if (CounterPrefab == null)
            {
                throw new NullReferenceException("The counter prefab is null!");
            }

            DefaultIconSprite = CounterPrefab.GetComponentInChildren<Image>().sprite;
            _logger.Info("AssetBundle Loaded!");
        }
        catch (Exception e)
        {
            _logger.Error($"Cannot load the counter prefab from the asset bundle: {e.Message}");
            _logger.Error(e);
        }
    }
#endif

    public void Dispose()
    {
        if (CounterPrefab != null)
        {
            Object.Destroy(CounterPrefab);
            CounterPrefab = null;
        }
    }

    internal CustomCounter? SetupCustomCounter(bool isReplay)
    {
        _logger.Info("Creating HRCounter object from prefab");
        if (CounterPrefab == null)
        {
            _logger.Warn("Counter prefab is not loaded!");
            return null;
        }

        var canvas = Object.Instantiate(CounterPrefab);
        if (canvas == null)
        {
            _logger.Warn("Failed to instantiate counter prefab");
            return null;
        }

        var container = canvas.transform.GetChild(0)!;
        var icon = container.GetChild(0).gameObject;
        var replayIcon = icon.transform.GetChild(0).gameObject;
        var numbers = container.GetChild(1).GetComponent<TMP_Text>();
        
        var iconImage = icon.GetComponent<Image>();
        iconImage.material = RenderUtils.UINoGlow;
#if LEGATO_EARLY_STANDARD_MAPS
        replayIcon.GetComponent<Image>().material = RenderUtils.UINoGlow;
#endif
        if (!string.IsNullOrWhiteSpace(_config.CustomIcon) && _iconManager.TryGetIconSprite(_config.CustomIcon, out var sprite))
        {
            iconImage.sprite = sprite;
        }

        replayIcon.SetActive(isReplay);

#if LEGATO_EARLY_STANDARD_MAPS
        numbers.fontMaterial = new Material(numbers.font.material);
        var shader = _config.NoBloom ? RenderUtils.TextNoGlow : RenderUtils.TextGlow;
        if (shader != null) numbers.fontMaterial.shader = shader;
#else
        numbers.font.material = numbers.fontMaterial;
        numbers.fontMaterial.shader = _config.NoBloom ? RenderUtils.TextNoGlow : RenderUtils.TextGlow;
#endif

        return new CustomCounter
        {
            Canvas = canvas,
            Container = container,
            // Icon = icon,
            // ReplayIcon = replayIcon,
            Numbers = numbers
        };
    }

    internal struct CustomCounter
    {
        public GameObject Canvas;

        public Transform Container;

        // public GameObject Icon;
        // public GameObject ReplayIcon;

        public TMP_Text Numbers;
    }
}
