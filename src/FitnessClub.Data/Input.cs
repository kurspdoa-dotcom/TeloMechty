using System.Net.Mail;
using System.Text.RegularExpressions;

namespace FitnessClub;

public sealed class InputError(string fieldName, string message) : Exception(message)
{
    public string Field => fieldName;
}

public static class Input
{
    public static string Name(string? value, string field)
    {
        string text = value?.Trim() ?? "";
        if (text.Length is 0 or > 50) throw new InputError(field, "Введите от 1 до 50 символов.");
        return text;
    }

    public static string Email(string? value)
    {
        string email = value?.Trim().ToLowerInvariant() ?? "";
        if (email.Length > 254 || !MailAddress.TryCreate(email, out var parsed) || parsed.Address != email || !email.Contains('.'))
            throw new InputError("Email", "Введите адрес электронной почты.");
        return email;
    }

    public static string Password(string? value)
    {
        if (value == null || value.Length is < 8 or > 128)
            throw new InputError("Password", "Введите пароль длиной от 8 до 128 символов.");
        return value;
    }

    public static string PhoneDigits(string text) => Regex.Replace(text, "[^0-9]", "");

    public static Profile Profile(Profile? value, bool registration = false)
    {
        if (value == null) throw new InputError("LastName", "Заполните карточку.");
        var phone = PhoneDigits(value.Phone ?? "");
        if (phone.Length is < 7 or > 15 || !Regex.IsMatch(value.Phone ?? "", @"^[+0-9()\s-]+$"))
            throw new InputError("Phone", "Введите телефон, содержащий от 7 до 15 цифр.");
        if (registration && value.BirthDate == null || value.BirthDate > DateTime.Today)
            throw new InputError("BirthDate", "Укажите дату рождения не позднее сегодняшней.");
        var email = registration || !string.IsNullOrWhiteSpace(value.Email) ? Email(value.Email) : null;
        return new Profile(Name(value.LastName, "LastName"), Name(value.FirstName, "FirstName"),
            string.IsNullOrWhiteSpace(value.MiddleName) ? null : Name(value.MiddleName, "MiddleName"),
            (value.Phone!.TrimStart().StartsWith('+') ? "+" : "") + phone, email, value.BirthDate?.Date);
    }

    public static void Amount(decimal? price, string field)
    {
        if (price == null || price < 0 || price > 9999999999.99m || decimal.Round(price.Value, 2) != price)
            throw new InputError(field, "Введите неотрицательную сумму с точностью до копеек.");
    }
}


