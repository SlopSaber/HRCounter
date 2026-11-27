using BeatSaberMarkupLanguage.MenuButtons;
#if LEGATO_EARLY_STANDARD_MAPS
using BeatSaberMarkupLanguage.Util;
#endif
using HMUI;
using Zenject;

namespace HRCounter.UI;

#if LEGATO_EARLY_STANDARD_MAPS
using FlowCoordinator = Legato.Presentation.EarlyFlowCoordinator;
using ViewController = VRUI.VRUIViewController;
using ActivationType = VRUI.VRUIViewController.ActivationType;
#endif

#if LEGATO_EARLY_STANDARD_MAPS
internal class ConfigViewFlowCoordinator : FlowCoordinator
#else
public class ConfigViewFlowCoordinator : FlowCoordinator
#endif
{
    [Inject]
    private readonly MainFlowCoordinator _mainFlowCoordinator = null!;

#if LEGATO_EARLY_STANDARD_MAPS
    private MenuButtons _menuButtons => ZenjectSingleton<MenuButtons>.Instance;
#else
    [Inject]
    private readonly MenuButtons _menuButtons = null!;
#endif

    [Inject]
    private readonly MainConfigMenu _mainPanel = null!;
    
    [Inject]
    private readonly ServiceStatusMenu _serviceStatusView = null!;

    [Inject]
    private readonly DataSourceMenu _dataSourceMenu = null!;

    private readonly MenuButton _menuButton;

    public ConfigViewFlowCoordinator() => _menuButton =
        new MenuButton(Localization.Get("HRCOUNTER_HRCOUNTER"), Localization.Get("HRCOUNTER_MENU_BUTTON_HINT"), OnMenuButtonClick);

    private void Start()
    {
        _menuButtons.RegisterButton(_menuButton);
    }

    private void OnMenuButtonClick()
    {
        Legato.Presentation.FlowAccess.Present(_mainFlowCoordinator, this);
    }

#if LEGATO_EARLY_STANDARD_MAPS
    public override void DidActivate(bool firstActivation, ActivationType activationType)
#elif LEGATO_HMUI_ACTIVATION_ENUMS
    protected override void DidActivate(bool firstActivation, ActivationType activationType)
#else
    protected override void DidActivate(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
#endif
    {
        if (firstActivation)
        {
#if LEGATO_HMUI_ACTIVATION_ENUMS || LEGATO_EARLY_STANDARD_MAPS
            title = Localization.Get("HRCOUNTER_CONFIG_MENU_TITLE");
#else
            SetTitle(Localization.Get("HRCOUNTER_CONFIG_MENU_TITLE"));
#endif
            showBackButton = true;
            ProvideInitialViewControllers(_mainPanel, _serviceStatusView, _dataSourceMenu);
        }
    }

    protected override void BackButtonWasPressed(ViewController topController)
    {
#if LEGATO_EARLY_STANDARD_MAPS
        Dismiss();
#else
        base.BackButtonWasPressed(topController);
        Legato.Presentation.FlowAccess.Dismiss(_mainFlowCoordinator, this);
#endif
    }
}
