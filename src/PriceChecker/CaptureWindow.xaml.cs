using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PriceChecker;

public partial class CaptureWindow : Window
{
    private const string TradeUrl = "https://pathofexile2.com/trade";
    private readonly nint gameWindow;
    private readonly UniqueItem? item;
    private readonly ScoutClient scout;
    private readonly LeagueSettings settings;
    private readonly CancellationTokenSource lifetime = new();
    private CancellationTokenSource? activeEstimate;
    private bool initializingLeague;
    private bool returnFocus;

    internal CaptureWindow(nint gameWindow, UniqueItem? item, string? note, ScoutClient scout, LeagueSettings settings)
    {
        this.gameWindow = gameWindow;
        this.item = item;
        this.scout = scout;
        this.settings = settings;
        InitializeComponent();

        if (SystemParameters.HighContrast)
            UseHighContrastColors();

        ResultTitle.Text = item?.Name ?? "Check a unique";
        ResultDetail.Text = item?.BaseType ?? "Hover over an identified unique in your inventory or stash, then press Shift+E.";
        if (!string.IsNullOrWhiteSpace(note))
        {
            CaptureNote.Text = note;
            CaptureNote.Visibility = Visibility.Visible;
        }

        if (item is not null)
        {
            EstimateCard.Visibility = Visibility.Visible;
            CopyButton.Visibility = Visibility.Visible;
            SetEstimate("Waiting for a league", "Choose the league you play in.");
        }

        Loaded += async (_, _) =>
        {
            MarketButton.Focus();
            await LoadLeaguesAsync();
        };
    }

    private void UseHighContrastColors()
    {
        Resources["Surface"] = SystemColors.WindowBrush;
        Resources["Card"] = SystemColors.WindowBrush;
        Resources["Outline"] = SystemColors.GrayTextBrush;
        Resources["TextBrush"] = SystemColors.WindowTextBrush;
        Resources["Secondary"] = SystemColors.WindowTextBrush;
        Resources["Accent"] = SystemColors.HighlightBrush;
        Resources["ActionText"] = SystemColors.HighlightTextBrush;
    }

    private async Task LoadLeaguesAsync()
    {
        var token = lifetime.Token;
        RetryButton.Visibility = Visibility.Collapsed;
        SetLeagueStatus("Loading leagues…");
        try
        {
            var leagues = await scout.GetLeaguesAsync(token);
            token.ThrowIfCancellationRequested();
            if (leagues.Length == 0)
            {
                ShowLeagueError("POE2 Scout returned no leagues.");
                return;
            }

            var selected = leagues.FirstOrDefault(league => league.Value == settings.SelectedLeague);
            initializingLeague = true;
            LeaguePicker.ItemsSource = leagues;
            LeaguePicker.SelectedItem = selected;
            LeaguePicker.IsEnabled = true;
            initializingLeague = false;
            SetLeagueStatus(selected is null && item is null ? "Choose your league for market estimates." : null);
            if (selected is not null)
                await LoadEstimateAsync(selected);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // The popup has closed.
        }
        catch (Exception error) when (IsScoutError(error))
        {
            ShowLeagueError(ScoutErrorMessage(error));
        }
    }

    private async void LeagueChanged(object sender, SelectionChangedEventArgs e)
    {
        if (initializingLeague || LeaguePicker.SelectedItem is not ScoutLeague league)
            return;

        SetLeagueStatus(settings.Select(league.Value) ? null : "Couldn’t save the league. It will be used until the app closes.");
        await LoadEstimateAsync(league);
    }

    private async Task LoadEstimateAsync(ScoutLeague league)
    {
        if (item is null)
            return;

        activeEstimate?.Cancel();
        using var request = new CancellationTokenSource();
        activeEstimate = request;
        SetEstimate("Looking up price…", $"POE2 Scout · {league.Value}");
        try
        {
            var estimate = await scout.EstimateAsync(league, item, request.Token);
            request.Token.ThrowIfCancellationRequested();
            if (estimate is null)
            {
                SetEstimate("No estimate available", $"Check the official trade site for this item in {league.Value}.");
                return;
            }

            string amount = FormatAmount(estimate.Amount);
            string currency = estimate.Amount == 1 ? estimate.Currency : $"{estimate.Currency}s";
            string source = $"POE2 Scout · {league.Value} · Exact rolls may differ";
            if (estimate.DivineEquivalent is { } divine)
                source = $"≈ {FormatAmount(divine)} Divine · {source}";
            SetEstimate($"{amount} {currency}", source);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
            // The player changed league or closed the popup.
        }
        catch (Exception error) when (IsScoutError(error))
        {
            if (!request.IsCancellationRequested)
                SetEstimate("Estimate unavailable", ScoutErrorMessage(error));
        }
        finally
        {
            if (activeEstimate == request)
                activeEstimate = null;
        }
    }

    private static string FormatAmount(decimal value) => value < 0.01m ? value.ToString("G3") : value.ToString("#,0.##");

    private static bool IsScoutError(Exception error) => error is HttpRequestException or JsonException or OperationCanceledException;

    private static string ScoutErrorMessage(Exception error) => error switch
    {
        HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests } => "POE2 Scout is limiting requests. Try again later.",
        OperationCanceledException => "POE2 Scout took too long to respond. Try again.",
        _ => "Couldn’t load data from POE2 Scout. You can still open the official trade site."
    };

    private void ShowLeagueError(string message)
    {
        SetLeagueStatus(message);
        RetryButton.Visibility = Visibility.Visible;
        if (item is not null)
            SetEstimate("Estimate unavailable", "Load the league list to check this item.");
    }

    private void SetLeagueStatus(string? text)
    {
        LeagueStatus.Text = text ?? string.Empty;
        LeagueStatus.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void SetEstimate(string value, string detail)
    {
        EstimateValue.Text = value;
        EstimateDetail.Text = detail;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.Escape && !LeaguePicker.IsDropDownOpen)
        {
            e.Handled = true;
            Close();
        }
    }

    protected override void OnDeactivated(EventArgs e)
    {
        Topmost = false;
        base.OnDeactivated(e);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        returnFocus = IsActive && gameWindow != 0;
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        lifetime.Cancel();
        lifetime.Dispose();
        activeEstimate?.Cancel();
        base.OnClosed(e);
        if (returnFocus)
            Windows.SetForegroundWindow(gameWindow);
    }

    private void OpenMarketClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(TradeUrl) { UseShellExecute = true })?.Dispose();
        }
        catch (Win32Exception)
        {
            ShowActionStatus("Couldn’t open the default browser.");
        }
    }

    private void CopyItemClicked(object sender, RoutedEventArgs e)
    {
        if (item is null)
            return;

        try
        {
            Clipboard.SetText(item.Name);
            ShowActionStatus("Item name copied.");
        }
        catch (ExternalException)
        {
            ShowActionStatus("Clipboard unavailable. Try again.");
        }
    }

    private void ShowActionStatus(string message)
    {
        ActionStatus.Text = message;
        ActionStatus.Visibility = Visibility.Visible;
    }

    private void DragHeader(object sender, MouseButtonEventArgs e) => DragMove();
    private async void RetryClicked(object sender, RoutedEventArgs e) => await LoadLeaguesAsync();
    private void CloseClicked(object sender, RoutedEventArgs e) => Close();
}
