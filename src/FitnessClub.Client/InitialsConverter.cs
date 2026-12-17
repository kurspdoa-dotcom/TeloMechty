using System.Globalization;
using System.Windows.Data;

namespace FitnessClub.Client;

public sealed class InitialsConverter : IValueConverter
{
    public static InitialsConverter Instance { get; } = new();

    public static string FirstLetter(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        return StringInfo.GetNextTextElement(value.TrimStart()).ToUpperInvariant();
    }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        FirstLetter(value as string);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
