using BeatSaberMarkupLanguage.MenuButtons;
using HMUI;
using Zenject;

namespace HRCounter.UI;

public class ConfigViewFlowCoordinator : FlowCoordinator
{
    [Inject]
    private readonly MainFlowCoordinator _mainFlowCoordinator = null!;

    [Inject]
    private readonly MenuButtons _menuButtons = null!;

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

#if LEGATO_HMUI_ACTIVATION_ENUMS
    protected override void DidActivate(bool firstActivation, ActivationType activationType)
#else
    protected override void DidActivate(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
#endif
    {
        if (firstActivation)
        {
#if LEGATO_HMUI_ACTIVATION_ENUMS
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
        base.BackButtonWasPressed(topController);
        Legato.Presentation.FlowAccess.Dismiss(_mainFlowCoordinator, this);
    }
}
