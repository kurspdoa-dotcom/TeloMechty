using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace FitnessClub.Client;

public partial class EntryDialog : Window
{
    private readonly Dictionary<string, Control> inputs = new();
    private readonly Dictionary<string, TextBlock> errors = new();
    private Func<Task>? save;
    private bool submitting;

    public EntryDialog(Window owner, string title, string action)
    {
        InitializeComponent();
        Owner = owner;
        Width = Math.Min(Width, Math.Max(MinWidth, owner.ActualWidth - 24));
        MaxHeight = Math.Min(740, Math.Max(230, SystemParameters.WorkArea.Height - 32));
        Title = TitleLabel.Text = title;
        Submit.Content = action;
    }

    private T Add<T>(string key, string label, T control) where T : Control
    {
        Fields.Children.Add(new TextBlock { Text = label, Style = (Style)FindResource("FieldCaption") });
        control.MinHeight = 34;
        AutomationProperties.SetName(control, label);
        AutomationProperties.SetAutomationId(control, key);
        Fields.Children.Add(control);
        inputs.Add(key, control);
        var error = new TextBlock { Style = (Style)FindResource("DialogError") };
        errors.Add(key, error);
        Fields.Children.Add(error);
        return control;
    }

    public TextBox TextField(string key, string label, string? value = null, int length = 254) =>
        Add(key, label, new TextBox { Text = value ?? "", MaxLength = length });

    public DatePicker DateField(string key, string label, DateTime? value) =>
        Add(key, label, new DatePicker { SelectedDate = value });

    public PasswordBox PasswordField() =>
        Add("Password", "Пароль (от 8 символов)", new PasswordBox { MaxLength = 128 });

    public void ProfileFields(ClientRow? client = null)
    {
        TextField("LastName", "Фамилия", client?.LastName, 50);
        TextField("FirstName", "Имя", client?.FirstName, 50);
        TextField("MiddleName", "Отчество (при наличии)", client?.MiddleName, 50);
        TextField("Phone", "Телефон", client?.Phone, 20);
        TextField("Email", "Электронная почта", client?.Email);
        DateField("BirthDate", "Дата рождения", client?.BirthDate).DisplayDateEnd = DateTime.Today;
    }

    public Profile ReadProfile()
    {
        string TextOf(string key) => ((TextBox)inputs[key]).Text.Trim();
        return new Profile(TextOf("LastName"), TextOf("FirstName"), TextOf("MiddleName"), TextOf("Phone"),
            TextOf("Email"), ((DatePicker)inputs["BirthDate"]).SelectedDate);
    }

    public static decimal Money(TextBox input, string fieldName)
    {
        var text = input.Text.Trim().Replace(',', '.');
        if (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal amount))
            throw new InputError(fieldName, "Введите сумму в рублях и копейках.");
        return amount;
    }

    public static DateTime Date(DatePicker input, string fieldName) =>
        input.SelectedDate ?? throw new InputError(fieldName, "Выберите дату.");

    public bool Run(Func<Task> onSave)
    {
        save = onSave;
        return ShowDialog() == true;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (submitting) e.Cancel = true;
        base.OnClosing(e);
    }

    private async void Submit_Click(object sender, RoutedEventArgs e)
    {
        if (submitting || save == null) return;
        foreach (var error in errors.Values) error.Text = "";
        GeneralError.Text = "";
        submitting = true;
        IsEnabled = false;
        try
        {
            await save();
            submitting = false;
            DialogResult = true;
        }
        catch (InputError ex) when (errors.TryGetValue(ex.Field, out var target))
        {
            target.Text = ex.Message;
            _ = Dispatcher.BeginInvoke(() => inputs[ex.Field].Focus());
        }
        catch (Exception ex) { GeneralError.Text = ClubService.Message(ex); }
        finally { submitting = false; IsEnabled = true; }
    }
}

