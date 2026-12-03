using CleanArchitecture.Presentation.Maui.Core.ViewModels;

namespace CleanArchitecture.Presentation.Maui.Views;

public partial class ProfilePage : ContentPage
{
    private readonly ProfileViewModel _viewModel;
    private readonly TwoFactorViewModel _twoFactor;

    private readonly InsightsConsentViewModel _insights;

    public ProfilePage(ProfileViewModel viewModel, TwoFactorViewModel twoFactor, InsightsConsentViewModel insights)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        InsightsPanel.BindingContext = _insights = insights;
        viewModel.Deleted += () => insights.InitializeCommand.Execute(null);
        // Die Zwei-Faktor-Verwaltung hat einen eigenen Zustand und ist deshalb ein eigenes ViewModel.
        TwoFactorPanel.BindingContext = _twoFactor = twoFactor;
        twoFactor.FocusCodeRequested += () => Dispatcher.Dispatch(() => TwoFactorCodeEntry.Focus());
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.InitializeCommand.Execute(null);
        _twoFactor.InitializeCommand.Execute(null);
        _insights.InitializeCommand.Execute(null);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        // Schlüssel und Wiederherstellungscodes nicht im Speicher halten, wenn die Seite verlassen wird.
        _twoFactor.CancelSetupCommand.Execute(null);
    }
}
