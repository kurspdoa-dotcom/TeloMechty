using System.Globalization;
using System.Windows;

namespace FitnessClub.Client;

public partial class MainWindow
{
    private void RenderReport(Attendance? report)
    {
        ReportResults.Visibility = report == null ? Visibility.Collapsed : Visibility.Visible;
        if (report == null) return;

        var culture = CultureInfo.GetCultureInfo("ru-RU");
        TotalVisitsValue.Text = report.Total.ToString("N0", culture);
        UniqueClientsValue.Text = report.UniqueClients.ToString("N0", culture);
        SubscriptionVisitsValue.Text = report.Subscribers.ToString("N0", culture);
        SingleVisitsValue.Text = report.Singles.ToString("N0", culture);
        ReportPeriodText.Text = $"{ReportFrom.SelectedDate:dd.MM.yyyy} – {ReportTo.SelectedDate:dd.MM.yyyy}";

        MembershipShare.Width = new GridLength(report.Subscribers, GridUnitType.Star);
        SingleShare.Width = new GridLength(report.Singles, GridUnitType.Star);
        MembershipSegment.Visibility = report.Subscribers == 0 ? Visibility.Collapsed : Visibility.Visible;
        SingleSegment.Visibility = report.Singles == 0 ? Visibility.Collapsed : Visibility.Visible;
        EmptyReport.Visibility = report.Total == 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
