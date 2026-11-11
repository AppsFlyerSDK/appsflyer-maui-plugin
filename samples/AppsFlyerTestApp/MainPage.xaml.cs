namespace AppsFlyer.Maui.Samples.AppsFlyerTestApp;

public partial class MainPage : ContentPage
{
    public MainPage()
    {
        InitializeComponent();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _ = TestAppRunner.RunAsync(OnLogEmitted, OnConversionDataReceived);
    }

    void OnRunClicked(object? sender, EventArgs e) =>
        _ = TestAppRunner.RunAsync(OnLogEmitted, OnConversionDataReceived);

    void OnLogEmitted(string line)
    {
        Dispatcher.Dispatch(() =>
        {
            if (LogEditor.Text?.Length > 0)
                LogEditor.Text += "\n";
            LogEditor.Text += line;
        });
    }

    void OnConversionDataReceived(string payload)
    {
        Dispatcher.Dispatch(async () =>
        {
            await DisplayAlertAsync("Conversion data", payload, "OK");
        });
    }
}
