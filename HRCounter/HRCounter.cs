using System.ComponentModel;
using HRCounter.Configuration;
using HRCounter.Data;
using HRCounter.Utils;
using TMPro;
using UnityEngine;
using Zenject;
using Logger = IPA.Logging.Logger;

namespace HRCounter;

internal abstract class HRCounter
{
    [Inject(Id = typeof(HRCounter))]
    private readonly Logger _logger = null!;

    [Inject]
    protected readonly PluginConfig Config = null!;

    [Inject]
    private readonly AssetBundleManager _assetBundleManager = null!;

    [InjectOptional]
    private readonly IInGameHRProvider? _hrProvider = null;

#if LEGATO_EARLY_STANDARD_MAPS
#elif LEGATO_BEFORE_MULTIPLAYER
    [InjectOptional]
    private readonly GameplayCoreSceneSetupData? _scene = null;
#else
    [InjectOptional]
    private readonly CoreGameHUDController.InitData? _hudInitData = null;
#endif

    private TMP_Text _counterText = null!;

    protected bool Setup()
    {
        if (_hrProvider == null)
        {
            return false;
        }

#if !LEGATO_EARLY_STANDARD_MAPS
#if LEGATO_BEFORE_MULTIPLAYER
        if (_scene?.playerSpecificSettings.noTextsAndHuds == true)
#else
        if (_hudInitData is { hide: true })
#endif
        {
            _logger.Info("HUD visibility is disabled, hiding HRCounter.");
            return false;
        }
#endif

        if (Utils.Utils.IsInReplay() && !_hrProvider.IsReplayData && !Config.ReplayFallbackLiveHr)
        {
            _logger.Info("We are in a replay without hr data, HRCounter hides.");
            return false;
        }

        var counter = _assetBundleManager.SetupCustomCounter(_hrProvider.IsReplayData);
        if (counter == null)
        {
            _logger.Warn("No Counter asset is loaded!");
            return false;
        }

        _counterText = counter.Value.Numbers;

        if (!SetupCounter(counter.Value))
        {
            _logger.Warn("Failed to set up the counter, destroying counter");
            Object.Destroy(counter.Value.Canvas);
            return false;
        }

        OnHRUpdate(_hrProvider.CurrentHR); // give it an initial value

        _hrProvider.HRChanged += OnHRUpdate;
        Config.PropertyChanged += OnSettingChange;
        _logger.Info("HRCounter created");
        return true;
    }

    protected abstract bool SetupCounter(AssetBundleManager.CustomCounter counter);

    private void OnHRUpdate(int bpm)
    {
        _counterText.color = Config.Colorize ? RenderUtils.DetermineColor(bpm) : Color.white;
        _counterText.text = bpm.ToString();
    }

    private void OnSettingChange(object? sender, PropertyChangedEventArgs args)
    {
        OnSettingChange(args.PropertyName);
    }

    protected virtual void OnSettingChange(string propertyName)
    {
    }

    protected void Teardown()
    {
        if (_hrProvider != null)
        {
            _hrProvider.HRChanged -= OnHRUpdate;
        }

        Config.PropertyChanged -= OnSettingChange;
    }
}
